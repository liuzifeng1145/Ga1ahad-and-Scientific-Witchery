param([string]$ToolsDir = (Join-Path $PSScriptRoot '..\.tools'))

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$tools = [IO.Path]::GetFullPath($ToolsDir)
New-Item -ItemType Directory -Force -Path $tools | Out-Null

$csc = Join-Path $tools 'roslyn\tasks\net472\csc.exe'
if (Test-Path $csc) {
  Write-Host "roslyn already present: $csc"
  exit 0
}

$zip = Join-Path $tools 'roslyn.zip'
Write-Host 'downloading Microsoft.Net.Compilers.Toolset 4.11.0 ...'
Invoke-WebRequest 'https://www.nuget.org/api/v2/package/Microsoft.Net.Compilers.Toolset/4.11.0' -OutFile $zip -UseBasicParsing
Expand-Archive $zip -DestinationPath (Join-Path $tools 'roslyn') -Force
if (-not (Test-Path $csc)) { throw 'roslyn extraction failed' }
Write-Host "roslyn ready: $csc"
Write-Host 'note: the agent build also needs the .NET Framework 4.8 reference assemblies that ship with Windows.'
