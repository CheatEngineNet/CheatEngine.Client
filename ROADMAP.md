# CheatEngine.Client Roadmap

**Planning baseline: September 21, 2026; post-1.0 section written for the 1.0.0 release.** This is an outcome-based plan, not a delivery-date commitment. It does not imply product implementation, package publication, or live-host qualification.

## Operating boundary

SDK owns CE integration; Client owns developer-facing workflows. Independent reliability fixes need not wait for all SDK research. Source merged, package shipped, fixture passed and host qualified are separate gates.

## After 1.0.0

Version 1.0.0 was the first Client release. Nothing below has a date or breaks 2.x: a new public API arrives in a 2.x minor release, under the versioning rules of the [README](README.md#versioning-and-compatibility), and a new CheatEngine.SDK major means a Client 2.0.

### Client 2 host integration

The current source includes editable disassembler comments (Q49) and explicit read-only debugger,
breakpoint, speed and DBVM queries (Q50). [Client guide](CLIENT-GUIDE.md#edit-a-disassembler-comment)
covers the supported operations and the distinction between local review and signed release evidence.

### Historical 1.0 scope

1.0 has no public contract, not even a gated placeholder, for these Cheat Engine features, because no CheatEngine.SDK primitive owns them: timers; hotkeys; the debugger and breakpoints; the speed hack; target-memory and file hashing; DBVM; remote execution and DLL injection; pausing, resuming or creating a process, and attaching to the foreground process; assembly comments; detaching from a process. Additional domains require an SDK primitive with clear ownership, cleanup and failure handling, plus live Client scenarios.

### CheatEngine.SDK requests

| Request | What the Client needs it for | Until then |
|---|---|---|
| A child-count getter on `MemoryRecord` | `MemoryRecordStateSnapshot.ChildCount` from a typed SDK getter | `TableClient` reads the `Count` property through the untyped `CEObject.TryGetProperty`, the one `AwaitingSdkPrimitive` entry of the architecture ratchet, because `MemoryRecord.TryGetChild(int)` cannot tell an index out of range from a failed read |
| A read status for the `Script` of a memory record | `MemoryRecordContentSnapshot.Script` that tells a record without a script from a failed read | `null` covers both, and a failed `Script` read does not fail the snapshot |
| A protected chunk-execution service | Caller-supplied Lua under the SDK's protection | `UnsafeLuaClient` stays the permanent entry of the ratchet, behind the `EnableUnsafeLuaExecution` opt-in |

### Leaving experimental

Each experimental id leaves experimental once every scenario its capability requires succeeds on the exact host tuple, without a waiver ([RELEASING](RELEASING.md#qualification-gate)). An id lifted before 1.0.0 ships stable in 1.0.0; an id still experimental then is lifted in a 2.x minor release, and until that release its API can change or be removed in a minor release.

| Id | API | Scenarios |
|---|---|---|
| `CECLIENT5001` | Value scans (`IValueScanner`) | Q25, Q26 |
| `CECLIENT5002` | Target allocations (`IAllocationClient`) | Q30.a |
| `CECLIENT5003` | Single-instruction assembly and disassembly (`IAssemblyClient`) | Q32 |
| `CECLIENT5004` | Auto Assembler patches (`IAutoAssemblerClient`, registered by `EnableAutoAssemblerPatches()`) | Q35, Q44 |

### Lua operations

Generated Lua operations take scalar inputs and return one result in 1.0 (`CECLUA1103`). The 1.1 implementation adds the Client-owned `LuaOptional<T>` contract over optional values supplied by CheatEngine.SDK: omitted arguments and absent results stay distinct from explicit `nil` and present values. Optional inputs form a trailing group; optional results use the SDK's `bool` binding with one trailing `out LuaOptional<T>` parameter. Ordinary scalar returns remain supported. SDK Lua values remain inside the generated adapter.

### Benchmarks

The facade-versus-direct-SDK comparison (audit item A24-26) is deferred: `tests/CheatEngine.Client.Benchmarks` measures the Client over in-process fakes, and comparing a Client operation with the same direct CheatEngine.SDK call needs a hosted Cheat Engine.

## Milestones

These milestones and epics are the pre-1.0 plan. Their ids stay stable for the issues that reference them; the [CHANGELOG](CHANGELOG.md) says what 1.0.0 shipped.

### Current execution status

Source status as of October 7, 2026. "Shipped" below describes the 1.0.0 implementation; it does not assert live-host qualification. The live runner exists, but no committed run populates `HostQualificationEvidence.Recorded` yet.

| Work items | Status | Evidence or remaining work |
|---|---|---|
| CLI-001–003 | Shipped | Governance files, the runtime capability evidence model and the [1.0.0 changelog](CHANGELOG.md#100---2026-09-25). |
| CLI-004–006 | Shipped | Dispatcher failure mapping, invocation-scoped codec contexts and activation rollback; focused tests in `CheatEngine.Client.Core.Tests` and `CheatEngine.Client.Hosting.Tests`. |
| CLI-007–009 | Shipped, with documented SDK limitations | Typed SDK operations, failure provenance and target identity are adopted. The three SDK requests above remain outstanding. |
| CLI-010–012 | Shipped; live composition evidence pending | SDK Lua registration leases, recursive public boundaries and activation-local DI exist. Multi-plugin host behavior still needs the live run. |
| CLI-013–015 | Shipped | Bounded AOB results, memory batch effect outcomes and typed table/symbol workflows have focused managed tests. |
| CLI-016–017 | Implemented, experimental | Value-scan sessions, allocation leases and Auto Assembler patch leases exist; their scenarios above must pass before experimental ids are lifted. |
| CLI-018–019 | Deferred; removed from 1.0 scope | Debugger/subscription adapters and public event streams need owned SDK primitives. The [1.0 removals](CHANGELOG.md#removed) deliberately remove the earlier placeholder contracts; CLI-019's historical prerequisite row is not a claim that an event source is ready. |
| CLI-020–021 | Shipped | Fluent terminal contracts and stale-client/local-process semantics have implementation and focused tests. |
| CLI-022–023 | Shipped; host deployment evidence pending | Package-consumer, template and deployment-closure checks exist. Actual Cheat Engine loading and coexistence remain a separate gate. |
| CLI-024 | Partly implemented; host evidence pending | The qualification runner and fake-port benchmarks exist. Committed live receipts, hosted Client-versus-SDK measurements and published performance budgets remain outstanding. |

The 1.1 release line adds optional Lua operations, and package validation uses the published 1.0.0 baseline. The [1.1.0 changelog](CHANGELOG.md#110---2026-10-16) records its release scope; package publication is verified through NuGet separately. Qualification and hosted benchmarks remain separate tasks; no receipt or performance result is inferred from a build, package check or fake-port benchmark.

| Phase | Outcome | Exit evidence |
|---|---|---|
| CLI-M0 | Governance and capability truth | Public status separates implementation, artifact, host qualification and policy. |
| CLI-M1 | Reliability and activation integrity | No-target, retained-codec and construction-rollback tests match production semantics. |
| CLI-M2 | SDK boundary adoption | Built-in integration delegates to shipped SDK contracts with preserved outcomes. |
| CLI-M3 | Modules and public API boundaries | Generated public contracts contain no raw state/owner escape; activation/module lifetime tested. |
| CLI-M4 | Workflow and fluent correctness | Cardinality, partial effects, budgets and fluent names are truthful and documented. |
| CLI-M5 | Evidence-gated advanced workflows | Only workflows with target/ownership/cleanup evidence are enabled. |
| CLI-M6 | Packaging and developer readiness | Clean consumer/template/deployment/live results independently recorded. |

## Epics and implementable work

### CLI-E01 — Governance and capability truth
Maintain the developer-facing support model and evidence-linked execution plan.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-001 — Reconcile Client audit evidence with source and consumed packages | P1 | Refinement and evidence; no declared issue blocker |
| CLI-002 — Separate capability implementation, host evidence, and policy | P1 | CLI-001 |
| CLI-003 — Adopt Client governance, roadmap, and issue-to-PR workflow | P1 | Refinement and evidence; no declared issue blocker |

### CLI-E02 — Immediate reliability corrections
Repair classified failures, retained contexts, and partial activation cleanup independently of broad SDK expansion.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-004 — Align expected process failures with production dispatcher semantics | P1 | Refinement and evidence; no declared issue blocker |
| CLI-005 — Expire memory-codec contexts after each invocation | P1 | Refinement and evidence; no declared issue blocker |
| CLI-006 — Complete all activation rollback stages and preserve original errors | P1 | Refinement and evidence; no declared issue blocker |

### CLI-E03 — SDK contract adoption
Replace duplicated built-in CE interpretation with the actual containing SDK artifacts.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-007 — Replace built-in CE Lua declarations with SDK semantic operations | P1 | SDK-008, SDK-023 |
| CLI-008 — Preserve SDK failure provenance and partial effect information | P1 | SDK-007, SDK-023 |
| CLI-009 — Bind Client workflows to authoritative SDK target identity | P1 | SDK-010, SDK-011, SDK-023 |

### CLI-E04 — Modules, public boundaries, and activation composition
Keep application extensibility safe without leaking raw SDK state or duplicating registration mechanisms.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-010 — Use SDK registration leases for generated Lua modules | P1 | SDK-009, SDK-022, SDK-023, CLI-006 |
| CLI-011 — Enforce recursive public and generated API type boundaries | P1 | Refinement and evidence; no declared issue blocker |
| CLI-012 — Specify activation-local DI and multi-plugin composition | P2 | CLI-006, SDK-005 |

### CLI-E05 — Memory, scan, and table workflows
Preserve cardinality, partial effects, limits and target consistency across friendly APIs.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-013 — Make AOB cardinality and result budgets truthful | P1 | SDK-014, SDK-023, CLI-008, CLI-009 |
| CLI-014 — Report memory batch effects and cancellation milestones | P1 | SDK-013, CLI-008, CLI-009, CLI-005 |
| CLI-015 — Adopt typed record and symbol commands with safe workflow policy | P1 | SDK-021, SDK-023, CLI-008, CLI-009 |

### CLI-E06 — Qualified advanced workflow adoption
Enable scan, allocation, patch and event workflows only after their specific lower-layer gates.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-016 — Adopt qualified SDK value-scan sessions | P2 | SDK-015, SDK-023, CLI-009, CLI-002 |
| CLI-017 — Adopt target-bound allocation and patch leases | P1 | SDK-011, SDK-017, SDK-023, CLI-009, CLI-008 |
| CLI-018 — Define gated debugger and subscription workflow adapters | P2 | SDK-018, SDK-019, CLI-019, CLI-009 |

### CLI-E07 — Developer experience and bounded observation
Define coherent lifetime, reader, completion and discoverability policies.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-019 — Bound event consumers and specify stream completion | P2 | Refinement and evidence; no declared issue blocker |
| CLI-020 — Standardize fluent terminals and supported workflow examples | P2 | CLI-002, CLI-013 |
| CLI-021 — Unify stale-client and local-process operation semantics | P2 | Refinement and evidence; no declared issue blocker |

### CLI-E08 — Package, deployment, and release readiness
Validate actual packages, external consumers, deployment sets and measured end-to-end behavior.

| Work item | Priority | Prerequisites |
|---|---|---|
| CLI-022 — Validate minimum SDK artifacts and public compatibility | P1 | SDK-023, CLI-007, CLI-010, CLI-011 |
| CLI-023 — Verify coherent deployment sets and external plugin inheritance | P2 | CLI-022 |
| CLI-024 — Publish end-to-end qualification and performance budgets | P2 | CLI-022, CLI-023, SDK-024 |

## Execution notes

A phase is an outcome grouping, not a global lock. A research task can proceed while an unrelated reliability fix ships. The graph specifies technical prerequisites; it does not estimate capacity. Before Client adoption, identify a package containing every required SDK primitive even when a prior SDK minimum-contract release is already complete.

Create a branch only when a leaf is ready. Keep SDK and Client PRs separate; publish the containing SDK artifact before declaring dependent Client behavior supported. Parent issue closure is never inferred from a single child PR.
