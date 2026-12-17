param(
    [ValidateSet('Development','Testing','Standalone')][string]$Environment = 'Development',
    [ValidateRange(1,65535)][int]$Port,
    [string]$LanIp,
    [string]$CertificatePath,
    [string]$PlayerDatabase,
    [string]$CatalogDatabase,
    [string]$CatalogRevision,
    [string]$ClientUpdateBundle,
    [string]$ContentPack,
    [string]$GameplayRules,
    [string]$GameplayRulesSha256,
    [string]$ExecutionRules,
    [string]$ExecutionRulesSha256,
    [string]$ShopRules,
    [string]$ShopRulesSha256,
    [string]$ProfileRules,
    [string]$ProfileRulesSha256,
    [switch]$ImportBaseline,
    [string]$ArtifactsPath = 'Build/Server'
)
. "$PSScriptRoot/Common.ps1"
if (Test-Path -LiteralPath (Get-GamePath 'deployment.json')) { $Environment='Standalone' }
if ($ExecutionRules -or $ExecutionRulesSha256) {
    if ($Environment -ne 'Testing' -or !$ImportBaseline -or !$ExecutionRules -or !$CatalogDatabase -or
        $ExecutionRulesSha256 -notmatch '^[0-9a-f]{64}$') {
        throw 'Execution recovery requires isolated Testing, an explicit catalog and a pinned baseline reader.'
    }
    $executionFile=Get-GamePath $ExecutionRules
    if ((Get-FileHash -LiteralPath $executionFile -Algorithm SHA256).Hash -ne $ExecutionRulesSha256) {
        throw 'Execution reader checksum mismatch.'
    }
}
if ($ShopRules -or $ShopRulesSha256) {
    if ($Environment -ne 'Testing' -or !$ImportBaseline -or !$ShopRules -or !$CatalogDatabase -or
        $ShopRulesSha256 -notmatch '^[0-9a-f]{64}$') {
        throw 'Gold shop requires isolated Testing, an explicit catalog and a pinned baseline reader.'
    }
    $shopFile=Get-GamePath $ShopRules
    if ((Get-FileHash -LiteralPath $shopFile -Algorithm SHA256).Hash -ne $ShopRulesSha256) {
        throw 'Shop reader checksum mismatch.'
    }
}
if ($ProfileRules -or $ProfileRulesSha256) {
    if ($Environment -ne 'Testing' -or !$ImportBaseline -or !$ProfileRules -or !$CatalogDatabase -or
        $ProfileRulesSha256 -notmatch '^[0-9a-f]{64}$') {
        throw 'Reviewed current_config requires isolated Testing, ImportBaseline, catalog path and SHA-256.'
    }
    $profileFile=Get-GamePath $ProfileRules
    if ((Get-FileHash -LiteralPath $profileFile -Algorithm SHA256).Hash -ne $ProfileRulesSha256) {
        throw 'Reviewed current_config checksum mismatch.'
    }
}
if ($GameplayRules -or $GameplayRulesSha256) {
    if ($Environment -ne 'Testing' -or !$ImportBaseline -or !$GameplayRules -or
        $GameplayRulesSha256 -notmatch '^[0-9a-f]{64}$' -or !$CatalogDatabase) {
        throw 'Reviewed gameplay rules require isolated Testing, ImportBaseline, catalog path and SHA-256.'
    }
}
$settings = Get-GamePath "Config/$Environment.json"
if ($Environment -eq 'Standalone') {
    if ($ImportBaseline -or $PlayerDatabase -or $CatalogDatabase -or $CatalogRevision -or $ContentPack -or $LanIp -or $Port) {
        throw 'The standalone package uses only the paths and port in Config/Server/Standalone.json.'
    }
    $settings = Get-GamePath 'Config/Server/Standalone.json'
    $bundle=Get-Content -LiteralPath (Get-GamePath 'deployment.json') -Raw | ConvertFrom-Json
    if (Get-ChildItem Env: | Where-Object { $_.Name -match '^(Catalog|Storage|LocalDev|Kestrel)__' }) {
        throw 'External configuration overrides are not supported in the standalone package.'
    }
    foreach ($entry in $bundle.files.PSObject.Properties) {
        $file = Get-GamePath $entry.Name
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.Value) {
            throw "Package checksum mismatch for $($entry.Name)"
        }
    }
    $logOverride=Get-GamePath 'Runtime/Config/log-level.txt'
    $logLevel=$null
    if (Test-Path -LiteralPath $logOverride) {
        $logLevel=([string](Get-Content -LiteralPath $logOverride -Raw)).Trim()
        if ($logLevel -cnotin 'Information','Warning','Error','Critical') { throw 'Invalid standalone log level.' }
    }
}
$defaults = Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
if (-not $Port) { $Port = ([uri]$defaults.urls).Port }
if ($Environment -eq 'Testing') {
    if (-not $PlayerDatabase) { throw 'Testing requires an explicit player fixture path.' }
    $testRoot = (Get-GamePath 'Build') + [IO.Path]::DirectorySeparatorChar
    foreach ($dbPath in @($PlayerDatabase,$CatalogDatabase)) {
        if ($dbPath -and -not (Get-GamePath $dbPath).StartsWith($testRoot,[StringComparison]::OrdinalIgnoreCase)) {
            throw 'Testing databases must be placed under Build.'
        }
    }
}
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port already has a listener."
}

