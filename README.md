# G-Lite

A small Windows app that controls the lighting, DPI and other settings of Logitech G keyboards, mice, headsets and lights, without G HUB. One file, nothing to install, and next to no CPU when idle. It can also stop G HUB, Logitech Gaming Software and Logi Options+, so they don't undo your settings, and start them again.

[![Download beta version](https://img.shields.io/badge/Download-beta%20version-2ea44f?style=for-the-badge)](https://github.com/csmarvz/g-lite/releases/latest)

> [!WARNING]
> **G-Lite is experimental.** It writes to your device's onboard memory. It never touches the factory profile, checks every write and backs up what's on a device before each save, but it has only been tested on a few devices. Use it at your own risk.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
  <img src="docs/screenshot-light.png" alt="G-Lite showing a G515 TKL with the Wave effect, and the other devices in the sidebar" width="900">
</picture>

## How to use

You need Windows 10 (version 1903 or later) or Windows 11.

1. Quit G HUB, and stop it from starting with Windows. Both apps control the same devices and would undo each other's changes. G-Lite's Settings can do it for you: Services lists G HUB, Logitech Gaming Software, Logi Options+ and the LampArray service, with Stop and Start.
2. On Windows 11, turn off **Dynamic Lighting** (Settings > Personalization > Dynamic Lighting), for the same reason. G-Lite warns you if it's on.
3. Download `GLite.exe` from the [latest release](https://github.com/csmarvz/g-lite/releases/latest) and double-click it.
4. G-Lite finds your Logitech G devices and lists them on the left. Click one to change its settings.
5. Click **Save to keyboard** or **Save to mouse** to keep your changes on the device.
6. To go back to the factory settings, or to an earlier save, use **Backups** at the top of a keyboard or mouse screen.

G-Lite is code-signed from 0.1.18-beta, with a [Certum](https://www.certum.eu) open-source certificate. Windows may still say it protected your PC while the certificate is new: click **More info**, then **Run anyway**. To check that your copy is the one GitHub built, run `Get-FileHash GLite.exe` in PowerShell and compare the result with `checksums.txt` on the release page.

**How long your changes last.** The line at the bottom of each screen tells you. There are three cases:

- **Saved to the device** (the G515 and mice, with **Save to keyboard** or **Save to mouse**): stays on the device, even without G-Lite or on another PC.
- **Set on the device, not saved** (the G915, G915 TKL and G815 until you save, the G213, G413, G512 X 75, G510, G19 and the other keyboards G-Lite can't save to, the G560, the Litra colours): stays until the device sleeps or turns off. G-Lite sets it again when it starts.
- **Run by G-Lite** (the effects marked Stream: Screen, and on keyboards with per-key lighting Starlight, Echo, Audio, Rain, Fire and Aurora; Audio on the older keyboards; the G510's and G19's Breathe and Cycle; the Litra's Breathe, Cycle and Wave): keeps going while G-Lite runs, in the tray too, and stops if you quit it.

The preset you picked on each device is picked again when G-Lite starts, and set on the device if it no longer has it, like a G515 or mouse whose preset wasn't saved to it.

## Supported devices

### Keyboards

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G915 TKL | LIGHTSPEED receiver | Works | Lighting effects, colour, speed, direction, brightness, the Screen effect, idle dimming and turn-off, profiles, and saving to the keyboard's onboard profile, with backups. Experimental, not tried yet: F1–F12 (its G keys) set to a key, a media key, a mouse click or nothing, and the keys Game mode turns off. See [docs/G815-G915.md](docs/G815-G915.md). |
| G213 | USB | Works | Off, Static, Breathe, Cycle and Wave on the whole keyboard, Off and Static on each of its five areas, with colour, speed, direction and brightness, a live key picture, and profiles. The keyboard can't store lighting (G HUB can't either), so G-Lite sets it again at each start. See [docs/G213.md](docs/G213.md). |
| G815 | USB | Works | Lighting effects, colour, speed, direction, its five brightness levels, the Screen effect, profiles, and saving to the keyboard's onboard profiles, with backups. M1–M3 switch the profile from G-Lite and are followed when pressed, as is the brightness key. G1–G5 can be set to a key, a media key, a mouse click, an onboard macro or nothing, and the factory profile restored. Pick the keys the Game mode key turns off. See [docs/G815-G915.md](docs/G815-G915.md). |
| G413 | USB | Works | Off, Static and Breathe with brightness (one colour: G-Lite's brightness works within the keyboard's own level, Fn+F7), speed and profiles, an Audio effect (the lighting follows the PC's sound), a live key picture, and the Game mode keys. The keyboard's lighting is set again at each start. See [docs/G413.md](docs/G413.md). |
| G515 LIGHTSPEED TKL | LIGHTSPEED receiver or USB | Works | Lighting effects, colour, speed, direction, brightness, idle dimming and turn-off, profiles, saving to the keyboard, backups and restoring them, factory reset, key bindings and onboard macros, and the keys Game mode turns off (Windows and Menu too, if you pick them) |
| G512 X 75 | USB | Partial | Lighting effects, colour, speed, direction, brightness, the Screen effect, the live effects and profiles, on the keys and the light bar, together or each with its own effect. Experimental: the keys Game mode turns off, and the actuation point for all keys and Rapid Trigger, live (untried). Not yet: saving to the keyboard, and the knobs. See [docs/G512X.md](docs/G512X.md). |
| G512, G513, G PRO keyboard, G810, G910, G410 and other older G keyboards | USB | Untested | Off, Static, Breathe and Cycle with colour, speed and brightness, on all zones or each one (keys, logo), and profiles. An Audio effect (the lighting follows the PC's sound). A key picture on the G512, G513, G PRO keyboard, G810, G910 and G410, and with it, experimental: G-Lite's live effects drawn key by key (Starlight, Echo, Audio, Rain, Fire, Aurora) where the keyboard has per-key colours, and the keys Game mode turns off where it has Game mode. Wave where the keyboard lists it. Not saved to the keyboard. Not yet: per-key colours of your own. See [docs/keyboards-8070.md](docs/keyboards-8070.md). |
| G915 | LIGHTSPEED receiver | Untested | The same as the G915 TKL, with G1–G5 in place of F1–F12 for the bindings, and onboard macros on G1–G5, experimental. |
| G515 RAPID TKL | USB | Works | Lighting effects, colour, speed, direction, brightness, the Screen and live effects, and profiles. Its onboard profiles (FN+F2 to F4) as P1, P2…: picked from G-Lite and followed when picked on the keyboard, each with its actuation and Rapid Trigger. Saving the lighting into the running profile, with backups. The actuation point for all keys, Rapid Trigger and its distance, live and saved into the running profile. Confirmed by a user. See [docs/G515-RAPID.md](docs/G515-RAPID.md). |
| PRO X TKL RAPID | USB | Untested | The same as the G515 RAPID TKL, saving included, with an actuation point up to 4.0 mm. The key picture is the G515's. See [docs/G515-RAPID.md](docs/G515-RAPID.md). |
| G915 X, G713, G715, PRO X TKL, PRO X 60, G512 X 98 and other newer G keyboards | LIGHTSPEED receiver or USB | Untested | Lighting effects, colour, speed, direction, brightness, the Screen effect and profiles. Not saved to the keyboard, except on the G915 X and G915 X TKL: Save writes the lighting and idle times into the profile they run (untried on a real one). The key picture is picked from the keyboard's name (TKL, 60%, 75%, full size) and may not match, except on the G915 X and G915 X TKL, which have their own (G1–G9, the media keys, the logo); picking their Game mode keys is experimental. See [docs/G915X.md](docs/G915X.md). |
| G510 and G510s | USB | Untested | Backlight Off, Static, Breathe and Cycle, with colour, brightness and speed, and profiles, on a picture of the keyboard. M1–M3 each have their own lighting: pick one in G-Lite and its M key lights. Bindings for G1–G18 in each M set (clicks, keystrokes, media keys), sent by G-Lite while it runs; the keyboard's M keys switch the set. The Game mode switch's state. Breathe and Cycle are run by G-Lite, so they stop when it quits. Not saved to the keyboard. Not yet: the LCD. See [docs/G510.md](docs/G510.md). |
| G19 and G19s | USB | Untested | The same as the G510, with G1–G12 for the bindings. A G key left on Default types its F key, as the G19 does without Logitech software; Disabled makes it do nothing, and G-Lite hides that F key for the keys it acts on. The LCD is left out. |

### Mice

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G305 LIGHTSPEED | LIGHTSPEED receiver | Works | DPI and DPI stage, lighting of the status light, report rate, profiles, saving to the mouse (the first save adds a profile next to the factory one), backups and restoring them, factory profile |
| G Pro Wireless | LIGHTSPEED receiver | Works | DPI and DPI stage, logo lighting, report rate, profiles, saving to the mouse, backups and restoring them, factory profile |
| G9x Laser Mouse | USB | Works | DPI and DPI stage, colour (Off and Static), report rate, profiles and switching between them, button bindings, saving to the mouse, backups and restoring them. See [docs/G9x.md](docs/G9x.md). |
| G502 LIGHTSPEED | LIGHTSPEED receiver | Partial | DPI and DPI stage, lighting (both zones get the same effect), report rate, profiles, saving to the mouse, backups and restoring them, factory profile, invert scrolling, what each button does. |
| G502 HERO | USB | Works | DPI and DPI stage, lighting, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, what each button does. Confirmed on a real one by a user (lighting, bindings, DPI stages saved and kept after a replug). |
| G303 and G502 Proteus Spectrum | USB | Untested | The same as the G502 HERO, whose profiles they share. Built from the protocol notes of libratbag, Solaar and g502-hub. |
| G502 (Proteus Core, the original) | USB | Partial | DPI and DPI stage, report rate, its three profiles, saving to the mouse, backups and restoring them, factory profile, what each button does, the logo (off, static or breathing, live only). The DPI and profile lights stay the mouse's. See [docs/G502.md](docs/G502.md). |
| PRO X SUPERLIGHT 2, PRO X 2 DEX, PRO X 2, G502 X and other newer G mice | LIGHTSPEED receiver or USB | Untested | DPI, switching between the DPI stages saved on the mouse, the report rate up to 8000 Hz, and the buttons. On the SUPERLIGHT 2, the DEX and other mice with profile format 6, 7 or 8: saving the DPI stages, report rate and buttons to the mouse, with backups, and restoring the factory profile. On the PRO X3 SUPERSTRIKE, the clicks' actuation point, rapid trigger and haptics, live and saved ([docs/superstrike.md](docs/superstrike.md)). Some of these mice only accept their saved DPI stages. See [docs/newer-mice.md](docs/newer-mice.md). |
| PRO X2 SUPERSTRIKE | LIGHTSPEED receiver or USB | Works | DPI stages, report rate up to 8000 Hz, buttons, the clicks' actuation point, rapid trigger and haptics ([docs/superstrike.md](docs/superstrike.md)), saving to the mouse, backups, factory profile |
| G305 X SUPERLIGHT | LIGHTSPEED receiver | Works | DPI stages, report rate up to 8000 Hz, profiles, buttons, lighting, saving them to the mouse with backups, factory profile. Built from a user's report and confirmed by them, its lighting saved too. See [docs/newer-mice.md](docs/newer-mice.md). |
| G604 LIGHTSPEED | LIGHTSPEED receiver | Untested | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, invert scrolling, what each of its 15 buttons does. Its one light zone is offered, but which light it drives isn't known yet. Built from a user's report. See [docs/G604.md](docs/G604.md). |
| G903 and G903 HERO | LIGHTSPEED receiver, POWERPLAY or USB | Untested | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, lighting (saved to the mouse too), what each of its 12 buttons does, invert scrolling on the HERO. The G903 built from a user's report, the HERO from Solaar's and PeriHub's notes. |
| PRO X SUPERLIGHT (the first one) | LIGHTSPEED receiver or USB | Works | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, what each button does. Its lighting record is kept as it is. See [docs/newer-mice.md](docs/newer-mice.md#format-4-the-original-pro-x-superlight). |
| G502 X PLUS | LIGHTSPEED receiver or USB | Untested | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, what each button does. Lighting with its factory effects, saved to the mouse too, untried on one. Saving needs the firmware with profile format 5: after a firmware update that moves it to format 10, G-Lite only reads it. Built from OMM's profile layouts and GOMM; PeriHub saved a DPI stage on a real one the same way (its issue #149). See [docs/newer-mice.md](docs/newer-mice.md#format-5-the-g502-x-plus). |
| G705 | LIGHTSPEED receiver, Bluetooth or USB | Works | DPI and DPI stage, report rate, saving to the mouse, backups and restoring them, factory profile, what each button does, lighting (Static, Breathe, Cycle and Immerse, each of its four LEDs live) saved in the profile, the shutdown effect, when the lights dim and go off. Built from a report and tried on a real one. See [docs/newer-mice.md](docs/newer-mice.md#format-5-the-g502-x-plus). |
| G203 (Prodigy and LIGHTSYNC), G102 | USB | Untested | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, lighting (saved to the mouse, but for a colour of its own on each of the LIGHTSYNC's three LEDs, live only), and the startup effect and demo at startup turned off on the mouse. See [docs/G203.md](docs/G203.md). |
| G300, G300s | USB | Untested | The active profile's DPI levels (250 to 2500), report rate, colour (eight) and buttons, saved to the mouse with backups. Nothing changes until you save. Built from PeriHub, which saved on a G300. See [docs/G300.md](docs/G300.md). |
| G600 | USB | Untested | The active mode's DPI levels (200 to 8200), report rate, lighting, DPI Shift and 20 buttons, saved to the mouse with backups. Nothing changes until you save. See [docs/G600.md](docs/G600.md). |
| G500 and G500s | USB | Untested | DPI and DPI stage (up to 8200 on the G500s), report rate, profiles and switching between them, button bindings (named Button 4 to 13 until a report tells which is which), saving to the mouse, backups and restoring them. They save like the G9x. See [docs/G9x.md](docs/G9x.md). |
| G5, G9, G700 and G700s | USB | Untested | DPI (from the G5's four settings, the G9's 200–3200, or 200–5700 / 8200 on the G700 and G700s), report rate and the G9's colour, set while G-Lite runs. Not saved to the mouse, except on the G9 (tried on a real one) and the G700 and G700s on their cable (untried): Save to mouse writes the DPI stages, report rate, buttons and the G9's colour into the profile it runs, and its profiles can be switched. The G700 and G700s on their cable or through their receiver, which stays live only. See [docs/G9x.md](docs/G9x.md). |

**G-Shift** (the G-Shift toggle in Bindings, and when binding a macro): a second set of bindings, used while the button or key bound to G-Shift is held. On the G815, G915 and G915 TKL, and on the mice above that G-Lite saves profiles to, except the G300 and the G9x family (G5, G9, G9x, G500, G500s, G700 and G700s). On the G502 X and G502 X PLUS, for the wheel too. Tried on a G Pro Wireless, experimental on the others. See [docs/g-shift.md](docs/g-shift.md).

**Onboard macros** (the Onboard macros button on the mouse's or keyboard's screen): make, record and edit macros, and save them to a button, on the mice above that G-Lite saves profiles to, except the G300 and G600, and to the G815's G1–G5 (tried on a real one). Experimental on the G915's G1–G5: nobody has saved a macro to one yet, so after saving one, press the key and tell us in an issue whether it played. Recording takes keys with any of Ctrl, Shift, Alt and Win (Ctrl + Shift + S), clicks and the wheel, with a modifier too (Ctrl + Scroll down). Tried on a G Pro Wireless, the original G502, a G705 and a G9 (whose macros LGS saved show too). Experimental on the G9x, G500, G500s, G700 and G700s, which keep theirs the G9's way. Experimental on the newer mice (profile format 6, 7 or 8: the PRO X SUPERLIGHT 2, the PRO X 2 and PRO X 2 DEX mice, the PRO X2 SUPERSTRIKE, the G305 X SUPERLIGHT and others): nobody has seen a macro play on these yet, so after saving one, press the button and tell us in an issue whether it played. See [docs/macros-plan.md](docs/macros-plan.md).

### Headsets

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| PRO X Wireless | Its own LIGHTSPEED receiver | Works | Sidetone, turning off when idle, battery, profiles. Equalizer: experimental. |
| G733 | Its own LIGHTSPEED receiver | Works | Lighting (every zone at once), sidetone, turning off when idle, battery, profiles. Equalizer: experimental. Confirmed by a user. |
| A50 X, A50 Gen 5 | Its base station, USB | Untested | Volume, the game and voice mix, sidetone, headset tones, the microphone's noise gate, the headphones' and microphone's equalizers, the base station's light, turning off when idle, battery, profiles. See [docs/research/a50x.md](docs/research/a50x.md). |
| PRO X 2 LIGHTSPEED (USB 0AF7) | Its own LIGHTSPEED receiver | Works | Sidetone, the equalizer (five bands, G HUB's presets), turning off when idle, battery, profiles. See [docs/research/prox2.md](docs/research/prox2.md). |
| G735, G522 and other G headsets | USB | Report only | Listed in the sidebar so a report can be sent. Nothing can be changed yet. |

### Speakers and POWERPLAY

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| G560 Gaming Speaker | USB | Works | Lighting effects, colour, speed, brightness and profiles, on all four zones or each one (bottom left, bottom right, top left, top right), on a picture of the speakers, and the Screen effect. Not saved to the speaker. Not yet: the audio visualizer effect, the equalizer. See [docs/G560.md](docs/G560.md). |
| POWERPLAY (the mat, on its receiver) | LIGHTSPEED receiver | Works | The logo's lighting: Off, Static, Cycle and Breathe, colour, brightness and speed, set live and set again when G-Lite starts. Its startup effect is shown; switching it is untried. Not yet: turning charging off. |

### Lights

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| Litra Beam LX, Beam and Glow | USB | Untested | Front light on and off, brightness and colour temperature. On the Beam LX, the back light: on and off, brightness, Static, Breathe, Cycle, Wave and the Screen effect, with a colour for all seven zones or each one, and a live picture of the light. Profiles. See [docs/Litra.md](docs/Litra.md). |

### Microphones

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| Yeti Orb | USB | Untested | The light: Off, Static, Breathe and Cycle, and voice effects that follow your voice (brightness, a colour from quiet to loud, a meter across its four light zones). Set again when G-Lite starts. See [docs/microphones.md](docs/microphones.md). |
| Yeti GX | USB | Untested | Mute, gain and Smart Audio Lock, and the light as on the Yeti Orb. See [docs/microphones.md](docs/microphones.md). |

**Works** means tried on the real device. **Partial** means tried on the real device, with some of its features not done yet. **Untested** means built from documentation and reports, and not yet tried on the real device. Devices that aren't saved to are set again by G-Lite each time it starts.

### Other Logitech devices

| Device | Connection | Status | What G-Lite can do |
|---|---|---|---|
| MX Mechanical Mini | Bluetooth or Bolt receiver | Works | The backlight: on and off, automatic or a level from 0 (off) to 7, its effects (Static, Contrast, Breathing, Waves, Reaction, Random), how long before it fades, and battery saving, on a picture of the keyboard (with ISO's Enter when its layout is ISO). F1–F12 as media keys or standard keys, turning off Caps Lock, Scroll Lock, Insert or the Windows key, and Easy-Switch with each computer's name. Levels and automatic need firmware 72.03 or later (Logi Options+ updates it). Tried on a real keyboard over Bluetooth; battery saving not tried yet. |
| MX Master, MX Anywhere, MX Keys, MX Mechanical, Craft, Signature M650, K380s, MX Creative Keypad and other Logitech devices | Bolt or Unifying receiver, or USB | Untested | Pointer speed, SmartShift and the wheel's mode, inverted scrolling, the thumb wheel's direction, a mouse's buttons swapped among those it allows, the backlight and its effects, brightness, F1–F12 as media keys, turning off keys, the Craft's crown, layout and key assignments, and switching computers (Easy-Switch), when the device has them. The MX Keys S, the MX Mechanical, the Craft and the K380s get a picture of their keys, like the MX Mechanical Mini; F1–F12 as media keys was tried on a real MX Keys S. G-Lite sets your changes again when the device comes back. Shortcuts and apps on buttons, gestures and per-app settings stay in Logi Options+. See [docs/other-devices.md](docs/other-devices.md). |

Logitech devices with none of these settings show up in the sidebar with their connection, battery and firmware. Devices that could come next are listed in [#11](https://github.com/csmarvz/g-lite/issues/11).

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
- [LibreHub](https://github.com/CharlExMachina/LibreHub) by CharlExMachina. The A50 X's protocol, byte by byte, from a real one. Facts only (it has no licence). [AstroBar](https://github.com/nichtlegacy/AstroBar) (MIT) by nichtlegacy, [a50x-balance-lock](https://github.com/pabloski2300/a50x-balance-lock) (MIT), [dockcue](https://github.com/ugurozdagli/dockcue) (MIT) and [astro-a50x-media-pause](https://github.com/alkitect/astro-a50x-media-pause) (MIT): the A50 X's battery, mix and dock state. [HeadsetControl](https://github.com/Sapd/HeadsetControl) by Sapd and its contributors: the A50 Gen 5's indexes and its equalizer write, tried on a real one. Facts only (GPL). [HeadsetControlA50Gui](https://github.com/lluiseduardo-silva/HeadsetControlA50Gui) by lluiseduardo-silva: the Gen 5's events. Facts only (no licence). See [docs/research/a50x.md](docs/research/a50x.md).
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) and [Solaar](https://github.com/pwr-Solaar/Solaar) and their contributors: the PRO X 2 LIGHTSPEED's Centurion bridge, its battery, sidetone, auto sleep and onboard equalizer with its coefficients, and Solaar's dump of a real one. Facts only (GPL). See [docs/research/prox2.md](docs/research/prox2.md).
- [Lghub](https://github.com/HolyJoey/Lghub) (MIT), G HUB reverse-engineered for Linux. How G HUB talks to Logitech G headsets, mice, keyboards and other devices, over USB, LIGHTSPEED, Unifying, Bolt and Bluetooth. G HUB's key-to-LED table for the G915's logo, G keys and media keys comes from it.
- [logi-cli](https://github.com/meech-io/logi-cli) (MIT) by Dimitri Brooks and [OpenLogi](https://github.com/AprilNEA/OpenLogi). The newer mice: 0x2202 DPI, 0x8061 report rate and where the DPI stages sit in their onboard profile.
- [Featherweight](https://github.com/Ad1FPS/Featherweight) (MIT) and [logitech-onboard-memory](https://github.com/marco-vrinssen/logitech-onboard-memory) (MIT). Profile format 7 and how to write it, on a PRO X SUPERLIGHT 2 and a PRO X 2 DEX.
- [Logitech-PRO-X2-SUPERSTRIKE-Linux-haptics-actuation-control-](https://github.com/kazehana99k/Logitech-PRO-X2-SUPERSTRIKE-Linux-haptics-actuation-control-) (MIT) by kazehana99k, [superstrike-tray](https://github.com/BuckanovNikita/superstrike-tray) (MIT), [superstrike-studio](https://github.com/Adhamura/superstrike-studio) (MIT) and [linux-superstrike](https://github.com/mclol0/linux-superstrike) (MIT). The SUPERSTRIKE's clicks (0x1B0C) and where its profile keeps them; facts only from [logitech-superstrike-pro-x2-controller](https://github.com/xatuke/logitech-superstrike-pro-x2-controller) (GPL-2.0) and [maxwin](https://github.com/pedrolopesuk/maxwin). See [docs/superstrike.md](docs/superstrike.md).
- [GFlick](https://github.com/R4ULtv/gflick) (MIT) by Raul Carini and [onboard-lite](https://github.com/ZhichenJin/onboard-lite) (MIT). Profile format 4 on the original PRO X SUPERLIGHT, written and read back on the mouse.
- libratbag's G600 driver and [g600prog](https://github.com/tulth/g600prog) (MIT). The G600's feature reports.
- [PeriHub](https://github.com/hex-dump/perihub) (MIT). The G300's profile reports and how to save them, tried on a real G300; and many HID++ facts (`docs/research/more-references.md`).
- [G-Helper](https://github.com/seerge/g-helper), the model for the look and feel of the tray panel.

## License

MIT. See [LICENSE](LICENSE).

G-Lite isn't made, endorsed or supported by Logitech. Logitech, Logitech G, G HUB, LIGHTSPEED and Litra are trademarks of Logitech.
