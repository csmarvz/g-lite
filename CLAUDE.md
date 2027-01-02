# G-Lite

A lightweight Windows tray app (fast, low CPU and RAM use) that controls Logitech devices, in place of G HUB, Logitech Gaming Software and Logi Options+.

## Build

```
app\build-fast.cmd              while developing: no tests
app\test.cmd --only g815,g9x    the self-test's checks and only these traces, in seconds
app\test.cmd                    the whole self-test, about 90 s
app\build.cmd                   the full build: test.cmd, then build-fast.cmd's steps
```

**While developing, always build with `build-fast.cmd`, and test with `test.cmd --only <traces>`**: the traces of the screens you changed, by their file names in `app/tests/` without `.txt` (a wrong name lists them all). It takes seconds and doesn't touch the running app, so there's no need to ask. Run the whole self-test (`test.cmd`) or `build.cmd` only when the user asks: before a push or a release, ask whether to run `build.cmd` first. After a change meant to change what's sent, ask before `--record` too, usually once the work is finished and before its push; `test.cmd --only <traces> --record` records only those.

A trace's step ends once its page is idle and 30 ms brought nothing new (`Script.Wait`). A page's work off its queue (a timer, another thread) must show in its `Busy`, or it lands in the next step and the traces differ from run to run.

`build-fast.cmd` builds `build\new\GLite.exe`, and only if that compiles kills the running app (which may be running from `build\GLite.exe`), moves the new exe to `build\GLite.exe` and copies it to `%LOCALAPPDATA%\GLite`. It doesn't restart the app. `build.cmd` does the same after `test.cmd`, which compiles and runs `build\selftest.exe`; it also writes `build\GLite.ico` (embedded in the exe; `build-fast.cmd` uses the last one written), and stops if it fails. `build.cmd` and `build-fast.cmd` don't call each other: a change to the build steps goes in both. Both print a line per step, and which step failed. Run the app with `--demo` to use a simulated keyboard. The source files are listed in `app\sources.rsp`, in compile order, for both builds; the self-test adds `SelfTest.cs` and `Traces.cs`. A new source file goes in that list.

