#Requires -Version 7.0
<#
.SYNOPSIS
    Publishes win-x64 and win-arm64 and packs both Store MSIX files.

.DESCRIPTION
    Writes Ostraboard.<version>.x64.msix and Ostraboard.<version>.arm64.msix into
    artifacts/installer. ARM64 Explorer thumbnails are included only when the
    Visual Studio C++ ARM64 toolchain is installed; x64 thumbnails are always
    built when missing from the publish folder.

.EXAMPLE
    ./scripts/build-msix-all.ps1
#>
[CmdletBinding()]
param(
    [string] $Version,
    [string] $OutputFolder,
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src/SQLBI.Whiteboard/SQLBI.Whiteboard.csproj'
$thumbnailProject = Join-Path $repoRoot 'src/SQLBI.Whiteboard.ThumbnailHandler/SQLBI.Whiteboard.ThumbnailHandler.csproj'

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = (dotnet msbuild $project -getProperty:VersionPrefix --nologo).Trim()
    if ($LASTEXITCODE -ne 0) { throw "Could not read VersionPrefix from $project" }
}

$fileVersion = "$Version.0"
if ([string]::IsNullOrWhiteSpace($OutputFolder)) {
    $OutputFolder = Join-Path $repoRoot 'artifacts/installer'
}

$publishX64 = Join-Path $repoRoot 'artifacts/publish'
$thumbnailX64Out = Join-Path $repoRoot 'artifacts/thumbnail'

Write-Host '==> dotnet publish (x64, self-contained)' -ForegroundColor Cyan
if (Test-Path $publishX64) { Remove-Item $publishX64 -Recurse -Force }
New-Item -ItemType Directory -Path $publishX64 -Force | Out-Null
dotnet publish $project `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    --output $publishX64 `
    -p:Version=$fileVersion `
    -p:InformationalVersion=$Version `
    -p:ContinuousIntegrationBuild=true `
    -p:DebugType=none `
    --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish (x64) failed with exit code $LASTEXITCODE" }

$thumbnailDll = Join-Path $publishX64 'Ostraboard.ThumbnailHandler.dll'
if (-not (Test-Path $thumbnailDll)) {
    Write-Host '==> dotnet publish thumbnail handler (x64 Native AOT)' -ForegroundColor Cyan
    if (Test-Path $thumbnailX64Out) { Remove-Item $thumbnailX64Out -Recurse -Force }
    dotnet publish $thumbnailProject `
        --configuration $Configuration `
        --runtime win-x64 `
        --self-contained true `
        --output $thumbnailX64Out `
        -p:Version=$fileVersion `
        -p:InformationalVersion=$Version `
        -p:ContinuousIntegrationBuild=true `
        -p:DebugType=none `
        --nologo
    if ($LASTEXITCODE -ne 0) { throw "Thumbnail handler publish (x64) failed with exit code $LASTEXITCODE" }
    Copy-Item (Join-Path $thumbnailX64Out 'Ostraboard.ThumbnailHandler.dll') $publishX64 -Force
}

& (Join-Path $PSScriptRoot 'build-msix.ps1') `
    -Version $Version `
    -PublishFolder $publishX64 `
    -OutputFolder $OutputFolder `
    -Architecture x64

& (Join-Path $PSScriptRoot 'build-msix.arm64.ps1') `
    -Version $Version `
    -OutputFolder $OutputFolder `
    -Configuration $Configuration

Write-Host ''
Write-Host 'Store MSIX packages:' -ForegroundColor Green
Get-ChildItem $OutputFolder -Filter "Ostraboard.$Version.*.msix" -File | ForEach-Object {
    '  {0}  ({1:N1} MB)' -f $_.Name, ($_.Length / 1MB)
}