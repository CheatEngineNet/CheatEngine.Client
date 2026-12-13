# Use the consumer's own SDK, template hive, NuGet cache and assets, independent of the Client build.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ClientFeed,
    [Parameter(Mandatory)]
    [string] $WorkingDirectory,
    [Parameter(Mandatory)]
    [ValidateSet('net10.0', 'net11.0')]
    [string] $Framework,
    [string] $DotNet = 'dotnet',
    [string] $SdkFeed
)

$ErrorActionPreference = 'Stop'

function Assert-RestoredExtensions {
    param([string] $Directory, [string[]] $Packages)
    $assetsPath = Join-Path $Directory 'obj/project.assets.json'
    $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
    $resolved = $assets.targets[$Framework].Keys
    foreach ($name in $Packages) {
        $id = "Microsoft.Extensions.$name"
        if ($resolved -notcontains "$id/$extensionsVersion") {
            $actual = @($resolved -like "$id/*") -join ', '
            throw "Expected $id/$extensionsVersion for $Framework in $assetsPath, found '$actual'."
        }
    }
}

$package = @(Get-ChildItem -LiteralPath $ClientFeed -Filter 'CheatEngine.Client.*.nupkg' | Where-Object { $_.Name -match '^CheatEngine\.Client\.\d' })
if ($package.Count -ne 1 -or $package[0].Name -notmatch '^CheatEngine\.Client\.(.+)\.nupkg$') { throw 'Expected one Client package.' }
$version = $Matches[1]
$template = @(Get-ChildItem -LiteralPath $ClientFeed -Filter 'CheatEngine.Client.Templates.*.nupkg')
if ($template.Count -ne 1) { throw 'Expected one Client template package.' }

$app = [IO.Directory]::CreateDirectory("$WorkingDirectory/app").FullName
$isNet10 = $Framework -eq 'net10.0'
$languageVersion = if ($isNet10) { '14.0' } else { '15.0' }
$property = if ($isNet10) { 'ClientExtensions10Version' } else { 'ClientExtensions11Version' }
[xml] $versions = Get-Content -LiteralPath "$PSScriptRoot/../../Directory.Packages.props" -Raw
$extensionsVersion = $versions.SelectSingleNode("/Project/PropertyGroup/$property").InnerText.Trim()
$pin = if ($isNet10) { "$PSScriptRoot/../dotnet10/global.json" } else { "$PSScriptRoot/../../global.json" }
Copy-Item -LiteralPath $pin -Destination "$WorkingDirectory/global.json"
$expected = (Get-Content -LiteralPath $pin -Raw | ConvertFrom-Json).sdk.version
$sdkSource = ''
$sdkMapping = ''
if ($SdkFeed) {
    $sdkSource = '<add key="sdk" value="' + [Security.SecurityElement]::Escape($SdkFeed) + '" />'
    $sdkMapping = '<packageSource key="sdk"><package pattern="CheatEngine.SDK" /></packageSource>'
}
$local = [Security.SecurityElement]::Escape($ClientFeed)
$config = Join-Path $WorkingDirectory 'NuGet.Config'
$cache = Join-Path $WorkingDirectory 'packages'
@"
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$local" />
    $sdkSource
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="CheatEngine.Client*" /></packageSource>
    $sdkMapping
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath $config

@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>$Framework</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup><PackageReference Include="CheatEngine.Client" Version="[$version]" /></ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$app/Consumer.csproj"
@'
using System;
using System.Reflection;
using System.Runtime.Versioning;
var assembly = typeof(CheatEngine.Client.ICheatEngineClient).Assembly;
var target = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
Console.WriteLine($"{assembly.GetName().Name} selected {target}");
return target == AppContext.TargetFrameworkName ? 0 : 1;
'@ | Set-Content -LiteralPath "$app/Program.cs"

$previous = @{}
foreach ($name in @('DOTNET_NEW_HOME', 'DOTNET_CLI_HOME', 'DOTNET_GENERATE_ASPNET_CERTIFICATE', 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH')) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
Push-Location $WorkingDirectory
try {
    $env:DOTNET_NEW_HOME = $env:DOTNET_CLI_HOME = [IO.Directory]::CreateDirectory("$WorkingDirectory/cli").FullName
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
    $selected = & $DotNet --version
    if ($LASTEXITCODE -or $selected -ne $expected) { throw "Expected .NET SDK $expected for $Framework, got $selected." }
    Write-Host "Checking $Framework package and plugin with .NET SDK $selected"
    & $DotNet restore "$app/Consumer.csproj" --configfile $config --packages $cache
    if ($LASTEXITCODE) { throw "$Framework consumer restore failed." }
    Assert-RestoredExtensions -Directory $app -Packages 'DependencyInjection'
    & $DotNet build "$app/Consumer.csproj" -c Release --no-restore -warnaserror
    if ($LASTEXITCODE) { throw "$Framework consumer build failed." }
    & $DotNet run --project "$app/Consumer.csproj" -c Release --no-build
    if ($LASTEXITCODE) { throw "$Framework consumer execution failed." }

    & $DotNet new install $template[0].FullName --force
    if ($LASTEXITCODE) { throw "$Framework plugin template installation failed." }
    # Check that the default is .NET 11 and .NET 10 can be selected explicitly.
    $options = if ($isNet10) { @('--framework', $Framework) } else { @() }
    & $DotNet new ceplugin --name ConsumerPlugin --output plugin --no-restore @options
    if ($LASTEXITCODE) { throw "$Framework plugin template instantiation failed." }
    $project = Join-Path $WorkingDirectory 'plugin/ConsumerPlugin.csproj'
    $content = [IO.File]::ReadAllText($project)
    if (-not $content.Contains("<TargetFramework>$Framework</TargetFramework>")) { throw "The generated plugin must target $Framework." }
    & $DotNet restore $project --configfile $config --packages $cache
    if ($LASTEXITCODE) { throw "$Framework plugin restore failed." }
    Assert-RestoredExtensions -Directory (Split-Path -Parent $project) -Packages 'Configuration.Json', 'DependencyInjection'
    $language = & $DotNet msbuild $project -getProperty:LangVersion
    if ($LASTEXITCODE -or $language -ne $languageVersion) {
        throw "Expected C# $languageVersion for the $Framework plugin, got '$language'."
    }
    & $DotNet build $project -c Release --no-restore -warnaserror
    if ($LASTEXITCODE) { throw "$Framework plugin build failed." }
    # Invoke the profile directly so an incompatible target is rejected by CECLIENT005 itself.
    $output = @(& $DotNet msbuild $project -t:CheatEngineClientValidatePluginProjectProfile "-p:TargetFramework=$Framework-windows" 2>&1)
    if ($LASTEXITCODE -eq 0 -or ($output -join "`n") -notmatch 'error CECLIENT005') {
        throw "The invalid plugin target did not fail with CECLIENT005: $($output -join "`n")"
    }
}
finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, ($previous[$name] ?? [NullString]::Value), 'Process')
    }
}
