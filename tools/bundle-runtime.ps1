# Assembles the self-contained runtime payload that the installer ships:
#   runtime\node.exe            Node 20 (runs the relay, ~67 MB)
#   runtime\cloudflared.exe     Cloudflare tunnel client (~53 MB)
#   runtime\relay\              zero-dependency relay sources (no node_modules needed)
#   runtime\start-relay.ps1     launcher used by the agent (and by hand for debugging)
#
# Run: powershell -File tools\bundle-runtime.ps1
# Output: .build\runtime-stage  (consumed by tools\package.ps1 / build-installer.ps1)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bundle = Join-Path $root '.tools\bundle'
$stage = Join-Path $root '.build\runtime-stage'
$relay = Join-Path $root 'apps\relay'

function Need($path, $what) {
  if (-not (Test-Path $path)) { throw "missing $what : $path (run the download step first)" }
}

Need (Join-Path $bundle 'node.exe') 'node.exe'
Need (Join-Path $bundle 'cloudflared.exe') 'cloudflared.exe'
Need $relay 'relay sources'

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Copy-Item (Join-Path $bundle 'node.exe') (Join-Path $stage 'node.exe') -Force
Copy-Item (Join-Path $bundle 'cloudflared.exe') (Join-Path $stage 'cloudflared.exe') -Force

# relay: sources + package.json only (zero dependencies, so node_modules is not needed)
$relayOut = Join-Path $stage 'relay'
New-Item -ItemType Directory -Force -Path (Join-Path $relayOut 'src') | Out-Null
Copy-Item (Join-Path $relay 'src\*.mjs') (Join-Path $relayOut 'src') -Force
Copy-Item (Join-Path $relay 'package.json') $relayOut -Force
foreach ($extra in @('README.md')) {
  $p = Join-Path $relay $extra
  if (Test-Path $p) { Copy-Item $p $relayOut -Force }
}

# launcher: the agent spawns this (or it can be double-clicked while debugging)
$launcherSrc = Join-Path $PSScriptRoot 'relay-launcher.ps1'
if (-not (Test-Path $launcherSrc)) { throw 'missing tools\relay-launcher.ps1' }
Copy-Item $launcherSrc (Join-Path $stage 'start-relay.ps1') -Force
$smtcAsset = Join-Path $root 'apps\windows-agent\assets\smtc-bridge.ps1'
if (Test-Path $smtcAsset) { Copy-Item $smtcAsset (Join-Path $stage 'smtc-bridge.ps1') -Force }

$bytes = (Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum
"runtime payload: {0:N1} MB in {1}" -f ($bytes / 1MB), $stage
Get-ChildItem $stage | ForEach-Object {
  if ($_.PSIsContainer) { "  {0}\" -f $_.Name }
  else { "  {0,-22} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
}