The compiler is `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, targeting .NET Framework 4.8 with WinForms. It supports **C# 5 only**: no `$""` strings, no `?.`, no `=>` members, no `nameof`.

## Files

`docs/code-map.md` describes each source file: its classes, what they do and the protocol facts behind them. Read a file's entry there before changing it, and keep the entry up to date with the code (a new file gets one). To add a device, follow `docs/adding-a-device.md`.

- `app/Program.cs`: `MainWindow` and `Main` (the tray icon, the single instance, `--demo`)
- `app/DeviceTable.cs`: which screen and driver each device gets; a device that works like a supported one is a new entry here
- `app/Devices.cs`, `app/FoundDevice.cs`: the scan, what it learned about each device, `DeviceWatcher` (events, battery)
- `app/Hidpp.cs`: HID++ 2.0 and 1.0 calls and their errors
- `app/Pages.cs`: `DevicePage` (what every device screen shares: presets, work queue, status line, backups menu), `ColorRow`, `InfoPage`, `EmptyPage`; `app/DeviceSession.cs` (a screen's connection and work queue) and `app/Presets.cs` (its presets in settings.txt), without UI
- Keyboards: `app/KeyboardPage.cs`, `KeyboardKinds.cs`, `KeyboardLighting.cs` (`Lighting`, `G515Profile`, `G915Lighting`), `Analog.cs` (the Analog view), `GameMode.cs` (the Game mode key's list and the Game view, shared with the zones keyboards), `KeyBindings.cs` (the keyboards' Bindings view, and the G515's key bindings and macros in G HUB's 0x1B05 files, `docs/G515.md`), `KeyPicture.cs`, `KeyLayout.cs` and the layouts in `app/models/`
- Zones (the G560 and the 0x8070 keyboards): `app/ZonesPage.cs`, `ZoneLighting.cs`
- `app/StartupEffect.cs`: the startup effect and demo at power-on (0x8070/0x8071 NV settings), on the mouse, zones and keyboard screens (`docs/startup-effect.md`)
- Mice: `app/MousePage.cs`, `MouseShapes.cs` (the pictures' shapes), `Mouse.cs` (`IMouse`, `MouseSettings`), `MouseProtocol.cs`, `EffectStore.cs` (Each LED kept on a G502 X PLUS, `docs/research/stored-effects.md`), `G9x.cs` (HID++ 1.0 mice), `G600.cs` (the G600's feature reports), `G300.cs` (the G300's), `G602.cs` (the G602's own 0x8080 profile)
- Button bindings, for mice and the G815's G keys: `app/Buttons.cs`; onboard macros: `app/Macros.cs`, and their view, `app/MacrosView.cs`
- Headsets: `app/HeadsetPage.cs`, `HeadsetProtocol.cs`; the Centurion headsets share `app/CenturionPage.cs` (their screen) and `app/Centurion.cs` (their transport and reads): the A50 X, `app/A50XPage.cs`, `A50X.cs`, over `A50XBaseStation.cs` (`docs/research/a50x.md`); the A30, `app/A30Page.cs`, `A30.cs` (`docs/research/a30.md`); the PRO X 2 LIGHTSPEED, `app/ProX2Page.cs`, `ProX2.cs`, over `ProX2Dongle.cs` (`docs/research/prox2.md`); the G735, `app/G735Page.cs`, `G735.cs` (`docs/research/g735.md`); the G321, its battery only, `app/G321.cs` (`docs/research/g321.md`)
- G510, G19 and G710+: `app/G510Page.cs`, `G510.cs` (`docs/research/g710.md`)
- Wheels (G29): `app/WheelPage.cs`, `Wheel.cs` (report, commands, bindings, calibration measured), `WindowsCalibration.cs` (Windows' calibration, through DirectInput) (`docs/research/g29.md`); the RS50: `app/DirectDrivePage.cs`, `DirectDrive.cs`, sharing the G29's picture, listener and bindings through `WheelLayout` (`docs/research/rs50.md`); the other wheels, pedals and shifters, report only: `app/RacingGear.cs`
- Litra lights: `app/LightPage.cs`, `LitraProtocol.cs`
- Microphones (Yeti Orb, Yeti GX): `app/MicPage.cs`, `Microphone.cs` (`docs/microphones.md`)
- Other Logitech devices: `app/OtherDevicePage.cs`, `OtherDevice.cs`
- `app/Screen.cs`: the Screen effect
- `app/Services.cs`: Settings' Services box: G HUB, Logitech Gaming Software, the LampArray service and Dynamic Lighting, stopped and started (`docs/services.md`)
- `app/LiveEffects.cs`: the live effects G-Lite draws key by key (Starlight, Echo press, Audio visualizer, Rain, Fire, Aurora)
- `app/Report.cs`, `ReportView.cs`: device reports
- `app/Log.cs`, `LogsPage.cs`: `log.txt` and its screen
- `app/Backups.cs`: copies of a device's memory before every save and before restoring the factory settings (restoring a backup takes none)
- `app/Updater.cs`, `UpdatePage.cs`: updates
- The window and its look: `app/Settings.cs`, `Theme.cs`, `Ui.cs`, `Controls.cs`, `Rows.cs` (the rows layout of Settings and the device screens), `DeviceList.cs`, `Tray.cs`, `TrayBattery.cs` (battery icons in the tray), `WindowHelpers.cs`, `Logo.cs`
- The demo: `app/Fake.cs` (in-memory devices, also used by the tests), `KeyboardView.cs`, `Game.cs`
- Tests: `app/SelfTest.cs` (golden bytes: add a check whenever the encoding or rules change), `app/Traces.cs` and `app/tests/` (each screen driven on a fake device, every message compared). A change meant to change what's sent: ask, then run `app\test.cmd --record` (with `--only` for some of them), check the diff of `app/tests` and commit it with the change. The same after changing a layout in `app/models/`.
- `site/`: the website, g-lite.org, published by `.github/workflows/pages.yml` after a release or by hand (`gh workflow run pages.yml`), not by a push. Its device list is the README's, written by `.github/site-devices.ps1`: change the README, then run it; the details of each device are in `docs/devices.md`

## Protocol rules

What each device family is sent, and what was tried on a real one, is in `docs/protocol.md`: read its entry for a device before changing what's read from or sent to it, and keep it up to date.

- Never write the factory profiles (0x0100 and up: 0x0100 is the factory directory, 0x0101 a factory profile). The keyboards' user profile is 0x0008; the directory is 0x0000.
- Never write a mouse's or the G815's profile directory (0x0000), except the first save on a mouse without one (`MouseProtocol.Setup`) and turning on a profile that's off (`MouseProtocol.TurnOn`).
- Never write a sector a profile or macro uses, nor save without a backup first and a read back after.
- Never send a RAPID keyboard a 0x8101 fn 6 (host mode).
- Never set bit 0 of 0x2121 byte 0 (it diverts the wheel to software), and never divert a mouse's main buttons. Other keys and buttons only while G-Lite plays them itself.
- Never save to a G700 or G700s through its receiver, nor write a G9x family mouse's pages 0 (RAM) and 1 (the directory).
- Never send the G600's F0, nor the G300's F0, F1 and F2.
- Never send the G29 a range outside 40 to 900 degrees, nor anything to it in firmware mode (USB AAB8).
- Never write to a direct drive wheel's force stream (page FFFD), send it force feedback (0x8123) or the G29's F8 commands, nor send anything to racing gear in firmware mode (`RacingGear.FirmwareIds`).
- 0x00D0 (firmware update) only as `EffectStore.Upload` does it: a G502 X PLUS on its cable, entities 2 to 7, each checked as type 8 (0x0003 fn 1) right before; never another entity, a packet sent twice, or another program's effect replaced.
- Never write 0x010A (firmware update) on a Centurion headset, or the features G HUB doesn't touch.
- Never call an A30's 0x0100 fn 4 (factory reset), nor read or write its F0 and F1 reports.
- Look up feature indexes at runtime (the A30 can't answer a lookup: write only what one of its events showed at its index).
- `Report.Build` calls only the functions in `Report.Reads`. Add a function there only when it's known to only read.
## Code conventions

- Names say what they hold, in full words: classes, methods, fields, parameters, locals and lambda parameters. No abbreviations or one-letter names (`reply`, not `r`; `saveButton`, not `saveBtn`; `featureIndex`, not `feat`).
  - Exceptions: `i` and `j` as loop counters; `x`, `y`, `dx`, `dy` as coordinates; `(s, e)` in event handlers and `e` in overrides like `OnPaint(PaintEventArgs e)`; `ex` in `catch`; `fn` for a HID++ function number, as in the docs.
  - A `Hidpp` is `hidpp`. A feature's runtime index is named after the feature (`dpiFeature`, `lightFeature`) or `feature` when there's only one; the feature's id stays a hex literal (`0x8070`).
  - A page's snapshot of its sequence before a send or load is `startedAt`.
- A parameter or local must not share a name with a field of its class: C# lets it hide the field without an error, and code meant for the field then reads the local. When a parameter sets a field, name it apart (`newColor` for the field `color`) or assign with `this.`.
- When renaming, rename by symbol, not text: strings, comments and other members with the same name stay. The traces must pass without `--record`.

## Rules

- The repo is MIT.
- From GPL, LGPL or AGPL projects, take only facts (ids, byte layouts, call order, etc.) into notes in docs/research/, and write your own code from the notes, not from their code.
- Credit sources where applicable.
- `backup-*/` and `lighting-backup.reg` stay untracked.
- Code comments only for what the code can't say: why, a decision, or the source of a fact (a report, a doc in `docs/`, another project). Short, and kept up to date: change or remove them with the code. No comments that repeat what the code does.
- The version is set by the three assembly attributes at the top of `app/Program.cs`. Change all three together.
- To release: set the version, add its section to `CHANGELOG.md`, commit, then push a tag `v<version>`. `.github/workflows/release.yml` checks the tag matches the version, builds and publishes `GLite.exe` with `checksums.txt`. Releases are not marked as pre-releases, so `/releases/latest` finds them, except a tag with `-alpha` (`v0.1.23-alpha.1`), which the workflow marks as one, for testers: the update check and the site skip it. `alpha` sorts before `beta` in `Updater.IsNewerVersion`, so the beta of the same version is offered over it; a label sorting after `beta` (such as `pre`) would never be. When it succeeds, `.github/workflows/pages.yml` publishes the site again with the release's tag written in the download button (the page doesn't ask GitHub's API, which refuses a visitor after 60 calls an hour).
- Keep every device report in `docs/reports/`, as sent: saved from the clipboard or copied from the message, never retyped (long hex lines get miscounted). Name each one `<model>-<id>-<timestamp>.txt` (older files have no timestamp), one or more per device, with its row in `docs/reports/README.md`. Credit whoever sent it in the CHANGELOG entry it leads to, as `@name` with the issue (`from @adreaver's report (#26)`), and a pull request's author as `by @name (#PR)`: the release notes come from the CHANGELOG, and GitHub shows the users they mention as the release's contributors and links the issue. Ask the user when the name isn't known.
- Never commit, push or release unless explicitly asked.
- Keep the binary small.
- Keep CPU and RAM usage low.
- Prefer the simplest thing that works.
- Write plainly, without filler.
- Never use middle dot (`·`). Use comma, colon, semicolon or brackets instead.
- No tracking, analytics or telemetry. Update check is allowed.
- Before changing code in `app/`, read the sections of `docs/checklist.md` the change touches (mistakes made before), and check the change against them before calling it done.
- When asked for a review, use a new independent subagent that gets the diff, the files and `docs/checklist.md`. Add a new kind of mistake it finds to the checklist.
- Don't add NuGet packages or other dependencies.
- Add, read and update todos in docs/TODO.md. Remove finished ones: what's worth keeping goes to the CHANGELOG or the device's doc
- Look in research notes when working on a new task.