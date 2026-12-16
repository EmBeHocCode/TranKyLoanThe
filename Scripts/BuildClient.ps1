param(
    [Parameter(Mandatory)][string]$Destination,
    [string]$ServerUrl,
    [string]$ServerCa,
    [string]$ContentPack,
    [string]$UiPreviewReport,
    [switch]$Unsigned,
    [switch]$SkillReader,
    [switch]$OpponentReader,
    [ValidateSet('arm64-v8a','armeabi-v7a')][string]$Abi = 'arm64-v8a'
)
. "$PSScriptRoot/Common.ps1"
if (-not $ServerUrl) {
    $ServerUrl = (Get-Content -LiteralPath (Get-GamePath 'Config/Development.json') -Raw | ConvertFrom-Json).urls
}
$buildArgs = @((Get-GamePath 'Client/Tooling/build.py'),(Get-GamePath $Destination),'--server-url',$ServerUrl,'--abi',$Abi)
if ($ServerCa) { $buildArgs += @('--server-ca',(Get-GamePath $ServerCa)) }
if ($ContentPack) { $buildArgs += @('--content-pack',(Get-GamePath $ContentPack)) }
if ($UiPreviewReport) { $buildArgs += @('--ui-preview-report',(Get-GamePath $UiPreviewReport)) }
if ($Unsigned) { $buildArgs += '--unsigned' }
if ($SkillReader) { $buildArgs += '--skill-reader' }
if ($OpponentReader) { $buildArgs += '--opponent-reader' }
& python @buildArgs
if ($LASTEXITCODE -ne 0) { throw "Android build returned exit code $LASTEXITCODE." }
