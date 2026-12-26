# Upgrade a plugin to Client 2

## From Client 2.0 to 2.1

Update every direct `CheatEngine.Client*` reference to `2.1.0` and your direct `CheatEngine.SDK` reference
to `3.1.0`. Keep your existing lifecycle overrides and target framework. Restore and rebuild the plugin
and its modules, then deploy the complete output. The new SDK supplies the typed structure catalog and
the protected Lua execution path used by Client.

- Inject [`IStructureInspectionClient`](CLIENT-GUIDE.md#inspect-global-structure-definitions) to read global
  layouts. There is no new member to implement on `ICheatEngineClient`.
- Existing value scan loops still work. [`GetNextRequest`](CLIENT-GUIDE.md#page-through-value-scan-results)
  is optional and carries the same experimental diagnostic as the rest of the value scan API.
- Existing doctor commands still check the build output. Supply [the optional host paths](src/CheatEngine.Client.Hosting/README.md#read-only-output-doctor)
  for architecture, framework and runtime diagnostics.

## From Client 1.x to 2.1

**Rebuild the plugin and its modules together.** Client 2 targets SDK 3. Changing only the DLLs in a deployed
plugin directory can leave a class overriding a lifecycle method that no longer exists.

| Your code | What to change |
| --- | --- |
| A plugin derived from `CheatEngineClientPlugin` | Keep `Configure`, `OnClientEnabled` and `OnClientDisabling`. Upgrade both packages and rebuild. Hosting implements the two new SDK callbacks for you. |
| A plugin derived directly from `CheatEnginePlugin` | Add `PluginContext context` to **both** overrides. Follow the [SDK migration guide](https://github.com/CheatEngineNet/CheatEngine.SDK/blob/7ca41f85eb31a31cd10299514fb6964c88809c35/MIGRATION.md). Client remains optional. |
| A module or a service | Keep your constructor and module signatures. Check that shutdown tolerates partial initialization and that the next enable gets fresh services. |
| An existing .NET 10 project | Keep `net10.0` for a .NET 10 host. New templates default to `net11.0`. Use `--framework net10.0` to opt in to the earlier target. |

## Use the new host services

No interface implementation changes are required for these additions. Rebuild with Client 2 and SDK 3,
then inject `CheatEngine.Client.Assembly.IAssemblyCommentClient` or
`CheatEngine.Client.Inspection.IHostDiagnosticsClient` into an activation service. The published Client 1.2
packages do not contain these services. See [the Client guide](CLIENT-GUIDE.md#edit-a-disassembler-comment).

## Update the project

Client 1.2.x uses SDK 2.x. For example, an existing plugin can have these references.

```xml
<PackageReference Include="CheatEngine.Client" Version="1.2.0" />
<PackageReference Include="CheatEngine.SDK" Version="2.0.2" />
```

For Client 2, reference both packages directly. Use the same version for every Client package you install.
The SDK range is `[3.1.0, 4.0.0)`.

```xml
<PackageReference Include="CheatEngine.Client" Version="2.1.0" />
<PackageReference Include="CheatEngine.SDK" Version="3.1.0" />
```

Choose the target that matches the host runtime. The Client package version stays the same.

| Plugin target | Template language | Microsoft.Extensions package floor |
|---|---|---|
| `net11.0` (default) | C# 15 | 11.0.1 |
| `net10.0` | C# 14 | 10.0.16 |

If you reference Microsoft.Extensions packages directly, align their versions with the selected target.
For example, a .NET 10 plugin using JSON settings can keep Microsoft.Extensions.Configuration.Json 10.0.16.
A .NET 11 plugin with the same direct reference should use 11.0.1 or a later compatible patch.
You can keep existing C# 14 source on either framework.

Keep the x64 plugin profile and the unsafe opt-in used by generated code. The SDK supplies
the entry point, analyzers and native Lua bridge. The Client package supplies Hosting, Microsoft DI and the
module generator. Refresh your plugin's lock file and review the resolved versions before updating CI.
Use a fresh output directory so no old assemblies survive deployment.

## Keep the same Lua function

Before and after the upgrade, a Client plugin can expose `greet("Ada")` with the same code. Replace the sample
plugin entry point and sample modules with this file in a project using the [plugin profile](CLIENT-GUIDE.md#quick-start).

```csharp
using CheatEngine.Client.Hosting;
using CheatEngine.Client.Lua;
using CheatEngine.SDK.Annotations.Lua;
using CheatEngine.SDK.Annotations.Plugin;

namespace MyPlugin;

[CheatEnginePlugin("Greeting")]
public sealed class Plugin : CheatEngineClientPlugin
{
    protected override void Configure(CheatEnginePluginBuilder builder)
    {
        builder.Client.AddLuaModule<CommandsModule>();
    }
}

[CheatEngineLuaModule(typeof(Commands), "plugin")]
internal sealed partial class CommandsModule : ILuaModule;

internal static partial class Commands
{
    [LuaFunction("greet")]
    public static string Greet(string name) => $"Hello, {name}!";
}
```

Hosting creates a provider and scope for each enable. Register your services through `builder.Services`
and receive them in module constructors. Avoid storing a client, a scoped service or a registration in a static
field. Adding Client services to a standalone service collection does not create a Cheat Engine activation.
Use Hosting to supply the current SDK context.

- On enable, Client starts modules in registration order. A name collision fails registration by default.
- On failed enable, Client stops the partial activation. A module whose `OnEnabled` started can be asked to
  clean up even if it threw. Check which resources were acquired. A rollback request prevents later modules and the plugin hook from starting
  even when the callback returns normally.
- On disable, stop background work when `Stopping` is cancelled. Modules shut down in reverse order.
  Client releases the registration only while it still owns the global in the same Lua state.
  A later enable receives a fresh client. Calls through the previous activation are rejected.

## Build from source

From the Client checkout on Windows x64, install .NET SDK 11.0.101 and 10.0.405. Use PowerShell 7.
The verification script builds the pinned SDK checkout, packs Client, runs a consumer and builds the template
for each target. Its temporary feeds and caches are removed on exit. If SDK 10 lives in a separate directory,
pass `-DotNet10 C:\path\to\dotnet.exe` to the last command.

```powershell
git submodule update --init --recursive
pwsh -NoProfile -File eng/dotnet11/Verify.ps1 -SdkCandidate
```

For a local plugin, create a private feed with the same SDK pin. Run these commands from the Client checkout
in a fresh PowerShell session. Use an empty directory for each run.

```powershell
$review = [IO.Directory]::CreateTempSubdirectory('ClientReview-').FullName
./eng/dotnet11/New-SdkCandidate.ps1 -OutputDirectory $review
$env:CheatEngineSdkSourceMode = 'false'
$env:NUGET_PACKAGES = Join-Path $review 'cache'
$locks = "-p:CheatEngineClientCandidateLockDirectory=$review/locks"
dotnet restore CheatEngine.Client.slnx --locked-mode --configfile "$review/NuGet.Config" $locks
dotnet build CheatEngine.Client.slnx -c Release --no-restore -p:MinVerVersionOverride=2.1.0 $locks
dotnet pack CheatEngine.Client.slnx -c Release --no-build -p:MinVerVersionOverride=2.1.0 $locks -o "$review/client"
```

From your plugin directory in the same session, use the references above and restore from both local
directories. Keep the candidate in the private cache. Do not publish it or reuse the local hashes as evidence
for a signed release.

```powershell
$feed = New-Item -ItemType Directory -Path "$review/plugin-feed"
Copy-Item "$review/client/*.nupkg", "$review/sdk/*.nupkg" -Destination $feed
dotnet restore --force-evaluate "-p:RestoreAdditionalProjectSources=$($feed.FullName)"
dotnet build -c Release --no-restore -warnaserror
```

## Verify activation

Deploy the complete output folder to a host with matching .NET runtime frameworks. In Cheat Engine, enable
the plugin and run `print(greet("Ada"))` in the Lua window. Expect `Hello, Ada!`. Disable the plugin,
check that its global is gone, then enable it again and repeat the call. If another plugin replaced the
global, its replacement must survive disable. Repeat the test in separate hosts for each runtime you support.

## Other API areas

The [package guide](README.md#packages-and-direct-sdk-reference) lists the available entry points. The existing
typed process, table, symbol, runtime, memory and scanning calls keep their names and result types. Keep checking
capabilities and disposing leases you own. Existing experimental APIs still require their explicit opt-ins.
The only changed public signatures in Hosting are the two sealed lifecycle overrides. Downstream hosts such as
MCP must update both source pins, recompile and verify plugin loading before adopting this pair.
