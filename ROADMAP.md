# CheatEngine.Client Roadmap

**Updated December 26, 2026.** Client 2.0.0 with SDK 3.0.0 is the current published baseline. Outcome-based plan, not a delivery-date commitment. Implementation, validated build, published package and live-host qualification are different states. The older execution table below is historical; use the [current capability table](CLIENT-GUIDE.md#capability-status) and release evidence for present behavior.

## Current development priorities

Package semantic versions are independent of CE host file versions. SDK owns host-version references and native capability observations; Client consumes the released containing SDK artifact, and MCP consumes the exact reviewed SDK/Client pair. Do not copy separate version tables into runtime layers. Distinguish the declared minimum (7.7.0.10621 x64), latest recorded host reference (7.7.3.10978 x64), and the upstream release (the [official Patreon posted 7.7.3 on November 23](https://www.patreon.com/cheatengine/posts/cheat-engine-7-7-176197582)). A version match alone does not establish an executable hash, native ABI, .NET host runtime or feature qualification. Report unknown/newer builds as unverified. Keep .NET 11 default and the existing .NET 10 compatibility profile unless separately reviewed.

**Release qualification:** maintain evidence of exact host build, executable/script hashes, architecture, .NET runtime, package versions/hashes, test scenario and actual outcome. Verify the declared minimum and newest official builds separately, plus relevant intermediate builds when genuinely available; do not infer every build in the range from endpoint tests. Use fresh disposable Windows Sandbox/VM sessions and disposable development targets, not the owner's installed CE. Do not redistribute restricted CE binaries or automatically trust changed hashes. Driver/hypervisor-specific cases may require a separate suitable environment. Portable CI/fixtures, exact packaged-consumer tests, and live host qualification are separate gates; report skipped and unknown results truthfully.

| Priority | Work | Evidence / exit criteria |
|---|---|---|
| P0 | Plugin build and installation diagnostics | [Merged #117](https://github.com/CheatEngineNet/CheatEngine.Client/pull/117) added runtime identifier checks. [#118](https://github.com/CheatEngineNet/CheatEngine.Client/issues/118) adds optional host and shared-framework inspection to the read-only plugin doctor. The checks diagnose configuration and architecture. They cannot establish successful plugin loading. |
| P0 | Cross-version qualification | Reuse activation-scoped live qualification and isolated target harness. Test published SDK/Client packages on minimum and newest host builds, template build/install, activation/disable/re-enable, multiple plugins and runtime mismatch handling. Record exact package and host identity. |
| P1 | Read-only structure inspection | [Q57](tests/CheatEngine.Client.LivePlugin.Qualification/README.md#structure-inspection-and-paging) checks ordered definitions, page boundaries and cleanup. The draft uses [SDK #133](https://github.com/CheatEngineNet/CheatEngine.SDK/pull/133). Publishing requires a reviewed containing SDK and updated dependency floor first. |
| P1 | Template and workflow ergonomics | Improve generated plugin template, stable DI/module registration, actionable diagnostics, safe develop/build/reload workflow, docs and IntelliSense. Test a new plugin end-to-end from the published template and test cleanup before reload. |
| P1 | Mature experimental capabilities | Use [bounded continuations](CLIENT-GUIDE.md#page-through-value-scan-results) to prevent a page loop at the CE index limit. Retain the experimental diagnostics until their individual exact-host scenarios pass. See the table below. Preserve structured outcomes, target identity, stale-client checks and cleanup semantics. |
| P2 | Performance and release chain | Compare Client facade and direct SDK using real authorized fixtures; automate locked package restore and downstream compatibility before release; measure overhead, startup and allocation with stable benchmarks. |

## Operating boundary

SDK owns CE integration; Client owns developer-facing workflows. Independent reliability fixes need not wait for all SDK research. Source merged, package shipped, fixture passed and host qualified are separate gates.

## Client 2 release scope and ongoing work

Client 2 uses SDK 3. Follow the [migration guide](MIGRATION.md) when upgrading from Client 1.x.
New APIs can ship in a 2.x minor release. A new SDK major requires a new Client major under the
[versioning rules](README.md#versioning-and-compatibility).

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
| Structure inspection | Source candidate only. Inspect field names, types, sizes and offsets in bounded pages | Q57 |

### CheatEngine.SDK requests

The SDK now provides a typed child count and a status-bearing script read. Existing snapshots keep their
nullable script field. Use `ITableDetailsClient.TryGetScript` when read failures must be distinguished from absence.

The remaining request is a protected chunk execution service for caller-supplied Lua. Until then,
`UnsafeLuaClient` remains behind the explicit `EnableUnsafeLuaExecution` opt-in.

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

### Lua operations

Generated Lua operations take scalar inputs and return one result in 1.0 (`CECLUA1103`). The 1.1 implementation adds the Client-owned `LuaOptional<T>` contract over optional values supplied by CheatEngine.SDK: omitted arguments and absent results stay distinct from explicit `nil` and present values. Optional inputs form a trailing group; optional results use the SDK's `bool` binding with one trailing `out LuaOptional<T>` parameter. Ordinary scalar returns remain supported. SDK Lua values remain inside the generated adapter.

### Benchmarks

The [hosted comparison](tests/CheatEngine.Client.LivePlugin.Qualification/README.md#value-scan-continuation-and-inspection-cost)
covers a two-field structure read through the SDK and Client on both CLR profiles (A24-26).
`tests/CheatEngine.Client.Benchmarks` still measures Client over in-process fakes.
Keep broader latency, startup and allocation measurements separate from this narrow sample.

## Milestones

These milestones and epics are the pre-1.0 plan. Their ids stay stable for the issues that reference them; the [CHANGELOG](CHANGELOG.md) says what 1.0.0 shipped.

### Historical execution status (October 7, 2026)

Historical snapshot as of October 7, 2026; later Client 2 live results supersede this snapshot. "Shipped" below describes the 1.0.0 implementation; it does not assert live-host qualification. The live runner exists, but no committed run populates `HostQualificationEvidence.Recorded` yet.

| Work items | Status | Evidence or remaining work |
|---|---|---|
| CLI-001–003 | Shipped | Governance files, the runtime capability evidence model and the [1.0.0 changelog](CHANGELOG.md#100---2026-09-25). |
| CLI-004–006 | Shipped | Dispatcher failure mapping, invocation-scoped codec contexts and activation rollback; focused tests in `CheatEngine.Client.Core.Tests` and `CheatEngine.Client.Hosting.Tests`. |
| CLI-007–009 | Shipped, with documented SDK limitations | Typed SDK operations, failure provenance and target identity are adopted. The [SDK requests](#cheatenginesdk-requests) section tracks the remaining work. |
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
