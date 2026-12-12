# Run from the repository root with both SDKs installed.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$temporary = [IO.Directory]::CreateTempSubdirectory('CheatEngine.Client.net11-')
$packageDirectory = Join-Path $temporary.FullName 'packages'
$previous = @{}
foreach ($name in @('CheatEngineSdkSourceMode', 'CHEATENGINE_CLIENT_PACKAGE_SOURCE')) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
try {
    Push-Location $root
    $selectedSdk = dotnet --version
    if ($LASTEXITCODE -ne 0 -or $selectedSdk -ne '11.0.101') { throw 'Expected .NET SDK 11.0.101.' }
    foreach ($mode in @('true', 'false')) {
        $env:CheatEngineSdkSourceMode = $mode
        dotnet restore "$root/CheatEngine.Client.slnx" --locked-mode
        if ($LASTEXITCODE -ne 0) { throw "SDK 11 locked restore failed (source mode $mode)." }
        dotnet build "$root/CheatEngine.Client.slnx" -c Release --no-restore
        if ($LASTEXITCODE -ne 0) { throw "SDK 11 build failed (source mode $mode)." }
        if ($mode -eq 'true') {
            $probe = "$root/tests/CheatEngine.Client.AotProbe/CheatEngine.Client.AotProbe.csproj"
            dotnet restore $probe --locked-mode
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 AOT probe restore failed.' }
            dotnet publish $probe -c Release --no-restore -o "$root/artifacts/net11-aot-probe"
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 AOT probe publish failed.' }
            & "$root/artifacts/net11-aot-probe/CheatEngine.Client.AotProbe.exe"
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 AOT probe failed.' }
            dotnet test --solution "$root/CheatEngine.Client.slnx" -c Release --no-build --fail-skips on --filter-not-trait 'Category=PackageConsumption' --filter-not-trait 'Category=LiveQualification'
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 portable tests failed.' }
        }
        else {
            dotnet pack "$root/CheatEngine.Client.slnx" -c Release --no-build -o $packageDirectory
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 pack failed.' }
            # Exercise the package from ordinary apps on both target frameworks.
            $package = @(Get-ChildItem $packageDirectory -Filter 'CheatEngine.Client.*.nupkg' | Where-Object { $_.Name -match '^CheatEngine\.Client\.\d' })
            if ($package.Count -ne 1 -or $package[0].Name -notmatch '^CheatEngine\.Client\.(.+)\.nupkg$') { throw 'Expected one Client package.' }
            $version = $Matches[1]
            foreach ($framework in @('net10.0', 'net11.0')) {
                $directory = Join-Path $temporary.FullName $framework
                New-Item -ItemType Directory -Force $directory | Out-Null
                @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>$framework</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup><PackageReference Include="CheatEngine.Client" Version="$version" /></ItemGroup>
</Project>
"@ | Set-Content (Join-Path $directory 'Consumer.csproj')
                @'
using System;
using System.Reflection;
using System.Runtime.Versioning;
var assembly = typeof(CheatEngine.Client.ICheatEngineClient).Assembly;
var target = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
Console.WriteLine($"{assembly.GetName().Name} selected {target}");
return target == AppContext.TargetFrameworkName ? 0 : 1;
'@ | Set-Content (Join-Path $directory 'Program.cs')
                $feed = [Security.SecurityElement]::Escape($packageDirectory)
                @"
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="CheatEngine.Client*" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content (Join-Path $directory 'NuGet.Config')
                dotnet restore "$directory/Consumer.csproj" --configfile "$directory/NuGet.Config" --packages "$directory/packages"
                if ($LASTEXITCODE -ne 0) { throw "$framework consumer restore failed." }
                dotnet build "$directory/Consumer.csproj" -c Release --no-restore
                if ($LASTEXITCODE -ne 0) { throw "$framework consumer build failed." }
                dotnet run --project "$directory/Consumer.csproj" -c Release --no-build
                if ($LASTEXITCODE -ne 0) { throw "$framework consumer execution failed." }
            }
            # Instantiate the default .NET 11 plugin template with the exact packed Client.
            $pluginHome = Join-Path $temporary.FullName 'plugin-home'
            $pluginDirectory = Join-Path $temporary.FullName 'plugin'
            New-Item -ItemType Directory -Force $pluginHome | Out-Null
            $previousNewHome = [Environment]::GetEnvironmentVariable('DOTNET_NEW_HOME', 'Process')
            $previousCliHome = [Environment]::GetEnvironmentVariable('DOTNET_CLI_HOME', 'Process')
            $previousCert = [Environment]::GetEnvironmentVariable('DOTNET_GENERATE_ASPNET_CERTIFICATE', 'Process')
            $previousTools = [Environment]::GetEnvironmentVariable('DOTNET_ADD_GLOBAL_TOOLS_TO_PATH', 'Process')
            try {
                $env:DOTNET_NEW_HOME = $pluginHome
                $env:DOTNET_CLI_HOME = $pluginHome
                $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
                $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
                $template = @(Get-ChildItem $packageDirectory -Filter 'CheatEngine.Client.Templates.*.nupkg')
                if ($template.Count -ne 1) { throw 'Expected one Client template package.' }
                dotnet new install $template[0].FullName --force
                if ($LASTEXITCODE -ne 0) { throw 'Plugin template installation failed.' }
                dotnet new ceplugin --name Net11Plugin --output $pluginDirectory --no-restore
                if ($LASTEXITCODE -ne 0) { throw 'Plugin template instantiation failed.' }
                $project = Join-Path $pluginDirectory 'Net11Plugin.csproj'
                $content = [IO.File]::ReadAllText($project)
                if (-not $content.Contains('<TargetFramework>net11.0</TargetFramework>')) { throw 'The default template target is not net11.0.' }
                dotnet restore $project --configfile "$directory/NuGet.Config" --packages "$directory/packages"
                if ($LASTEXITCODE -ne 0) { throw '.NET 11 plugin restore failed.' }
                dotnet build $project -c Release --no-restore
                if ($LASTEXITCODE -ne 0) { throw '.NET 11 plugin build failed.' }
                # Invoke the profile directly so an incompatible target is rejected by CECLIENT005 itself.
                $output = @(dotnet msbuild $project -t:CheatEngineClientValidatePluginProjectProfile -p:TargetFramework=net11.0-windows 2>&1)
                if ($LASTEXITCODE -eq 0 -or ($output -join "`n") -notmatch 'error CECLIENT005') {
                    throw "The invalid plugin target did not fail with CECLIENT005: $($output -join "`n")"
                }
            }
            finally {
                [Environment]::SetEnvironmentVariable('DOTNET_NEW_HOME', $previousNewHome, 'Process')
                [Environment]::SetEnvironmentVariable('DOTNET_CLI_HOME', $previousCliHome, 'Process')
                [Environment]::SetEnvironmentVariable('DOTNET_GENERATE_ASPNET_CERTIFICATE', $previousCert, 'Process')
                [Environment]::SetEnvironmentVariable('DOTNET_ADD_GLOBAL_TOOLS_TO_PATH', $previousTools, 'Process')
            }
            $env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = $packageDirectory
            dotnet test --project "$root/tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj" -c Release --no-build --fail-skips on --filter-not-trait 'Category=SdkSourceCheckout' --filter-not-trait 'Category=LiveQualification'
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 package and template tests failed.' }
        }
    }
}
finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process')
    }
    [IO.Directory]::Delete($temporary.FullName, $true)
}
