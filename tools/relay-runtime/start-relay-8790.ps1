# GASW production relay watchdog: port 8790 + named cloudflared tunnel.
# Safe to run every minute (scheduled task): only restarts unhealthy pieces.
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$node = Join-Path $here 'node.exe'
$server = Join-Path $here 'relay\src\server.mjs'
$data = Join-Path $here 'relay-data'
$cf = Join-Path $here 'cloudflared.exe'
$cfg = Join-Path $here 'cloudflared-config.yml'
$secretFile = Join-Path $data 'secret.txt'
$port = 8790
$publicHost = 'relay.liuzifeng.top'
$logFile = Join-Path $data 'watchdog.log'
New-Item -ItemType Directory -Force -Path $data | Out-Null

function Log($msg) {
  try { Add-Content $logFile ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  ' + $msg) } catch { }
}
function Health($url) {
  try {
    $r = Invoke-WebRequest $url -TimeoutSec 4 -UseBasicParsing
    return $r.StatusCode -eq 200
  } catch { return $false }
}

if (-not (Test-Path $secretFile)) {
  $bytes = New-Object byte[] 32
  [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
  ($bytes | ForEach-Object { $_.ToString('x2') }) -join '' | Set-Content $secretFile -Encoding ASCII
}

$localOk = Health "http://127.0.0.1:$port/api/v1/health"
if (-not $localOk) {
  Log 'relay local health down; restarting node'
  try {
    $conn = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($conn) { Stop-Process -Id $conn.OwningProcess -Force -ErrorAction SilentlyContinue }
  } catch { }
  Remove-Item (Join-Path $data 'relay.lock') -Force -ErrorAction SilentlyContinue
  $env:RELAY_SECRET = (Get-Content $secretFile -Raw).Trim()
  $env:HOST = '0.0.0.0'
  $env:PORT = "$port"
  $env:DATA_DIR = $data
  Start-Process -FilePath $node -ArgumentList $server -WorkingDirectory $here -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $data 'relay.out.log') `
    -RedirectStandardError (Join-Path $data 'relay.err.log')
  Start-Sleep -Milliseconds 1200
  $localOk = Health "http://127.0.0.1:$port/api/v1/health"
  Log ("relay node restarted: " + $localOk)
}

$publicOk = Health "https://$publicHost/api/v1/health"
if (-not $publicOk) {
  Log 'relay public health down; restarting named tunnel'
  Get-Process cloudflared -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $cf } | Stop-Process -Force -ErrorAction SilentlyContinue
  if (Test-Path $cfg) {
    Start-Process -FilePath $cf -ArgumentList @('tunnel', '--config', $cfg, 'run') -WorkingDirectory $here -WindowStyle Hidden `
      -RedirectStandardOutput (Join-Path $data 'cloudflared-tunnel.log') `
      -RedirectStandardError (Join-Path $data 'cloudflared-tunnel.err.log')
    Start-Sleep -Seconds 4
    $publicOk = Health "https://$publicHost/api/v1/health"
  }
  Log ("named tunnel restarted: " + $publicOk)
}

# backup relay state + secret outside relay-data (protects against uninstall/cleanup)
try {
  $state = Join-Path $data 'state.json'
  if (Test-Path $state) {
    $backup = Join-Path $env:LOCALAPPDATA 'GASW\relay-backup'
    New-Item -ItemType Directory -Force -Path $backup | Out-Null
    Copy-Item $state (Join-Path $backup 'state.json') -Force
    Copy-Item $secretFile (Join-Path $backup 'secret.txt') -Force
  }
} catch { }
