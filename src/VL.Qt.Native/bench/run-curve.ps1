# Runs vlqt-curve-bench over the matrix of package 10 (Render Type = Curve against Distance, per glyph) and prints the tables
# for docs/research/rich-text-axes.md. One CSV row per run.
# Usage: bench/run-curve.ps1 [-Exe <path>] [-Csv <file>] [-Glyphs 100,300,1000,2000] [-Frames 240] [-Repeat 1] [-Smoke]
#        bench/run-curve.ps1 -TableOnly -Csv <file>      (tables from an existing CSV, no runs)
#   Matrix: element text|rich x render distance|curve x change text|axis|none x glyph counts, plus rich with --format plain
#   (change text) and a 10-glyph baseline per element and render (the memory of the empty window is subtracted from the
#   static memory per glyph). -Smoke: 2 glyph counts, 30 frames: proves that every combination runs.
param(
    [string]$Exe,
    [string]$Csv,
    [int[]]$Glyphs = @(100, 300, 1000, 2000),
    [int]$Frames = 240,
    [int]$Repeat = 1,
    [switch]$Smoke,
    [switch]$TableOnly
)
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [cultureinfo]::InvariantCulture
$repo = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$arch = if ([Environment]::GetEnvironmentVariable('PROCESSOR_ARCHITECTURE', 'Machine') -eq 'ARM64') { 'arm64' } else { 'x64' }
if (-not $Exe) { $Exe = Join-Path $repo "build\win-$arch-bench\bench\vlqt-curve-bench.exe" }
if (-not $Csv) { $Csv = Join-Path $repo "build\bench\curve-bench-$arch.csv" }
if ($Smoke) { $Glyphs = @(100, 300); $Frames = 30 }

