# Security and privacy

Swivel is a small app that only switches your display layout. This page lists everything it touches, what it never does, and how to check that the installer you downloaded came from this repository.

## What Swivel touches

| What | Why | Where in the code |
|---|---|---|
| Windows display layout (`QueryDisplayConfig`, `SetDisplayConfig`, `DisplayConfigGetDeviceInfo`) | To read your layout, and to switch to a saved one. This is the same API Windows Settings uses. | `src/Swivel/DisplayConfig.cs` |
| Colour profile association, for your user only (`ColorProfileGetDisplayDefault`, `ColorProfileAddDisplayAssociation`) | To save each screen's colour profile, and to set it again when you switch. | `src/Swivel/DisplayConfig.cs` |
| Global shortcuts (`RegisterHotKey`) | Only if you set one. Windows tells Swivel when *its* shortcut is pressed. Swivel never sees any other keys. | `src/Swivel/HotkeyManager.cs` |
| One registry value: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Swivel` | Only if you tick "Start with Windows". Untick it to remove the value. The uninstaller removes it too. | `src/Swivel/StartupSetting.cs` |
| One folder: `%APPDATA%\Swivel` (`profiles.json`) | Your saved layouts, as plain JSON you can read in Notepad. | `src/Swivel.Core/ProfileStore.cs` |
| Reads `HKCU\...\Themes\Personalize\SystemUsesLightTheme` | To choose a light or dark tray icon. | `src/Swivel/TrayIcon.cs` |
| Opens `ms-settings:display` | Only when you click "Display settings". | `src/Swivel/MainWindow.xaml.cs` |

All Windows API declarations are in one file, `src/Swivel/Native.cs`, so they're easy to review.

## What Swivel never does

- **No network.** No internet connection, no telemetry, no analytics, no update checks, no crash reports. The code has no HTTP client.
- **No admin rights.** The app and the installer both run as your normal user. You won't see a UAC prompt.
- **No keyboard hooks or key logging.** Shortcuts use `RegisterHotKey`, which only reports Swivel's own shortcuts.
- **No third-party packages.** Swivel uses only .NET itself (WPF, and WinForms for the tray icon). The build downloads only Microsoft's official .NET runtime packs from nuget.org, so the app can ship its own copy of .NET. No third-party packages.
- **No test code in the app.** The unit tests (`tests/Swivel.Core.Tests`) use Microsoft's MSTest packages from nuget.org, pinned to exact versions and locked with hashes (`packages.lock.json`, restored with `--locked-mode` in CI). They're only used to run the tests: the release publishes `src/Swivel` only, so none of them is in the installer. Every package in the lock file is published by Microsoft. CI turns off the test runner's telemetry (`TESTINGPLATFORM_TELEMETRY_OPTOUT`).
- **Nothing unpacked to `%TEMP%`.** The installer puts `Swivel.exe` and the .NET runtime files in its install folder, and Swivel runs from there.
- **No background services, scheduled tasks or drivers.** When you quit Swivel from the tray, nothing of it keeps running.
- **No changes to the pen tablet driver.** Swivel doesn't talk to the Huion driver. The driver maps the pen to the screen itself.

## How to check a download

Each release is built by GitHub Actions from the tagged source (`.github/workflows/release.yml`). It's never built on someone's PC. Each release includes:

- `Swivel-Setup-x.y.z.exe`: the installer.
- `SHA256SUMS`: the SHA-256 checksum of the installer.
- A **build provenance attestation**: a signed record, stored by GitHub, that proves which repository, workflow and commit produced the file.

### 1. Check the attestation (recommended)

Needs the GitHub CLI (`gh`). Replace `OWNER` with the GitHub account that owns the repo.

```
gh attestation verify Swivel-Setup-0.1.0.exe --repo OWNER/swivel
```

**Pass:** "Verification succeeded!", and the output names `.github/workflows/release.yml` and the tag you expect.
**Fail:** any error means the file wasn't built by this repo's workflow. Don't run it.

### 2. Check the checksum

PowerShell, in your Downloads folder:

```
(Get-FileHash .\Swivel-Setup-0.1.0.exe -Algorithm SHA256).Hash.ToLower()
```

Compare the result with the line in `SHA256SUMS`. They must match exactly.

macOS or Linux: `shasum -a 256 -c SHA256SUMS`

### 3. Read the code

The app is about 1,500 lines of C# and XAML. Start with `Native.cs`, which lists every Windows call. `src/Swivel.Core` holds the parts that don't call Windows.

## Unsigned builds

Releases aren't code-signed yet, so Windows SmartScreen shows "Windows protected your PC" on first run. The attestation above is how you confirm the file is genuine. The release workflow has a disabled signing step that can be turned on later (SignPath Foundation or Azure Artifact Signing).

## Reporting a problem

Open an issue on the repository. If the problem is sensitive, use GitHub's "Report a vulnerability" (private security advisory) instead.
