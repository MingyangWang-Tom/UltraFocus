# Building and releasing UltraFocus for Windows

Run the commands from the repository root in Windows PowerShell 5.1. Use the .NET 10 SDK, Node.js 22 or newer, [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads) and the Windows SDK [SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool). If detection fails, pass full paths with `-Compiler` and `-SignTool` or set `ISCC_PATH` and `SIGNTOOL_PATH`. The build targets Windows 11 x64. The private runtime ships with the installer, so rebuild with a patched SDK when .NET ships security updates.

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

## Stable release signing

1. Update `VersionPrefix` in `Directory.Build.props` to the next three-part version and update the extension version if its files changed. Commit and push the release commit. Run the tests above.
2. Make a publicly trusted code-signing certificate available in the signing user's **Personal** store with its private key accessible through the issuer's provider. Keep signing keys outside the repo. List candidate certificates with `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject,Thumbprint,NotAfter`.
3. Set `$env:ULTRAFOCUS_SIGNER` to the certificate thumbprint. This identifies the signing certificate. File and timestamp digests use SHA-256.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -Thumbprint $env:ULTRAFOCUS_SIGNER
```

The build signs the app, project assemblies and browser bridge. [Inno Setup signs setup and uninstall](https://jrsoftware.org/ishelp/topic_setup_signtool.htm) with the same certificate. The production path requires a trusted, timestamped signature and successful SignTool verification. Test the resulting installer on a clean Windows 11 VM with no shared .NET runtime. Check startup on and off, shortcuts, Chrome and Edge connectivity, upgrade of a previous installation and uninstall via Installed apps. Confirm a running session prevents setup.

## Publish and test stable updates

Use an authenticated GitHub CLI with release permissions on `MingyangWang-Tom/UltraFocus`. From a clean checkout of the pushed commit, the following command builds, signs and **publishes a public stable release**. It cannot be combined with test signing.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Installer\Build.ps1 -Thumbprint $env:ULTRAFOCUS_SIGNER -Publish
```

The stable updater reads the [latest release endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release). For tag `v1.2.3` it expects the exact asset `UltraFocus-Setup-1.2.3.exe` and GitHub's SHA-256 digest. It ignores previews and older versions. The separate checksum file is for manual verification. Check that **Settings → Updates** on the previous trusted build finds the release, defers during focus and breaks, then hands off to Setup after confirmation. A changed signing certificate requires a manual upgrade.

Regenerate the wizard illustration after icon changes with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Design\Export-Installer.ps1`.
