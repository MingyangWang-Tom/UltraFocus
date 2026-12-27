# Building and releasing UltraFocus for Windows

Run the commands from the repository root in Windows PowerShell 5.1. Use the .NET 10 SDK, Node.js 22 or newer, [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads) and the Windows SDK [SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool). If detection fails, pass full paths with `-Compiler` and `-SignTool` or set `ISCC_PATH` and `SIGNTOOL_PATH`. The build targets Windows 11 x64. The private runtime ships with the installer, so rebuild with a patched SDK when .NET ships security updates.

UltraFocus uses self-signed installers. The `-test` suffix identifies the builds that receive prerelease notifications and require manual installation.

## Local test build

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -TestSign -Smoke
```

The first command runs the test suite and creates the developer ZIP. The second creates `artifacts\UltraFocus-Setup-1.0.1-test.exe`, a matching `.exe.sha256` file and a `.md` file with release notes. Neither command publishes anything. After the initial runtime and single-file tool restore, use `-Offline` for subsequent offline builds when those restore outputs are still present.

Test signing uses a temporary self-signed code-signing certificate, exports its temporary key to the current user's temp directory for SignTool, then removes it on exit. It leaves Windows trust stores unchanged. Never add the test certificate to Trusted Roots. Windows cannot verify the publisher. Only share these builds as clearly labeled tests. Each build has a different checksum, so keep the installer, checksum and notes from the same run together.

The optional smoke test compiles a separate installer with a unique folder under `artifacts\installer`. It omits shell integration, uses legacy file fixtures, checks signatures and the browser manifest, reinstalls, renders the WPF app and uninstalls. It verifies that an unrelated file survives. This does not replace testing normal Windows registration on a clean VM.

## Publish a testing prerelease

Starting with 1.0.1-test, the app checks the [100 most recent GitHub releases](https://docs.github.com/en/rest/releases/releases#list-releases) between sessions. It offers the highest compatible version and prefers stable over testing for the same version. Test installations always require manual installation, including the switch to stable. Users on 1.0.0-test need one manual upgrade to get prerelease notifications.

For every new testing release, increment `VersionPrefix` in `Directory.Build.props`, commit and push the changes, then run the tests above. Use a new version each time. Replacing an existing installer won't notify people who already have that version.

To publish a local build on GitHub, create a release on the pushed commit with the matching tag (for example, `v1.0.1-test`). Mark it **Pre-release**, leave **Latest** off, paste the generated Markdown notes, and attach both `UltraFocus-Setup-1.0.1-test.exe` and its `.exe.sha256` file. Keep the filenames exactly as generated. The app checks the tag, asset URL and GitHub's SHA-256 digest.

Alternatively, use an authenticated [GitHub CLI](https://cli.github.com/manual/gh_release_create) with release permissions from a clean checkout of the pushed commit. This command rebuilds the installer, runs the isolated smoke test and **publishes a public prerelease** with its checksum and test-signing warning. It requires an online build. The testing and stable publishing switches are mutually exclusive.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -TestSign -PublishTest
```

On a previous test build, open **Settings → Updates → Check for updates**. Check that **View release** opens the matching tag and **Remind me later** hides that version for 24 hours. A stable installation should ignore the prerelease.

<details>
<summary>Optional signing and publishing for maintainers with a trusted certificate</summary>

### Stable release signing

1. Update `VersionPrefix` in `Directory.Build.props` to the next three-part version and update the extension version if its files changed. Commit and push the release commit. Run the tests above.
2. Make a publicly trusted code-signing certificate available in the signing user's **Personal** store with its private key accessible through the issuer's provider. Keep signing keys outside the repo. List candidate certificates with `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject,Thumbprint,NotAfter`.
3. Set `$env:ULTRAFOCUS_SIGNER` to the certificate thumbprint. This identifies the signing certificate. File and timestamp digests use SHA-256.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -Thumbprint $env:ULTRAFOCUS_SIGNER
```

The build signs the app, project assemblies and browser bridge. [Inno Setup signs setup and uninstall](https://jrsoftware.org/ishelp/topic_setup_signtool.htm) with the same certificate. The production path requires a trusted, timestamped signature and successful SignTool verification. Test the resulting installer on a clean Windows 11 VM with no shared .NET runtime. Check startup on and off, shortcuts, Chrome and Edge connectivity, upgrade of a previous installation and uninstall via Installed apps. Confirm a running session prevents setup.

### Publish and test stable updates

Use an authenticated GitHub CLI with release permissions on `MingyangWang-Tom/UltraFocus`. From a clean checkout of the pushed commit, the following command builds, signs and **publishes a public stable release**. It cannot be combined with test signing.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -Thumbprint $env:ULTRAFOCUS_SIGNER -Publish
```

The stable updater reads the [latest release endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release). For tag `v1.2.3` it expects the exact asset `UltraFocus-Setup-1.2.3.exe` and GitHub's SHA-256 digest. It ignores previews and older versions. The separate checksum file is for manual verification. Check that **Settings → Updates** on the previous trusted build finds the release, defers during focus and breaks, then hands off to Setup after confirmation. A changed signing certificate requires a manual upgrade.

</details>

## Development notes

The app icon is drawn in `Design/UltraFocus.xaml`. After changing the artwork, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Design\Export-Icon.ps1` to regenerate the Windows ICO and extension PNGs. The generated icons are checked in.

Regenerate the wizard illustration after icon changes with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Design\Export-Installer.ps1`.

