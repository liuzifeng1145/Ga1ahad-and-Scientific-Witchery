<#
.SYNOPSIS
    Builds the Exc-libur Android viewer and copies the APK to build-output/.

.DESCRIPTION
    One command for the whole flow:
      1. locate the provisioned JDK 21 / Android SDK / Gradle 8.9
      2. write local.properties (sdk.dir)
      3. optionally mirror the project to an ASCII-only path (only needed when the
         checkout path contains non-ASCII characters; the -Mirror switch forces it)
      4. run Gradle (assembleDebug / assembleRelease, optionally unit tests)
      5. copy the APK to apps/android/build-output/

    Works from a cold Gradle cache: dependencies are resolved from google() and
    mavenCentral() on the first run.

.PARAMETER Test
    Also run the JVM unit tests (gradle :app:testDebugUnitTest).

.PARAMETER Clean
    Run the Gradle clean task first.

.PARAMETER Release
    Build the release variant instead of debug (unsigned).

.PARAMETER Mirror
    Force the ASCII mirror copy even when the project path is already ASCII.

.PARAMETER MirrorPath
    Mirror destination used with -Mirror or an ASCII-unsafe checkout path.

.EXAMPLE
    .\build.ps1

.EXAMPLE
    .\build.ps1 -Test -Clean
#>
[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Clean,
    [switch]$Release,
    [switch]$Mirror,
    [string]$MirrorPath = 'G:\build\exal-android'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Fail([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

$projectDir = $PSScriptRoot
$repoRoot = Split-Path (Split-Path $projectDir -Parent) -Parent

# --- toolchain -------------------------------------------------------------

$jdkCandidates = @()
if ($env:JAVA_HOME) { $jdkCandidates += $env:JAVA_HOME }
$jdkCandidates += 'C:\Program Files\Java\jdk-21.0.12.1'
$jdkCandidates += 'C:\Program Files\Java\jdk-21'
$jdkCandidates += 'C:\Program Files\Eclipse Adoptium\jdk-21*'
foreach ($base in @('C:\Program Files\Java', 'C:\Program Files\Eclipse Adoptium', 'C:\Program Files\Microsoft')) {
    if (Test-Path $base) {
        $jdkCandidates += (Get-ChildItem $base -Directory -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName)
    }
}
$jdkHome = $null
foreach ($candidate in $jdkCandidates) {
    $resolved = $candidate
    if ($candidate -and $candidate.Contains('*')) {
        $resolved = (Get-Item $candidate -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName)
    }
    if ($resolved -and (Test-Path (Join-Path $resolved 'bin\java.exe'))) {
        $jdkHome = $resolved
        break
    }
}
if (-not $jdkHome) { Fail 'No JDK 21 found. Set JAVA_HOME to a JDK 21 installation.' }

$sdkCandidates = @()
if ($env:ANDROID_HOME) { $sdkCandidates += $env:ANDROID_HOME }
if ($env:ANDROID_SDK_ROOT) { $sdkCandidates += $env:ANDROID_SDK_ROOT }
$sdkCandidates += (Join-Path $repoRoot '.tools\android-sdk')
$sdkDir = $null
foreach ($candidate in $sdkCandidates) {
    if ($candidate -and (Test-Path (Join-Path $candidate 'platforms\android-34'))) {
        $sdkDir = $candidate
        break
    }
}
if (-not $sdkDir) { Fail 'Android SDK with platforms;android-34 not found. Expected .tools\android-sdk.' }
if (-not (Test-Path (Join-Path $sdkDir 'build-tools\34.0.0\aapt2.exe'))) {
    Fail 'build-tools;34.0.0 is missing from the Android SDK.'
}

$gradleBat = Join-Path $repoRoot '.tools\gradle-8.9\bin\gradle.bat'
if (-not (Test-Path $gradleBat)) {
    $onPath = Get-Command gradle -ErrorAction SilentlyContinue
    if ($onPath) {
        $gradleBat = $onPath.Source
    } else {
        Fail 'Gradle 8.9 not found. Expected .tools\gradle-8.9\bin\gradle.bat.'
    }
}

Write-Step "JDK    : $jdkHome"
Write-Step "SDK    : $sdkDir"
Write-Step "Gradle : $gradleBat"

$env:JAVA_HOME = $jdkHome
$env:ANDROID_HOME = $sdkDir
$env:ANDROID_SDK_ROOT = $sdkDir
$env:PATH = "$jdkHome\bin;$sdkDir\platform-tools;$sdkDir\build-tools\34.0.0;$env:PATH"
$env:GRADLE_OPTS = '-Dfile.encoding=UTF-8'

# --- build directory -------------------------------------------------------

$isAsciiPath = $projectDir -notmatch '[^\x00-\x7F]'
$buildDir = $projectDir
if ($Mirror -or -not $isAsciiPath) {
    $buildDir = $MirrorPath
    Write-Step "Mirroring sources to ASCII path $buildDir"
    New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
    $robocopyArgs = @(
        $projectDir,
        $buildDir,
        '/MIR', '/NFL', '/NDL', '/NJH', '/NJS', '/NP',
        '/XD', (Join-Path $projectDir 'build'), (Join-Path $projectDir 'build-output'),
        (Join-Path $projectDir '.gradle'), (Join-Path $projectDir '.idea'),
        '/XF', 'local.properties'
    )
    & robocopy @robocopyArgs | Out-Null
    if ($LASTEXITCODE -ge 8) { Fail "robocopy failed with exit code $LASTEXITCODE" }
} else {
    Write-Step 'ASCII checkout path detected - building in place'
}

$localProperties = Join-Path $buildDir 'local.properties'
"sdk.dir=$($sdkDir -replace '\\', '/')" | Set-Content -LiteralPath $localProperties -Encoding ASCII

# --- gradle ----------------------------------------------------------------

$tasks = @()
if ($Clean) { $tasks += 'clean' }
$tasks += if ($Release) { ':app:assembleRelease' } else { ':app:assembleDebug' }
if ($Test) { $tasks += ':app:testDebugUnitTest' }

Write-Step ("Running: gradle " + ($tasks -join ' '))
Push-Location $buildDir
try {
    & $gradleBat --console=plain --stacktrace @tasks
    if ($LASTEXITCODE -ne 0) { throw "Gradle failed with exit code $LASTEXITCODE" }
} finally {
    Pop-Location
}

# --- collect the artifact --------------------------------------------------

$variant = if ($Release) { 'release' } else { 'debug' }
$apkName = if ($Release) { 'app-release-unsigned.apk' } else { 'app-debug.apk' }
$sourceApk = Join-Path $buildDir "app\build\outputs\apk\$variant\$apkName"
if (-not (Test-Path $sourceApk)) { Fail "APK not found at $sourceApk" }

# ASCII-only script body: the artifact name is ASCII so packaging scripts can copy it
# without codepage issues (the app label inside the APK still uses the alpha brand).
$platform = if ($Release) { 'release-unsigned' } else { 'debug' }
$destName = "Excalibur-$platform.apk"

$outDir = Join-Path $projectDir 'build-output'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$destApk = Join-Path $outDir $destName
Copy-Item -LiteralPath $sourceApk -Destination $destApk -Force

$sizeMb = [math]::Round((Get-Item -LiteralPath $destApk).Length / 1MB, 2)
Write-Step "APK: $destApk ($sizeMb MB)"
if ($Test) {
    $report = Join-Path $buildDir 'app\build\reports\tests\testDebugUnitTest\index.html'
    if (Test-Path $report) { Write-Host "Tests: $report" -ForegroundColor Green }
}
Write-Host 'BUILD OK' -ForegroundColor Green
exit 0
