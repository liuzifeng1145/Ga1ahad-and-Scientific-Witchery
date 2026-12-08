param(
  [string]$Token = $env:GITEE_TOKEN,
  [string]$Version = '0.3',
  [string]$Repo = 'liuzifeng114514/Ga1ahad-and-Scientific-Witchery'
)
$ErrorActionPreference = 'Stop'
if (-not $Token) { throw 'GITEE_TOKEN is empty; pass -Token or set GITEE_TOKEN for this process only.' }
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root "dist\GASW-Setup-$Version.exe"
$apk = Join-Path $root "apps\android\build-output\GASW-$Version-upgrade.apk"
$notesFile = Join-Path $root "docs\RELEASE-$Version.md"
foreach ($p in @($exe, $apk, $notesFile)) { if (-not (Test-Path $p)) { throw "missing $p" } }

$api = "https://gitee.com/api/v5/repos/$Repo"
$tag = "v$Version"
$body = Get-Content $notesFile -Raw
$form = @{
  access_token = $Token
  tag_name = $tag
  name = "GASW $Version"
  body = $body
  target_commitish = 'master'
  prerelease = 'false'
}
try {
  $release = Invoke-RestMethod -Method Post -Uri "$api/releases" -Body $form -ContentType 'application/x-www-form-urlencoded'
  Write-Host "created release id=$($release.id) tag=$($release.tag_name)"
} catch {
  Write-Host "create failed, looking for existing release: $($_.Exception.Message)"
  $release = (Invoke-RestMethod "$api/releases") | Where-Object { $_.tag_name -eq $tag } | Select-Object -First 1
  if (-not $release) { throw }
}
$id = $release.id
foreach ($file in @($exe, $apk)) {
  $name = Split-Path $file -Leaf
  Write-Host "uploading $name ..."
  $null = & curl.exe -sS -X POST "$api/releases/$id/attach_files" `
    -F "access_token=$Token" -F "file=@$file;filename=$name"
  if ($LASTEXITCODE -ne 0) { throw "upload failed: $name" }
}
Write-Host "release ready: $($release.html_url)"
