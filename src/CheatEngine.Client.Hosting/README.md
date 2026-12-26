# CheatEngine.Client.Hosting

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/reference/cheatengine-client-hosting/)**

DI-first hosting for an SDK-loaded Cheat Engine plugin, with one validated Client provider per enable epoch.

## Context

`CheatEngine.Client.Hosting` supplies `CheatEngineClientPlugin` and `CheatEnginePluginBuilder`. A plugin derives from
the base class, keeps its own public parameterless construction required by `CheatEngine.SDK`, and configures its
managed dependencies in `Configure`. The base constructor is protected: the SDK generator instantiates the attributed
concrete plugin, whose implicit public constructor may call it.

The host is intentionally synchronous and in-process. It is not a Generic Host and does not create a process-wide
service provider, retain a raw Lua state, discover services by reflection, or keep a configuration file watcher alive.

A plugin also inherits CheatEngine.SDK's `protected static` `CheatEnginePlugin.Context`, the raw SDK plugin context of
the current enable. It is a raw SDK escape hatch outside every guarantee of the Client (activation epochs, main-thread
dispatch, failure classification, resource ownership and release, redaction): code that uses it, or any other
CheatEngine.SDK API directly, follows the CheatEngine.SDK contract instead.

## Installation

A plugin references [`CheatEngine.Client`](https://www.nuget.org/packages/CheatEngine.Client), which brings this
package at exactly its own version, and `CheatEngine.SDK` directly:

| Plugin project requirement | Value |
|---|---|
| Target framework | `net10.0` or `net11.0` |
| Language | C# 14 on both targets or C# 15 on `net11.0` |
| .NET SDK | 11.0.101 for `net11.0`, or 10.0.402 or later for `net10.0`: the Lua generator packed in this package is compiled against Roslyn 5.9.0; an older compiler does not run it and reports only warning CS9057 |
| Platform | Windows x64; `PlatformTarget` is `x64` or `AnyCPU`; selected `RuntimeIdentifier` is unset or `win-x64` |
| Cheat Engine | 7.7 or later, Windows x64, loading the plugin through a compatible managed .NET host |
| `CheatEngine.SDK` | A direct `PackageReference` in `[3.1.0, 4.0.0)` |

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

Keep every Client package on the same version. This release requires the SDK 3.x line. Client 2.1 is
built and tested against CheatEngine.SDK 3.1.0 and declares `[3.1.0, 4.0.0)`. A 4.x SDK fails the build with
`CECLIENT017`, and a version below 3.1.0 fails the restore with `NU1605`. The seven Client packages ship in lockstep:
reference this package directly only at the same version as `CheatEngine.Client`.
`CheatEngine.Client.Templates` (`dotnet new ceplugin`) writes this project with a complete plugin layout: a bounded
AOB, memory, Address List and Lua-module example.

## Why this project exists

Cheat Engine controls plugin construction and the point at which its Lua runtime is attached. Reusing a provider across
enable/disable cycles could retain handles, configuration state, target state, or resources from an expired activation.

This package turns that lifecycle into a deterministic composition boundary. Each enable cycle has a new configuration,
a new validated service provider, a new scope, and a new `ICheatEngineClient` epoch. Everything is disposed before the
SDK detaches the runtime during disable.

## How it helps CheatEngine.Client

On enable, `CheatEngineClientPlugin` calls `Configure`, builds a provider with `ValidateOnBuild` and `ValidateScopes`,
resolves options to force validation, resolves the Client, starts registered modules in registration order, and then
calls `OnClientEnabled`.

On disable—or if activation fails—the host invokes `OnClientDisabling`, finalizes persistent module state, and releases
module-owned resources in reverse order, then drains Client-owned Cheat Engine resources while the SDK context remains
valid, disposes the scope and provider, and finally disposes activation configuration. Cleanup failures are aggregated
after all cleanup opportunities have run.

## Composition lifetime and DI ownership

`CheatEngineClientPlugin` is the supported composition root: every `OnEnable` creates a new
`CheatEnginePluginBuilder`, builds a new provider, and creates one activation scope from that provider. The Core Client
graph intentionally uses provider-local singleton registrations, so **activation-local** means “owned by this new
provider,” not “registered with Microsoft DI's `Scoped` lifetime.” A disable/re-enable cycle therefore constructs a
new Client graph, options cache, and module state without mechanically changing their DI lifetimes. The Client
registers no memory codec: a codec is an application service that the plugin registers in `Services` and passes with
each codec request.

A new provider per enable isolates this plugin's Client graph from its previous enable epochs; it does **not** isolate
state that lives outside the container. CheatEngine.SDK static state (`PluginHost` and the current plugin context) and
Cheat Engine's Lua globals are shared by every plugin that loads the same SDK assemblies into the Cheat Engine process,
and a DI container cannot separate them. For evidence that two Client plugins can enable and disable independently in one
Cheat Engine process, check Q09 in both plugin load orders (S5a and S5b). Use results for the exact Client and
SDK packages and Cheat Engine build tested on .NET 11. Source builds never inherit package evidence.

Creating a second `IServiceScope` from the same provider does not create another Client activation. That second scope
has its own scoped application services and modules, but shares the provider's singleton Client graph, options, and
application singletons; scopes are siblings, not nested activation roots. Hosting opens exactly one such scope for an
enable epoch. An integrator that needs an external persistent root must first introduce and qualify an explicit
activation-factory design—repeated `CreateScope()` calls are not a supported substitute.

The DI container owns the objects that it creates. Hosting never disposes resolved modules or services individually:
after lifecycle callbacks and Client resource drain, it disposes the activation scope, then the provider, and finally
its own `ConfigurationManager`. Register an application `IDisposable` under one owning descriptor. If application code
needs another service view of that object, use a non-disposable facade/projection or make ownership explicit; do not
forward the same disposable instance through multiple DI descriptors and expect Hosting to de-duplicate its disposal.
Instances supplied directly by the application remain application-owned.

Construction failure has a narrower rollback: only resources acquired before publication are released, once each, in
reverse construction order (`scope → provider → configuration`). Every stage is attempted even if an earlier disposal
fails. The original configuration, validation, or service-resolution failure remains primary; cleanup failures are
attached as secondary diagnostics. No module callback or Client-owned resource drain runs until an activation has been
created and published. The DI container disposes services it creates; Hosting explicitly releases its host-created
`ConfigurationManager` only after the scope and provider have been released.

Add configuration sources explicitly and keep reload disabled. `CheatEnginePluginBuilder` exposes `Configuration`,
`Services`, `Logging` (the `ILoggingBuilder` of the activation provider), `Client` (the Client registrations) and
`PluginDirectory`, the folder of the plugin assembly. Resolve the files deployed with the plugin against
`PluginDirectory`: `AppContext.BaseDirectory` describes the Cheat Engine process that hosts .NET, not the plugin's
deployment folder. Hosting creates the builder and builds the provider itself; neither is public. The following is the
normal plugin shape:

```csharp
using CheatEngine.Client;
using CheatEngine.Client.Hosting;
using CheatEngine.Client.Modules;
using CheatEngine.SDK.Annotations.Plugin;

using Microsoft.Extensions.Configuration;

namespace MyPlugin;

[CheatEnginePlugin("My Plugin")]
public sealed class Plugin : CheatEngineClientPlugin
{
    protected override void Configure(CheatEnginePluginBuilder builder)
    {
        builder.Configuration
            .SetBasePath(builder.PluginDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);

        builder.Client.AddModule<MyClientModule>();
    }

    protected override void OnClientEnabled(ICheatEngineClient client)
    {
        // Use the client only for this enable epoch.
    }
}

public sealed class MyClientModule : ICheatEngineClientModule
{
    public void OnEnabled(ICheatEngineClient client)
    {
        // Runs after the provider, the scope and the client of this enable exist, in registration order.
    }

    public void OnDisabling(ICheatEngineClient client)
    {
        // Runs in reverse registration order, before Client-owned resources are released.
    }
}
```

An activation module that keeps session-long presentation or state can implement
`ICheatEngineClientModuleDeactivationNotification`. Hosting invokes `OnDeactivated` after all `OnDisabling` callbacks and
before module-owned resources are released. It is for finalizing already-existing persistent state, never creating a
resource or invoking the ordinary Client Lua facade. Its failures are collected independently.

An activation module that owns effects which must be released before Client leases drain can also implement
`ICheatEngineClientResourceCleanup`. Hosting invokes `OnReleasingResources` after deactivation notifications and before
the Client-owned resource drain. Its failures are collected independently so later modules and Client leases still get
their cleanup opportunity. The normal Client Lua facade remains unavailable during this stage.

## Build diagnostics

Plugin projects must reference `CheatEngine.SDK` directly as well as `CheatEngine.Client`. The SDK's plugin entry-point
generator and native bridge build assets cannot be supplied through a transitive NuGet dependency. Set
`CheatEngineClientPluginProject` to `true` to opt into the Hosting plugin profile: the build targets this package
brings (`buildTransitive`) then report the diagnostics below, and nothing else. Every diagnostic's help link points to
its row. The profile checks run before compilation, the plugin type check right after it, the SDK major check once
package assets are resolved, and the deployment checks only when `CheatEnginePluginOutputPath` is set (see "Managed
deployment folder"). `CheatEngineClientSkipPluginProjectValidation=true` skips the profile and plugin type checks, and
`CheatEngineClientSkipDirectSdkReferenceCheck=true` skips `CECLIENT001` alone; neither is needed by a normal plugin.

| Code | Severity | Reported when | Fix |
|---|---|---|---|
| <a id="CECLIENT001"></a>`CECLIENT001` | Error | The plugin has neither a direct SDK package reference nor both Engine and Hosting project references below `CheatEngineSdkSourceRoot` | Reference SDK 3.x directly, or use its source projects with explicit generator and bridge imports |
| <a id="CECLIENT002"></a>`CECLIENT002` | Error | The plugin has neither a direct Client package reference nor the canonical Client facade project reference | Reference `CheatEngine.Client` directly |
| <a id="CECLIENT003"></a>`CECLIENT003` | Error | The compiled assembly declares no `[CheatEnginePlugin]` type derived from `CheatEngineClientPlugin` | Declare exactly one |
| <a id="CECLIENT004"></a>`CECLIENT004` | Error | The compiled assembly declares more than one such type | Keep one plugin type per assembly |
| <a id="CECLIENT005"></a>`CECLIENT005` | Error | `TargetFramework` is neither `net10.0` nor `net11.0`, for example `net10.0-windows` | Target `net10.0` or `net11.0` |
| <a id="CECLIENT006"></a>`CECLIENT006` | Error | Unsupported `LangVersion` for this target | Use `14.0` on either target or `15.0` on `net11.0` |
| <a id="CECLIENT007"></a>`CECLIENT007` | Error | `PlatformTarget` is neither `x64` nor `AnyCPU`: Cheat Engine hosts the plugin in an x64 process | Set `x64` or `AnyCPU` |
| <a id="CECLIENT008"></a>`CECLIENT008` | Error | `CheatEngineSdkGenerateEntryPoint=false` without `CheatEngineClientManualBootstrap=true` | Keep the generated entry point, or write the exact `CESDK.CESDK.CEPluginInitialize` bootstrap that `CESDK0003` validates and set `CheatEngineClientManualBootstrap=true` |
| <a id="CECLIENT009"></a>`CECLIENT009` | Error | The plugin type check could not read the compiled assembly's metadata; the message gives the reason | Rebuild; report the message if it persists |
| <a id="CECLIENT010"></a>`CECLIENT010` | Error | Deployment: the plugin assembly was not produced | Fix the build errors reported before it |
| <a id="CECLIENT011"></a>`CECLIENT011` | Error | Deployment: no `<AssemblyName>.deps.json` next to the plugin assembly, for example with `GenerateDependencyFile=false` | Let the build generate the dependency manifest |
| <a id="CECLIENT012"></a>`CECLIENT012` | Error | Deployment: no `<AssemblyName>.runtimeconfig.json` next to the plugin assembly, for example with `GenerateRuntimeConfigurationFiles=false` | Let the build generate the runtime configuration |
| <a id="CECLIENT013"></a>`CECLIENT013` | Error | Deployment: `CheatEngine.SDK.dll` is not in the build output, for example with `CopyLocalLockFileAssemblies=false` | Reference `CheatEngine.SDK` directly and keep package assemblies copied to the output |
| <a id="CECLIENT014"></a>`CECLIENT014` | Error | Deployment: `CheatEngine.Client.Hosting.dll` is not in the build output | Reference `CheatEngine.Client` and keep package assemblies copied to the output |
| <a id="CECLIENT015"></a>`CECLIENT015` | Error | Deployment: `cheatengine-sdk-lua-bridge.dll` is not in the build output, because the direct `CheatEngine.SDK` build asset did not copy it | Reference `CheatEngine.SDK` directly and keep its bridge `Content` item |
| <a id="CECLIENT016"></a>`CECLIENT016` | Error | Deployment: the output holds no managed file, or staging or replacing a destination file failed; the message gives the reason | Check the destination folder and deploy while the plugin is disabled |
| <a id="CECLIENT017"></a>`CECLIENT017` | Error; Warning with `CheatEngineClientAllowUnsupportedSdk=true` | The plugin resolves an unsupported SDK major (4.x or later), or a source Engine assembly whose identity cannot be established | Reference SDK 3.x, or a Client release that supports that SDK |
| <a id="CECLIENT018"></a>`CECLIENT018` | Error | The selected `RuntimeIdentifier` is set to a runtime other than `win-x64`, regardless of `PlatformTarget` | Leave `RuntimeIdentifier` unset, or select `win-x64` |
| <a id="CECLIENT019"></a>`CECLIENT019` | Error | Doctor cannot inspect the specified x64 host | Set `CheatEngineClientHostDirectory` to the folder containing `cheatengine-x86_64.exe` |
| <a id="CECLIENT020"></a>`CECLIENT020` | Error | Doctor found a missing, invalid or incompatible `ce.runtimeconfig.json` | Match the plugin target framework, check each framework entry and [review the roll-forward policy](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Hosting/README.md#read-only-output-doctor) |
| <a id="CECLIENT021"></a>`CECLIENT021` | Error | Doctor cannot find an x64 .NET executable and all three matching framework manifests | Check `CheatEngineClientDotNetRoot` and install the listed x64 shared runtime |

A `CheatEngine.SDK` below 3.1.0 never reaches these checks: the restore fails with `NU1605`. The SDK's own build and
analyzer diagnostics (`CESDK...`) are documented in the
[CheatEngine.SDK repository](https://github.com/CheatEngineNet/CheatEngine.SDK/tree/main/src/CheatEngine.SDK.Analyzers/docs), and those of
the Lua module generator this package carries (`CECLUA...`) in its
[README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.SourceGenerators.Lua/README.md#diagnostics).

## Managed deployment folder

### Read-only output doctor

After building a Client plugin, inspect its existing managed output before installing it into Cheat Engine:

```powershell
dotnet msbuild .\MyPlugin.csproj -t:CheatEngineClientDoctor -p:Configuration=Release
```

The default check reads the project profile, six required deployment files and plugin metadata.
It leaves the installation alone. If a file is missing, rebuild the intended output and rerun the doctor.

To check the host too, choose the folders that will run this plugin. Paths can contain spaces.

```powershell
dotnet msbuild .\MyPlugin.csproj -t:CheatEngineClientDoctor -p:Configuration=Release `
  "-p:CheatEngineClientHostDirectory=C:\Program Files\Cheat Engine" `
  "-p:CheatEngineClientDotNetRoot=C:\Program Files\dotnet"
```

- `CheatEngineClientHostDirectory` checks the x64 executable header and compares `ce.runtimeconfig.json` with
  the project's target framework. The host needs matching entries for `Microsoft.NETCore.App`,
  `Microsoft.WindowsDesktop.App` and `Microsoft.AspNetCore.App`. For a mismatch, rebuild the plugin for the host
  or review [host setup](https://cheatenginenet.github.io/docs/compatibility/#check-the-host) with all managed plugins in mind.
- Optional `CheatEngineClientDotNetRoot` checks the x64 `dotnet.exe` header and each framework's `.deps.json` under
  `shared`. It looks for a stable patch at least as recent as requested within the same major and minor.
  A host that disables patch roll-forward needs the exact patch. Omit this option to skip installed runtime checks.

Give each entry in `runtimeOptions.frameworks` a unique, nonblank name and a stable three-part version.
Additional frameworks can have a different version from the three required ones. The doctor checks their
configuration and reports them separately. Only the three required frameworks receive installation checks.

Like hostfxr, the doctor accepts line and block comments in `ce.runtimeconfig.json`.
Use either `rollForward` or the legacy settings throughout the file. Mixing them in different framework
entries also fails. Each framework inherits the defaults from `runtimeOptions` and can override them
within the same policy family.

- With `rollForward`, the value `Disable` requires the exact patch.
- With legacy settings, `applyPatches` must be a Boolean and `rollForwardOnNoCandidateFx` must be 0, 1 or 2.
  Only the combination of `applyPatches` set to `false` and `rollForwardOnNoCandidateFx` set to `0`
  requires the exact patch. With `applyPatches` set to `false` alone, the host can still select a later
  patch when the requested one is missing.

The doctor runs only when explicitly invoked. It never restores, builds, deploys, loads a plugin or starts Cheat Engine.
These file checks cannot establish host authenticity, the final runtime chosen by hostfxr or live compatibility.

### Prepare a deployment

Set `CheatEnginePluginOutputPath` only when a build should prepare a local managed deployment folder:

```powershell
dotnet build .\MyPlugin.csproj --configuration Release `
  -p:CheatEnginePluginOutputPath=C:\CheatEngineDeploy\MyPlugin
```

`PrepareCheatEnginePluginDeployment` runs only for the marked plugin profile and only when that property is non-empty.
It validates the plugin DLL, manifests, Client/SDK managed closure, and the SDK Lua bridge before anything is written
(`CECLIENT010` to `CECLIENT015`), stages the complete output, then replaces each destination file with Windows
write-through replacement semantics (`CECLIENT016` when that fails). It does not inspect or change a Cheat Engine
installation, runtime configuration, or plugin list. Windows cannot atomically replace a non-empty directory, so deploy
while the plugin is disabled; destination files are individually never copied in a partially written state.

## Cleanup diagnostics and redaction

Disable runs every cleanup stage even after an earlier stage fails, in this order: `CleanupScope` (the main-thread
cleanup scope), `ModuleCallbacks` (application hook, then modules in reverse order), `ModuleNotifications` (persistent
module-state finalization, in reverse module order), `ModuleResources` (module-owned resources, in reverse module
order), `ClientResources` (Client-owned Cheat Engine resources, while the SDK context is still attached), then `Scope`,
`Provider`, and `Configuration`. One failure is rethrown unchanged; several are reported
together as one `AggregateException` in attempt order. Core applies the same rule to its own resource registries, so a
faulty module or lease never prevents the next release.

Once per enable, before the modules start, event 20 (`ActivationIdentified`, Information) identifies the activation:
epoch, plugin type name, CheatEngine.Client version, the consumed CheatEngine.SDK version and NuGet content hash
embedded at build time, the informational version of the loaded `CheatEngine.SDK.Engine` with a label that says whether
it is the reviewed package, another release of the supported major that the package gate accepts, or a release outside
that range, the package evidence state, and the supported host profile id `ce-7.7.0.10621-x64-managed-hostfxr`. It is
built from assembly metadata only: no path, no file read, and no Lua call. The Core diagnostic events (1000–1800) are
described in the
[`CheatEngine.Client.Core` README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Core/README.md#diagnostics-events).

Each failed stage is logged as event 6 with the activation epoch, the stable stage name, and the exception **type**
name only; event 7 reports how many stages were attempted and how many failed; event 5 reports the failure count.
Hosting never logs exception messages, addresses, values, symbol expressions, file paths, or Lua text: those are user
data and belong to the application's explicit opt-in; `CheatEngineFailure.ToString()` follows the same rule. Logging is
best effort: a logging provider that throws cannot abort enable, disable, or any remaining cleanup stage.

After the `ClientResources` stage and before the scope is disposed, Hosting reads CheatEngine.SDK's sticky external
Lua state reset fact once. When CheatEngine.SDK detected, during the activation or during those releases, that Cheat
Engine replaced its Lua state outside the plugin's control, event 8 (`ExternalLuaStateResetDetected`, Warning, epoch
only) says so: Lua work is refused until the next enable, and the Lua-bound releases were refused rather than made into
the replacement state. The read is a lock-free flag read, not a runtime snapshot: once CheatEngine.SDK detected the
reset it refuses every Lua admission, the snapshot's included. A read that fails changes nothing. A reset that
CheatEngine.SDK first detects when it detaches Lua, after the Client cleanup, is reported only by the SDK's own
`LuaStateReplacedExternally:` host log line.

## Cheat Engine host log (opt-in)

`builder.Logging.AddCheatEngineHostLog()` adds a logging provider that writes to CheatEngine.SDK's host log
(`CheatEngine.SDK.Hosting.Diagnostics.HostLog`), whose default sink is the Windows debug output of the Cheat Engine
process, shown by an attached debugger or a debug-output viewer. Nothing is added by default.

- Levels map to the four host log levels: `Trace` and `Debug` to `Trace`, `Information` to `Information`, `Warning` to
  `Warning`, and `Error` and `Critical` to `Error`; `None` is never written. An entry is written only when the logging
  filters admit it **and** `HostLog.IsEnabled` accepts its host level. `HostLog.MinimumLevel` is `Information` by
  default, so `Debug` and `Trace` entries need `HostLog.MinimumLevel = HostLogLevel.Trace`.
- By default an entry is `category[event id]: template`, the **message template** of the entry (for example
  `Cheat Engine Client activation {Epoch} enabled.`), followed by the exception type name. Placeholder values and
  exception messages are never written, because they can hold addresses, values, symbol expressions, paths, or Lua text
  (Q46). The template is written as the caller passed it: a message built by string interpolation, such as
  `logger.LogInformation($"Read {address}")`, is its own template and carries its values. Plugin code keeps them out of
  the host log only by logging constant structured templates or `LoggerMessage` methods, as the Client's own events do.
  `AddCheatEngineHostLog(options => options.IncludeFormattedMessages = true)` writes the formatted message and the
  exception instead; use it only to troubleshoot on a machine you control.
- The provider is added once: a later call adds nothing and keeps the options of the first call.
- The host log, its sink, and its minimum level belong to CheatEngine.SDK and are shared by every plugin that loads the
  same SDK assemblies. A sink that routes host log entries back into `ILogger` is contained: the host log drops the
  re-entrant entry instead of recursing.

CheatEngine.SDK can also write its own bounded identification line, `CheatEngineSdkIdentification` (SDK version, native
bridge fingerprint, bound Lua module hash, Cheat Engine and runtime versions, never a user path), at the start of every
enable attempt. It is off by default. Set `HostLog.IdentifyOnEnable = true` from a `[ModuleInitializer]` method, which
runs before any plugin code, so that it also covers the first enable; or set the environment variable
`CHEATENGINE_SDK_IDENTIFY_ON_ENABLE=1` for the Cheat Engine process, without rebuilding the plugin. Either one is
enough. The Client's own identification is event 20 above. A plugin assembly is the application Cheat Engine loads, so
the library warning CA2255 on a module initializer does not apply to it:

```csharp
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using CheatEngine.SDK.Hosting.Diagnostics;

namespace MyPlugin;

internal static class HostLogSetup
{
    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255", Justification = "A plugin assembly is the application Cheat Engine loads.")]
    internal static void IdentifyEveryEnable()
    {
        HostLog.IdentifyOnEnable = true;
    }
}
```
