<div align="center">

# CheatEngine.Client

Build a C# plugin with typed host operations and a fresh service scope on each enable.

[![CI](https://img.shields.io/github/actions/workflow/status/CheatEngineNet/CheatEngine.Client/main-ci.yml?branch=main&style=flat-square)](https://github.com/CheatEngineNet/CheatEngine.Client/actions/workflows/main-ci.yml)
[![NuGet](https://img.shields.io/nuget/v/CheatEngine.Client?style=flat-square)](https://www.nuget.org/packages/CheatEngine.Client)

[Documentation](https://cheatenginenet.github.io/docs/client/) · [Quick start](#quick-start) · [Client guide](CLIENT-GUIDE.md) · [Migrate to Client 2](MIGRATION.md) · [Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Join the Discord](https://discord.gg/2xRrEEW7H)

</div>

<a id="context"></a>
<a id="why-this-project-exists"></a>
<a id="how-it-helps-improve-cheat-engine-plugin-projects"></a>

> **Client 2.1 requires SDK 3.1 or later in the 3.x line.** [Upgrade both packages and rebuild your plugin](MIGRATION.md).
> Keep `net10.0` for .NET 10 hosts. New projects default to `net11.0`.

Use `ICheatEngineClient` to check runtime capabilities, configure services and manage resources for one plugin activation.
[CheatEngine.SDK](https://github.com/CheatEngineNet/CheatEngine.SDK) owns the native host boundary and Lua bindings.
[CheatEngine.Mcp](https://github.com/CheatEngineNet/CheatEngine.Mcp) uses Client to connect those operations to MCP clients.

Product projects, including the Lua generator and plugin template, live directly under [src/](src/).

<a id="whats-in-the-source-build"></a>

## New in Client 2.1

Client 2.1 adds [structure inspection](CLIENT-GUIDE.md#inspect-global-structure-definitions),
[scan result paging helpers](CLIENT-GUIDE.md#page-through-value-scan-results) and
[optional host checks](src/CheatEngine.Client.Hosting/README.md#CECLIENT019).
Existing Client 2 plugins can keep their lifecycle overrides. Check the
[host verification limits](tests/CheatEngine.Client.Tests/LiveQualification/Evidence/WAIVERS.md)
before deploying to another machine.

## What's new in Client 2

- [Save scan results and sample progress](VALUE-SCAN-RESULTS.md) while keeping your existing first and next scan calls.
- [Inspect table records](TABLE-DETAILS.md), [check symbols and modules](INSPECTION-DETAILS.md) or
  [preview instruction bytes](INSTRUCTION-DETAILS.md).
- [Edit disassembler comments and inspect host state](CLIENT-GUIDE.md#edit-a-disassembler-comment).
- [Manage plugin subscriptions and a local debugger session](DEVELOPMENT-TOOLS.md).

Use the [Client guide](CLIENT-GUIDE.md#choose-a-workflow) to choose which services to inject for each plugin activation.

## Requirements

Use Windows x64 and a managed Cheat Engine 7.7 host.
[Check the host runtime](https://cheatenginenet.github.io/docs/compatibility/#check-the-host) before choosing a template.

| Host | Template | Target |
| --- | --- | --- |
| .NET 11 | `dotnet new ceplugin --name MyPlugin` | `net11.0` by default |
| .NET 10 | `dotnet new ceplugin --name MyPlugin --framework net10.0` | `net10.0` |

## Quick start

Install the template in an empty working directory and create a plugin. For a .NET 10 host, add
`--framework net10.0` to the second command.

```powershell
dotnet new install CheatEngine.Client.Templates@2.1.0
dotnet new ceplugin --name MyPlugin
Set-Location MyPlugin
dotnet build -c Release
```

Keep the complete output directory together. In **Edit > Settings > Plugins**, add the generated DLL and enable it.
To check activation without a target, use the [read-only example](https://cheatenginenet.github.io/docs/client/getting-started/#add-a-read-only-activation-check).

<a id="minimal-plugin-shape"></a>
<details>
<summary><strong>Minimal plugin</strong> &nbsp; Log the result of a runtime check on enable</summary>

```csharp
using CheatEngine.Client;
using CheatEngine.Client.Hosting;
using CheatEngine.Client.Modules;
using CheatEngine.SDK.Annotations.Plugin;
using Microsoft.Extensions.Logging;

namespace MyPlugin;

[CheatEnginePlugin("Client Status")]
public sealed class Plugin : CheatEngineClientPlugin
{
    protected override void Configure(CheatEnginePluginBuilder builder)
    {
        builder.Logging.AddCheatEngineHostLog();
        builder.Client.AddModule<HostStatusModule>();
    }
}

public sealed class HostStatusModule(ILogger<HostStatusModule> logger) : ICheatEngineClientModule
{
    public void OnEnabled(ICheatEngineClient client)
    {
        if (client.Runtime.TryGetSnapshot(out _, out _))
        {
            logger.LogInformation("Client captured a runtime snapshot.");
            return;
        }

        logger.LogWarning("Client could not capture a runtime snapshot.");
    }

    public void OnDisabling(ICheatEngineClient client)
    {
    }
}
```

</details>

## The plugin lifecycle

1. Register modules in `Configure`. They receive the current client in `OnEnabled`.
2. Check [capabilities](CLIENT-GUIDE.md#capability-status) before depending on an optional host feature.
3. Release owned resources in `OnDisabling`. Discard client references when that call returns. A later enable creates a new scope.

<a id="failures-exceptions-and-cancellation"></a>
<a id="capability-status"></a>
<a id="not-offered-in-10"></a>

[Lifecycle and rollback](CLIENT-GUIDE.md#the-plugin-lifecycle) · [Failure handling](CLIENT-GUIDE.md#failures-exceptions-and-cancellation) · [Scope and limits](CLIENT-GUIDE.md#not-offered-in-10)

## Packages and direct SDK reference

Keep direct references to `CheatEngine.Client` and `CheatEngine.SDK` in the plugin project.
The SDK provides the generator and native Lua bridge.
Client 2.1.x requires CheatEngine.SDK 3.1.0 or newer in the 3.x line.
Keep all seven Client packages on the same version.

| Project | Purpose |
| --- | --- |
| [Client](src/CheatEngine.Client/README.md) | Package facade and plugin overview |
| [Hosting](src/CheatEngine.Client.Hosting/README.md) | Activation, cleanup and build diagnostics |
| [Dependency injection](src/CheatEngine.Client.Extensions.DependencyInjection/README.md) | Registration and options |
| [Fluent](src/CheatEngine.Client.Fluent/README.md) | Memory and scanning builders |
| [Abstractions](src/CheatEngine.Client.Abstractions/README.md) | Contracts and failure vocabulary |
| [Core](src/CheatEngine.Client.Core/README.md) | SDK-facing implementation |

## Versioning and compatibility

Client 2 ships both targets in the same packages. NuGet selects the matching assemblies when you restore.
New plugins default to .NET 11 with C# 15 and Microsoft.Extensions 11.0.1.
Existing `net10.0` plugins keep C# 14 and Microsoft.Extensions 10.0.16, even when building with SDK 11.
Both targets include XML documentation for IntelliSense.
Review the [compatibility policy](CLIENT-GUIDE.md#versioning-and-compatibility) before implementing an interface.

- **Frozen for all of 2.x:** the *Implementable* interfaces (`ILuaModule`, `ILuaOperation<TResult>`,
  `ILuaResultMapper<TSource, TResult>`, `IMemoryCodec<T>`, `ICheatEngineClientModule`,
  `ICheatEngineClientModuleDeactivationNotification` and `ICheatEngineClientResourceCleanup`) never gain, lose or change a
  member.
- **Call-only interfaces** can gain members in minor releases.
- **Experimental APIs** require an explicit diagnostic opt-in.

<a id="aot-trimming-and-deployment"></a>
<a id="build-and-validation"></a>
<a id="building-with-an-sdk-source-checkout"></a>
<a id="security-and-scope"></a>

## Build from source

Clone recursively to include the pinned SDK. The repository uses .NET SDK 11.0.101 and tests .NET SDK 10.0.405 separately.

```powershell
git submodule update --init --recursive
dotnet restore CheatEngine.Client.slnx --locked-mode
dotnet build CheatEngine.Client.slnx -c Release --no-restore
```

[SDK source selection](CLIENT-GUIDE.md#building-with-an-sdk-source-checkout) · [Validation](CONTRIBUTING.md#build-and-test) · [Deployment](CLIENT-GUIDE.md#aot-trimming-and-deployment) · [Security](SECURITY.md) · [License](LICENSE)
