param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$')][string]$Name,
    [string]$ContentPack,
    [string]$SourceRevision
)
. "$PSScriptRoot/Common.ps1"
if (Test-Path -LiteralPath (Get-GamePath 'deployment.json')) { throw 'Run from the source checkout.' }
if (-not $SourceRevision) {
    $SourceRevision=git -C $gameRoot rev-parse HEAD
    if ($LASTEXITCODE -or (git -C $gameRoot status --porcelain)) { throw 'Use a committed checkout or a clean source archive.' }
}
if ($SourceRevision -notmatch '^[0-9a-f]{40}$') { throw 'Expected source commit.' }
if (Get-ChildItem Env: | Where-Object { $_.Name -match '^(Catalog|Storage|LocalDev|Kestrel)__' }) {
    throw 'Build with clean environment settings.'
}
if ($ContentPack) {
    $pack=Get-GamePath $ContentPack
    $data=Get-Content -LiteralPath $pack -Raw -Encoding utf8 | ConvertFrom-Json
    if ($data.origin -ne 'authored') { throw 'Fixture content cannot be released.' }
}
$root=Get-GamePath "Release/$Name"
$work=Get-GamePath "Build/Package-$Name"
if ((Test-Path -LiteralPath $root) -or (Test-Path -LiteralPath $work)) { throw 'Choose a fresh package name.' }
$art=Join-Path $work 'Artifacts'
$settings=Get-GamePath 'Config/Server/Standalone.json'
$endpoint=(Get-Content $settings -Raw | ConvertFrom-Json).urls
if ($endpoint -notmatch '^http://127\.0\.0\.1:[0-9]+$' -or ([uri]$endpoint).Port -eq 5104) { throw 'Unsafe test endpoint.' }
$seed=Join-Path $work 'catalog.sqlite3'
$player=Join-Path $work 'empty.sqlite3'
Invoke-GameDotnet @('publish','src/GameServer.Host/GameServer.Host.csproj','-c','Release','--artifacts-path',$art,
    '--no-self-contained','-p:UseAppHost=false','-o',(Join-Path $root 'Server'))
# Use the regular migrations and catalog importer on fresh Testing databases.
$started=$false
try {
    & "$PSScriptRoot/RunServer.ps1" -Environment Testing -Port 5107 -ImportBaseline -ContentPack $ContentPack `
        -PlayerDatabase $player -CatalogDatabase $seed -ArtifactsPath $art
    $started=$true
    $status=Invoke-WebRequest -Uri 'http://127.0.0.1:5107/health' -TimeoutSec 10 -UseBasicParsing
    if (($status.Content | ConvertFrom-Json).status -ne 'ready') { throw 'Catalog staging host not ready.' }
    & python (Get-GamePath 'Tools/backup_database.py') (Join-Path $root 'Database') $seed
    if ($LASTEXITCODE) { throw 'Seed backup failed.' }
} finally { if ($started) { & "$PSScriptRoot/StopServer.ps1" -Port 5107 } }
foreach ($file in 'Config/Server/Standalone.json','Config/Baseline/current-config-1.4.4199.json',
    'Scripts/Common.ps1','Scripts/RunServer.ps1','Scripts/StopServer.ps1','Scripts/BackupDatabase.ps1',
    'Tools/backup_database.py') {
    $dest=Join-Path $root $file
    New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
    [IO.File]::Copy((Get-GamePath $file),$dest,$false)
}
$apk=Join-Path $root 'Client/Gameplay-unsigned.apk'
& "$PSScriptRoot/BuildClient.ps1" -Destination $apk -ServerUrl $endpoint -ContentPack $ContentPack -Unsigned
$manifest=Join-Path $root 'Resources/manifest.local.json'
New-Item -ItemType Directory -Path (Split-Path $manifest) | Out-Null
& python (Get-GamePath 'Tools/content.py') manifest $apk $manifest
if ($LASTEXITCODE) { throw 'Cannot verify packaged resources.' }
$meta=Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json
if ($meta.revision -ne ($status.Headers['X-Content-Revision'] | Select-Object -First 1)) { throw 'Server / APK revision mismatch.' }
$files=[ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File) {
    $relative=[IO.Path]::GetRelativePath($root,$file.FullName).Replace('\','/')
    $files[$relative]=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}
[ordered]@{source=$SourceRevision;endpoint=$endpoint;baseline='1.4.4199';content=$meta.revision
    unsigned=$true;resourceIssues=$meta.issues.Count;files=$files} | ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $root 'deployment.json') -Encoding utf8
Write-Output $root
