param(
  [string]$Version = '0.1.0-alpha',
  [string]$OutDir = "$PSScriptRoot\..\dist",
  [switch]$SkipAgent,
  [switch]$SkipAndroid
)

$ErrorActionPreference = 'Stop'

# 打包前先停掉正在运行的 agent：否则 csc 无法覆盖 GASW.Agent.exe（报 csc failed 1）。
Get-Process -Name 'GASW.Agent' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill() } catch { } }
Start-Sleep -Milliseconds 400

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$out = $OutDir
$build = Join-Path $root '.build'
$portable = Join-Path $out 'GASW-Portable-Windows-x64.zip'

if (-not $SkipAgent) {
  & (Join-Path $PSScriptRoot '..\apps\windows-agent\build.ps1')
}

New-Item -ItemType Directory -Force -Path $out | Out-Null

# --- real installer (EXE) ---------------------------------------------------
$installer = Join-Path $out ("GASW-Setup-" + $Version + ".exe")
& (Join-Path $PSScriptRoot 'build-installer.ps1') -Version $Version -SkipAgent
if (-not (Test-Path $installer)) { throw "installer missing: $installer" }

# --- portable bundle --------------------------------------------------------
$stage = Join-Path $build 'portable-stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$agentDist = Join-Path $root 'apps\windows-agent\dist'
Copy-Item (Join-Path $agentDist 'GASW.Agent.exe') $stage -Force
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll')) {
  $p = Join-Path $agentDist $dll
  if (Test-Path $p) { Copy-Item $p $stage -Force }
}
Copy-Item (Join-Path $agentDist 'web') $stage -Recurse -Force
$runtimeStage = Join-Path $root '.build\runtime-stage'
if (-not (Test-Path $runtimeStage)) { $runtimeStage = Join-Path $root '.tools\runtime-stage' }
if (Test-Path $runtimeStage) {
  $rt = Join-Path $stage 'runtime'
  if (Test-Path $rt) { Remove-Item $rt -Recurse -Force }
  Copy-Item $runtimeStage $rt -Recurse -Force
  # 打包产物不得包含用户数据：relay-data 里有账户、设备绑定与 JWT 密钥
  $userData = Join-Path $rt 'relay-data'
  if (Test-Path $userData) { Remove-Item $userData -Recurse -Force }
  foreach ($f in @('relay-port.txt','relay-public.txt','cloudflared-local.log')) {
    $x = Join-Path $rt $f
    if (Test-Path $x) { Remove-Item $x -Force }
  }
}
Copy-Item (Join-Path $root 'README.md') $stage -Force
Copy-Item (Join-Path $root 'apps\windows-agent\README.md') (Join-Path $stage 'AGENT.md') -Force
Copy-Item (Join-Path $root 'packages\protocol\PROTOCOL.md') $stage -Force
if (Test-Path (Join-Path $root 'docs')) {
  Copy-Item (Join-Path $root 'docs') $stage -Recurse -Force
  $docAssets = Join-Path $stage 'docs\assets'
  if (Test-Path $docAssets) { Remove-Item $docAssets -Recurse -Force }
}

if (-not $SkipAndroid) {
  $apkCandidates = @(
    (Join-Path $root 'apps\android\build-output\GASW-release.apk')
    (Join-Path $root 'apps\android\build-output\GASW-debug.apk')
  )
  $apk = $apkCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
  if ($apk) {
    New-Item -ItemType Directory -Force -Path (Join-Path $stage 'android') | Out-Null
    Copy-Item $apk (Join-Path $stage 'android\GASW-android.apk') -Force
    Copy-Item $apk (Join-Path $out 'GASW-android.apk') -Force
  }
}

if (Test-Path $portable) { Remove-Item $portable -Force }
Compress-Archive -Path $stage -DestinationPath $portable -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

Write-Host ''
Get-ChildItem $out -File | ForEach-Object {
  Write-Host ("{0,-40} {1,6:N2} MB" -f $_.Name, ($_.Length / 1MB))
}
