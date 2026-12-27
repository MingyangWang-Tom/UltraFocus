# <img src="Extension/icon-48.png" width="36" height="36" alt=""> UltraFocus

UltraFocus is a Windows 11 focus timer that limits which apps and websites you can use during a session.

**[Download for Windows 11 x64](https://github.com/MingyangWang-Tom/UltraFocus/releases)** · [Setup](#setup) · [Uninstall](#uninstall) · [Development](#development)

**UltraFocus is self-signed.** Windows may show an unknown publisher warning. Only run a download you trust. Keep Windows security features on and never add the test certificate to Trusted Roots.

## Features

- App and website allowlists for different activities
- A 10-second pause before allowing a blocked site for the current round
- One-time and weekly schedules, Pomodoro rounds and breaks
- A floating countdown, session history and a typing challenge to end early

## Installation

In [GitHub Releases](https://github.com/MingyangWang-Tom/UltraFocus/releases), open **Assets** and download the `-test.exe` installer and its matching `.exe.sha256` file.

### Check the download

Open PowerShell in your download folder and run this command with your installer's filename.

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath '.\UltraFocus-Setup-1.0.1-test.exe').Hash
```

Compare the hash with the one in the release notes or checksum file. **If they differ, stop.** A matching hash confirms you have the published file. It cannot verify the publisher or guarantee safety.

Run the installer as your normal Windows user. It includes .NET and offers optional startup at sign-in. No administrator access is required.

## Setup

1. Open **UltraFocus** from Start. Under **Settings → App protection**, select **Use window blocking**. Apps outside your allowlist can open briefly before UltraFocus minimizes them.
2. For website blocking, open `chrome://extensions` or `edge://extensions` in each browser profile. Enable **Developer mode**, choose **Load unpacked** and select the **Extension** folder shown in UltraFocus Settings. Confirm the connection there.
3. In **Profiles**, add the apps and sites you need, including your browser. Save, then choose the profile and timing on **Focus**. Try a one-minute session first.

Keep UltraFocus running in the system tray for scheduled sessions. Profiles and history stay on your PC. The extension needs access to websites to filter them. UltraFocus doesn't log browsing history.

**Updates are manual.** From 1.0.1-test onward, UltraFocus checks GitHub daily between sessions. Use **Settings → Updates** to check manually or disable checks. To upgrade, download and verify the installer from **View release**, quit UltraFocus from the tray and run the installer. Your data is preserved.

## Uninstall

1. Finish your session and choose **Quit** from the UltraFocus tray menu.
2. Remove the extension from each browser profile and close Chrome and Edge.
3. Open **Windows Settings → Apps → Installed apps → UltraFocus → Uninstall**.

Your data remains in `%LOCALAPPDATA%\UltraFocus`. For ZIP or service installs, see the [uninstall instructions](https://github.com/MingyangWang-Tom/UltraFocus/blob/main/Installer/README.md#uninstall-a-zip-or-service-installation) online or in the extracted ZIP's `Installer\README.md`.

## Development

Use Windows x64, the .NET 10 SDK, Windows PowerShell 5.1 and Node.js 22 or later. Quit any installed copy, then run these commands from the repository root.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
dotnet run --project Desktop
```

The build runs the tests and creates `artifacts\UltraFocus-win-x64.zip`. Running from source skips browser registration. See the [installer and release guide](Installer/README.md) for self-signed builds and [experimental service setup and recovery](https://github.com/MingyangWang-Tom/UltraFocus/blob/main/Installer/README.md#experimental-service-setup-and-recovery).
