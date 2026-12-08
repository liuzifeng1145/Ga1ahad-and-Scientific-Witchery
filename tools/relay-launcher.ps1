# GASW 内置中继启动器
#   -NoTunnel   只起中继，不起公网隧道
#   -Install    注册开机自启（HKCU\Run，隐藏窗口）
#   -Quiet      不打印进度
param(
  [int]$PreferredPort = 8787,
  [switch]$NoTunnel,
  [switch]$Install,
  [switch]$Quiet
)

$ErrorActionPreference = 'Continue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$node = Join-Path $here 'node.exe'
$server = Join-Path $here 'relay\src\server.mjs'
$dataDir = Join-Path $here 'relay-data'
$portFile = Join-Path $here 'relay-port.txt'
$publicFile = Join-Path $here 'relay-public.txt'
$tunnelLog = Join-Path $dataDir 'cloudflared.log'
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null

function Say($msg) { if (-not $Quiet) { Write-Output $msg } }

if ($Install) {
  $cmd = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + (Join-Path $here 'start-relay.ps1') + '"'
  New-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'GASW Relay' `
    -Value $cmd -PropertyType String -Force | Out-Null
  Say 'AUTOSTART registered'
  if ($NoTunnel) { exit 0 }
}

# 固定 JWT 签名密钥：否则中继每次重启都会换密钥，旧令牌全部 bad_signature
$secretFile = Join-Path $dataDir 'secret.txt'
if (-not (Test-Path $secretFile)) {
  $bytes = New-Object byte[] 32
  $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
  $rng.GetBytes($bytes)
  ($bytes | ForEach-Object { $_.ToString('x2') }) -join '' | Set-Content -Path $secretFile -Encoding ASCII
}
$env:RELAY_SECRET = (Get-Content $secretFile -Raw).Trim()

$running = $null

# 已在运行则复用（端口文件 + 健康检查双重确认）
if (Test-Path $portFile) {
  $existing = (Get-Content $portFile -Raw).Trim()
  if ($existing -match '^\d+$') {
    try {
      $ping = Invoke-WebRequest "http://127.0.0.1:$existing/api/v1/health" -TimeoutSec 2 -UseBasicParsing
      if ($ping.StatusCode -eq 200) { Say "RELAY_READY $existing"; $running = $existing }
    } catch { }
  }
}

if (-not $running) {
  foreach ($port in $PreferredPort..($PreferredPort + 9)) {
    $inUse = $null
    try { $inUse = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue } catch { }
    if ($inUse) { continue }
    $env:HOST = '0.0.0.0'
    $env:PORT = "$port"
    $env:DATA_DIR = $dataDir
    Start-Process -FilePath $node -ArgumentList $server -WorkingDirectory $here -WindowStyle Hidden
    Start-Sleep -Milliseconds 900
    try {
      $ping = Invoke-WebRequest "http://127.0.0.1:$port/api/v1/health" -TimeoutSec 3 -UseBasicParsing
      if ($ping.StatusCode -eq 200) {
        Set-Content -Path $portFile -Value "$port" -Encoding ASCII
        Say "RELAY_READY $port"
        $running = $port
        break
      }
    } catch { }
  }
}

if (-not $running) { Write-Error 'relay failed to start'; exit 1 }

# 公网隧道（后台运行，日志落盘，解析 trycloudflare 域名写进 relay-public.txt）
if (-not $NoTunnel) {
  $cf0 = Join-Path $here 'cloudflared.exe'
  $namedCfg = Join-Path $here 'cloudflared-config.yml'
  if (Test-Path $namedCfg) {
    # named tunnel config = stable production relay
    if (-not (Get-Process cloudflared -ErrorAction SilentlyContinue)) {
      $log0 = Join-Path $dataDir 'cloudflared-tunnel.log'
      Start-Process -FilePath $cf0 -ArgumentList @('tunnel','--config',$namedCfg,'run') -WorkingDirectory $here -WindowStyle Hidden -RedirectStandardOutput $log0 -RedirectStandardError "$log0.err"
    }
    Say 'PUBLIC_URL https://relay.liuzifeng.top'
    exit 0
  }
  $cf = Join-Path $here 'cloudflared.exe'
  if (Test-Path $cf) {
    $cfRunning = Get-Process cloudflared -ErrorAction SilentlyContinue
    if (-not $cfRunning) {
      Start-Process -FilePath $cf -ArgumentList @(
        'tunnel', '--url', "http://127.0.0.1:$running", '--no-autoupdate', '--logfile', $tunnelLog
      ) -WindowStyle Hidden
    }
    for ($i = 0; $i -lt 40; $i++) {
      Start-Sleep -Milliseconds 500
      if (-not (Test-Path $tunnelLog)) { continue }
      $m = Select-String -Path $tunnelLog -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -AllMatches | Select-Object -First 1
      if ($m) {
        $url = $m.Matches[0].Value
        Set-Content -Path $publicFile -Value $url -Encoding ASCII
        Say "PUBLIC_URL $url"
        break
      }
    }
  }
}

exit 0
