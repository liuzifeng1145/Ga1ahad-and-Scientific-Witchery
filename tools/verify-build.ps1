# Verify the built installer payload and APK identity.
# usage: pwsh tools/verify-build.ps1 [-Version 0.1.0-alpha]
param([string]$Version = '0.1.0-alpha')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$installer = Join-Path $root "dist\GASW-Setup-$Version.exe"
$apkOut = Join-Path $root 'apps\android\build-output\GASW-debug.apk'
$work = Join-Path $root '.build\verify-payload'
$fail = 0

function Check([bool]$ok, [string]$label) {
    if ($ok) { Write-Host "[ok] $label" -ForegroundColor Green }
    else { Write-Host "[x] $label" -ForegroundColor Red; $script:fail++ }
}

if (-not (Test-Path $installer)) { Write-Host "[x] missing installer $installer" -ForegroundColor Red; exit 1 }
if (-not (Test-Path $apkOut)) { Write-Host "[x] missing APK $apkOut" -ForegroundColor Red; exit 1 }

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $installer).Path))
$stream = $asm.GetManifestResourceStream('payload.zip')
if ($null -eq $stream) { Write-Host '[x] payload.zip resource missing' -ForegroundColor Red; exit 1 }
$zip = Join-Path $work 'payload.zip'
$out = [IO.File]::Create($zip)
$stream.CopyTo($out)
$out.Close()
Expand-Archive $zip $work -Force

$agent = Join-Path $work 'GASW.Agent.exe'
$web = Join-Path $work 'web\index.html'
$audio = Get-ChildItem $work -Recurse -File -Filter 'onboarding.*' -ErrorAction SilentlyContinue
$apk = Join-Path $work 'android\GASW-android.apk'

Check (Test-Path $agent) 'payload contains GASW.Agent.exe'
Check (Test-Path $web) 'payload contains web/index.html'
Check (-not $audio) 'payload has no onboarding audio'
Check (Test-Path $apk) 'payload contains android/GASW-android.apk'

if (Test-Path $web) {
    $html = Get-Content $web -Raw -Encoding UTF8
    $jsPath = Join-Path $work 'web\app.js'
    $js = if (Test-Path $jsPath) { Get-Content $jsPath -Raw -Encoding UTF8 } else { '' }
    Check ($html -match 'data-view="capabilities"') 'console has the capability view'
    Check ($js -match '/api/capabilities') 'console calls the capability API'
}

$runtime = Join-Path $work 'runtime'
if (Test-Path $runtime) {
    $legacy = Get-ChildItem $runtime -Recurse -File -Include *.ps1, *.md, *.json, *.mjs -ErrorAction SilentlyContinue |
        Select-String -Pattern 'Excalibur' -ErrorAction SilentlyContinue
    Check (-not $legacy) 'bundled runtime has no legacy Excalibur branding'
} else {
    Write-Host '[!] no runtime directory in payload' -ForegroundColor Yellow
}

if (Test-Path $web) {
    $html = Get-Content $web -Raw -Encoding UTF8
    Check ($html -match 'GASW') 'web console carries the GASW brand'
    Check ($html -notmatch 'Excalibur') 'web console has no Excalibur wordmark'
}

$badging = ''
if (Test-Path $apk) {
    $aapt = Join-Path $root '.tools\android-sdk\build-tools\34.0.0\aapt2.exe'
    if (Test-Path $aapt) {
        $badging = (& $aapt dump badging $apk 2>$null | Select-String -Pattern "^package:|^application-label:|^launchable-activity:" | ForEach-Object { $_.Line }) -join "`n"
        Check ($badging -match "package: name='top\.liuzifeng\.gasw'") 'APK package id is top.liuzifeng.gasw'
        Check ($badging -match "versionName='$([regex]::Escape($Version))'") "APK versionName is $Version"
        Check ($badging -match "application-label:'GASW'") 'APK label is GASW'
        Check ($badging -match 'top\.liuzifeng\.gasw\.MainActivity') 'APK activity is top.liuzifeng.gasw.MainActivity'
    } else {
        Write-Host '[!] aapt2 not found; skipping APK metadata' -ForegroundColor Yellow
    }
}

$vi = [Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $installer).Path)
Check ($vi.ProductName -eq 'GASW') "installer ProductName is GASW (got '$($vi.ProductName)')"

if ($fail) { Write-Host "BUILD VERIFY FAILED ($fail)" -ForegroundColor Red; exit 1 }
Write-Host 'BUILD VERIFY OK' -ForegroundColor Green
exit 0
