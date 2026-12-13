# Read a table without changing it

Use `ITableDetailsClient` to inspect record structure, script text, activation timing and embedded file metadata. Resolve it from the same plugin activation as `ITableClient`. The detail service copies the values you request and keeps all Cheat Engine handles inside a dispatched call. Existing `ITableClient` implementations do not need new members.

## Read the structure of one record

Pass the identifier from a current record snapshot. An address-list index can change when a record moves.

```csharp
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;

public sealed class RecordInspector(ITableDetailsClient details)
{
    public string Describe(MemoryRecordId id, CancellationToken token)
    {
        var group = details.GetGroupKind(id, token);
        var children = details.GetChildCount(id, token);
        var offsets = details.GetOffsets(id, new MemoryRecordCollectionRequest(16), token);
        return $"{group}, {children} children, {offsets.Length} offsets";
    }
}
```

- A regular record can have children. Use the group kind to distinguish a regular entry, a group header and an address group.
- `GetOffsets` preserves CE's zero-based order. Each `MemoryRecordOffset` contains both the signed numeric `Value` and the original `Expression`. An ordinary address returns an empty array.
- Choose a limit between 1 and 256 offsets. Each expression is limited to 4,096 UTF-8 bytes. Exceeding either limit fails the entire copy. Use `TryGetOffsets` to inspect the failure without catching an exception.
- `GetLoadedTableVersion` reports the last loaded table's file format. CE can report zero before a table has been loaded. The version does not identify a table or track edits.
- Each method makes a separate observation. Reacquire record IDs after loading a different table. A trusted load through Client invalidates previously observed IDs, including reads queued behind that load. Client cannot detect a manual reload or a reload performed by another plugin.

## Distinguish an empty script from an error

The existing `MemoryRecordContentSnapshot.Script` remains nullable for compatibility. A null snapshot property can also mean the getter failed. When the difference matters, request a separate bounded read.

```csharp
using CheatEngine.Client.Tables;
using CheatEngine.SDK.Engine.AddressList;

public static class ScriptSummary
{
    public static string Describe(ITableDetailsClient details, MemoryRecordId id, CancellationToken token)
    {
        if (!details.TryGetScript(id, 64 * 1024, out var text, out var failure, token))
        {
            return $"Script unavailable ({failure.Kind})";
        }

        return text switch
        {
            null => "No script applies to this record",
            "" => "Empty script",
            _ => $"Script length {text.Length} UTF-16 code units"
        };
    }
}
```

The operation reads text only. It never activates a record. The byte limit can range from zero to 1,048,576. A script record with a malformed or absent text property fails the read. The Client reports `ResultLimitExceeded` for excess text and discards incomplete output.

## Check record diagnostics and attachments

`GetDiagnostics(id, token)` returns one `MemoryRecordDiagnostics` snapshot with CE's cached readability flag and elapsed asynchronous processing time in milliseconds. It never requests the record's value. A null `CachedReadability` means the flag is absent. CE initializes this flag when it reads the value, so a false flag before that first read is inconclusive. An idle record returns null for `ProcessingMilliseconds`.

Use `TryFindAttachment("notes.txt", out var file, out var failure, token)` to read the embedded name and `DoNotSave` flag. Supply a name from the table, up to 4,096 UTF-8 bytes. A missing entry yields `NotFound`. This operation never opens a stream or reads or writes a file on disk.

## Use the SDK directly

Inside an enabled plugin's main-thread callback, get the borrowed address list with `AddressListAccess.TryGetCurrent`. Use `TryGetLoadedTableVersion` for its format and `TryReadMemoryRecordById` for a status-bearing lookup. Only `InspectionStatus.Success` yields a usable record. Never dispose the list or record, and do not cache them across callbacks.

| Need | SDK call |
| --- | --- |
| Immediate children | `record.TryGetChildCount(out count)` |
| Script text and status | `record.TryReadScript(maximumBytes, out script)` |
| One numeric and textual offset | `record.TryReadOffset(index, out offset)` |
| Structural classification | `record.TryGetGroupKind(out kind)` |
| Readability and processing time | `record.TryReadDiagnostics(out recordStatus)` |
| Embedded file metadata | `CheatTableFiles.TryFindAttachment(name, out attachment)` |

The count and group getters return a boolean. The other four calls return `InspectionStatus`. Check the status before consuming an output.

## Verification

The SDK's `TableDetailsTests` use a native Lua fixture for malformed values, missing records, failed getters, size limits and stack restoration. Client's `TableDetailsTests` and `TableClientGenerationTests` cover error mapping, cancellation, expired activations and stale IDs. The live `table_details` scenario reads the harness's disposable record and attachment through the plugin's services. It reports booleans only and never exports script text or attachment contents.
