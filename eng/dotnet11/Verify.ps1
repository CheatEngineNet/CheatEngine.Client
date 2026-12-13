# Run from the repository root with both SDKs installed.
[CmdletBinding()]
param(
    [switch] $SdkCandidate,
    [string] $DotNet10 = 'dotnet'
)

$ErrorActionPreference = 'Stop'
if ($SdkCandidate -and $env:PRODUCTION_PACKAGES -eq 'true') { throw 'A production build must use the published SDK.' }
if ($env:CHEATENGINE_SDK_PACKAGE_SOURCE -or $env:CheatEngineClientCandidateLockDirectory -or $env:CHEATENGINE_CLIENT_TEST_LOCKS) {
    throw 'Clear SDK package overrides before verification. Use -SdkCandidate to test the pinned submodule.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$temporary = [IO.Directory]::CreateTempSubdirectory('CheatEngine.Client.net11-')
$packageDirectory = Join-Path $temporary.FullName 'packages'
$previous = @{}
foreach ($name in @('CheatEngineSdkSourceMode', 'CHEATENGINE_CLIENT_PACKAGE_SOURCE', 'CHEATENGINE_SDK_PACKAGE_SOURCE', 'CHEATENGINE_CLIENT_TEST_LOCKS', 'MSBUILDDISABLENODEREUSE', 'DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER')) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
try {
    # Build nodes can otherwise keep SBOM task assemblies open in the temporary package cache.
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER = '1'
    Push-Location $root
    $selectedSdk = dotnet --version
    if ($LASTEXITCODE -ne 0 -or $selectedSdk -ne '11.0.101') { throw 'Expected .NET SDK 11.0.101.' }
    foreach ($mode in @('true', 'false')) {
        $env:CheatEngineSdkSourceMode = $mode
        $restoreOptions = @()
        $properties = @()
        if ($mode -eq 'false' -and $SdkCandidate) {
            $candidate = Join-Path $temporary.FullName 'candidate'
            & "$PSScriptRoot/New-SdkCandidate.ps1" -OutputDirectory $candidate
            $env:CHEATENGINE_SDK_PACKAGE_SOURCE = Join-Path $candidate 'sdk'
            $properties = @("-p:CheatEngineClientCandidateLockDirectory=$candidate/locks")
            $restoreOptions = @('--configfile', "$candidate/NuGet.Config", '--packages', "$candidate/cache")
        }
        dotnet restore "$root/CheatEngine.Client.slnx" --locked-mode @properties @restoreOptions
        if ($LASTEXITCODE -ne 0) { throw "SDK 11 locked restore failed (source mode $mode)." }
        dotnet build "$root/CheatEngine.Client.slnx" -c Release --no-restore @properties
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
            dotnet pack "$root/CheatEngine.Client.slnx" -c Release --no-build -o $packageDirectory @properties
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 pack failed.' }
            foreach ($framework in @('net10.0', 'net11.0')) {
                $directory = Join-Path $temporary.FullName $framework
                $cli = if ($framework -eq 'net10.0') { $DotNet10 } else { 'dotnet' }
                & "$PSScriptRoot/Test-PackageConsumer.ps1" -ClientFeed $packageDirectory -WorkingDirectory $directory `
                    -Framework $framework -DotNet $cli -SdkFeed $env:CHEATENGINE_SDK_PACKAGE_SOURCE
            }
            $env:CHEATENGINE_CLIENT_PACKAGE_SOURCE = $packageDirectory
            # Only the identity tests should pass the candidate locks to their nested MSBuild calls.
            # Other tests evaluate default production paths in the same process.
            if ($SdkCandidate) { $env:CHEATENGINE_CLIENT_TEST_LOCKS = Join-Path $candidate 'locks' }
            dotnet test --project "$root/tests/CheatEngine.Client.Tests/CheatEngine.Client.Tests.csproj" -c Release --no-build --fail-skips on --filter-not-trait 'Category=SdkSourceCheckout' --filter-not-trait 'Category=LiveQualification'
            if ($LASTEXITCODE -ne 0) { throw 'SDK 11 package and template tests failed.' }
        }
    }
}
finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, ($previous[$name] ?? [NullString]::Value), 'Process')
    }
    [IO.Directory]::Delete($temporary.FullName, $true)
}
