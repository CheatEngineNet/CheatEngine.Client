# CheatEngine.Client.Tests

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/)**

## Context

This is the consumer-facing smoke suite for the `CheatEngine.Client` meta-package project. It validates the public
graph that a plugin author receives through the recommended top-level package.

## Why this project exists

The meta-package must expose functional Client namespaces and fluent entry points without forcing consumers to know
the internal package layout. It must also keep SDK ownership wrappers and raw Lua handles behind the Client boundary.

## How it helps improve CheatEngine.Client

The smoke tests compile against the assembled consumer graph and inspect selected public contracts for prohibited
handle types. They catch accidental dependency omissions, namespace regressions, and public leakage of `LuaState`,
`LuaRef`, `CEObject`, `Owned<T>`, `MemScan`, or `FoundList` before package smoke tests run.

The suite is activation-independent. `PackageConsumptionSmokeTests` consumes the exact package directory supplied
through `CHEATENGINE_CLIENT_PACKAGE_SOURCE`, validates the template package, and builds isolated consumers. It does
not replace Core lifecycle tests or the opt-in live validation required for host-dependent capabilities such as value
scans.

`PackageConsumptionSmokeTests` carries the traits `Category=PackageConsumption` and `Qualification=Q40`. The CI
Release leg points `CHEATENGINE_CLIENT_PACKAGE_SOURCE` at the packages it uploads, and without it a CI run fails
instead of packing its own. Locally, without the variable, the tests pack the repository into a temporary feed.
`PackagedClientFeedFixture` restores and builds everything once, from folders outside any repository, with an isolated
NuGet global packages folder and package source mapping (`CheatEngine.Client*` from the local feed only, everything
else from nuget.org unless the pinned SDK candidate feed is selected). Every fact writes its evidence (package, bridge and hash values) to the test output, which the
TRX report keeps. The facts prove that:

- `SevenPackagesAndFiveSymbolPackagesAreProduced`, `EveryClientPackageSharesOneVersion` and
  `InterClientDependenciesRequireTheExactCoPackedVersion`: the seven packages share one MinVer version, the five
  packages with build output carry a symbol package with PDBs, and each package depends on exactly the frozen set of
  Client packages at exactly the co-packed version (`[X.Y.Z]`, not the `X.Y.Z` minimum NuGet writes by default);
- `SdkFacingPackagesDeclareThePinnedSdkRange`: Abstractions, Core and Hosting declare the pinned `CheatEngine.SDK`
  range with frozen asset exclusions, and no other package depends on the SDK directly;
- `HostingPackageShipsOnlyTheGeneratorAssemblyAsAnalyzer` and `PackedAssembliesCarryTheMajorMinorAssemblyVersion`;
- `PackedReadmesContainNoRelativeLinks` and `EveryPackageNamesTheRepositoryCommitAndLicense`: nuget.org pages link
  absolutely, and each package names the repository commit, MIT, the project and the changelog;
- `SymbolPackagesCarrySourceLinkToTheRepositoryCommit` and `EveryPackageEmbedsAnSpdxSbomDescribingItsOwnIdentity`;
- `PackedTemplateReferencesTheCoPackedClientAndThePinnedSdk`,
  `PackedTemplateProjectDiffersFromTheRepositoryTemplateOnlyByStampedVersions` and
  `TemplatePackageInstallsListsAndUninstallsAsync`;
- `IsolatedConsumerResolvesClientPackagesOnlyFromTheLocalFeed`: the Client packages come from the tested directory and
  `CheatEngine.SDK` from nuget.org with the content hash of the reviewed SDK identity hardcoded in
  `PackagedClientFeedFixture` (shared-contracts.md §2.4);
- `IsolatedConsumerDeploysTheCompleteClosureWithThePackagedBridge` and
  `InstantiatedTemplateBuildsTheCompleteDeploymentClosure`: plugin, `.deps.json`, `.runtimeconfig.json`, Client and
  SDK assemblies and the native bridge (hash equal to the packed one) sit side by side, in the output and in the
  deployment folder (audit A04-09);
