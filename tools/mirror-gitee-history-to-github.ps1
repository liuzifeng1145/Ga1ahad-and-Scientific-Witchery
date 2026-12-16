param(
  [string]$Root = (Join-Path $PSScriptRoot '..\.build\gh-archive')
)
$ErrorActionPreference = 'Continue'
$Root = (Resolve-Path $Root).Path
$dirs = Get-ChildItem $Root -Directory | Where-Object { $_.Name -match '^v0\.[1-4](\.\d+)?$' } | Sort-Object Name
if (-not $dirs) { throw "no historical release folders in $Root" }
foreach ($d in $dirs) {
  $metaPath = Join-Path $d.FullName 'meta.json'
  if (-not (Test-Path $metaPath)) { Write-Host "skip $($d.Name): no meta.json"; continue }
  $meta = [IO.File]::ReadAllText($metaPath, [Text.Encoding]::UTF8) | ConvertFrom-Json
  $tag = $meta.tag
  $title = $meta.name
  if (-not $title) { $title = "GASW $tag" }
  # Prefer the clean local release notes over potentially mojibake Gitee bodies.
  $docsDir = Join-Path $PSScriptRoot '..\docs'
  $localNotes = Join-Path $docsDir ("RELEASE-" + ($tag -replace '^v', '') + ".md")
  if (Test-Path $localNotes) {
    $notes = [IO.File]::ReadAllText($localNotes, [Text.Encoding]::UTF8)
  } else {
    $notes = [string]$meta.body
  }
  if ($notes -notmatch 'Mirrored from Gitee') {
    $notes += "`n`n---`n`n> Historical release mirrored from Gitee (primary): https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/$tag`n"
  }
  $notesPath = Join-Path $d.FullName 'notes.md'
  [IO.File]::WriteAllText($notesPath, $notes, (New-Object Text.UTF8Encoding($false)))
  $env:GH_PAGER = 'cat'
  $ErrorActionPreference = 'SilentlyContinue'
  & gh release view $tag --json id 2>$null | Out-Null
  $viewExit = $LASTEXITCODE
  $ErrorActionPreference = 'Continue'
  if ($viewExit -ne 0) {
    Write-Host "creating release $tag ..."
    & gh release create $tag --title $title --notes-file $notesPath | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed for $tag" }
  } else {
    Write-Host "release $tag exists"
  }
  $files = @($meta.assets | ForEach-Object { Join-Path $d.FullName $_.name } | Where-Object { Test-Path $_ })
  if ($files.Count -gt 0) {
    Write-Host "uploading $($files.Count) asset(s) for $tag ..."
    $ghArgs = @('release', 'upload', $tag) + $files + @('--clobber')
    & gh @ghArgs | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "gh release upload failed for $tag" }
  }
  Write-Host "DONE $tag"
}
Write-Host 'ALL HISTORICAL RELEASES MIRRORED'
