param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,63}$')][string]$Name,
    [string]$ContentPack,
    [string]$GameplayRules,
    [string]$GameplayRulesSha256,
    [ValidateRange(1024,65535)][int]$LocalPort,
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
$review=$null
if ($GameplayRules -or $GameplayRulesSha256) {
    if (!$GameplayRules -or $GameplayRulesSha256 -notmatch '^[0-9a-f]{64}$') {
        throw 'Provide the gameplay file and its previously reviewed SHA-256 together.'
    }
    $checked=& python (Get-GamePath 'Tools/content.py') rules (Get-GamePath $GameplayRules) --sha256 $GameplayRulesSha256
    if ($LASTEXITCODE) { throw 'Gameplay rules failed release preflight.' }
    $review=$checked | ConvertFrom-Json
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
$config=Get-Content $settings -Raw | ConvertFrom-Json
if ($LocalPort) { $config.urls="http://127.0.0.1:$LocalPort" }
$endpoint=$config.urls
if ($endpoint -notmatch '^http://127\.0\.0\.1:[0-9]+$' -or ([uri]$endpoint).Port -eq 5104) { throw 'Unsafe test endpoint.' }
$seed=Join-Path $work 'catalog.sqlite3'
$player=Join-Path $work 'empty.sqlite3'
Invoke-GameDotnet @('publish','src/GameServer.Host/GameServer.Host.csproj','-c','Release','--artifacts-path',$art,
    '--no-self-contained','-p:UseAppHost=false','-o',(Join-Path $root 'Server'))
# Use the regular migrations and catalog importer on fresh Testing databases.
$started=$false
try {
    & "$PSScriptRoot/RunServer.ps1" -Environment Testing -Port 5107 -ImportBaseline -ContentPack $ContentPack `
        -GameplayRules $GameplayRules -GameplayRulesSha256 $GameplayRulesSha256 `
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
$config | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $root 'Config/Server/Standalone.json') -Encoding utf8
$gameplay=Join-Path $root 'Config/Gameplay'
New-Item -ItemType Directory -Path $gameplay | Out-Null
$revisions=Join-Path $gameplay 'revisions.json'
@'
from pathlib import Path
import sqlite3,sys,json
from contextlib import closing
catalog,players,output,tools=map(Path,sys.argv[1:])
sys.path.insert(0,str(tools))
from backup_database import player_schema_hash
with closing(sqlite3.connect(catalog.as_uri()+"?mode=ro&immutable=1",uri=True)) as c:
    heads=dict(c.execute("select feature,revision_id from active_config order by feature"))
    if c.execute("select 1 from catalog_revisions where source_kind='content-fixture'").fetchone():
        raise ValueError("Fixture catalog is not deployable")
with closing(sqlite3.connect(players.as_uri()+"?mode=ro",uri=True)) as p:
    if p.execute("select count(*) from players").fetchone()[0]:
        raise ValueError("Unexpected player data")
    schema=p.execute("select version from local_dev_schema where id=1").fetchone()[0]
    account=p.execute("pragma user_version").fetchone()[0]
    assets=p.execute("select version from asset_schema where id=1").fetchone()[0]
    fingerprint=player_schema_hash(p)
    for table in ("campaign_victories","campaign_replays","campaign_daily_windows","recruitment_counters"):
        if not p.execute("select 1 from sqlite_master where type='table' and name=?",(table,)).fetchone():
            raise ValueError("Missing player migration for "+table)
with output.open("x",encoding="utf8") as out:
    json.dump({"accountSchema":account,"playerSchema":schema,"assetSchema":assets,
               "playerSchemaSha256":fingerprint,"catalog":heads},out,indent=2)
'@ | python -B - (Join-Path $root 'Database/catalog.sqlite3') $player $revisions (Get-GamePath 'Tools')
if ($LASTEXITCODE) { throw 'Cannot establish deployable catalog and player schema.' }
[IO.File]::Copy((Get-GamePath 'Docs/STANDALONE.md'),(Join-Path $root 'README.md'),$false)
foreach ($pair in @{StartServer='RunServer';StopServer='StopServer';BackupDatabase='BackupDatabase'}.GetEnumerator()) {
    @('@echo off',('pwsh.exe -NoProfile -File "%~dp0Scripts\' + $pair.Value + '.ps1"'),'exit /b %errorlevel%') |
        Set-Content -LiteralPath (Join-Path $root ($pair.Key+'.bat')) -Encoding ascii
}
$apk=Join-Path $root 'Client/Gameplay-unsigned.apk'
& "$PSScriptRoot/BuildClient.ps1" -Destination $apk -ServerUrl $endpoint -ContentPack $ContentPack -Unsigned
$manifest=Join-Path $root 'Resources/manifest.json'
New-Item -ItemType Directory -Path (Split-Path $manifest) | Out-Null
& python (Get-GamePath 'Tools/content.py') manifest $apk $manifest
if ($LASTEXITCODE) { throw 'Cannot verify packaged resources.' }
$meta=Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json
if ($meta.revision -ne ($status.Headers['X-Content-Revision'] | Select-Object -First 1)) { throw 'Server / APK revision mismatch.' }
$heads=Get-Content -LiteralPath $revisions -Raw | ConvertFrom-Json -AsHashtable
if ($review) {
    foreach ($key in $review.heads) {
        if (!$heads.catalog[$key]) { throw "Missing seed revision for gameplay group $key" }
    }
}
if ($heads.catalog['content'] -ne $meta.revision) { throw 'Seed / APK revision mismatch.' }
if (-not $meta.hud.revision -or -not $heads.catalog['function_node'] -or
    $heads.catalog['function_node'] -cne $meta.hud.mapping.unlockRevision) {
    throw 'HUD unlock revision differs from the packaged server catalog.'
}
$files=[ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File) {
    $relative=[IO.Path]::GetRelativePath($root,$file.FullName).Replace('\','/')
    $files[$relative]=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}
[ordered]@{source=$SourceRevision;endpoint=$endpoint;baseline='1.4.4199';content=$meta.revision
    accountSchema=$heads.accountSchema;playerSchema=$heads.playerSchema;assetSchema=$heads.assetSchema
    playerSchemaSha256=$heads.playerSchemaSha256
    catalog=$heads.catalog;gameplayRules=$review;editable=@('Runtime/Config/log-level.txt')
    hudRevision=$meta.hud.revision;unsigned=$true;resourceIssues=$meta.issues.Count;files=$files} | ConvertTo-Json -Depth 5 |
    Set-Content -LiteralPath (Join-Path $root 'deployment.json') -Encoding utf8
Write-Output $root
