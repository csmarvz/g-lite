# G-Lite

A small Windows app that controls the lighting, DPI, bindings and other settings of Logitech G keyboards, mice, headsets and lights, without G HUB. One file, nothing to install, and next to no CPU when idle. It can also stop G HUB, Logitech Gaming Software and Logi Options+, so they don't undo your settings, and start them again.

[![Download beta version](https://img.shields.io/badge/Download-beta%20version-2ea44f?style=for-the-badge)](https://github.com/csmarvz/g-lite/releases/latest)

> [!WARNING]
> **G-Lite is experimental.** It writes to your device's onboard memory. It never touches the factory profile, checks every write and backs up what's on a device before each save, but it has only been tested on a few devices. Use it at your own risk.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
  <img src="docs/screenshot-light.png" alt="G-Lite showing a G515 TKL with the Wave effect, and the other devices in the sidebar" width="900">
</picture>

## How to use

You need Windows 10 (version 1903 or later) or Windows 11.

1. Download `GLite.exe` from the [latest release](https://github.com/csmarvz/g-lite/releases/latest) and run it.
2. Pick a device and play with its settings. **Save to keyboard** or **Save to mouse** keeps them on the device. **Backups**, at the top of a keyboard or mouse screen, goes back to an earlier save or to the factory settings.

G HUB, Logitech Gaming Software, Logi Options+ and Windows 11's Dynamic Lighting control the same devices and can undo G-Lite's changes. In G-Lite's **Settings**, **Services** can stop the apps, keep them from starting with Windows, start them again, and open Windows' Dynamic Lighting page to turn it off. G-Lite warns you if Dynamic Lighting is on.

G-Lite is code-signed from 0.1.18-beta, with a [Certum](https://www.certum.eu) open-source certificate. Windows may still say it protected your PC while the certificate is new: click **More info**, then **Run anyway**. To check that your copy is the one GitHub built, run `Get-FileHash GLite.exe` in PowerShell and compare the result with `checksums.txt` on the release page.

**How long your changes last.** The line at the bottom of each screen tells you. There are three cases:

- **Saved to the device** (the G515 and mice, with **Save to keyboard** or **Save to mouse**): stays on the device, even without G-Lite or on another PC.
- **Set on the device, not saved** (the G915, G915 TKL and G815 until you save, the G213, G413, G512 X 75, G510, G19, G710+ and the other keyboards G-Lite can't save to, the G560, the Litra colours): stays until the device sleeps or turns off. G-Lite sets it again when it starts.
- **Run by G-Lite** (the effects marked Stream: Screen, and on keyboards with per-key lighting Starlight, Echo, Audio, Rain, Fire and Aurora; Audio on the older keyboards; the G510's and G19's Breathe and Cycle; the Litra's Breathe, Cycle and Wave): keeps going while G-Lite runs, in the tray too, and stops if you quit it.

The preset you picked on each device is picked again when G-Lite starts, and set on the device if it no longer has it, like a G515 or mouse whose preset wasn't saved to it.

## Supported devices

What each one can do in detail, with G-Shift and onboard macros: [docs/devices.md](docs/devices.md).

### Keyboards

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G915 TKL | LIGHTSPEED | Works | Lighting, brightness, the Screen and live effects, idle dimming, and saving to the keyboard. F1–F12 bindings, G-Shift and Game mode keys, experimental. |
| G213 | USB | Works | Effects on the whole keyboard, a colour per area, a live picture. Set again at each start: the keyboard can't store lighting. |
| G815 | USB | Works | Lighting, brightness, the Screen and live effects, M1–M3, G1–G5 bindings, G-Shift and onboard macros, the Game mode keys, and saving to the keyboard. |
| G413 | USB | Works | Static and Breathe at the level you pick (one colour), an Audio effect, a live picture, Game mode keys. Set again at each start. |
| G515 LIGHTSPEED TKL | LIGHTSPEED or USB | Works | Lighting, idle dimming, saving to the keyboard, backups, factory reset, bindings, onboard macros, Game mode keys. |
| G515 RAPID TKL | USB | Works | Lighting, brightness, the Screen and live effects, its onboard profiles, saving the lighting to the running one, with backups, and the actuation point and Rapid Trigger, live and saved, for all keys or key by key (untested). |
| G512 X 75 | USB | Partial | Lighting on the keys and the light bar, together or apart, the Screen and live effects, and Game mode keys, the actuation point and Rapid Trigger (experimental). Not yet: saving to the keyboard, and the knobs. |
| G512, G513 | USB | Untested | The keyboard's effects, a live picture, and live effects drawn key by key and Game mode keys, experimental. |
| G915 | LIGHTSPEED | Untested | Lighting, brightness, the Screen and live effects, idle dimming, and saving to the keyboard. G1–G5 bindings, G-Shift, onboard macros and Game mode keys, experimental. |
| PRO X TKL RAPID | USB | Untested | The same as the G515 RAPID TKL, with an actuation point up to 4.0 mm. |
| G316 X 98, G316 X 75 | USB | Untested | Lighting on the keys and the light bar, together or apart, brightness, the Screen and live effects. |
| G915 X, G713, G715, PRO X TKL, PRO X 60 and newer | LIGHTSPEED or USB | Untested | Lighting, brightness and the Screen effect. The G915 X saves into the profile it runs, and the PRO X TKL and G715 save their lighting, F1–F12 and the report rate, experimental (all untried). |
| G PRO, G810, G910, G410 and older | USB | Untested | Off, Static, Breathe and Cycle on all zones or each one, a live picture, an Audio effect, and live effects and Game mode keys where the keyboard has them, experimental. |
| G510, G510s | USB | Untested | Backlight colour, brightness and effects, on a picture of the keyboard. M1–M3 each with its own lighting and bindings, sent by G-Lite while it runs. |
| G19, G19s | USB | Untested | The same as the G510, with 12 G keys. The LCD is left out. |
| G710, G710+ | USB | Untested | Brightness of WASD and the arrow keys, and of the other keys. G1–G6 bindings for each of M1–M3, sent by G-Lite while it runs. |

### Mice

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G305 LIGHTSPEED | LIGHTSPEED | Works | DPI, status light, report rate, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| G Pro Wireless | LIGHTSPEED | Works | DPI, lighting, report rate, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| G9x Laser Mouse | USB | Works | DPI, colour, report rate, profiles, bindings, saving to the mouse, backups. |
| G305 X SUPERLIGHT | LIGHTSPEED | Works | DPI stages, report rate up to 8000 Hz, bunny hopping, bindings, G-Shift, lighting, saving to the mouse, backups. |
| G502 HERO | USB | Works | DPI, lighting, report rate, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| PRO X2 SUPERSTRIKE | LIGHTSPEED or USB | Works | DPI stages, report rate up to 8000 Hz, lift-off distance, bunny hopping, bindings, G-Shift, the clicks' actuation point, rapid trigger and haptics, saving to the mouse, backups, factory profile. |
| PRO X SUPERLIGHT | LIGHTSPEED or USB | Works | DPI stages, report rate, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| G705 | LIGHTSPEED, Bluetooth or USB | Works | DPI stages, report rate, bindings, G-Shift, onboard macros, lighting with Immerse, startup and shutdown effects, saving to the mouse, backups, factory profile. |
| G502 LIGHTSPEED | LIGHTSPEED | Partial | DPI, lighting, report rate, bindings, G-Shift, onboard macros, invert scrolling, saving. |
| G502 Proteus Core | USB | Partial | DPI, report rate, its three profiles, bindings, G-Shift, onboard macros, saving to the mouse, backups, factory profile, the logo light. |
| G604 LIGHTSPEED | LIGHTSPEED | Untested | DPI, report rate, bindings, G-Shift, onboard macros, invert scrolling, saving to the mouse, backups. |
| G903, G903 HERO | LIGHTSPEED or USB | Untested | DPI, report rate, lighting, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| G703, G403, G PRO, and their HERO versions | LIGHTSPEED or USB | Untested | DPI, report rate, lighting, bindings, G-Shift, onboard macros, saving to the mouse, backups. |
| G303, G502 Proteus Spectrum | USB | Untested | DPI, lighting, report rate, bindings, G-Shift, onboard macros, saving to the mouse. |
| PRO X SUPERLIGHT 2, PRO X 2 DEX | LIGHTSPEED or USB | Untested | DPI stages, report rate up to 8000 Hz, lift-off distance, bunny hopping, bindings, G-Shift, saving to the mouse, backups, factory profile. |
| G502 X PLUS | LIGHTSPEED or USB | Untested | DPI stages, report rate, bindings, G-Shift, onboard macros, lighting with its factory effects, saving to the mouse, backups, factory profile. |
| G304 X LIGHTSPEED, G305 X LIGHTSPEED | LIGHTSPEED or USB | Untested | DPI stages, report rate, bindings, G-Shift, saving to the mouse, backups. |
| PRO X 2, G502 X and newer | LIGHTSPEED or USB | Untested | DPI, DPI stages, report rate up to 8000 Hz, bindings, G-Shift. Saving where the profile is like the SUPERLIGHT 2's. |
| G602 | Its own receiver | Works | DPI stages, DPI Shift, report rate and bindings, saved to the mouse, backups. |
| G300, G300s | USB | Untested | DPI levels, report rate, colour and bindings, saved to the mouse. |
| G600 | USB | Untested | DPI levels, report rate, lighting, DPI Shift, bindings and G-Shift, saved to the mouse. |
| G500, G500s | USB | Untested | DPI stages, report rate, profiles, bindings, saving to the mouse. |
| G5, G9, G700, G700s | USB or receiver | Untested | DPI, report rate and the G9's colour, set while G-Lite runs. The G9, and the G700 and G700s on their cable, also save to the mouse and switch profiles. |
| G203, G102 | USB | Untested | DPI, lighting, report rate, bindings, G-Shift, onboard macros, saving to the mouse, backups. The Prodigy and the LIGHTSYNC. |

### Headsets

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| PRO X Wireless | Its own receiver | Works | Sidetone, auto-off, battery, an equalizer (experimental). |
| PRO X 2 LIGHTSPEED | Its own receiver | Works | Sidetone, a five-band equalizer, auto-off, battery. |
| G522 | Its own receiver | Untested | Lighting, sidetone, a ten-band equalizer, auto-off, battery. |
| G735 | Its own receiver | Untested | Lighting on two zones while G-Lite runs, battery; sidetone and auto-off if the headset answers for them. |
| G321 | Its own receiver | Untested | Battery only. |
| G733 | Its own receiver | Works | Lighting, sidetone, auto-off, battery, an equalizer (experimental). |
| A50 X | Base station, USB | Works | Volume, game and voice mix, sidetone, noise gate, equalizers, the base station's light, auto-off, battery. |
| A50 Gen 5 | Base station, USB | Untested | The same as the A50 X. |
| A30 | Its 2.4 GHz dongle | Works | Volume, game and voice mix, sidetone and noise gate for each microphone, an equalizer, auto-off (untested), battery. |

### Speakers, lights, microphones, wheels and POWERPLAY

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G560 Gaming Speaker | USB | Works | Lighting on all four zones or each one, the Screen effect, a picture of the speakers. |
| POWERPLAY | LIGHTSPEED | Works | The logo's lighting: effect, colour, brightness, speed. |
| Litra Beam LX, Beam, Glow | USB | Untested | Front light brightness and warmth; the Beam LX's back light and its effects. |
| Yeti Orb, Yeti GX | USB | Untested | The light's effects and voice effects that follow your voice; the GX's mute, gain and Smart Audio Lock. |
| G29 Driving Force | USB | Works | A live picture of the wheel, pedals and buttons; rotation range, centering spring, rev lights test; buttons as keys, clicks or media keys while G-Lite runs; pedal and steering calibration and pedal sensitivity, kept by Windows. |
| RS50 | USB | Untested | A live picture of the wheel, pedals and buttons; the wheel's profiles, rotation range, strength, damping, filter, TrueForce and brake force; rev lights; buttons as keys, clicks or media keys while G-Lite runs; steering and pedal sensitivity; center. |

### Other Logitech mice and keyboards

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| MX Mechanical Mini | Bluetooth or Bolt | Works | Backlight brightness, effects and fading, on a picture of the keyboard; F1–F12, disabled keys, Easy-Switch. |
| MX Master, MX Anywhere, MX Keys, MX Mechanical, Craft, Signature M650, K380s and others | Bolt, Unifying or USB | Untested | Pointer speed, SmartShift, scrolling, bindings, backlight and its effects, F1–F12, disabled keys, the Craft's crown, Easy-Switch. A picture of the MX Keys S, the MX Mechanical, the Craft and the K380s. |

- **Works**: tried on the real device.
- **Partial**: tried, with some features missing.
- **Untested**: built from specifications and reports, not tried on a real one yet.

Other G headsets are listed so a report can be sent; nothing can be changed on them yet. The same goes for the G PRO wheel, G923, G920, G27, G25, Driving Force GT and other wheels, pedals and shifters. Other Logitech devices show their connection, battery and firmware. Devices that could come next are in [#11](https://github.com/csmarvz/g-lite/issues/11).

## FAQ

**Can I use G-Lite and G HUB at the same time?**
Not well. Both control the same devices, so each would undo the other's changes. Stop G HUB while you use G-Lite: **Settings**, **Services** does it for you.

**Do I need to uninstall G HUB or Logitech Gaming Software?**
No. In **Settings**, **Services** lists G HUB, Logitech Gaming Software, Logi Options+ and the Logitech LampArray Service (which hands Logitech devices to Windows Dynamic Lighting), and shows which are running. **Stop** ends their apps, stops their Windows services and keeps them from starting with Windows; Windows asks for administrator rights once per click. **Start** puts everything back, and so can Task Manager (Startup apps) and Services, even without G-Lite. G HUB still opens if you start it yourself. See [docs/services.md](docs/services.md).

**What happens to my settings if I stop using G-Lite?**
Whatever you saved to a keyboard or mouse stays on it, and works without any app. Settings that aren't saved to the device (the keyboards G-Lite can't save to, the G560, the Litra) go back to the device's own when it restarts.

**What if a save goes wrong?**
G-Lite backs up what's on the device before every save and reads back everything it writes. If a save stops halfway, the device's screen offers to restore the backup. You can also restore any backup, or the factory profile, from **Backups**.

**Does it work with my device?**
Open G-Lite: if your device is listed with a screen of settings, yes. If it shows only its info, click **Report** and send the report in an issue, and it may be added.

## Get help

Open an [issue](https://github.com/csmarvz/g-lite/issues). Say what you did and what happened, and add the device's report (**Report** on its screen) and the lines from the log around that time (**Show logs**, in Settings).

## Your files

G-Lite has no installer. Everything it keeps is in plain text files you can open, copy or delete:

- **`settings.txt`**, next to `GLite.exe`: your presets and the one picked on each device, the lighting it sets again on each start, and your choices in Settings. If that folder can't be written to, it goes in `%LOCALAPPDATA%\GLite` instead.
- **`log.txt`**, next to `settings.txt`: what G-Lite did and when, like the devices it found, what it sent to them and updates. **Show logs**, in Settings, shows it, and **Enable logging** turns it off (on by default). When it reaches 512 KB, it becomes `log.old.txt` and a new one starts.
- **Backups**, in `%LOCALAPPDATA%\GLite\backups`: a copy of what was on your keyboard or mouse before each save, one folder per device. G-Lite keeps the first one and the last ten. **Backups** on a device's screen restores them.

To remove G-Lite, quit it from the tray, turn off **Run on startup** in Settings, and delete these files.

## Privacy

G-Lite never sends your data or how you use it anywhere. There are no accounts, no analytics and no tracking.

- A device report stays on your PC. It only leaves when you copy it and paste it somewhere yourself. **Open GitHub issue** opens a new issue in your browser with the report filled in, and nothing is sent until you submit it.
- The only time G-Lite goes online is to check GitHub for a new version, when it starts and once a day, and to download one. You can turn that off in Settings (**Check for updates automatically**).

## Project status

Beta. The devices marked Works have been tried on real hardware; everything else needs a try on the real device and a report. What changed in each version is in the [changelog](CHANGELOG.md).

## Contributing

Reports help the most, and need no code. To build G-Lite, add a device or send a pull request, see [CONTRIBUTING.md](CONTRIBUTING.md).

## Credits

- [logirgb](https://github.com/mevdschee/logirgb) by Maurits van der Schee. The G515 feature set the app copies, and the protocol notes and hardware logs in its `research` folder, including copies of Logitech's HID++ 2.0 feature documents (0x8040, 0x8070, 0x8071).
- [logirgb: Logitech G515 and G502 RGB on Linux](https://www.tqdev.com/2026-logirgb-logitech-g515-g502-rgb-linux/), the article introducing logirgb.
- [logitech-g515-onboard](https://github.com/federico-duppa/logitech-g515-onboard) by Federico De Malmayne Duppa. The onboard profile and file layout (0x8100/0x8101) used to make the lighting persist on the keyboard.
- [Solaar](https://github.com/pwr-Solaar/Solaar), [OpenRGB](https://github.com/CalcProgrammer1/OpenRGB) and [libratbag](https://github.com/libratbag/libratbag). Facts about the G915 (its ids, features, lighting clusters and effect parameters), receivers (Bolt pairing, how a HID++ 1.0 device answers, the G700's receiver and wireless ids) and onboard mouse profiles. No code is taken from them. See [docs/G815-G915.md](docs/G815-G915.md).
- Logitech's HID++ 2.0 feature specifications, shared publicly in the "hidpp20 public" folder linked from cvuchener's hidpp. Lighting (0x8070, 0x8071, 0x8081, 0x8040), DPI and report rate (0x2202, 0x8061), the wheel (0x2121, 0x2110), backlight (0x1982), Easy-Switch (0x1814, 0x1815), the Litra (0x1990) and the headset (0x8300, 0x8310). Facts only.
- [hidpp](https://github.com/cvuchener/hidpp) and [g500](https://github.com/cvuchener/g500) (GPL-3.0) by Clément Vuchener. The HID++ 1.0 mice: the G9x, G500, G500s, G700, G700s, G9 and G5's DPI units, profile layouts, memory and write rules. Facts only, no code. See [docs/G9x.md](docs/G9x.md).
- [g502-hub](https://github.com/Ahmedxsaad/g502-hub) (GPL-3.0). The G502 HERO: profile format 2, its factory button bindings and button slots. Facts only, no code.
- [litra-rs](https://github.com/timrogers/litra-rs) (MIT) by Tim Rogers. The Litra lights' commands and ids. See [docs/Litra.md](docs/Litra.md).
- [lumen](https://github.com/orhunakkan/lumen) (MIT) by Orhun Akkan. How the Yeti Orb's light is set. See [docs/microphones.md](docs/microphones.md).
- [yeti-gx-linux](https://github.com/hicham-bouchikhi/yeti-gx-linux) (MIT) by Hicham Bouchikhi. The Yeti GX's microphone settings (0x8370) and mute event. See [docs/microphones.md](docs/microphones.md).
- The Linux kernel's HID drivers (`hid-lg`, `xpad`, `hid-ids.h`) and the "hid: Support for Litra Glow" patch (GPL-2.0), and [SDL_GameControllerDB](https://github.com/gabomdq/SDL_GameControllerDB). Gamepad ids and names, and the Litra's events. Facts only. See [docs/gamepads.md](docs/gamepads.md).
- [new-lg4ff](https://github.com/berarma/new-lg4ff) (GPL-2.0), [SDL](https://github.com/libsdl-org/SDL) (zlib), [OpenGHub](https://github.com/Slyvan25/OpenGHub) (MIT), [g29-mac](https://github.com/karrvel/g29-mac) (MIT) and others: the G29's modes, input report and commands. Facts only. See [docs/research/g29.md](docs/research/g29.md).
- [LibreHub](https://github.com/CharlExMachina/LibreHub) by CharlExMachina. The A50 X's protocol, byte by byte, from a real one. Facts only (it has no licence). [AstroBar](https://github.com/nichtlegacy/AstroBar) (MIT) by nichtlegacy, [a50x-balance-lock](https://github.com/pabloski2300/a50x-balance-lock) (MIT), [dockcue](https://github.com/ugurozdagli/dockcue) (MIT) and [astro-a50x-media-pause](https://github.com/alkitect/astro-a50x-media-pause) (MIT): the A50 X's battery, mix and dock state. [HeadsetControl](https://github.com/Sapd/HeadsetControl) by Sapd and its contributors: the A50 Gen 5's indexes and its equalizer write, tried on a real one. Facts only (GPL). [HeadsetControlA50Gui](https://github.com/lluiseduardo-silva/HeadsetControlA50Gui) by lluiseduardo-silva: the Gen 5's events. Facts only (no licence). See [docs/research/a50x.md](docs/research/a50x.md).
- [astro-a30-port](https://github.com/Dougsty/astro-a30-port) by Dougsty: the A30's dongle and features, from a real one. Facts only (it has no licence). [AstroA30Tray](https://github.com/shinkyn/AstroA30Tray) (MIT) by shinkyn: its battery and turning off. See [docs/research/a30.md](docs/research/a30.md).
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) and [Solaar](https://github.com/pwr-Solaar/Solaar) and their contributors: the PRO X 2 LIGHTSPEED's Centurion bridge, its battery, sidetone, auto sleep and onboard equalizer with its coefficients, and Solaar's dump of a real one. Facts only (GPL). See [docs/research/prox2.md](docs/research/prox2.md).
- [HeadsetLink](https://github.com/JOCKER3201/headsetlink) (MIT) by JOCKER3201: the G522's frames and features, from a real one; with HeadsetControl and Solaar above. See [docs/research/g522.md](docs/research/g522.md).
- [TaskbarVitals](https://github.com/symNistaken/TaskbarVitals) (GPL-3.0) by symNistaken, [logitech-g735-openrgb](https://github.com/hieulekmt111-cyber/logitech-g735-openrgb) (GPL-2.0-or-later) by hieulekmt111-cyber, [Wireless-Device-Battery-Monitor](https://github.com/ferloom/Wireless-Device-Battery-Monitor) (GPL-3.0) by ferloom and [battery-hub](https://github.com/battery-hub/battery-hub) (MIT): the G735's frames, battery and live colours. Facts only. See [docs/research/g735.md](docs/research/g735.md).
- [control-logitech](https://github.com/Danix502/control-logitech) (MIT) by Danix502: the G733's battery curve, and a call that restarts a G815. See [docs/research/dvize.md](docs/research/dvize.md) and [docs/G815-G915.md](docs/G815-G915.md).
- [g321-studio](https://github.com/gleyssonsc/g321-studio) (MIT) by gleyssonsc, [Logitech-G321](https://github.com/0707soo/Logitech-G321) by 0707soo (it has no licence, facts only), [g321-bateria-linux](https://github.com/viindeel/g321-bateria-linux) (MIT) by viindeel and Wireless-Device-Battery-Monitor above: the G321's battery. See [docs/research/g321.md](docs/research/g321.md).
- [Lghub](https://github.com/HolyJoey/Lghub) (MIT), G HUB reverse-engineered for Linux. How G HUB talks to Logitech G headsets, mice, keyboards and other devices, over USB, LIGHTSPEED, Unifying, Bolt and Bluetooth. G HUB's key-to-LED table for the G915's logo, G keys and media keys comes from it.
- [logi-cli](https://github.com/meech-io/logi-cli) (MIT) by Dimitri Brooks and [OpenLogi](https://github.com/AprilNEA/OpenLogi). The newer mice: 0x2202 DPI, 0x8061 report rate and where the DPI stages sit in their onboard profile.
- [Featherweight](https://github.com/Ad1FPS/Featherweight) (MIT) and [logitech-onboard-memory](https://github.com/marco-vrinssen/logitech-onboard-memory) (MIT). Profile format 7 and how to write it, on a PRO X SUPERLIGHT 2 and a PRO X 2 DEX.
- [Logitech-PRO-X2-SUPERSTRIKE-Linux-haptics-actuation-control-](https://github.com/kazehana99k/Logitech-PRO-X2-SUPERSTRIKE-Linux-haptics-actuation-control-) (MIT) by kazehana99k, [superstrike-tray](https://github.com/BuckanovNikita/superstrike-tray) (MIT), [superstrike-studio](https://github.com/Adhamura/superstrike-studio) (MIT) and [linux-superstrike](https://github.com/mclol0/linux-superstrike) (MIT). The SUPERSTRIKE's clicks (0x1B0C) and where its profile keeps them; facts only from [logitech-superstrike-pro-x2-controller](https://github.com/xatuke/logitech-superstrike-pro-x2-controller) (GPL-2.0) and [maxwin](https://github.com/pedrolopesuk/maxwin). See [docs/superstrike.md](docs/superstrike.md).
- [GFlick](https://github.com/R4ULtv/gflick) (MIT) by Raul Carini and [onboard-lite](https://github.com/ZhichenJin/onboard-lite) (MIT). Profile format 4 on the original PRO X SUPERLIGHT, written and read back on the mouse.
- libratbag's G600 driver and [g600prog](https://github.com/tulth/g600prog) (MIT). The G600's feature reports.
- [PeriHub](https://github.com/hex-dump/perihub) (MIT). The G300's profile reports and how to save them, tried on a real G300; and many HID++ facts (`docs/research/more-references.md`).
- [G316X](https://github.com/OnlyTegra/G316X) (MIT) by OnlyTegra and [g316x-signalrgb-plugin](https://github.com/purrk0t/g316x-signalrgb-plugin) (MIT) by purrk0t: the G316 X 98's key and light bar ids. [signalrgb-logitech-g316-x98](https://github.com/cyb3rgull/signalrgb-logitech-g316-x98) by cyb3rgull, which has the same light bar ids: facts only (it has no licence). See [docs/G316X.md](docs/G316X.md).
- [G-Helper](https://github.com/seerge/g-helper), the model for the look and feel of the tray panel.

## License

MIT. See [LICENSE](LICENSE).

G-Lite isn't affiliated with Logitech. Logitech and its product names are trademarks of Logitech.
