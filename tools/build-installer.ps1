param(
  [string]$Version = '1.0.0',
  [switch]$SkipAgent
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..')
$agent = Join-Path $root 'apps\windows-agent'
$agentDist = Join-Path $agent 'dist'
$out = Join-Path $root 'dist'
$stage = Join-Path $here '..\.tools\installer-stage'
$payload = Join-Path $here '..\.tools\installer-payload.zip'
$csc = Join-Path $root '.tools\roslyn\tasks\net472\csc.exe'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'

if (-not (Test-Path $csc)) { throw "Roslyn not found: $csc" }

if (-not $SkipAgent) {
  & (Join-Path $agent 'build.ps1')
}

if (-not (Test-Path (Join-Path $agentDist 'Excalibur.Agent.exe'))) {
  throw "agent build missing ($agentDist)"
}

# ---------------------------------------------------------------- payload
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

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
}
foreach ($audio in Get-ChildItem $agentDist -Filter 'onboarding.*' -File -ErrorAction SilentlyContinue) {
  Copy-Item $audio.FullName $stage -Force
}
Copy-Item (Join-Path $root 'README.md') $stage -Force
Copy-Item (Join-Path $agent 'README.md') (Join-Path $stage 'AGENT.md') -Force
Copy-Item (Join-Path $root 'packages\protocol\PROTOCOL.md') $stage -Force
Copy-Item (Join-Path $root 'docs') $stage -Recurse -Force

$apk = Join-Path $root 'apps\android\build-output\Excalibur-debug.apk'
if (Test-Path $apk) {
  New-Item -ItemType Directory -Force -Path (Join-Path $stage 'android') | Out-Null
  Copy-Item $apk (Join-Path $stage 'android\Excalibur-android.apk') -Force
}

if (Test-Path $payload) { Remove-Item $payload -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $payload -CompressionLevel Optimal
Write-Host ("payload: {0:N1} MB" -f ((Get-Item $payload).Length / 1MB))

# ---------------------------------------------------------------- compile
$refs = @('mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms',
          'System.IO.Compression', 'System.IO.Compression.FileSystem', 'Microsoft.CSharp') |
  ForEach-Object { '/r:' + (Join-Path $fw ($_ + '.dll')) }

$src = Join-Path $root 'installer\Setup.cs'
$assemblyInfo = Join-Path $root 'installer\AssemblyInfo.cs'
$icon = Join-Path $agent 'assets\excalibur.ico'
$exe = Join-Path $out ("Excalibur-Setup-" + $Version + ".exe")
New-Item -ItemType Directory -Force -Path $out | Out-Null

$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/langversion:latest', '/optimize+',
          '/codepage:65001', ('/out:' + $exe)) + $refs
if (Test-Path $icon) { $args += '/win32icon:' + $icon }
$manifest = Join-Path $root 'installer\Setup.manifest'
if (Test-Path $manifest) { $args += '/win32manifest:' + $manifest }
$args += ('/resource:' + $payload + ',payload.zip')
$args += $src
$args += $assemblyInfo

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }

$size = (Get-Item $exe).Length
Write-Host ("installer: {0} ({1:N1} MB)" -f $exe, ($size / 1MB))
