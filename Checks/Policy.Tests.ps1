$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\Engine\Policy.ps1') -Action Library
# No system policy reads or writes. Stand in for the Windows package catalog.
function Get-AppxPackage($User) {
    [pscustomobject]@{ IsFramework=$true; Name='System'; Publisher='CN=Example'; PackageFamilyName='System_123' }
    [pscustomobject]@{ IsFramework=$false; Name='Allowed'; Publisher='CN=Example'; PackageFamilyName='Allowed_123' }
    [pscustomobject]@{ IsFramework=$false; Name='Other'; Publisher='CN=Example'; PackageFamilyName='Other_123' }
}
$sid = 'S-1-5-21-1-2-3-1001'
$test = Build-Policy $sid @() $true
if ($test.SelectNodes('//*[@Action="Deny"]').Count -ne 1 -or
    $test.SelectSingleNode('//*[@Action="Deny"]/Conditions/FilePathCondition').Path -notlike '*\Probe.exe') {
    throw 'Diagnostic must target only the probe.'
}
$apps = @(@{packaged=$true;identity='Allowed_123'},@{packaged=$false;identity='C:\Test\A&B.exe'})
$doc = Build-Policy $sid $apps $false
if ($doc.SelectNodes("//*[@Action='Deny' and @UserOrGroupSid='$sid']").Count -ne 2) { throw 'Wrong account scope.' }
if ($doc.SelectNodes('//Exceptions/FilePublisherCondition').Count -ne 2) { throw 'Package exceptions mismatch.' }
if ($doc.SelectNodes('//Exceptions/FilePathCondition').Path -notcontains 'C:\Test\A&B.exe') { throw 'Executable exception missing.' }
if ($doc.SelectNodes('//*[@Action="Allow" and @UserOrGroupSid="S-1-1-0"]').Count -ne 2) { throw 'Other accounts restricted.' }
Write-Output 'PASS per-user policy generation, diagnostic scope, packages and path escaping.'