## Manual release checks

- Check the Start menu, taskbar, tray and browser extension icons at different display scales. Switch profiles, select different timings and relaunch to verify that both choices persist.
- Duplicate a profile and edit its allowlist. Confirm the original stays intact. Test installed app search and the opt-in website icon prompt.
- Move and resize a weekly session, cancel once, then save. Verify overnight blocks, both clock formats and Agenda. Check completion while minimized, repeat a session and disable summaries.
- Verify installation, tray launch, a one-minute session, app minimization, normal expiry and early exit. Confirm paste and drag-and-drop do not fill the challenge. Test sleep, restart and conflicting schedules.
- In both browsers test existing tabs, redirects, private permissions, disconnect and reconnect, exact hosts and subdomains. Confirm a timed pass ends with its session.
- On an isolated compatible VM, test the optional launch diagnostic and confirm a disallowed executable and Store app cannot launch. Verify shell and recovery access, an unrelated user, automatic expiry, process failure, stale lease recovery and uninstall. Keep unverified policy deployments out of production.

## Developer ZIP

The ZIP requires the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Extract the archive, run `Install.cmd` as your normal user and follow the [setup instructions](../README.md#setup). ZIP and service installations use manual updates.

## Uninstall a ZIP or service installation

End the session, choose **Quit** from the tray and remove the extension from each browser. Close Chrome and Edge. UltraFocus keeps your local profile data.

For a ZIP installation, run only the command for your installation from outside the install folder.

**Per-user ZIP installation** — open Windows PowerShell as your normal user.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\UltraFocus\Uninstall.ps1"
```

**Service installation** — open Windows PowerShell as administrator using the account that installed the service.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Uninstall.ps1"
```

## Experimental service setup and recovery

**For everyday use, choose Settings → App protection → Use window blocking.** Keep UltraFocus running in the tray. You can skip the administrator instructions below.

| During a focus round | Window blocking | Launch prevention (experimental) |
| --- | --- | --- |
| You open an app outside the allowlist | The app can start and appear briefly. UltraFocus minimizes its window. | Windows AppLocker blocks new launches of covered executables and packaged apps. |
| The app is already open | UltraFocus minimizes its window. | UltraFocus also minimizes its window. |
| What you need | The regular install and the tray app | A separate service installation, administrator verification and the tray app |

Neither mode closes existing documents. Both release restrictions during breaks. **Website filtering uses the Chrome or Edge extension in either mode.** Changing app protection won't connect a browser.

A **Windows service** runs the scheduler in the background. **AppLocker** is the Windows feature that can stop an app from starting. Installing the service alone leaves launch prevention off. If you previously selected launch prevention and the policy fails, check the warning in Settings and choose window blocking to continue. UltraFocus won't silently switch modes.

### Before you begin

Use a disposable, unmanaged Windows 11 virtual machine with a second administrator account you can sign into for recovery. Test recovery there before considering personal use. UltraFocus has not verified live enforcement on Windows Home. Skip this setup on a work or school device or a PC that already uses AppLocker.

Launch prevention exempts essential Windows and recovery components. Some allowed apps also need their launcher or helper executables on the allowlist. UltraFocus is a focus aid and cannot prevent deliberate bypasses.

### 1. Check compatibility without changing Windows

Open **64-bit Windows PowerShell as administrator** in the extracted ZIP folder containing `Install.cmd`. Use the same Windows account that will run UltraFocus. You can do this check before uninstalling anything.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Policy.ps1 -Action Inspect
```

**Stop if you see an error.** Use window blocking instead. The check looks for AppLocker support, the [Application Identity service](https://learn.microsoft.com/en-us/windows/device-security/applocker/applocker-processes-and-interactions), device management and existing policies. UltraFocus does not start Application Identity or clear existing policies to make the check pass.

### 2. Install the service on the test VM

If the regular version is installed on the VM, [uninstall it](../README.md#uninstall) first. The two installations store profiles, schedules and history separately. Switching installations does not transfer that data.

Run this from the same extracted folder in elevated Windows PowerShell.

```powershell
.\Install.cmd -Service
```

This installs UltraFocus in `%ProgramFiles%\UltraFocus`, starts the scheduler service, registers a recovery task and enables tray startup at sign-in. Load the browser extension from the new install folder. You can still use window blocking with this installation.

### 3. Test a real block and its removal

**This step changes Windows policy temporarily.** Only run it while idle, with no session active or about to start. Use the same elevated account as in step 2.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Policy.ps1" -Action Verify
```

The test runs the bundled `Probe.exe`, blocks that test program for the installing account, removes the rule and checks that the program runs again. If verification fails, stop here. If restrictions remain, follow the recovery steps below.

### 4. Choose the protection mode

Open UltraFocus from Start as a normal user. Select **Settings → App protection → Use launch prevention** only after verification succeeds. If the option is unavailable, use window blocking. The service applies the full allowlist only during focus rounds. To switch back between sessions, select **Use window blocking**.

### Recovery if apps stay blocked

The service removes temporary rules when a focus round ends. A separate task checks at startup and every minute for expired rules or a service that stopped responding.

If apps stay blocked, sign in to the **second administrator account** and run these commands in elevated Windows PowerShell. Leave the backup and recovery files in place.

```powershell
Stop-Service UltraFocus
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Policy.ps1" -Action Restore
```

Confirm the affected account can open apps again. The service remains stopped. Investigate the failure before restarting it.
