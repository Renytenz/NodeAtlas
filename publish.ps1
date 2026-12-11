# Builds NodeAtlas, packages the release zip and updates the Dalamud repository manifest.
#
# Usage:
#   powershell -File .\publish.ps1 -Owner your-github-username
#   powershell -File .\publish.ps1 -Owner your-github-username -Changelog "Fixed marker tooltips"
#
# Then upload repo\pluginmaster.json to the repository root and repo\NodeAtlas.zip as a release
# asset named exactly NodeAtlas.zip (see README-PUBLISH.md).

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Owner,

    [string]$Repo = "NodeAtlas",

    [string]$Changelog = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "NodeAtlas\NodeAtlas.csproj"
$release = Join-Path $root "NodeAtlas\bin\Release"
$repoDir = Join-Path $root "repo"

Write-Host "Building..." -ForegroundColor Cyan
dotnet build $project -c Release | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "Build failed."
}

$dll = Join-Path $release "NodeAtlas.dll"
$manifest = Join-Path $release "NodeAtlas.json"
$deps = Join-Path $release "NodeAtlas.deps.json"

foreach ($file in @($dll, $manifest, $deps)) {
    if (-not (Test-Path $file)) {
        throw "Missing build output: $file"
    }
}

$version = (Get-Content $manifest -Raw | ConvertFrom-Json).AssemblyVersion
Write-Host "Version $version" -ForegroundColor Cyan

New-Item -ItemType Directory -Force -Path $repoDir | Out-Null

# Zip the three files at the archive root; Dalamud expects the manifest next to the dll.
$stage = Join-Path $root ".publish-stage"
if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $stage | Out-Null
# every DLL in the output, so package dependencies such as KamiToolKit are shipped too
Get-ChildItem $release -Filter *.dll | Copy-Item -Destination $stage

$icon = Join-Path $repoDir "icon.png"
if (Test-Path $icon) {
    Copy-Item $icon $stage
}
$zip = Join-Path $repoDir "NodeAtlas.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -Force
Remove-Item $stage -Recurse -Force
Write-Host "Packaged $zip" -ForegroundColor Cyan

# Update the repository manifest.
$masterPath = Join-Path $repoDir "pluginmaster.json"
$master = Get-Content $masterPath -Raw | ConvertFrom-Json
$entry = $master[0]

$base = "https://github.com/$Owner/$Repo"
$download = "$base/releases/latest/download/NodeAtlas.zip"

$entry.RepoUrl = $base
$entry.AssemblyVersion = $version
$entry.IconUrl = "https://raw.githubusercontent.com/$Owner/$Repo/main/icon.png"
$entry.DownloadLinkInstall = $download
$entry.DownloadLinkUpdate = $download
$entry.DownloadLinkTesting = $download
$entry.LastUpdate = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
if (-not [string]::IsNullOrWhiteSpace($Changelog)) {
    $entry.Changelog = $Changelog
}

$master | ConvertTo-Json -Depth 6 | Set-Content $masterPath -Encoding UTF8
Write-Host "Updated $masterPath for $Owner/$Repo" -ForegroundColor Cyan

Write-Host ""
Write-Host "Next steps (see README-PUBLISH.md):" -ForegroundColor Yellow
Write-Host "  1. Upload repo\pluginmaster.json to $Owner/$Repo (root, branch main)"
Write-Host "  2. Create a release tagged v$version with repo\NodeAtlas.zip attached as NodeAtlas.zip"
Write-Host "  3. In game: /xlplugins -> Settings -> Experimental -> Custom Plugin Repositories"
Write-Host "     Add: https://raw.githubusercontent.com/$Owner/$Repo/main/pluginmaster.json"



