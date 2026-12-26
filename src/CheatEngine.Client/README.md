# CheatEngine.Client

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/packages/)**

High-level, lifecycle-safe C# APIs for in-process Cheat Engine plugins, built on
[CheatEngine.SDK](https://www.nuget.org/packages/CheatEngine.SDK).

`CheatEngine.Client` is the package a plugin references. It brings the activation-scoped host
([`CheatEngine.Client.Hosting`](https://www.nuget.org/packages/CheatEngine.Client.Hosting)), the fluent memory and AOB
builders ([`CheatEngine.Client.Fluent`](https://www.nuget.org/packages/CheatEngine.Client.Fluent)) and, through them,
the public contracts and the SDK-facing implementation, at exactly its own version. The package itself contains no
Cheat Engine host logic.

The Client runs in process inside an enabled Cheat Engine plugin. It is not a standalone executable, not Cheat Engine's
`luaclient` library and not an RPC client of `ceserver`.

## Requirements

| Plugin project requirement | Value |
|---|---|
| Target framework | `net10.0` or `net11.0` (`CECLIENT005`) |
| Language | C# 14 on both targets or C# 15 on `net11.0` (`CECLIENT006`) |
| .NET SDK | 11.0.101 for `net11.0`, or 10.0.402 or later for `net10.0`: the Lua generator packed in Hosting is compiled against Roslyn 5.9.0 |
| Platform | Windows x64; `PlatformTarget` is `x64` or `AnyCPU` (`CECLIENT007`) |
| Cheat Engine | 7.7 or later, Windows x64, loading the plugin through a compatible managed .NET host |
| `CheatEngine.SDK` | A direct `PackageReference` in `[3.1.0, 4.0.0)` (`CECLIENT001`, `CECLIENT017`, `NU1605`) |
| Other Client packages | None: `CheatEngine.Client` brings them, each at exactly its own version |

The codes in parentheses are the build or restore errors that enforce a row; the
[Hosting README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Hosting/README.md#build-diagnostics)
lists every `CECLIENT` build diagnostic. No build error enforces the .NET SDK row: an older compiler does not run the
Lua generator and reports only warning CS9057, and only `dotnet new ceplugin` refuses an older SDK.

## Installation

The Client 2 template targets .NET 11 by default. If your Cheat Engine host loads .NET 10,
add `--framework net10.0` to `dotnet new ceplugin`. Both targets use the same Client package version.

To install the published template and build a plugin, run the following commands.

```powershell
dotnet new install CheatEngine.Client.Templates@2.1.0
dotnet new ceplugin --name MyPlugin
cd MyPlugin
dotnet build --configuration Release
```

To add the Client to an existing plugin project, keep these properties and direct references:

```xml
<PropertyGroup>
  <TargetFramework>net11.0</TargetFramework>
  <LangVersion>15.0</LangVersion>
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
  <PlatformTarget>x64</PlatformTarget>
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

Use the same version for all Client packages.
`Microsoft.Extensions.Configuration.Json` is needed only to load an `appsettings.json` file, as below.

`CheatEngine.SDK` must be referenced **directly** by the plugin project: its build assets generate the Cheat Engine
entry point and copy the native Lua bridge, and they do not flow through a transitive NuGet dependency.
`CheatEngineClientPluginProject` turns on the Hosting build checks of the plugin profile, which fail the build when that
reference is missing (`CECLIENT001`). Keep `CheatEngine.SDK` on 3.x: this Client release is built and tested against
CheatEngine.SDK 3.1.0 and declares `[3.1.0, 4.0.0)`. A 4.x SDK fails the build with `CECLIENT017`, and a version below
3.1.0 fails the restore with `NU1605`. Do not upgrade to 4.x until a Client release says so.

Deploy the complete framework-dependent build output as one folder: the plugin assembly, its `.deps.json` and
`.runtimeconfig.json`, the Client and SDK assemblies and the SDK's `cheatengine-sdk-lua-bridge.dll`. A Native AOT
plugin DLL is not a supported Cheat Engine plugin.

## A minimal plugin

The SDK owns the plugin annotation; `CheatEngineClientPlugin` builds a new, validated service provider for every enable
and gives each module the activation-scoped `ICheatEngineClient`:

```csharp
using CheatEngine.Client;
using CheatEngine.Client.Hosting;
using CheatEngine.Client.Memory;
using CheatEngine.Client.Modules;
using CheatEngine.Client.Results;
using CheatEngine.Client.Scanning;
using CheatEngine.SDK.Annotations.Plugin;
using CheatEngine.SDK.Engine.Values;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MyPlugin;

[CheatEnginePlugin("My Plugin")]
public sealed class Plugin : CheatEngineClientPlugin
{
    protected override void Configure(CheatEnginePluginBuilder builder)
    {
        builder.Configuration
            .SetBasePath(builder.PluginDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);

        builder.Client.AddModule<ScoreModule>();
    }
}

public sealed class ScoreModule(ILogger<ScoreModule> logger) : ICheatEngineClientModule
{
    public void OnEnabled(ICheatEngineClient client)
    {
        // A Try form returns an expected failure, such as no selected process, instead of throwing it.
        if (!client.Patterns.Aob("48 8B ?? ?? ?? 89")
                .InModule("game.exe")
                .Executable()
                .FirstOrNone()
                .TryExecute(out Address? match, out CheatEngineFailure failure))
        {
            logger.LogDebug("Score probe skipped: {Failure}", failure);
            return;
        }

        if (match is { } address)
        {
            client.Memory.At(address + 0x14).Write(999);
        }
    }

    public void OnDisabling(ICheatEngineClient client)
    {
    }
}
```

`CheatEngineFailure.ToString()` names the kind, the operation and the host effect only: never an address, a value or a
path. Never keep the client, a lease or a target-bound value after `OnDisabling`: every enable creates a new client.
The [repository README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/README.md#the-plugin-lifecycle)
describes the lifecycle.

<a id="what-10-offers"></a>

## Client capabilities

**Available** means a stable 2.x API with an operational implementation. **Experimental** APIs are operational too, but
they carry an `[Experimental("CECLIENT500x")]` diagnostic and can change in a minor release until their live scenarios
pass; suppressing the diagnostic is the opt-in. At run time, `ICheatEngineRuntime.TryGetClientCapability` reports each
capability with its evidence, and none reports the runtime state `Available` before Client qualification receipts
exist for the scenarios named below.

The last column lists the scenarios needed for each capability. Client 2.1 requires its own receipts.
See the [2.1 verification limits](https://github.com/CheatEngineNet/CheatEngine.Client/blob/v2.1.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence/WAIVERS.md)
and [historical 2.0.0 results](https://github.com/CheatEngineNet/CheatEngine.Client/tree/v2.0.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence).

<!-- capability-table:start -->
| Capability id | Implementation | API status | What you get | Qualification |
|---|---|---|---|---|
| `Client.ProcessSelection` | Operational adapter | Available | `client.Processes`: the selected target, attach, the local process catalog | Q30.a, Q31 and Q32 |
| `Client.TypedMemory` | Operational adapter | Available | `client.Memory`: primitives, codecs, bytes, strings, pointer chains, batches | Q20, Q21 and Q33 |
| `Client.PatternScanning` | Operational adapter | Available | `client.Patterns`: AOB scans with a bounded copy | Q27, Q28 and Q29 |
| `Client.Inspection` | Operational adapter | Available | `client.Inspection`: modules, regions, symbols and symbol leases | Q16.b and Q28 |
| `Client.Tables` | Operational adapter | Available | `client.Tables`: Address List records and trusted table files | Q34 |
| `Client.ProtectedLua` | Operational adapter | Available | `client.Lua`: typed Lua operations and generated Lua modules | Q05, Q16 and Q19 |
| `Client.UnsafeLuaExecution` | Operational, policy opt-in | Available with `EnableUnsafeLuaExecution()` | `IUnsafeLuaClient`: trusted Lua source, never a Lua state | Stays `Unknown`: no scenario covers arbitrary Lua |
| `Client.ValueScanning` | Operational adapter, experimental (CECLIENT5001) | Experimental | `client.ValueScans` supports saved comparisons, progress, summaries and bounded pages | Q25, Q26 and Q54 |
| `Client.Allocations` | Operational adapter, experimental (CECLIENT5002) | Experimental | `client.Allocations`: target allocations owned by leases | Q30.a |
| `Client.Assembly` | Operational adapter, experimental (CECLIENT5003) | Experimental | `client.Assembly`: single-instruction assembly and disassembly | Q32 |
| `Client.AutoAssemblerPatches` | Operational, policy opt-in, experimental (CECLIENT5004) | Experimental, with `EnableAutoAssemblerPatches()` | `IAutoAssemblerClient`: Auto Assembler patches owned by leases | Q35 and Q44 |
| `Client.AssemblyComments` | Operational adapter | Available | `IAssemblyCommentClient` reads, writes and clears host annotations | Q49 |
| `Client.HostDiagnostics` | Operational adapter | Available | `IHostDiagnosticsClient` reads debugger, breakpoint, speed and DBVM state | Q50 |
| `Client.TableDetails` | Operational adapter | Available | `ITableDetailsClient` reads table format, record details and attachment metadata | Q51 |
| `Client.InspectionDetails` | Operational adapter | Available | `IInspectionDetailsClient` reads registered symbols, module membership and debugger observations | Q52 |
| `Client.InstructionDetails` | Operational adapter | Available | `IInstructionDetailsClient` previews bytes and reads headers, instruction fields and estimated ranges | Q53 |
| `Client.PluginEvents` | Operational adapter | Available | `IPluginEventsClient` owns timer, hotkey and record subscriptions | Q55 |
| `Client.LocalDebugger` | Operational adapter | Available | `ILocalDebuggerClient` manages an owned Windows debugger session on a local development target | Q56 |
| `Client.StructureInspection` | Operational adapter | Available | `IStructureInspectionClient` copies global definitions and bounded field pages | Q57 |
<!-- capability-table:end -->

The activation lifecycle, main-thread dispatch (`client.Dispatcher`), runtime facts (`client.Runtime`), dependency
injection, options and modules are always available. The
[Abstractions README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Abstractions/README.md)
is the reference for every contract, its failures and its limits, and describes each experimental API under its
diagnostic id.

Request the detail services, `IAssemblyCommentClient`, `IHostDiagnosticsClient`, `IPluginEventsClient` or
`ILocalDebuggerClient` through constructor injection. For scan progress and saved comparisons, use
`IValueScanDetailsSession` on a session created by `client.ValueScans`.
The [Client guide](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/CLIENT-GUIDE.md#choose-a-workflow)
covers the APIs, copy limits and failure handling.

Inject `IStructureInspectionClient` to [inspect global structure definitions](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/CLIENT-GUIDE.md#inspect-global-structure-definitions).
Client 2.1 uses `StructureCatalog` from SDK 3.1 to copy these definitions.

Client supports debugger observations and a separate, owned Windows debugger session for local development.
The session can pause, resume and detach from its target. It does not take over a running debugger.
Breakpoint modification, speed changes, DBVM control, hashing, remote execution, DLL injection,
process creation, general process suspension and foreground attachment remain outside Client.
IPC, remote clients, forms, structure editing, Mono, IL2CPP and advanced ABI hooks are outside the scope of Client.

## Supported host profile

Client 2.1 uses CheatEngine.SDK 3.1.0. The table identifies the minimum host profile and its historical .NET 10
configuration. New projects default to .NET 11 and require a matching host runtime. A test on another host or
runtime does not qualify this profile.

| Item | Value |
|---|---|
| Profile id | `ce-7.7.0.10621-x64-managed-hostfxr` |
| Host executable | `cheatengine-x86_64.exe` 7.7.0.10621, machine AMD64, SHA-256 `9727076da50924e4a097b49a02155e4b34759269c3017ff31375364b8826eb4d`; not the `Cheat Engine.exe` launcher and not the `cheatengine-x86_64-SSE4-AVX2.exe` variant |
| Load profile | `managed-hostfxr`: the plugin is a framework-dependent .NET component started by Cheat Engine's nethost/hostfxr route |
| Runtime configuration | The qualification host's `ce.runtimeconfig.json` (`net10.0`), SHA-256 `68f5d81c0a17cc5bdac40bb3d5d88a624f4d31b414f7195ad847d57b0126ac2b`, is a local modification, not an installer baseline |
| Consumed SDK package | `CheatEngine.SDK` 3.1.0, [source commit 897164b2](https://github.com/CheatEngineNet/CheatEngine.SDK/commit/897164b293c135a57e315a42d0c6aa6d07d98cb9) on NuGet.org, NuGet content hash (SHA-512, base64) `7wMMiq7pIzKp1AZDrQ18R5XKhvkcoNM9jBM8Eht3jJhF1Js99TASbZtTjXoEbJMyccB2Ixua4n0mZdgwfMV5lQ==` |
| SDK native bridge | `build/native/cheatengine-sdk-lua-bridge.dll`, SHA-256 `aba0a8d106e5517b77a17801452f7940698f8270d2ada78cf45057a85d43ccc9` |
| Client qualification | The minimum profile remains `NotExecuted`. See the [Client 2.1 verification limits](https://github.com/CheatEngineNet/CheatEngine.Client/blob/v2.1.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence/WAIVERS.md). |

Never edit an installed Cheat Engine to match this profile: its runtime configuration applies to every managed plugin of
the installation, and CheatEngine.Client never treats such an edit as a setup step. A stock installation is not a
qualified profile, and a result on this profile authorizes no x86 or ARM64 plugin claim.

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

The package contains no assembly of its own: its public types come from the Abstractions,
Extensions.DependencyInjection, Hosting and Fluent assemblies it brings. They live in the root namespace
`CheatEngine.Client` (`ICheatEngineClient`, `ICheatEngineLease`) and in functional namespaces such as
`CheatEngine.Client.Memory`, `.Scanning`, `.Tables`, `.Lua`, `.Processes`, `.Runtime`, `.Hosting` and
`.Extensions.DependencyInjection`.

## Documentation

| Package | Read it for |
|---|---|
| [`CheatEngine.Client.Hosting`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Hosting/README.md) | The plugin base class, the per-enable provider, logging, deployment and every `CECLIENT` build diagnostic |
| [`CheatEngine.Client.Extensions.DependencyInjection`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Extensions.DependencyInjection/README.md) | `builder.Client`, options, opt-ins, memory codecs and memory budgets |
| [`CheatEngine.Client.Fluent`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Fluent/README.md) | `Aob(...)`, `At(...)` and `Batch<T>()` builders |
| [`CheatEngine.Client.Abstractions`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Abstractions/README.md) | Every contract, failure and limit, the experimental APIs and the public API charter |
| [`CheatEngine.Client.Core`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Core/README.md) | The diagnostic events and the cost of Cheat Engine calls |
| [`CheatEngine.Client.Templates`](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Templates/README.md) | `dotnet new ceplugin` |

Changes are listed in the [CHANGELOG](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/CHANGELOG.md).
Report vulnerabilities privately, as
[SECURITY.md](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/SECURITY.md) describes. Use the Client
only on local processes you are authorized to inspect or modify.
