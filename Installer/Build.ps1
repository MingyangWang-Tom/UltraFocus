# Windows PowerShell 5.1. No signing key or certificate is stored in the repository.
[CmdletBinding(DefaultParameterSetName='Production')]
param(
    [Parameter(Mandatory,ParameterSetName='Test')][switch]$TestSign,
    [Parameter(Mandatory,ParameterSetName='Production')][ValidatePattern('^[a-fA-F0-9]{40}$')][string]$Thumbprint,
    [Parameter(ParameterSetName='Production')][switch]$Publish,
    [Parameter(ParameterSetName='Test')][switch]$PublishTest,
    [Parameter(ParameterSetName='Test')][switch]$Smoke,
    [string]$Compiler=$env:ISCC_PATH, [string]$SignTool=$env:SIGNTOOL_PATH,
    [switch]$Offline
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location $root
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.VersionPrefix
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Set a three-part VersionPrefix in Directory.Build.props.' }
if (Test-Path .tools\dotnet\dotnet.exe) {
    $env:DOTNET_ROOT="$root\.tools\dotnet"
    $env:PATH="$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME="$root\.tools"
    $env:NUGET_PACKAGES="$root\.tools\packages"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
if (!$Compiler) {
    $Compiler=@("$root\.tools\inno\iscc.exe","$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$SignTool) {
    $SignTool=Get-Item "$root\.tools\sdk-tools\bin\*\x64\signtool.exe",
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Compiler -or !$SignTool) { throw 'Provide Inno Setup 7 ISCC.exe and Windows SDK signtool.exe via -Compiler and -SignTool.' }
$stage="$root\artifacts\installer\$([guid]::NewGuid())"
$payload="$stage\app"
$bridge="$stage\host"
$base="UltraFocus-Setup-$version"
if ($TestSign) { $base+='-test' }
$output="$root\artifacts\$base.exe"
$repository='MingyangWang-Tom/UltraFocus'
if ($PublishTest -and !$TestSign) { throw 'Only a test-signed build can be published as a test prerelease.' }
if ($Publish -or $PublishTest) {
    if ($Offline -or (git status --porcelain) -or $LASTEXITCODE) { throw 'Publish from a clean, online checkout.' }
    $commit=git rev-parse HEAD
    if ($LASTEXITCODE -or !$commit) { throw 'Missing commit.' }
    Get-Command gh -ErrorAction Stop | Out-Null
}
function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE) { throw "$Program failed ($LASTEXITCODE)" }
}

$common=@('-r','win-x64','--self-contained','true','-c','Release','-p:DebugType=None','-p:DebugSymbols=false')
if ($TestSign) { $common+='-p:VersionSuffix=localtest' }
if ($Offline) { $common+='--no-restore' }
Invoke-Checked dotnet (@('publish','Desktop','-o',$payload)+$common)
Invoke-Checked dotnet (@('publish','Bridge','-o',$bridge,'-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true')+$common)
Copy-Item -LiteralPath Extension -Destination $payload -Recurse
Copy-Item -LiteralPath README.md,LICENSE -Destination $payload
New-Item -ItemType Directory -Path "$payload\Installer" | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\README.md" -Destination "$payload\Installer"
@{
    name='app.ultrafocus.bridge'; description='UltraFocus browser connection'; type='stdio'
    path="UltraFocus.Bridge-$version.exe"
    allowed_origins=@('chrome-extension://fllmiampadidjenemcakbbldjbnkkllk/')
} | ConvertTo-Json | ForEach-Object { [IO.File]::WriteAllText("$payload\bridge.json",$_) }
foreach ($file in 'coreclr.dll','hostfxr.dll','PresentationFramework.dll','UltraFocus.exe','Extension\manifest.json') {
    if (!(Test-Path -LiteralPath "$payload\$file")) { throw "Missing self-contained file $file" }
}

function Assert-Signature([string]$Path) {
    $sig=Get-AuthenticodeSignature -LiteralPath $Path
    if ($sig.SignerCertificate.Thumbprint -ne $Thumbprint) { throw "Unexpected signer for $Path" }
    if (!$TestSign) {
        if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate) { throw "Untrusted or untimestamped release file $Path" }
        Invoke-Checked $SignTool @('verify','/q','/pa','/all',$Path)
    } elseif ($sig.Status -notin 'NotTrusted','UnknownError') { throw "Unexpected test signature status $($sig.Status) on $Path" }
}

