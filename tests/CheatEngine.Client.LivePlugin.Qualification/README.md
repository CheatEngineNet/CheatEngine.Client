# CheatEngine.Client.LivePlugin.Qualification

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/)**

## Context

The Client qualification harness: a real `CheatEngineClientPlugin`, composed like an application, whose Lua functions
run exact-host (C3/C4) Client scenarios one step at a time and return one JSON observation per call (schema
`cheatengine-client-qualification-observation/v0`). The live qualification runner of `CheatEngine.Client.Tests`
(section [Live qualification](../CheatEngine.Client.Tests/README.md#live-qualification)) loads it into a sandboxed copy
of Cheat Engine 7.7 and turns those observations into receipts. CI compiles it through the solution so that it never
rots; it is **never packed, never a test module and never loaded by CI**.

## Why this project exists

A C1 success never counts as a C3 success (audit `analyses/20`). The Client needs a plugin that exercises its own public
API on the exact host, with the exact CI packages, to produce Client receipts: plugin lifecycle and rollback (Q05, Q06,
Q43), worker admission (Q19), memory codecs (Q20, Q21, Q33), value scans (Q25, Q26), AOB scans (Q27–Q29), allocations
(Q30.a, Q30.b), runtime, target and instruction facts (Q31, Q32), tables and symbols (Q16.b, Q34), Auto Assembler
patches (Q35), capabilities (Q44, Q45), logs (Q46) and the Lua marshalling rules of CRIT-07. The SDK harnesses cannot
stand in for it: they do not go through the Client.

## How it helps improve CheatEngine.Client

- **Client API only** (ADR-01). Every Cheat Engine interaction goes through `ICheatEngineClient` (its
  `IPatternScanner.ScanDetailed` included) and the services the activation registers. Cheat Engine-level setup
  (opening the target, allocating the scratch region, changing the pointer size, redefining a symbol, destroying a
  record) belongs to the session's driver, which the runner generates from its session plan.
- **Honest observations.** An observation is bounded and redacted by construction: failures are written as their kind,
  operation and host effect only, address lists as their count and first and last eight entries, and any text that
  looks like a local path is replaced. The harness checks its own criteria where the Client API allows it (for example
  `checks.filterExact` of a module scan compares it with the unfiltered scan) and records the raw facts next to them.
- **Lifecycle record.** Cheat Engine never unloads a managed plugin, so the harness keeps a bounded ledger of every
  enable, module stage, rollback and cleanup (stage names and exception types only) that `status()` reports after a
  re-enable.

The harness files that do not touch Lua (`Harness/`) are compiled into
[`CheatEngine.Client.LivePlugin.Qualification.Tests`](../CheatEngine.Client.LivePlugin.Qualification.Tests/README.md)
and tested there.

## Safety boundary

- **Qualification gate** (`Harness/QualificationAuthorization.cs`, fail-closed, re-implemented from the SDK LiveProbe
  gate, so one runner-written manifest authorizes any harness). A mutating function runs only when the process variable
  `CE_SDK_LIVE_PROBE_ACKNOWLEDGEMENT` holds the exact phrase, `CE_SDK_LIVE_PROBE_AUTHORIZATION_FILE` names a
  `ce77-live-probe-v1` manifest that is valid for at most 30 minutes and marks its target disposable, the host process is
  the pinned `cheatengine-x86_64.exe` 7.7.0.10621 (SHA-256 and file version), and the declared target is alive with the
  declared image hash. The runner's `AuthorizationManifestWriter` writes that manifest for every session.
- **Target check.** A mutating function also requires the process the Client observes to be exactly the authorized
  target; the gate never authorizes Cheat Engine itself. Two narrower scopes exist (`MutationScope`), still behind the
  gate: `OwnedResource` only releases a lease the harness created on the authorized target, after a target change too,
  because what the Client does then (refuse to free anything in another process) is what S3 observes; and
  `FileAsProcessTarget` runs only while Cheat Engine targets a file opened as a process, where no process exists, to
  check that the Client creates no allocation or scan session there (anything created by mistake is released at once
  and reported).
- **Write guard** (`Harness/QualificationWriteGuard.cs`). Writes go only into the scratch region the driver allocated
  (`alloc(cheatengine_client_qualification_scratch,4096)` with `registersymbol`) and `target_declare` verified through
  the Client inspection API (a committed, private, writable region that holds 4096 bytes). Every written range must lie
  inside it; the original bytes are read first and restored (the value-scan marker slot when its session is released,
  in the authorized target only). The partial-batch scenario writes one element at `0x10` on purpose, an address of
  the never-mapped first 64 KiB. Allocations and Auto Assembler patches write nothing through the harness: Cheat Engine
  allocates their memory in the authorized target, and the harness releases them.
- **Fault switch** (`Harness/QualificationFaultSwitch.cs`). The runner writes `liveprobe.fault.json`
  (`ce77-live-probe-fault-v1`) next to the plugin for a session with a fault stage, and removes it when the session plan
  says so. It is read once per enable and honored only when the gate allowed the run: `Configure`,
  `ModuleOnEnabled`, `ModuleOnDisabling`, `ResourceCleanup` or `ModuleOnDisablingAndResourceCleanup`.
- **Log sink** (`Harness/CapturingLoggerProvider.cs`). It records category, event id, level and message template of
  every event (Debug included), never the formatted message, and counts the events whose formatted text carries a
  declared scenario value, a target address or the script marker (Q46). The plugin also composes the Hosting host log
  provider (`AddCheatEngineHostLog`, message templates only), so the Cheat Engine debug output that Q46 reads carries
  the templates of the events the host log admits (`Information` and above by default).
- **Session inputs** (`Harness/QualificationInputs.cs`). The runner's `CECLIENT_QUALIFICATION_*` variables are honored
  only when the gate allowed the run: `CECLIENT_QUALIFICATION_ENABLE_AA=1` composes `EnableAutoAssemblerPatches()` (Q35;
  without it `aa_patch` is refused and Q44 observes the policy refusal), `CECLIENT_QUALIFICATION_TABLE_ROOT` is the one
  allowed table root (Q34), and `CECLIENT_QUALIFICATION_LIFECYCLE_FILE` names the lifecycle receipt sink
  (`Harness/QualificationLifecycleSink.cs`, Q43): every lifecycle record entry and the template of every captured log
  event is appended there, so the runner reads what a disable did after the last Lua call, the operator's or the one at
  `closeCE`. Each enable starts with its `configure` entry, which names the fault the switch selected.

## Lua functions

Every name starts with `cheatengine_client_qualification_`. A function marked **yes** changes the target or Cheat Engine
state and runs only behind the gate and the target check (`QualificationScenarios.RunMutating`).

| Function                                                 | Mutating                  | Scenarios          | Returns                                                                                              |
|----------------------------------------------------------|---------------------------|--------------------|------------------------------------------------------------------------------------------------------|
| `status()`                                               | no                        | Q05, Q06, Q40, Q43 | Gate and fault decisions, plugin id, epoch, activation count, assembly identities, bridge SHA-256, lifecycle ledger |
| `runtime()`                                              | no                        | Q31, Q32, Q45      | Process id first; backend, architecture, bitness and configured pointer size; host version, OS and Cheat Engine bitness |
| `capabilities(probeOnly)`                                | no                        | Q44, Q45           | State and evidence gates of every Client capability; with 0, the policy refusal of each opt-in capability |
| `target_declare(symbolName)`                             | yes                       | Q20, Q21, Q33, Q34, Q16.b | The verified scratch region, or why it was refused                                           |
| `aob(pattern, moduleName, maxResults, cancelAfterMs)`    | no                        | Q27, Q28, Q29, Q46 | Route, scope, host outcome, route reason, failure kind, bounded matches, metrics, zero-result and exactness checks |
| `memory_roundtrip(kind, symbolName)`                     | yes                       | Q20, Q21, Q46      | Bytes, strings, 32/64-bit boundaries or an address above 4 GiB written, read back exactly, restored  |
| `memory_batch_partial(symbolName, invalidAddress)`       | yes                       | Q33, Q46           | Requested, completed and failed index, effect state, read-back confirmation                          |
| `table_create(symbolName)`                               | yes                       | Q34                | The created record id                                                                                |
| `table_probe()`                                          | no                        | Q34                | Whether the remembered record id is refused or answered by another record                            |
| `symbol_register(name, symbolName)`                      | yes                       | Q16.b              | The Client symbol lease                                                                              |
| `symbol_release(name)`                                   | yes                       | Q16.b              | Whether the lease released its registration                                                          |
| `symbol_state(name)`                                     | no                        | Q16.b              | The lease and what the name resolves to now                                                          |
| `logs()`                                                 | no                        | Q46                | Captured templates and event ids, and the sensitive-data hit count; never a formatted message        |
| `value_scan(action, symbolName, value)`                  | yes, except `state`       | Q25, Q26           | Session state, result count and whether the scratch marker is found; the decimal tolerance cases     |
| `allocation(action, name, size)`                         | yes, except `state`       | Q30.a, Q30.b       | The lease, its region through the inspection API, and every release outcome                          |
| `assembly_comments(symbolName)` | yes | Q49 | Edit only an empty scratch annotation, check Unicode and restore the slot. The receipt contains no text. |
| `host_status()` | no | Q50 | Query the idle debugger and breakpoint list, speed factor and DBVM status. Only the query outcomes are recorded. |
| `instructions(symbolName)`                               | yes                       | Q32                | Assembled bytes of a fixed list and both jump encodings, and a disassembly round trip in the scratch |
| `aa_patch(action, variant)`                              | yes, except `state`       | Q35, Q44           | Check result, the patch lease or the failure, whether its symbol resolves, and its release outcome   |
| `worker_admission(action)`                               | `start`                   | Q19                | `"pending":true`, then the marshalled call and the refused direct registration from the worker      |
| `table_save(fileName, outsideRoot)`                      | yes                       | Q34                | Whether the table was saved below the table root, or refused outside it                              |
| `table_load(fileName)`                                   | yes                       | Q34                | Whether the table was loaded (which ends every earlier record id)                                    |
| `integer_echo(value)`                                    | no                        | CRIT-07            | The integer CheatEngine.SDK marshalled                                                               |
| `address_echo(address)`                                  | no                        | CRIT-07            | The address CheatEngine.SDK marshalled                                                               |

`memory_roundtrip` kinds: `bytes-with-nul`, `utf8-multibyte`, `utf16-text`, `utf16-with-nul`, `int32-minus-one`, `uint32-max`,
`int64-limits`, `address-above-4gib`.

Q20 exercises Cheat Engine's string operations with `utf8-multibyte` and `utf16-text` (`textSource=HostString`).
The host can stop at an embedded NUL. The separate `utf16-with-nul` case uses the Client byte operations for an
eight-byte UTF-16LE field (`textSource=Utf16Bytes`). It compares every byte and decodes the returned bytes to check
the entire `A\0Bé` value, including the suffix. Each case must restore the original bytes.

`runtime()` reports the pointer size Cheat Engine is configured with as the Client exposes it
(`configuredPointerSize.exposedByClient: true`, with `bytes` and `differsFromBitness`): the Q31 driver changes it with
`setPointerSize` and restores it, and the harness never derives it from the target bitness. A fact the Client reports as
unknown is written as `null`. For a file opened as a process, process refresh must return
`TargetIdentityUnavailable` with a completed observation. A separate runtime snapshot must report
`FileAsProcess`. Only this combination permits the two file-specific refusal probes on the authorized run.

`aob()` names the route that ran (`route.scope`, `route.hostOutcome`, `route.reason`,
`route.targetIdentityVerified`) and every metric of `PatternScanMetrics`. A global scan that finds nothing is
indeterminate (`checks.globalZeroIsIndeterminate`: `IndeterminateHostResult` with the host outcome `NoResult`); a
bounded scan that finds nothing is a factual empty result (`checks.boundedZeroIsNoMatches`). Truncation is proven by the
Client's own counts (`checks.truncationExplicit`), and the harness holds no copy of the Client's copy cap.
In S3 the driver uses the fixture-only selector `@file-header` to request the inclusive start range [0, 0].
The file has no mapped module. The result must contain only the header at offset zero, with the managed filter
and an unverified target identity.

`value_scan` actions: `first` and `next` write the int32 marker `value` into its scratch slot and scan the scratch region
for it, `reset`, `state`, `release` (also after a target change), `decimals` (Q25: the probe 3.14159 written as a float
and a double must be found by the texts of `FromSingle`/`FromDouble` with 5, 2 and 0 decimals and must not be found by
3.2 or 3.15, under either rule that fits Cheat Engine's `rtRounded` documentation; the 3-decimal text 3.142 is recorded
without an expectation, because ordinary rounding finds the probe with it and the documented range, which reaches only
half a unit above the text, does not) and `create-unidentified` (a file opened as a process). `allocation` actions: `allocate`, `state`, `release` and `allocate-unidentified`. `aa_patch` actions: `check`,
`apply` (variant `benign`: an allocation and a registered symbol that its `[DISABLE]` section unregisters and frees;
variant `failing`: a write to an undefined label), `state` and `release`. The driver selects every target through
Cheat Engine itself (`openProcess`), never through the Client, so a patch always applies to a process that Cheat Engine's
own selection chose.

`worker_admission` never blocks Cheat Engine's main thread: `start` returns at once, and the worker's marshalled call
completes while the driver polls `result`. The probe module of the direct registration
([module](QualificationWorkerProbeModule.cs) and [functions](QualificationWorkerProbeFunctions.cs)) is never added to the activation.
Its global must stay absent.

`integer_echo` and `address_echo` exist for CRIT-07: CheatEngine.SDK's marshallers accept an integer exactly and refuse a
float from 2^53 on with a Lua error, which the driver records.

`capabilities(0)` is the Q44 observation: without `EnableAutoAssemblerPatches` the activation registers no
`IAutoAssemblerClient` (and without `EnableUnsafeLuaExecution` no `IUnsafeLuaClient`), so no call can reach Cheat Engine,
and the capability reports a `Missing` policy gate. The harness only reads the capability evidence and resolves the
service; it makes no other call. This departs from the plan's Q44, which asked to observe a `NotStarted` refusal with no
host call: without the opt-in there is no client to call, so the Client's own refusal (a policy refusal with
`NotStarted`, before any port call, when a composition without the opt-in reaches `AutoAssemblerClient`) is proven at
C1 only, by `AutoAssemblerClientTests` in `CheatEngine.Client.Core.Tests`. The live receipts state what they observed:
the missing service and the `Missing` policy gate.

## Structure inspection and paging

S1 creates a temporary definition in an empty global structure list. Q57 calls
`cheatengine_client_qualification_structure_inspection()`. It verifies the catalog,
then reads a four-byte counter at offset zero and a byte flag at offset eight in
separate one-element pages. The next page must be empty. The driver removes its
definition and checks the global list independently. A missing service, a wrong
offset, a repeated page or a leaked definition fails the scenario.

On 2026-12-26 the focused Q57 steps passed in a disposable offline Windows Sandbox
on CE x64 7.7.3.10978 with .NET 11.0.1 and .NET 10.0.15. The gate checked the
[host and tutorial identities](../CheatEngine.Client.Tests/LiveQualification/CheatEngineInstallation.cs).
The host and three approved vendor scripts matched the [SDK fixture inputs](https://github.com/CheatEngineNet/CheatEngine.SDK/blob/ca4ad2c50596b9f301e5258bad22c5a8701eb0a2/tests/CheatEngine.SDK.LivePlugin/README.md#verify-structure-inspection).
This was a private candidate run of the Q57 subset. It does not replace S1, the minimum
host run, or the release qualification ledger.

| Private input for that run | SHA-256 |
| --- | --- |
| Local SDK from SDK #133, repacked by `New-SdkCandidate.ps1` | `4D665D46FB6CDAAA92A1174A1D18B66C8CEC447583F9239430D06282D3035DFC` |
| Client 2.0.1-alpha.0.2 | `01F4D7379330291B58FF050C08362C75EC642EFE54FC7D50BD1644D81EB1FF95` |
| Client.Core 2.0.1-alpha.0.2 | `3C61289BBF44831890798113A91D2E14B7D7EF8D46966511EF34F55EE1D6E3AD` |

The SDK candidate reuses the configured package number inside an isolated test feed.
Do not put that feed in a normal NuGet configuration or publish its contents.

### Value scan continuation and inspection cost

On the same host and runtimes, a separate local probe used the packaged harness
with a disposable x64 test program. The program pinned one 4 KiB integer array with
the same marker at offsets 16 and 128. The probe checked the authorized process
identity, limited the scan to that array, requested one result at a time, and
verified both offsets, the final null continuation and a complete session release.
Both runtime profiles passed. Q57 also passed again with these packages. This
focused probe is separate from the full Q25, Q26 and Q54 scenarios.

| Input | SHA-256 |
| --- | --- |
| Local SDK candidate | `2B786E1DF0E1C4F487ADA0CCA1973AB06600844E9836284A921B34449F3D1D2A` |
| Client 2.0.1-alpha.0.2 | `86956388036D20E67498F42DD59689FB629FC55C8254648E4FB87FF4EBDD4AA1` |
| Client.Abstractions 2.0.1-alpha.0.2 | `4C706B7E3981BD1A8FE2AC24FCFB31D1DDDE5D04664B9621D937EF9624A35DC7` |
| Client.Core 2.0.1-alpha.0.2 | `BC02C11816D045A632194C66FE54412C52A19E4B942EAD6DE5950961196F617A` |
| Test program executable | `32BD54578F19C5A46B56BF41D98C5122335AE64842964E298F399B35003FCF91` |
| Test program assembly | `D83D68C727D6447FAE4F1F7D0F87D94AE5546E8E16F80BFD6260C01E9DEFAF02` |
| Probe plugin, .NET 11 | `BAE5AAC1074AAB9F20E9D6A88DA28F1D5490007E20B9C7562BFA393B76D09124` |
| Probe plugin, .NET 10 | `C9920E955FB5CDC86FAAE2F91D9E4F3B2041BC5FE66AB6D3E514F8F759184E3E` |

For the Q57 definition, the same local probe read both fields in one call.
The SDK reused the caller's two-element array. Client returned an immutable
page from the resolved service. Each path warmed up for 200 calls, then ran
seven alternating batches of 200 calls, checking the second field offset.
The table reports median batch time per call using `Stopwatch` and managed
bytes per call using `GC.GetAllocatedBytesForCurrentThread`.

| Runtime | SDK time | Client time | SDK bytes | Client bytes |
| --- | ---: | ---: | ---: | ---: |
| 11.0.1 | 58.72 µs | 83.99 µs | 216 | 688 |
| 10.0.15 | 61.28 µs | 92.46 µs | 216 | 712 |

Sandbox scheduling varied considerably between batches. These figures describe a
two-field read on this setup only. They are unsuitable as release thresholds or
as a comparison of runtime versions.

## Run

CI builds the project with the solution; nothing runs it. To see the complete deployment closure the Hosting targets
produce from this source graph:

```powershell
dotnet build .\tests\CheatEngine.Client.LivePlugin.Qualification\CheatEngine.Client.LivePlugin.Qualification.csproj -c Release -p:CheatEnginePluginOutputPath=<folder>
```

A host run never uses that build. The sandboxed runner of `CheatEngine.Client.Tests` (section
[Live qualification](../CheatEngine.Client.Tests/README.md#live-qualification)) compiles the same sources again outside
the repository against the exact packed Client packages and the pinned CheatEngine.SDK 2.0.0 from nuget.org, and loads
them into a private copy of Cheat Engine, only on an explicit opt-in and never in CI. It compiles `QualificationAuthorization`
and `QualificationFaultSwitch` in, so the manifest and fault switch it writes are proven against this harness's own
parsers.