- `IsolatedConsumerDepsJsonRecordsPackagesWithoutWorkspacePaths`: `.deps.json` records the packages, with the SDK
  library carrying the NuGet content hash of the lock (measured, audit A21-02), and no workspace path;
- `InstantiatedTemplateReferencesTheSdkDirectly` (audit A04-10) and
  `PackagedClientPluginWithoutDirectSdkReferenceReportsCECLIENT001Async`;
- `PluginReferencingTheNextSdkMajorReportsCECLIENT017Async`: a plugin that references directly, next to the packed
  Client, the pinned `CheatEngine.SDK` re-versioned to the major of the pin's upper bound fails its build with
  `CECLIENT017`, both as a prerelease (inside the declared range, no NuGet warning) and as a stable release (NU1608);
  `CheatEngineClientAllowUnsupportedSdk=true` turns the error into a warning;
- `PluginReferencingAnSdkBelowTheDeclaredRangeFailsRestoreAsync`: a plugin that references a re-versioned
  `CheatEngine.SDK` below the declared range fails its restore with NU1605 (package downgrade).

These are package-level results (fixture level C2); a Cheat Engine host run of Q40 is a separate qualification.
`PackageSourceResolutionTests` has no category, so both CI legs check the package source rules.

`TemplateInstantiationTests` (`Category=PackageConsumption` and `Qualification=Q40`, same fixture and serial
collection, package-level results too) proves what `dotnet new ceplugin` generates from the packed template, beyond
the smoke build above:

- `PackedTemplateCarriesItsGitIgnoreAndNoLockFile`: the package carries the `.gitignore` and no `packages.lock.json`,
  and its project restores with a lock file;
- `InstantiatedTemplateLockFileRecordsThePinnedSdk`: the instance's lock file records the pinned `CheatEngine.SDK` with
  its content hash, the co-packed `CheatEngine.Client`, and the `Microsoft.NET.ILLink.Tasks` that the .NET SDK adds;
- `TemplateDerivesDistinctPluginNamesAndLuaGlobalsFromTheProjectNameAsync` and
  `DifferentProjectNamesCanDeriveTheSameLuaGlobalAsync`: the plugin name and Lua status global that each of a set of
  project names derives, six distinct globals, and names that derive the same global;
