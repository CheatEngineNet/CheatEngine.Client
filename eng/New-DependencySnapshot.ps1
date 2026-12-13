# Run from the repository root after a locked restore. Keep the detector and checksum in sync with the SDK.
$ErrorActionPreference = 'Stop'
$detectorVersion = '8.0.1'
$detectorAsset = 'component-detection-win-x64.exe'
$detectorSha256 = '9539f792cd2ae7d719922db45df763ec4454cc380fbfcbe685da9a90c1b39cf2'
$work = Join-Path $PWD 'artifacts/dependency-scan'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$detector = Join-Path $work $detectorAsset
$manifest = Join-Path $work 'scan.json'
if (!(Test-Path -LiteralPath $detector -PathType Leaf)) {
    Invoke-WebRequest -Uri "https://github.com/microsoft/component-detection/releases/download/v$detectorVersion/$detectorAsset" `
        -OutFile $detector -MaximumRetryCount 3 -RetryIntervalSec 5
}
if ((Get-FileHash -LiteralPath $detector -Algorithm SHA256).Hash -ine $detectorSha256) {
    throw "Unexpected SHA-256 for $detectorAsset v$detectorVersion."
}
& $detector scan --SourceDirectory $PWD.Path --ManifestFile $manifest --DetectorCategories NuGet --Output $work --LogLevel Warning
if ($LASTEXITCODE) { throw "Component Detection failed with exit code $LASTEXITCODE." }

# The NuGet detector also reports .NET SDK and target framework identities. They have no package URL.
# Index only package components, then retain direct and transitive edges between them in each project.
$scan = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json -AsHashtable
$packages = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
foreach ($found in $scan.componentsFound) {
    $component = $found.component
    if ($component.type -ceq 'NuGet') {
        $packages[$component.id] = "pkg:nuget/$($component.name.Replace('@', '%40'))@$($component.version)"
    }
}

$manifests = [ordered]@{}
foreach ($location in $scan.dependencyGraphs.Keys | Sort-Object) {
    $path = [IO.Path]::GetRelativePath($PWD.Path, [IO.Path]::GetFullPath($location, $PWD.Path)).Replace('\', '/')
    if ($path.StartsWith('../', [StringComparison]::Ordinal) -or [IO.Path]::IsPathRooted($path)) {
        throw "Unexpected dependency manifest outside the checkout."
    }
    # Local packaging checks leave old archives in artifacts. A snapshot describes restored projects only.
    if ($path -like 'artifacts/*' -or $path -notlike '*.csproj') { continue }

    $graph = $scan.dependencyGraphs[$location]
    $resolved = [ordered]@{}
    foreach ($id in $graph.graph.Keys | Sort-Object) {
        if (!$packages.ContainsKey($id)) { continue }
        $url = $packages[$id]
        $children = @($graph.graph[$id] | Where-Object { $_ -and $packages.ContainsKey($_) } |
            ForEach-Object { $packages[$_] } | Sort-Object -Unique)
        $resolved[$url] = [ordered]@{
            package_url  = $url
            relationship = if ($graph.explicitlyReferencedComponentIds -ccontains $id) { 'direct' } else { 'indirect' }
            scope        = if ($graph.developmentDependencies -ccontains $id) { 'development' } else { 'runtime' }
            dependencies = [string[]] $children
        }
    }
    if ($resolved.Count) {
        $manifests[$path] = @{ name = $path; file = @{ source_location = $path }; resolved = $resolved }
    }
}

$urls = @($manifests.Values | ForEach-Object { $_.resolved.Keys } | Sort-Object -Unique)
[xml] $versions = Get-Content -Raw -LiteralPath Directory.Packages.props
$roslyn = $versions.SelectSingleNode("//PackageVersion[@Include='Microsoft.CodeAnalysis.CSharp']").GetAttribute('Version')
if ($urls -notcontains "pkg:nuget/Microsoft.CodeAnalysis.CSharp@$roslyn") {
    throw "Missing Microsoft.CodeAnalysis.CSharp $roslyn in the locked dependency graph."
}
# The SDK 11 restore includes both target frameworks. Component Detection retains each version as a separate node.
foreach ($property in 'ClientExtensions11Version', 'ClientExtensions10Version') {
    $version = $versions.SelectSingleNode("/Project/PropertyGroup/$property").InnerText.Trim()
    if ($urls -notcontains "pkg:nuget/Microsoft.Extensions.DependencyInjection@$version") {
        throw "Missing Microsoft.Extensions.DependencyInjection $version ($property) in the locked dependency graph."
    }
}

$snapshot = [ordered]@{
    version   = 0
    sha       = $env:SNAPSHOT_SHA
    ref       = $env:SNAPSHOT_REF
    job       = @{ correlator = $env:SNAPSHOT_CORRELATOR; id = $env:SNAPSHOT_JOB_ID; html_url = $env:SNAPSHOT_JOB_URL }
    detector  = @{ name = 'Microsoft Component Detection'; version = $detectorVersion; url = 'https://github.com/microsoft/component-detection' }
    scanned   = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ', [Globalization.CultureInfo]::InvariantCulture)
    manifests = $manifests
}
New-Item -ItemType Directory -Force -Path artifacts/dependency-snapshot | Out-Null
$snapshot | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath artifacts/dependency-snapshot/snapshot.json -Encoding utf8NoBOM
Write-Output "Detected $($urls.Count) distinct NuGet packages across $($manifests.Count) manifests."
