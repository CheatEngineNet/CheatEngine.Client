# CheatEngine.Client roadmap

Client 2.0.0 with SDK 3.0.0 is the published baseline. Use the [capability table](CLIENT-GUIDE.md#capability-status)
for feature status and the [migration guide](MIGRATION.md) for Client 1.x. A new SDK major requires a
new Client major under the [versioning rules](README.md#versioning-and-compatibility).

## Implemented in source

- [Plugin doctor](src/CheatEngine.Client.Hosting/README.md#CECLIENT019) checks the selected host, runtime
  configuration and shared framework files when paths are supplied. It never loads a plugin. Check the
  actual host separately before making support claims.
- [Structure inspection](CLIENT-GUIDE.md#inspect-global-structure-definitions) returns immutable snapshots.
  [Scan continuations](CLIENT-GUIDE.md#page-through-value-scan-results) stop at CE's index limit.
  [Q57 and the paging fixture](tests/CheatEngine.Client.LivePlugin.Qualification/README.md#structure-inspection-and-paging)
  record the checks on x64 CE 7.7.3.10978 with .NET 11.0.1 and .NET 10.0.15.
- SDK owns native integration, child counts, script read status, Lua stack cleanup and error copying.
  Client owns dispatch, lifetimes, diagnostics and the explicit `EnableUnsafeLuaExecution` opt-in.
  Existing record snapshots keep their nullable script field. Use `ITableDetailsClient.TryGetScript`
  to distinguish a missing script from a failed read.
- [Client #119](https://github.com/CheatEngineNet/CheatEngine.Client/pull/119) uses the pinned
  [SDK source](https://github.com/CheatEngineNet/CheatEngine.SDK/pull/133).
  [Candidate verification](CONTRIBUTING.md) exercises plugins and templates on .NET 11 and .NET 10.

## Release gates still open

Before publishing Client, verify a signed SDK containing `StructureCatalog` and
`LuaRuntimeOperation.TryExecuteChunk`, then update the package floor, hashes and locks.
The isolated candidate feed is for testing only. Follow [release qualification](RELEASING.md) for
the actual packages, including installation, activation, cleanup and reload. CE 7.7.0.10621 remains
**unverified for these changes**. The private fixture covers a subset of Q57 and scan paging.
It cannot qualify the entire matrix or remove an experimental diagnostic.

### Client 2 host integration

The [developer guide](CLIENT-GUIDE.md#choose-a-workflow) covers the Client 2 APIs. Each addition requires
evidence from its own scenarios before release qualification.

| Area | Client 2 support | Checks |
| --- | --- | --- |
| Host annotations and status | Disassembler comments, breakpoint inspection, speed and DBVM observations | Q49, Q50 |
| Record inspection | Typed child counts, script read status, offsets, grouping, record diagnostics and attachment metadata | Q51 |
| Symbols and instructions | Registered symbols, module checks, debugger observations, byte previews and decoded fields | Q52, Q53 |
| Value scans | Saved comparisons, progress samples and summaries on owned scanners | Q54 |
| Plugin events | Timers, hotkeys and record subscriptions | Q55 |
| Local debugging | An activation-owned Windows debugger session for a local development process | Q56 |
| Structure inspection | Source build only. Inspect field names, types, sizes and offsets in bounded pages | Q57 |

### Leaving experimental

These APIs remain experimental in Client 2.0.0. To remove an experimental diagnostic, every listed scenario
must pass on the exact host configuration without a waiver. See the [qualification gate](RELEASING.md#qualification-gate).
Until then, a minor release can change or remove an experimental API.

| Id | API | Scenarios |
|---|---|---|
| `CECLIENT5001` | Value scans (`IValueScanner`, `IValueScanDetailsSession`) | Q25, Q26, Q54 |
| `CECLIENT5002` | Target allocations (`IAllocationClient`) | Q30.a |
| `CECLIENT5003` | Single-instruction assembly and disassembly (`IAssemblyClient`) | Q32 |
| `CECLIENT5004` | Auto Assembler patches (`IAutoAssemblerClient`, registered by `EnableAutoAssemblerPatches()`) | Q35, Q44 |

### Benchmarks

The [hosted comparison](tests/CheatEngine.Client.LivePlugin.Qualification/README.md#value-scan-continuation-and-inspection-cost)
covers a two-field structure read through the SDK and Client on both CLR profiles (A24-26).
`tests/CheatEngine.Client.Benchmarks` still measures Client over in-process fakes.
Keep broader latency, startup and allocation measurements separate from this narrow sample.

## History

The [earlier milestone table](https://github.com/CheatEngineNet/CheatEngine.Client/blob/bd01fcec6512fc573ac2838025e896e6c99d9bda/ROADMAP.md#milestones)
is retained for old issue references. For current work, use the [changelog](CHANGELOG.md) and the
qualification gates above.