- `TemplateRestoresWithALockFileUnlessNoRestoreIsPassedAsync`: the restore post action writes the lock file (it finds
  the fixture's `NuGet.Config` above the temporary directory), and `--no-restore` leaves the project unrestored;
- `TemplateNameWithoutOutputCreatesTheNameFolderAsync`: `--name` without `--output` creates the name's folder;
- `InstantiatedTemplateBuildsWithWarningsAsErrorsUnderTheRepositoryCodeStyleAsync`: an instance builds with warnings as
  errors, code style enforcement, the repository `.editorconfig` and its pinned `AnalysisLevel`, and the same build
  refuses a style violation (`IDE0161`), so those rules are in effect.

`ReadmeSnippetCompilationTests` (`Category=PackageConsumption`, same fixture and serial collection) reads the README
that each packed package publishes, and the repository README, and compiles every `csharp` block of one README as one
plugin project against the packed Client: the documented `CheatEngine.Client`, `CheatEngine.SDK` and
`Microsoft.Extensions.Configuration.Json` references (the last at the version the packed template stamps), `Nullable`,
`ImplicitUsings` and warnings as errors, with the Hosting plugin profile checks when a block declares a
`[CheatEnginePlugin]` type. Each block is written to `README.L<line>.cs`, so a compiler error names the README line of
its block. `TheUmbrellaReadmeShowsACompiledPlugin` keeps a compiled plugin on the `CheatEngine.Client` page.
`EveryDocumentedPackageReferenceNamesTheCompiledVersion` proves that every `PackageReference` a README writes names the
version its blocks compile against (`X.Y.Z` for `CheatEngine.Client`, the SDK pin, the template's
`Microsoft.Extensions.Configuration.Json` version), and `TheUmbrellaReadmeDocumentsEveryPluginProjectReference` that
the `CheatEngine.Client` page writes all three references. The code block rules themselves (`ReadmeCodeBlocks`: a C#
block is labelled `csharp`, a `csharp nocompile` block carries `<!-- nocompile: reason -->` on the line above it) are
proven on fixed Markdown by `ReadmeCodeBlocksTests`, which has no category.

`ConsumerDiagnosticsTests` (`Category=PackageConsumption`, same fixture and serial collection) restores and builds, for
each case, a plugin project that consumes the packed packages and breaks one rule of the Hosting plugin profile, and
proves that the build fails with that rule's diagnostic and no other `CECLIENT` error: `CECLIENT002` (a plugin that
references `CheatEngine.Client.Hosting` instead of `CheatEngine.Client`), `CECLIENT005` (`net10.0-windows`),
`CECLIENT006` (C# 13), `CECLIENT007` (x86), `CECLIENT008` (the SDK entry point turned off without the manual bootstrap
acknowledgement), and the deployment prerequisites `CECLIENT011` (no `.deps.json`), `CECLIENT012` (no
`.runtimeconfig.json`), `CECLIENT013` (no `CheatEngine.SDK.dll` in the output) and `CECLIENT015` (no Lua bridge), each
of which leaves the deployment folder empty. `CECLIENT001` and `CECLIENT017` are the smoke facts above; the
repository test `ConsumerDiagnosticCatalogTests` keeps every emitted code, its help link and the Hosting README table
equal.

`SymbolPackagesCarrySourceLinkToTheRepositoryCommit` expects Source Link URLs of
`https://raw.githubusercontent.com/CheatEngineNet/CheatEngine.Client/<commit>/`, which the .NET SDK derives from the
`origin` remote of the checkout that packs. CI checks out this repository, so it holds there; a local run in a clone
whose `origin` is a fork or a local path produces other URLs or none, and fails that fact.

`BuildGuardTests` run the repository's MSBuild guard targets against real projects with overridden global properties,
without restoring or building: `CommittedPinPassesTheSdkGuardAsync`, `NextMajorPinFailsWithCHEATENGINECLIENT9016Async`
and `PrereleaseSdkPinFailsWithCHEATENGINECLIENT9016Async` prove that the consumed `CheatEngine.SDK` pin cannot move to
the next major or to a prerelease package, and that such a pin never produces a package (the pack guard refuses it
with `CHEATENGINECLIENT9016` too). `RoslynPinDriftFailsWithCHEATENGINECLIENT9020Async` proves that the Roslyn pin of the
packed Lua generator cannot drift from its declared floor, and `LockstepGuardAcceptsMinVerAndRefusesEveryOtherVersionSourceAsync`
that a package version comes from MinVer only (`CHEATENGINECLIENT9019`). `SbomGuardRefusesAPackWithoutTheSbomAsync` proves
that a package cannot be packed without its SPDX SBOM (`CHEATENGINECLIENT9021`), and
`ShippingProjectWithoutTrimReferenceVerificationFailsWithCHEATENGINECLIENT9008Async` that a shipping project cannot be
packed with the trim-compatibility verification of its references (`VerifyReferenceTrimCompatibility`, IL2125) turned
off.

The SDK versions that these guard cases, the `CHEATENGINECLIENT9050` pin-drift case of
`ConsumedSdkIdentityEmbeddingTests` and the two re-versioned SDK facts above probe are derived from
`eng/CheatEngineSdk.props` (`Infrastructure/SdkPin.cs`), so they keep testing the same boundaries when the pin moves.

