# GASW SMTC bridge: reads Windows media sessions and writes JSON for the agent.
$ErrorActionPreference = 'Continue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$outFile = Join-Path $here 'smtc.json'
$logFile = Join-Path $here 'smtc.log'

# One bridge per machine: agents may be restarted while the old bridge is still alive.
$bridgeMutex = New-Object System.Threading.Mutex($false, 'Local\GASW.SMTC.Bridge')
if (-not $bridgeMutex.WaitOne(0)) { exit 0 }

Add-Type -AssemblyName System.Runtime.WindowsRuntime

$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and
    $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
})[0]

function Await([Type]$resultType, $op) {
    $task = $asTaskGeneric.MakeGenericMethod($resultType).Invoke($null, @($op))
    if (-not $task.Wait(3000)) { throw 'timeout' }
    $task.Result
}

function Write-State($obj) {
    try { ($obj | ConvertTo-Json -Compress -Depth 4) | Set-Content -Path $outFile -Encoding UTF8 } catch { }
}


$cmdFile = Join-Path $here 'smtc-cmd.txt'

function Invoke-Command-File($session) {
    if (-not (Test-Path $cmdFile)) { return }
    $cmd = ''
    try { $cmd = (Get-Content $cmdFile -Raw).Trim().ToLowerInvariant() } catch { }
    Remove-Item $cmdFile -Force -ErrorAction SilentlyContinue
    if (-not $cmd -or -not $session) { return }
    try {
        switch ($cmd) {
            'playpause' { Await ([bool]) ($session.TryTogglePlayPauseAsync()) | Out-Null }
            'next'      { Await ([bool]) ($session.TrySkipNextAsync()) | Out-Null }
            'prev'      { Await ([bool]) ($session.TrySkipPreviousAsync()) | Out-Null }
        }
        Add-Content (Join-Path $here 'smtc.log') ((Get-Date -Format 'HH:mm:ss') + '  cmd ' + $cmd)
    } catch {
        Add-Content (Join-Path $here 'smtc.log') ((Get-Date -Format 'HH:mm:ss') + '  cmd failed: ' + $_.Exception.Message)
    }
}

$managerType = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime]
$manager = $null

while ($true) {
    try {
        if ($null -eq $manager) { $manager = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]) ($managerType::RequestAsync()) }

        Invoke-Command-File ($manager.GetCurrentSession())
        $sessions = @($manager.GetSessions())
        $best = $null; $bestStatus = $null
        foreach ($s in $sessions) {
            $info = $s.GetPlaybackInfo()
            $st = [string]$info.PlaybackStatus
            $props = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties]) ($s.TryGetMediaPropertiesAsync())
            $entry = @{
                app    = [string]$s.SourceAppUserModelId
                title  = [string]$props.Title
                artist = [string]$props.Artist
                album  = [string]$props.AlbumTitle
                status = $st
                ts     = [int][double]::Parse((Get-Date -UFormat %s))
            }
            if ($st -eq 'Playing') { $best = $entry; $bestStatus = $st; break }
            if ($null -eq $best -and $props.Title) { $best = $entry; $bestStatus = $st }
        }

        if ($best) { Write-State $best }
        else { Write-State @{ app = ''; title = ''; artist = ''; album = ''; status = 'none'; ts = [int][double]::Parse((Get-Date -UFormat %s)) } }
    }
    catch {
        try { Add-Content $logFile ((Get-Date -Format 'HH:mm:ss') + '  ' + $_.Exception.Message) } catch { }
        $manager = $null
    }
    Start-Sleep -Milliseconds 2000
}
