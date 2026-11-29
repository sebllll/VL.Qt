# Runs vlqt-axis-bench for every combination of mode, quantization and render type and appends one CSV row per run.
# Usage: bench/run-matrix.ps1 [-Exe <path>] [-Csv <file>] [-Duration 30] [-SweepFrames 240] [-Repeat 1]
#   -Smoke: short runs (Duration 4, SweepFrames 60) that only prove that every combination works.
param(
    [string]$Exe,
    [string]$Csv,
    [double]$Duration = 30,
    [int]$SweepFrames = 240,
    [int]$Repeat = 1,
    [switch]$Smoke
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$arch = if ([Environment]::GetEnvironmentVariable('PROCESSOR_ARCHITECTURE', 'Machine') -eq 'ARM64') { 'arm64' } else { 'x64' }
if (-not $Exe) { $Exe = Join-Path $repo "build\win-$arch-bench\bench\vlqt-axis-bench.exe" }
if (-not (Test-Path $Exe)) { throw "$Exe not found (build it first, see bench/README.md)" }
if (-not $Csv) { $Csv = Join-Path $repo "build\bench\axis-bench-$arch.csv" }
if ($Smoke) { $Duration = 4; $SweepFrames = 60 }
New-Item -ItemType Directory -Force (Split-Path $Csv) | Out-Null

$failed = 0
foreach ($i in 1..$Repeat) {
    foreach ($render in 'distance', 'curve') {
        foreach ($mode in 'whole', 'span') {
            foreach ($quant in 1, 5, 25) {
                $out = & $Exe --mode $mode --quant $quant --render $render --duration $Duration --sweep-frames $SweepFrames --csv $Csv
                if ($LASTEXITCODE) { $failed++; Write-Warning "FAILED: mode=$mode quant=$quant render=$render (exit $LASTEXITCODE)"; continue }
                $r = $out | ConvertFrom-Json
                '{0,-8} {1,-5} q={2,-3} frames={3,5} frame median {4,7} ms p99 {5,7} ms  layout {6,6} ms  node {7,6} ms  engines {8}' -f `
                    $render, $mode, $quant, $r.frames, $r.frame_ms_median, $r.frame_ms_p99, $r.layout_ms_median, $r.node_ms_median, $r.font_engines_end
            }
        }
    }
}
Write-Host "CSV: $Csv"
if ($failed) { exit 1 }