Two metadata suites read the built Client assemblies with `System.Reflection.Metadata`. `Architecture/` is the
ADR-01 ratchet. It freezes the direct Lua-stack and SDK-owner usages, the `[LuaGlobal]` inventory, and the absence of
native imports, and it rejects Client logging that could carry user data (Q46). A new debt entry fails the suite. When a
debt entry disappears, it must be deleted from its frozen list in the same change, so the lists only shrink. `SdkContract/` holds the Q48 consumer contracts against the consumed CheatEngine.SDK (the pin). It checks the shared
SDK type allowlist, the committed consumed-surface inventory, and the compile-only `SdkApiUsage` map. Both suites are
activation-independent and run in the Debug and Release test legs.

## Live qualification

`LiveQualification/` is the sandboxed Cheat Engine runner: C# test code, no script and no extra package. A live fact
builds plugins from the packed Client packages, loads them into a private copy of the selected Cheat Engine x64 profile and
drives them against a disposable gtutorial target. Live facts carry `Category=LiveQualification` and a `Session=S0`..`S6`
trait and share the serial collection `Live qualification`. Both CI legs and every local gate exclude them by trait. They
are never skipped: without the opt-in they fail at once with the instructions below, and they also fail when `CI=true`.

One session runs in this order:

1. `HostProcessGuard` refuses to start while a `cheatengine-*`, `Cheat Engine` or `gtutorial*` process runs, or while
   another debug output listener (DebugView) owns `DBWIN_BUFFER`.
2. `CheatEngineInstallation` verifies the source installation without writing to it: the matching SHA-256 and file version of
   `cheatengine-x86_64.exe` (minimum 7.7.0.10621, `9727076D…`, or newest 7.7.3.10978, `396AFC3B…`), its AMD64
   machine (read with `PEReader`) and the hashes of `gtutorial-x86_64.exe` (`2DABEFFD…`) and `gtutorial-i386.exe`
   (`9131B1CA…`). It fingerprints the host executable and the `autorun` folder before the run and again after it.
3. `SandboxLayout` creates `<run root>/<yyyyMMddTHHmmssZ>-<4 hex>/`. `CheatEngineRegistryGuard` then protects the user
   state before anything can change it:
   - it takes a recursive snapshot of `HKCU\Software\Cheat Engine` (every value name, type and raw data, every subkey)
     into `<run>/hkcu-backup.json`, reads it back, and copies `%APPDATA%\Cheat Engine` to `<run>/appdata-backup/` with
     its listing in `<run>/appdata-backup.json`; a value type it cannot restore exactly stops the session;
   - it writes the crash marker `<run root>/registry-restore-pending.json`, naming those backups, before staging
     any temporary settings. Every session refuses a populated plugin list before writing backups or launching CE;
   - after the session it deletes the key tree, recreates it from the snapshot and proves it equal, does the same for
     the folder, and removes the marker only after both are verified;
   - a marker found when a session begins means a previous run crashed: the guard restores and verifies that run's
     backup first, then fails the new run with an explanation. If that restore fails, the marker stays and the message
     names the backups to restore by hand.

   The guard only accepts `HKCU\Software\Cheat Engine` with `%APPDATA%\Cheat Engine`, or a test scratch key
   `HKCU\Software\CheatEngine.Client.Tests\<guid>` with a temporary folder. The installation is then copied to
   `<run>/ce` and verified again.
4. `PluginBundleBuilder` compiles the harness sources in an isolated consumer outside any repository, against the
   packed `CheatEngine.Client` of `CHEATENGINE_CLIENT_PACKAGE_SOURCE` and `CheatEngine.SDK` from the selected SDK feed
   (`PackagedClientFeedFixture`), and deploys the complete closure under `<run>/sessions/<session>/plugins/`
   for the recorded sessions.
