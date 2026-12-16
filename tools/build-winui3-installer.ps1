param([string]$Version = '0.5', [switch]$Offline)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..')
$out = Join-Path $root 'dist'
$build = Join-Path $root '.build'
$csc = Join-Path $root '.tools\roslyn\tasks\net472\csc.exe'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path $csc)) { throw "Roslyn not found: $csc" }

# 1) unpackaged, self-contained WinUI 3 build
$env:APPDATA = Join-Path $root '.tools\appdata'
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\dotnet-home'
$env:NUGET_PACKAGES = Join-Path $root '.tools\nuget'
$env:TEMP = Join-Path $root '.tools\tmp'
$env:TMP = $env:TEMP
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:MSBUILDDISABLENODEREUSE = '1'
& (Join-Path $root '.tools\dotnet\dotnet.exe') build (Join-Path $root 'apps\windows-winui\Gasw.WinUI.csproj') `
  -c Release -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -p:SelfContained=true `
  -p:RestoreConfigFile="$(Join-Path $root 'apps\windows-winui\NuGet.Config')"
if ($LASTEXITCODE -ne 0) { throw 'WinUI 3 unpackaged build failed' }

$bin = Join-Path $root 'apps\windows-winui\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64'
if (-not (Test-Path (Join-Path $bin 'GASW.WinUI.exe'))) { throw "missing unpackaged exe in $bin" }
$stage = Join-Path $build 'winui3-payload\winui3'
if (Test-Path (Join-Path $build 'winui3-payload')) { Remove-Item (Join-Path $build 'winui3-payload') -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item (Join-Path $bin '*') $stage -Recurse -Force
Get-ChildItem $stage -Recurse -File -Include *.pdb,*.appxrecipe,*.xml,*.lib,*.exp | Remove-Item -Force -ErrorAction SilentlyContinue
# The Store MSIX embeds Assets\agent.zip; the direct installer already carries the Agent
# payload separately (embedded for -Offline, downloaded on demand otherwise), so never
# ship a second copy inside the WinUI3 payload.
$leakedAgent = Join-Path $stage 'Assets\agent.zip'
if (Test-Path $leakedAgent) { Remove-Item $leakedAgent -Force }
$zip = Join-Path $build 'winui3-payload.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Host ("winui3 payload: {0:N1} MB" -f ((Get-Item $zip).Length / 1MB))

# 1b) shared Agent runtime payload (self-contained WinUI3 installer, no WebView2 edition assets)
$baseStage = Join-Path $build 'installer-stage'
if (-not (Test-Path (Join-Path $baseStage 'GASW.Agent.exe'))) { throw "missing agent stage: $baseStage (run tools/build-installer.ps1 first)" }
$agentStage = Join-Path $build 'winui3-agent-payload'
if (Test-Path $agentStage) { Remove-Item $agentStage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $agentStage | Out-Null
foreach ($item in @('GASW.Agent.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll', 'web', 'runtime', 'AGENT.md', 'PROTOCOL.md')) {
  $src = Join-Path $baseStage $item
  if (Test-Path $src) { Copy-Item $src $agentStage -Recurse -Force }
}
# Relay boot/watchdog/named-tunnel config so the Agent + relay + cloudflared auto-start
# after a reboot on this machine (scripts are also registered as HKCU Run entries).
$relayRuntime = Join-Path $root 'tools\relay-runtime'
if (Test-Path $relayRuntime) {
  $rtDir = Join-Path $agentStage 'runtime'
  New-Item -ItemType Directory -Force -Path $rtDir | Out-Null
  Get-ChildItem $relayRuntime -File | ForEach-Object { Copy-Item $_.FullName $rtDir -Force }
}
$agentZip = Join-Path $build 'winui3-agent-payload.zip'
if (Test-Path $agentZip) { Remove-Item $agentZip -Force }
Compress-Archive -Path (Join-Path $agentStage '*') -DestinationPath $agentZip -CompressionLevel Optimal
Write-Host ("agent payload: {0:N1} MB" -f ((Get-Item $agentZip).Length / 1MB))

# 2) compile the self-extracting installer
$refs = @('mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms',
          'System.IO.Compression', 'System.IO.Compression.FileSystem', 'Microsoft.CSharp') |
  ForEach-Object { '/r:' + (Join-Path $fw ($_ + '.dll')) }
$src = Join-Path $root 'installer-winui3\Setup.cs'
$info = Join-Path $root 'installer-winui3\AssemblyInfo.cs'
$icon = Join-Path $root 'apps\windows-winui\Assets\AppIcon.ico'
$suffix = if ($Offline) { '-Offline' } else { '' }
$exe = Join-Path $out ("GASW-WinUI3-Setup-" + $Version + $suffix + ".exe")
$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/langversion:latest', '/optimize+', '/codepage:65001', ('/out:' + $exe)) + $refs
if ($Offline) { $args += '/define:OFFLINE' }
if (Test-Path $icon) { $args += '/win32icon:' + $icon }
$manifest = Join-Path $root 'installer-winui3\Setup.manifest'
if (Test-Path $manifest) { $args += '/win32manifest:' + $manifest }
$args += ('/resource:' + $zip + ',winui3.zip')
if ($Offline) { $args += ('/resource:' + $agentZip + ',agent.zip') }
$args += $src
$args += $info
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
$size = (Get-Item $exe).Length
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash
Write-Host ("WinUI3 installer: {0} ({1:N1} MB) sha256={2}" -f $exe, ($size / 1MB), $hash)
# Agent runtime payload is hosted as a separate Gitee asset and downloaded on demand.
$latest = Join-Path $out 'latest'
New-Item -ItemType Directory -Force -Path $latest | Out-Null
Copy-Item $agentZip (Join-Path $latest ("GASW-AgentRuntime-" + $Version + ".zip")) -Force
Write-Host ("Agent runtime asset: {0} ({1:N1} MB)" -f (Join-Path $latest ("GASW-AgentRuntime-" + $Version + ".zip")), ((Get-Item $agentZip).Length / 1MB))
