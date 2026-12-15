#Requires -Version 7.0
<#
.SYNOPSIS
    Builds localized Shortcuts.rtf files from the English template and per-culture maps.

.DESCRIPTION
    Edit src/SQLBI.Whiteboard/Assets/Shortcuts.rtf (English), update tools/ShortcutsRtf/maps.ps1
    when strings change, then run this script before building.

    Localized replacements are written as RTF \\uN? Unicode escapes so Word and WPF
    honor ö, ß, CJK, and Cyrillic under the template's \\ansi\\ansicpg1252 header.

.EXAMPLE
    ./scripts/sync-shortcuts-rtf.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $repoRoot 'src/SQLBI.Whiteboard/Assets'
$templatePath = Join-Path $assets 'Shortcuts.rtf'
$mapsPath = Join-Path $repoRoot 'tools/ShortcutsRtf/maps.ps1'

if (-not (Test-Path $templatePath)) {
    throw "Missing English template: $templatePath"
}

. $mapsPath

function ConvertTo-RtfUnicodeEscapes {
    param([Parameter(Mandatory)][string]$Text)

    $builder = [System.Text.StringBuilder]::new($Text.Length * 2)
    foreach ($ch in $Text.ToCharArray()) {
        $code = [int]$ch
        if ($ch -eq '\' -or $ch -eq '{' -or $ch -eq '}') {
            [void]$builder.Append('\').Append($ch)
        }
        elseif ($code -ge 32 -and $code -le 126) {
            [void]$builder.Append($ch)
        }
        else {
            $signed = if ($code -gt 32767) { $code - 65536 } else { $code }
            [void]$builder.Append('\u').Append($signed).Append('?')
        }
    }

    return $builder.ToString()
}

$template = Get-Content -LiteralPath $templatePath -Raw -Encoding UTF8
$neutral = Get-ShortcutsDocNeutralMap
$cultures = @(
    'cs', 'de', 'es', 'fr', 'it', 'ja', 'ko', 'nl', 'pl', 'pt', 'ru', 'tr', 'uk', 'zh-Hans'
)

foreach ($culture in $cultures) {
    $localized = Get-ShortcutsDocCultureMap -Culture $culture
    $missing = @($neutral.Keys | Where-Object { -not $localized.ContainsKey($_) })
    if ($missing.Count -gt 0) {
        throw "Culture '$culture' is missing $($missing.Count) shortcut strings. Example: $($missing[0])"
    }

    $rtf = $template
    foreach ($english in ($neutral.Keys | Sort-Object { $neutral[$_].Length } -Descending)) {
        $rtf = $rtf.Replace($english, (ConvertTo-RtfUnicodeEscapes $localized[$english]))
    }

    $outPath = Join-Path $assets "Shortcuts.$culture.rtf"
    [System.IO.File]::WriteAllText($outPath, $rtf, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Wrote $outPath"
}

Write-Host 'English template remains src/SQLBI.Whiteboard/Assets/Shortcuts.rtf' -ForegroundColor Green