5. `TargetLauncher` starts the sandbox's gtutorial after checking its hash, and records its process id, start time and
   modules; no `speedhack`, `allochook`, `luaclient`, `vehdebug` or `dbk` module may appear in it (Q45).
6. `AuthorizationManifestWriter` writes the `ce77-live-probe-v1` manifest: the pinned host, the target's process id and
   hash, `disposable`, and an expiry at most 25 minutes ahead. The harness gate (`QualificationAuthorization`, compiled
   into this project) accepts it, and it accepts nothing longer than 30 minutes. For fault scenarios the writer also
   writes `liveprobe.fault.json` next to the plugin.
7. `LuaDriverScript` generates `<run>/ce/autorun/zz_cheatengine_client_qualification.lua`: a `createTimer` state machine
   on the main thread, one step per tick, each under `pcall`. It waits for the main form, opens the target, loads the
   plugin and waits for its exports. Each step appends `R<TAB>step<TAB>ok|error|notexecuted<TAB>%q` to the transcript.
   S2 and S5 drive their own plugin transitions. Only the S0 spike prompts for manual changes, with a 90-second
   timeout. At the end the driver clears the test address list, writes `DONE` and calls `closeCE()`.
8. `DebugOutputCapture` owns the DBWIN objects (4096-byte section, `DBWIN_BUFFER_READY` and `DBWIN_DATA_READY`) and keeps
   only the Cheat Engine process's messages (`DebugOutputBuffer`).
9. `HostProcessGuard` starts `<run>/ce/cheatengine-x86_64.exe` directly, never the launcher, with an environment
   stripped of `DOTNET_*`, `MSBUILD*`, `TESTINGPLATFORM*`, `VSTEST*` and every inherited `CHEATENGINE_*`,
   `CE_SDK_LIVE_PROBE_*` and `CECLIENT_QUALIFICATION_*` value. It adds only the session's `CE_SDK_LIVE_PROBE_*` and
   `CECLIENT_QUALIFICATION_*` inputs and `CHEATENGINE_SDK_IDENTIFY_ON_ENABLE=1`. A session that exceeds 10 minutes is
   closed, then killed, and marked `TimedOut`. A `finally` always stops Cheat Engine and the target and restores the user
   state.
10. `TranscriptParser` decodes the transcript (Lua `%q` escapes). `ReceiptLedger` writes `receipts.jsonl`
    (`cheatengine-client-qualification-receipt/v1`): the run directory becomes `<run>`, and a receipt that still holds
    a local path, the user name or the machine name is refused. `QualificationSummaryWriter` writes `summary.json`
    (`cheatengine-client-qualification-summary/v1`): the package, SDK, host and target tuple with the
    `qualifiedSourceDigest`, one verdict per scenario and capability derived from the receipts (NotExecuted unless every
    check passed or one failed), and `registryRestored`. A missing session or check, duplicate receipt or level mismatch
    cannot qualify a scenario. The summary identifies the missing session or check. Changing the SDK, host or Client
    package identities requires a new run.

`QualifiedSourceDigest` binds evidence to the shipping sources. It is the SHA-256 of a `sha256sum`-style manifest (one
`<sha256>  <path>` line per input, ordinal order) over `src/**` (including generators, template content and lock files),
`Directory.Build.*`, `Directory.Packages.props`, `eng/*.props` and `global.json`. For older checkouts, the digest
also covers `libs/**`, `source-generators/**` and `templates/**`. Each file is hashed with CRLF
normalized to LF. It excludes `*.md`, `PublicAPI.*.txt`, `AnalyzerReleases.*.md` and `HostQualificationEvidence.cs`, and
skips what `.gitignore` excludes (`bin`, `obj`, `artifacts` and tool folders). The same source file is compiled into
`CheatEngine.Client.Repository.Tests`, whose evidence tests recompute it; a change to any input after a recorded run
requires a new run.

