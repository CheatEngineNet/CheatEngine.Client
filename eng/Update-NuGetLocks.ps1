[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Run this helper on Windows to regenerate Native AOT locks.' }
Set-Location (Join-Path $PSScriptRoot '..')

function Invoke-LockRestore {
    param([string] $Target, [switch] $Locked, [string[]] $Properties = @())
    $mode = if ($Locked) { '--locked-mode' } else { '--force-evaluate' }
    dotnet restore $Target $mode @Properties
    if ($LASTEXITCODE -ne 0) { throw "Restore of '$Target' failed (exit $LASTEXITCODE)." }
}

# The standalone template has no access to the repository's central package versions.
$templatePath = Join-Path (Get-Location) 'src/CheatEngine.Client.Templates/content/CheatEngine.Plugin/CheatEngine.Plugin.csproj'
[xml] $centralVersions = Get-Content -Raw -LiteralPath 'Directory.Packages.props'
$template = [IO.File]::ReadAllText($templatePath)
$updatedTemplate = $template
$versionProperties = @{ Include = 'ClientExtensions11Version'; Update = 'ClientExtensions10Version' }
foreach ($attribute in $versionProperties.Keys) {
    $property = $versionProperties[$attribute]
    $versions = $centralVersions.SelectNodes("/Project/PropertyGroup/$property")
    if ($versions.Count -ne 1 -or [string]::IsNullOrWhiteSpace($versions[0].InnerText)) {
        throw "Expected one $property in Directory.Packages.props."
    }
    $reference = '(<PackageReference\s+{0}="Microsoft\.Extensions\.Configuration\.Json"\s+Version=")[^"]+(?=")' -f $attribute
    if ([regex]::Matches($template, $reference).Count -ne 1) {
        throw "Expected one versioned $attribute for Microsoft.Extensions.Configuration.Json in the plugin template."
    }
    $updatedTemplate = [regex]::Replace($updatedTemplate, $reference, '${1}' + $versions[0].InnerText.Trim())
}
if ($updatedTemplate -cne $template) {
    [IO.File]::WriteAllText($templatePath, $updatedTemplate)
}

$projects = @(git ls-files -- '*.csproj')
if ($LASTEXITCODE -ne 0) { throw 'Could not enumerate tracked projects.' }
# The raw project shipped inside the dotnet-new template is not yet a buildable project.
$projects = @($projects | Where-Object {
    Test-Path -LiteralPath (Join-Path (Split-Path -Parent $_) 'packages.lock.json')
})
if ($projects.Count -eq 0) { throw 'Could not find projects with lockfiles.' }
# The coexistence fixtures opt out of CPM. Restore them independently and before
# the product graph so a solution restore does not change their lockfile format.
$fixtures = @($projects | Where-Object { $_ -like 'tests/CheatEngine.Client.LivePlugin.Coexistence/*' })
$normal = @($projects | Where-Object { $_ -notin $fixtures })
foreach ($sourceMode in @('true', 'false')) {
    foreach ($project in ($fixtures + $normal)) {
        Invoke-LockRestore $project -Properties @("-p:CheatEngineSdkSourceMode=$sourceMode")
    }
}

Invoke-LockRestore 'CheatEngine.Client.slnx' -Locked -Properties @('-p:CheatEngineSdkSourceMode=false')
Invoke-LockRestore 'CheatEngine.Client.slnx' -Locked -Properties @('-p:CheatEngineSdkSourceMode=true')
