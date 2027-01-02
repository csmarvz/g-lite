# Changelog

## [Unreleased]

### Added

- PRO X TKL LIGHTSPEED: saving to the keyboard, experimental: its lighting and idle times, bindings for F1 to F12, and the report rate, after a backup. Untested with G-Lite; its profile's layout comes from OpenMouse's keyboard-protocol, which saved F12 and the rate on a real one, and CarlosMatheus's macos-utilities, which saved a static colour (#74).
- G715: the same, with G-Shift, experimental. Untested with G-Lite; its profile's layout comes from catpuriel's G715Customizer, Lares and a log in piper#1123.
- G321 LIGHTSPEED: its battery, in the device list, its info and the tray. Untested with G-Lite; the read comes from g321-studio, Logitech-G321, g321-bateria-linux and Wireless-Device-Battery-Monitor, each used with a real one (#72).

### Changed

- The log says when a headset stops and starts answering behind its dongle.
- Less CPU and memory with the window open: a device's picture is drawn again only when it changes (a still one was drawn 30 times a second), and `settings.txt` is read again only once it changed.
- Device reports list the effects a device has for all its lights at once.
- G515: Pulsar Point shows on the keyboard as soon as it's picked, not only once saved.
- PRO X TKL LIGHTSPEED and G715: the Brightness slider stops at the levels the keyboard keeps (0, 12, 25, 50 and 100%).

### Fixed

- G915, G915 TKL and G815: a saved Dim to no longer reads back about 1% lower each time, which could make a preset show as not saved.
- Battery of the mice and keyboards that give only a voltage (G502 LIGHTSPEED, G Pro Wireless, G703, G915): it read too high when low, about 35% at 20%. The curve is Solaar's.
- G533, G535, G733, G933, G935 and PRO X Wireless headsets: switched off, no longer shown at 0%; switched on again, the battery comes back and the screen is read again; full on the cable shows 100%. Found in DviZe.Logitech (#80).
- MX Master, Craft and others with the older battery feature: a level they don't give while charging no longer shows as 0%, and charged shows 100%.
- PRO X 2 LIGHTSPEED, G522 and G735: a screen opened while the headset was off is read once it's on.
- Headsets: a preset picked before is sent once the headset is on, when it was off as G-Lite started.
- Battery: a device that answers 0% but gives a level (a PRO X TKL did, nearly empty) shows the battery icon at that level, without a percentage, instead of 0% (#73). A tray battery icon set to a number shows a rough one.
- G815: a device report no longer asks for the custom effects kept on the keyboard, a call that can restart it according to control-logitech (#84). In reports since 0.1.32.
- G733 (USB 0AB5): the battery read too high when low, 27% where G HUB shows 7%. It now uses G HUB's curve, from control-logitech (#85).
- Keyboards: the Screen and live effects no longer stop for good when opening the keyboard fails, by @trevoedwards (#70). The G515's check that its lighting is still held works again after that too, once G-Lite next takes the lighting (a change to it, or unlocking the screen).

## [0.1.34-beta] - 2026-12-31

### Added

- G515 RAPID TKL and PRO X TKL RAPID (live and saved), G512 X 75 (live): Per key in the Analog view gives the keys you click on the picture, or press after Add, their own actuation point, Rapid Trigger and distance, and shows those G HUB saved. Untested on a real one; which key is which comes from @wow-ai-awesome's G HUB test (#71).

### Fixed

- Game view: on a Windows keyboard layout that isn't US, Add took the key at another place (Z for Y on QWERTZ, A for Q on AZERTY) or none, and the key left of Enter on an ISO keyboard couldn't be added. After adding a key, Tab no longer gets stuck.

## [0.1.33-beta] - 2026-12-30

### Changed

- ASTRO A30: works on a real one, thanks to @felipepastorecosta's sixth report (#60). Its settings and battery are read when G-Lite starts, its screen opens or the headset is turned on, instead of waiting for it to say them. Turn off after is still untested.

### Fixed

- ASTRO A30: after its dongle was unplugged and plugged back in quickly, its screen could go on showing old settings.
- ASTRO A30: Revert no longer brings back older values than those the headset said.

## [0.1.32-beta] - 2026-12-30

### Added

- G304 X LIGHTSPEED, also sold as the G305 X LIGHTSPEED: the Bindings view names its side and DPI buttons, rather than Button 4 to 6 (untested, #64). Its facts are from [Logi-Mouse](https://github.com/AeroCrafter/Logi-Mouse) and a [PeriHub report](https://github.com/hex-dump/perihub/issues/353).
- **G735** (untested, a report from a real one helps), through its receiver: battery, lighting on its two zones while G-Lite runs, and sidetone and Turn off after if the headset answers for them; its report lists its features and equalizers (#55). Built from [TaskbarVitals](https://github.com/symNistaken/TaskbarVitals), [logitech-g735-openrgb](https://github.com/hieulekmt111-cyber/logitech-g735-openrgb) and [battery-hub](https://github.com/battery-hub/battery-hub)'s facts.
- **G710 and G710+** (untested, a report from a real one helps): brightness of WASD and the arrow keys and of the other keys, following the keyboard's own light buttons, bindings for G1 to G6 in each of M1 to M3, sent by G-Lite while it runs, and the Game mode state (#63). Built from [g710-keys](https://github.com/kelno/g710-keys)' facts, checked against other projects and Logitech Gaming Software ([sources](docs/research/g710.md#sources)).
- **G502 X PLUS: Each LED saved to the mouse** (experimental, untested on a real one), on its cable: the colors go in one of the mouse's six slots for light effects, which the profile then plays without G-Lite. Effects from other programs are never replaced (#54). Built from [g502x-onboard-rgb](https://github.com/itsNintu/g502x-onboard-rgb) and [g515-konfigurator](https://github.com/werty1st/g515-konfigurator)'s facts.
- Reports list the custom light effects kept on a G502 X PLUS, or on a keyboard that has them: which slots are used and their names (#54). Read as [g502x-onboard-rgb](https://github.com/itsNintu/g502x-onboard-rgb) does.
- ASTRO A30 (untested): Turn off after (Never, 15, 30 or 60 minutes), which can be changed once the headset answers with it; asked for by @felipepastorecosta (#60).

### Changed

- Headsets: Test sidetone runs until you press Stop or leave the screen, not for 30 s.
- ASTRO A30 (experimental): the volume, mix, sidetone, noise gate and equalizer are sent the way G HUB addresses a G735, whose dongle looks the same, because the way used so far changed nothing on @felipepastorecosta's headset (#60). If the headset answers, its screen no longer says that it doesn't confirm a change.
- ASTRO A30: its report asks the headset for its battery the same way, then, if it answers, for its settings. Nothing is changed by it.
- ASTRO A30: settings the headset hasn't said yet show greyed out, waiting for an answer from it, the equalizer's bands too, which were hidden.
- ASTRO A30: a change the headset refuses goes back to what it was, and the status says so.
- ASTRO A30: the report asks for a setting only where the headset says it is, and leaves out its name and serial.

### Fixed

- Mice: saving a light effect the mouse doesn't list, which a preset may hold, leaves the profile's lighting flags as they were, by @trevoedwards (#66).
- Restarting G-Lite after an update gives the lights and onboard profiles back first, as quitting does.
- A damaged onboard macro whose jumps only lead to each other reads as broken instead of keeping G-Lite busy for good, by @trevoedwards (#67).
- Listening to devices' events no longer holds a background thread for each port, by @trevoedwards (#68).
- ASTRO A30: the volume can be changed once the headset said its sidetone, noise gate and mix, also when it never says its volume. The note about the battery says when it will show: once its level changes or its charging cable is plugged in; from @felipepastorecosta's third report (#60).
- ASTRO A30: a change the headset confirmed while G-Lite was still sending it kept showing as not confirmed.

## [0.1.31-beta] - 2026-12-29

### Fixed

- ASTRO A30: the volume can be changed once the headset was turned off and on, also when it doesn't say its level, and the equalizer once the headset said its sidetone, noise gate and mix. Its screen says when it waits for the battery, which the headset only sends now and then, and its report gives the time of each event; from @felipepastorecosta's second report (#60).
- Revert to a preset that leaves a setting as it is no longer shows the preset as changed.

## [0.1.30-beta] - 2026-12-29

### Added

- **G316 X 98 and G316 X 75** (untested, a report from a real one helps): their own key pictures, and the light bar, with the keys or with its own effect, and in the Screen and live effects (#57). The G316 X 75's key and light bar ids are a guess.
- **G522 LIGHTSPEED** (untested, a report from a real one helps), through its receiver: sidetone, the equalizer (ten bands from −6 to +6 dB, and G HUB's presets), lighting (Static, Two colors, Breathe, Cycle, Wave or Off), Turn off after and battery (#56). Built from [HeadsetLink](https://github.com/JOCKER3201/headsetlink), HeadsetControl and Solaar's notes.
- A50 X: **Sidetone Boost** (experimental) sets the loudest sidetone and every microphone equalizer band to +6 dB, so others hear you louder too. Changing the sidetone or a microphone band turns it off; turning it off puts back what you had.

### Changed

- A50 X: the sidetone ends at 6 again: a real one refused 7.
- Devices whose battery only has a few levels (such as the G305, with four) show the battery icon without a percentage. The tray's battery icons keep the number.

### Fixed

- ASTRO A30: its screen stayed empty, because G-Lite listened to the wrong part of the dongle; from @felipepastorecosta's report (#60). Settings heard while its screen loads show too, the status says when some are still missing, and its report shows which part is used. Still untested on a real one.
- A50 X, A30 and PRO X 2 LIGHTSPEED: an equalizer band dragged while the screen was being read is no longer lost. On the A50 X and PRO X 2, a setting the headset refuses no longer stops a preset's other settings, and the screen shows those it took.
- The charging sign stays on once the battery is full, on devices that report a voltage (G502 LIGHTSPEED, G Pro Wireless, G703, G915 and others): it now goes off (#58).

## [0.1.29-beta] - 2026-12-29

### Added

- **RS50** (untested, a report from a real one helps): a live picture of the wheel, pedals and buttons; the wheel's profile, rotation range, strength, damping, filter, TrueForce, brake force and combined pedals; rev lights; buttons as keys, clicks or media keys; a sensitivity for the steering and each pedal; the center. Its motor is strong: keep clear of the wheel while changing a setting.
- **ASTRO A30** (untested), through its 2.4 GHz dongle: volume, game and voice mix, sidetone and noise gate for each microphone, equalizer and battery. Turn the headset off and on once for its settings to show.
- A50 X: the sidetone goes to 11 (of 6). Experimental: the headset may refuse it, or be much louder.

### Changed

- G29: fewer labels and hints on its screen.
- A50 X: volume, mix and sidetone confirmed working on a real one, by EmperorRosko on Reddit.

## [0.1.28-beta] - 2026-12-29

### Added

- RS50, G PRO wheel, G923, G920, G27, G25, Driving Force GT and other wheels, pedals and shifters: listed, with a report that helps add them (untested). Nothing can be changed on them yet.
- G29: a sensitivity for each pedal, kept by Windows with the calibration, for DirectInput games (untested).

### Changed

- G29: the centering spring has its own switch, off by default, and a force. Left on, it comes back 5 seconds after G-Lite finds the wheel. A spring set in 0.1.27-beta starts off, with its force kept.

### Fixed

- G29: a click of the dial shows in the picture and in Bindings; it was too short to be seen. The rest is confirmed working by @jmapagchema, on 0.1.27-beta and without Logitech's software.

## [0.1.27-beta] - 2026-12-28

### Added

- **G29 Driving Force** (untested, a report from a real one helps): a live picture of the wheel, pedals and buttons; rotation range, centering spring and a test of the rev lights; buttons as keys, clicks or media keys; pedal and steering calibration, kept by Windows for DirectInput games.
- G502 X, G502 X LIGHTSPEED and G502 X PLUS on their newer firmware (profile format 10): the DPI stages and bindings are shown, not saved yet (untested).

### Fixed

- G733: the lighting shows on headsets whose firmware doesn't say how many lights they have (USB id 0AFE), from [libratbag](https://github.com/libratbag/libratbag)'s fix (untested).

## [0.1.26-beta] - 2026-12-28

### Added

- **G602**: DPI stages, DPI Shift, report rate and bindings, saved to the mouse.
- **DPI lights** and **Angle snapping** on the mice that have them, such as the G502.
- PRO X SUPERLIGHT 2, PRO X 2 DEX, SUPERSTRIKE, G305 X SUPERLIGHT and similar mice: **Lift-off distance**, **Bunny hopping**, **Sleep after** and **Turn off after**, where the mouse has them (untested).
- G413, G512, G513, G PRO keyboard, K380, K780 and MX Keys: **F1–F12 as media keys**, where the keyboard has it (untested).
- G733: top and bottom lights set apart (untested).
- G533, G535, G933 and G935: **Turn off after** (untested).

### Changed

- Bindings: the buttons of the G302, G303, G402, G500, G500s, G502 Proteus Spectrum, G700 and G700s have names (untested).

### Fixed

- Settings and macros are no longer lost when G-Lite is stopped while saving them.
- Mice: a typed DPI is no longer rounded to 50, and Revert undoes the sleep times with a preset picked.
- Yeti Orb: effects no longer hide the light that shows it's muted (untested).
- G604: no lighting section, since its light shows the battery and DPI (untested).
- MX518 HERO: opens on the mouse screen (untested).
- G515 RAPID TKL, PRO X TKL RAPID and G512 X: Rapid Trigger's distance goes as far as in G HUB (untested).

## [0.1.25-beta] - 2026-12-24

### Added

- Settings: **Start minimized in tray**, off by default, for when you start G-Lite yourself.

### Fixed

Mice and keyboards

- Changes made while a save runs, a profile is read or a backup is restored are no longer lost, shown as saved, or saved over the wrong settings. The device's screen is off during a restore (found by @jibeetz, #50).
- Save stays on after a save or a restore that failed.
- Mice: a light not saved yet no longer follows to another profile. With two lighting zones (such as the G502 HERO and G Pro Wireless), a save that doesn't change the lighting keeps each zone's own.
- Mice: a preset's report rate is left out when the mouse doesn't offer it. On the G9, G9x, G500, G500s, G700 and G700s, a picked rate is saved and keeps your other changes.
- Mice: a DPI stage's separate vertical DPI is kept on the G9 to G700s, and stays within the mouse's highest on the PRO X SUPERLIGHT 2 and similar.
- G515, G815, G915 and similar: an effect G-Lite can't read is no longer replaced after a brightness change, and picking another keeps the idle times.
- G815 and G915: a new macro is no longer written twice.

Other devices

- Litra lights: changes made while the light is read stay on screen. Litra Beam LX: changing only the back light's brightness or power no longer turns it white at the next start.
- Litra lights, Yeti Orb, Yeti GX, G560, G512 and similar: changes work again after one that failed. Yeti GX: the last position of a dragged gain is kept.
- A50 X and PRO X 2 LIGHTSPEED: Try again shows when the headset doesn't answer.

G-Lite

- Settings, presets and macros are no longer lost after a power cut, while devices are scanned, or when another program holds the settings file.
- Started with Windows, the lighting, bindings and Game mode keys G-Lite keeps for a device are set without opening its screen first.
- Devices plugged back in quickly, or during a scan, are found and work. They go back to their onboard profile when Windows shuts down.
- Memory no longer grows each time a wireless device sleeps and wakes, and the tray uses less CPU.
- Updates are checked for once a day, not only at start, and can't install twice at once.
- Starting G-Lite while it runs in the tray shows its window.
- The demo (`--demo`) keeps its own settings and macros.

## [0.1.24-beta] - 2026-12-22

### Added

- **G-Shift**: G Pro Wireless (tested), G203, G303, G305, G305 X SUPERLIGHT, G502 (Proteus Core, Proteus Spectrum, HERO, LIGHTSPEED), G502 X, G502 X PLUS, G600, G604, G705, G903, PRO X SUPERLIGHT, PRO X SUPERLIGHT 2, PRO X 2, PRO X 2 DEX, PRO X2 SUPERSTRIKE, PRO X3 SUPERSTRIKE, G815, G915, G915 TKL.
- Mice: Scroll up and Scroll down can be bound to a button (not on the G300, G600 and the G9x family).

### Changed

- G815, G915 and G915 TKL: Restore the factory profile restores the G-Shift bindings too.

## [0.1.23-beta] - 2026-12-22

### Added

- G515 RAPID TKL: **Analog** view with actuation point, Rapid Trigger and distance, thanks to @jmapagchema's reports (#48) (confirmed working, saving the Rapid Trigger distance included).
- PRO X TKL RAPID: **Analog** view as well, thanks to [RetroGamerGER's work on Lghub](https://github.com/HolyJoey/Lghub/pull/3). Experimental: not tried with G-Lite.
- G512 X 75: **Analog** view as well, live only, thanks to [maxishk's work on OpenLogi](https://github.com/AprilNEA/OpenLogi/issues/2817). Experimental: not tried with G-Lite.

### Changed

- PRO X TKL RAPID: its lighting is taken without switching it out of its onboard profiles, so their actuation point and Rapid Trigger stay in force.
- G502 HERO: now listed as working, confirmed on a real one (lighting, bindings, DPI stages saved and kept after a replug), thanks to @wow-ai-awesome's report (#49). The G515 LIGHTSPEED TKL on its USB cable is confirmed working too (lighting, saving to the keyboard, Game mode keys).

### Fixed

- G515: many key bindings (12 or more) or long macros could overwrite each other in the keyboard's memory when saved.

## [0.1.23-alpha.2] - 2026-12-20

A pre-release for testing, not offered by the update check.

### Added

- G515 RAPID TKL: **Analog** view, experimental: actuation point for all keys, Rapid Trigger and its distance, set live and saved into the running profile, from @jmapagchema's reports (#48). In --demo too.

## [0.1.23-alpha.1] - 2026-12-19

A pre-release for testing, not offered by the update check.

### Added

- G515 RAPID TKL: device reports read the analog switches' settings (0x1B08: capabilities, Rapid Trigger, key priority), toward setting the actuation point and Rapid Trigger from G-Lite (#48).

## [0.1.22-beta] - 2026-12-19

### Fixed

- A keyboard or mouse could get no screen when one of its answers was lost during the scan: the scan now asks again. Found in @BearAnimal's report of a G815 (#47).

## [0.1.21-beta] - 2026-12-19

### Added

- G515 TKL: **Bindings**, factory effect **Pulsar Point**, full backups
- G815, G915 and G915 TKL: Bindings view has selectable G key on the picture
- **Ramp down to off** toggle

### Fixed

- G515 TKL: effects preview with full power, profile saved in G HUB is not refused anymore. Found in @jmapagchema's report of a wired G515 TKL (#46). **Restore the factory lighting** is now **Factory reset**.
- Reports list every file of a keyboard's onboard directory, also when G HUB numbered its entries out of order.

## [0.1.20-beta] - 2026-12-17

### Added

- Battery icons in the tray, by @Fofonew (#42): turn on **Battery icons** in Settings, under Tray, and add one for each device you want. Each has its colour while charging and three thresholds, a colour at or below a level; any of them can be off. Three styles: a number, a number on a square, or a battery. Pointing at one shows its device, and a click opens G-Lite on it. G-Lite's logo stays, or hides while a battery icon shows. Any device whose battery G-Lite reads as a percentage can have one.
- G9: Save to mouse and its onboard profiles, as on the G9x: DPI stages, report rate, colour and buttons written into the profile it runs, after a backup, and P1 to P3 in the footer to switch profiles. Built from a real G9's report, which matched cvuchener's g500 notes and libratbag's layout; tried on a real one: DPI, report rate, colour, saving and switching profiles. The colour is now saved like the G9x's, no longer sent again when the mouse comes back.
- G700 and G700s on their cable: Save to mouse and their onboard profiles, as on the G9x: DPI stages, report rate and buttons written into the profile they run, after a backup. Built from the G700 layout in cvuchener's g500 notes, libratbag and PeriHub, and an LGS capture of a G700s save that matches the G9x's sequence. Untried on a real one. Through their receiver they stay live only.
- G9x, G9, G500, G500s, and the G700 and G700s on their cable: the screen follows the DPI and the profile the mouse's own buttons pick, which these mice don't announce: it reads them once a second while it shows. Tried on a G9.
- Onboard macros: an **Onboard macros** button next to Report and Backups opens the device's macros, to make, record, edit and bind them to a button or G key, saved in the device's own memory so they play without G-Lite. Three types: **Once**; **Sequence**, one part played on press and the other on release (to hold a key while the button is held, for example); and **Repeat**, played over and over while the button is held, which neither G HUB nor Logitech Gaming Software saves onboard. Recording takes keys with any of Ctrl, Shift, Alt and Win, Windows' own shortcuts too (Alt + Tab, Win + R), clicks and the wheel, with standard delays or the ones recorded; a step is edited by clicking it. Macros the device already holds show by what they press, those from G HUB and LGS too. A macro is written only to memory no profile or macro uses, after a backup, and read back. **Bind** sets a button and saves; **Unbind** gives its buttons their factory bindings back, in the other profiles too, written in place without switching to them. The list of macros is kept in `macros.txt`, with where each device holds each one. Tried on a G Pro Wireless, the original G502, a G502 LIGHTSPEED, a G705, a G815 and a G9 (whose macros LGS saved show too). Experimental on the G915, the G9x, G500, G500s, G700 and G700s, and on the newer mice (profile formats 6 to 8: the PRO X SUPERLIGHT 2, the PRO X 2 mice, the G305 X SUPERLIGHT and others), where nobody has seen a macro play yet: after saving one, press the button and tell us in an issue whether it played. The macro format is from [PeriHub](https://github.com/hex-dump/perihub), which checked it on a real G502 HERO, libratbag and the G815's own macros; the G9x family's from libratbag and cvuchener's hidpp.
- Backups hold the macros their profile's buttons use, and restoring one puts back a macro the device no longer holds, in free memory. Tried on a G Pro Wireless, a G815 and the original G502.
- Presets keep the steps of each macro button, and applying one binds them where the device holds the same steps, else as a new macro written at the next save.
- G9x family: device reports read the macros and the other pages of the flash.

### Changed

- Bindings: **Keystroke…** records Windows' own shortcuts (Alt + Tab, Win + D, Ctrl + Shift + Esc) instead of letting Windows act on them, takes Win and Esc, and gives the modifiers alone (Win, Ctrl + Alt) when they're let go with no other key. A click anywhere else cancels it, as in the Game view.
- Scan for devices is now **Scan devices**, in the tray menu and the sidebar.
- Mice: the DPI stages, their DPI and DPI Shift share one row, **DPI**. Click the stage in use again to type its DPI (the up and down keys change it by a step) or set it with the slider that opens below. Right-click a stage to assign DPI Shift to it; a diamond marks the one that has it. A mouse without stages G-Lite can edit keeps its DPI slider, and the G300 and G600 their DPI Shift slider.

### Fixed

- Mice with two lights on 0x8070 (the G502 HERO, G502 LIGHTSPEED, G502 Proteus Spectrum and G Pro Wireless): the screen and the backups showed the profile's DPI lights' effect as the mouse's light, rather than the logo's. They now show the logo's, as found on a real G502 HERO by [PeriHub](https://github.com/hex-dump/perihub). Saving was not affected.

## [0.1.19-beta] - 2026-12-11

### Added

- PRO X 2 LIGHTSPEED (USB 0AF7): a headset screen, through its dongle, with sidetone (and Test sidetone, as on the PRO X Wireless), the equalizer (five bands from −12 to +12 dB, and G HUB's presets Flat, Bass Boost, Team Chat, Shooter and MOBA) and Turn off after, and its battery in the device list (charging on its cable), by @Fofonew (#41). Changes apply at once and the headset keeps them; the equalizer is written once a band is let go. Its report lists the dongle's and the headset's features and settings. Built from [HeadsetControl](https://github.com/Sapd/HeadsetControl) and [Solaar](https://github.com/pwr-Solaar/Solaar)'s notes, and Solaar's dump of a real one. Tried on a real one (@Fofonew's): the screen shows what the headset holds, and the sidetone, the equalizer and Turn off after work (the headset keeps them after a power cycle, and reading the battery every minute doesn't keep it awake).

### Changed

- Device reports: the A50 X's and the PRO X 2's show the battery the device list shows, rather than a dash.
- GLite.exe's details: g-lite.org as its company (Task Manager's Startup apps shows it as the publisher, instead of com.csmarvz), a copyright line, and GLite.exe as its original file name.

## [0.1.18-beta] - 2026-12-11

### Added

- Mice: DPI shift, below the DPI slider: the stage a DPI shift button switches to while held, saved in the profile (formats 1 to 8), and on the G300 and G600 the DPI it switches to. Tried on a G Pro Wireless.
- G600: saving to the mouse, like the G300: the active mode's DPI levels, report rate, lighting, DPI shift and buttons, with a backup before each save, read back after. Nothing changes until you save; the G-shift layer and colour stay as they are. Built from libratbag, g600prog and [orivej/g600](https://github.com/orivej/g600) (which waits 400 ms after a write). Untried on a real G600.
- G915 X and G915 X TKL: Save to keyboard (Save to P1, P2 or P3), writing the lighting and the When idle times (Dim after, Dim to, Turn off after) into the onboard profile the keyboard runs, as on the G515 RAPID TKL, after a backup that Backups can restore. Built from @lucduguaysita's report (#33) and OpenGHub's finding that 0x8071 fn 7 sets the idle times live; untried on a real one.
- Keyboards: Startup effect and Shutdown effect (and Demo at startup), in a Startup and shutdown section, on a keyboard that has them, like the G515 LIGHTSPEED and G915 X; kept in the keyboard and set at once, as on the mouse screen. Both play on a G515 LIGHTSPEED (the shutdown effect when the keyboard turns itself off, not with its switch).
- G9: its colour light, set live through the G9x's colour register (as g9led sets it) and sent again when the mouse comes back, since G-Lite doesn't save the G9's profiles. Untried on a real G9.

### Changed

- GLite.exe is code-signed, with a Certum open-source certificate.
- Mice: DPI stage no longer has the hint Switched by the DPI buttons.
- PRO X2 SUPERSTRIKE: reported working on a real one by OwnAbbreviations3615, who had asked for the click haptics.

## [0.1.17-beta] - 2026-12-09

### Added

- G733: a Lighting section (Effect, Color, Brightness, Speed and Startup effect, for every zone at once), kept in presets, Turn off after, and its own picture with its ring lit, from @Anilo1990's report (#31). Untried on a real one.
- A50 X: a headset screen, through the base station, with the volume, the game and voice mix, sidetone, headset tones, the microphone's noise gate, the base station's light and Turn off after, and its battery in the device list (charging while it sits on the base station), and both equalizers (headphones and microphone: a preset or ten bands), from @JC3901's report (#40), [LibreHub](https://github.com/CharlExMachina/LibreHub)'s notes and HeadsetControl's A50 Gen 5. Changes apply at once and the base station keeps them; presets keep all but the volume and the mix. The screen follows the headset's volume wheel and mix buttons, and sends the sidetone again when the headset leaves the dock or turns on, which a headset docked when the base station started comes up without. The A50 Gen 5 gets the same screen. Its report lists the base station's features, settings and equalizer presets. Untried on a real one.

### Changed

- G733 and PRO X Wireless: a headset that refuses to apply its equalizer at once has it written to its memory once a band is let go. @blindmodz's PRO X (#39) takes it this way, but hasn't been heard to apply it; the equalizer stays experimental.

## [0.1.16-beta] - 2026-12-09

### Added

- G705: its own picture, with the ring round the palm lit in the mouse's colour, the G305's button names (Back, Forward and DPI button), and a demo device, from its report, and tried on a real one. Save to mouse keeps the light after a restart.
- Mice with a shutdown effect (the G705): a Shutdown effect row next to Startup effect, as in G HUB.
- G705: Immerse, its factory light, in the Effect list, badged Factory. The mouse runs it on its own, so it shows once saved.
- G502 X PLUS: its factory effects, Pulsar Point and Neutron Null, in the Effect list, badged Factory, named as LibreHub names them. Untried on a real one.
- PRO X2 and PRO X3 SUPERSTRIKE: a Clicks section with the actuation point, rapid trigger and click haptics, for both buttons or each one, asked for by OwnAbbreviations3615. Changes apply at once, and Save to mouse keeps them in the onboard profile. From [kazehana99k's work](https://github.com/kazehana99k/Logitech-PRO-X2-SUPERSTRIKE-Linux-haptics-actuation-control-), [superstrike-studio](https://github.com/Adhamura/superstrike-studio) and other projects (`docs/superstrike.md`). Untried on a real one.

### Changed

- Mice: each DPI stage keeps its edit when another is picked, and Save to mouse writes every stage edited; presets keep every stage's DPI and the picked stage (older presets still apply their one DPI).
- Mice: the PRO mice' picture (G Pro Wireless, PRO X SUPERLIGHT, SUPERSTRIKE) shows side buttons on the left only.
- Mice: the DPI slider sends the DPI when it's let go, not while it's dragged, so the pointer's speed no longer changes under the hand moving it. Arrow keys and the mouse wheel still apply each step, and the drag no longer redraws the whole screen on each move, which made it stutter.
- Each LED: id 0, which lit nothing on a G705, is left out, so the G705 and G203 LIGHTSYNC show three LEDs (Left, Middle, Right) and the G502 X PLUS eight.
- Mice with lighting: Sleep after and Turn off after are named Dim lights after and Lights off after, which is what they do (G HUB's Inactivity lighting on the G705).
- The tray menu opens centred above G-Lite's icon, against the taskbar, as Windows' own tray menus do, instead of at the pointer. A menu taller than the screen opens scrolled to its end, so Quit G-Lite is in view, and scrolls with the mouse wheel.

### Fixed

- Mice: picking the DPI stage the mouse is on, after the DPI slider changed it, showed the stage's saved DPI while the mouse kept the slider's. The stage now keeps the slider's DPI, on the screen and the mouse alike.
- G502 X PLUS: Save to mouse wrote the light only where the mouse doesn't light it from, so it would go dark. It's now written in both slots, as found on a G705, which lights the same way (libratbag's G502X_PLUS quirk).

## [0.1.15-beta] - 2026-12-07

### Added

- Yeti Orb and Yeti GX: a microphone screen. The light's own effects (Off, Static, Breathe, Cycle) and three voice effects that follow your voice: Voice brightness, Voice color (from a quiet colour to a loud one) and Voice meter (the light zones lit one after the other). On the Yeti GX, mute, gain and Smart Audio Lock too. From @LordWaffles42's report (#36), [lumen](https://github.com/orhunakkan/lumen) and [yeti-gx-linux](https://github.com/hicham-bouchikhi/yeti-gx-linux). Experimental, untried on a real one.
- G502 X PLUS: Save to mouse keeps the light in the onboard profile, so it stays after a restart without G-Lite, and its buttons get the G502 X's names, from @LordWaffles42's report (#34). Untried on a real one.
- G502 X, G502 X LIGHTSPEED and G502 X PLUS: their own picture, with the PLUS's light strip lit in the mouse's colour, instead of the older G502's (#34).

### Changed

- The effects G-Lite draws frame by frame are marked Stream instead of Live in the Effect list. The mouse's Each LED, set but not saved, stays Live.
- Device reports read only as many 0x8071 light clusters as the device counts.

### Fixed

- Litra Beam LX: Breathe, Cycle, Wave and the Screen effect no longer stop for good when the light couldn't be reached for a moment.
- G502 X PLUS: setting its light no longer stops the mouse from dimming and turning off its lights when idle. G-Lite now hands lighting control back to the mouse after a save and when the screen opens, instead of keeping it (#34).

## [0.1.14-beta] - 2026-12-05

### Added

- G915 X: the Game view can turn off the numpad, G1 to G9 and the media keys in Game mode, from the control list in @lucduguaysita's second report (#33). Experimental, untried.

## [0.1.12-beta] - 2026-12-05

### Changed

- POWERPLAY: its lighting confirmed working by @Anilo1990 (#29). Its report shows a startup effect, which the screen reads (switching it is untried) and the demo mat now has too.
- Device reports list a keyboard's whole control list, not only its first 128 controls.

### Fixed

- A mouse paired with its own receiver and the POWERPLAY's no longer lists twice, the second time asleep (#29).

## [0.1.11-beta] - 2026-12-05

### Added

- Device reports read a keyboard's control list (0x1B10), which its Game mode list (0x4523) is a bitmap of: the G915 X's numpad and G keys can't be picked in the Game view yet, since their ids aren't known (from @lucduguaysita's report (#33)).

## [0.1.10-beta] - 2026-12-05

### Added

- POWERPLAY: the mat shows in the sidebar, found at index 7 of its receiver, and its logo's lighting can be set: Off, Static, Cycle and Breathe, with colour, brightness and speed, kept by G-Lite and set again when it starts. Built from OpenRGB's and Solaar's notes, untried on a real one. The demo has one (from @Anilo1990's request (#29)).
- G903: a demo mouse and a trace from its report: profile format 3 with 256-byte sectors and two light zones, which the mouse screen already saved. Untried on a real one (from @Anilo1990's report (#32)).
- G903 HERO: a demo mouse and a trace, from Solaar's dump and its profile format (4, with 12 buttons) in PeriHub's notes. Save to mouse keeps its lighting too, as on the G203 LIGHTSYNC. Untried on a real one.
- README and site: rows for the G903, G903 HERO and POWERPLAY.
- README and site: G-Lite's application to SignPath Foundation for code signing is in progress.

### Changed

- G305 X SUPERLIGHT: confirmed working by @jmapagchema, its lighting saved to the mouse too (#28). A G-Lite preset made with an earlier version had kept its screen at "Applied to the mouse, not saved on it yet"; one made again saved.

## [0.1.9-beta] - 2026-12-05

### Added

- G305 X SUPERLIGHT: Save to mouse keeps the lighting too, in the profile's light records, as G HUB does. Its DPI stages, report rate and buttons were saved already. The same goes for the other mice with profile formats 6 to 8 that light through 0x8071. The demo has one. Untried on a real one (from @jmapagchema's report (#28)).
- G305 and G305 X SUPERLIGHT: the Bindings view names their buttons Thumb, back, Thumb, front and DPI button, from their factory bindings, rather than Button 4 to 6.

### Changed

- Mice with profile formats 6 to 8 connected over Bluetooth, like the G305 X SUPERLIGHT, show no report rate: G-Lite would have read and saved the cable's.
- G515 RAPID TKL: confirmed working by @jmapagchema, saving into the keyboard's memory included (#27).

## [0.1.8-beta] - 2026-12-05

### Added

- G515 RAPID TKL and the other keyboards G-Lite lights live that keep several onboard profiles: P1, P2… in the footer, as the profile picked with FN+F2 to F4 (with its actuation point and Rapid Trigger). Picking one runs it, and a profile picked on the keyboard shows. G-Lite's lighting stays over it. Untried on a real one (from @jmapagchema's report (#27)).
- G515 RAPID TKL: Save to keyboard writes the lighting into the profile it runs, with a backup first, keeping its actuation and Rapid Trigger settings and the other profiles as they are. Backups restores one. G-Lite checks the keyboard's profile list and the profile against their checksums first, and saves nothing if they don't match; if a save stops halfway (the cable pulled), restoring the last backup mends it. Its key picture is no longer marked as a guess. Untried on a real one.

### Changed

- Device reports read a keyboard's onboard directory whole when it lists several files, every file it lists, and which profile runs, as the G515 RAPID TKL's does (#27).
- G515 RAPID TKL: G-Lite takes its lighting the way G HUB does, without switching it out of its onboard profiles, so their actuation point and Rapid Trigger stay in force while G-Lite lights it (from wentyss/signalrgb-logitech-g515-rapid-tkl's capture). If 0.1.7-beta left it out of them, unplug it once or pick a profile in the footer.

## [0.1.7-beta] - 2026-12-04

### Added

- G9x Laser Mouse: its profiles in the footer (P1 to P3, as LGS numbers them), and its buttons in the Bindings view, saved to the profile. A macro LGS stored shows as Macro and is kept. Its own picture, its four DPI lights in its colour. Tried on a real one.
- G9: the G9x's picture, as it has the same body.
- G500 and G500s: the same profiles and bindings, as they share the G9x's profile page. Untried on a real one.

### Changed

- A mouse's Bindings offer only the actions its profile can hold: the G9x and G300 no longer list ones a save would refuse.
- Bindings list a mouse's front button before its back one, and up before down (the G Pro Wireless's side buttons, the G502's and G502 X's thumb buttons).
- Sliders, switches and colour swatches light up when hovered: a halo round the slider's thumb, the switch's track tinted as buttons are, a faint ring round the swatch. They fade in, unless Windows' animations are off.

## [0.1.6-beta] - 2026-12-04

### Added

- G604 LIGHTSPEED, from @adreaver's report (#26): its own picture, its buttons named as in its manual (G4 to G9 on the side, DPI up and down, the wheel's tilt, up and down), and a demo one with a real one's profiles. Untried on a real one.
- Keypad keys are named in button bindings (Keypad 6 rather than key 5E) and can be recorded.

### Changed

- Saving to a mouse leaves its light's record in the profile as it was when the light wasn't changed, rather than writing it again in G-Lite's encoding.

## [0.1.5-beta] - 2026-12-03

### Added

- MX Mechanical: a picture of the keyboard with its numpad, lit like the Mini's (Contrast dims the keys with light caps, its numpad's digits too), and a demo one, from a user's reports. On firmware 71.03 its backlight has everything the Mini's has (automatic, level, effects, fade delays, battery saving); on 71.02 only on and off and the effects, the level set by its own keys.
- Signature M650 and Pebble Keys 2 K380s, from a user's reports, and a demo one of each. The M650 gets Pointer speed (400 to 4000 DPI) and its middle button, Back and Forward swapped among those it allows. The K380s gets its layout for this computer (Windows, macOS, iOS or ChromeOS), F1–F12 as media keys, turning off Caps Lock, Insert or the Windows key, Easy-Switch, and a picture of its keys, from a photo of the K380. Untried on real ones.
- Device reports include the wheel's reporting (0x2130) and the lock keys (0x4220).
- The log notes when a device behind a receiver drops its link (turned off, by itself after a while too, or out of range; a sleeping mouse keeps it) and when it's back, with the time. The scan turns on each receiver's connection notices for this, as Solaar does: they were off, so a device turned off and on quickly wasn't noticed either.
- Mice with a battery, profile format 1 to 5 and times set in their factory profile (the G502 X LIGHTSPEED: 60 s and 5 min): Sleep after and Turn off after, in a Power section, saved in the onboard profile. Untried on a real one. The PRO X SUPERLIGHT ignores these times, and its factory profile sets none, so mice like it don't get the section.

### Changed

- Scanning a wireless device asks it 6 fewer questions: its features' places come from the list it gives. A K270, which answers slowly, took 0.5 to 1 s less.
- The original PRO X SUPERLIGHT is listed under that name instead of PRO X Wireless, the name it gives itself, which is also the headset's. Its presets are kept apart from the headset's, so presets saved for it before are no longer shown; its backups move with it. Saving to it, its button bindings, switching profiles, restoring the factory profile and restoring a backup are confirmed on a real one. The demo one has a real one's profiles.
- With five profiles in the footer, a long list of changes waiting for the save is shortened to "Changes take effect when saved" instead of being cut.

### Fixed

- MX keyboards: changing the backlight while it's on Automatic (its effect, a fade delay, battery saving, on or off) no longer stores level 0 as the keyboard's level. The level it keeps is sent back as read.
- The Layout row is wide enough for four layouts: ChromeOS, the K380s's fourth, was cut.
- MX keyboards: turning the backlight on again lights it at the level shown. The MX Mechanical Mini reads its level as 0 while it's off, so it came back on dark (found by the macOS port).

## [0.1.4-beta] - 2026-12-01

### Added

- G203 LIGHTSYNC and other format 4 mice that light through 0x8071 (the G903 HERO): Save to mouse keeps the lighting in the onboard profile, with a dimmer copy for power save, at the places Logitech's Onboard Memory Manager uses for format 4. The mouse then shows it from power-on, on the login screen and without G-Lite, and the screen shows the saved effect when it opens. A save that doesn't change the light leaves the profile's lighting as it was. Each LED stays live only, marked Live in the Effect list: the profile has one colour per light, so picking it doesn't turn Save on. A light G-Lite 0.1.3 kept for one of these mice comes back once as an unsaved change, to save or drop. Untried on a real mouse.

### Changed

- Mice: the Report rate row is named Report rate (Hz), and on a mouse running its onboard profile it says "Must be saved to take effect". The Startup effect row has no subtitle.
- The demo G203 LIGHTSYNC has the real one's four LEDs and seven effects, from a user's report.

### Fixed

- G203 LIGHTSYNC: the Startup effect row shows. The mouse refuses to say whether its startup effect is on, and that one refusal hid every power-on row. A setting the device won't read now shows as G-Lite last set it, else on, and is set as g203-led sets it. The demo at startup row stays hidden on this mouse, which doesn't have it. From a user's report; whether turning it off stops the boot light show is still to try.
- G915, G915 TKL and G815 saved with Cycle or Wave: the power-save copy of the lighting lowers the effect's intensity, as for Breathe, instead of its colour saturation, and reads back as saved.

## [0.1.3-beta] - 2026-11-30

### Added

- Startup effect and Demo at startup: on mice, the G560 and the keyboards with 0x8070, rows turn off the light show a device plays when it powers on (G HUB's "Device startup effect") and the demo some play from power-on until software sets their lighting, each shown when the device has the setting. They're kept on the device, so they hold at every boot without G-Lite running. The startup effect tried on a G413; untried on a mouse. Device reports read them, and the device's other power-on lighting settings. The demo has both G203s.
- Lighting on mice that light through 0x8071 (the G203 LIGHTSYNC, and the G502 X PLUS): Off, Static, Breathe and Cycle, with colour, brightness and speed, set live and kept by G-Lite, which sends it again when the screen opens, since the mouse doesn't keep it. On a mouse with separate LEDs (the G203 LIGHTSYNC's three along its strip), Each LED gives each its own colour. Built from g203-led and lghub-linux; untried on a real one.
- G19 and G19s: the G510's screen, with the backlight Off, Static, Breathe or Cycle, its colour, brightness and speed, M1–M3 each with its own lighting and G key bindings, and presets, on a picture of the keyboard. Built from G19Control's measurements on a real one; untried here. The LCD is left out: it needs a driver G-Lite doesn't install.
- G510 and G19: the G key bindings work. G-Lite sends the bound click, keystroke or media key while it runs, and the keyboard's M1, M2 and M3 switch the set, as in Logitech Gaming Software. On the G19, a G key left on Default types its F key, as it does without Logitech software; Disabled makes it do nothing, and G-Lite hides that F key for the keys it acts on. Untried on real keyboards. A Reset row puts the G keys of the M set shown back to unbound.

## [0.1.2-beta] - 2026-11-29

### Added

- The original G502 (Proteus Core, "Tunable FPS Gaming Mouse G502", C07D): Save to mouse, Bindings, the report rate and Restore the factory profile, as on the G502 HERO, and its buttons' names. Its profiles are format 1, which G-Lite only read until now. Tried on a real one.
- The original G502's logo: Off, Static and Breathe, with brightness and speed. It's set live (no profile holds it), kept by G-Lite and sent again when the screen loads. The DPI lights stay the mouse's: G-Lite hands the lights back a second after the last change, and the logo blinks once then. Tried on a real one.
- Device reports name the Logitech software running, and for onboard profiles which ones a mouse screen shows in its footer, or why none.
- Device reports include 0x1300's LEDs (count, info, state and who controls them), and the Craft's and MX Master's other features: the crown (0x4600), the layout for each computer (0x4531), key assignments (0x1C00), vertical scrolling (0x2100) and gestures (0x6501).
- Craft keyboard: Crown mode (Ratchet or Free spin) and its Layout for this computer (Windows, macOS or iOS), as Logi Options+ offers them. A crown a stopped Logi Options+ left diverted turns again, like its keys. Untried on a real one.
- Craft keyboard: its keys in a Bindings view, a row for each of the 17 it lets be changed (screen brightness, Task View, the media keys, Calculator, Lock and the others), picking Default, a media key, Calculator, Print Screen, Show desktop, Task View, Lock the PC, Task Manager, Disabled or a recorded shortcut. Stored on the keyboard for this computer, so it works without software running; G-Lite backs up every key before each change, and the Backups button restores a backup or the factory assignments. Untried on a real one.
- Craft keyboard: a picture of its keys, with the crown, lit while the backlight is on, as bright as its level. The demo has a Craft.
- Keyboards whose backlight level only their own keys set (the Craft, the MX Mechanical Mini's first firmware) show the level read when the screen loads, without a slider to change it.
- The Model line names a wireless ID after the receiver the device came through: Unifying 4066 rather than LIGHTSPEED 4066 for a Craft on a Unifying receiver.
- MX mice with SmartShift: the scroll wheel's Mode, Ratchet or Free spin, as the mode shift button sets it.
- The first MX Master: Natural scrolling for its thumb wheel, and its thumb wheel works again when a stopped Logi Options+ left it taken over. Untried on a real one.
- MX mice: Buttons in a Bindings view, where a button can take another's action among those the mouse allows (on the first MX Master, Back and Forward can be left click, right click, Back or Forward; middle click, the gesture button and the mode shift button any of the seven). The mouse does it itself, without software running; it forgets it when it resets, so G-Lite sends it again each time the mouse connects. Untried on a real one.
- Bindings offer Cycle profile, which goes back to the first profile after the last one (Next profile stops there on a G Pro Wireless). And Task Manager, which opens Windows' Task Manager (the device sends Ctrl+Shift+Esc). Both tried on a G Pro Wireless.
- A mouse or G815/G915 that G HUB or Logitech Gaming Software left running from the PC (host mode: G HUB's On-board memory mode off, LGS's Automatic game detection) goes back to its onboard profiles when its screen opens, and when Settings stops them. While one of them runs, the status line says so, with a button that stops it as Settings does. Nothing is written to the device's memory. Tried on a G Pro Wireless. Save to mouse, a restore and a profile switch change nothing when G HUB took the mouse again since the screen read it; the unsaved changes stay, to save once it's back.
- Mice G-Lite saves to, with two or more onboard profiles in their list (on or off), show them in the footer, P1, P2 and so on, like a keyboard's M keys: picking one runs it on the mouse, and Save to mouse writes the one running (Save to P2). Restore the factory profile gives each profile its own factory copy when the mouse has one per profile. Tried on the original G502. The Backups menu names the profile it restores (Restore the factory profile to P2) and the profile of each backup. Profiles G HUB left turned off show too (a G Pro Wireless has five, only the first on): picking one turns it on, since the mouse won't run a profile that's off, then runs it. The mouse's own profile button then cycles through it as well. Tried on a G Pro Wireless. The PRO X SUPERLIGHT 2 and PRO X 2 DEX get them too, untried; a mouse whose list marks the running profile off shows none, since its on and off bytes then mean something else.

### Fixed

- A device screen repainted all of itself on every change, so its lines flickered while a slider moved.
- A choice of segments (a mouse's DPI stages) whose labels changed while the same one stayed picked showed the old labels until hovered, as after switching to a profile with another value for that stage.
- On a mouse whose light is live only (the G305 and G304), moving a lighting slider turned Save on and the status to not saved, then back, flickering.
- On a mouse whose light is live only, Saved to the mouse and Restored… gave way at once to Matches the mouse, when the light was sent again.
- Quit G-Lite in the tray menu now quits like the window's Quit: the screen shown is left and the devices' last calls finish first.

## [0.1.1-beta] - 2026-11-27

### Added

- MX keyboards: the backlight's effects (Static, Contrast, Breathing, Waves, Reaction, Random) and battery saving, where the keyboard has them, and a Keys section: F1–F12 as media keys or standard keys, and turning off Caps Lock, Num Lock, Scroll Lock, Insert or the Windows key. F1–F12 is set for this computer by its Easy-Switch number, since the MX Keys S ignores the "computer in use" value. The effect and F1–F12 aren't set again when the keyboard comes back, since its own keys change them. Tried on a real MX Mechanical Mini (the effects, F1–F12 and disabled keys) and MX Keys S (F1–F12).
- MX Mechanical Mini and MX Keys S: a picture of the keyboard, lit while its backlight is on, as bright as its level and with its effect, with ISO's Enter when the keyboard's layout is ISO. Tried on a real Mini.
- A backlight setting the keyboard doesn't have is left out once it's read (the MX Mechanical Mini on its first firmware has no automatic mode, levels or fade delays).
- MX keyboards and mice: keys Logi Options+ had taken over (diverted) work again once it's stopped, from Settings or before G-Lite started; until now they did nothing until the device reconnected. Tried on an MX Mechanical Mini.
- Settings: Logi Options+ in the Services box, stopped and started like G HUB (its service and its programs), since it sets the MX devices' settings again over G-Lite's.
- G305 and G304: a picture of the mouse in its own shape, from its top view, with the LED under the DPI button lit as the mouse's light is.
- Reports read F1–F12's setting for each computer (0x40A3), the keys that can be turned off (0x4521), and how each 0x1B04 control reports now (fn 2): diverted or remapped by an app like Logi Options+.

### Changed

- Settings and the device screens: the rows sit on the page, without boxes or lines between them, under small capital headings, and are lower (44 pixels, from 64). A row shows its title, and under it, in a smaller dim font, a short hint only where it says something the title doesn't (most hints are gone). Report and Backups have icons. A mouse's Bindings show the button being pressed by its name in the accent colour.
- The window: screens fill the width right of the sidebar, the controls on the right of each row keeping to its edge, and the footer stays at the bottom. Thin lines along the sidebar's edge and the top of the screens, joined by the rounded corner, and under a screen's header and above its footer, so the rows scroll under the header instead of looking cut. More room under the device pictures and above the first section. An empty device list says No device found.
- The sidebar's edge and the line under a screen's picture can be dragged: a wider sidebar (up to 400), a taller or shorter picture on every screen. They start at their usual sizes each time.
- Settings: Logs moves from the sidebar to a Logs section after Services, with Show logs, and Enable logging, on by default (off, G-Lite writes nothing to log.txt). The Logs screen has a Back button to Settings. Check for updates is now called Check for updates automatically.
- MX keyboards: the backlight's levels are numbered 0 (off) to 7, as in Logi Options+.
- The G560 is marked Works: it was tried on real speakers.

### Fixed

- Device screens scroll to their last row again after the window moves to a screen with another scale and back; the rows' height came back short (a third, from 150% to 100%).
- A program holding settings.txt for a moment (an antivirus scan, a sync client) no longer stops G-Lite with an error: reading and writing it are tried again, and a read that still fails gives what was read last.
- The scroll bar of Settings and the device screens shows as soon as the rows grow taller than the screen (an effect or view picked, the first load); it waited for something else to repaint it.
- The outlines of boxes, buttons, dropdowns, pickers and switches are one sharp pixel; they were drawn half bright over two.
- The Update and Logs screens: their footer stays at the bottom and the changelog or log fills the window when it was resized while they were hidden.
- Easy-Switch: after switching, the Computer picker shows the computer the device went to, not the one it left, and the device is read again when it comes back.
- MX keyboards: turning Automatic off sets the level the Level slider shows, not the one the room's light had set, level 0 (off) too.

## [0.1.0-beta] - 2026-11-25

G-Lite leaves alpha. Every screen is redesigned like Settings: the device's picture at the top, then its settings one per row, under section titles, with only the rows the device has. The window can be resized, has Windows' own title bar, and an accent colour.

### Added

- The window can be resized and maximized, down to its usual size. Each screen keeps its width, centred beside the sidebar.
- Settings: an accent colour, G-Lite's green, your Windows accent (in the shade Windows uses for light or dark) or a colour you pick. Click Custom again to pick another.
- Settings' scroll bar can be dragged, and a click beside it jumps there. Every screen's scroll bar works the same.
- Pictures for the G PRO keyboard, G410, G810 and G910, lit as their zones are, and for the G560 speakers: each of the four lights in its colour, the front ones under the grilles and the back ones as the glow behind. Click a key or a light to pick its zone. With a picture, the G PRO, G410, G810 and G910 also get the live effects (with per-key colours) and the Game view (with Game mode), experimental.
- Mice are drawn in their own shape: the G Pro Wireless, the PRO X SUPERLIGHTs and the rest of the PRO family with their wheel, side buttons and the light on the palm; the PRO X 2 DEX in its right-handed shape; the G502s in theirs, with the logo and the DPI lights lit.
- G510 and G510s: a picture of the keyboard lit in its colour, and two new views. M1, M2 and M3 each have their own lighting and G key bindings, as in Logitech Gaming Software: pick one in the footer and its light comes on. Bindings sets what G1 to G18 do; G-Lite keeps them but doesn't act on the G keys yet, nor on the keyboard's M keys. Game shows whether the keyboard's Game mode switch is on.
- PRO X Wireless: an equalizer, experimental. The headset's ten bands (32 Hz to 16 kHz, 12 dB up or down) as it stores them, a row each, and Flat. G-Lite writes them to what the headset plays and to its memory (persistence 1, per Logitech's spec), to the first only while you drag; the headset hasn't been heard to apply its equalizer yet. Presets keep it.
- G300 and G300s: the active profile's four DPI levels (250 to 2500), report rate, colour (one of eight) and buttons, saved to the mouse with a backup and read back. Nothing changes until you save, since the G300 can't take a change live; if the mouse's profile button switched profiles in the meantime, Save refuses rather than write the wrong one. Built from PeriHub's notes, which saved on a G300 (MIT); not yet tried on a real G300 in G-Lite.
- G515: a Game view to pick the keys the Game button turns off, as on the G815. Unlike the G815, the G515 leaves Windows and Menu on in Game mode, so they can be picked too. The keyboard forgets the list when turned off, so G-Lite sends it again whenever it connects, even after a quick off and on. Presets keep it. Tried on a real G515 TKL.
- G915 X and G915 X TKL: their Game view can now pick keys, the G515's way. Experimental: not tried on one yet.
- G512 X 75: a Game view to pick the keys Game mode turns off, the G515's way. Experimental: not tried on one yet. Its picture shows the two knobs right of F12, greyed out.
- G515: its picture shows the LIGHTSPEED, Bluetooth and Game buttons and the two status lights above the F keys.
- G515, G915 TKL, G512 X 75 and other keyboards with RGB effects: Wave goes Up and Down when the keyboard says it can (its effect info's direction bits), as on the G815. Not yet tried on these keyboards.
- The demo has the G213, G513, G PRO, G810, G910 and G410 keyboards.

### Changed

- Every device screen follows Settings' layout: the device's picture at the top, without a box, then one setting per row with a short hint, under section titles, a scroll bar when the window is too short, and the footer right after the last row. A row that doesn't apply now is greyed; a row the device doesn't have is left out.
  - Keyboards (G515, G915, G815, G512 X 75, PRO X 60 and the other RGB keyboards): the Bindings view lists the G keys a row each, and the Game view picks its keys on the picture at the top, with the count and Clear below.
  - Zone keyboards (G213, G413, G512, G513, G PRO, G810, G910, G410) and the G560: Zone, Effect, Color, Direction, Brightness and Speed a row each. The speakers pick their effect from a list like the keyboards.
  - Mice: Sensitivity first (DPI stage, DPI, Report rate, Invert scrolling), then Lighting. The Bindings view lists the buttons a row each.
  - Headsets: Sound (Sidetone, Test sidetone) and Power (Turn off after). The battery shows under the name; the firmware line is gone (it's in the report).
  - Litra: Front light and Back light; the light's own effects are a row with Try.
  - MX Master, MX Keys and MX Creative Keypad: a section per feature. Easy-Switch is left out when only one computer is paired.
- Screen effect, on every device: its settings come right after Effect while it runs, its Intensity is now called Color boost, its monitor preview is larger, and adding a zone makes every zone an equal strip, the new one at the right.
- Controls look the same everywhere: one size for toggles, dropdowns, pickers and sliders, and a slider whose setting doesn't apply sits at 0.
- The mouse wheel scrolls the screen past a slider; click or Tab to a slider to move it with the wheel.
- Sliders feel live on every device: while you drag one, G-Lite sends the change at most every 120 ms, where it used to wait until you stopped moving. On the keyboard screens, a drag updates only the values beside the sliders, and the key picture follows with each send, so the slider itself moves smoothly.
- The window has Windows' own title bar, in the sidebar's colour on Windows 11 (dark or light on Windows 10), with Windows' minimize, maximize and close buttons and snapping.
- Report and Backups sit next to the device's name. The line above a screen's footer is gone, and the sidebar lists the devices without a DEVICES heading, saying "Scanning devices…" while it looks.
- Every row in Settings has the same height, Services' too, and Services lists the software without a heading row or Stop all: each row has its own Stop or Start.
- Scrolling is smoother: the content moves in one piece. The device list scrolls without fading its edges.

### Fixed

- G515 and the other RGB keyboards: moving Speed or Intensity during a live effect no longer flashes Save to keyboard on.
- Opening G-Lite from the tray no longer flashes white while the screen draws.
- Clicking Logs while it's open no longer reloads the whole log.
- The window is moved by its title bar only: dragging inside it, even a slider pulled too far, no longer moves it. Where you put it is kept when it opens from the tray.
- Speed sliders show the speed they set: a period read back could show one percent lower, and Ripple's speed couldn't go past 50% with the arrow keys.
- G515: each preview no longer looks up the effect's index again (up to 16 calls), so a drag sends faster.
- Keyboards that report layout code 2 (Solaar reads it as ISO) get the ISO picture; JIS codes too, whose Enter has ISO's shape. G-Lite's reports so far have only 01 (ANSI) and 0D (ISO).
- A device that answers "busy" (error 8) to a setting is asked again after 30, 60 and 90 ms, as Solaar does.
- Mice: after restoring a backup or the factory profile, the mouse leaves its onboard mode and comes back, which drops live changes the restored profile doesn't hold (seen by PeriHub on a G502 HERO).
- Bluetooth devices that answer at index 0x00 are understood (per Solaar; not yet tried).

## [0.0.38-alpha] - 2026-11-23

### Added

- Settings: a Services box listing G HUB, Logitech Gaming Software and the Logitech LampArray Service (which hands Logitech devices to Windows Dynamic Lighting), whether each runs, with Stop and Start, and Stop all. Stop ends their programs, stops their services and keeps them from starting with Windows; Start puts back what their installers set, so it works even without G-Lite's settings, and Task Manager or Services can undo it too. Windows asks for administrator rights once per click. A last row shows whether Windows Dynamic Lighting is on, with a button to its settings.
- Settings scrolls with the mouse wheel when it doesn't fit the window, with a thin bar at the right showing where you are.
- The site and README answer whether you need to uninstall G HUB or Logitech Gaming Software (no: stop them in Settings).

### Changed

- G413: Game mode keys work on the keyboard (tried on a real one), so its Game view no longer says experimental. The G512's and G513's still does.
- Keyboards on the zones screen (G413, G213, G512, G513 and the others with 0x8070): the effects are a dropdown listing only those the keyboard, or the zone picked, takes, instead of a row with the others greyed out.
- G413: the Audio effect works on the keyboard. Its colour row now says Brightness works within the keyboard's own level (Fn+F7), which scales whatever G-Lite sends and which G-Lite can't read or set.

## [0.0.37-alpha] - 2026-11-22

### Added

- G413 (Silver, white backlight): a picture of its keys, with its caps lock and Game mode lights. The keyboard says its LEDs have one colour, so its screen has no colour swatches: Brightness sets the level, as G HUB's black-to-white slider does, and G-Lite always sends white. Off, Static and Breathe, the effects it lists; Breathe's brightness is now sent as a dimmer white, since the keyboard ignored the intensity G-Lite sent (not yet tried on the keyboard). No zone row, since it has one zone. Its name shows as "G413 Silver".
- G413 and other keyboards on the zones screen: an Audio effect, the lighting following the PC's sound, like G HUB's audio visualizer (one level for the whole keyboard). Not yet tried on a keyboard.
- G413: Game mode keys (Fn+F8), picked on a Game view as on the G815, kept in presets. Experimental, not yet tried on the keyboard.
- G512 and G513, experimental: a picture of their keys, G-Lite's live effects (Starlight, Echo, Audio, Rain, Fire, Aurora) drawn key by key, picked from the Effect list next to the keyboard's own, and Game mode keys (Fn+F8) on a Game view. Built from what g810-led and OpenLogi know about these keyboards' per-key lighting; not yet tried on either keyboard. A report, and a try of Rain, would confirm it.

### Fixed

- Keyboards without a cable (a G515 over LIGHTSPEED): live effects failed with "HID++ error 0x08", and Aurora was choppy. The keyboard said it was busy because frames came faster than it could show them. G-Lite now waits and tries again when the keyboard is busy, sends a live effect 10 times a second instead of 25 without a cable, and at most 40 keys a frame there, the most changed first. On USB nothing changes.
- If the keyboard stays busy, G-Lite gives the lighting back to the keyboard before taking it again. If it's still stuck, turning the keyboard off and on fixes it.

## [0.0.36-alpha] - 2026-11-22

### Added

- G502 X PLUS (onboard profile format 5): Save to mouse, like the original PRO X SUPERLIGHT: DPI stages, report rate and buttons, with a backup first and the profile read back after writing, and Restore the factory profile. Its lighting records, write counter and timeouts are left as they are. Not yet tried on a real mouse in G-Lite: the layout comes from OMM's own profile code, and GOMM checked it against OMM on this mouse. Only on the firmware with profile format 5.
- Mice with onboard profile format 6 or 8 (superstrike-studio found format 8 on a SUPERSTRIKE): Save to mouse, as on the PRO X SUPERLIGHT 2. OMM's profile code puts everything G-Lite writes in the same place as on format 7. Not yet tried on a real mouse in G-Lite.
- PRO X SUPERLIGHT 2, PRO X 2 DEX and other mice with profile format 6, 7 or 8: Restore the factory profile. It copies the factory profile over the active one, keeping the profile's name, after checking it reads as this layout. OMM's own restore also copies a factory profile over the user one. Not yet tried on a real mouse in G-Lite.

### Changed

- Mice with profile format 6 to 8 show at most 12 buttons, the slots their profile has.
- Mice with profile format 9 or higher (a G502 X after its latest firmware update reports format 10) show no DPI stages from their profile: read with format 7's layout, they could come out wrong.
- Restore the factory profile is only offered when the mouse says it has one.
- Mice whose onboard profile keeps the report rate in milliseconds (profile formats 2 to 5) only offer rates up to 1000 Hz, the fastest such a profile can hold.
- Mice whose lighting G-Lite can't drive yet (0x8071, like the G502 X PLUS) say "Lighting (not supported yet)" instead of "not supported on this mouse".

## [0.0.35-alpha] - 2026-11-22

### Added

- PRO X SUPERLIGHT 2 and PRO X 2 DEX (onboard profile format 7): Save to mouse. It writes the DPI stages, the default stage, the report rate (for the receiver or the cable, whichever the mouse is on) and the buttons, and leaves the rest of the profile as it was. A backup is made first and the profile is read back after writing. These mice only take their saved DPI stages, so a stage's new DPI reaches the mouse when you save. Not yet tried on a real mouse in G-Lite: the layout and the way to write it come from Featherweight (on a SUPERLIGHT 2) and logitech-onboard-memory (on a DEX), which both checked their writes on the mouse. No factory restore on these mice yet.
- Original PRO X SUPERLIGHT (onboard profile format 4; it calls itself PRO X Wireless): Save to mouse, like the G Pro Wireless: DPI stages, report rate and buttons, with a backup first and the profile read back after writing. Its lighting record is left as it is. Not yet tried on a real mouse in G-Lite: GFlick and onboard-lite wrote this layout on the mouse and read it back. The SUPERLIGHT's light settings are gone from its screen: they drove its status light, which the mouse marks as hidden.
- Newer mice: the Bindings view shows the buttons saved in the profile.
- G600: its screen, read only for now. It shows the active mode's DPI levels, report rate, lighting and its 20 buttons. The G600 doesn't speak HID++: G-Lite reads its feature reports, as libratbag does on Linux. Not yet tried on a real G600: a report would confirm Windows lets G-Lite read them.
- G915 and G915 TKL: the Game view to pick the keys the Game mode key turns off, as on the G815, marked experimental: not tried on one yet, and another project found a G915 kept every key working.
- G915 TKL and G915: a Bindings view, experimental, as on the G815: the G915 TKL's F1–F12 (its G keys) and the G915's G1–G5, saved to the active onboard profile. It only shows when the keyboard reports the button slots expected. Restore the factory profile now brings back their factory bindings too.
- G915 X and G915 X TKL: a Game view that shows the keyboard but can't pick keys yet; they set their Game mode keys through a feature G-Lite doesn't know.
- G915 X and G915 X TKL: their own key pictures, from projects that lit every key on the keyboard: G1–G5 down the left and G6–G9 above F1–F4 on the full size, the media keys, the logo and the brightness key. Still not saved to the keyboard.
- Demo: an original PRO X SUPERLIGHT, a PRO X 2 DEX, a G600, a G915 X and a G915 X TKL. The G915, G915 TKL, G915 X and G915 X TKL are listed together, in that order, and the demo G815 shows its live effects.

### Changed

- G815, G915, G915 TKL, G915 X and G915 X TKL: their key pictures look like the keyboard. The M keys (G6–G9 on the G915 X), Game mode, lighting and media keys are round (in the Game view with their symbols printed on them), the logo is G-Lite's GL in its colour, and the volume roller sits above the media keys. The G915s also show their LIGHTSPEED and Bluetooth buttons, and the G915's numpad + and Enter are two rows tall.
- Mice and the G815's G keys: a button set to no action in G HUB now shows as Disabled.

## [0.0.34-alpha] - 2026-11-21

### Added

- G815: a Game view to pick the keys the Game mode key turns off, on top of the Windows and Menu keys, which are always off. Click a key on the picture to add it or take it off (keys you can pick light up under the pointer); the change reaches the keyboard at once. The Game mode key is outlined on the picture, with its joystick icon. The keyboard forgets the list when it loses power, so G-Lite sends it again whenever the keyboard connects. Presets keep it, and – clears it. The keys show what they type with your Windows keyboard layout.
- G815: Wave also goes up and down, or through every direction (All).
- Keyboards with per-key lighting: live effects that G-Lite draws while it runs, like the Screen effect: Starlight, Echo (keys light up as you type, anywhere in Windows), Audio (bars that follow the sound playing on the PC, turning from your colour to another as they rise, white to red; Solid keeps your colour), Rain, Fire and Aurora. Intensity sets each one's density, height, spread or colour mix. Audio, Rain and Fire go up, down, left, right, out from the centre or in to it. They take a few percent of one CPU core, and pause while the screen is off or locked and, on a wireless keyboard, on low battery, unless you turn that off with the Pause switches beside Intensity. The effects run by G-Lite are marked Live in the list.
- G815: an Intensity slider for Breathe, Cycle and Wave. It shows the intensity the profile has, and Save keeps the one set.
- Reports read the lighting's control, power settings and power mode (0x8071).

### Changed

- Mice and the G815: the Buttons view is now called Bindings.
- G915, G915 TKL and G815: pressing an M key while the Screen effect or a live effect runs stops it, and the keyboard shows that profile's lighting. The running profile's own M key tells G-Lite nothing; to go back to its lighting, click that profile's M button in G-Lite.
- Dropdowns: the picked row is filled green instead of checked.
- Screen effect: Color boost is now called Intensity.
- Keyboards: the effect is picked from a dropdown, which leaves room for more effects. The G815's Brightness slider still stops at its five levels, now without tick marks.
- G512 X 75: Per zone and Keys or Light bar moved to the Lighting box's title row.
- G915, G915 TKL and G815: while G HUB or another app has taken the keyboard off its onboard profiles, the status line says so with a red dot and Save is off, since the save would fail. When the app lets go, the screen reads the keyboard again and M1–M3 come back.

## [0.0.33-alpha] - 2026-11-20

### Added

- Mice: the screen follows the mouse's own DPI button: the stage and DPI change as you press it, and a profile picked with the profile button is read again. The mouse tells G-Lite through its onboard profiles feature (0x8100).
- G815: its own key picture, from Logitech's drawing: the logo above the G keys, M1–M3, MR and Game mode (which don't light and stay dark), the brightness and media keys where they sit, a right Win key in place of the G915's Fn, and a two-row numpad + and Enter.
- Reports read the sectors that onboard profiles point to as macros, so the macro format can be learned, and list the other sectors as unused or unreadable.
- G915, G915 TKL and G815: M1, M2 and M3, next to Revert, show the onboard profile it runs, and switch it. Pressing an M key on the keyboard is followed: the screen shows that profile's lighting and the G-Lite preset goes back to –. Save to keyboard is now Save to M1 (or M2, M3). A switch drops a lighting set live and not saved, without asking, as the M keys do.
- A G815 in the demo.
- G815: a Buttons view for G1–G5, as on the mice: a key with Ctrl, Shift or Alt, a media key, a mouse click, or nothing. They take effect once saved: Save to M1 writes them into that profile. Presets hold the lighting only. Backups give back the G keys with the lighting, and Restore the factory lighting becomes Restore the factory profile, which gives back the factory G keys too.
- Keyboards: the Brightness slider follows the keyboard's own brightness key.
- G815: the Brightness slider stops at the five levels the keyboard has (0, 12, 25, 50 and 100%), marked on the track. Other values dropped to the level below while the slider showed them.

### Changed

- G815: marked as working, after lighting, Save and Restore, M1–M3, the brightness key and G1–G5 were tried on a real keyboard.
- The preset row is labelled G-Lite preset, so it isn't mistaken for a device's onboard profiles, and no preset shows as – instead of None.
- G815: the Lighting box takes the whole width, since the keyboard has no idle settings to show beside it.
- The mouse's Buttons view is now shared with the keyboard screen; it works as before.

### Fixed

- The status line at the bottom of a screen is never cut without a way to read it: a longer text shows whole in a tooltip, and when a button beside it would leave too little room, the text itself takes the click instead.
- G815: after Save to keyboard or Restore the factory lighting, the keys run the new lighting at once. The keyboard kept running its old copy of the profile until an M key was pressed; G-Lite now makes it read the profile again by leaving onboard mode and coming back, which shows as a faint flash of the M key.
- G915, G915 TKL and G815: Dim after and Turn off after no longer offer Never. Saved as never, the G915 TKL dimmed and turned off at once.
- G815: Save to keyboard works without idle times. The G815 is wired and has none, so Save used to refuse; its screen no longer shows Dim after, Dim to and Turn off after.
- G305 (and G304): the lighting is set live and kept by G-Lite, not saved in the mouse's profile, which the mouse ignores (saved, the light went off). G-Lite sets it again when the screen loads and when the mouse is switched off and on, with G-Lite in the tray too.
- Mice: after Restore the factory profile (or a backup), the mouse goes to the restored profile's default DPI stage. The G305 kept the DPI set before, so the screen showed it as a custom stage.
- The log now shows a read the device refuses, with its error, as well as one it doesn't answer. A failed read could leave a screen half loaded with nothing in the log to say why.

## [0.0.32-alpha] - 2026-11-17

### Added

- G915, G915 TKL and G815: Save to keyboard, with Dim after, Dim to and Turn off after. The lighting goes into the keyboard's onboard profile, so it stays without G-Lite. G-Lite backs up the profile first, and Backups can restore an earlier one or the factory lighting. Tried on a G915 TKL.
- MX keyboards: how long the backlight stays on before it fades, with your hands away, with your hands near and while plugged in (Fades after, from 5 s to 1 h). Like the other settings, your choice is kept and sent again when the keyboard comes back.

### Changed

- MX keyboards: the note under Backlight now says the keys light up at the next keypress only when the keyboard is plugged in. On battery, the MX Keys S lights at once and its hand sensor works.
- The G915 TKL is marked Works: it was tried on a real one.

### Fixed

- G915 and G915 TKL: after the keyboard turned itself off, G-Lite's lighting changes didn't show until it was turned off and on. G-Lite now wakes its lighting with each change. Tested on a G915 TKL.
- G915, G915 TKL and the other keyboards G-Lite sets live: the picture shows the ISO layout on ISO keyboards, and the G915 TKL's brightness and media keys sit where they are on the keyboard.

## [0.0.31-alpha] - 2026-11-17

### Changed

- No more dots between words: headings, status lines, menus and the device report use commas, colons and brackets instead, like "Lighting (as on the keyboard)" and "Set by G-Lite, not saved to the keyboard".
- The demo (`--demo`) shows each device's real connection (LIGHTSPEED, USB, Bolt) instead of "Demo", and no "demo" next to the title.
- The G213 is marked Works and the G512 X 75 Partial: both were tried on real ones.
- MX keyboards: while the backlight is off, Automatic shows as off. Under Backlight, the screen says the keys light up when you next type: turned on, the MX Keys S stays dark until a key is pressed.
- Switches that can't be changed look faded, like the sliders.
- MX devices: the status line no longer repeats that buttons, gestures and per-app settings stay in Logi Options+.

### Fixed

- Litra Beam LX and G560: presets now keep the Screen effect and its areas. Turning the Screen effect on, or changing its areas, monitor, colour boost or update rate, enables Update; before, it stayed greyed out.
- Picking a preset while the Screen effect runs also sets its update rate and shows its monitor.
- Two backups taken in the same millisecond no longer share a file name, so the second can't replace the first.

## [0.0.30-alpha] - 2026-11-16

### Added

- Save to mouse on the G502 HERO, G303 and G502 Proteus Spectrum. Their onboard profiles have the same layout as the G Pro Wireless's, so G-Lite saves them the same way, with a backup first and a read-back after. A HERO that has only ever run its factory profile gets its first profile set up, as the G305 does. Untested on a real mouse.
- The G5, G9, G700 and G700s get the mouse screen: DPI and report rate, set while G-Lite runs, not saved to the mouse. The G700 and G700s on their cable or through their own receiver, where they used to show as asleep. Untested on real mice.
- The G500 and G500s get the mouse screen: DPI and DPI stage (up to 8200 on the G500s), report rate, profiles and Save to mouse, the same way as the G9x. Untested on a real mouse.

### Fixed

- MX keyboards: after the brightness keys had been used, G-Lite showed Automatic backlight as off, and changing the backlight could leave it dark. It now shows Automatic, shows the level that's lit, and turning Automatic off keeps that level (or a middle one) instead of turning the backlight off.
- MX mice: the SmartShift threshold is kept when the mouse turns off and on again, instead of going back to its old value (or turning SmartShift back on).
- G9x, G500 and G500s: saving only ever writes the mouse's own profile pages, never its factory ones; a profile list is read only up to its end; and if a save fails halfway, G-Lite puts the profile back as it was instead of leaving a half-written one.
- Litra Beam LX: Try effect's two-colour effect uses the Speed slider's period instead of 50 ms.
- A device's firmware version is the one it runs, when it has more than one.
- Every keyboard picture now has an ISO version, shown when the keyboard reports an ISO layout: the G915, G815, G512 X and the other newer keyboards used to show the US layout. The ISO Enter is drawn as one L-shaped key instead of two.
- The G213's picture matches the keyboard: the numpad's + and Enter are two rows tall, the game mode and light buttons sit above Print Screen and Pause, mute and the volume rocker above the numpad, and play/pause, stop, back and forward in the function row.
- The G213's light button turns the backlight off inside the keyboard, where G-Lite can't see or undo it. Its screen now says to press that button when the keys stay dark.
- On a mouse running its factory profile, buttons set to DPI shift, DPI up, DPI down or other built-in functions show their name instead of "Special 07". Cycle profile, Default DPI, Scroll up and Scroll down are named too, and the G502 HERO's buttons get their names (Sniper, G7, G8…).
- Try effect on the Litra Beam LX sends the smooth colour cycle and smooth colour wave the way the keyboards take them. Before, the light ignored them. Untested on a real light.

## [0.0.29-alpha] - 2026-11-16

### Changed

- With no preset picked, the button next to the presets is now **New…**, which saves the current settings as a new preset, instead of a disabled Update. The preset list is a little narrower, so on a mouse Cancel no longer runs into the Settings and Buttons switch while you name a preset.

### Fixed

- The preset you picked on a device is no longer forgotten when G-Lite quits. It's picked again at the next start, in the tray too, and set on the device if it no longer has it: a G515 or mouse goes back to the lighting saved on it when the preset wasn't saved. If you changed the settings after picking it, your changes are kept and the preset shows its dot.

## [0.0.28-alpha] - 2026-11-15

### Added

- Older G mice and keyboards are listed even when they don't answer G-Lite's usual protocol, so a report can be sent: the G5, G9, G9x, G500, G500s, G700, G700s, G300, G400, G400s, G100s, G600 and MX518 mice, and the G11, G13, G15, G19, G103, G105, G110 and G710 keyboards. They get the info page for now. Untested on real devices.

### Changed

- The tray icon's hover popup looks more like Windows' own tray tooltips: smaller corners, and the tooltip colours of the taskbar's theme. It now sits over the icon and stays put while the mouse moves over it, instead of following the cursor.

## [0.0.27-alpha] - 2026-11-15

### Added

- The G213 ("Gaming Keyboard G213") is recognised and gets a lighting screen: the whole keyboard, or each of its five areas (left to right) in Static. Effects a zone can't do are greyed out. Tested on a real G213.
- The G213 gets Wave, with its direction, and a key picture that shows each zone's lighting. Click a key to pick its zone. It can't store lighting, so G-Lite sets it again at each start.
- The G510 and G510s get a screen: the backlight Off, Static, Breathe or Cycle, its colour, brightness and speed, and presets. Breathe and Cycle are run by G-Lite, so they stop when it quits. Built from its report, untested on a real keyboard.
- Devices on a USB cable without a battery, like the G213, show a USB symbol where the battery goes: in the sidebar, the tray menu, the tray popup and on the device's screen.

### Fixed

- Try effect on the Litra Beam LX no longer fails with HID++ error 0x05: G-Lite now takes control of the light's effects before sending one, and gives it back on Back to G-Lite's colours.
- On the G515, G915, G512 X and other per-key keyboards, a preset now shows it was changed, and Update turns on, after changing the brightness or the Screen effect's settings (monitor, areas, color boost, update rate, smoothing, pauses). Trying to save a preset under a name that's taken now says to use Update.

## [0.0.26-alpha] - 2026-11-13

### Fixed

- A headset charging over USB is no longer listed a second time as its "Battery Charger".
- While a headset charges, its screen and its report show the same battery estimate as the sidebar, instead of a higher one read from the voltage alone.

## [0.0.25-alpha] - 2026-11-13

### Added

- The log shows the updates: each check's result, the download and its checksum, replacing the exe, failures, Skip and Restart, and removing the old exe at the next start.
- Logitech devices that aren't G devices (MX mice and keyboards, the MX Creative Keypad and others) get a screen for their settings: pointer speed, SmartShift, inverted scrolling, the thumb wheel's direction, the backlight, brightness and Easy-Switch, which asks before it switches. What you change is set again when the device comes back. Untested on a real device.
- Reports read SmartShift (0x2110, 0x2111), the thumb wheel (0x2150), the backlight (0x1982) and Easy-Switch (0x1814, and 0x1815 without the computers' names).
- Devices paired to a Bolt receiver are listed: its pairings are read the way Bolt keeps them. Untested on a real Bolt receiver.

## [0.0.24-alpha] - 2026-11-13

### Added

- Older G keyboards that light up through 0x8070 (G512, G513, G PRO keyboard, G810, G910, G410, G413, G213) get a lighting screen: Off, Static, Breathe and Cycle, on all zones or each one, with presets. Live only, and untested on a real keyboard.
- Newer G mice (PRO X SUPERLIGHT 2, PRO X 2, G502 X and others with 0x2202) open on the mouse screen: DPI, the DPI stages saved on the mouse and the report rate up to 8000 Hz. Nothing is saved to them yet. Untested on a real mouse.
- Other G keyboards with 0x8071 lighting (G915 X, G713, G715, PRO X TKL, PRO X 60, G512 X 98 and more) get live lighting, with a key picture picked from their name. Untested on real keyboards.
- G headsets G-Lite can't talk to yet (G735, PRO X 2, G522, A50 X and others) show up in the sidebar, so a report can be sent.
- The G815 opens on the G915's screen.
- The G915's logo, brightness key, media keys and G keys have their light ids, so the key picture and the Screen effect reach them.
- Reports read the newer mice's DPI (0x2202) and report rate (0x8061).
- The Litra screen has a Live on the light picture, like the keyboards and mice: the front light's warmth and brightness and the back light's seven zones, with the running effect. A click on a zone picks it.
- The Litra Beam LX has Try effect, which runs the light's own effects one at a time, to tell which ones light the back light. Reports read where each of its lighting groups sits.

### Changed

- The G560's zones are named Bottom left, Bottom right, Top left and Top right, as checked on real speakers.
- The G515 RAPID TKL no longer gets Save to keyboard: its onboard profile isn't known to match the G515's, so it gets live lighting.
- Report rates of 1000 Hz and up read 1k, 2k, 4k and 8k.
- A selected option that is greyed out is easier to read.
- The Litra's status line says its effects stop if you quit G-Lite, not when you close it: closing only hides G-Lite in the tray.

### Fixed

- The Litra and speaker screens could hit an error when the device dropped out while a colour was being sent.
- On a mouse G-Lite can't save to, moving the DPI slider renamed the current DPI stage button.

## [0.0.23-alpha] - 2026-11-12

### Added

- An Update screen with the new version, its date and what changed since yours. An Update available row in the sidebar opens it, and so does Check for updates in Settings.
- Updates show their progress, and a failed one says why and offers Try again.
- With `--demo`, the update check finds a pretend version, so the Update screen can be tried without installing anything.

### Changed

- G-Lite no longer restarts by itself after an update, automatic ones included. The sidebar shows Restart G-Lite, and until you click it the old version keeps running. The next start runs the new one anyway.
- The device list scrolls when it doesn't fit, and fades at an edge with more devices beyond it.

## [0.0.22-alpha] - 2026-11-12

### Added

- G512 X 75: the keys and the light bar can have their own effect. Turn on Lighting per zone, then pick Keys or Light bar, or click them in the picture. Turning it off gives the bar the keys' effect again. Ripple is for the keys only. The Screen effect still covers both.

### Changed

- The window is 50 px taller, to make room for more settings.

### Fixed

- Switches missed a second click made quickly after the first, which Windows counts as a double-click.
- The G560 and Litra screens kept running the Screen effect (and the Litra its animated effects) after the device was unplugged.
- A device on a receiver that didn't give its name in time was listed under the receiver's name.

## [0.0.21-alpha] - 2026-11-12

### Added

- Litra Beam LX, Beam and Glow: the front light's power, brightness and colour temperature, and on the Beam LX the back light's power, brightness, colours (all seven zones or each one), Breathe, Cycle and Wave (run by G-Lite while it's open) and the Screen effect. Not checked on a real light yet.
- G560 Gaming Speaker: the Screen effect, with four screen areas (one per zone), brightness, colour boost, update rate, smoothing and a pause when the screen is off or locked. The speakers show with a speaker icon.
- G512 X 75: the light bar, as 33 segments under the keys, so the Screen effect lights it too. Its order isn't checked on a real keyboard yet.
- K270/K295: the keyboard shows up, by its wireless id. Its battery shows as full or low, since that's all it reports. A switch uses F1–F12 as media keys.

### Changed

- G512 X 75: the right column is Del, Print Screen, PgUp and PgDn, as G HUB shows it.
- Keyboard Screen effect: the screen picture has a frame, and the pause switches are named "Pause on low battery" and "Pause when screen off or locked".
- Every Logitech device that answers G-Lite shows up in the sidebar, not only G devices, so anyone can send a report for theirs. Devices that aren't G devices only get the info page.

## [0.0.20-alpha] - 2026-11-11

### Changed

- New tray icon: the slanted GL without the disc, sharp at every scaling, white on a dark taskbar and dark on a light one. It switches by itself when the taskbar's colour changes.

## [0.0.19-alpha] - 2026-11-11

### Added

- G560 Gaming Speaker: lighting effects, colour, speed, brightness and presets, live on all four zones at once or on each one. Not checked on real speakers yet.
- The F310, F510 and F710 gamepads show up in D mode (DirectInput), with a report that lists their buttons, sticks and outputs. Nothing on them can be changed yet. In X mode Windows hides them from G-Lite.

### Changed

- Reports read the equalizer's band count and frequencies too.

## [0.0.18-alpha] - 2026-11-11

### Added

- Charging shows as a spark in the battery icon. A device that only reports its voltage (like the G Pro Wireless) shows a level estimated from the charging voltage, keeps the level it had when you plugged it in and counts up from there, and shows 100% when it says it's full.
- A moon with stars replaces the word asleep for a device that doesn't answer.
- G512 X 75: lighting effects, colour, speed, direction, brightness and presets, live on the keys and the light bar. Not saved to the keyboard yet: its onboard files are laid out differently from the G515's. The key picture is built from its layout and not checked on a real keyboard yet.

### Changed

- Devices update live: the receivers say when a device wakes up or goes to sleep, and a device's battery message updates it when charging starts or stops. Every battery is read once a minute and when you hover the tray icon.
- The battery level comes before its icon, and the icons line up on the right in the device list, the tray menu and the hover popup.
- Keyboard reports read the onboard profiles at the size the keyboard gives, so a G512 X 75 report holds its whole 111-byte profile.

### Fixed

- A keyboard on its cable showed twice, once on the cable and once asleep on its receiver.

## [0.0.17-alpha] - 2026-11-10

### Added

- Any mouse button can be changed now, the left one too. While no button is set to Left click, Save to mouse and Update are off, so you can't lose your click.
- Names for the G Pro Wireless buttons: both side pairs and the DPI button underneath.

### Changed

- The tray menu is rounded and lists each device with its battery on the right, then Scan for devices, Settings (opens the window on the settings) and Quit G-Lite. CPU and memory use are in the hover popup.
- A pressed mouse button shows a green band behind its name in the Buttons view, like the selected device.
- The battery level shows without the ~, and the device list is wide enough for 100%.

### Fixed

- The keyboard kept showing the last Screen frame after switching to another effect or pressing Revert, when that lighting matched the saved one.
- The tray menu closed when the hover popup appeared over it.
- The headset screen said it matched the headset when the headset hadn't answered. It now says so, with Try again.

## [0.0.16-alpha] - 2026-11-10

### Changed

- Hovering the tray icon shows a small table: G-Lite's CPU and memory use, each device with its battery, and a new version when there is one. The version number is no longer in the tray tooltip.
- A battery icon next to the battery level in the tray popup, the device list and the device screen. It turns amber at 20% and under.
- The device list is a little wider. The device screen no longer shows when it was read.

## [0.0.15-alpha] - 2026-11-10

### Added

- A Buttons view on the mouse screen, for mice with onboard profiles: pick what each button does (mouse buttons, DPI, scrolling, profiles, media keys, a keystroke, or nothing), and Save to mouse. Press a button on the mouse and its row lights up, so you can tell which one is which. The left button always stays Left click. Presets keep the buttons too, and Revert brings them back.

### Changed

- Mouse presets keep the report rate as the mouse has it, and Revert brings it back. Before, a preset saved without touching the rate didn't keep it.
- Invert scrolling on mice whose wheel can do it (0x2121), like the G502 LIGHTSPEED. The mouse forgets it when it turns off, so G-Lite checks every 5 seconds and sets it again.

### Fixed

- On the mouse screen, Save to mouse stayed on after Revert or picking None, although nothing was left to save.
- A report could stop after the firmware line, though it was complete. The G512 X 75's firmware name ends with a zero byte, which hid the rest of the report in the window and the copy. The firmware now shows in full, and the report drops such characters. Keyboard reports now also read the user and factory profile files, not only the directories, to help add new keyboards.

## [0.0.14-alpha] - 2026-11-10

### Added

- Save to mouse on mice that only have their factory settings, like a G305 never set up with G HUB. The first save adds a profile next to the factory one, which stays as it was; the report rate can then be changed on save. Each step is in the logs.

### Fixed

- Replies from the device could be taken for another program's, if it talked to the same device at the same moment. A report could then list every feature as 0100. Each call now has its own software ID.

## [0.0.13-alpha] - 2026-11-10

### Added

- The G510 and G510s show up, on the info page. Their report lists the keyboard's HID collections and reads its feature reports, to help add them. G-Lite sends them nothing.

## [0.0.12-alpha] - 2026-11-09

### Changed

- Profiles are now presets, kept on this PC. The list holds None and your presets; None, and deleting a preset, bring back what the device has saved. Changes to a preset you leave without Update are kept until G-Lite quits, and come back when you pick it again. Once you change something, the loaded preset gets a dot; Update saves the change into it, and the … menu has Save as new preset, Rename and Delete. As on the keyboard is now Revert, next to Save: with a preset loaded it brings back the preset, with None it brings back what the device has saved. The refresh button is gone: the screen reads the device each time you open it.

## [0.0.11-alpha] - 2026-11-09

### Changed

- Lighting you change on the G515 without saving now stays while G-Lite runs, also when you minimize it or open another device. The keyboard gets its saved lighting back when G-Lite quits, with As on the keyboard, and while the screen is off or locked, so it can dim and sleep on its own. The unsaved lighting comes back when the screen does. While it shows, G-Lite follows its Dim after, Dim to and Turn off after settings itself, counting from your last key press or mouse move on the PC, since the keyboard doesn't dim or turn off on its own while G-Lite controls its lighting.

### Fixed

- Clicking the tray icon while G-Lite was minimized hid it, and the next click left it off screen. It now brings the window back.
- After the keyboard was turned off and on, changing its lighting failed with HID++ error 0x05. G-Lite now takes control of the lighting again, and checks every 3 seconds while unsaved lighting is shown, so it comes back by itself after the keyboard is turned off and on.

## [0.0.10-alpha] - 2026-11-09

### Fixed

- Moving or using the window no longer stutters while the Screen effect runs: the screen is read on a background thread.

## [0.0.9-alpha] - 2026-11-09

### Changed

- G-Lite uses less memory: it lists devices without WMI and reads the key layouts without the JSON serializer, so it loads 19 fewer DLLs. It hands unused memory back to Windows when its window is hidden. The tray menu shows the memory Task Manager shows, not the shared Windows and .NET DLLs.

## [0.0.8-alpha] - 2026-11-09

### Added

- The G915 and G915 TKL, untested: effects, colour, speed, direction, brightness and profiles, on the same screen as the G515, with a picture of each keyboard. The logo follows the keys. G-Lite can't save to these keyboards yet, so it remembers your lighting and sets it again when G-Lite starts and when you open the keyboard. As on the keyboard gives the keyboard its own lighting back.
- Older G devices plugged in with USB that speak HID++ 1.0 now show up, and their report lists their registers and profile pages.
- Screen, a lighting effect that follows your monitor, on keyboards with per-key lighting (G515, G915, untested on the G915). Each zone on the screen gives its average colour to its keys. Pick the monitor, move and resize the zones on a picture of the screen, add up to five, and click or drag across keys to give them to a zone. Color boost, brightness, update rate (100 to 1000 ms) and smooth changes. It pauses, giving the keyboard its own lighting back, on battery below 20% and while the screen is off or locked. It runs only while G-Lite does, isn't saved to the keyboard, and comes back when G-Lite starts. Profiles keep it with its zones.
- The G515's picture follows its layout: ISO keyboards get the <> key, the key next to Enter and the tall Enter.
- The tray menu shows G-Lite's CPU and memory use, updated every second while it's open, and lists your devices with their battery. Clicking one opens G-Lite on it.
- The report lists the per-key lighting ids a keyboard has (0x8081), with its layout, so the Screen effect can be added to more keyboards.
- The report lists the device's product IDs, read from the device (like USB C088, LIGHTSPEED 4079).
- The G9x Laser Mouse: colour and brightness, DPI, the DPI stages of the active profile and the report rate, set live. Save to mouse writes them into the active profile, after a backup, and Backups restores one.

## [0.0.7-alpha] - 2026-11-07

### Added

- Logs, in the sidebar. G-Lite keeps a log of when it starts, the devices it finds and loses, your saves and restores, its backups, every command that changes a device, with the device's answer, and errors. Logs shows it, with calls in a row to the same function on one line. Copy copies the lines shown, Open folder shows `log.txt`, and Clear empties it. At 512 KB the log moves to `log.old.txt`.

### Changed

- Buttons, swatches, toggles, menus and the device list show when they're pressed, not only on hover.
- Every control can be reached with Tab. Space or Enter presses a button, the arrow keys move a choice or a slider, and Page Up and Page Down move a slider by 10. Esc closes a report. A focus ring shows when you use the keyboard.
- The picked option slides to its place and toggles slide. Neither moves when Windows animations are off.
- A problem in the status line, like a half-written save on the keyboard, comes with its own button, such as Restore backup or Open settings, instead of text you click.
- The screen of a device G-Lite doesn't support yet names what the device has instead of listing feature codes. The codes are in the report.
- Grabbing a slider's thumb keeps it under the pointer instead of jumping.
- The mouse's report rate is marked "on save" instead of explained in a paragraph.
- The report's Copy report button is now just Copy, like in Logs.

## [0.0.6-alpha] - 2026-11-07

### Added

- Report, at the top of every device screen, and Create report on a device G-Lite doesn't support yet. It reads what the device supports, without changing anything on it, and shows it as text. Copy report puts it on the clipboard, and Open GitHub issue starts a new issue with it. It holds no serial number, no name you gave the device and no Windows path.

### Changed

- The Settings button shows a gear, and the Report and Backups labels are centred like the other buttons.

### Fixed

- On the G515, previewing the lighting saved on the keyboard, or leaving the screen after a preview, now shows the saved lighting right away instead of up to a minute later.

## [0.0.5-alpha] - 2026-11-06

### Added

- A mouse screen: DPI, DPI stages, logo lighting, report rate and profiles, with a live picture of the mouse. Changes apply right away, and Save to mouse keeps them in the mouse's profile. Moving the DPI slider changes the stage you're on, and saving makes it the stage the mouse starts on.
- G-Lite backs up the mouse's profile before each save. Backups restores one of them or the factory profile, and a damaged profile offers to restore the last good backup.
- A headset screen: sidetone, how long it waits before turning off, the battery and profiles. Test sidetone turns the microphone on for 30 seconds so you can hear yourself.
- G-Lite backs up the keyboard's lighting before each save, keeping the first backup and the last ten. Backups, next to the refresh button, restores one of them or the factory lighting.
- When the lighting saved on the keyboard is half written, G-Lite offers to restore the last good backup instead of only refusing.

### Changed

- A change made while G-Lite is still reading a device is no longer undone when the reading finishes.
- The mouse wheel moves the slider under the pointer: 5% a notch, or one DPI step (50 on the G Pro Wireless).
- A headset with its own wireless receiver shows as LIGHTSPEED, not USB.

## [0.0.4-alpha] - 2026-11-05

### Added

- G-Lite finds your Logitech G devices over LIGHTSPEED, Unifying and Bolt receivers, USB and Bluetooth, and lists them in a sidebar with their connection and battery. Devices that are paired but asleep stay in the list. The list updates when a device is plugged in or out, or when you click Scan for devices.
- Devices G-Lite can't change yet show their connection, battery, firmware and features. When nothing is found, a screen says what to try and links to reporting your device.
- Profiles: save the current lighting under a name, pick it again from the dropdown, or delete it. "As on the keyboard" goes back to what's saved on the keyboard.
- A live picture of the keyboard shows the lighting you're setting.
- A dark, light or system theme, in Settings.
- The GL logo, as the app and tray icon.

### Changed

- The panel is now a window, with your devices on the left and the selected device on the right. Settings and Quit are in the sidebar. The window is no longer always on top.
- Every lighting option stays visible. The ones the effect doesn't use are greyed out.
- A custom colour keeps its own swatch, next to the + that picks a new one.
- G-Lite scales with the display, including when it moves to a screen with a different scale.
- Run on startup follows the switch in Task Manager's Startup apps, where G-Lite shows with com.csmarvz as its publisher.

## [0.0.3-alpha] - 2026-11-05

### Added

- The panel has a taskbar button. Closing it with ✕ sends it to the tray, and the first time this happens a notice says G-Lite is still running there.
- After an update, the panel says which version it updated to.
- Updating works in folders that need administrator rights: Windows asks for permission, and G-Lite keeps running without it afterwards.
- Windows 11 rounds the corners of the panel, Settings and the demo keyboard.

### Changed

- Starting G-Lite by hand opens the panel. Starting with Windows keeps it in the tray, and an automatic update leaves the panel open or closed as it was.
- The status line only takes space when it has something to show.
- Settings are saved in `settings.txt` next to `GLite.exe`, or in `%LOCALAPPDATA%\GLite` if that folder can't be written. Settings changed in earlier versions go back to their defaults.
- The demo keyboard opens only when you click Show keyboard, next to the panel.

## [0.0.2-alpha] - 2026-11-05

### Changed

- No changes to the app. This release is for testing the update from 0.0.1-alpha.

## [0.0.1-alpha] - 2026-11-05

### Added

- A tray panel that sets the lighting on a Logitech G515 LIGHTSPEED TKL without G HUB: Off, Static, Breathe, Cycle, Wave and Ripple, with colour, speed, direction and brightness.
- Idle dim and sleep timeouts, and Run on startup.
- Changes preview live and are written to the keyboard only when you click Save to keyboard.
- A warning when Windows Dynamic Lighting is on, with a link to its settings.
- Checks GitHub for a new version at launch, without delaying it, and shows it in the panel with Update and Skip this version. Update checks and auto-update can be turned on or off, and Check update now checks straight away.
- `--demo` runs the app with a simulated keyboard, shown in its own window, which has three games played on the keys: Blocks, Snake and Mines.