`LiveSandboxSpikeTests` (`Session=S0`) is the spike: it loads the harness on gtutorial-x86_64, calls `status`, `runtime`
and `capabilities(1)`, inspects the settings form, asks the operator to disable and enable the harness, and closes Cheat
Engine, then requires the user state restored, the source installation unchanged and no process left.
S0 remains a separate manual experiment. Spike receipts are never committed.

Use a dedicated qualification profile with an empty plugin list. For S2 and S5 the guard first backs up
the registry and roaming settings. It stages disabled `Plugins64` rows only for the expected DLLs under
that session's deployment directory and refuses to replace an existing list. The private CE driver matches
each DLL to exactly one row, applies the change in Settings and checks the exported Lua function.
The guard restores the profile when the session ends.

Each session has a test class from [LiveSessionS1Tests](LiveQualification/LiveSessionS1Tests.cs) to
[LiveSessionS6Tests](LiveQualification/LiveSessionS6Tests.cs) and shares the [session runner](LiveQualification/LiveSessions.cs).
The classes retain their `Session=S1` to `S6` filters and one `Qualification` trait per scenario.
`SessionPlans` describes setup and driver steps, `ScenarioCatalog` maps scenarios to capabilities and release requirements,
and `ScenarioEvaluators` provides one C# evaluator per check.

