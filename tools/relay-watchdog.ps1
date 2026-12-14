# GASW relay watchdog loop. Kept alive by HKCU Run at logon; also safe to start twice.
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$mutex = New-Object System.Threading.Mutex($false, 'Local\GASW.Relay.Watchdog')
if (-not $mutex.WaitOne(0)) { exit 0 }
$runner = Join-Path $here 'start-relay-8790.ps1'
$log = Join-Path $here 'relay-data\watchdog-loop.log'
New-Item -ItemType Directory -Force -Path (Join-Path $here 'relay-data') | Out-Null
Add-Content $log ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  watchdog loop started')
while ($true) {
  try {
    Add-Content $log ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  watchdog tick')
    Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-WindowStyle','Hidden','-File',$runner,'-Quiet') -WindowStyle Hidden
  } catch {
    Add-Content $log ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '  watchdog error: ' + $_.Exception.Message)
  }
  Start-Sleep -Seconds 60
}
