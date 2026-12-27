[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Verify','Apply','Restore','Watch','Inspect','Library')][string]$Action)
$ErrorActionPreference = 'Stop'
$directory = Join-Path $env:ProgramData 'UltraFocus'
$lease = Join-Path $directory 'lease.json'
$backup = Join-Path $directory 'baseline.xml'
$verified = Join-Path $directory 'verified.sid'
$policyPath = Join-Path $directory 'temporary.xml'
$ownerFile = Join-Path $PSScriptRoot 'owner.sid'

function Read-Policy([switch]$Effective) {
    if ($Effective) { return [xml](Get-AppLockerPolicy -Effective -Xml) }
    return [xml](Get-AppLockerPolicy -Local -Xml)
}

function Assert-CleanPolicy {
    if (-not (Get-Command Get-AppLockerPolicy -ErrorAction SilentlyContinue)) {
        throw 'The AppLocker management commands are unavailable.'
    }
    if ((Get-Service AppIDSvc).Status -ne 'Running') { throw 'Application Identity is not running.' }
    $computer = Get-CimInstance Win32_ComputerSystem
    if ($computer.PartOfDomain -or (Test-Path 'HKLM:\SOFTWARE\Microsoft\Provisioning\OMADM\Accounts\*')) {
        throw 'Managed computers are unsupported.'
    }
    foreach ($document in @((Read-Policy),(Read-Policy -Effective))) {
        if ($document.SelectNodes('//RuleCollection/*').Count -or
            $document.SelectNodes('//RuleCollection[@EnforcementMode!="NotConfigured"]').Count) {
            throw 'An existing application policy was found. No changes were made.'
        }
    }
}

function Restore-UltraFocus {
    if (-not (Test-Path -LiteralPath $lease)) { return }
    $current = Read-Policy
    $original = [xml](Get-Content -LiteralPath $backup -Raw)
    $temporary = [xml](Get-Content -LiteralPath $policyPath -Raw)
    $ids = @($temporary.SelectNodes('//RuleCollection/*[@Id]') | ForEach-Object { $_.Id })
    $changed = $false
    foreach ($collection in @($current.SelectNodes('//RuleCollection'))) {
        $owned = @($collection.SelectNodes('*[@Id]') | Where-Object { $_.Id -in $ids })
        if ($owned.Count -eq 0) { continue }
        foreach ($rule in $owned) { [void]$collection.RemoveChild($rule) }
        $changed = $true
        if (-not $collection.HasChildNodes) {
            $type = $collection.Type
            $old = $original.SelectSingleNode("//RuleCollection[@Type='$type']")
            if ($old) { [void]$collection.ParentNode.ReplaceChild($current.ImportNode($old,$true),$collection) }
            else { [void]$collection.ParentNode.RemoveChild($collection) }
        }
    }
    if ($changed) {
        $restore = Join-Path $directory 'restore.xml'
        $current.Save($restore)
        Set-AppLockerPolicy -XmlPolicy $restore
        if ((Read-Policy).SelectNodes('//RuleCollection/*[@Id]') | Where-Object { $_.Id -in $ids }) {
            throw 'Rollback has not completed. The watchdog will retry.'
        }
    }
    Remove-Item -LiteralPath $lease
}

function Add-Rule($xml, $type, $kind, $account, $decision, $condition) {
    $collection = $xml.SelectSingleNode("//RuleCollection[@Type='$type']")
    $node = $xml.CreateElement($kind)
    $node.SetAttribute('Id',[Guid]::NewGuid().ToString())
    $node.SetAttribute('Name',"UltraFocus $decision $type")
    $node.SetAttribute('Description','Temporary focus session')
    $node.SetAttribute('UserOrGroupSid',$account)
    $node.SetAttribute('Action',$decision)
    $node.InnerXml = "<Conditions>$condition</Conditions>"
    [void]$collection.AppendChild($node)
    return $node
}

function Build-Policy($account, $apps, [bool]$diagnostic) {
    $xml = [xml]'<AppLockerPolicy Version="1"><RuleCollection Type="Exe" EnforcementMode="Enabled"/><RuleCollection Type="Appx" EnforcementMode="Enabled"/></AppLockerPolicy>'
    $anyPath = '<FilePathCondition Path="*"/>'
    $anyPackage = '<FilePublisherCondition PublisherName="*" ProductName="*" BinaryName="*"><BinaryVersionRange LowSection="0.0.0.0" HighSection="*"/></FilePublisherCondition>'
    # Explicit defaults keep unrelated accounts outside the per-user deny rules.
    [void](Add-Rule $xml Exe FilePathRule 'S-1-1-0' Allow $anyPath)
    [void](Add-Rule $xml Appx FilePublisherRule 'S-1-1-0' Allow $anyPackage)
    $exe = Add-Rule $xml Exe FilePathRule $account Deny $anyPath
    if ($diagnostic) {
        $exe.Conditions.FilePathCondition.SetAttribute('Path',[string](Join-Path $PSScriptRoot 'Probe.exe'))
        return $xml
    }
    $exceptions = $xml.CreateElement('Exceptions')
    $paths = @("$PSScriptRoot\UltraFocus.exe","$PSScriptRoot\UltraFocus.Bridge.exe",
        "$env:windir\explorer.exe","$env:windir\SystemApps\*","$env:windir\ImmersiveControlPanel\SystemSettings.exe")
    foreach ($name in 'userinit','sihost','taskhostw','ctfmon','conhost','RuntimeBroker','dllhost',
        'ApplicationFrameHost','smartscreen','dwm','fontdrvhost','taskmgr','consent','LogonUI','LockApp',
        'Windows.WARP.JITService','SecurityHealthSystray','Narrator','Magnify','osk','utilman',
        'winlogon','rdpclip','CredentialUIBroker','WerFault','backgroundTaskHost','ShellHost') {
        $paths += "$env:windir\System32\$name.exe"
    }
    foreach ($app in $apps) {
        if ($app.packaged) { continue }
        $path = [string]$app.identity
        if ($path -notmatch '^[A-Za-z]:\\[^*?%]+\.exe$') { throw 'Choose an explicit local application path.' }
        $paths += [IO.Path]::GetFullPath($path)
    }
    foreach ($path in $paths) {
        $item = $xml.CreateElement('FilePathCondition')
        $item.SetAttribute('Path',$path)
        [void]$exceptions.AppendChild($item)
    }
    [void]$exe.AppendChild($exceptions)
    $appx = Add-Rule $xml Appx FilePublisherRule $account Deny $anyPackage
    $packages = $xml.CreateElement('Exceptions')
    $selected = @($apps | Where-Object { $_.packaged } | ForEach-Object { $_.identity })
    foreach ($package in Get-AppxPackage -User $account) {
        if ($package.IsFramework -or $package.InstallLocation -like "$env:windir\SystemApps\*" -or
            $package.PackageFamilyName -in $selected) {
            $condition = $appx.Conditions.FilePublisherCondition.CloneNode($true)
            $condition.SetAttribute('PublisherName',$package.Publisher)
            $condition.SetAttribute('ProductName',$package.Name)
            [void]$packages.AppendChild($condition)
        }
    }
    if (-not $packages.HasChildNodes) { throw 'Required Windows packages were not found.' }
    [void]$appx.AppendChild($packages)
    return $xml
}

function Test-Probe {
    $probe = New-Object System.Diagnostics.ProcessStartInfo
    $probe.FileName = Join-Path $PSScriptRoot 'Probe.exe'
    $probe.UseShellExecute = $false
    $probe.RedirectStandardInput = $true
    $probe.CreateNoWindow = $true
    try {
        $process = [Diagnostics.Process]::Start($probe)
        $process.StandardInput.Close()
        if (-not $process.WaitForExit(4000) -or $process.ExitCode -ne 0) { throw 'Probe did not run normally.' }
        return $false
    } catch {
        $cause = $_.Exception.GetBaseException()
        if ($cause -is [ComponentModel.Win32Exception] -and $cause.NativeErrorCode -eq 1260) { return $true }
        throw
    }
}

if ($Action -eq 'Library') { return }
if ($Action -eq 'Inspect') {
    Assert-CleanPolicy
    Write-Output 'Compatibility check passed. No policy was changed. Launch prevention still requires service installation and verification.'
    return
}
if ($Action -in 'Watch','Restore' -and -not (Test-Path -LiteralPath $lease)) { return }
$lock = [IO.File]::Open((Join-Path $directory 'policy.lock'),'OpenOrCreate','ReadWrite','None')
try {
    if ($Action -eq 'Watch') {
        $deadline = [DateTimeOffset]::Parse((Get-Content -LiteralPath $lease -Raw | ConvertFrom-Json).deadline)
        if ($deadline -gt [DateTimeOffset]::UtcNow -and
            (Get-Item -LiteralPath $lease).LastWriteTimeUtc -gt [datetime]::UtcNow.AddSeconds(-75)) { return }
    }
    Restore-UltraFocus
    if ($Action -in 'Restore','Watch') { return }
    Assert-CleanPolicy
    $account = (Get-Content -LiteralPath $ownerFile -Raw).Trim()
    $diagnostic = $Action -eq 'Verify'
    if ($diagnostic) {
        if ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value -ne $account) { throw 'Run as the participating account.' }
        if (Test-Probe) { throw 'Probe was blocked before verification.' }
        $end = [DateTimeOffset]::UtcNow.AddMinutes(1)
        $apps = @()
    } else {
        $request = Get-Content (Join-Path $directory 'requested.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        $end = [DateTimeOffset]::Parse($request.end)
        $apps = $request.apps
        if ($end -le [DateTimeOffset]::UtcNow -or $end -gt [DateTimeOffset]::UtcNow.AddHours(12)) { throw 'Invalid session deadline.' }
    }
    $xml = Build-Policy $account $apps $diagnostic
    $xml.Save($policyPath)
    (Read-Policy).Save($backup)
    $identity = ([Security.Principal.SecurityIdentifier]$account).Translate([Security.Principal.NTAccount]).Value
    $decision = Test-AppLockerPolicy -XmlPolicy $policyPath -Path (Join-Path $PSScriptRoot 'Probe.exe') -User $identity
    if ($decision.PolicyDecision -ne 'Denied') { throw 'The launch policy did not pass validation.' }
    Assert-CleanPolicy
    @{deadline=$end.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath $lease -Encoding UTF8
    try {
        Set-AppLockerPolicy -XmlPolicy $policyPath
        $effective = Read-Policy -Effective
        foreach ($id in $xml.SelectNodes('//RuleCollection/*[@Id]') | ForEach-Object { $_.Id }) {
            if (-not $effective.SelectSingleNode("//*[@Id='$id']")) { throw 'The policy did not take effect.' }
        }
        if ($diagnostic -and -not (Test-Probe)) { throw 'Windows did not prevent the test launch.' }
    } catch {
        Restore-UltraFocus
        throw
    } finally {
        if ($diagnostic) { Restore-UltraFocus }
    }
    if ($diagnostic) {
        if (Test-Probe) { throw 'The verification policy was not released.' }
        Set-Content -LiteralPath $verified -Value $account -Encoding Ascii
        Write-Output 'Verification passed. The test rule was removed. You can now select Use launch prevention in UltraFocus Settings.'
    }
} finally { $lock.Dispose() }
