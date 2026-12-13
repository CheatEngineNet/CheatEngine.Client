# Local debugging and plugin events

Use these services from a plugin activation. Request them through constructor injection and keep any returned lease with the activation that created it. The services are available on the .NET 11 and .NET 10 Client targets.

| Task | Service |
| --- | --- |
| Inspect the current debugger or pause state without starting a session | `IInspectionDetailsClient` |
| Manage a Windows debugger session for a local development process you control | `ILocalDebuggerClient` |
| Receive timer, shortcut or record notifications | `IPluginEventsClient` |

## Check the debugger state

A process can be paused while the debugger is idle. Check `IsDebugging` before interpreting debugger-specific fields. The following example makes a read-only observation and leaves the existing debugger alone.

```csharp
using System;
using System.Threading;

using CheatEngine.Client.Inspection;

public sealed class DebugStatus(IInspectionDetailsClient inspection)
{
    public string Describe(CancellationToken token)
    {
        if (!inspection.TryGetDebuggerObservation(out var state, out var failure, token))
            return $"Status unavailable ({failure.Kind})";

        if (!state.IsDebugging)
            return state.IsPaused ? "Paused without a debugger" : "Debugger idle";

        if (state.IsBroken == true)
            return "Debugger stopped on a thread";

        return state.IsPaused ? "Paused" : "Debugger active";
    }
}
```

CE reports these fields through separate calls. The process can change state between observations. `WasStepping` describes earlier stepping activity. `CanBreak` describes a capability. Neither establishes that the process is currently stopped.

## Own a local session

Use a disposable local process you built for testing. Select it in CE first. Pass the expected positive process ID to `ILocalDebuggerClient.TryStart`. The service checks the selected process identity and requests the Windows debugger only. It refuses CE itself, an existing debugger and an already paused target. If a start fails after a host call, inspect CE before trying again.

Pass the session returned by a successful start to this helper when you are ready to take one last observation and detach. The caller retains the session so it can check the cleanup outcome even if reading the state throws.

```csharp
using System;
using System.Threading;

using CheatEngine.Client.Debugging;
using CheatEngine.Client.Results;

public static class DebugProbe
{
    public static LeaseReleaseOutcome Finish(ILocalDebuggerSession session, CancellationToken token)
    {
        LeaseReleaseOutcome cleanup;
        try
        {
            var state = session.GetState(token);
            Console.WriteLine($"Session {session.ProcessId}, paused {state.IsPaused}");
        }
        finally
        {
            cleanup = session.Detach();
            if (!cleanup.IsComplete)
                Console.Error.WriteLine($"Debugger cleanup needs attention ({cleanup.Kind})");
        }

        return cleanup;
    }
}
```

- `TryGetBreakpoints` copies existing addresses within an explicit limit of 1 to 65,536. It does not create breakpoints. A failed read and an empty list have different meanings.
  CE can keep a removed address in the list for several seconds. When timing matters, check again on later
  ticks with a deadline. Keep the host thread free between reads.
- `Pause` refuses to take ownership of someone else's pause. `ResumeExecution` can resume a pause owned by the session or continue a debugger stop. Avoid mixing manual debugger commands with an active lease.
- Detaching can resume execution. Finish the session before changing the selected process. `Detach()` uses the same cleanup path as `Release()`.
- For a retryable cleanup result, retain the lease and retry when dispatch is available. If recovery is required, inspect CE before taking further action. `Dispose()` discards the outcome. Read `LastReleaseOutcome` if you used it.

## Receive events without blocking the host

Keep callbacks brief and synchronous. For example, count events in a handler and process the count later. The following class offers three independent subscriptions. Choose one of its methods and keep the returned lease for as long as the notifications are needed.

```csharp
using System;
using System.Threading;

using CheatEngine.Client.Events;
using CheatEngine.SDK.Engine.AddressList;

public sealed class PluginSignals(IPluginEventsClient events)
{
    private int _pending;

    private void Signal() => Interlocked.Increment(ref _pending);

    public int TakeCount() => Interlocked.Exchange(ref _pending, 0);

    public IPluginSubscription EverySecond(CancellationToken token) =>
        events.StartTimer(1_000, Signal, token);

    public IPluginSubscription OnShortcut(int[] chord, CancellationToken token) =>
        events.RegisterHotkey(chord, Signal, token);

    public IPluginSubscription OnUserEdit(MemoryRecordId id, CancellationToken token) =>
        events.WatchRecord(id, userEditsOnly: true, handler: Signal, cancellationToken: token);
}
```

### Timer

The interval is a positive number of milliseconds. CE schedules repeated ticks while the subscription lives. A busy host can delay delivery. Do not rely on the timer for precise elapsed-time measurements.

### Shortcut

Supply one to five distinct Windows virtual-key codes from 1 through 254. Client copies the chord when registering. A held key can produce multiple notifications. Choose a plugin shortcut that does not conflict with existing bindings.

### Record changes

Pass a record ID obtained from the current table. See [table details](TABLE-DETAILS.md) for the lifetime of those IDs. With `userEditsOnly: true`, the subscription listens for CE's user-edit event. Use `false` for all reported value changes. The callback receives no record handle or value. Request a fresh snapshot through `ITableClient` when needed.

Registration refuses to replace an existing handler on the chosen event. Release the old subscription and acquire a fresh record ID after replacing the table. Deleting a record ends notifications for that record.

### Stop delivery and inspect failures

Release subscriptions **outside their handlers**. A registration token controls admission to the host call. Cancelling it later does not remove a subscription. If a handler throws, inspect `LastCallbackException` on the subscription. Avoid sending exception text or record values to logs.

```csharp
using System;

using CheatEngine.Client.Events;
using CheatEngine.Client.Results;

public static class SubscriptionCleanup
{
    public static LeaseReleaseOutcome Stop(IPluginSubscription subscription)
    {
        if (subscription.LastCallbackException is not null)
            Console.Error.WriteLine("A callback failed.");

        return subscription.Release();
    }
}
```

Check the returned outcome as you would for a debugger session. Client also tracks these leases for activation cleanup. Explicit release lets the plugin observe any failure while the host is still available.

## Choose a failure contract

Use the `Try` methods when a refusal is expected. Check the boolean before consuming the returned session, subscription or snapshot. The corresponding throwing method maps a failed operation to a Client exception. Both forms can still throw for invalid arguments or an expired activation. Cancellation cannot interrupt a host call that is already running.
