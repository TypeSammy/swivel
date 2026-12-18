# Swivel

Save your Windows display layouts and switch between them with one click.

Built for one setup: a main monitor plus a pen display that has two jobs.

- **Second screen:** the pen display sits to the right of the main monitor, rotated to portrait.
- **Drawing:** the pen display sits below the main monitor, in landscape.

Swivel saves each arrangement as a named layout. Click a layout (or press its shortcut) and Windows switches to it.

## What it saves

For each screen in a layout:

- position, which defines left, right or below
- rotation (landscape or portrait)
- resolution
- refresh rate
- which screen is the main display
- colour profile (ICC)

Screens are recognised by the monitor itself, not by the port or graphics card id. A saved layout still works after a reboot.

## Install

1. Open the repo's **Releases** page and download `Swivel-Setup-x.y.z.exe`.
2. Optional but recommended: check the download first (see [Check a download](#check-a-download)).
3. Run the installer. It installs for your user only and doesn't ask for admin.
4. **SmartScreen warning:** releases aren't code-signed yet, so Windows shows "Windows protected your PC". Click **More info**, then **Run anyway**. Check the attestation first if you want proof the file came from this repo.

Swivel installs to `%LOCALAPPDATA%\Programs\Swivel`, with a Start menu shortcut. Uninstall it from **Settings › Apps › Installed apps**. Your saved layouts in `%APPDATA%\Swivel` are kept; delete that folder to remove them too.

## Make a layout

You arrange the screens in Windows Settings; Swivel remembers the arrangement.

1. Click **Display settings** in Swivel. This opens Windows Settings › System › Display.
2. Arrange the screens: drag them into place, set orientation, resolution and refresh rate, and pick the main display. Windows asks you to keep the changes; click **Keep changes**.
3. If you use colour profiles, set them in **Settings › System › Display › Color profile** for each screen.
4. In Swivel, click **Save current layout as…**, type a name (e.g. "Side portrait") and click **Save**.
5. Repeat for the other arrangement (e.g. "Drawing").

You can save as many layouts as you like. There's no limit; the list scrolls when it gets long.

Saving under an existing name replaces that layout and keeps its shortcut.

## Use it

- **Switch:** click a layout card. It switches straight away, with no confirmation. The current layout has a **Current** badge. The one exception: if a screen that's on now isn't in the layout, Swivel first asks whether to turn that screen off (see [Good to know](#good-to-know)).
- **Tray:** closing the window keeps Swivel in the notification area. Left-click the icon to open it. Right-click it to switch layouts, toggle **Start with Windows**, or **Quit**.
- **Shortcuts:** click **⋯** on a card, then **Set shortcut…**, and press a key combination such as `Ctrl+Alt+1`. It works from any app while Swivel is running.
- **Rename / delete:** use the **⋯** menu on a card.

If a screen in the layout isn't connected, Swivel shows an error and leaves your screens alone. Swivel checks every layout with Windows before applying it, so a rejected layout never half-applies.

## Good to know

- **Windows piling onto one screen:** switching between layouts of the *same* two screens normally leaves windows where they are. If Windows moves some windows, drag them back.
- **Screens not in the layout get turned off.** A layout is the full set of screens. If a screen is on and isn't in the layout, switching turns it off. Swivel asks before it does this, every time, whether you switch from the window, the tray or a shortcut (the Swivel window comes to the front with the question). Click **No** to leave your screens as they are. This is the only question Swivel asks before a switch.
- **Pen mapping:** the Huion driver maps the pen to a screen. Swivel doesn't change that. After the first switch to the drawing layout, check in the Huion app that the pen maps to the pen display. Usually it follows the screen automatically.
- **Colour profiles** need Windows 11 (on Windows 10 the layout still switches, and Swivel says the colour profile couldn't be set). They are set for your user only. If a colour profile doesn't stick, open the classic **Color Management** control panel, select the screen, and tick **Use my settings for this device**.
- **Mirrored (duplicate) screens** aren't supported. Use extended layouts.

## Check a download

Each release has a `SHA256SUMS` file and a GitHub **build provenance attestation**. The attestation proves the installer was built by this repo's `release.yml` workflow from a tagged commit.

```
gh attestation verify Swivel-Setup-0.1.0.exe --repo OWNER/swivel
```

**Pass:** "Verification succeeded!".

```
(Get-FileHash .\Swivel-Setup-0.1.0.exe -Algorithm SHA256).Hash.ToLower()
```

**Pass:** the result matches the line in `SHA256SUMS`.

[SECURITY.md](SECURITY.md) explains what Swivel touches and what it never does.

## Safety in one paragraph

No network access of any kind (no telemetry, no update checks). No admin rights. No third-party packages: the build downloads only Microsoft's official .NET runtime packs from nuget.org (the tests also use Microsoft's MSTest, which is never shipped). No keyboard hooks. It touches only the display layout, per-user colour profile associations, one optional `HKCU\...\Run` value, and `%APPDATA%\Swivel`. Details are in [SECURITY.md](SECURITY.md).

## Build it yourself

Needs the .NET 10 SDK on Windows.

```
dotnet build src/Swivel/Swivel.csproj -c Release
dotnet publish src/Swivel/Swivel.csproj -c Release -r win-x64 --self-contained true -o publish
```

`publish\` is a normal folder: `Swivel.exe` plus the .NET runtime files. It isn't a single-file exe, because those unpack DLLs to `%TEMP%` when they run.

Installer (needs Inno Setup 6): `ISCC.exe /DAppVersion=0.1.0 installer\swivel.iss` → `dist\`.

## Tests

The logic that doesn't call Windows (saved layouts, monitor matching, shortcut text, the layout preview maths) lives in `src/Swivel.Core`, a plain .NET library. Its unit tests run on Windows, macOS or Linux with the .NET 10 SDK:

```
dotnet test tests/Swivel.Core.Tests
```

**Pass:** `Passed!  - Failed:     0, ...`. Set `DOTNET_CLI_TELEMETRY_OPTOUT=1` and `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` to turn off the SDK's and the test runner's telemetry (CI does).

On macOS or Linux the WPF app also compiles (it can't run): `dotnet build src/Swivel/Swivel.csproj`.

The display switching itself calls Windows, so it's covered by the [Windows test checklist](#windows-test-checklist), not unit tests.

## Release

Push a tag such as `v0.1.0`. `.github/workflows/release.yml` runs two jobs:

- `build` (read-only token): runs the unit tests (a failure stops the release), builds the app and the installer on GitHub's Windows runner and writes `SHA256SUMS`.
- `release` (can write): takes only those files, adds the provenance attestation, and publishes a GitHub Release. It never runs the repo's code.

`ci.yml` builds and tests every push and pull request.

GitHub Actions is free for public repositories. Attestations need a public repo, or a paid plan for private ones.

## Repo settings

Recommended GitHub settings for this repo, so a bad workflow or a stolen session can't ship a release:

- **Settings › Actions › General › Workflow permissions:** "Read repository contents and packages permissions" (read-only default). The release job asks for write access itself.
- **Settings › Actions › General › Fork pull request workflows:** require approval for all outside contributors.
- **Settings › Rules › Rulesets:** a branch ruleset on `main` that blocks force pushes and deletion.
- **Settings › Rules › Rulesets:** a tag ruleset on `v*` that only the owner can create, update or delete (a tag push is what publishes a release).
- **Settings › Advanced Security:** turn on **Private vulnerability reporting**.
- **Dependabot:** version updates via `.github/dependabot.yml` (weekly) for the pinned GitHub Actions SHAs and the test-only MSTest packages. The app itself has no NuGet packages.

## Windows test checklist

Run these on the real PC before trusting a release.

- [ ] Install runs without a UAC prompt; Start menu shortcut opens Swivel.
- [ ] Arrange **side portrait** in Settings, save as "Side portrait". The card preview shows a tall box to the right.
- [ ] Arrange **drawing** (pen display below, landscape), save as "Drawing". The card preview shows a wide box below.
- [ ] Click "Side portrait": screens switch with no prompt, and the **Current** badge moves.
- [ ] Click "Drawing": switches back. Repeat both ways a few times.
- [ ] Turn on a third screen (or save a one-screen layout) and switch to a layout without it: Swivel asks "… isn't in … and will be turned off. Continue?". **No** leaves screens unchanged; **Yes** switches. Same from a shortcut with the window closed: the window comes to the front with the question.
- [ ] In portrait, the mouse cursor crosses between screens at the right edges and reaches every corner of the pen display.
- [ ] In Drawing, the Huion pen maps to the pen display (not the main monitor), and the pen tip lines up with the cursor.
- [ ] Colour profile (Windows 11): set different profiles per layout, save, switch, and check Settings › Display › Color profile shows the saved one.
- [ ] Shortcut: set `Ctrl+Alt+1` / `Ctrl+Alt+2`, close the window to the tray, and press them from another app.
- [ ] Shortcut clash: set a shortcut another app already uses. Swivel shows an error and the shortcut isn't saved.
- [ ] Tray: right-click lists layouts with a tick on the current one; switching from there works.
- [ ] Unplug the pen display, click a layout that needs it: error "… isn't connected", screens unchanged.
- [ ] Start with Windows: tick it, reboot, Swivel starts in the tray (no window).
- [ ] After a reboot, switch both ways again (checks monitor matching after graphics ids change).
- [ ] Launch Swivel a second time: the existing window comes forward, no second tray icon.
- [ ] Light and dark mode: switch Windows theme; the window and tray icon follow.
- [ ] Uninstall: app removed, Run value removed, `%APPDATA%\Swivel` still there.

## Licence

MIT. See [LICENSE](LICENSE).