- **S1**, the x64 core on gtutorial-x86_64, with the Auto Assembler opt-in, a table root below the session directory and
  the lifecycle sink: identity (Q05), bundle identity (Q40), the capability probe (Q45), round trips (Q20, Q21), the
  partial batch (Q33), `setPointerSize(4)` then 8 (Q31), target facts and instructions (Q32), AOB scans (Q27–Q29), value
  scans (Q25, Q26), an allocation (Q30.a), Auto Assembler patches (Q35), temporary disassembler comments (Q49),
  explicit debugger and host status queries (Q50), tables (Q34), a symbol lease (Q16.b), worker
  admission (Q19), the 2^53 marshalling rule (Q21) and logs (Q46). Q55 sends a brief synthetic F24 keypress
  to verify callback delivery. Close applications with a global F24 binding before running S1. Q56 verifies
  a temporary write breakpoint on the fixture buffer, cleanup, pause, resume and detach.
  [Q57](../CheatEngine.Client.LivePlugin.Qualification/README.md#structure-inspection-and-paging) requires an
  empty global structure list and checks a temporary two-field definition, page boundaries and cleanup.
  After verifying the private copy, S1 moves
  its optional `ceshare.lua` out of autorun to isolate the native table loader. Q34 changes an unsaved description,
  reloads the file and verifies that the saved description returns. CE Share integration is outside this check.
- **S2**, lifecycle and faults, without the Auto Assembler opt-in and with the `ModuleOnDisabling` fault: the policy
  refusal (Q44), reactivation epochs (Q05), expiration of a retained function (Q16) and cleanup (Q43).
  For Q06 the driver disables the harness and uses `loadPlugin` for one failed enable. It requires a nil
  result, no active export and an ordered ledger showing the failed attempt immediately before recovery.
  The driver restores the disabling fault before reactivation.
- **S3**, target identity on two gtutorial-x86_64 instances: an allocation, a scan session and a patch on A, then
  `openProcess(B)` (each lease has ended with a `RefusedTargetChanged` release that requires manual recovery, and a
  release attempt on B returns that refusal again without any Cheat Engine call), back on A (the refused leases stay
  ended; a new allocation releases), and a copy opened as a file (no allocation or scan session,
  `TargetIdentityUnavailable`, a `FileAsProcess` runtime snapshot and a range-filtered file header at offset zero). Each process Cheat Engine selects is the one the Client reports
  next, with a later selection epoch (Q26, Q28, Q30.a, Q32, Q35). Q30.b, the reuse of a process id, cannot be produced
  on demand and stays NotExecuted (waivable, plan A12). A test proves that every driver step is read by a check or is
  reviewed setup.
- **S4**, the x86 target gtutorial-i386: bitness 4, an address above 4 GiB refused, the x86 module scan and instruction
  profile (Q21, Q28, Q32). WOW64 can report the executable twice. The fixture uses the already loaded x86
  `kernel32.dll` and its matching on-disk header so module resolution must still be unambiguous.
- **S5a** and **S5b**, coexistence in two load orders (A, then the SDK 1.x neighbour, then B; and the neighbour, A, B):
  Q09, Q10 and Q16. The neighbour is a plain CheatEngine.SDK 1.x plugin generated in a temporary consumer
  (`NeighbourPluginSource`) that reports its identity as booleans only.
- **S6**, the template instantiated from the packed Templates package as `QualTemplatePlugin`, bundled and loaded (Q40).

The sessions share a package feed. Each bundle build uses a fresh consumer directory, even when two sessions
load the same plugin. Before closing the private host, the driver removes the test records and reports the
remaining count. The `clear-address-list` receipt requires an observed count of zero. A missing step, Lua error
or nonempty list fails that check even if the driver writes `DONE`.

The release gate is Q09, Q10, Q40, Q43, Q44, Q45 and Q46 on the host, plus Q48 in CI (`SdkConsumerContractTests`). The
sessions share one run directory, one `receipts.jsonl` and one `summary.json`, rewritten after each session. Stay at the workstation during live runs.
A missing toggle stays NotExecuted. A driver error or the wrong observed state fails the check. Q43 requires
the lifecycle sink to show a disable. The Q05 identification check reads the `CheatEngineSdkIdentification` line
that CheatEngine.SDK 3.1.0 writes through its debug output sink. A live fact fails when a check fails or the workstation
is not left as it was; a NotExecuted check is recorded, never turned into a pass. Run one session with the opt-in above
and `--filter-trait Session=S1` (up to `S6`). Run all the recorded sessions with
`--filter-trait Category=LiveQualification --filter-not-trait Session=S0`, the command `RELEASING.md` gives: it leaves
out the S0 spike, whose receipts are never committed.

For a **local SDK 3 review build**, follow [Build from source](../../MIGRATION.md#build-from-source) through the
Client pack step. Keep that PowerShell session and use the two feeds below in place of the published-package
restore, build and pack commands. Use an x64 Cheat Engine host configured for .NET 11. The template runs on
its default target. S5 builds the legacy neighbour in its own SDK 1.0.0 cache.

```powershell
$env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = "$review/client"
$env:CHEATENGINE_SDK_PACKAGE_SOURCE = "$review/sdk"
$env:CHEATENGINE_CLIENT_TEST_LOCKS = "$review/locks"
```

A review run records `tuple.sdk.reviewCandidate = true`. It can demonstrate host behavior, but release claims
require the reviewed, signed SDK. Close the private feed session before testing a published release.

For **published SDK verification**, run from the repository root with Cheat Engine, every gtutorial and DebugView closed.

```powershell
$env:CheatEngineSdkSourceMode = 'false'
dotnet restore CheatEngine.Client.slnx --locked-mode
dotnet build CheatEngine.Client.slnx -c Release --no-restore
dotnet pack CheatEngine.Client.slnx -c Release --no-build -o artifacts/nuget
$env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = (Resolve-Path artifacts/nuget).Path
$env:CHEATENGINE_CLIENT_LIVE_QUALIFICATION = 'I_AUTHORIZE_CE77_LIVE_PROBES_ON_A_DISPOSABLE_TARGET'
dotnet test --project tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj -c Release --no-build --filter-trait Session=S0
Remove-Item Env:CHEATENGINE_CLIENT_LIVE_QUALIFICATION
Remove-Item Env:CheatEngineSdkSourceMode
```

Optional inputs: `CHEATENGINE_CLIENT_LIVE_QUALIFICATION_CE_DIRECTORY` (default `C:/Program Files/Cheat Engine`, only
ever read) and `CHEATENGINE_CLIENT_LIVE_QUALIFICATION_RUN_ROOT` (default
`%LOCALAPPDATA%/CheatEngine.Client.LiveQualification/runs`, refused inside the repository or the installation). Each
run keeps its directory, sandbox included, for inspection; delete old runs by hand.

The runner's decisions are unit-tested in both CI legs, without starting anything: `LiveQualificationOptInTests` (the
opt-in, CI refusal, required packages, run root placement, the command above, and that every live fact is serial,
traited and never skipped), `CheatEngineInstallationTests` (fake files: hashes, machine, version, sandbox copy,
fingerprint, run directories), `AuthorizationManifestTests` (the harness gate and fault switch accept what the runner
writes), `LuaDriverScriptTests` (the reviewed driver text), `TranscriptParserTests`, `ReceiptLedgerTests`,
`QualificationSummaryWriterTests`, `DebugOutputBufferTests` (process id filter and ANSI decoding),
`HostProcessGuardTests` (blocking process names, the sandbox environment, injected modules),
`LiveSandboxSessionTests` (the S0 receipts derived from a transcript and the workstation checks), `ScenarioCatalogTests`
(every scenario has checks in the sessions it names, the release gate and the capability map are covered, each live
fact carries its scenario traits), `SessionPlanTests` (the reviewed step order of every session, harness calls only,
only staged fixture rows toggled, every step a check reads exists), `EvaluatorTests` (every kind of check on canned
evidence, passing and failing), `NeighbourPluginSourceTests` (the generated SDK 1.x neighbour, compared by hand once
with the SDK's published 1.x quick start and never read from the SDK repository), and the serial
`RegistrySnapshotTests` and `RegistryRecoveryTests`. The last two write the registry, but only a test-owned scratch key
`HKCU\Software\CheatEngine.Client.Tests\<guid>` and a temporary folder standing for `%APPDATA%\Cheat Engine`; they delete
the scratch key afterwards, and its parent `HKCU\Software\CheatEngine.Client.Tests` once it is empty. They never open
`HKCU\Software\Cheat Engine`. `RegistrySnapshotTests` round-trips every value type through the backup and restore and
proves which keys the guard accepts; `RegistryRecoveryTests` proves the neutralized session state, the verified restore,
the restore on dispose, the crash marker recovery that fails the next run, the marker kept while a restore does not
verify, and the removal of a `%APPDATA%` folder the session created. `QualifiedSourceDigestTests` proves that a CRLF and an
LF checkout hash the same, that the input and exclusion lists are exactly the plan's, that content and path changes move
the digest while excluded files never do, and, running `git ls-files`, that every tracked input is enumerated and no file
git ignores is.

## Run

From the repository root:

```powershell
dotnet test --project .\tests\CheatEngine.Client.Tests\CheatEngine.Client.Tests.csproj --configuration Release --filter-not-trait "Category=LiveQualification"
```

Without `CHEATENGINE_CLIENT_PACKAGE_SOURCE`, that run packs the repository itself. To test the exact packed files, as
the CI Release leg does:

```powershell
dotnet build CheatEngine.Client.slnx --configuration Release
dotnet pack CheatEngine.Client.slnx --configuration Release --no-build --output ./artifacts/nuget
$env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = (Resolve-Path ./artifacts/nuget).Path
dotnet test --project ./tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj --configuration Release --no-build --fail-skips on --filter-not-trait "Category=LiveQualification"
```

Without the package consumption tests (the CI Debug leg):

```powershell
dotnet test --project ./tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj --configuration Debug --no-build --fail-skips on --filter-not-trait "Category=PackageConsumption" --filter-not-trait "Category=LiveQualification"
```

Both CI legs, and every command above, exclude the live qualification tests (`Category=LiveQualification`) by trait:
they start a sandboxed Cheat Engine and run only on a maintainer workstation that opts in.
