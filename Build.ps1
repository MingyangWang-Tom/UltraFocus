[CmdletBinding()]
param([switch]$Offline)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if (Test-Path '.tools\dotnet\dotnet.exe') {
    $env:DOTNET_ROOT="$PSScriptRoot\.tools\dotnet"
    $env:PATH="$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME="$PSScriptRoot\.tools"
    $env:NUGET_PACKAGES="$PSScriptRoot\.tools\packages"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
function Invoke-DotnetChecked {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet failed: $args" }
}
if (-not $Offline) { Invoke-DotnetChecked restore UltraFocus.slnx }
Invoke-DotnetChecked build UltraFocus.slnx -c Release --no-restore
Invoke-DotnetChecked run --project Checks -c Release --no-build
& node Checks/browser.mjs
if ($LASTEXITCODE) { throw 'Browser checks failed.' }
& node Checks/worker.mjs
if ($LASTEXITCODE) { throw 'Browser worker checks failed.' }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File Checks/Policy.Tests.ps1
if ($LASTEXITCODE) { throw 'Policy checks failed.' }
$destination = Join-Path $PSScriptRoot "artifacts\staging\$([guid]::NewGuid())\UltraFocus"
New-Item -ItemType Directory -Path $destination -Force | Out-Null
foreach ($project in 'Desktop','Engine','Bridge') {
    Invoke-DotnetChecked publish $project -c Release --no-build -o $destination
}
Copy-Item -LiteralPath 'Extension' -Destination $destination -Recurse
Copy-Item -Path 'Setup\*','LICENSE','README.md' -Destination $destination
New-Item -ItemType Directory -Path "$destination\Installer" | Out-Null
Copy-Item -LiteralPath 'Installer\README.md' -Destination "$destination\Installer"
Invoke-DotnetChecked "$destination\UltraFocus.dll" --render
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$destination\Install.ps1" -CheckOnly
if ($LASTEXITCODE) { throw 'Installer validation failed.' }
Compress-Archive -LiteralPath $destination -DestinationPath 'artifacts\UltraFocus-win-x64.zip' -Force
Write-Output "Windows package built in $PSScriptRoot\artifacts\UltraFocus-win-x64.zip"
