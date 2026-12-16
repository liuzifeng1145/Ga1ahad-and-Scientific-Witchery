param([switch]$Release)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Resolve-Path (Join-Path $here '..\..')
$dotnet = Join-Path $root '.tools\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { throw "Portable .NET SDK not found. Run tools/bootstrap.ps1 or install .NET 8 SDK." }

$tmp = Join-Path $root '.tools\tmp'
$home = Join-Path $root '.tools\dotnet-home'
$nuget = Join-Path $root '.tools\nuget'
New-Item -ItemType Directory -Force -Path $tmp, $home, $nuget, (Join-Path $root '.tools\appdata') | Out-Null

$env:APPDATA = Join-Path $root '.tools\appdata'
$env:DOTNET_CLI_HOME = $home
$env:NUGET_PACKAGES = $nuget
$env:TEMP = $tmp
$env:TMP = $tmp
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:MSBUILDDISABLENODEREUSE = '1'

$config = Join-Path $here 'NuGet.Config'
$cfg = if ($Release) { 'Release' } else { 'Debug' }
& $dotnet build (Join-Path $here 'Gasw.WinUI.csproj') -c $cfg -p:Platform=x64 -p:RestoreConfigFile=$config
if ($LASTEXITCODE -ne 0) { throw "WinUI build failed ($LASTEXITCODE)" }
Get-ChildItem (Join-Path $here "bin\x64\$cfg") -Recurse -Filter 'GASW.WinUI.exe' | Select-Object -ExpandProperty FullName
