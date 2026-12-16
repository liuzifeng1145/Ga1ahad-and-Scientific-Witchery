param([switch]$Debug)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$src = Join-Path $here 'src'
$dist = Join-Path $here 'dist3'
$web = Join-Path $here 'web'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$csc = Join-Path $here '..\..\.tools\roslyn\tasks\net472\csc.exe'
if (-not (Test-Path $csc)) { throw "Roslyn compiler not found at $csc (run tools/bootstrap.ps1 first)" }

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @(
  'mscorlib', 'System', 'System.Core', 'System.Xml', 'System.Drawing',
  'System.Windows.Forms', 'System.Management', 'System.Net.Http', 'System.Runtime.Serialization', 'System.ServiceProcess'
) | ForEach-Object { '/r:' + (Join-Path $fw ($_ + '.dll')) }

$wv2 = Join-Path $here '..\..\.tools\webview2\lib\net462'
if (Test-Path (Join-Path $wv2 'Microsoft.Web.WebView2.WinForms.dll')) {
  $refs += '/r:' + (Join-Path $wv2 'Microsoft.Web.WebView2.Core.dll')
  $refs += '/r:' + (Join-Path $wv2 'Microsoft.Web.WebView2.WinForms.dll')
} else {
  throw 'WebView2 SDK not found in .tools/webview2 (run tools/bootstrap.ps1)'
}

$files = Get-ChildItem -Path $src -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
if ($files.Count -eq 0) { throw "no sources in $src" }

$exe = Join-Path $dist 'GASW.Agent-031.exe'
$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/langversion:latest',
          '/define:TRACE', ('/out:' + $exe)) + $refs
if ($Debug) { $args += '/debug:portable', '/define:DEBUG' } else { $args += '/optimize+' }

$icon = Join-Path $here 'assets\gasw.ico'
if (Test-Path $icon) { $args += '/win32icon:' + $icon }
$manifest = Join-Path $src 'app.manifest'
if (Test-Path $manifest) { $args += '/win32manifest:' + $manifest }
$args += ($files | Sort-Object)

$sw = [Diagnostics.Stopwatch]::StartNew()
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
$sw.Stop()

# runtime pieces that must sit next to the exe
$loader = Join-Path $here '..\..\.tools\webview2\runtimes\win-x64\native\WebView2Loader.dll'
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll')) {
  Copy-Item (Join-Path $wv2 $dll) (Join-Path $dist $dll) -Force
}
if (Test-Path $loader) { Copy-Item $loader (Join-Path $dist 'WebView2Loader.dll') -Force }

if (Test-Path $web) {
  $target = Join-Path $dist 'web'
  if (Test-Path $target) { Remove-Item $target -Recurse -Force }
  Copy-Item $web $target -Recurse
}
foreach ($extra in @('README.txt')) {
  $p = Join-Path $here $extra
  if (Test-Path $p) { Copy-Item $p (Join-Path $dist $extra) -Force }
}

$smtcAsset = Join-Path $here 'assets\smtc-bridge.ps1'
if (Test-Path $smtcAsset) {
  $runtimeDir = Join-Path $dist 'runtime'
  New-Item -ItemType Directory -Force -Path $runtimeDir | Out-Null
  Copy-Item $smtcAsset (Join-Path $runtimeDir 'smtc-bridge.ps1') -Force
}

$size = (Get-Item $exe).Length
Write-Host ("built {0} ({1:N0} KB) in {2:N1}s" -f $exe, ($size / 1KB), $sw.Elapsed.TotalSeconds)
