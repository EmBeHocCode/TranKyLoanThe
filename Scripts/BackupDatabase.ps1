param(
    [string]$Destination,
    [string]$PlayerDatabase = 'Data/tranky-local.sqlite3',
    [string]$CatalogDatabase = 'Data/config-1.4.4199.sqlite3',
    [string]$Phase2Database = 'Data/phase2-msi.sqlite3'
)
. "$PSScriptRoot/Common.ps1"
if (-not $Destination) { $Destination = 'Backups/sqlite-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff') }
& python (Get-GamePath 'Tools/backup_database.py') (Get-GamePath $Destination) `
    (Get-GamePath $PlayerDatabase) (Get-GamePath $CatalogDatabase) (Get-GamePath $Phase2Database)
if ($LASTEXITCODE -ne 0) { throw "SQLite backup returned exit code $LASTEXITCODE." }
