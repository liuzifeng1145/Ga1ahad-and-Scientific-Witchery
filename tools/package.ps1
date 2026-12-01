param(
  [string]$OutDir = "$PSScriptRoot\..\dist",
  [switch]$SkipAgent,
  [switch]$SkipAndroid
)

$ErrorActionPreference = 'Stop'

# 打包前先停掉正在运行的 agent：否则 csc 无法覆盖 Excalibur.Agent.exe（报 csc failed 1）。
Get-Process -Name 'Excalibur.Agent' -ErrorAction SilentlyContinue | ForEach-Object { try { $_.Kill() } catch { } }
Start-Sleep -Milliseconds 400

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$out = $OutDir
$portable = Join-Path $out 'Excalibur-Portable-Windows-x64.zip'

if (-not $SkipAgent) {
  & (Join-Path $PSScriptRoot '..\apps\windows-agent\build.ps1')
}

New-Item -ItemType Directory -Force -Path $out | Out-Null

# --- real installer (EXE) ---------------------------------------------------
$installer = Join-Path $out 'Excalibur-Setup-1.0.0.exe'
& (Join-Path $PSScriptRoot 'build-installer.ps1') -SkipAgent
if (-not (Test-Path $installer)) { throw "installer missing: $installer" }

# --- portable bundle --------------------------------------------------------
$stage = Join-Path $PSScriptRoot '..\.tools\portable-stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$agentDist = Join-Path $root 'apps\windows-agent\dist'
Copy-Item (Join-Path $agentDist 'Excalibur.Agent.exe') $stage -Force
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll')) {
  $p = Join-Path $agentDist $dll
  if (Test-Path $p) { Copy-Item $p $stage -Force }
}
Copy-Item (Join-Path $agentDist 'web') $stage -Recurse -Force
$runtimeStage = Join-Path $root '.tools\runtime-stage'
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
# 引导音乐（用户自备，版权归原权利人；不随仓库分发）
foreach ($audio in Get-ChildItem $agentDist -Filter 'onboarding.*' -File -ErrorAction SilentlyContinue) {
  Copy-Item $audio.FullName $stage -Force
}
Copy-Item (Join-Path $root 'README.md') $stage -Force
Copy-Item (Join-Path $root 'apps\windows-agent\README.md') (Join-Path $stage 'AGENT.md') -Force
Copy-Item (Join-Path $root 'packages\protocol\PROTOCOL.md') $stage -Force
Copy-Item (Join-Path $root 'docs') $stage -Recurse -Force

if (-not $SkipAndroid) {
  $apk = Join-Path $root 'apps\android\build-output\Excalibur-debug.apk'
  if (Test-Path $apk) {
    New-Item -ItemType Directory -Force -Path (Join-Path $stage 'android') | Out-Null
    Copy-Item $apk (Join-Path $stage 'android\Excalibur-android.apk') -Force
    Copy-Item $apk (Join-Path $out 'Excalibur-android.apk') -Force
  }
}

if (Test-Path $portable) { Remove-Item $portable -Force }
Compress-Archive -Path $stage -DestinationPath $portable -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

Write-Host ''
Get-ChildItem $out -File | ForEach-Object {
  Write-Host ("{0,-36} {1,6:N2} MB" -f $_.Name, ($_.Length / 1MB))
}
