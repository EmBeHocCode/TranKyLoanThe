param(
    [string]$Destination,
    [string]$RestoreFrom,
    [string]$PlayerDatabase = 'Data/tranky-local.sqlite3',
    [string]$CatalogDatabase = 'Data/config-1.4.4199.sqlite3',
    [string]$Phase2Database = 'Data/phase2-msi.sqlite3'
)
. "$PSScriptRoot/Common.ps1"
if ($RestoreFrom) {
    if ($Destination -or -not (Test-Path -LiteralPath (Get-GamePath 'deployment.json'))) {
        throw 'Restore only to a fresh standalone package.'
    }
    & python (Get-GamePath 'Tools/backup_database.py') (Get-GamePath 'Runtime') --restore (Get-GamePath $RestoreFrom) --deployment (Get-GamePath 'deployment.json')
    if ($LASTEXITCODE) { throw 'Restore refused. Check the backup manifest and choose an unused release copy.' }
    return
}
if (Test-Path -LiteralPath (Get-GamePath 'deployment.json')) {
    if (-not $Destination) { $Destination = 'Runtime/Backups/' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff') }
    & python (Get-GamePath 'Tools/backup_database.py') (Get-GamePath $Destination) `
        (Get-GamePath 'Runtime/Players/players.sqlite3') (Get-GamePath 'Runtime/Config/catalog.sqlite3') `
        --deployment (Get-GamePath 'deployment.json')
    if ($LASTEXITCODE) { throw 'Standalone backup failed.' }
    return
}
if (-not $Destination) { $Destination = 'Backups/sqlite-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff') }
& python (Get-GamePath 'Tools/backup_database.py') (Get-GamePath $Destination) `
    (Get-GamePath $PlayerDatabase) (Get-GamePath $CatalogDatabase) (Get-GamePath $Phase2Database)
if ($LASTEXITCODE -ne 0) { throw "SQLite backup returned exit code $LASTEXITCODE." }
