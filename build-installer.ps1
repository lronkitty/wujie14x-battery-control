[CmdletBinding()]
param(
    [string]$Version = '1.0.1',
    [string]$Dotnet = 'dotnet',
    [string]$InnoSetup = 'ISCC.exe',
    [string]$CertificateThumbprint
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Supply a version such as 1.0.0.' }
$compiler = (Get-Command $InnoSetup -CommandType Application).Source
& (Join-Path $PSScriptRoot 'build.ps1') -Dotnet $Dotnet -Version $Version

$dist = Join-Path $PSScriptRoot 'dist'
$work = (New-Item -ItemType Directory -Path (Join-Path $dist ('package-' + [guid]::NewGuid().ToString('N')))).FullName
$payload = (New-Item -ItemType Directory -Path (Join-Path $work 'payload')).FullName
$output = (New-Item -ItemType Directory -Force -Path (Join-Path $dist "release-v$Version")).FullName
$subject = 'CN=Wujie 14X Battery Control Code Signing'
if ($CertificateThumbprint) {
    if ($CertificateThumbprint -notmatch '^[a-fA-F0-9]{40}$') { throw 'Invalid certificate thumbprint.' }
    $signer = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
} else {
    $signer = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Subject -eq $subject -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
    if (!$signer) {
        $certificateArgs = @{
            Type = 'CodeSigningCert'
            Subject = $subject
            CertStoreLocation = 'Cert:\CurrentUser\My'
            KeyUsage = 'DigitalSignature'
            KeyExportPolicy = 'NonExportable'
            HashAlgorithm = 'SHA256'
            KeyAlgorithm = 'RSA'
            KeyLength = 3072
            NotAfter = (Get-Date).AddYears(3)
        }
        $signer = New-SelfSignedCertificate @certificateArgs
    }
}
if (!$signer.HasPrivateKey -or $signer.NotAfter -le (Get-Date)) { throw 'No usable signing certificate.' }

function Sign-ReleaseBinary([string]$Path) {
    $result = Set-AuthenticodeSignature -LiteralPath $Path -Certificate $signer -HashAlgorithm SHA256
    if ($result.SignerCertificate.Thumbprint -ne $signer.Thumbprint -or
        $result.Status -notin 'Valid', 'NotTrusted', 'UnknownError') {
        throw "Could not verify Authenticode signing of $Path ($($result.Status))."
    }
    Write-Host "$([IO.Path]::GetFileName($Path)): $($result.Status)"
}

foreach ($exe in 'wujie14x-battery-control.exe', 'wujie14x-battery-cli.exe') {
    $destination = Join-Path $payload $exe
    Copy-Item -LiteralPath (Join-Path $dist $exe) -Destination $destination
    Sign-ReleaseBinary $destination
}
foreach ($file in 'LICENSE', 'installer/INSTALL.md', 'THIRD-PARTY-NOTICES.md', 'licenses') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $payload -Recurse
}

$messages = Join-Path $work 'ChineseSimplified.isl'
$translation = 'https://raw.githubusercontent.com/jrsoftware/issrc/fa7ef7b755340281c0052f780239d94d4d26438b/Files/Languages/ChineseSimplified.isl'
$translationHash = 'E0B0B350E2245F3C5E65586DFE43D574F6E7F06F2261149ABA284954B3FC9A8D'
Invoke-WebRequest $translation -OutFile $messages
if ((Get-FileHash -LiteralPath $messages -Algorithm SHA256).Hash -ne $translationHash) {
    throw 'The Inno Setup translation checksum did not match.'
}

$iss = Join-Path $PSScriptRoot 'installer/BatteryControl.iss'
& $compiler /Q $iss "/DBuildVersion=$Version" "/DPayload=$payload" "/DOutputFolder=$output" "/DChineseMessages=$messages"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed (exit $LASTEXITCODE)." }
$setup = Join-Path $output 'Wujie14X-BatteryControl-Setup-x64.exe'
Sign-ReleaseBinary $setup

$cert = Join-Path $output 'Wujie14X-BatteryControl-CodeSigning.cer'
Export-Certificate -Cert $signer -FilePath $cert -Force | Out-Null
$setupHash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash
$certHash = (Get-FileHash -LiteralPath $cert -Algorithm SHA256).Hash
$template = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'installer/Verify-Installer.ps1.in') -Raw
$verifier = Join-Path $output 'Verify-Installer.ps1'
$template.Replace('@SETUP_SHA256@', $setupHash).Replace('@CERT_SHA256@', $certHash).Replace('@THUMBPRINT@', $signer.Thumbprint) |
    Set-Content -LiteralPath $verifier -Encoding Ascii -NoNewline

$guide = Join-Path $output 'INSTALL.md'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'installer/INSTALL.md') -Destination $guide -Force
$files = @($setup, $cert, $verifier, $guide)
$manifest = Join-Path $output 'SHA256SUMS.txt'
$files | ForEach-Object {
    "$((Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path $_ -Leaf)"
} | Set-Content -LiteralPath $manifest -Encoding Ascii
$zip = Join-Path $output "Wujie14X-BatteryControl-$Version-windows-x64.zip"
Compress-Archive -LiteralPath ($files + $manifest) -DestinationPath $zip -CompressionLevel Optimal -Force
"$((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path $zip -Leaf)" |
    Set-Content -LiteralPath "$zip.sha256" -Encoding Ascii
Get-Item -LiteralPath $zip, "$zip.sha256"
