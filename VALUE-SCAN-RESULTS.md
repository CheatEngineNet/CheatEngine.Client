# Saved results and progress for value scans

Use this API when a plugin needs to sample a running scan or compare a new reading with a saved baseline. It works on the scanner the plugin created. It leaves the user's scan tabs alone.

## Reading matches in pages

Start with `session.Read(new ValueScanReadRequest(0, 128), token)` after the scan finishes.
For Client 2.0.0, use `page.NextStartIndex` while `page.HasMore` is true and the next
index fits in a signed 32-bit integer. The [source candidate](CLIENT-GUIDE.md#page-through-value-scan-results)
adds `page.GetNextRequest(128)` to check the index and advance by the actual row count.
If it returns null while `HasMore` is true, refine the scan before reading more.
Keep a limit on the total pages your plugin will process.

## Keep existing code or opt into split scans

Existing callers can keep using `IValueScanSession.FirstScan` and `NextScan`. Those calls still wait for results. The built-in scanner also returns sessions implementing `IValueScanDetailsSession`. The extra interface leaves existing implementations and test doubles source-compatible. Both interfaces are experimental under `CECLIENT5001`.

This example runs against a test application that owns a known scratch range. Pass the selected target's scratch start and stop addresses and a known integer stored in that range.

```csharp
using CheatEngine.Client.Scanning;
using CheatEngine.SDK.Engine.Values;

#pragma warning disable CECLIENT5001 // This example opts into experimental value scans.
static ulong CountUnchanged(
    IValueScanner scanner, Address start, Address stop, int expected,
    Action<ValueScanProgress> report, CancellationToken token)
{
    using IValueScanSession session = scanner.CreateSession(token);
    if (session is not IValueScanDetailsSession scan)
        throw new NotSupportedException("This scanner does not provide scan details.");

    ValueScanFirstRequest first = ValueScanFirstRequest
        .Exact(ValueScanValue.FromInt32(expected))
        .WithRange(start, stop);
    scan.StartFirstScan(first, token);
    report(scan.GetProgress(token));
    scan.WaitForCompletion(token);

    if (scan.GetResultCount(token) == 0)
        return 0;

    scan.SaveResults("checkpoint", token);
    scan.StartNextScan(ValueScanNextRequest.Unchanged(), "checkpoint", token);
    scan.WaitForCompletion(token);
    return scan.GetResultCount(token);
}
#pragma warning restore CECLIENT5001
```

Inject `IValueScanner` or use `client.ValueScans` to obtain the scanner. To compare readings taken farther apart, retain the session from the first wait through the later comparison, then release it before changing targets. Keep the session inside the activation lifetime.

## Know which calls are valid

| Session state | What to call | What happens |
| --- | --- | --- |
| `Created` | `StartFirstScan(request)` | Starts a scan and returns with the session in `Scanning`. |
| `Scanning` | `GetProgress()` | Copies the three counters without opening the result list. |
| `Scanning` | `WaitForCompletion()` | Waits for CE and initializes the result list. This may block the CE main thread. |
| `ResultsReady` | `GetSummary()`, `GetResultCount()`, `Read(...)` | Reads metadata, the initialized count or a bounded page. |
| `ResultsReady` | `SaveResults(name)`, `GetSavedResults()` | Saves a comparison or copies names from this scanner. |
| `ResultsReady` | `StartNextScan(request, savedResultName)` | Starts a refinement. Call `WaitForCompletion` again. |
| `ResultsReady` | `Reset()` | Returns to `Created`. Treat all previous saved names as expired. |

### Sample progress without a busy loop

For longer scans, ask for a sample between start and wait at an interval appropriate for the application. Each sample dispatches to CE. Avoid a tight loop on its main thread. A total of zero can mean CE is still preparing the scan. A very small scan can finish before the first sample. Never infer completion from an equality of counters. Only the wait initializes results.

`ValueScanProgress` contains `TotalAddressesToScan`, `CurrentlyScanned` and `ResultsFound`. `GetSummary()` returns the scanner's optional `FoundCount`, `LastScanWasRegionScan`, `LastScanValue` and `LastScanType`. `ValueTruncated` flags a value shortened to fit 4,096 UTF-8 bytes. Treat these as host observations. Use `GetResultCount()` to page through initialized results. No operation copies CE's full result table.

### Choose a baseline

- Pass `null` to compare with the previous scan or `"FIRST"` to request CE's original baseline.
- Choose one to 64 ASCII letters, digits, underscores or hyphens for your own save. `FIRST`, `TMP` and `UNDO` are reserved. The scanner can return up to 1,024 names. Duplicate names are rejected case-insensitively.
- A save succeeds only after CE can reopen the comparison. If a copy cannot be confirmed, the name is unavailable until reset. Use a different name to retry.
- Named comparisons support `Changed`, `Unchanged`, `Increased`, `Decreased`, `IncreasedBy` and `DecreasedBy`. A saved baseline changes the comparison for the current matches. It does not restore eliminated matches.
- Each operation has a `Try` form. A missing custom name returns `NotFound` before starting a refinement. A duplicate save returns `OperationRejected`. Invalid arguments still throw.

### Cancellation, target changes and cleanup

Cancellation is cooperative. A canceled wait can leave the session `Scanning`. Finish it with a fresh token or release it. A cancellation reported after a save may still mean the name exists. Inspect the failure's host effect and re-read the names before retrying. Avoid reentering a session while another operation runs. Use `Release()` and check its outcome if cleanup must be confirmed. Always finish or release before switching targets.

## Low-level SDK equivalents

Use `CheatEngine.SDK.Engine.Scanning.Values.MemoryScanSession` on the enabled plugin's main thread. Between `StartFirstScan` or `StartNextScan` and `WaitForCompletion`, call `GetProgress()`. Once ready, call `GetSummary()`, `TrySaveResults(name)` and `GetSavedResults()`. Supply the saved name through the optional `savedResultName` constructor argument of `NextScanRequest`.

The SDK's `TrySaveResults` returns false for a duplicate and throws on invalid names, stale context, malformed replies or an unconfirmed save. Use the actual host-reported name for a raw SDK comparison. The Client resolves the supplied name against its scanner's list first.

## Verification

- SDK `MemoryScanDetailsTests` exercises real Lua tables through simulated CE objects, including malformed fields, sparse lists and canceled saves.
- Client `ValueScannerTests` covers dispatch, named refinements, duplicate and missing names, reset, invalidation, reentrant access and release.
- The opt-in live Q54 `scan_details` scenario reads an existing integer from the disposable target's declared scratch region. It samples progress, checks completed metadata, saves and reuses a baseline, verifies reset and records the release outcome. It never writes to the target or reports the scanned value.
