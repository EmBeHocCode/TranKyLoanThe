param(
    [ValidateRange(1,65535)][int]$Port = 5107,
    [string]$ArtifactsPath = 'Build/Server',
    [switch]$LuaParity
)
. "$PSScriptRoot/Common.ps1"
$testDirectory = Get-GamePath ('Build/Tests/' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$fixturePlayer = Join-Path $testDirectory 'players.sqlite3'
$fixtureCatalog = Join-Path $testDirectory 'catalog.sqlite3'
& "$PSScriptRoot/BuildServer.ps1" -ArtifactsPath $ArtifactsPath
if ($LuaParity) {
    $generated = Join-Path $testDirectory 'battle-from-luajit.json'
    $winDrive = $generated.Substring(0,1).ToLowerInvariant()
    $wslOutput = '/mnt/' + $winDrive + ($generated.Substring(2).Replace('\','/'))
    $assetRoot = if ($env:TRANKY_ASSET_ROOT) { Get-GamePath $env:TRANKY_ASSET_ROOT } else {
        (Get-Content -LiteralPath (Get-GamePath 'Resources/sources.json') -Raw | ConvertFrom-Json).assetRoot
    }
    $assetsWsl = '/mnt/' + $assetRoot.Substring(0,1).ToLowerInvariant() + $assetRoot.Substring(2).Replace('\','/').TrimEnd('/') + '/assets/scripts'
    $toolWin = Get-GamePath 'Tools/verify_phase4_battle.py'
    $toolWsl = '/mnt/' + $toolWin.Substring(0,1).ToLowerInvariant() + $toolWin.Substring(2).Replace('\','/')
    $luaPythonPath = if ($env:TRANKY_LUAJIT_PYTHONPATH) { $env:TRANKY_LUAJIT_PYTHONPATH } else { '/mnt/c/GameAssets/work/audit_14199_lua' }
    & wsl -d Ubuntu -- env "PYTHONPATH=$luaPythonPath" python3 $toolWsl --assets $assetsWsl --output $wslOutput
    if ($LASTEXITCODE -ne 0) { throw 'LuaJIT reference execution failed.' }
    $fixture = Get-GamePath 'Server/tests/GameServer.BattleTests/Fixtures/battle-luajit-4199.json'
    $known = (Get-Content -LiteralPath $fixture -Raw).Replace("`r`n","`n")
    if ((Get-Content -LiteralPath $generated -Raw) -cne $known) { throw 'Rebuilt LuaJIT fixture differs from the reference.' }
}
$previousUrl = $env:TRANKY_TEST_URL
$previousArtifacts = $env:TRANKY_TEST_ARTIFACTS
$started = $false
try {
    & "$PSScriptRoot/RunServer.ps1" -Environment Testing -Port $Port -PlayerDatabase $fixturePlayer `
        -CatalogDatabase $fixtureCatalog -ArtifactsPath $ArtifactsPath
    $started = $true
    $env:TRANKY_TEST_URL = "http://127.0.0.1:$Port/"
    $env:TRANKY_TEST_ARTIFACTS = $testDirectory
    Invoke-GameDotnet @('test',$gameSolution,'-c','Release','--no-build','--artifacts-path',(Get-GamePath $ArtifactsPath), `
        '--logger','trx','--results-directory',$testDirectory)
} finally {
    $env:TRANKY_TEST_URL = $previousUrl
    $env:TRANKY_TEST_ARTIFACTS = $previousArtifacts
    if ($started) { & "$PSScriptRoot/StopServer.ps1" -Port $Port }
}
Write-Output $testDirectory
