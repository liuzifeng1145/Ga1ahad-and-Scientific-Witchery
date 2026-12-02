# GASW production relay: port 8790 + named cloudflared tunnel.
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$node = Join-Path $here 'node.exe'
$server = Join-Path $here 'relay\src\server.mjs'
$data = Join-Path $here 'relay-data'
$cf = Join-Path $here 'cloudflared.exe'
$cfg = Join-Path $here 'cloudflared-config.yml'
$secretFile = Join-Path $data 'secret.txt'
$port = 8790
New-Item -ItemType Directory -Force -Path $data | Out-Null
if (-not (Test-Path $secretFile)) {
  $bytes = New-Object byte[] 32
  [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
  ($bytes | ForEach-Object { $_.ToString('x2') }) -join '' | Set-Content $secretFile -Encoding ASCII
}
$healthy = $false
try { $r = Invoke-WebRequest "http://127.0.0.1:$port/api/v1/health" -TimeoutSec 2 -UseBasicParsing; if ($r.StatusCode -eq 200) { $healthy = $true } } catch { }
if (-not $healthy) {
  $env:RELAY_SECRET = (Get-Content $secretFile -Raw).Trim()
  $env:HOST = '0.0.0.0'
  $env:PORT = "$port"
  $env:DATA_DIR = $data
  Start-Process -FilePath $node -ArgumentList $server -WorkingDirectory $here -WindowStyle Hidden
  Start-Sleep -Milliseconds 1200
}
if (-not (Get-Process cloudflared -ErrorAction SilentlyContinue)) {
  $log = Join-Path $data 'cloudflared-relay.log'
  Start-Process -FilePath $cf -ArgumentList @('tunnel','--config',$cfg,'run') -WorkingDirectory $here -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError "$log.err"
}
