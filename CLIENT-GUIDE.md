# Client developer guide

[Back to the quick start](README.md) · [Source setup](#building-with-an-sdk-source-checkout) · [Plugin lifecycle](#the-plugin-lifecycle) · [Packages](#packages-and-direct-sdk-reference) · [Capabilities](#capability-status) · [Versioning](#versioning-and-compatibility)

## Context

`CheatEngine.Client` is an in-process, dependency-injection-first layer for plugins loaded by Cheat Engine. It builds on
[`CheatEngine.SDK`](https://www.nuget.org/packages/CheatEngine.SDK) and turns its low-level host bindings into
bounded, typed, fluent C# operations for the lifetime of one plugin activation.

The aggregate `ICheatEngineClient` gives an enabled plugin access to runtime facts and capabilities, main-thread
dispatch, process selection, typed memory, AOB scans, inspection, address tables, and protected Lua operations. It
never exposes a `LuaState`, CE object handle, raw native pointer, or SDK ownership wrapper to plugin code.

### Choose a workflow

With Client 2.1 and SDK 3.1, resolve these services from the current plugin activation.
Existing `ICheatEngineClient` implementations can stay unchanged.

| Task | Start here |
| --- | --- |
| Save a baseline, refine results and sample progress | [Value scan sessions](VALUE-SCAN-RESULTS.md) |
| Inspect child counts, offsets and script read status | [Table and record details](TABLE-DETAILS.md) |
| Check symbol readiness, registered names and module membership | [Inspection details](INSPECTION-DETAILS.md) |
| List global structures and read fields in pages | [Structure inspection](#inspect-global-structure-definitions) |
| Preview a byte buffer or read an instruction header | [Instruction details](INSTRUCTION-DETAILS.md) |
| Manage plugin callbacks or an owned local debugger session | [Development tools](DEVELOPMENT-TOOLS.md) |

For a record's cached readability and processing time, call `ITableDetailsClient.GetDiagnostics(id)`
or `TryGetDiagnostics`. Both return copied `MemoryRecordDiagnostics` data. The SDK equivalent is
`MemoryRecord.TryReadDiagnostics`. For script text, use `TryGetScript` to tell absence from a failed read.

Use `IValueScanDetailsSession` on a session from `client.ValueScans`. The other services are available
through constructor injection. Release subscriptions and target-bound leases before disabling the plugin
or switching targets. Check the release outcome before assuming cleanup succeeded.

### Building with an SDK source checkout

Repository builds and tests use the SDK Git submodule pinned at `externals/CheatEngine.SDK`. Clone with
`git clone --recurse-submodules`, or run `git submodule update --init --recursive` in an existing checkout.
Keep its full history and tags for MinVer. Updating the SDK means reviewing and committing a new gitlink;
ordinary builds never follow a moving branch or download the SDK from NuGet.

A parent workspace can override the submodule by placing `CheatEngine.Source.props` beside the Client checkout:

```xml
<Project>
  <PropertyGroup>
    <CheatEngineSdkSourceRoot>$(MSBuildThisFileDirectory)CheatEngine.SDK</CheatEngineSdkSourceRoot>
    <CheatEngineSourceLockFileDirectory>$(MSBuildThisFileDirectory)locks</CheatEngineSourceLockFileDirectory>
    <CheatEngineSdk11SourceLockFileDirectory>$(MSBuildThisFileDirectory)locks/net11</CheatEngineSdk11SourceLockFileDirectory>
  </PropertyGroup>
</Project>
```

The SDK root must contain its Engine and Hosting runtime projects in the same directory.
Source builds use `src/` when it contains the Engine project and fall back to `libs/` for the previous layout. SDK compiler components likewise resolve from `src/` when present, with `analyzers/` and `source-generators/` as the previous layout.
When moving the submodule, check both projects and run the [source and package tests](CONTRIBUTING.md#build-and-test). Source dependency locks default to
`eng/locks/net11/source/` with SDK 11 and `eng/locks/source/` with SDK 10. An existing workspace that sets only
`CheatEngineSourceLockFileDirectory` keeps that location. Set `CheatEngineSdk11SourceLockFileDirectory` as shown
above when using both SDKs so each graph has its own files. Restore and build both read these settings.

`CheatEngineImportSourceSettings=false` disables that import and selects the nested submodule instead.
Command-line properties can select an explicit SDK checkout.

Source consumers reference the Client facade project. A plugin also directly references the SDK Engine and Hosting
projects, imports the SDK and Client consumer build assets, and references their plugin generators as analyzers;
project references do not propagate NuGet build assets or analyzers. The SDK's checked-in native bridge remains part
of the plugin output. Source mode reads the consumed Engine PE metadata without executing it and requires that exact
version and commit at runtime. It does not claim a NuGet package hash or native qualification.

NuGet is reserved for production releases. Set `CheatEngineSdkSourceMode=false` consistently for release restore,
build, pack and package-consumer tests. `CHEATENGINECLIENT9051` refuses source-mode packing or an invalid SDK source
root. Production packages retain their separate SDK NuGet dependency and require a published SDK containing every
API Client uses; a passing source build does not establish release readiness.

## Why this project exists

`CheatEngine.SDK` deliberately owns the difficult boundary: the generated Cheat Engine entry point, Lua protection,
native bridge, host object model, and compile-time plugin/Lua diagnostics. Those are SDK concerns and
`CheatEngine.Client` does not reimplement them.

The Client exists for the application layer above that boundary. It makes recurring plugin concerns explicit and
testable:

| SDK boundary                                          | Client policy above it                                                                                          |
|-------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------|
| Plugin bootstrap and protected Lua calls              | One activation-scoped `ICheatEngineClient`; no raw Lua lifetime escapes                                         |
| Host-owned temporary objects and main-thread affinity | Synchronous dispatcher boundary, copied results, and deterministic cleanup                                      |
| Primitive Lua/host operations                         | Typed memory codecs, bounded strings and pointer chains, immutable AOB builders                                 |
| Plugin construction                                   | One validated DI provider per enable epoch; explicit modules and configuration                                  |
| Host failures and capability differences              | `Try...` methods with `CheatEngineFailure`, convenience methods that throw, and runtime capability observations |

This separation lets a plugin stay ordinary, DI-friendly C# while retaining the SDK as the sole authority for ABI and
Lua safety. It also keeps the high-level surface honest: a contract is not presented as a working Cheat Engine feature
until its ownership, thread-affinity, and lifecycle path are established.

## How it helps improve Cheat Engine plugin projects

The Client centralizes lifecycle, ownership, dispatch, options, and capability policy once, rather than requiring each
plugin to reproduce them around low-level SDK calls. This lowers the cost of adding a feature, gives tests a stable
contract boundary, and keeps the generated plugin template focused on application code. It also makes the supported
surface reviewable: high-level APIs remain fluent for consumers while the Core remains the only SDK mapper.

## Requirements

A plugin project that consumes the packages needs:

| Plugin project requirement | Value |
|---|---|
| Target framework | `net11.0` by default, or `net10.0` |
| Language | C# 14 on both targets or C# 15 on `net11.0` |
| .NET SDK | 10.0.402 or later for net10.0, or .NET SDK 11 for net11.0: the Lua generator packed in Hosting is compiled against Roslyn 5.9.0; an older compiler does not run it and reports only warning CS9057 |
| Platform | Windows x64; `PlatformTarget` is `x64` or `AnyCPU` |
| Cheat Engine host | 7.7 x64 (`cheatengine-x86_64.exe`), loading the plugin through its managed .NET host |
| Plugin form | Framework-dependent managed plugin output folder, never a Native AOT DLL |
| `CheatEngine.SDK` | A direct `PackageReference` in `[3.1.0, 4.0.0)`: a 4.x SDK fails the build with `CECLIENT017`, a version below 3.1.0 fails the restore with `NU1605` |

The live harness pins 7.7.0.10621 as the minimum profile and 7.7.3.10978 as the newest profile.
See [live qualification](tests/CheatEngine.Client.Tests/README.md#live-qualification) for the exact host and target checks.

Building this repository needs:

| Repository build requirement | Value |
|---|---|
| Operating system | Windows x64 |
| .NET SDK | 11.0.101 for the default build and 10.0.405 for compatibility tests |
| `CheatEngine.SDK` | Use the `externals/CheatEngine.SDK` commit for source builds and the signed 3.1.0 package for Client 2.1.0 releases |
| Tools | PowerShell 7.4 or later and Git, to run the CI checks locally ([CONTRIBUTING](CONTRIBUTING.md#prerequisites)) |
| Cheat Engine | Only for the opt-in live qualification tests, never for an ordinary build or test run |

Cheat Engine remains the compatibility authority. The Client is not an IPC client, a remote-process service, or a
standalone executable; it runs only in process inside an enabled Cheat Engine plugin. It is neither Cheat Engine's
`luaclient` library nor an RPC client of `ceserver`.

## Quick start

The Client 2.1 template defaults to .NET 11.
Use `dotnet new ceplugin --framework net10.0` with the dual-target template for a .NET 10 host.
Match the TFM and all three framework versions in Cheat Engine's `ce.runtimeconfig.json` to the plugin's major version.
Existing .NET 10 projects can keep their target. NuGet selects the matching Client assemblies automatically.

To use the published version of the `ceplugin` template, run the following commands.

```powershell
dotnet new install CheatEngine.Client.Templates@2.1.0
dotnet new ceplugin --name MyPlugin
Set-Location MyPlugin
dotnet build --configuration Release
```

The Client 2 template generates the following .NET 11 project settings. Keep both direct package references.

```xml
<PropertyGroup>
  <TargetFramework>net11.0</TargetFramework>
  <LangVersion>15.0</LangVersion>
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
  <PlatformTarget>x64</PlatformTarget>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  <CheatEngineClientPluginProject>true</CheatEngineClientPluginProject>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="CheatEngine.Client" Version="X.Y.Z" />
  <PackageReference Include="CheatEngine.SDK" Version="3.1.0" />
  <PackageReference Include="Microsoft.Extensions.Configuration.Json" Version="11.0.1" />
</ItemGroup>
```

Replace `X.Y.Z` with `2.1.0` for this release. The `ceplugin` template fills in the version automatically.

For a .NET 10 host, set `TargetFramework` to `net10.0`, use C# 14 and reference Microsoft.Extensions.Configuration.Json 10.0.16.
The same Client package selects its .NET 10 assemblies automatically.

Keep every Client package on the same version. Keep
`CheatEngine.SDK` on 3.x. Client 2.1 targets CheatEngine.SDK 3.1.0 and declares
`[3.1.0, 4.0.0)`. A 4.x SDK fails the build with `CECLIENT017`, and a version below 3.1.0 fails the restore with
`NU1605`. Do not upgrade to 4.x until a Client release says so.

`CheatEngine.SDK` must be referenced **directly by the plugin project**. Its build assets generate the Cheat Engine
entry point and provide the native Lua bridge; NuGet transitivity is not sufficient at that host boundary. Setting
`CheatEngineClientPluginProject` opts the project into the Hosting package's plugin profile checks, which fail the
build if the direct SDK reference is removed (`CECLIENT001`); the
[Hosting README](src/CheatEngine.Client.Hosting/README.md#build-diagnostics) lists every `CECLIENT` build
diagnostic.

Start with the template rather than copying this fragment into an existing plugin: it also demonstrates module
registration, generated Lua exports, validated options, bounded AOB and typed-memory access, and an Address List
snapshot. See the [template guide](src/CheatEngine.Client.Templates/README.md) and the generated
[plugin README](src/CheatEngine.Client.Templates/content/CheatEngine.Plugin/README.md).

### Minimal plugin shape

The [complete example](README.md#minimal-plugin-shape) registers a module and checks whether the runtime can provide a snapshot.
The SDK owns the plugin annotation and Client supplies the activation scope.
Use the `Try...` methods when a missing process or unavailable capability is an expected result.
The [Fluent guide](src/CheatEngine.Client.Fluent/README.md) explains how to compose bounded requests.

## The plugin lifecycle

The parameterless plugin instance is created by the SDK, but every enable creates new managed state:

```text
OnEnable
  -> Configure a new builder (explicit configuration, services, modules, codecs)
  -> Build and validate a new provider and scope
  -> Resolve options and ICheatEngineClient
  -> Enable modules in registration order
  -> OnClientEnabled

OnDisable
  -> Stop admitting the active client
  -> OnClientDisabling
  -> Disable modules in reverse order
  -> Drain Client-owned CE resources while the SDK context is valid
  -> Dispose scope, provider, and configuration
```

`ICheatEngineClient.Epoch` and `ICheatEngineClient.Stopping` identify that activation. Never retain the client, a
resource lease, a Lua reference, a cancellation token, or a target-bound value across disable/re-enable. Constructors,
field initializers, and static initialization must not call Cheat Engine; the SDK binding is valid only after enable.

All Client operations are synchronous. For stateful Client operations, request validation is followed by activation
admission, then caller-cancellation observation, and only then policy checks or Cheat Engine work. A stale activation
therefore throws `CheatEngineActivationExpiredException` even when the requested capability is currently gated. A
cancellation token can prevent dispatch or stop Client-managed work between steps, but it does not claim to interrupt
a Lua primitive that has already started. `IProcessClient.TryGetLocalProcesses` is the explicit exception: it is an
offline BCL catalog read, never a proof of Cheat Engine target identity, and its copied snapshots remain usable after
disable.
Services that touch Cheat Engine must preserve this activation-lifecycle contract.

### Failures, exceptions and cancellation

`Try...` methods return a `CheatEngineFailure` for the refusals of a well-formed request, cancellation before dispatch,
and Cheat Engine results that are false, absent, indeterminate or malformed; no `Try...` method throws a
CheatEngine.SDK exception. They still throw an argument exception for a null argument, a `default`
request, an undefined enum value or an out-of-range number (checked first, before the activation and before any Cheat
Engine call), `CheatEngineActivationExpiredException` and `CheatEngineInvalidStateException`, and they rethrow
exceptions from your own callbacks, codecs and Lua operations unchanged.
The throwing form of the same operation throws the same failure through `CheatEngineFailure.Throw(cancellationToken)`:
a cancellation surfaces as `CheatEngineOperationCanceledException`, an `OperationCanceledException`, and every other
failure as a `CheatEngineClientException`. Releasing a lease never throws: `ICheatEngineLease.Release()` returns a
`LeaseReleaseOutcome`, and `Dispose()` discards it.
`CheatEngineFailure.HostEffect` states how far the Cheat Engine primitive got: `NotStarted`, `Started`, `Completed`,
`NotApplied`, `CleanupUnconfirmed` or `Unknown`. The per-family table is in the
[Abstractions README](src/CheatEngine.Client.Abstractions/README.md#failure-exception-and-cancellation-contract).

## Packages and direct SDK reference

The recommended package is `CheatEngine.Client`. The delivery graph stays deliberately one-way:

```text
CheatEngine.Client
├─ CheatEngine.Client.Fluent ────────────────> public contracts
└─ CheatEngine.Client.Hosting
   ├─ CheatEngine.Client.Extensions.DependencyInjection
   │  ├─ CheatEngine.Client.Core ────────────> CheatEngine.SDK
   │  └─ public contracts
   └─ CheatEngine.SDK

public contracts ────────────────────────────> stable SDK value/runtime types only
```

| Package                                                                                                                 | Purpose                                                           | Consume directly when                                  |
|-------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------|--------------------------------------------------------|
| [`CheatEngine.Client`](src/CheatEngine.Client/README.md)                                                                | Umbrella package for the high-level fluent and hosting experience | Building a normal plugin                               |
| [`CheatEngine.Client.Hosting`](src/CheatEngine.Client.Hosting/README.md)                                               | `CheatEngineClientPlugin` and one-provider-per-activation host    | Hosting a plugin (the supported composition root)      |
| [`CheatEngine.Client.Extensions.DependencyInjection`](src/CheatEngine.Client.Extensions.DependencyInjection/README.md) | Hosting's composition layer: DI registrations and options         | Through Hosting only   |
| [`CheatEngine.Client.Fluent`](src/CheatEngine.Client.Fluent/README.md)                                                 | Immutable fluent memory and AOB builders                          | Depending only on fluent request construction          |
| [`CheatEngine.Client.Abstractions`](src/CheatEngine.Client.Abstractions/README.md)                                     | Contracts, requests, failures, and value vocabulary               | Referencing contracts without an implementation        |
| [`CheatEngine.Client.Core`](src/CheatEngine.Client.Core/README.md)                                                     | SDK-facing implementation                                         | Normally composed through DI, not called directly      |
| [`CheatEngine.Client.Templates`](src/CheatEngine.Client.Templates/README.md)                                      | `dotnet new ceplugin`                                             | Starting a new plugin                                  |

Package and assembly names describe delivery, not user code. Consumer-facing APIs use functional namespaces such as
`CheatEngine.Client.Memory`, `.Scanning`, `.Tables`, `.Lua`, `.Processes`, `.Runtime`, and `.Hosting`.

## Capability status

The Client reports runtime capability rather than assuming a particular Cheat Engine global or ownership contract. The
following table is a delivery statement, not a substitute for a live host check. **Available** means a stable 2.x API
with an operational implementation; **Experimental** APIs are operational too, but carry an
`[Experimental("CECLIENT500x")]` diagnostic and can change in a minor release until their live scenarios pass. At run
time no capability reports the state `Available` before Client qualification receipts exist for the scenarios of its
row.

The last column lists the scenarios needed for each capability. Client 2.1 requires its own receipts.
See the [2.1 verification limits](https://github.com/CheatEngineNet/CheatEngine.Client/blob/v2.1.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence/WAIVERS.md)
and [historical 2.0.0 results](https://github.com/CheatEngineNet/CheatEngine.Client/tree/v2.0.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence).

<!-- capability-table:start -->
| Capability id | Implementation | API status | Boundary | Qualification |
|---|---|---|---|---|
| `Client.ProcessSelection` | Operational adapter | Available | Snapshot and attachment state are re-read through the active host | Q30.a, Q31 and Q32 |
| `Client.TypedMemory` | Operational adapter | Available | Built-in primitives (8- to 64-bit integers, float, double, Address) plus codecs passed with each request; strings and byte ranges are bounded | Q20, Q21 and Q33 |
| `Client.PatternScanning` | Operational adapter | Available | Patterns are normalized; terminals are `FirstOrNone`, `RequireSingle`, or materialization-bounded `Take`; module and range scans are bounded on a qualified local target | Q27, Q28 and Q29 |
| `Client.Inspection` | Operational adapter | Available | Modules, regions and symbols are copied; custom-symbol leases are activation-scoped | Q16.b and Q28 |
| `Client.Tables` | Operational adapter | Available | Snapshots and hierarchy materialization are bounded; table file access requires an allowed root | Q34 |
| `Client.ProtectedLua` | Operational adapter | Available | Typed Lua operations and explicit Lua modules; no Lua state crosses the public Client contract | Q05, Q16 and Q19 |
| `Client.UnsafeLuaExecution` | Operational, policy opt-in | Available with `EnableUnsafeLuaExecution()`, off by default | Arbitrary trusted Lua source; raw Lua state remains hidden | Stays `Unknown`: no scenario covers arbitrary Lua |
| `Client.ValueScanning` | Operational adapter, experimental (CECLIENT5001) | Experimental | Owned sessions with progress samples, saved comparisons, summaries and bounded pages | Q25, Q26 and Q54 |
| `Client.Allocations` | Operational adapter, experimental (CECLIENT5002) | Experimental | Leases over CheatEngine.SDK's `AllocatedRegion`, freed only in the process that made them; executable memory needs no opt-in | Q30.a |
| `Client.Assembly` | Operational adapter, experimental (CECLIENT5003) | Experimental | One profile-checked instruction per call, bytes read from target memory, nothing written to the target | Q32 |
| `Client.AutoAssemblerPatches` | Operational, policy opt-in, experimental (CECLIENT5004) | Experimental, with `EnableAutoAssemblerPatches()` | A lease owns the disable information Cheat Engine returned | Q35 and Q44 |
| `Client.AssemblyComments` | Operational adapter | Available | Per-address host annotations, bounded UTF-8 | Q49 |
| `Client.HostDiagnostics` | Operational adapter | Available | Explicit, read-only host observations | Q50 |
| `Client.TableDetails` | Operational adapter | Available | `ITableDetailsClient` reads table format, record details and attachment metadata | Q51 |
| `Client.InspectionDetails` | Operational adapter | Available | `IInspectionDetailsClient` reads registered symbols, module membership and debugger observations | Q52 |
| `Client.InstructionDetails` | Operational adapter | Available | `IInstructionDetailsClient` previews bytes and reads headers, instruction fields and estimated ranges | Q53 |
| `Client.PluginEvents` | Operational adapter | Available | `IPluginEventsClient` owns timer, hotkey and record subscriptions | Q55 |
| `Client.LocalDebugger` | Operational adapter | Available | `ILocalDebuggerClient` manages an owned Windows debugger session on a local development target | Q56 |
| `Client.StructureInspection` | Operational adapter | Available | `IStructureInspectionClient` copies global definitions and bounded field pages | Q57 |
<!-- capability-table:end -->

The activation lifecycle, main-thread dispatch, runtime facts, dependency injection, options and modules are always
available. IPC, remote clients, UI/forms, structure editing, Mono/IL2CPP, and advanced ABI hooks remain outside Client and have no
placeholder public API. The capability table above is the current public-surface contract; the
[Abstractions README](src/CheatEngine.Client.Abstractions/README.md#capability-boundary) states the runtime evidence of
each capability.

### Page through value-scan results

In Client 2.1, `ValueScanPage.GetNextRequest` advances by the number of matches
actually copied. Use it after an owned session has finished scanning. The API is still
experimental (`CECLIENT5001`). The following example reads at most eight pages.

```csharp
using System;
using System.Threading;
using CheatEngine.Client.Scanning;

#pragma warning disable CECLIENT5001 // This example opts into experimental value scans.
public static class ScanPreview
{
    public static void PrintMatches(IValueScanSession session, CancellationToken cancellationToken)
    {
        ValueScanReadRequest request = new(0, 128);
        for (int i = 0; i < 8; i++)
        {
            ValueScanPage page = session.Read(request, cancellationToken);
            foreach (ValueScanMatch match in page.Matches)
            {
                Console.WriteLine($"{match.Address} = {match.ValueText}");
            }

            if (page.GetNextRequest(128) is not { } next)
            {
                if (page.HasMore)
                {
                    Console.WriteLine("Some matches are outside the readable range. Refine the scan.");
                }

                break;
            }

            request = next;
        }
    }
}
#pragma warning restore CECLIENT5001
```

Pass a live `IValueScanSession` to `PrintMatches`. A page may be shorter than requested. A continuation requires at least one match and a
next index within CE's signed 32-bit limit. After a new or refined scan, start again at
zero. Release the session when you finish. See [the structure example](#inspect-global-structure-definitions)
for inspecting field offsets independently of process values.

### Inspect global structure definitions

Inject `IStructureInspectionClient` to preview a saved layout without attaching to a process.
The service reads the host's global definitions. It never reads field values, follows pointers or edits a definition.

This workflow uses `StructureCatalog` from SDK 3.1. Update all Client packages to 2.1
and rebuild with the [matching SDK reference](MIGRATION.md#from-client-20-to-21).

This example lists at most 128 definitions, then previews up to 16 fields of the first one.
The list is complete or the read fails. Names can repeat, so select a definition by its zero-based index.

```csharp
using System;
using System.Collections.Immutable;
using System.Threading;
using CheatEngine.Client.Inspection;
using CheatEngine.SDK.Engine.Inspection;

public sealed class StructurePreview(IStructureInspectionClient reader)
{
    public void ShowFirst(CancellationToken cancellationToken)
    {
        ImmutableArray<StructureInfo> definitions = reader.GetStructures(
            new InspectionCollectionRequest(128), cancellationToken);
        if (definitions.IsEmpty)
            return;

        StructureElementPage page = reader.ReadElements(
            0, 0, new InspectionCollectionRequest(16), cancellationToken);
        if (page.Structure != definitions[0])
        {
            Console.WriteLine("The definition changed. Refresh the list.");
            return;
        }

        foreach (StructureElementInfo field in page.Elements)
            Console.WriteLine($"+{field.Offset} {field.Name} ({field.ByteSize} bytes, type {field.VariableTypeCode})");

        if (page.HasMore)
            Console.WriteLine($"Next field index {page.NextStartIndex}");
    }
}
```

For another page, pass the same structure index and `page.NextStartIndex` as the second argument.
Stop when `HasMore` is false. Starting at the element count returns an empty page.
Each read copies the header and its fields together. Between calls, an index can refer to a different
definition. A changed header is a reason to refresh. Even identical headers cannot prove continuity.
Field offsets can overlap and the type code can be unfamiliar. Keep the host order and original codes.

Both operations accept limits from 1 through 65,536 items. Each read allows 4,096 UTF-8 bytes per name
and 4 MiB across names. For recoverable errors, use `TryGetStructures` and `TryReadElements`. A missing
definition or a start past the end returns `NotFound`. A missing host function returns `CapabilityUnavailable`.
Exceeding a copy limit returns `ResultLimitExceeded` and discards the partial result.

### Edit a disassembler comment

Request `IAssemblyCommentClient` from the plugin's activation services. A comment belongs to Cheat Engine's
disassembler view. It can outlive an activation. Use an address in the selected process and check the existing
text before replacing it. The limit is the smaller of `MemoryResourceLimits.MaximumStringBytes` and 65,536
UTF-8 bytes. Input cannot contain NUL or malformed UTF-16.

```csharp
using CheatEngine.Client.Assembly;
using CheatEngine.SDK.Engine.Values;

public sealed class Notes(IAssemblyCommentClient comments)
{
    public bool AddToEmptySlot(Address address, string text)
    {
        if (string.IsNullOrEmpty(text) || comments.GetComment(address).Length != 0)
            return false;

        comments.SetComment(address, text);
        return comments.GetComment(address) == text;
    }
}
```

A successful read returns an empty string when the slot is empty. `ClearComment(address)` removes a comment.
Reads and edits are separate operations. Another editor can change a slot between them. The SDK checks selection
on each call. If `TrySetComment` or `TryClearComment` fails with `HostEffect.Unknown`, inspect the current
selection and comment before retrying. An edit may have reached the host.

### Inspect the debugger and host settings

Inject `IHostDiagnosticsClient` when you want to show the host state in a plugin. Each method performs one
read on demand. Resolving the service or taking a runtime snapshot makes none of these calls.

```csharp
using CheatEngine.Client.Inspection;

public sealed class DebuggerPanel(IHostDiagnosticsClient host)
{
    public string Describe()
    {
        if (!host.TryGetDebuggerStarted(out bool started, out var failure))
            return failure.Kind.ToString();
        if (!started)
            return "Debugger idle";

        return host.TryGetBreakpoints(new InspectionCollectionRequest(256), out var points, out failure)
            ? $"{points.Length} breakpoints"
            : failure.Kind.ToString();
    }
}
```

| Call | What the result means |
| --- | --- |
| `GetDebuggerStarted()`, `GetDebuggerPaused()` | The state when the host answered that individual query. |
| `GetBreakpoints(request)` | A copy in host order. Specify 1 to 65,536 entries. An oversized result fails without returning a partial list. A missing debugger can return `NotFound`. |
| `GetSpeedFactor()` | The last factor the host reports. A factor of 1 alone cannot tell you whether speed control is active. |
| `GetDbvmInitialized()` | Whether the host reports DBVM already initialized. The query never initializes it. |

Use the corresponding `Try` methods when a binding may be absent. Read the output only on success.
`CapabilityUnavailable` means the binding is missing. A failed query leaves the actual setting unknown.
Results describe Cheat Engine at different instants and carry no process identity.

### Read the qualification results

`client.Runtime.GetClientCapability(id).Evidence.LiveQualification.Reason` lists the required Q numbers
when no release evidence is embedded. The runner checks each named observation in every required session.

| Capability | Checks | Evidence required |
| --- | --- | --- |
| Value scanning | Q25, Q26, Q54 | S1 checks marker and decimal comparisons, saved baselines, progress, summary, reset and release. S3 checks a target switch. |
| Allocations | Q30.a | S1 checks the lease. S3 checks target changes. Q30.b separately observes process ID reuse when it occurs. |
| Assembly | Q32 | S1 and S4 check x64 and x86 profiles. S3 checks selection changes and file targets. |
| Auto Assembler patches | Q35, Q44 | S1 and S3 cover patch lifetime and refusal. S2 verifies the opt-in policy. |
| Assembly comments | Q49 | S1 writes and reads a temporary Unicode comment in an empty scratch slot and verifies cleanup. |
| Host diagnostics | Q50 | S1 observes an idle debugger, its breakpoint list, the speed factor and DBVM status. |
| Table details | Q51 | S1 reads a disposable record's structure, script status, table format and attachment metadata. |
| Inspection details | Q52 | S1 checks registered symbols and lists, module membership and debugger observations. |
| Instruction details | Q53 | S1 previews bytes and checks a header, an estimated range and decoded fields. |
| Plugin events | Q55 | S1 sends F24 and checks the hotkey callback, timer delivery, record notifications and cleanup. Avoid running S1 if another application binds F24. |
| Local debugger | Q56 | S1 checks the exact address and removal of a temporary write breakpoint on the disposable tutorial’s scratch buffer, then checks pause, resume and detach. |
| Structure inspection | Q57 | S1 checks a disposable global definition, two one-field pages and an empty page at the end. |

A partial run stays `NotExecuted` for missing checks. A failed observation takes precedence.
A local SDK candidate is useful for review. Only committed evidence for the reviewed signed SDK can satisfy
the release gate. The four experimental diagnostics still apply in 2.1.0.

<a id="not-offered-in-10"></a>

### Outside the Client API

Client supports debugger observations and a separate, owned Windows debugger session for local development.
The session can pause, resume and detach from its target. It does not take over a running debugger.
Breakpoint modification, speed changes, DBVM control, hashing, remote execution, DLL injection,
process creation, general process suspension and foreground attachment remain outside Client.

CheatEngine.SDK 3.1.0 also resolves addresses in Cheat Engine's own process (`EngineInspection.ResolveHostAddress`)
and registers symbol lists (`SymbolLists`). Use the SDK directly for those operations. `IInspectionClient` resolves in the
target process only and registers one symbol per lease.

## Versioning and compatibility

CheatEngine.Client follows [Semantic Versioning 2.0.0](https://semver.org/) from 1.0.0. Every Client package is
released with the same version; use one version for all of them.

The seven packages ship in lockstep. Each Client package depends on the Client packages it builds on at exactly its own
version (`[X.Y.Z]` in its nuspec, not the `X.Y.Z` minimum NuGet writes by default), because
`CheatEngine.Client.Extensions.DependencyInjection` and `CheatEngine.Client.Hosting` use internal types of
`CheatEngine.Client.Core` and of `CheatEngine.Client.Extensions.DependencyInjection`, which no public API baseline
protects. Reference `CheatEngine.Client` and let it bring the others; a Client package you reference directly takes the
same version. `CheatEngine.Client.Core` is not a standalone package: it has no public API and is published only as a
dependency of `CheatEngine.Client.Extensions.DependencyInjection`.

The .NET 11 update retains the .NET 10 target and adds no deprecation warnings. Both targets ship XML
documentation for IntelliSense. Keep existing plugins on `net10.0` while their host uses .NET 10. When moving
to .NET 11, update the host and the project target together and restore all Client packages at the same version.

- **Patch releases (2.1.x)** fix behavior and documentation without changing the public API.
- **Minor releases (2.x)** add API without breaking code compiled against an earlier 2.x:
  - new types, members, overloads and namespaces;
  - new members on a **call-only** interface. The documentation of every public interface says whether it is
    *Call-only* (the Client implements it and applications call it, for example `ICheatEngineClient`, `IMemoryClient`
    or `ICheatEngineLease`) or *Implementable* (applications implement it and the Client calls it). Implement a
    call-only interface only in a test double, and expect to update the double in a minor release;
  - new enum values. Public enums are `int` enums whose explicit values never change meaning. An outcome enum (a name
    ending in `Kind`, `Status`, `State`, `Effect` or `Scope`) has `Unknown = 0`: handle a value you do not recognize
    like `Unknown`. An option enum has a valid default at 0 and never an outcome suffix.
- **Frozen for all of 2.x:** the *Implementable* interfaces (`ILuaModule`, `ILuaOperation<TResult>`,
  `ILuaResultMapper<TSource, TResult>`, `IMemoryCodec<T>`, `ICheatEngineClientModule`,
  `ICheatEngineClientModuleDeactivationNotification` and `ICheatEngineClientResourceCleanup`) never gain, lose or change a
  member.
- **Experimental APIs**, marked `[Experimental("CECLIENT500x")]`, can change or be removed in a minor release until
  their live qualification passes; using one is an explicit opt-in to that diagnostic.
- **Charter:** the public API charter of the `CheatEngine.Client.Abstractions` README fixes the Try and throwing forms,
  the names, the exception policy (no Client exception has a public constructor; `CheatEngineFailure.Throw` and
  `ToException` create them) and the CheatEngine.SDK value types a public signature may use; 2.x only adds to it.
- **Not contractual:** the text of `CheatEngineFailure.Message`, of `CheatEngineFailure.Operation` and of exception
  messages. Classify a failure by `CheatEngineFailure.Kind` and `HostEffect`, never by text.
- **CheatEngine.SDK:** Client 2.1.x depends on CheatEngine.SDK `[3.1.0, 4.0.0)`. Earlier Client releases use the
  SDK range declared in their published packages. The SDK's descriptive value types (`Address`,
  `PointerSize`, `ModuleInfo` and the others the charter lists) are part of the Client's public signatures, so a new
  CheatEngine.SDK major version means a new Client major version, never a Client minor release.
- Removing or changing a stable public member, or changing the meaning of a value, happens only in a new major version.

## AOT, trimming, and deployment

Shipping Client projects target `net11.0` and `net10.0`, enable nullable analysis, warnings as errors, trim/AOT compatibility
analysis, trim and AOT compatibility verification of every referenced assembly, deterministic builds, XML documentation,
Source Link, symbol packages, and package/API validation. `CheatEngine.Client.AotProbe` publishes the complete Client
graph as Native AOT for `win-x64` to validate those library constraints.

That is **not** a claim that Cheat Engine can load a Native AOT plugin DLL. The supported deployment remains the
framework-dependent managed plugin output folder. Deploy it as one unit: your plugin assembly, its `.deps.json` and
`.runtimeconfig.json`, Client and SDK assemblies, and the SDK's `cheatengine-sdk-lua-bridge.dll` must remain together.

The template sets `IsAotCompatible` and `VerifyReferenceAotCompatibility` to protect the application code path, while
leaving the plugin itself in the SDK-supported managed form. The package and AOT policy is enforced by the project
files, package validation, and the probe described above.

## Build and validation

The repository pins .NET SDK 11.0.101 in [global.json](global.json). Windows CI also
[checks .NET SDK 10.0.405](CONTRIBUTING.md#net-11-compatibility-lane). Both builds use Central Package Management
and committed NuGet lock files. [CONTRIBUTING](CONTRIBUTING.md#build-and-test) gives the exact Windows validation sequence,
from the locked restore to the package consumption tests and the Native AOT probe, and describes each job of the
required `CI / Gate` check ([Continuous integration](CONTRIBUTING.md#continuous-integration)).

The Cheat Engine 7.7 x64 live suite is opt-in and intentionally excluded from ordinary CI; no CI result should be read
as proof that an untested live-host feature is available. Success, failure, cleanup, disable, re-enable, and
target-change evidence for every advanced capability still requires the opt-in Cheat Engine 7.7 x64 qualification run.

See also [CONTRIBUTING](CONTRIBUTING.md), [RELEASING](RELEASING.md), the [CHANGELOG](CHANGELOG.md) and the
[LICENSE](LICENSE).

## Security and scope

This project is for local processes you are authorized to inspect or modify. It does not add network control, remote
transport, or a mechanism to bypass Cheat Engine or host protections.

Table loading can execute Lua in the host. Keep `AllowedTableRoots` empty unless the plugin has an explicit,
trusted import/export location; an empty set disables table file access. Arbitrary Lua source is separately opt-in and
should remain disabled unless the plugin has a deliberate trust boundary. Auto Assembler patches are another explicit,
experimental opt-in (`EnableAutoAssemblerPatches()`): a script can allocate memory, inject code and run Lua, so apply
only scripts the plugin owns. Avoid logging target-memory contents or Lua source by default.

Report vulnerabilities privately: see [SECURITY.md](SECURITY.md).

For the SDK's bootstrap, generated Lua bindings, native bridge, and host ABI details, start with the
[CheatEngine.SDK README](https://github.com/CheatEngineNet/CheatEngine.SDK#readme).
