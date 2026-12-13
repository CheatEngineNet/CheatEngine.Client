# Contributing to CheatEngine.Client

Thanks for contributing. CheatEngine.Client is a Windows x64 library targeting .NET 11 and .NET 10 for in-process Cheat Engine 7.7 plugins,
built on the pinned `CheatEngine.SDK` Git submodule. Keep changes focused, preserve existing patterns, and update the documentation
and tests that describe the behavior you change.

## Prerequisites

- Windows x64
- .NET SDK 11.0.101 exactly, as pinned in [`global.json`](global.json), and .NET SDK 10.0.405 for the
  compatibility build and .NET 10 tests. Check both versions with `dotnet --list-sdks`.
- PowerShell 7.4 or later, to run the CI checks locally (actionlint, zizmor, the lock-file check)
- Git

## Build and test

`src/` contains the package facade, five runtime projects, the Lua source generator and the template package.
For source builds, `eng/CheatEngineSdk.props`
resolves the SDK runtime projects together. The packaged Hosting guard checks the same paths when a plugin
references source projects. Keep both layouts covered by `SdkSourceBuildTests` and `SourceConsumerProfileTests`
until all supported SDK checkouts use `src/`. See the [developer guide](CLIENT-GUIDE.md#building-with-an-sdk-source-checkout).

Run these commands from the repository root before every commit. Restores are locked: they fail when a project's
dependencies no longer match the committed source locks in `eng/locks/source/`.

```powershell
git submodule update --init --recursive
dotnet restore CheatEngine.Client.slnx --locked-mode
dotnet build CheatEngine.Client.slnx -c Debug --no-restore
dotnet test --solution CheatEngine.Client.slnx -c Debug --no-build --fail-skips on --filter-not-trait "Category=PackageConsumption" --filter-not-trait "Category=LiveQualification"
dotnet build CheatEngine.Client.slnx -c Release --no-restore
```

The test command is the one of the CI Debug leg: it runs every test except the package consumption tests
(`Category=PackageConsumption`) and the live qualification tests (`Category=LiveQualification`); the Release build
also builds the submodule graph. Normal PR CI tests both configurations without package consumption. A skipped test fails the run: an environment-dependent test is fixed or
deleted, never skipped. The live qualification tests start a sandboxed Cheat Engine, so every command here, like CI,
excludes them by trait; run without that filter, they fail with the instructions of their opt-in (see
[Live qualification](#live-qualification)).

### .NET 11 compatibility lane

The default build uses .NET SDK 11.0.101. CI installs .NET SDK 10.0.405 alongside it and
runs `pwsh -NoProfile -File eng/dotnet11/Verify.ps1 -SdkCandidate` on Windows. The switch builds an isolated package from
the SDK gitlink. Release verification omits it and requires the signed SDK from NuGet. The lane restores and builds
both source and production package graphs, runs portable tests, publishes and runs the Native AOT probe,
packs the production graph and checks package and template consumption. The template defaults to a `net11.0` plugin.
Use `--framework net10.0` for a .NET 10 host.
Two isolated applications restore and run the packed Client on `net10.0` and `net11.0`. Live host checks are separate.

The Client runtime libraries ship both targets. A .NET SDK 10 source build selects only `net10.0`.
SDK 11 uses the [additional locks](eng/locks/net11) for multi-target projects and SDK-specific tools.
The SDK submodule selects its own locks. Before regenerating locks, follow the private feed setup below.
Run `pwsh -NoProfile -File eng/Update-NuGetLocks.ps1` under both SDKs. To reproduce the compatibility job in a
disposable checkout, copy
[`eng/dotnet10/global.json`](eng/dotnet10/global.json) over the root pin and repeat the restore and Debug checks.
Keep the SDK 11 pin in the commit. The lock refresh workflow generates a patch for both SDKs.

### Updating the SDK dependency

For source builds, review the candidate from SDK `main` and advance the gitlink at `externals/CheatEngine.SDK`.
Inspect the upstream changes and record the exact commit in the Client pull request. Run the locked restore and
the source build and tests above. Regenerate the source-mode locks in `eng/locks/source/` if the graph changed.
When Client starts or stops using an SDK API, review the inventory diff reported by `SdkConsumerContractTests`
and update `ConsumedSdkSurface.cs` and the compile-only `SdkApiUsage.cs` map as needed.
For a new major version, test the matching package pin with a local candidate until the signed SDK ships.

NuGet and package-consumption tests belong to production release validation. The release workflow enables
`production-packages` and requires the exact packages it packs to pass consumption checks. Before preparing a release,
update the separate SDK NuGet pin to a published version containing every API used by Client, then validate this graph:

```powershell
$env:CheatEngineSdkSourceMode = 'false'
dotnet restore CheatEngine.Client.slnx --locked-mode
dotnet build CheatEngine.Client.slnx -c Release --no-restore
dotnet pack CheatEngine.Client.slnx -c Release --no-build -o artifacts/nuget
$env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = (Resolve-Path artifacts/nuget).Path
dotnet test --solution CheatEngine.Client.slnx -c Release --no-build --fail-skips on --filter-not-trait "Category=LiveQualification"
Remove-Item Env:CHEATENGINE_CLIENT_PACKAGE_SOURCE
dotnet restore tests/CheatEngine.Client.AotProbe/CheatEngine.Client.AotProbe.csproj --locked-mode
dotnet publish tests/CheatEngine.Client.AotProbe/CheatEngine.Client.AotProbe.csproj -c Release --no-restore -o artifacts/aot-probe
./artifacts/aot-probe/CheatEngine.Client.AotProbe.exe
Remove-Item Env:CheatEngineSdkSourceMode
```

Without `CHEATENGINE_CLIENT_PACKAGE_SOURCE`, the package consumption tests pack the repository themselves, which is
slower.

They include the template smoke tests: they install the packed `CheatEngine.Client.Templates` package in an isolated
template home, run `dotnet new ceplugin --dry-run`, instantiate the template into a temporary directory outside the
repository, restore it against the packed Client packages and nuget.org only, and build it in Release configuration.
They check that the generated project references the co-packed `CheatEngine.Client` version and the pinned
`CheatEngine.SDK` directly, and that the build output holds the complete deployment closure next to the plugin. They
also check that the package carries the `.gitignore` and no lock file, that the restore's lock file records the pinned
`CheatEngine.SDK` content hash and the SDK-added `Microsoft.NET.ILLink.Tasks`, that `--no-restore` leaves the project
unrestored, which plugin name and Lua global each of a set of project names derives (two names that derive the same
global included), that `--name` without `--output` creates the name's folder, and that an instance builds with warnings
as errors under this repository's `.editorconfig`, code style enforcement and analysis level. To run only the project
that holds them, after the pack above:

```powershell
$env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = (Resolve-Path artifacts/nuget).Path
dotnet test --project tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj -c Release --no-build --fail-skips on --filter-not-trait "Category=LiveQualification"
Remove-Item Env:CHEATENGINE_CLIENT_PACKAGE_SOURCE
```

### Parser fuzz properties

`AobPatternPropertyTests` runs three bounded FsCheck properties in the normal Debug and Release test suites, with
1,000 generated cases per property. They check arbitrary UTF-16 against an independent pattern grammar, preserve
byte/wildcard positions through normalization, and reject injected malformed characters. FsCheck is test-only;
these checks do not load Cheat Engine or qualify native matching behavior.

```pwsh
dotnet test --project tests/CheatEngine.Client.Abstractions.Tests/CheatEngine.Client.Abstractions.Tests.csproj -c Debug --filter-class "*AobPatternPropertyTests" --report-trx --results-directory artifacts/test-results/fuzz --fail-skips on
```

Failures include FsCheck's seed and shrunk counterexample. Preserve both when investigating, replay with FsCheck's
`Config.WithReplay`, and add the minimal failing input as a named regression case. Keep arbitrary input out of test
display names so control characters and unpaired surrogates cannot corrupt test report identities.

### Lock files

Never edit a `packages.lock.json` by hand, and never let an IDE restore rewrite them. After a dependency change,
regenerate the affected projects one at a time, on Windows, with the SDK of `global.json`, no IDE open on the working
tree: `dotnet restore <project> --force-evaluate`. Restore the three live-plugin coexistence fixtures first if they are
affected: they stay outside Central Package Management and keep version 1 lock files, and a solution-level
`--force-evaluate` restore rewrites them into the Central Package Management shape. Never run
`dotnet restore CheatEngine.Client.slnx --force-evaluate` for that reason.

Commit the regenerated files on their own, as `Regenerate lock files after <reason>`. On a rebase conflict in a lock
file, take either side and regenerate it again; never merge a lock file by hand. The `Lock files` CI job runs
`dotnet restore CheatEngine.Client.slnx --locked-mode`: it is the real guard, because `--locked-mode` fails outright
when a committed `packages.lock.json` no longer matches its project graph, and does not notice a hand-edited resolved
version.

For SDK or package updates, run `pwsh -File eng/Update-NuGetLocks.ps1` from the repository root on Windows.
While the signed SDK identity is pending, create the private SDK feed once with SDK 11 and reuse it for both restores.
Run the following in a fresh PowerShell session before running the lock script.

```powershell
$review = [IO.Directory]::CreateTempSubdirectory('SdkReview-').FullName
./eng/dotnet11/New-SdkCandidate.ps1 -OutputDirectory $review -PackageOnly
$env:RestoreConfigFile = "$review/NuGet.Config"
$env:NUGET_PACKAGES = "$review/cache"
```

Local packages have per-build hashes. The workflow excludes changes that only replace one local SDK hash with
another from its suggested patch. For a deliberate SDK change, review the new hash and update the identity checks
and package documentation together. Start a fresh session to restore the public packages once the SDK ships.

The **Generate NuGet lockfile patch** workflow runs on changes to dependency manifests or SDK pins.
It also keeps the standalone plugin template's `Microsoft.Extensions.Configuration.Json` version in sync with the central pin.
If the run produces a `nuget-lockfiles` artifact, review `nuget-lockfiles.patch`, apply it to the same checkout with
`git apply`, and commit the changes. The workflow prepares an artifact with read-only permissions. Required CI checks
still validate the committed dependency graph.

### The consumed CheatEngine.SDK

Ordinary builds consume the SDK submodule. Review its changes, check out the intended commit, regenerate affected
source locks one project at a time, and commit the gitlink together with those locks. Parent workspaces can select
another SDK checkout as described in the README; standalone CI always uses the committed submodule.

Production releases consume exactly one `CheatEngine.SDK` package, pinned in the single reviewed source
[`eng/CheatEngineSdk.props`](eng/CheatEngineSdk.props): never write an SDK version literal anywhere else. There is no
script for the bump; the props file's own header documents the procedure, all of it in one pull request: update
`CheatEngineSdkVersion`, update the reviewed identity literals it names
(`tests/CheatEngine.Client.Tests/Packaging/PackagedClientFeedFixture.cs`,
`tests/CheatEngine.Client.Repository.Tests/LockFiles/LockFileTests.cs`) and the identity the three install guides state
to the new package's hashes, regenerate every `packages.lock.json` (coexistence fixtures first, one project at a time),
and update the SDK version named in prose (`SdkPinTests.ProseMentionsOfTheConsumedSdkEqualThePin` lists the files).
`CHEATENGINECLIENT9016`, `9017` and `CECLIENT017` guard the pin at build and consumption time. Moving to another SDK
major is a migration of the Client, not a dependency bump: the props file's "Major migration" checklist lists what else
it changes.

### NuGet audit and build guards

NuGet audits every package, direct and transitive, from the `low` severity up:

- high (`NU1903`) and critical (`NU1904`) advisories fail every restore and build;
- low and moderate advisories (`NU1901`, `NU1902`), an unavailable audit source (`NU1900`) and `NU1905` stay warnings in
  ordinary builds;
- `-p:AuditPipeline=true` turns every audit code into an error, for a stricter local or ad hoc CI run.

To accept one advisory, add `<NuGetAuditSuppress Include="<advisory URL>"/>` with a comment that gives the
justification and an expiry date. Never suppress an advisory on the release path. Never lower the policy itself:
`CHEATENGINECLIENT9030` refuses an analysis level other than the pinned `10.0-recommended`, `CHEATENGINECLIENT9031`
refuses a weakened audit (off, a mode other than `all`, a level other than `low`, or `NU1903`/`NU1904` in `NoWarn` or
`WarningsNotAsErrors`), and `CHEATENGINECLIENT9032` refuses a project without a lock file or outside Central Package
Management (the coexistence fixtures excepted).

## Continuous integration

Pull requests run `Pull request CI`, pushes to `main` run `Main CI`, and version tags run `Release`; all three call the
reusable `ci.yml` through a job named `CI`. There is no merge queue. One check is required on a pull request, and no
other:

- `CI / Gate` requires Sonda to pass on pull requests, pushes to `main`, and manual CI runs. The release workflow
  omits Sonda and tests the production packages. The Gate summary lists every required job and its result.

Drafts do not run CI until they are marked ready for review, so `CI / Gate` stays pending. CodeRabbit's automatic
review still checks the pull request title and the changelog rule of [Pull request conventions](#pull-request-conventions)
on every push, including on drafts, but it is advisory: it never blocks a merge (see [`.coderabbit.yaml`](.coderabbit.yaml)).

| Check (`CI / ...`)             | Runner         | What it does                                                                                                                    |
|--------------------------------|----------------|-----------------------------------------------------------------------------------------------------------------------------------|
| `Build and test (Debug)`       | `windows-2025` | Locked restore, build, one `dotnet test --solution` run with coverage (package consumption and live qualification tests excluded by trait) |
| `Build and test (Release)`     | `windows-2025` | Locked restore, source build, benchmark discovery and portable tests. Production releases additionally pack and validate the exact package set and embedded SBOM. |
| `Native AOT publication probe` | `windows-2025` | Publishes and runs `tests/CheatEngine.Client.AotProbe`: trim and Native AOT compatibility of the Client graph, not a Cheat Engine load |
| `Sonda / Analyze` | `ubuntu-24.04` | Enforces the new-code quality gate using Cobertura from the Debug tests. |
| `Lint`                         | `ubuntu-24.04` | actionlint and the offline zizmor audits over the workflows                                                                       |
| `Format`                       | `ubuntu-24.04` | `dotnet format whitespace . --folder --verify-no-changes --exclude artifacts externals`                                           |
| `Dependency review`            | `ubuntu-24.04` | On pull requests, reviews dependency changes against `.github/dependency-review-config.yml`; a notice on other events             |
| `Lock files`                   | `windows-2025` | `dotnet restore CheatEngine.Client.slnx --locked-mode`                                                                            |
| `Gate`                         | `ubuntu-24.04` | The required check described above                                                                                                |

A test module that shows no activity for 15 minutes is dumped and fails; on failure, `build-test` uploads the hang and
crash dumps and the binary logs. No CI job uses a NuGet cache, because the release run reaches every job, and every job
that runs `dotnet` goes through `.github/actions/setup-dotnet`, which restores with `--locked-mode`.

`WorkflowContractTests` (in `tests/CheatEngine.Client.Repository.Tests/Workflows`) freezes these rules. It fails on a
`ci.yml` job missing from the Gate's `needs`, a Sonda condition that differs from the Gate's `SONDA_EXPECTED`, an action
not pinned to a full commit SHA with a version comment, a checkout that keeps credentials, a runner label other than
`windows-2025` or `ubuntu-24.04`, a job without a timeout, a package cache on a workflow the release reaches, a
`pull_request_target` or `merge_group` trigger, a path filter on the required workflows, or an artifact name outside the
reserved list.

These workflows are advisory, never required: CodeQL, OpenSSF Scorecard, the online zizmor audits and the NuGet
dependency snapshot submission (`Dependency submission`). After a locked restore, a read-only job runs the same
checksum-verified Microsoft Component Detection tool used by the SDK. It maps NuGet packages and dependency edges,
keeping .NET SDK and target framework labels out of the package list. A separate job verifies the snapshot's
commit, ref and correlator before submitting it.

### Static analysis with Sonda

CI follows C# renames within a directory and moves from `libs/`, `source-generators/` or `templates/` to `src/`
that keep the same relative project path.
Git must detect at least 90% similarity. The runner compares the original base files at their new paths so edits
remain visible. It verifies both the exact base contents and the unchanged checkout tree before scanning.
The comparison commits exist only on the runner.

[Sonda](https://github.com/lvaoliveira/sonda) scans the repository on a Linux runner and imports Cobertura coverage
from the Debug test run. The job summary shows the new-code gate, and the `sonda-report` artifact contains the full
JSON report, including analyzer warnings. `sonda.toml` defines the scan scope and thresholds. Pull requests use the
base commit's policy once it contains the configuration. Tests stay in the scan, while coverage measures product
source and generators.

For a local survey, install the version pinned in `.github/workflows/sonda.yml` using the
[Sonda release instructions](https://github.com/lvaoliveira/sonda/blob/v0.4.1/docs/install.md) and run
`sonda scan . --new-code none --no-gate`. For upgrades, update the version and Linux asset SHA-256 together and
verify the upstream GitHub build attestation.

### Run the CI checks locally

The build already enforces formatting, compiler and analyzer rules. The remaining checks run from the repository root;
actionlint 1.7.12 and zizmor 1.30.1 are the versions CI pins:

```powershell
dotnet format whitespace . --folder --verify-no-changes --exclude artifacts
actionlint
zizmor --offline .github
dotnet restore CheatEngine.Client.slnx --locked-mode
```

### Runner labels

Jobs run on `windows-2025` and `ubuntu-24.04`, never on a moving `-latest` label, and Dependabot does not update
`runs-on`. To move to a new runner image, change the label in every workflow and in `PinnedRunners` of
`WorkflowContractTests`, in one pull request.

### Flaky tests

No required run retries a test, and `--fail-skips on` rules out skipping one. A flaky test is fixed or deleted in the
pull request that finds it; there is no scheduled job that re-runs threading-sensitive tests outside a normal CI run.

## Style and analyzers

- Follow [`.editorconfig`](.editorconfig): tab-indented C#, two-space project and configuration files. Builds treat
  formatting, compiler and analyzer diagnostics as errors; run `dotnet format` on the projects you touch. A commit that
  only reformats or mechanically renames code is listed in [`.git-blame-ignore-revs`](.git-blame-ignore-revs), and the
  pull request that contains it is merged with a merge commit ([Merge policy](#merge-policy)).
- Use file-scoped namespaces, explicit types instead of `var`, braces, explicit accessibility and `_camelCase` private
  fields. Constants and `static readonly` fields are PascalCase at every accessibility, and async methods end with
  `Async`. Test names are PascalCase sentences; async tests keep the `Async` suffix.
- Keep consumer code building with warnings as errors. Describe parameters, results, errors and lifetime in XML.
  Before deprecating a stable member, ship a compatible alternative and document the migration. When introducing
  a warning-only `[Obsolete]` diagnostic, include a stable ID, help link and replacement in the message, XML summary
  and changelog. Keep existing signatures and behavior throughout 2.x. Experimental opt-ins are a separate contract.
- Public APIs require XML documentation. A public API change in Abstractions, Fluent, Hosting or the DI extensions is
  declared in that project's `PublicAPI.Unshipped.txt` (RS0016/RS0017 are errors); Core has no public API and the
  `CheatEngine.Client` facade ships no assembly. `PublicAPI.Shipped.txt` changes only in a release pull request, which
  moves `Unshipped` to `Shipped` once, as its last API commit ([RELEASING](RELEASING.md#prepare-a-release)). 1.0.0 is
  the first release: its pull request (#59) cleared every `PublicAPI.Shipped.txt` when it started, so no `*REMOVED*`
  entry exists for an API that never shipped. Follow the 2.x rules in the
  [README](README.md#versioning-and-compatibility). Keep stable 2.x APIs intact until the next major release.
- An experimental API carries `[Experimental("CECLIENT500x")]`, whose `UrlFormat` points to its section of the
  Abstractions README, and its PublicAPI lines keep the `[CECLIENT500x]` prefix (`ClientExperimentalDiagnosticsTests`).
  It leaves experimental only when committed host evidence covers every scenario of its capability
  ([RELEASING](RELEASING.md#qualification-gate)).
- Core implementation types stay `internal sealed`, and every Cheat Engine interaction goes through the Client's
  dispatcher and ports; the SDK remains the only native authority.
- `InternalsVisibleTo` grants serve the package graph and this repository only: every project grants `<Project>.Tests`
  ([`Directory.Build.props`](Directory.Build.props)), Core grants Extensions.DependencyInjection, Hosting and
  `CheatEngine.Client.Benchmarks`, and Extensions.DependencyInjection grants Hosting and
  `CheatEngine.Client.Hosting.Tests`. The Client assemblies are not strong-named, so a grant names an assembly, not a
  signing key, and any assembly with that name sees the internals. Internal members are never a contract: they change
  in any release, and the Core and Extensions.DependencyInjection READMEs say so. Add a grant only for a Client package
  that composes another one, or for a test or benchmark project of this repository.
- The architecture ratchet in `tests/CheatEngine.Client.Tests/Architecture` freezes the Client's remaining ADR-01 debt:
  its direct Lua and owner usages. The Client binds no Lua global itself, and that list stays empty. Shrinking a list
  is always allowed. Growing it requires a registered exception, in the ratchet itself, with its reason and the name of
  the CheatEngine.SDK primitive that is missing (`AwaitingSdkPrimitive`, like the `MemoryRecord` child-count getter);
  an exception that names no missing SDK primitive is not accepted, and a new need goes to the CheatEngine.SDK
  repository first. The only permanent entries are the unsafe Lua opt-in's (`UnsafeLuaClient`). The typed SDK Lua API
  the Client uses is an exact, reasoned inventory of its own, and no Client code references or suppresses an
  `[Experimental]` SDK member (`CESDK5xxx`).

## Package READMEs and implementation notes

The README next to each packed project is its nuget.org page, written for plugin authors: installation, requirements,
what the package offers and its contracts, with absolute `https://` links only (`PackedReadmesContainNoRelativeLinks`).
What only a contributor needs lives here instead.

Every C# block of a packed README and of the root README is labelled `csharp` and is a whole file (usings, namespace,
types): `ReadmeSnippetCompilationTests` compiles the blocks of each README as one plugin project against the packed
Client, with warnings as errors, so run the package consumption tests when you change one. A block that cannot compile
on purpose is labelled `csharp nocompile`, and the line right above its opening fence says why:
`<!-- nocompile: the reason -->`. A C# block labelled `cs` or `c#` fails the test instead of escaping it.

A `PackageReference` that a README writes names the version the snippets compile against: `X.Y.Z` for
`CheatEngine.Client`, the pinned version for `CheatEngine.SDK`, and the version of the template project for
`Microsoft.Extensions.Configuration.Json`. When a dependency update moves the template's version, update the READMEs
that write it (`EveryDocumentedPackageReferenceNamesTheCompiledVersion` names each stale line).

### Changing a package

Whatever its assembly, a public type lives in the root namespace `CheatEngine.Client` or in a functional namespace
below it. Never declare a type named `CheatEngine` or `Client`: CA1724 matches each namespace segment.

- **Abstractions:** every change is a public API change. Keep request and value types immutable, preserve the
  functional namespaces, add XML documentation, declare the change in `PublicAPI.Unshipped.txt` and add focused
  contract tests in `tests/CheatEngine.Client.Abstractions.Tests`.
- **Fluent:** add a fluent surface only when it preserves an existing explicit contract and has a bounded terminal
  operation. Never store a Cheat Engine resource in a builder, add a Core dependency or introduce an assembly-derived
  namespace; add behavior tests in `tests/CheatEngine.Client.Fluent.Tests` for every public member or terminal
  condition.
- **Core:** treat lifetime, dispatch and disposal changes as host-safety changes. Keep SDK handles internal, route new
  Cheat Engine work through the dispatcher, add a capability observation for an optional binding, and test target and
  activation invalidation and reverse-order cleanup in `tests/CheatEngine.Client.Core.Tests`. Core's public baseline is
  intentionally empty: a public type there needs an explicit product-surface decision. The ordinary test suite uses
  SDK-facing ports and fakes; it does not replace the opt-in live qualification.
- **CheatEngine.Client:** the package plugins reference is a facade. It packs no assembly (`IncludeBuildOutput` is
  `false`) and declares no PublicAPI files; it only brings Fluent and Hosting at exactly its own version. Never add
  source to it: a public type belongs to the library that owns its contract.

### Core internals

The public behavior below is specified in the Abstractions README; this is how Core implements it.

#### Capabilities and gates

Every capability composes one operational adapter, so every implementation gate is satisfied, and
`CapabilityRatchetTests` keeps it that way on the supported SDK major (`_CheatEngineClientSupportedSdkMajor` in
`eng/CheatEngineSdk.props`). The value scans (`CECLIENT5001`) are sessions over CheatEngine.SDK's `MemoryScanSessions`
owners and the target allocations (`CECLIENT5002`) leases over its `TargetMemoryAllocator` regions, released on Cheat
Engine's main thread before the SDK detaches and never through another target.

Every capability is described once, in the internal `ClientCapabilityCatalog`: its implementation gate, where its
policy and host gates come from, and the live scenarios its qualification gate requires. `RuntimeClient` composes the
snapshot from that catalog, and `CapabilityDocumentationTests` keeps the capability tables of the READMEs in step with
it. The qualification gate comes from the internal `HostQualificationGate`: it is `Satisfied` only when the host
evidence this build embeds (`HostQualificationEvidence`, empty until a live run is recorded, and excluded from the
qualified source digest) names exactly the loaded, reviewed CheatEngine.SDK package and records the observed Windows
x64 managed host on Cheat Engine 7.7 or later, when the local target has an architecture the run covered, when the
evidence names this Client version, and when every scenario of the capability passed without a waiver. Otherwise it
is `Unknown` and names the first condition that does not hold.

The package gate compares the CheatEngine.SDK identity embedded in the Core assembly at build time (version, source
commit and NuGet content hash, as `AssemblyMetadata`, taken from the locked and restored package, and the supported
major of `eng/CheatEngineSdk.props`) with the informational version of the `CheatEngine.SDK.Engine` assembly actually
loaded; it reads assembly attributes only. Its reason says whether the loaded assembly is exactly the reviewed package,
a distinction the qualification gate needs (a receipt covers only the tuple it was produced with). A build that cannot
embed that identity fails with `CHEATENGINECLIENT9050`.

Source builds instead embed the Engine assembly's exact version and Git commit with `Kind=source` and no NuGet hash.
The runtime gate requires that exact source identity. The source build does not inherit package qualification evidence.

**Instructions** (`CECLIENT5003`): the internal `AssemblyClient` runs each call in one dispatched callback behind one
`LuaAdmission`, observes the instruction profile once (`InstructionProfiles.TryObserveCurrent`), refuses an address
wider than that profile before any instruction function of Cheat Engine is called, and passes the same profile to
`SdkInstructionPort` (`InstructionAssembler`, `InstructionDisassembler`, `InstructionNavigator` and the counted
`TargetMemory.TryReadBytes`). Assembly uses a 16-byte buffer bounded by `MemoryResourceLimits.MaximumReadBytes`, with
one retry at the exact length the SDK reports, and refuses an empty result; a disassembly reads its bytes from target
memory for the reported length, between two SDK target checks, and never parses the disassembler's byte column.
`InstructionMapping` maps every `InstructionOperationStatus` totally, and a step that follows an earlier instruction
call of the same Client call is never `NotStarted`.

**Auto Assembler patches** (`CECLIENT5004`): the internal `AutoAssemblerClient` is registered only by
`EnableAutoAssemblerPatches()`, which also sets `CoreClientPolicy.EnableAutoAssemblerPatches`, and it refuses every call
without that policy (`CapabilityUnavailable`, `NotStarted`, no dispatch). Its only Cheat Engine calls go through
`SdkAutoAssemblerPort` (`AutoAssemblerPatcher.TryApplyWithOutcome` and `TryCheck` with bounded options, behind
`LuaAdmission`); `AutoAssemblerMapping` maps every SDK outcome category totally. The applied patch is handed to
`AutoAssemblerPatchLease`, a target-bound `HostResourceLease` registered inside the same dispatched callback under the
selection of the process incarnation the SDK bound the patch to (`ITargetSelectionBinder`, as for allocations and value
scans), which releases through the SDK owner's `ReleaseWithTargetOutcome` and never rebuilds a `[DISABLE]` section; a
refused registration is reported by `LeaseRegistration`. That owner consumes its disable information on every release
status, so `AutoAssemblerMapping.ToReleaseOutcome` reports `NotInvoked` as `RefusedRuntimeChanged` (manual recovery)
instead of the shared retryable `CleanupUnavailable`.

#### Runtime facts, target selection and pointer width

Every runtime and target fact is a read-only CheatEngine.SDK call through `SdkRuntimeObservationPort`:
`RuntimeObservations.TryObserveRuntimeInfo` for the snapshot, `RuntimeHostOperations` for the host facts,
`RuntimeProcessOperations` (`ObserveCurrent`, `ObserveTargetArchitecture`, `TryGetConfiguredPointerSize`) for the target
and `TargetSelection` (`ObserveCurrent`, `ValidateCurrent`) for its identity; the architecture ratchet keeps the port
to that exact read-only list (Q45). The SDK reads the selected process identifier before and after the target facts and
reads none of them when no target, or a file opened as a process, is selected. The SDK reports every outcome as a
status, never through Lua error text, and `RuntimeObservationMapping` maps each status value explicitly. When the
aggregate snapshot cannot be produced, the Client reads the host facts on their own, and each fact alone when that
fails, and observes the target through `TargetArchitectureObserver`. A target fact that raises or is malformed narrows
the observation to the PID, the bitness and the configured pointer size, which it keeps only when two selected-PID
reads agree; the ISA, the backend and the ABI then stay `Unknown`.

The one call that changes Cheat Engine's selection is `RuntimeProcessOperations.SelectAndObserve`, behind
`SdkProcessSelectionPort`, and `ProcessClient.TryAttach` is its only caller (architecture ratchet). A refused attach
keeps the SDK status as its kind with an `Unknown` host effect, and the selection is observed again after a refusal, so
the epoch follows what Cheat Engine now selects. For a local process the selection identity is the PID and its
incarnation, the creation time CheatEngine.SDK observed together with the local backend; a known incarnation is checked
with `TargetSelection.ValidateCurrent`. `ProcessClient` advances the target-selection epoch, and ends the target-bound
leases of the earlier selection, when the PID changes, when the same PID denotes another incarnation, when a known
backend, ISA or process width changes to another known value, or when Cheat Engine reports no target or a file opened
as a process; a fact that is transiently unknown keeps the epoch and the last known value.

Every pointer read and write goes through the width-qualified `TargetMemory.TryReadPointer` and `TryWritePointer`
overloads with the observed bitness, and every `MemoryAccessFailure` reaches the caller through
`MemoryAccessFailureMapping`, value by value and never as text.

#### Address List records and symbols

Every trusted table load that reaches Cheat Engine advances the table generation of the activation inside the
dispatched load; each snapshot is judged by the generation read when it was copied. Table files load and save through
CheatEngine.SDK's `CheatTableFiles`, only after the `AllowedTableRoots` policy admitted the path, and `TableMapping`
classifies its `LuaOperationStatus` value by value; the Client binds no Cheat Engine global itself. Delete, parent
assignment and activation are CheatEngine.SDK `AddressListMutations` commands (`Delete`, `SetParent` with the Client's
explicit traversal limit of 4096 records, `SetActive`), also classified by `TableMapping`; the record is copied again
after a completed command and a failed copy is never merged with the command's result. Snapshots read the record
through CheatEngine.SDK's typed `MemoryRecord` getters (`TryGetActive`, `TryGetAsync`, `TryGetAsyncProcessing`,
`TryGetScript`, `TryGetOffsetCount`); the child count alone is still Cheat Engine's `Count` property, because the SDK
has no child-count getter and `TryGetChild` cannot tell a missing child from a failed read (`FrozenLuaUsage`,
`AwaitingSdkPrimitive`). `TryGetScript` cannot tell a record without a script from a failed read either; a getter that
tells them apart is awaited from the SDK. A failed `Create` is rolled back once through `AddressListMutations.Delete`.

Symbol registration refuses a name that already resolves (`EngineInspection.ResolveAddress`), then registers through
CheatEngine.SDK's ownership coordinator (`SymbolRegistry.TryRegisterOwned`) and registers the lease with the
activation in the same main-thread callback.

#### AOB scans

`PatternScanner` runs a request without a module or range as one global Cheat Engine `AOBScan`. A module and/or range
request resolves the module, builds the SDK's `AobScanBounds` (the module intersected with the range, whose inclusive
end becomes `End + pattern length`, checked and saturated) and, when the port's `TargetSelection.ObserveCurrent`
observation qualifies the target, runs the stable `AobScanner.TryScanWithinBounds` overload with a destination of
`min(MaximumResults + 1, ScanResourceLimits.MaximumPatternMatches)` addresses and the caller's token. An unqualified
target, or a session the SDK could not create or attach to one target, falls back to the global scan with the module
and range applied while copying; the fallback never reports a verified target identity. Both routes copy through one
scope predicate (`PatternScanner.IsInsideRequest`), copy at most `ScanResourceLimits.MaximumPatternMatches - 1`
addresses, and send the empty protection text for the default filter.
`tests/CheatEngine.Client.Benchmarks/AobRouteComparisonBenchmarks.cs` compares the Client cost of the two routes over a
fake port, and `PatternScannerMaterializationBenchmarks.cs` measures the copy cost alone; the Cheat Engine scan cost is
a live-host measurement.

The SDK owner of the result list is handed to the Client wrapper through `OwnershipHandoff`, so a failure between
acquisition and publication releases the Cheat Engine list exactly once; when that release is not confirmed, the typed
`OwnershipHandoffException` carries its kind and the scan fails with `CleanupUnconfirmed`. The scanner then releases
the list exactly once on every path, inside the dispatched callback, through the SDK owner's never-throwing
`ReleaseWithOutcome`, mapped with `SdkReleaseOutcomes`. The AOB port calls `AobScanner.TryScanOutcome` with its target
context, and `AobScanMapping` classifies every outcome from SDK outcome values only, never from Cheat Engine or Lua
error text.

#### Leases and release outcomes

Every Client lease derives from the internal `HostResourceLease`, which implements `ICheatEngineLease` once: the
release runs on Cheat Engine's main thread through the activation dispatcher, attempts are serialized and idempotent,
`Dispose` never throws, and each attempt is logged with its operation name, kind and effect only (event 1701). A lease
registers with the activation registry and, when it is bound to the selected target, with the target-selection lifetime
too. A complete outcome unregisters it; a retryable or incomplete one keeps it registered, and the activation drain
retries or reports it (Q43).

`SdkReleaseOutcomes` maps the CheatEngine.SDK release statuses totally (`TargetReleaseStatus`,
`SymbolRegistrationReleaseKind`; an unknown value is `Unknown` with an unknown effect) and combines the parts of one
lease by keeping the outcome that leaves the most to do. The Lua module lease (`Lua.Release`) maps the kind its module
reports with `LuaModuleReleaseMapping`; `LuaRegistrationReleaseKind` is mapped by the generated Lua registrar, which
owns the SDK registration lease (see the generator README). Every lease release is named `<Service>.Release`, and every
failure operation `<Service>.<Member>` after the public call that produced it (`OperationNameTests`).

#### SDK boundary and the Try contract

Every Client-internal CheatEngine.SDK call (ports, `TargetMemory`, `EngineInspection`, `AobScanner`, Address List
access and mutations, `CheatTableFiles`, protected Lua execution) runs behind `SdkBoundary`: an SDK exception becomes a
classified `CheatEngineFailure` by exception type and the SDK's own failure category, never by message text. Client
lifecycle exceptions are never translated, and an SDK fault observed after the activation ended is reported as
`CheatEngineActivationExpiredException`. Lua work that Core runs itself asks for its admission through `LuaAdmission`
(`LuaRuntime.TryAcquireOperationWithOutcome`), and a refusal is classified from the SDK's admission status. A
CheatEngine.SDK call that acquires its own admission (`AddressListMutations`, `CheatTableFiles`, `SymbolRegistry`,
`TargetMemory`, scans) raises a plain `InvalidOperationException` when it is refused, which `SdkBoundary` reports as
`OperationRejected` with `Unknown`, unless the activation ended or the SDK detected an external Lua state reset
(`RuntimeChanged`). Consumer-supplied code (dispatcher callbacks, codecs, typed Lua operations) is never wrapped.

## Evidence and qualification levels

State the qualification level of every validation you report: **C0** static contract, **C1** managed tests or test
doubles, **C2** native fixture, **C3** the exact Cheat Engine host with a loaded plugin, **C4** several components (two
plugins, a target switch). A C1 or C2 success is never presented as host qualification, and a Native AOT publication is
never a Cheat Engine load. CI runs static and managed tests only; the Cheat Engine 7.7 x64 live suite is opt-in and never
runs in CI.

### Live qualification

This runner qualifies production packages and templates only. It requires an explicit
`CHEATENGINE_CLIENT_PACKAGE_SOURCE` artifact directory as well as the live-operation opt-in; it never self-packs
the development checkout. Source fixture builds and portable tests do not produce live qualification receipts.

The live qualification tests (`tests/CheatEngine.Client.Tests/LiveQualification`, `Category=LiveQualification`) build
plugins from the packed Client packages, load them into a sandboxed copy of a reviewed Cheat Engine x64 profile and
drive disposable gtutorial targets. They run only on a maintainer workstation that opts in, with the operator present, never
in CI (they fail when `CI=true`). The procedure, from the prerequisites and the opt-in to the protection of the user's
Cheat Engine state and the commands, is in
[`tests/CheatEngine.Client.Tests/README.md`](tests/CheatEngine.Client.Tests/README.md#live-qualification);
[RELEASING](RELEASING.md#qualification-gate) says which run a release needs. A result counts only as the committed,
redacted evidence of a run under `tests/CheatEngine.Client.Tests/LiveQualification/Evidence/`, and until that evidence
exists no document claims a host qualification (`QualificationEvidenceTests`).

## Branches and pull requests

1. Update your local `main`, then create a focused branch from it.
2. Make the smallest change that solves the problem, with its tests.
3. Run the relevant build, test and pack commands.
4. Open a pull request against `main`; do not push directly to the protected branch.
5. Record consumer-visible changes under `## [Unreleased]` in [`CHANGELOG.md`](CHANGELOG.md), in one of its four
   categories: **Added** (an extension), **Changed** (a semantic correction), **Security** (a hardened refusal) or
   **Deployment** (what is built, packed, pinned or published).

Fill in the pull request template: the problem, the resulting behavior, the validation commands and results with their
qualification level, the API and compatibility impact, and any remaining host-level limitation. Pull requests are
merged once the required checks pass, as the merge policy below says.

### Merge policy

- **Squash merge** by default: the pull request title becomes the commit subject on `main`, except for a pull request
  with a single commit, whose squash keeps that commit's subject ([Commits](#commits) gives it the same conventions).
- **Merge commit**, never a squash or a rebase, for a pull request that contains a commit listed in
  [`.git-blame-ignore-revs`](.git-blame-ignore-revs). A squash or a rebase would give that commit a new SHA on `main`,
  the listed SHA would no longer exist there, and `git blame` would stop ignoring the reformat. The 1.0.0 release pull
  request (#59) is merged this way. GitHub gives the merge commit its own subject (`Merge pull request #N from ...`)
  and repeats the pull request title in its message, so the title conventions below still apply.
- A branch whose commits `.git-blame-ignore-revs` lists is never rebased: later changes are new commits on top of it.

### Pull request conventions

No required check enforces these; CodeRabbit's automatic review checks them on every push and flags a miss, but it is
advisory and never blocks a merge. Follow them anyway, since the title becomes the subject of the squash commit on
`main`, or the message of the merge commit:

- **Title:** an imperative sentence (`Add`, `Fix`, `Keep`...) that starts with an uppercase letter, has at most 72
  characters, no Conventional Commit prefix such as `feat:` and no trailing period.
- **Changelog:** a change under `src/` (lock files excepted) needs an entry
  under `## [Unreleased]` in `CHANGELOG.md`. When nothing consumer-visible changes, put the line
  `<!-- changelog: not-needed -->` on its own line in the description instead.
- **Dependabot:** its pull requests are exempt. Rename their `chore(deps): ...` squash subject to an imperative sentence
  when merging.

## Dependency updates

Dependabot opens weekly pull requests for NuGet packages, GitHub Actions (the workflows and `.github/actions`) and the
.NET SDK of `global.json`. A new release waits 7 days (30 for a NuGet major); security updates are not delayed. Minor
and patch updates are grouped, and so are NuGet security updates, except a `CheatEngine.SDK` update, version or
security: it moves the reviewed pin, so it arrives in a pull request of its own and passes only once the bump procedure
of [`eng/CheatEngineSdk.props`](eng/CheatEngineSdk.props) is complete (identity literals, every lock file, prose). The
pin is also the lower bound of the `CheatEngine.SDK` range that Abstractions, Core and Hosting publish, so a release
that moves it raises that bound for every consumer and records it under **Deployment** in `CHANGELOG.md`. Dependabot
ignores `CheatEngine.SDK` majors (a Client migration), the Roslyn packages (they move with the Lua generator's compiler
floor, `CHEATENGINECLIENT9020`), the SDK-implicit ILLink and ILCompiler packages (they move with `global.json`) and .NET
SDK majors ([`.github/dependabot.yml`](.github/dependabot.yml)).

The `Microsoft.Extensions.*` versions of [`Directory.Packages.props`](Directory.Packages.props) are published floors,
not only build inputs: Extensions.DependencyInjection and Hosting declare the ones they reference as minimum versions
in their nuspecs, every consumer inherits them, and the packed template takes
`Microsoft.Extensions.Configuration.Json` from the same file (`CHEATENGINECLIENT9018`). The central properties `ClientExtensions11Version` and `ClientExtensions10Version`
keep all nine versions together per target. SDK 11 builds both dependency groups.
A `net10.0` consumer keeps the 10.x group regardless of the installed SDK.
Update each group together, review every shipped minimum version and regenerate the locks for both SDKs.
The pack step stamps the two Configuration.Json versions into the template.
The private template authoring tasks follow the exact SDK in the applicable `global.json`.
Verify both generated projects with `eng/dotnet11/Verify.ps1 -SdkCandidate` before merging a dependency update.

Dependabot does not regenerate every lock file. When `Lock files` fails on a Dependabot pull request, check the branch
out, run `dotnet restore <project> --force-evaluate` for each affected project, commit `Regenerate lock files after
<update>` and push; Dependabot then stops rebasing that pull request. A .NET SDK update also needs the new version
moved by hand into `sdk.errorMessage` in the same commit.

## Security

Report a vulnerability privately, as [`SECURITY.md`](SECURITY.md) describes, never in a public issue, discussion or pull
request.

## Commits

Use focused commits with an imperative subject of at most 72 characters, without a Conventional Commit prefix and
without a trailing period, such as `Harden the package consumption smoke tests`. Explain why in the body. Do not add
`Co-authored-by` trailers.

## Releases

Versions come from MinVer and the nearest `v*` tag; the seven packages always share one version. Releases are built,
attested and published by `release.yml` through NuGet trusted publishing, only from a tag on `main`. See
[`RELEASING.md`](RELEASING.md).
