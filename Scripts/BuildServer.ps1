param(
    [ValidateSet('Release','Debug')][string]$Configuration = 'Release',
    [string]$ArtifactsPath = 'Build/Server'
)
. "$PSScriptRoot/Common.ps1"
Invoke-GameDotnet @('build',$gameSolution,'-c',$Configuration,'--artifacts-path',(Get-GamePath $ArtifactsPath))