try {
    $defines=@("-DVersion=$version","-DPayload=$payload","-DBridge=$bridge")
    if ($TestSign) {
        $defines+='-DTestBuild'
        $key=[Security.Cryptography.RSACng]::new(2048)
        $request=[Security.Cryptography.X509Certificates.CertificateRequest]::new(
            'CN=UltraFocus Local Test Only',$key,[Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $oids=[Security.Cryptography.OidCollection]::new()
        [void]$oids.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.3'))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($oids,$true))
        $now=[DateTimeOffset]::UtcNow
        $cert=$request.CreateSelfSigned($now.AddMinutes(-5),$now.AddDays(14))
        $Thumbprint=$cert.Thumbprint
        $temp=Join-Path ([IO.Path]::GetTempPath()) "UltraFocus-$([guid]::NewGuid()).pfx"
        [IO.File]::WriteAllBytes($temp,$cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx))
        $signArgs=@('sign','/q','/fd','SHA256','/f',$temp)
        $innoSign='sign /q /fd SHA256 /f $q'+$temp+'$q'
    } else {
        $timestamp='http://timestamp.digicert.com'
        $signArgs=@('sign','/q','/fd','SHA256','/sha1',$Thumbprint,'/tr',$timestamp,'/td','SHA256')
        $innoSign=$signArgs -join ' '
    }
    foreach ($path in "$payload\UltraFocus.exe","$payload\UltraFocus.dll","$payload\Core.dll","$bridge\UltraFocus.Bridge.exe") {
        Invoke-Checked $SignTool ($signArgs+@($path))
        Assert-Signature $path
    }
    $innoSign='-Sultrafocus=$q'+$SignTool+'$q '+$innoSign+' $f'
    $options=@('-Q','-NI',$innoSign)+$defines
    Invoke-Checked $Compiler ($options+@("-O$root\artifacts","-F$base","$PSScriptRoot\UltraFocus.iss"))
    Assert-Signature $output
    if ($Smoke -or $PublishTest) {
        $isolated="$stage\isolated"
        Invoke-Checked $Compiler ($options+@('-NC',"-DSmokeRoot=$isolated","-O$stage","-FSmoke","$PSScriptRoot\UltraFocus.iss"))
        & "$root\Checks\Installer.ps1" -Stage $stage -Version $version -Thumbprint $Thumbprint
    }
} finally {
    if ($TestSign) {
        if ($temp -and [IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
        if ($cert) { $cert.Dispose() }
        if ($key) { $key.Dispose() }
    }
}
$hash=(Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$output.sha256" -Value "$hash  $base.exe" -Encoding Ascii
Write-Output "Built $output ($hash)"
if ($TestSign) {
    $notes="$root\artifacts\$base.md"
    $body=@"
**Testing channel for Windows 11 x64.** This installer uses a temporary test certificate. Windows cannot verify the publisher. Keep Windows security features on. If you are unsure, wait for a trusted stable build.

Download **$base.exe** only from this repository. Before opening the installer, [check the download](https://github.com/$repository/blob/v$version-test/README.md#check-the-download). Its SHA-256 should match this value.

    $hash

Run the installer as your normal user. Finish any focus session and choose Quit from the tray before upgrading. Your profiles, schedules and preferences are kept. Test builds announce updates between sessions. You download and install each update manually.
"@
    [IO.File]::WriteAllText($notes,$body)
    if ($PublishTest) {
        Invoke-Checked gh @('release','create',"v$version-test",$output,"$output.sha256",'--repo',$repository,
            '--target',$commit,'--title',"UltraFocus $version - Testing",'--notes-file',$notes,'--generate-notes',
            '--prerelease','--latest=false')
    }
}
if ($Publish) {
    Invoke-Checked gh @('release','create',"v$version",$output,"$output.sha256",'--repo',$repository,
        '--target',$commit,'--title',"UltraFocus $version",'--generate-notes','--latest')
}
