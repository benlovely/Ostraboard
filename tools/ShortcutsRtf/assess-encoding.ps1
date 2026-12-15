#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$assets = Join-Path $repoRoot 'src\SQLBI.Whiteboard\Assets'
$cultures = @('cs', 'de', 'es', 'fr', 'it', 'ja', 'ko', 'nl', 'pl', 'pt', 'ru', 'tr', 'uk', 'zh-Hans')
$englishMarkers = @(
    'With Pen, Highlighter',
    'Select/move/resize',
    'Mouse wheel',
    'Undo / redo',
    'the previous drawing tool',
    'Input\cell Behavior'
)

function Get-TableRegion {
    param([string]$Text)
    $start = $Text.IndexOf('\ltrrow\trowd \irow0')
    $end = $Text.LastIndexOf('\lastrow')
    if ($start -lt 0 -or $end -le $start) {
        return $Text
    }

    return $Text.Substring($start, $end - $start)
}

$rows = @()
foreach ($c in $cultures) {
    $path = Join-Path $assets "Shortcuts.$c.rtf"
    $bytes = [IO.File]::ReadAllBytes($path)
    $text = [Text.Encoding]::ASCII.GetString($bytes)
    $table = Get-TableRegion $text
    $high = @($bytes | Where-Object { $_ -gt 127 }).Count
    $uEscapes = ([regex]::Matches($table, '\\u-?\d+\?')).Count

    $header = '?'
    if ($text -match 'b\\fs28\\insrsid2621880\\charrsid2621880 ([^\\]+)\\cell') {
        $header = $Matches[1].Trim()
    }

    $issues = [System.Collections.Generic.List[string]]::new()
    if ($high -gt 0) { $issues.Add("$high non-ASCII byte(s); RTF should use \\u escapes") }
    foreach ($m in $englishMarkers) {
        if ($table.Contains($m)) { $issues.Add("English in table: $m") }
    }

    if ($c -in @('de', 'es', 'fr', 'cs', 'pl', 'pt', 'tr', 'nl') -and $uEscapes -lt 1) {
        $issues.Add('Expected \\u escapes for accented letters')
    }
    if ($c -in @('ja', 'ko', 'zh-Hans', 'ru', 'uk') -and $uEscapes -lt 10) {
        $issues.Add('Expected many \\u escapes for this script')
    }

    $rows += [pscustomobject]@{
        Culture  = $c
        Header   = $header
        UEscapes = $uEscapes
        HighBytes = $high
        Issues   = ($issues -join '; ')
    }
}

$rows | Format-Table -AutoSize Culture, Header, UEscapes, HighBytes, Issues

$failed = $rows | Where-Object { $_.Issues }
if ($failed) {
    Write-Host 'Issues found:' -ForegroundColor Yellow
    $failed | ForEach-Object { Write-Host "  $($_.Culture): $($_.Issues)" }
    exit 1
}

Write-Host 'Generated locales are ASCII RTF with \\u Unicode escapes.' -ForegroundColor Green
