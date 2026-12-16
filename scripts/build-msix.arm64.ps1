#Requires -Version 7.0
<#
.SYNOPSIS
    Publishes win-arm64 and packs an unsigned Store MSIX whose Identity
    architecture is arm64.

.DESCRIPTION
    Same identity as scripts/build-msix.ps1. Uses a separate publish folder so
    an x64 payload is never packed as arm64. runFullTrust stays in the manifest;
    Partner Center will warn on it for every architecture — that is approval,
    not a pack defect (installer/msix/STORE-LISTING.md).

    Explorer .wboard thumbnails are Native AOT and need the Visual Studio C++
    ARM64 linker. That toolchain is not assumed on an x64 PC, so this pack
    ships the app and file types without the COM thumbnail server. Pass
    -IncludeThumbnail to Native-AOT it when those tools are installed.
#>
[CmdletBinding()]
param(
    [string] $Version,
    [string] $PublishFolder,
    [string] $OutputFolder,
    [string] $Configuration = 'Release',
    [switch] $IncludeThumbnail
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Test-Arm64NativeAotToolchain {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) {
        return $false
    }

    $installPath = & $vswhere -latest -products * `
        -requires Microsoft.VisualStudio.Component.VC.Tools.ARM64 `
        -property installationPath 2>$null
    return -not [string]::IsNullOrWhiteSpace($installPath)
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src/SQLBI.Whiteboard/SQLBI.Whiteboard.csproj'
$thumbnailProject = Join-Path $repoRoot 'src/SQLBI.Whiteboard.ThumbnailHandler/SQLBI.Whiteboard.ThumbnailHandler.csproj'

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = (dotnet msbuild $project -getProperty:VersionPrefix --nologo).Trim()
    if ($LASTEXITCODE -ne 0) { throw "Could not read VersionPrefix from $project" }
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "MSIX version must be major.minor.patch (VersionPrefix), but reads '$Version'."
}

$fileVersion = "$Version.0"
if ([string]::IsNullOrWhiteSpace($PublishFolder)) {
    $PublishFolder = Join-Path $repoRoot 'artifacts/publish-arm64'
}
if ([string]::IsNullOrWhiteSpace($OutputFolder)) {
    $OutputFolder = Join-Path $repoRoot 'artifacts/installer'
}

Write-Host '==> dotnet publish (arm64, self-contained)' -ForegroundColor Cyan
if (Test-Path $PublishFolder) { Remove-Item $PublishFolder -Recurse -Force }
New-Item -ItemType Directory -Path $PublishFolder -Force | Out-Null
dotnet publish $project `
    --configuration $Configuration `
    --runtime win-arm64 `
    --self-contained true `
    --output $PublishFolder `
    -p:Version=$fileVersion `
    -p:InformationalVersion=$Version `
    -p:ContinuousIntegrationBuild=true `
    -p:DebugType=none `
    --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$buildThumbnail = $IncludeThumbnail.IsPresent
if (-not $buildThumbnail -and (Test-Arm64NativeAotToolchain)) {
    Write-Host '==> C++ ARM64 toolchain detected; building Explorer thumbnail handler' -ForegroundColor DarkGray
    $buildThumbnail = $true
}

if ($buildThumbnail) {
    Write-Host '==> dotnet publish thumbnail handler (arm64 Native AOT)' -ForegroundColor Cyan
    $thumbnailOut = Join-Path $repoRoot 'artifacts/thumbnail-arm64'
    if (Test-Path $thumbnailOut) { Remove-Item $thumbnailOut -Recurse -Force }
    dotnet publish $thumbnailProject `
        --configuration $Configuration `
        --runtime win-arm64 `
        --self-contained true `
        --output $thumbnailOut `
        -p:Version=$fileVersion `
        -p:InformationalVersion=$Version `
        -p:ContinuousIntegrationBuild=true `
        -p:DebugType=none `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Thumbnail handler publish failed with exit code $LASTEXITCODE. Install the Visual Studio C++ ARM64 build tools (https://aka.ms/nativeaot-prerequisites) or omit -IncludeThumbnail."
    }
    Copy-Item (Join-Path $thumbnailOut 'Ostraboard.ThumbnailHandler.dll') $PublishFolder -Force
}
else {
    Write-Host '==> Skipping ARM64 Explorer thumbnail handler (install Visual Studio C++ ARM64 tools, or pass -IncludeThumbnail when they are present)' -ForegroundColor DarkYellow
}

& (Join-Path $PSScriptRoot 'build-msix.ps1') `
    -Version $Version `
    -PublishFolder $PublishFolder `
    -OutputFolder $OutputFolder `
    -Architecture arm64
