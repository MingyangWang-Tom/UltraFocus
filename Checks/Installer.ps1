[CmdletBinding()]
param([Parameter(Mandatory)][string]$Stage,[Parameter(Mandatory)][string]$Version,[Parameter(Mandatory)][string]$Thumbprint)
$ErrorActionPreference='Stop'
$isolated=Join-Path $Stage 'isolated'
$installer=Join-Path $Stage 'Smoke.exe'
function Invoke-InstallerCheck([string]$Executable,[string[]]$Options) {
    $process=Start-Process -FilePath $Executable -ArgumentList $Options -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$Executable returned $($process.ExitCode)" }
}
function Install-TestCopy([string]$Log) {
    Invoke-InstallerCheck $installer @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',('/LOG="'+$Stage+'\'+$Log+'"'))
    foreach($name in 'UltraFocus.exe','UltraFocus.dll','Core.dll',"UltraFocus.Bridge-$Version.exe",'unins000.exe') {
        $signature=Get-AuthenticodeSignature -LiteralPath "$isolated\$name"
        if ($signature.SignerCertificate.Thumbprint -ne $Thumbprint) { throw "Missing test signature on $name" }
    }
    $hostConfig=Get-Content "$isolated\bridge.json" -Raw | ConvertFrom-Json
    if ($hostConfig.path -ne "UltraFocus.Bridge-$Version.exe" -or !(Test-Path "$isolated\Extension\manifest.json")) {
        throw 'Missing extension or mismatched bridge'
    }
    if ($hostConfig.allowed_origins.Count -ne 1 -or
        $hostConfig.allowed_origins[0] -ne 'chrome-extension://fllmiampadidjenemcakbbldjbnkkllk/') {
        throw 'Unexpected extension identity.'
    }
    # The native host should start and exit on EOF without sending an IPC request.
    $start=[Diagnostics.ProcessStartInfo]::new((Join-Path $isolated $hostConfig.path))
    $start.UseShellExecute=$false
    $start.CreateNoWindow=$true
    $start.RedirectStandardInput=$true
    $process=[Diagnostics.Process]::Start($start)
    try {
        $process.StandardInput.Close()
        if (!$process.WaitForExit(15000) -or $process.ExitCode) { throw 'Standalone browser host failed.' }
    } finally { $process.Dispose() }
}
if (Test-Path -LiteralPath $isolated) { throw 'Expected a new isolated installation path.' }
New-Item -ItemType Directory -Path $isolated | Out-Null
foreach ($legacy in 'Install.ps1','Uninstall.ps1','UltraFocus.Bridge.exe') {
    Set-Content -LiteralPath "$isolated\$legacy" -Value 'legacy placeholder'
}
Install-TestCopy 'install.log'
if (Test-Path -LiteralPath "$isolated\Uninstall.ps1") { throw 'Legacy migration failed.' }
if ((Get-Item "$isolated\UltraFocus.exe").VersionInfo.ProductVersion -notlike "$Version-localtest*") {
    throw 'Local build must advertise its test channel.'
}
$marker="$isolated\user-owned.txt"
Set-Content -LiteralPath $marker -Value 'untouched'
Install-TestCopy 'upgrade.log'
Invoke-InstallerCheck "$isolated\UltraFocus.exe" @('--render')
Invoke-InstallerCheck "$isolated\unins000.exe" @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART')
if ((Test-Path "$isolated\UltraFocus.exe") -or (Get-Content $marker) -ne 'untouched') {
    throw 'Uninstall did not preserve the unrelated sentinel file or left the app behind.'
}
Write-Output 'PASS isolated install, reinstall, signed payload and uninstaller, app render, removal and data retention.'
