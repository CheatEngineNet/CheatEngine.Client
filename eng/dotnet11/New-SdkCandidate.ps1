# Build the exact SDK submodule for local compatibility checks before a major SDK release.
# Never upload this feed. Its archives are unsigned and their hashes can vary between builds.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $OutputDirectory,
    [switch] $PackageOnly
)

$ErrorActionPreference = 'Stop'
if ($env:PRODUCTION_PACKAGES -eq 'true') { throw 'A production build must use the published SDK.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sdk = Join-Path $root 'externals/CheatEngine.SDK'
$pin = [xml](Get-Content -LiteralPath "$root/eng/CheatEngineSdk.props" -Raw)
$version = $pin.SelectSingleNode('/Project/PropertyGroup/CheatEngineSdkVersion').InnerText
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a stable SDK version in eng/CheatEngineSdk.props.' }
$expected = git -C $root rev-parse --verify ':externals/CheatEngine.SDK'
if ($LASTEXITCODE -or $expected -notmatch '^[a-f0-9]{40}$') { throw 'Cannot read the SDK gitlink.' }
$actual = git -C $sdk rev-parse --verify HEAD
if ($LASTEXITCODE -or $actual -ne $expected) { throw "Expected SDK submodule $expected. Update the submodule first." }
$changes = git -C $sdk status --porcelain
if ($LASTEXITCODE -or $changes) { throw 'The SDK submodule must be clean to build a candidate.' }

$output = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)).FullName
if (Get-ChildItem -LiteralPath $output -Force) { throw 'Use an empty SDK candidate output directory.' }
$feed = Join-Path $output 'sdk'
$project = 'src/CheatEngine.SDK/CheatEngine.SDK.csproj'
Push-Location $sdk
try {
    dotnet restore $project --locked-mode
    if ($LASTEXITCODE) { throw 'SDK candidate locked restore failed.' }
    dotnet pack $project -c Release --no-restore "-p:MinVerVersionOverride=$version" -o $feed
    if ($LASTEXITCODE) { throw 'SDK candidate pack failed.' }
}
finally {
    Pop-Location
}

$package = Join-Path $feed "CheatEngine.SDK.$version.nupkg"
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry('CheatEngine.SDK.nuspec').Open())
    try { $nuspec = [xml] $reader.ReadToEnd() }
    finally { $reader.Dispose() }
    $metadata = $nuspec.package.metadata
    if ($metadata.id -cne 'CheatEngine.SDK' -or $metadata.version -cne $version -or $metadata.repository.commit -cne $expected) {
        throw "The package must identify CheatEngine.SDK $version at $expected."
    }
}
finally {
    $archive.Dispose()
}
$hash = [Convert]::ToBase64String([Convert]::FromHexString((Get-FileHash -LiteralPath $package -Algorithm SHA512).Hash))
Write-Host "SDK candidate $version at $expected, SHA512 $hash"
$escapedFeed = [Security.SecurityElement]::Escape($feed)
@"
<configuration>
  <packageSources>
    <clear />
    <add key="sdk" value="$escapedFeed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="sdk"><package pattern="CheatEngine.SDK" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath "$output/NuGet.Config"
if ($PackageOnly) { return }

# The only permitted difference from the committed graph is the SDK archive's hash.
# Include test projects that use project-local locks even when building with SDK 11.
$locks = [IO.Directory]::CreateDirectory("$output/locks").FullName
$solution = [xml](Get-Content -LiteralPath "$root/CheatEngine.Client.slnx" -Raw)
foreach ($entry in $solution.SelectNodes('//Project')) {
    $name = [IO.Path]::GetFileNameWithoutExtension($entry.Path)
    $source = "$root/eng/locks/net11/packages/$name.lock.json"
    if (-not (Test-Path -LiteralPath $source)) {
        $source = Join-Path (Split-Path (Join-Path $root $entry.Path)) 'packages.lock.json'
    }
    $lock = Get-Content -LiteralPath $source -Raw | ConvertFrom-Json -AsHashtable
    foreach ($target in $lock.dependencies.Values) {
        $dependency = $target['CheatEngine.SDK']
        if ($null -eq $dependency) { continue }
        if ($dependency.resolved -cne $version -or -not $dependency.contentHash) {
            throw "Expected a locked CheatEngine.SDK $version in $source."
        }
        $dependency.contentHash = $hash
    }
    $lock | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath "$locks/$name.lock.json"
}
