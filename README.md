# <img src="Extension/icon-48.png" width="36" height="36" alt=""> UltraFocus

A local Windows 11 focus timer with named allowlists, scheduled sessions, a typing challenge and a Chrome / Edge extension. The desktop app uses .NET 10, WPF and SQLite. No account or analytics.

## Getting started

1. Install the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if needed. Extract the Windows ZIP to a folder.
2. Run **Install.cmd** as your normal Windows user. This unsigned development build installs in `%LOCALAPPDATA%\Programs\UltraFocus`, adds a Start menu shortcut, enables startup in the tray and registers the browser bridge for your account.
3. Open **Settings** and choose **Use window blocking**. This mode minimizes disallowed windows when they appear. The processes can still run and an app may appear briefly. It does not close documents. The tray agent must be running.
4. For each Chrome or Edge profile, visit `chrome://extensions` or `edge://extensions`. Enable Developer mode, click **Load unpacked** and select the installed **Extension** folder shown in Settings. Confirm the connection in Settings. Grant private browsing access separately if needed.
5. In **Profiles**, choose an activity and add allowed apps, including Chrome or Edge if needed. Add website domains. Checking **Include subdomains** also permits hosts beneath that domain. Save the profile.
6. Try one minute first. Use **Schedule** to add one-time sessions or repeat on selected weekdays. The app follows the local timezone. Sleep counts toward a session. Relaunching during a scheduled slot starts the remaining time. Fully missed slots are skipped. Local times skipped by daylight saving are omitted and repeated times use standard time.

Closing the app sends it to the tray. Double-click the tray icon to reopen it. While focusing, **End early** requires typing the displayed passage. Pressing **Continue focusing** returns to the timer. Quit from the tray between sessions. Keep sign-in startup enabled for automatic window guarding. With per-user setup, quitting stops the scheduler until the next launch.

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

## Optional service and launch prevention

**Experimental. Validate on a disposable, unmanaged Windows 11 VM with a separate recovery administrator before personal use.** Live AppLocker enforcement has not been verified on Windows Home. The ordinary installer does not install a service or modify application control policies.

- Choose one installation mode. Remove the per-user version before switching to service mode. The two modes use separate data stores.
- In an elevated 64-bit Windows PowerShell window for the participating user, run `./Install.cmd -Service`. This installs into `%ProgramFiles%\UltraFocus`, registers a Windows service and a recovery task, and configures the current user for sign-in startup. Start the desktop app from Start as a normal user.
- Launch prevention requires Windows AppLocker management cmdlets, Application Identity running, and no conflicting policies. Run the read-only inspection first. If any check fails, use window blocking. The installation never enables Application Identity itself.
- After testing recovery on a VM, run the optional administrator verification below while idle. It temporarily denies only a harmless probe executable for the installing account, verifies the denial and then verifies rollback. Select launch prevention in Settings only after verification succeeds.

```powershell
Set-Location "$env:ProgramFiles\UltraFocus"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Policy.ps1 -Action Inspect
# On a compatible test VM only
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Policy.ps1 -Action Verify
```

During a verified session the service applies temporary per-user executable and packaged-app rules. It keeps essential shell, sign-in, accessibility and recovery components available. Add every required helper executable for apps that use separate launchers. Existing disallowed windows are minimized by the tray agent. This is a self-discipline tool, not a security boundary against an administrator, scripts, macros or deliberate tampering.

**Recovery.** At expiry the service removes its temporary rules. The independent scheduled task checks each minute and at boot for expired or stale leases. If a session fails to release, use a separate administrator account to stop the service and invoke the recovery helper. Do not delete the backup or lease before restoration.

```powershell
Stop-Service UltraFocus
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Policy.ps1" -Action Restore
```

### Uninstall

Finish the current session, quit from the tray and remove the extension from each browser. Run the installed `Uninstall.ps1` from outside its folder. Use the same account and elevation as installation. Profile data remains for reinstall.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\UltraFocus\Uninstall.ps1"
# Service installation instead, in an elevated window
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\UltraFocus\Uninstall.ps1"
```

## Development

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
