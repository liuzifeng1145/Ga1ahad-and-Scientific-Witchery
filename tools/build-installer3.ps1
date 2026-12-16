param(
  [string]$Version = '0.2',
  [switch]$SkipAgent
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..')
$agent = Join-Path $root 'apps\windows-agent'
$agentDist = Join-Path $agent 'dist3'
$out = Join-Path $root 'dist'
$build = Join-Path $root '.build'
$stage = Join-Path $build 'installer-stage'
$payload = Join-Path $build 'installer-payload.zip'
$csc = Join-Path $root '.tools\roslyn\tasks\net472\csc.exe'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'

if (-not (Test-Path $csc)) { throw "Roslyn not found: $csc (provision .tools or set up the shared toolchain)" }

if (-not $SkipAgent) {
  & (Join-Path $agent 'build.ps1')
}

if (-not (Test-Path (Join-Path $agentDist 'GASW.Agent-031.exe'))) {
  throw "agent build missing ($agentDist)"
}

# ---------------------------------------------------------------- payload
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Copy-Item (Join-Path $agentDist 'GASW.Agent-031.exe') (Join-Path $stage 'GASW.Agent.exe') -Force
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll')) {
  $p = Join-Path $agentDist $dll
  if (Test-Path $p) { Copy-Item $p $stage -Force }
}
Copy-Item (Join-Path $agentDist 'web') $stage -Recurse -Force
$runtimeStage = Join-Path $root '.build\runtime-stage'
if (-not (Test-Path $runtimeStage)) {
  $shared = Join-Path $root '.tools\runtime-stage'
  if (Test-Path $shared) {
    Write-Warning 'using the shared .tools/runtime-stage; run tools/bundle-runtime.ps1 to build a GASW-branded runtime'
    $runtimeStage = $shared
  }
}
if (Test-Path $runtimeStage) {
  $rt = Join-Path $stage 'runtime'
  if (Test-Path $rt) { Remove-Item $rt -Recurse -Force }
  Copy-Item $runtimeStage $rt -Recurse -Force
  # never ship local relay state (accounts, device bindings, JWT keys)
  foreach ($junk in @('relay-data', 'relay-port.txt', 'relay-public.txt', 'cloudflared-local.log')) {
    $x = Join-Path $rt $junk
    if (Test-Path $x) { Remove-Item $x -Recurse -Force }
  }
}
Copy-Item (Join-Path $root 'README.md') $stage -Force
Copy-Item (Join-Path $agent 'README.md') (Join-Path $stage 'AGENT.md') -Force
$smtcAsset = Join-Path $agent 'assets\smtc-bridge.ps1'
if (Test-Path $smtcAsset) {
  New-Item -ItemType Directory -Force -Path (Join-Path $stage 'runtime') | Out-Null
  Copy-Item $smtcAsset (Join-Path $stage 'runtime\smtc-bridge.ps1') -Force
}
Copy-Item (Join-Path $root 'packages\protocol\PROTOCOL.md') $stage -Force
if (Test-Path (Join-Path $root 'docs')) {
  Copy-Item (Join-Path $root 'docs') $stage -Recurse -Force
  # README screenshots are for the repo/site, not the installer payload.
  $docAssets = Join-Path $stage 'docs\assets'
  if (Test-Path $docAssets) { Remove-Item $docAssets -Recurse -Force }
}

# 安装包只携带签名/可安装的 APK；优先 release，缺省回退 debug。
$apkCandidates = @(
  (Join-Path $root 'apps\android\build-output\GASW-release.apk')
  (Join-Path $root 'apps\android\build-output\GASW-debug.apk')
)
$apk = $apkCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($apk) {
  New-Item -ItemType Directory -Force -Path (Join-Path $stage 'android') | Out-Null
  Copy-Item $apk (Join-Path $stage 'android\GASW-android.apk') -Force
}

# 0.1 起新手引导不含音乐：payload 中不得出现任何 onboarding 音轨。
$audio = Get-ChildItem $stage -Recurse -File -Filter 'onboarding.*' -ErrorAction SilentlyContinue
if ($audio) { throw "payload must not contain onboarding audio: $($audio.FullName -join ', ')" }

if (Test-Path $payload) { Remove-Item $payload -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $payload -CompressionLevel Optimal
Write-Host ("payload: {0:N1} MB" -f ((Get-Item $payload).Length / 1MB))

# ---------------------------------------------------------------- compile
$refs = @('mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms',
          'System.IO.Compression', 'System.IO.Compression.FileSystem', 'Microsoft.CSharp') |
  ForEach-Object { '/r:' + (Join-Path $fw ($_ + '.dll')) }

$src = Join-Path $root 'installer\Setup.cs'
$assemblyInfo = Join-Path $root 'installer\AssemblyInfo.cs'
$icon = Join-Path $agent 'assets\gasw.ico'
$exe = Join-Path $out ("GASW-Setup-" + $Version + ".exe")
New-Item -ItemType Directory -Force -Path $out | Out-Null

$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/langversion:latest', '/optimize+',
          '/codepage:65001', ('/out:' + $exe)) + $refs
if (Test-Path $icon) { $args += '/win32icon:' + $icon }
$manifest = Join-Path $root 'installer\Setup.manifest'
if (Test-Path $manifest) { $args += '/win32manifest:' + $manifest }
$logo = Join-Path $root 'installer\assets\mark.png'
if (Test-Path $logo) { $args += '/resource:' + $logo + ',mark.png' }
$args += ('/resource:' + $payload + ',payload.zip')
$args += $src
$args += $assemblyInfo

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }

$size = (Get-Item $exe).Length
Write-Host ("installer: {0} ({1:N1} MB)" -f $exe, ($size / 1MB))
