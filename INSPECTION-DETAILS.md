# Read symbols and debugger state

Resolve `IInspectionDetailsClient` from the plugin's services. It complements `IInspectionClient`, which resolves names and lists modules, and `IHostDiagnosticsClient`, which reports breakpoint addresses. Existing plugins need no changes.

## Find a registered name

```csharp
using CheatEngine.Client.Inspection;
using CheatEngine.SDK.Engine.Inspection;
using Microsoft.Extensions.DependencyInjection;

var details = services.GetRequiredService<IInspectionDetailsClient>();
var limit = new InspectionCollectionRequest(256);
if (!details.TryGetRegisteredSymbols(limit, out var symbols, out var failure))
{
    // A larger registry needs an explicitly larger budget.
    Console.WriteLine(failure.Kind);
    return;
}

foreach (RegisteredSymbolInfo symbol in symbols)
{
    if (symbol.Name == "MyPluginMarker")
    {
        ModuleMembership membership = details.GetModuleMembership(symbol.Address);
        Console.WriteLine(membership.InModule);
    }
}
```

A successful empty collection means CE returned no rows. The copy limit is 1 through 65,536 entries with at most 4 MiB of UTF-8 names per operation. If either limit is exceeded, Client returns `ResultLimitExceeded` and an empty collection. Avoid retrying indefinitely because the list can grow between calls.

| Client operation | What it tells you |
| --- | --- |
| `GetSymbolsLoaded()` | CE's current symbol handler readiness. Other providers may still be loading. |
| `GetRegisteredSymbols(limit)` | Registered names and addresses, plus allocation size, PID and save policy when available. |
| `GetRegisteredSymbolLists(limit)` | Labels and optional process identifiers of registered lists. The host retains all list objects. |
| `GetModulePreferences(limit)` | CE's lookup order for duplicate names. |
| `GetModuleMembership(address)` | Two independent readings for a module and a system module. |
| `GetDebuggerObservation()` | Target pause state and active debugger details. No debugger is started. |

Each method has a `TryGet…` counterpart. On failure check `failure.Kind` before using any output. These observations can change between calls and do not establish process identity.

## Distinguish a pause from a breakpoint stop

```csharp
DebuggerObservation state = details.GetDebuggerObservation();
if (state.IsPaused && state.IsBroken != true)
{
    Console.WriteLine("Paused without a confirmed debugger stop.");
}
```

When CE reports no active debugger, `InterfaceCode`, `CanBreak`, `IsBroken` and `WasStepping` are null. When active, the last flag describes earlier stepping. Unknown interface numbers are preserved.

## Use the SDK directly

Inside an enabled SDK plugin on a thread with an active Lua state, call the static methods on `CheatEngine.SDK.Engine.Inspection.InspectionDetails`.

```csharp
RegisteredSymbolListInfo[] buffer = new RegisteredSymbolListInfo[64];
InspectionStatus status = InspectionDetails.TryGetRegisteredSymbolLists(buffer, out int count);
if (status == InspectionStatus.Success)
{
    foreach (RegisteredSymbolListInfo list in buffer.AsSpan(0, count))
    {
        Console.WriteLine(list.Name ?? "(unnamed)");
    }
}
```

A failed collection read leaves the destination unchanged and returns count zero. A missing global returns `GlobalUnavailable`. A malformed table returns `InvalidResult`. Release no CE objects after reading these snapshots.

The SDK's `InspectionDetailsTests` use a native Lua fixture for malformed shapes, active and idle debugger results, protected errors and stack balance. Client's `InspectionDetailsClientTests` cover limits, failure mapping and lifetime handling. The live `inspection_details` scenario checks the idle debugger and disposable target. It does not activate a debugger.
