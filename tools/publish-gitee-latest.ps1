param(
  [string]$Token = $env:GITEE_TOKEN,
  [string]$Repo = 'liuzifeng114514/Ga1ahad-and-Scientific-Witchery',
  [string]$Tag = 'latest',
  [string]$Suffix = '-0.5'
)
$ErrorActionPreference = 'Stop'
if (-not $Token) { throw 'GITEE_TOKEN is empty; pass -Token or set GITEE_TOKEN for this process only.' }
$root = Split-Path -Parent $PSScriptRoot
$latest = Join-Path $root 'dist\latest'
$files = @(
  @{ Path = Join-Path $latest 'GASW-Setup.exe'; Name = "GASW-Setup$Suffix.exe" },
  @{ Path = Join-Path $latest 'GASW-android.apk'; Name = "GASW-android$Suffix.apk" }
)
foreach ($f in $files) { if (-not (Test-Path $f.Path)) { throw "missing $($f.Path)" } }
$api = "https://gitee.com/api/v5/repos/$Repo"
$releases = Invoke-RestMethod "$api/releases?access_token=$Token&per_page=100"
$release = $releases | Where-Object { $_.tag_name -eq $Tag } | Select-Object -First 1
if (-not $release) { throw "release with tag '$Tag' not found" }
$id = $release.id
Write-Host "release id=$id tag=$($release.tag_name) name=$($release.name)"
$existing = @($release.assets | ForEach-Object { $_.name })
foreach ($f in $files) {
  if ($existing -contains $f.Name) { Write-Host "asset already exists, replacing by re-upload attempt: $($f.Name)" }
}
foreach ($f in $files) {
  Write-Host "uploading $($f.Name) ($([math]::Round((Get-Item $f.Path).Length/1MB,2)) MB) ..."
  $resp = & curl.exe -sS -X POST "$api/releases/$id/attach_files" -F "access_token=$Token" -F "file=@$($f.Path);filename=$($f.Name)"
  if ($LASTEXITCODE -ne 0) { throw "upload failed: $($f.Name)" }
  Write-Host "  -> $resp"
}
$notes = Join-Path $root 'docs\RELEASE-0.5.md'
if (Test-Path $notes) {
  $body = Get-Content $notes -Raw
  $form = @{ access_token = $Token; name = 'Ga1ahad and Scientific Witchery 0.5'; body = $body }
  $null = Invoke-RestMethod -Method Patch -Uri "$api/releases/$id" -Body $form -ContentType 'application/x-www-form-urlencoded'
  Write-Host 'release notes updated'
}
$after = (Invoke-RestMethod "$api/releases/$id?access_token=$Token")
$after.assets | ForEach-Object { Write-Host ("asset {0} | {1}" -f $_.name, $_.browser_download_url) }
