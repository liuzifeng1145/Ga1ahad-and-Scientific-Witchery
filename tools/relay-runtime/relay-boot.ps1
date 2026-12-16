# GASW relay boot: at logon start/ensure relay + named tunnel, then keep the watchdog loop alive.
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
& powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File (Join-Path $here 'start-relay-8790.ps1') -Quiet
$mutex = New-Object System.Threading.Mutex($false, 'Local\GASW.Relay.Watchdog')
if ($mutex.WaitOne(0)) {
  $mutex.ReleaseMutex()
  Start-Process powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-WindowStyle','Hidden','-File',(Join-Path $here 'relay-watchdog.ps1')) -WindowStyle Hidden
}
