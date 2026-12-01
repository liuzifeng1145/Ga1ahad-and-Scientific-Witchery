# Convert a NetEase .ncm file into a web-friendly BGM track.
#
#   pwsh tools/convert-bgm.ps1 -InputNcm "<path-to>\Ga1ahad and Scientific Witchery.ncm"
#   pwsh tools/convert-bgm.ps1 -InputNcm ... -Format wav
#
# The .ncm container is decrypted to its original lossless stream (usually FLAC),
# then ffmpeg encodes the chosen delivery format. OGG is the default because a
# 3:41 WAV would be ~37 MB; use -Format wav only when an uncompressed master is
# actually needed.

param(
    [Parameter(Mandatory = $true)][string]$InputNcm,
    [string]$OutDir = "",
    [ValidateSet("ogg", "mp3", "wav")][string]$Format = "ogg",
    [int]$Quality = 5
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
if (-not $OutDir) { $OutDir = Join-Path $root "site\assets\audio" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$work = Join-Path $root ".build\ncm"
New-Item -ItemType Directory -Force -Path $work | Out-Null

$csc = Join-Path $root ".tools\roslyn\tasks\net472\csc.exe"
if (-not (Test-Path $csc)) { throw "csc not found at $csc (provision .tools first)" }
$src = Join-Path $PSScriptRoot "ncm\NcmDecrypt.cs"
$exe = Join-Path $work "NcmDecrypt.exe"
if (-not (Test-Path $exe) -or (Get-Item $src).LastWriteTime -gt (Get-Item $exe).LastWriteTime) {
    & $csc /nologo /target:exe /out:$exe $src
    if ($LASTEXITCODE -ne 0) { throw "NcmDecrypt build failed" }
}

if (-not (Test-Path $InputNcm)) { throw "input not found: $InputNcm" }
$raw = Join-Path $work "ga1ahad.original"
& $exe $InputNcm $raw
if ($LASTEXITCODE -ne 0) { throw "NCM decrypt failed" }

$bytes = [System.IO.File]::ReadAllBytes($raw)
$magic = ($bytes[0..3] | ForEach-Object { $_.ToString("X2") }) -join " "
$ext = switch ($magic) {
    "66 4C 61 43" { "flac" }
    "4F 67 67 53" { "ogg" }
    "52 49 46 46" { "wav" }
    "49 44 33" { "mp3" }
    default { if ($bytes[0] -eq 0xFF) { "mp3" } else { "bin" } }
}
Write-Host "decrypted stream: $ext ($([math]::Round($bytes.Length / 1MB, 1)) MB)"

$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ffmpeg) { throw "ffmpeg not found on PATH" }

$outFile = Join-Path $OutDir ("ga1ahad." + $Format)
$codec = switch ($Format) {
    "ogg" { @("-c:a", "libvorbis", "-q:a", "$Quality", "-ar", "44100", "-ac", "2") }
    "mp3" { @("-c:a", "libmp3lame", "-b:a", "192k", "-ar", "44100", "-ac", "2") }
    "wav" { @("-c:a", "pcm_s16le", "-ar", "44100", "-ac", "2") }
}
& $ffmpeg -y -v error -i $raw -vn @codec $outFile
if ($LASTEXITCODE -ne 0) { throw "ffmpeg conversion failed" }

$file = Get-Item $outFile
Write-Host ("wrote {0} ({1:N2} MB)" -f $file.FullName, ($file.Length / 1MB))
