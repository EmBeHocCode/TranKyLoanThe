Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$gameRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$gameServerRoot = Join-Path $gameRoot 'Server'
$gameSolution = Join-Path $gameServerRoot 'TranKyLoanThe.sln'

function Get-GameDotnet {
    $bundledSdk = Join-Path $env:LOCALAPPDATA 'TranKyLoanThe/dotnet/dotnet.exe'
    if (Test-Path -LiteralPath $bundledSdk) { return $bundledSdk }
    return (Get-Command dotnet -ErrorAction Stop).Source
}

function Get-GamePath([string]$Path) {
    return [IO.Path]::GetFullPath($Path, $gameRoot)
}

function Get-GameAssetRoot {
    if ($env:TRANKY_ASSET_ROOT) { return Get-GamePath $env:TRANKY_ASSET_ROOT }
    $local = Get-GamePath 'Resources/Baseline'
    if (Test-Path -LiteralPath $local -PathType Container) { return $local }
    $sources = Get-Content -LiteralPath (Get-GamePath 'Resources/sources.json') -Raw | ConvertFrom-Json
    return Get-GamePath $sources.assetRoot
}

function Invoke-GameDotnet([string[]]$Arguments) {
    Push-Location $gameServerRoot
    try {
        & (Get-GameDotnet) @Arguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet returned exit code $LASTEXITCODE." }
    } finally { Pop-Location }
}
