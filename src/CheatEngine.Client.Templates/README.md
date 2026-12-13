# CheatEngine.Client.Templates

**[Current Client documentation](https://cheatenginenet.github.io/docs/client/getting-started/)**

## Context

`CheatEngine.Client.Templates` is the content-only NuGet package that provides the `dotnet new ceplugin` template. It
creates a C# 15, .NET 11, x64, managed in-process Cheat Engine plugin whose composition starts from
`CheatEngineClientPlugin`.

## Why this project exists

Cheat Engine plugins need a direct reference to both packages below:

- `CheatEngine.Client` supplies the high-level facade, fluent API, dependency-injection composition, activation
  lifecycle, and module model.
- `CheatEngine.SDK` supplies the plugin entry-point generator and native Lua bridge build assets. Those assets are not
  guaranteed to flow through a transitive dependency.

The template makes that deployment-critical relationship explicit. Its
`<CheatEngineClientPluginProject>true</CheatEngineClientPluginProject>` marker activates Hosting's full plugin profile:
both references remain direct, exactly one Client plugin is required, and the framework, language version and x64-or-AnyCPU
profile is checked before compilation. The template defaults to `net11.0`; use
`dotnet new ceplugin --framework net10.0` for a .NET 10 host or with only the .NET 10 SDK. Each plugin needs a
compatible host runtime.

## How it helps improve CheatEngine.Client

The template turns the intended consumption model into buildable source. It exercises activation-scoped DI, generated
SDK plugin bootstrap, explicit configuration, AOB probing with a bounded copy (post-filtered global scan), typed memory
access, Address List inspection, and an application-owned Lua module. Keeping this path executable prevents package,
bootstrap, and documentation drift.

It deliberately does not imply that a Native AOT binary is loadable by Cheat Engine. The project enables AOT
compatibility analysis for the library graph, but a plugin must be deployed as the complete managed output required by
the SDK. Value scans remain experimental (`CECLIENT5001`) until their full Cheat Engine 7.7 x64 lifecycle has passed
the opt-in live gate, so the template does not use them.

## Create a plugin

The Client 2 template targets .NET 11 by default. If your Cheat Engine host loads .NET 10,
add `--framework net10.0` to `dotnet new ceplugin`. Both targets use the same Client package version.

For the published template, run the following commands in your project directory.

```powershell
dotnet new install CheatEngine.Client.Templates@2.0.0
dotnet new ceplugin --name Contoso.CheatEngine.Plugin
dotnet build .\Contoso.CheatEngine.Plugin\Contoso.CheatEngine.Plugin.csproj --configuration Release --no-restore
```

`dotnet new ceplugin --name <name>` creates the project in a `<name>` folder (`--output` chooses another folder) with a
`.gitignore` for build output, and restores it unless `--no-restore` is passed. That restore writes
`packages.lock.json`, the exact package graph of the plugin with the content hash of each package, CheatEngine.SDK's
included: commit it, and restore with `--locked-mode` on a build machine. The lock also records the
`Microsoft.NET.ILLink.Tasks` version that the .NET SDK adds for `IsAotCompatible`, which changes with the SDK, a monthly
patch included: pin the exact .NET SDK in a `global.json` (`"rollForward": "disable"`) on every machine that restores
the plugin, or regenerate the lock with `dotnet restore --force-evaluate` after each SDK update.

The template derives two names from the project name:

- the name the plugin reports to Cheat Engine, the project name in printable ASCII (`Contoso.CheatEngine.Plugin`);
- its Lua status global, the project name in ASCII lower_snake_case followed by `_status`
  (`contoso_cheat_engine_plugin_status`).

A Lua global has one owner: the Client refuses to replace a global that another plugin registered. Different project
names can derive the same global, because the derivation lowercases the name and turns each camel-case boundary and
each run of other characters, non-ASCII letters included, into `_`: `MyPlugin` and `My.Plugin` both give
`my_plugin_status`, and a name without an ASCII letter or digit gives `plugin_status`. Rename the global in the
generated `Modules/PluginLuaFunctions.cs` when another plugin exports it.

The generated project's
[README](https://github.com/CheatEngineNet/CheatEngine.Client/blob/main/src/CheatEngine.Client.Templates/content/CheatEngine.Plugin/README.md)
explains the composition, configuration, and managed deployment requirements. Keep both direct package references when
adapting the project. The generated project references the exact `CheatEngine.Client` version of this template package
and `CheatEngine.SDK` 3.0.0; keep `CheatEngine.SDK` on 3.x until a Client release says otherwise. A 4.x SDK fails the
build with `CECLIENT017`, and a version below 3.0.0 fails the restore with `NU1605`.

## Supported host profile

Client 2 uses CheatEngine.SDK 3.0.0. The table identifies the minimum host profile and its historical .NET 10
configuration. New projects default to .NET 11 and require a matching host runtime. A test on another host or
runtime does not qualify this profile.

| Item | Value |
|---|---|
| Profile id | `ce-7.7.0.10621-x64-managed-hostfxr` |
| Host executable | `cheatengine-x86_64.exe` 7.7.0.10621, machine AMD64, SHA-256 `9727076da50924e4a097b49a02155e4b34759269c3017ff31375364b8826eb4d`; not the `Cheat Engine.exe` launcher and not the `cheatengine-x86_64-SSE4-AVX2.exe` variant |
| Load profile | `managed-hostfxr`: the plugin is a framework-dependent .NET component started by Cheat Engine's nethost/hostfxr route |
| Runtime configuration | The qualification host's `ce.runtimeconfig.json` (`net10.0`), SHA-256 `68f5d81c0a17cc5bdac40bb3d5d88a624f4d31b414f7195ad847d57b0126ac2b`, is a local modification, not an installer baseline |
| Consumed SDK package | `CheatEngine.SDK` 3.0.0, [source commit 42105478](https://github.com/CheatEngineNet/CheatEngine.SDK/commit/421054787390d54c710e0c12c16eb5252bad44ac) on NuGet.org, NuGet content hash (SHA-512, base64) `RSoqt4JKDdRC01BLhezuCDLoDBEIVIWh/jT/IKQmOJBCak/sHvEP020RVA/7qDOGhiJziMym/92+eNqgnfVCPg==` |
| SDK native bridge | `build/native/cheatengine-sdk-lua-bridge.dll`, SHA-256 `aba0a8d106e5517b77a17801452f7940698f8270d2ada78cf45057a85d43ccc9` |
| Client qualification | `NotExecuted` for this Client tuple until Client qualification receipts exist for it (there is no separate qualification documentation tree; receipts, when they exist, are test-owned data under the relevant `*.Repository.Tests` project) |

Never edit an installed Cheat Engine to match this profile: its runtime configuration applies to every managed plugin of
the installation, and CheatEngine.Client never treats such an edit as a setup step. A stock installation is not a
qualified profile, and a result on this profile authorizes no x86 or ARM64 plugin claim.
