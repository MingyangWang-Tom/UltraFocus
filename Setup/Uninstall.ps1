[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$perUser = Join-Path $env:LOCALAPPDATA 'Programs\UltraFocus'
$servicePath = Join-Path $env:ProgramFiles 'UltraFocus'
if ($PSScriptRoot -notin $perUser,$servicePath) { throw 'Run this from the UltraFocus installation folder.' }
if (Get-Process UltraFocus -ErrorAction SilentlyContinue) { throw 'End your session and choose Quit from the UltraFocus tray first.' }
if ($PSScriptRoot -eq $servicePath) {
    if (Get-Service UltraFocus -ErrorAction SilentlyContinue) {
        Stop-Service UltraFocus
        & "$PSScriptRoot\Policy.ps1" -Action Restore
        & sc.exe delete UltraFocus
        if ($LASTEXITCODE) { throw 'Service removal failed.' }
    }
    if (Get-ScheduledTask -TaskName 'UltraFocus Recovery' -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName 'UltraFocus Recovery' -Confirm:$false
    }
    $verified = Join-Path $env:ProgramData 'UltraFocus\verified.sid'
    if (Test-Path -LiteralPath $verified) { Remove-Item -LiteralPath $verified }
}
foreach ($browser in 'Google\Chrome','Microsoft\Edge') {
    $key = "HKCU:\Software\$browser\NativeMessagingHosts\app.ultrafocus.bridge"
    if ((Test-Path -LiteralPath $key) -and (Get-Item -LiteralPath $key).GetValue('') -eq "$PSScriptRoot\bridge.json") {
        Remove-Item -LiteralPath $key
    }
}
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ((Get-Item -LiteralPath $run).GetValue('UltraFocus') -eq ('"'+$PSScriptRoot+'\UltraFocus.exe" --tray')) {
    Remove-ItemProperty -LiteralPath $run -Name UltraFocus
}
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'UltraFocus.lnk'
if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link }
$names = @('Install.ps1','Uninstall.ps1','Policy.ps1','owner.sid','bridge.json','Probe.exe','LICENSE','README.md',
    'Core.dll','Microsoft.Data.Sqlite.dll','SQLitePCLRaw.core.dll','SQLitePCLRaw.provider.winsqlite3.dll',
    'System.Diagnostics.EventLog.dll','System.ServiceProcess.ServiceController.dll')
foreach ($component in 'UltraFocus','UltraFocus.Bridge','UltraFocus.Engine') {
    foreach ($suffix in '.dll','.exe','.deps.json','.runtimeconfig.json') { $names += $component + $suffix }
}
foreach ($name in $names) {
    $file = Join-Path $PSScriptRoot $name
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
}
foreach ($dll in 'System.Diagnostics.EventLog.dll','System.Diagnostics.EventLog.Messages.dll','System.ServiceProcess.ServiceController.dll') {
    $file = Join-Path $PSScriptRoot "runtimes\win\lib\net10.0\$dll"
    if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
}
foreach ($name in 'manifest.json','pause.html','pause.js','worker.js','rules.mjs','icon-16.png','icon-32.png','icon-48.png','icon-128.png') {
    $path = Join-Path $PSScriptRoot "Extension\$name"
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
}
foreach ($child in 'runtimes\win\lib\net10.0','runtimes\win\lib','runtimes\win','runtimes','Extension','') {
    $folder = [IO.Path]::Combine($PSScriptRoot,$child)
    if ((Test-Path -LiteralPath $folder) -and -not (Get-ChildItem -Force -LiteralPath $folder)) {
        [IO.Directory]::Delete($folder,$false)
    }
}
Write-Output 'UltraFocus removed. Local profile data was retained. Remove the extension from each browser.'