$serverDll = Join-Path (Get-GamePath $ArtifactsPath) 'bin/GameServer.Host/release/GameServer.Host.dll'
if ($Environment -eq 'Standalone') {
    $serverDll = Get-GamePath 'Server/GameServer.Host.dll'
    $PlayerDatabase=Get-GamePath 'Runtime/Players/players.sqlite3'
    $CatalogDatabase=Get-GamePath 'Runtime/Config/catalog.sqlite3'
    if ($Port -eq 5104 -or $defaults.urls -ne "http://127.0.0.1:$Port" -or $defaults.urls -ne $bundle.endpoint) {
        throw 'Standalone endpoint does not match the packaged client.'
    }
    if ((Test-Path -LiteralPath $PlayerDatabase) -and -not (Test-Path -LiteralPath $CatalogDatabase)) {
        throw 'Existing players require their matching catalog. Restore the pair before starting.'
    }
    foreach ($folder in 'Runtime/Players','Runtime/Config') {
        New-Item -ItemType Directory -Path (Get-GamePath $folder) -Force | Out-Null
    }
    if (-not (Test-Path -LiteralPath $CatalogDatabase)) {
        [IO.File]::Copy((Get-GamePath 'Database/catalog.sqlite3'),$CatalogDatabase,$false)
    }
}
if (-not (Test-Path -LiteralPath $serverDll)) { throw 'Build Release with Scripts/BuildServer.ps1 first.' }
$url = "http://127.0.0.1:$Port"
if ($LanIp) {
    if (-not $CertificatePath) { throw 'LAN fixture requires a certificate.' }
    $url = "https://${LanIp}:$Port"
}
$runArgs = @($serverDll,'--SettingsFile',$settings,'--environment',$Environment,'--urls',$url)
if ($ClientUpdateBundle) {
    if ($Environment -eq 'Standalone') { throw 'Use the packaged Standalone server settings for client updates.' }
    $bundleFile=Get-GamePath $ClientUpdateBundle
    if (-not (Test-Path -LiteralPath $bundleFile -PathType Leaf)) { throw 'Missing client data bundle.' }
    $runArgs += @('--ClientUpdates:Bundle',$bundleFile)
}
if ($ExecutionRules) {
    $runArgs += @('--Catalog:ExecutionRulesPath',$executionFile,'--Catalog:ExecutionRulesSha256',$ExecutionRulesSha256)
}
if ($ShopRules) {
    $runArgs += @('--Catalog:ShopRulesPath',$shopFile,'--Catalog:ShopRulesSha256',$ShopRulesSha256)
}
if ($ProfileRules) { $runArgs += @('--Catalog:ProfileRulesPath',$profileFile) }
if ($GameplayRules) {
    $runArgs += @('--Catalog:VerifiedFragmentRules',(Get-GamePath $GameplayRules),
        '--Catalog:GameplayRulesSha256',$GameplayRulesSha256)
}
if ($Environment -eq 'Standalone' -and $logLevel) { $runArgs+=@('--Logging:LogLevel:Default',$logLevel) }
if ($PlayerDatabase) { $runArgs += @('--Storage:Path',(Get-GamePath $PlayerDatabase)) }
if ($CatalogDatabase) { $runArgs += @('--Catalog:Path',(Get-GamePath $CatalogDatabase)) }
if ($CatalogRevision) { $runArgs += @('--Catalog:Revision',$CatalogRevision) }
if ($ContentPack) {
    if (-not $ImportBaseline) { throw 'New content needs -ImportBaseline to check reference IDs.' }
    $packPath=Get-GamePath $ContentPack
    & python (Get-GamePath 'Tools/content.py') validate $packPath
    if ($LASTEXITCODE) { throw 'Content verification failed.' }
    $runArgs += @('--Catalog:ContentPath',$packPath)
}
if ($LanIp) {
    $runArgs += @('--LocalDev:AllowLan','true','--Kestrel:Certificates:Default:Path',(Get-GamePath $CertificatePath))
}
if ($ImportBaseline) {
    $sources = Get-Content -LiteralPath (Get-GamePath 'Resources/sources.json') -Raw | ConvertFrom-Json
    $assetRoot = Get-GameAssetRoot
    $runArgs += @('--Catalog:RuntimeConfig',(Join-Path $assetRoot $sources.runtimeUnlockExport))
    $runArgs += @('--Catalog:AssetDatabaseDirectory',(Join-Path $assetRoot "$($sources.referenceResources)/database"))
}
$logs = Get-GamePath 'Logs'
if ($Environment -eq 'Standalone') { $logs=Get-GamePath 'Runtime/Logs' }
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$stateFile = Join-Path $logs "GameServer-$Port.json"
$runLog = Join-Path $logs ("GameServer-$Port-" + [DateTime]::UtcNow.ToString('yyyyMMddHHmmssfff'))
$dotnet = Get-GameDotnet
$command = @($runArgs | ForEach-Object {
    if ($_ -match '["\r\n]') { throw 'Invalid quote or newline in launch argument.' }
    '"' + $_ + '"'
})
$process = Start-Process -FilePath $dotnet -WorkingDirectory $gameRoot -ArgumentList $command -PassThru -WindowStyle Hidden `
    -RedirectStandardOutput "$runLog.log" -RedirectStandardError "$runLog.err"
Set-Content -LiteralPath $stateFile -Encoding utf8 -Value (@{
    pid = $process.Id; startedUtc = $process.StartTime.ToUniversalTime().ToString('o')
    server = $serverDll; url = $url; log = "$runLog.log"
} | ConvertTo-Json)
$deadline = [DateTime]::UtcNow.AddSeconds(15)
do {
    if ($process.HasExited) { throw "Server exited. See $runLog.err" }
    if (Get-NetTCPConnection -LocalPort $Port -State Listen -OwningProcess $process.Id -ErrorAction SilentlyContinue) {
        Write-Output "$url | PID $($process.Id) | $runLog.log"
        return
    }
    Start-Sleep -Milliseconds 250
} while ([DateTime]::UtcNow -lt $deadline)
throw "Server did not bind $url. See $runLog.err"
