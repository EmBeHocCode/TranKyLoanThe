param([ValidateRange(1,65535)][int]$Port = 5104,[switch]$Standalone)
. "$PSScriptRoot/Common.ps1"
if (Test-Path -LiteralPath (Get-GamePath 'deployment.json')) { $Standalone=$true }
$state = Get-GamePath "Logs/GameServer-$Port.json"
if ($Standalone) {
    $Port=([uri](Get-Content -LiteralPath (Get-GamePath 'deployment.json') -Raw | ConvertFrom-Json).endpoint).Port
    if ($Port -eq 5104) { throw 'Reserved port.' }
    $state=Get-GamePath "Runtime/Logs/GameServer-$Port.json"
}
if (-not (Test-Path -LiteralPath $state)) { Write-Output "No managed server record at port $Port."; return }
$record = Get-Content -LiteralPath $state -Raw | ConvertFrom-Json
$process = Get-Process -Id $record.pid -ErrorAction SilentlyContinue
if (-not $process) { Write-Output "Managed server at port $Port is already stopped."; return }
$processRecord = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId=$($process.Id)"
$serverRoot = (Get-GamePath 'Build') + [IO.Path]::DirectorySeparatorChar
if ($Standalone) {
    $serverRoot=(Get-GamePath 'Server') + [IO.Path]::DirectorySeparatorChar
    if ($record.server -ine (Get-GamePath 'Server/GameServer.Host.dll')) { throw 'Unexpected standalone process.' }
}
if ($process.StartTime.ToUniversalTime() -ne ([DateTimeOffset]$record.startedUtc).UtcDateTime -or
    -not $record.server.StartsWith($serverRoot,[StringComparison]::OrdinalIgnoreCase) -or
    $process.Path -ine (Get-GameDotnet) -or
    -not $processRecord.CommandLine.Contains($record.server,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'The process does not match the managed GameServer record.'
}
Stop-Process -Id $process.Id
if (-not $process.WaitForExit(10000)) { throw 'The managed server did not stop within 10 seconds.' }
Write-Output "Stopped GameServer on port $Port."