if (-not $TableOnly) {
    if (-not (Test-Path $Exe)) { throw "$Exe not found (build it first, see bench/README.md)" }
    New-Item -ItemType Directory -Force (Split-Path $Csv) | Out-Null
    $failed = 0
    function Invoke-Case([string[]]$CaseArgs) {
        $out = & $Exe @CaseArgs --csv $Csv
        if ($LASTEXITCODE) { $script:failed++; Write-Warning "FAILED: $CaseArgs (exit $LASTEXITCODE)"; return }
        $r = $out | ConvertFrom-Json
        '{0,-5} {1,-8} {2,-5} {3,-5} g={4,-5} frame {5,8} ms (floor {6,6})  {7,8} us/glyph  first {8,8} ms' -f `
            $r.element, $r.render, $r.change, $r.format, $r.glyphs, $r.warm_frame_ms_median, $r.floor_frame_ms_median, $r.us_per_glyph, $r.first_frame_ms
    }
    foreach ($i in 1..$Repeat) {
        foreach ($element in 'text', 'rich') {
            foreach ($render in 'distance', 'curve') {
                Invoke-Case @('--element', $element, '--render', $render, '--change', 'none', '--glyphs', 10, '--frames', 20)
                foreach ($g in $Glyphs) {
                    Invoke-Case @('--element', $element, '--render', $render, '--change', 'none', '--glyphs', $g, '--frames', 60)
                    foreach ($change in 'text', 'axis') {
                        Invoke-Case @('--element', $element, '--render', $render, '--change', $change, '--glyphs', $g, '--frames', $Frames)
                    }
                    if ($element -eq 'rich') {
                        Invoke-Case @('--element', 'rich', '--format', 'plain', '--render', $render, '--change', 'text', '--glyphs', $g, '--frames', $Frames)
                    }
                }
            }
        }
    }
    if ($failed) { Write-Warning "$failed run(s) failed" }
}

# ---- Tables ---------------------------------------------------------------------------------------------------------
$rows = Import-Csv $Csv | Sort-Object date
function Join-Runs($group, [string]$col, [int]$digits = 1) {
    ($group | ForEach-Object { ([double]$_.$col).ToString("F$digits", [cultureinfo]::InvariantCulture) }) -join ' / '
}
function Get-Label($r) { if ($r.element -eq 'rich' -and $r.format -eq 'plain') { 'RICH_TEXT (plain)' } elseif ($r.element -eq 'rich') { 'RICH_TEXT (Html)' } else { 'Text' } }
function Get-Case([string]$element, [string]$format) { $rows | Where-Object { $_.element -eq $element -and ($_.format -eq $format -or $element -eq 'text') } }

$first = $rows | Select-Object -First 1
''
"Machine: $($first.arch), $($first.gpu), $($first.backend), Qt $($first.qt); $($rows.Count) runs; several values in a cell = several runs of the same case."
''
'### Changing frames (every frame changes the text or the axis; warm = second half of the run, cold = first frames: new axis values / the first cycle of texts)'
''
'| Element | Render | Change | Glyphs | Warm frame median (ms) | Warm p99 (ms) | Floor (ms) | Warm us/glyph | Cold frame median (ms) | Cold us/glyph | Polish+loop (ms) | Node (ms) | Render (ms) | Growth (MB) |'
'|---|---|---|---|---|---|---|---|---|---|---|---|---|---|'
foreach ($grp in ($rows | Where-Object { $_.change -ne 'none' } | Group-Object { (Get-Label $_) + '|' + $_.change + '|' + $_.render + '|' + [int]$_.glyphs } | Sort-Object { $r = $_.Group[0]; '{0}|{1}|{2}|{3:D6}' -f (Get-Label $r), $r.change, $r.render, [int]$r.glyphs })) {
    $g = $grp.Group
    $r = $g[0]
    $growth = ($g | ForEach-Object { ([double]$_.private_mb_end - [double]$_.private_mb_floor_end).ToString('F0') }) -join ' / '
    '| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} | {10} | {11} | {12} | {13} |' -f (Get-Label $r), $(if ($r.render -eq 'curve') { 'Curve' } else { 'Distance' }), $r.change, $r.glyphs,
        (Join-Runs $g warm_frame_ms_median), (Join-Runs $g warm_frame_ms_p99), (Join-Runs $g floor_frame_ms_median), (Join-Runs $g us_per_glyph),
        (Join-Runs $g cold_frame_ms_median), (Join-Runs $g cold_us_per_glyph),
        (Join-Runs $g warm_pre_ms_median), (Join-Runs $g warm_sync_ms_median 2), (Join-Runs $g warm_render_ms_median), $growth
}
''
'### Static text (nothing changes after the first frame)'
''
'| Element | Render | Glyphs | First frame (ms) | First frame us/glyph | Memory after first frame, above the 10-glyph window (KB/glyph) | Floor frame (ms) |'
'|---|---|---|---|---|---|---|'
foreach ($grp in ($rows | Where-Object { $_.change -eq 'none' -and [int]$_.glyphs -gt 10 } | Group-Object { (Get-Label $_) + '|' + $_.render + '|' + [int]$_.glyphs } | Sort-Object { $r = $_.Group[0]; '{0}|{1}|{2:D6}' -f (Get-Label $r), $r.render, [int]$r.glyphs })) {
    $g = $grp.Group
    $r = $g[0]
    $base = $rows | Where-Object { $_.change -eq 'none' -and [int]$_.glyphs -eq 10 -and $_.element -eq $r.element -and $_.render -eq $r.render }
    $baseMb = if ($base) { ($base | ForEach-Object { [double]$_.private_mb_first_frame } | Measure-Object -Average).Average } else { 0 }
    $kb = ($g | ForEach-Object { (([double]$_.private_mb_first_frame - $baseMb) * 1024 / ([int]$_.glyphs - 10)).ToString('F1', [cultureinfo]::InvariantCulture) }) -join ' / '
    '| {0} | {1} | {2} | {3} | {4} | {5} | {6} |' -f (Get-Label $r), $(if ($r.render -eq 'curve') { 'Curve' } else { 'Distance' }), $r.glyphs,
        (Join-Runs $g first_frame_ms 0), (Join-Runs $g first_frame_us_per_glyph 0), $kb, (Join-Runs $g floor_frame_ms_median)
}
