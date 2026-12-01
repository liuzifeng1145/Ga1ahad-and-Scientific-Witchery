# Verify the read-only Excαlibur 1.2 baseline hashes.
# usage: pwsh tools/verify-baseline.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$base = Join-Path $root 'baseline'
$sums = Join-Path $base 'SHA256SUMS.txt'
$fail = 0

if (-not (Test-Path $sums)) { Write-Host "[x] missing $sums" -ForegroundColor Red; exit 1 }
foreach ($line in Get-Content $sums) {
    if (-not $line.Trim()) { continue }
    $parts = $line -split '\s+', 2
    if ($parts.Count -ne 2) { continue }
    $expected = $parts[0].Trim().ToUpperInvariant()
    $name = $parts[1].Trim()
    $file = Join-Path (Join-Path $base 'installers') $name
    if (-not (Test-Path $file)) { Write-Host "[x] missing $name" -ForegroundColor Red; $fail++; continue }
    $actual = (Get-FileHash $file -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actual -ne $expected) {
        Write-Host "[x] hash mismatch: $name" -ForegroundColor Red
        Write-Host "    expected $expected"
        Write-Host "    actual   $actual"
        $fail++
        continue
    }
    $attrs = (Get-Item $file).Attributes
    if (-not ($attrs -band [IO.FileAttributes]::ReadOnly)) {
        Write-Host "[!] $name is not read-only (hash still matches)" -ForegroundColor Yellow
    }
    Write-Host "[ok] $name  $expected" -ForegroundColor Green
}

if ($fail) { Write-Host "BASELINE FAILED ($fail)" -ForegroundColor Red; exit 1 }
Write-Host 'BASELINE OK' -ForegroundColor Green
exit 0
