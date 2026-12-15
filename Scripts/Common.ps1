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

function Invoke-GameDotnet([string[]]$Arguments) {
    Push-Location $gameServerRoot
    try {
        & (Get-GameDotnet) @Arguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet returned exit code $LASTEXITCODE." }
    } finally { Pop-Location }
}
