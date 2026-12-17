#requires -Version 7.4
[CmdletBinding(DefaultParameterSetName='Publish')]
param(
    [Parameter(Mandatory)][string]$KeyDirectory,
    [Parameter(Mandatory,ParameterSetName='Init')][switch]$Initialize,
    [Parameter(Mandatory,ParameterSetName='Publish')][string]$BaseApk,
    [Parameter(Mandatory,ParameterSetName='Publish')][string]$Bundle,
    [Parameter(Mandatory,ParameterSetName='Publish')][ValidateRange(1,2147483647)][int]$Sequence,
    [Parameter(ParameterSetName='Publish')][string]$ResourceDirectory='Resources/Local/res'
)
. "$PSScriptRoot/Common.ps1"
$ErrorActionPreference='Stop'
if (-not $IsWindows) {throw 'This local signing tool requires Windows user protection.'}
$dir=Get-GamePath $KeyDirectory
if ($dir.StartsWith((Get-GamePath '.').TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -and
    -not $dir.StartsWith((Get-GamePath 'Build')+'\',[StringComparison]::OrdinalIgnoreCase)) {throw 'Keep signing keys outside source.'}
$private=Join-Path $dir 'client-data.dpapi'
$public=Join-Path $dir 'client-data.der'
$rsa=[Security.Cryptography.RSA]::Create(3072)
try {
    if ($Initialize) {
        if ((Test-Path $private) -or (Test-Path $public)) {throw 'Signing identity already exists.'}
        [IO.Directory]::CreateDirectory($dir) | Out-Null
        $secret=[Convert]::ToBase64String($rsa.ExportPkcs8PrivateKey()) | ConvertTo-SecureString -AsPlainText -Force
        $secret | ConvertFrom-SecureString | Set-Content -LiteralPath $private -NoNewline
        [IO.File]::WriteAllBytes($public,$rsa.ExportSubjectPublicKeyInfo())
        Write-Output $public
        return
    }
    $read=0
    $secret=[Net.NetworkCredential]::new('',(Get-Content -Raw -LiteralPath $private | ConvertTo-SecureString))
    $rsa.ImportPkcs8PrivateKey([Convert]::FromBase64String($secret.Password),[ref]$read)
    $file=Get-GamePath $Bundle
    if (-not $file.EndsWith('.zip') -or -not $file.StartsWith((Get-GamePath 'Build')+'\',[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Stage the signed ZIP under Build.'
    }
    $pending=$file+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
    try {
        $payload=& python -B (Get-GamePath 'Tools/client_update.py') (Get-GamePath $BaseApk) $file $pending $Sequence (Get-GamePath $ResourceDirectory) ([Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()))
        if ($LASTEXITCODE -or !$payload) { throw 'Cannot prepare update.' }
        $bytes=[Convert]::FromBase64String($payload)
        $signature=$rsa.SignData($bytes,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $header=@{payload=$payload;signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json -Compress
        $zip=[IO.Compression.ZipFile]::Open($pending,[IO.Compression.ZipArchiveMode]::Update)
        try {
            $out=$zip.CreateEntry('manifest').Open()
            try { $out.Write([Text.Encoding]::UTF8.GetBytes($header)) } finally { $out.Dispose() }
        } finally { $zip.Dispose() }
        [IO.File]::Move($pending,$file,$true)
        $info=[Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
        Write-Output "Client update $Sequence | $($info.files.Count) changed files | $($info.bytes) bytes | $file"
    } finally { if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending } }
} finally { $rsa.Dispose() }
