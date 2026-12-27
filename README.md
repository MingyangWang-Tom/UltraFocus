# <img src="Extension/icon-48.png" width="36" height="36" alt=""> UltraFocus

A Windows 11 focus timer with app and website allowlists, scheduled sessions and a typing challenge to end a session early.

## Download and safety

**[Get UltraFocus from this project's GitHub Releases](https://github.com/MingyangWang-Tom/UltraFocus/releases)**. Open the release's **Assets** section. If you only see a pre-release, you can wait for a stable version.

| Which build? | What Windows can verify | How updates work |
| --- | --- | --- |
| **Testing** · `UltraFocus-Setup-1.0.1-test.exe` | The temporary test signature cannot verify the publisher. Windows may warn you. | Get notified about test and stable releases. Choose **View release** to download and install manually. |
| **Stable** · filenames end in the version number and `.exe` | Stable builds require a trusted publisher signature. A new download can still trigger [SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation). | Get notified about stable releases only. Choose **Install update** to start a verified upgrade. |

**Keep Windows security features on.** Don't install a test certificate as a trusted root. If you don't recognize the source or Windows blocks the file, stop and ask the maintainer before proceeding.

### Check the download

1. Get the installer and matching `.exe.sha256` file from the **same release**. If a friend sent you an installer, compare it with the checksum on the project's release page or confirm the checksum with the maintainer through a separate trusted channel.
2. Open PowerShell in your download folder. Replace the example filename with the file you downloaded and run [Get-FileHash](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.utility/get-filehash).

   ```powershell
   (Get-FileHash -LiteralPath '.\UltraFocus-Setup-1.0.1-test.exe' -Algorithm SHA256).Hash
   ```

3. Compare all 64 characters with the checksum in the release notes or the `.sha256` file. Letter case doesn't matter. **If they differ, don't run the installer.** A match confirms the file matches the published copy. It can't establish who published it or guarantee safety.

### What access does UltraFocus need?

- **Standard setup** runs as your normal Windows user. It registers a local browser bridge and offers optional startup at sign-in. It doesn't install a Windows service or change AppLocker policies.
- **Local data** includes your profiles, schedules and session history. UltraFocus has no user accounts or analytics. The optional browser extension needs broad access to filter websites. See [website behavior and privacy](#website-behavior-and-privacy).
- **Update checks** contact GitHub daily while the app is running between sessions. You can turn them off in **Settings → Updates**. Test builds never download or run an update on their own.

## Getting started

1. Once you've checked the download, run the installer as your normal Windows user. Setup includes .NET. Your installer determines the update channel.
2. Choose whether to create a desktop shortcut and start in the tray at sign-in. Setup installs in `%LOCALAPPDATA%\Programs\UltraFocus`, adds a Start menu shortcut and registers the browser bridge. Launch UltraFocus from the final page or from Start.
3. Open **Settings → App protection** and choose **Use window blocking**. Keep UltraFocus running in the tray. Apps outside your allowlist can open briefly before UltraFocus minimizes them. See [which app protection to use](#which-app-protection-should-i-use) for details.
4. For each Chrome or Edge profile, visit `chrome://extensions` or `edge://extensions`. Enable Developer mode, click **Load unpacked** and select the installed **Extension** folder shown in Settings. Confirm the connection in Settings. Grant private browsing access separately if needed.
5. In **Profiles**, choose an activity and add allowed apps, including Chrome or Edge if needed. Add website domains. Checking **Include subdomains** also permits hosts beneath that domain. Save the profile.
6. Try one minute first. Use **Schedule** to add one-time sessions or repeat on selected weekdays. The app follows the local timezone. Sleep counts toward a session. Relaunching during a scheduled slot starts the remaining time. Fully missed slots are skipped. Local times skipped by daylight saving are omitted and repeated times use standard time.

Closing the app sends it to the tray. Double-click the tray icon to reopen it. While focusing, **End early** requires typing the displayed passage. Pressing **Continue focusing** returns to the timer. Quit from the tray between sessions. Keep sign-in startup enabled for automatic window guarding. With per-user setup, quitting stops the scheduler until the next launch.

### Updates and upgrades

Finish your focus session and choose **Quit** from the tray before manually running a new installer. Setup can upgrade a regular ZIP installation in place. Close Chrome and Edge during the first upgrade so the old browser bridge can be replaced. Keep the same Windows account. Setup leaves your profiles, schedules, history and preferences in `%LOCALAPPDATA%\UltraFocus`.

**Already using 1.0.0-test?** Install 1.0.1-test or later manually once. The old build only checks for stable releases. Starting with 1.0.1-test, a Windows notification and an in-app badge announce newer test releases and the transition to stable. A Git push alone doesn't trigger an update.

Under **Settings → Updates**, select **Check for updates** at any time between sessions. **Remind me later** hides the badge and pauses reminders for that release for 24 hours. A newer release can still be announced. GitHub receives a request with the app version and your IP address. The request contains no profiles or browsing data.

On the stable channel, **Install update** downloads the installer and checks its version, SHA-256 digest, trusted signature, timestamp and signing certificate against the running app. UltraFocus opens the setup wizard only when idle with no schedule due in the next five minutes. If a session starts during the download, try again after it ends. For a new signing certificate or your first trusted upgrade from a test build, install manually from the project's release page.

**Developer ZIP and service installations** use the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and manual updates. Extract the ZIP and run **Install.cmd** for a per-user developer install. For the separate experimental service, follow the [advanced instructions](#which-app-protection-should-i-use). The standard installer never installs a service or changes AppLocker policies.

### Profiles

Profiles control which apps and websites you can use. **Use profile** opens Focus so you can review the session before starting. **Edit** changes the profile. **Duplicate** opens an independent copy with the same appearance and allowlist. New and duplicated profiles start with Standard focus.

Search for installed or running apps by name, or use **Browse** to select executables. Paste several domains or URLs separated by commas, spaces or new lines and click **Add sites**. Review the list before saving. Website rules apply to entire hosts, even when you enter a URL with a path.

Windows supplies available app icons. Website initials appear by default. Only selecting **Load icon** and confirming contacts that host for its `/favicon.ico` over HTTPS. The request sends no browser cookies and follows no redirects. Icons stay in memory until you quit UltraFocus.

### Starting a session

On **Focus**, select **Profile** to choose your allowlist and **Timing** to set the length, rounds and breaks. Switching profiles restores the last timing you chose for each one. Add an optional intention of up to 120 characters. Select **Review allowlist** to check apps and websites before starting. The large timer shows one focus round. The total and estimated finish include every break.

| Timing | Focus | Breaks |
| --- | --- | --- |
| Quick focus | 15 minutes | None |
| Standard focus | 25 minutes | None |
| Deep work | 50 minutes | None |
| Pomodoro | Four 25-minute rounds | Three 5-minute breaks |
| Deep work × 2 | Two 50-minute rounds | One 10-minute break |
| Custom | Your minutes and round count | Your break length |

Choose **Timing → Custom** and set minutes per round, rounds and break length. **Use timing** remembers those values for this profile. Enter a name and select **Save and use timing** to make the timing available to every profile. Removing a saved timing keeps its duration and rounds as Custom wherever it was selected.

When you upgrade, UltraFocus imports existing presets and profile timings into `%LOCALAPPDATA%\UltraFocus\timings.json`. Matching timings share an entry, and unique profile timings appear under **Saved timings**. The original `presets.json` stays intact. Existing schedules retain their start and end times, rounds and breaks.

During a session the sidebar disappears. The full timer shows your intention, round progress and next transition. Click the protection label to inspect the locked allowlist. **Today** counts elapsed focus from finished sessions, excluding breaks and missed time before joining a schedule. Sessions recorded by older builds only have elapsed totals, which can include breaks.

### Finishing a session

When a session finishes naturally, the summary shows focus time and completed rounds. If UltraFocus is minimized, click the notification or reopen the app to see it. Early exits and sessions immediately followed by another scheduled block skip this screen. Turn it off under **Settings → Preferences**.

**Done** returns to Focus. **Start another session** immediately repeats the same profile and timing without carrying over the previous intention. If a schedule cannot be repeated as whole-minute rounds, **Set up another session** opens Focus with that profile's last selected timing.

### Floating timer

In **Settings → When focus starts**, choose **Minimize to taskbar** (default) or **Show a small timer**. Both manual and scheduled sessions minimize the main window. During focus or a break, select **Small timer** or **Taskbar** at the top of the window to minimize immediately and remember that choice.

- Choose **Minimal** for just the countdown, **Compact** for the phase and round, or **Detailed** for the intention and next transition. The bar tracks the current phase.
- Hover for controls, right-click for options or double-click to open the full window. Choose opacity and always-on-top behavior in Settings or the timer menu.
- Drag to move the timer. It snaps near the edges and remembers its position on that display. Use **Reset position** in Settings to return to the top right of the primary display.

### Schedules, rounds and breaks

In **Week**, click an empty slot to plan a session or click a colored block to edit it. Drag the block to move it or drag its top or bottom edge to resize in 15-minute steps. Press Escape during a drag to cancel. **Agenda** lists sessions by start date and offers **Edit** and **Remove** actions.

Review the proposed times in the side panel. You can enter exact minutes, change the profile, add an intention or adjust rounds, breaks and repeating weekdays. Moving a recurring session to another day changes that weekday in the series. Time changes apply to every selected weekday. **Save changes** checks for conflicts before replacing the schedule. **Cancel** keeps the original.

- **Focus** uses the selected duration for each round. Choose the total number of rounds and the break length. Four 25-minute rounds with three 5-minute breaks take 115 minutes.
- **Schedule** uses local start and end times. Choose **24-hour** (default) or **AM/PM** above the weekly calendar or in **Settings → Preferences**. This also changes time entry, upcoming sessions and notifications. Each session gets its own time range. A **+1 day** marker means it ends after midnight.
- **Scheduled rounds** all finish by the selected end time, including breaks. For example, 9:00–10:55 fits those same four rounds. The preview divides the available focus time evenly, spreading leftover seconds across rounds. The full block can span up to 12 hours.
- **Breaks** temporarily release app and website restrictions. The next round starts automatically with fresh permissions. There is no final break. The early-exit challenge cancels the entire remaining block, including during breaks.
- New calendar entries begin with a single 25-minute round. The schedule editor controls the entire block independently of the Timing card. Sleep and restarts keep the original deadline. An occurrence is skipped if a daylight-saving gap removes the start or end time or leaves less than one minute per focus round.

### Website behavior and privacy

The extension filters top-level HTTP(S) navigation, including existing tabs. A blocked visit offers a ten-second pause before the user may allow that exact host for the rest of the focus round. The extension uses broad website permissions to intercept navigation and shield previously open pages. Most tabs keep their state, but some restricted pages may need to be redirected. The redirect page can include the requested URL in its local fragment. Only hosts are sent to UltraFocus for exceptions.

A browser with no acknowledged connection is minimized during focus. A connection is tracked per browser family. An unconnected profile, guest window, private window or embedded web view can escape filtering. Use the extension everywhere you browse, and keep unsupported browsers off the allowlist. Internal browser pages, DNS, other network traffic and embedded frames are outside coverage.

SQLite stores profiles, schedules, the current session and up to 100 past session summaries under `%LOCALAPPDATA%\UltraFocus` or `%ProgramData%\UltraFocus` for service setup. Manual intentions are stored with the active session. Scheduled intentions remain on the schedule. Neither goes into session history or browser messages. Presets and timer settings are per-user files in `%LOCALAPPDATA%\UltraFocus`. UltraFocus does not log browsing history or early-exit typing. Windows and the browser may keep their own logs.

## Which app protection should I use?

**For everyday use, choose Settings → App protection → Use window blocking.** Keep UltraFocus running in the tray. You can skip the administrator instructions below.

| During a focus round | Window blocking | Launch prevention (experimental) |
| --- | --- | --- |
| You open an app outside the allowlist | The app can start and appear briefly. UltraFocus minimizes its window. | Windows AppLocker blocks new launches of covered executables and packaged apps. |
| The app is already open | UltraFocus minimizes its window. | UltraFocus also minimizes its window. |
| What you need | The regular install and the tray app | A separate service installation, administrator verification and the tray app |

Neither mode closes existing documents. Both release restrictions during breaks. **Website filtering uses the Chrome or Edge extension in either mode.** Changing app protection won't connect a browser.

A **Windows service** runs the scheduler in the background. **AppLocker** is the Windows feature that can stop an app from starting. Installing the service alone leaves launch prevention off. If you previously selected launch prevention and the policy fails, check the warning in Settings and choose window blocking to continue. UltraFocus won't silently switch modes.

<details>
<summary><strong>Advanced setup and recovery for launch prevention</strong> (test VM only)</summary>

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

If the regular version is installed on the VM, [uninstall it](#uninstall) first. The two installations store profiles, schedules and history separately. Switching installations does not transfer that data.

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

</details>

## Uninstall

End the session, choose **Quit** from the tray and remove the extension from each browser. Close Chrome and Edge. UltraFocus keeps your local profile data.

**Standard installer** — open **Windows Settings → Apps → Installed apps → UltraFocus → Uninstall**. No PowerShell is required.

For a ZIP installation, run only the command for your installation from outside the install folder.

**Per-user ZIP installation** — open Windows PowerShell as your normal user.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\UltraFocus\Uninstall.ps1"
```

**Service installation** — open Windows PowerShell as administrator using the account that installed the service.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Uninstall.ps1"
```

## Development

See the [installer build and signing guide](Installer/README.md) for the self-contained setup executable, isolated smoke test and trusted release process.

Use Windows x64, .NET 10 SDK, Windows PowerShell 5.1 and Node.js 22 or newer. From the repo root run the following.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
dotnet run --project Desktop
```

The build runs the session, IPC, browser and simulated policy tests, publishes the app and creates `artifacts\UltraFocus-win-x64.zip`. Add `-Offline` after dependencies have been restored. A direct developer run hosts a per-user engine and does not register the native browser host. Avoid running a developer instance alongside an installed version. Run `dotnet run --project Desktop -- --render` to render sample screens in both themes without enforcing restrictions.

The service owns session decisions through a versioned named pipe. The browser host accepts only website status, exception request and confirmation messages. The desktop UI uses the same engine in both modes. SQLite commits each state transition atomically.

The app icon is drawn in `Design/UltraFocus.xaml`. After changing the artwork, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Design\Export-Icon.ps1` to regenerate the Windows ICO and extension PNGs. The generated icons are checked in.

### Manual release checks

- Check the Start menu, taskbar, tray and browser extension icons at different display scales. Switch profiles, select different timings and relaunch to verify that both choices persist.
- Duplicate a profile and edit its allowlist. Confirm the original stays intact. Test installed app search and the opt-in website icon prompt.
- Move and resize a weekly session, cancel once, then save. Verify overnight blocks, both clock formats and Agenda. Check completion while minimized, repeat a session and disable summaries.
- Verify installation, tray launch, a one-minute session, app minimization, normal expiry and early exit. Confirm paste and drag-and-drop do not fill the challenge. Test sleep, restart and conflicting schedules.
- In both browsers test existing tabs, redirects, private permissions, disconnect and reconnect, exact hosts and subdomains. Confirm a timed pass ends with its session.
- On an isolated compatible VM, test the optional launch diagnostic and confirm a disallowed executable and Store app cannot launch. Verify shell and recovery access, an unrelated user, automatic expiry, process failure, stale lease recovery and uninstall. Keep unverified policy deployments out of production.
