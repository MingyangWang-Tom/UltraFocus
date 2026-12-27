[CmdletBinding()]
param([switch]$Service, [switch]$CheckOnly)
$ErrorActionPreference='Stop'
$owner = [Security.Principal.WindowsIdentity]::GetCurrent()
$admin = ([Security.Principal.WindowsPrincipal]$owner).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$directory = Join-Path $env:LOCALAPPDATA 'Programs\UltraFocus'
$data = Join-Path $env:ProgramData 'UltraFocus'
if ($Service) { $directory = Join-Path $env:ProgramFiles 'UltraFocus' }
$hostName = 'app.ultrafocus.bridge'
foreach ($name in 'UltraFocus.exe','UltraFocus.Engine.exe','UltraFocus.Bridge.exe','Core.dll','Extension\manifest.json','Policy.ps1','Uninstall.ps1','runtimes\win\lib\net10.0\System.ServiceProcess.ServiceController.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $name))) { throw "Missing $name. Extract the entire zip first." }
}
if (-not (Test-Path "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\10.*")) {
    throw 'Install Microsoft .NET 10 Desktop Runtime (Windows x64) before installing UltraFocus.'
}
if ($CheckOnly) { Write-Output 'PASS installer payload and desktop runtime.'; return }
if ($Service -and -not $admin) { throw 'Service setup requires an elevated Windows PowerShell window for the same account.' }
if (-not $Service -and $admin) { throw 'Use a regular Windows window for per-user setup.' }
if ((Get-Process UltraFocus -ErrorAction SilentlyContinue) -or (Get-Service UltraFocus -ErrorAction SilentlyContinue)) {
    throw 'Quit UltraFocus from its tray menu. Uninstall the previous service before reinstalling.'
}
if (Test-Path -LiteralPath $directory) { throw "Installation folder already exists: $directory. Uninstall first." }
if ($Service -and (Test-Path -LiteralPath $data)) {
    $existing = Get-Item -LiteralPath $data
    if (($existing.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-Acl -LiteralPath $data).GetOwner([Security.Principal.SecurityIdentifier]).Value -notin 'S-1-5-18','S-1-5-32-544') {
        throw 'Existing service data directory is untrusted. Resolve the conflict before installing.'
    }
    if ((Get-Content -LiteralPath "$data\owner.sid" -Raw).Trim() -ne $owner.User.Value) { throw 'Existing data belongs to another account.' }
}
if ($Service -and (Get-ScheduledTask -TaskName 'UltraFocus Recovery' -ErrorAction SilentlyContinue)) {
    throw 'A recovery task with that name already exists.'
}
New-Item -ItemType Directory -Path $directory | Out-Null
foreach ($file in Get-ChildItem -LiteralPath $PSScriptRoot -File) {
    if ($file.Extension -in '.dll','.exe','.json','.ps1','.md' -or $file.Name -eq 'LICENSE') {
        Copy-Item -LiteralPath $file.FullName -Destination $directory
    }
}
Copy-Item -LiteralPath "$PSScriptRoot\Extension" -Destination $directory -Recurse
Copy-Item -LiteralPath "$PSScriptRoot\runtimes" -Destination $directory -Recurse
if ($Service) {
    if (-not (Test-Path -LiteralPath $data)) {
        $security = New-Object Security.AccessControl.DirectorySecurity
        $security.SetSecurityDescriptorSddlForm('O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)')
        [void][IO.Directory]::CreateDirectory($data,$security)
    }
    Set-Content -LiteralPath "$data\owner.sid" -Value $owner.User.Value -Encoding Ascii
    Set-Content -LiteralPath "$directory\owner.sid" -Value $owner.User.Value -Encoding Ascii
    Copy-Item -LiteralPath "$directory\UltraFocus.Bridge.exe" -Destination "$directory\Probe.exe"
    $powershell = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
    $watch = New-ScheduledTaskAction -Execute $powershell -Argument ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + $directory + '\Policy.ps1" -Action Watch')
    $repeat = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 1)
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 2)
    Register-ScheduledTask -TaskName 'UltraFocus Recovery' -Action $watch -Trigger @($repeat,(New-ScheduledTaskTrigger -AtStartup)) -Settings $settings -User 'SYSTEM' -RunLevel Highest | Out-Null
    New-Service -Name 'UltraFocus' -DisplayName 'UltraFocus session service' -BinaryPathName ('"'+$directory+'\UltraFocus.Engine.exe"') -StartupType Automatic | Out-Null
    Start-Service UltraFocus
}
$manifest = Join-Path $directory 'bridge.json'
@{
    name=$hostName; description='UltraFocus browser connection'; path="$directory\UltraFocus.Bridge.exe"
    type='stdio'; allowed_origins=@('chrome-extension://fllmiampadidjenemcakbbldjbnkkllk/')
} | ConvertTo-Json | ForEach-Object { [IO.File]::WriteAllText($manifest,$_) }
foreach ($browser in 'Google\Chrome','Microsoft\Edge') {
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("Software\$browser\NativeMessagingHosts\$hostName")
    $key.SetValue('',$manifest)
    $key.Close()
}
$run = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Microsoft\Windows\CurrentVersion\Run')
$run.SetValue('UltraFocus','"'+$directory+'\UltraFocus.exe" --tray')
$run.Close()
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'UltraFocus.lnk'))
$link.TargetPath = "$directory\UltraFocus.exe"
$link.IconLocation = "$directory\UltraFocus.exe,0"
$link.WorkingDirectory = $directory
$link.Save()
Write-Output "UltraFocus installed. Open UltraFocus from Start. Load the extension from $directory\Extension"
if (-not $Service) { Start-Process -FilePath "$directory\UltraFocus.exe" }
