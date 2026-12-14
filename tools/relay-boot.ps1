# GASW relay boot: start node relay and named tunnel directly at logon.
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$node = Join-Path $here 'node.exe'
$server = Join-Path $here 'relay\src\server.mjs'
$data = Join-Path $here 'relay-data'
$cf = Join-Path $here 'cloudflared.exe'
$cfg = Join-Path $here 'cloudflared-config.yml'
$secret = Join-Path $data 'secret.txt'
$port = 8790
New-Item -ItemType Directory -Force -Path $data | Out-Null

function Health($url) {
  try { $r = Invoke-WebRequest $url -TimeoutSec 3 -UseBasicParsing; return $r.StatusCode -eq 200 } catch { return $false }
}

if (-not (Health "http://127.0.0.1:$port/api/v1/health")) {
  $env:RELAY_SECRET = (Get-Content $secret -Raw).Trim()
  $env:HOST = '0.0.0.0'
  $env:PORT = "$port"
  $env:DATA_DIR = $data
  Start-Process -FilePath $node -ArgumentList $server -WorkingDirectory $here -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $data 'relay.out.log') `
    -RedirectStandardError (Join-Path $data 'relay.err.log')
}

if (-not (Health 'https://relay.liuzifeng.top/api/v1/health')) {
  Get-Process cloudflared -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $cf } | Stop-Process -Force -ErrorAction SilentlyContinue
  Start-Process -FilePath $cf -ArgumentList @('tunnel', '--config', $cfg, 'run') -WorkingDirectory $here -WindowStyle Hidden `
    -RedirectStandardOutput (Join-Path $data 'cloudflared-tunnel.log') `
    -RedirectStandardError (Join-Path $data 'cloudflared-tunnel.err.log')
}
