# To do

The larger pieces have their own plans:

- [G502-plan.md](G502-plan.md): what each G502 still lacks (button names, the G502 X PLUS's lighting, format 10, macros).
- [G815-plan.md](G815-plan.md): the G815's onboard profiles, following M1 to M3, G1 to G5 bindings and macros (most of it for the G915 too).
- [dpi-shift.md](dpi-shift.md): the stage a DPI shift button switches to, in the profile. Built and tried on a G Pro Wireless; a trace and formats 6 to 8 left.
- [devices-to-enable.md](devices-to-enable.md): devices shown but not changed or saved yet (G700, G9, profile formats 9 and 10, the G560's audio visualizer), and what each waits for.
- [g-shift.md](g-shift.md): the G-Shift layer on mice, the G815 and G915 (built), and in software on the G510 and G19 (not built).
- [macros-plan.md](macros-plan.md): making, recording and saving macros on mice, the G815 and G915.
- [audit-2026-12-23.md](audit-2026-12-23.md): what a review of the whole project found: bugs, simplifications, devices, docs and the site, in the order to do them.
- [readability-plan.md](readability-plan.md): the code's readability.
- [webcams-plan.md](webcams-plan.md): the C920 and other webcams, out of scope for now.

## Devices that would add the most

Ranked on 2026-12-02 by how many people own them, how many models one piece of work covers, and how close the code already is.

1. **Classic HID++ headsets** (G733, G933, G935, G635, G535, G533, the other PRO variants): those with sidetone (0x8300) get the headset screen (`FoundDevice.IsHeadset`), untried but on the PRO X Wireless and, from its report, the G733; the others are report only. The headset screen, sidetone, idle turn-off and battery exist for the PRO X Wireless, and HeadsetControl shows these use the same kind of calls (look the indexes up at runtime, don't copy its fixed ones). The G733 and G935 have lighting too. The G733 ([#31](https://github.com/csmarvz/g-lite/issues/31), [its report](reports/g733-0ab5.txt), 0AB5, U1 37.00) gets the headset screen with its lights, turn-off time, sidetone and equalizer, all untried on one: still to ask its reporter whether a light set with persistence 1 survives turning the headset off and on (its zones list persistency capabilities 0, like the G213, which forgot it; if it doesn't, G-Lite would keep the light and send it again when the headset comes back on, which it doesn't notice yet, the dongle staying plugged in), and whether an equalizer band (persistence 2) is heard at once or after a restart. The G935 and the other 0x8070 headsets get the same Lighting section; their zones and names are unchecked. Facts in [research/more-references.md](research/more-references.md#headsets). The PRO X 2 LIGHTSPEED and G522 use Centurion through a bridge, another framing ([research/headsets.md](research/headsets.md)); `Centurion` would take it.
   - **A50 X** ([#40](https://github.com/csmarvz/g-lite/issues/40), [research/a50x.md](research/a50x.md)): the screen is built and untried, with its events, the sidetone sent again on the dock event and both equalizers. Ask its reporter for a report from the new build (its Centurion feature list, settings and equalizer presets) and to try each row, turn the wheel and press the mix buttons with the screen open, and dock and undock the headset. Then: whether the equalizer is heard (HeadsetControl heard it on a Gen 5), whether the battery event or the reply's third byte says charging, and the stream mix (0x0800). The A50 Gen 5 (0B1C) gets the same screen: whether its root answers a lookup (else `KnownIndexes`) needs a report from one.
2. **Saving on the 0x8101 keyboards** (PRO X 60, G512 X 75): live only today. The G515 RAPID TKL saves into the profile it runs, confirmed by its reporter ([G515-RAPID.md](G515-RAPID.md)): `G515Profile.ReadRunning` and `StoreRunning` write one profile into a directory that lists several, and the others need their profile layout checked the same way, from a report that reads every file ([G512X.md](G512X.md): byte 2 and why 0x0008 doesn't answer). Nobody here has a G512 X 75: its report came from a user. The G915 X saves the same way since 2026-12-10, with the G515's 0x63-byte profile and its idle times, built from its report ([#33](https://github.com/csmarvz/g-lite/issues/33), [reports/g915x-40b5.txt](reports/g915x-40b5.txt)) but untried: ask #33's reporter to try a save (a backup is taken), then send a report, and whether the lighting stays after a power cycle and the keyboard dims and turns off at the saved times ([G915X.md](G915X.md), "Saving").
3. **PRO X SUPERLIGHT 2, DEX, PRO X 2, the SUPERSTRIKE and the G502 X PLUS**: built, untested (the PRO X2 SUPERSTRIKE reported working, details not known; PeriHub saved a stage on a real G502 X PLUS in format 5, its #149, as G-Lite writes it when the light isn't changed). On the SUPERSTRIKE, whether a click setting applies live while it runs its onboard profile, and whether Rapid trigger Off (bit 0 cleared) is taken ([superstrike.md](superstrike.md)); then 0x8090 (surface mode) and 0x80E0 (bunny hopping). A report from each, and a try. Format 10, which a firmware update gives the G502 X PLUS, is only read ([newer-mice.md](newer-mice.md), [G502-plan.md](G502-plan.md) step 4).
4. **The 0x8080 keyboards** (G512, G513, G810, G910, G PRO keyboard): untested, not saved, no per-key colours of your own. One report checks the family ([keyboards-8070.md](keyboards-8070.md)). The G910's G keys could be played by G-Lite while it runs, as on the G510, once a report confirms 0x8010 and the M keys' bits ([research/g910.md](research/g910.md)).
5. **Mice on the general mouse screen that aren't named** (G703, G403, G PRO wired and HERO): probably working through `HidppMouse` (formats 2 to 4; OpenMouse saved a G703 on its cable in format 3, [research/more-references.md](research/more-references.md)). A demo device and a trace from the Solaar dump of the G703, and rows in the README and on the site, as the G903 and G903 HERO have. A G903 HERO report would give its 0x8071 clusters (two in the demo, a guess) and factory bindings.
6. **POWERPLAY** (#29, [its report](reports/powerplay-405f.txt)): its logo's lighting works, confirmed by its reporter. G HUB also turns charging off, which no project documents: the mat at index 7 lists no feature for it (0x0001, 0x0003, 0x0005, 0x00C2, 0x8070 and hidden ones), so it's probably a register of the receiver, or one of the hidden features. G HUB also pairs or unpairs a mouse with the mat's receiver (its Connection tab: the receiver's pairing register, as Solaar does it). Unpairing is left out: a mouse with no other receiver would be stranded.
7. **Presets on mice**: a preset made on a G305 X SUPERLIGHT before 0.1.9 kept its screen at "Applied to the mouse, not saved on it yet" until it was made again ([#28](https://github.com/csmarvz/g-lite/issues/28)); why isn't known. Some settings only take effect once saved (the report rate), so a preset applied live is half applied on a mouse.

Items 3 and 4 need reports more than code: ask for them in [#11](https://github.com/csmarvz/g-lite/issues/11).

## Every device screen

- Hide settings that can't be set instead of greying them out. Hide a row when the device doesn't have the setting (Pause stream effect on low battery on a wired keyboard, the Other device toggles it doesn't answer, sidetone or idle turn-off on a headset, a mouse without report rates) and probably when the current effect doesn't use it (Speed for Static, Direction outside Wave, Intensity, Colour for Cycle, the pause rows outside stream effects, Dim to when Dim after is Never), though then rows move as the effect changes. Keep greyed out: a screen still reading or held by G HUB (the mouse's `live`, `ready` elsewhere: hiding would empty it, then pop rows in), settings blocked while an effect runs (Per zone during Screen), and buttons (Save, Revert, Update preset, Flat, Clear, Reset, Add zone). Greyed dropdown items (Ripple on the G512 X's light bar) could go too, which needs index mapping in `Dropdown`.
  - Mouse, Headset, Litra and Mic already lay out with `RowLayout`: their `.Enable(x)` calls become `ShowRow`. Keyboard, Zones, G510 and Other device have fixed layouts and move to `RowLayout` first; Keyboard last (its own lift for the Screen rows, three views).
  - One screen at a time, each with its traces recorded and checked (nearly every `app/tests/*.txt` records the `(off)` states). Then the site screenshots and the code map.
  - The pause toggles' accessible names still read "Pause when screen off or locked" and "Pause on low battery" (kept for the traces): rename them to the new row titles in the same `--record`.

## Mouse screen

- DPI: let a value be typed (2111, say), in the steps the mouse takes.
- Sleep after and Turn off after on formats 6 to 8: the timeouts are at 0x2C and 0x2E there (seconds, little endian; lomm-web, and OpenGMice on a G305 X), where formats 1 to 5 have them at 0x1C. The G305 X SUPERLIGHT's profiles hold 60 and 300 (docs/reports/g305xsuperlight-40bb.txt), the same as its 0x8071 power settings. `MouseProtocol.TimeoutsAt` and `UsesTimeouts` by format.
- Dim lights after and Lights off after (0x1C and 0x1E) are shown only on a mouse with a battery whose factory profile sets them: a wired mouse with lighting may have them too. On a G705 the lights dimmed and went off at the times saved, and the mouse slept as they went off.
- The G705's Color wave in G HUB isn't in its 0x8071 list (00, 01, 0A, 15): G-Lite could draw it over the four 0x8081 LEDs, live only, if that's how G HUB does it.
- Two-colour lighting on the 0x8071 mice that list effect 0x18 (the G305 X SUPERLIGHT): its factory light, `18 3F E1 FF FE AB FD 1B 58 64`, colour 1 at 0–2, colour 2 at 3–5, period at 6–7, intensity at 8 (OMM's smooth star breathing; OpenGMice's Dual colour). Its power-save copy is 0x19 (OMM's smooth wave, OpenGMice's Glow): one colour, the period and intensity at the same place. Today the screen shows no effect for these, and keeps them unless another is picked. Needs a second colour row.

## G602

Facts in [research/g602.md](research/g602.md). No report, no G602 here.

- Today it would get the general mouse screen with nothing to save (no 0x8100), its DPI asked of sensor 0 (libratbag uses sensor 1 and reads the list differently) and 0x8070 lighting, which libratbag skips as not following the spec. First: a report from a real one, with 0x2201 read on sensors 0 and 1 and 0x8080 read (fn 2 `80 2A 00`, fn 3 chunks 1 to 3, fn 5), to confirm the trace in the note.
- Then a `G602` mouse (`IMouse`, like `G300`), told by its wireless id 402C or 0x8080 on a mouse (the keyboards' 0x8080 is per-key lighting): DPI stages (DPI / 250, 250 to 2500) and default stage from the 45-byte profile; the report rate (LGS offers 125, 250, 500) and the DPI shift (byte 2?) once their encoding is confirmed, saved with fn 2 `81 2A 00`, three chunks and fn 4 `82 01 00` after a backup, the rest as read, then read back; the live stage with fn 5 and fn 6; no lighting.
- Bindings later, once each slot's physical button is settled ([J] and [S] in the note disagree).

## Mice and keyboards

- Full power on claim (0x8071 fn 8 `01 01 00`, `G515Profile.Claim`): needed on the G515 (2026-12-18), now also sent to the G915 X, G512 X 75 and PRO X 60 in host mode, untried on those; a refusal is skipped.
- G515 RAPID TKL's Rapid Trigger distance: #48's reporter confirmed it works and saves; their screenshot shows 0.4 mm, the factory file's, so a report after saving another distance would show the new file and its directory entry, and whether it holds after a replug. Per-key actuation points can be saved the same way (0x1B08 kind 0, 206 bytes). Where FN+F5 keeps its values, and whether a save could write over them: try 0x8101 fn 8 with each length on the sectors the directory doesn't list ([research/keyboards.md](research/keyboards.md), Lghub).
- G512 X 75's Analog view: ask an owner whether the values hold once G-Lite takes the lights (host mode, 0x8101 fn 6 `05`, sent after them on connecting; OpenLogi leaves the profile mode alone), and after a profile picked on the keyboard.
- PRO X2 RAPID (C364): 0x8102 and 0x1B08 v2 (0.01 mm), another protocol; needs a G HUB capture.
- The G515's key files placed by sectors: try a macro file over 128 bytes and 12 keys or more on the real G515 (a backup first); only shorter files were tried there.
- G515 RAPID TKL's actuation point and Rapid Trigger (#48): built 2026-12-20 as the Analog view, simplified 2026-12-21 ([G515-RAPID.md](G515-RAPID.md), "The Analog view"): one actuation point for all keys, Rapid Trigger and its distance, from the running profile's, set live through 0x1B08 fn 2 and tags 0 and 1, and Save into the running profile (0x5B, 0x5C, 0x5D cleared, 0x5F `01 04` when Rapid Trigger is on and it names none, a changed distance in a new file), reported working by #48's reporter on 0.1.23-alpha.2 (2026-12-21), and the distance's save after 0.1.23-beta. Next: per-key values; key priority and multi-action (OpenLogi's tags 3 and 2) if the RAPID takes them (its 0x1B08 fn 4 answered error 07). Still open: where FN+F6 keeps FN+F5's value (eleven reports at each level read the same; whether each was saved isn't known).

- PRO X TKL RAPID (C35B): the G515 RAPID's Analog view and saves since 2026-12-22 ([G515-RAPID.md](G515-RAPID.md), "The Analog view"), untried with G-Lite. Needs a report from an owner, before a lighting save if possible: that its light records are at 0x1E to 0x4A as on the G515 RAPID (only its analog bytes are confirmed; no public project shows them), and its factory distance file. Then a try of each. Its picture lacks its five lit media keys (0x96 Brightness, 0x9B Previous, 0x98 Play, 0x9A Next, 0x99 Mute, above the F keys), so per-key colours and the live effects leave them out ([research/keyboards.md](research/keyboards.md), "The PRO X TKL RAPID's lighting").
- G512 X 75 (C35F, [G512X.md](G512X.md)): the Analog view, live only, since 2026-12-22, untried: ask an owner whether a key fires at the point set, after a replug and after a switch scan too, and whether the lighting needs sending again after the scan (OpenLogi does). Needs a report from 0.1.23-alpha.1 or later (the whole directory and files, 0x0008, which didn't answer). Whether it can store them isn't known: ask on OpenLogi's #2817 whether maxishk's G HUB captures show a stored copy.
- G512 X 75 and G915 X: "–" (no preset) may leave the keyboard in host mode (0x8101 fn 6 `05`), its own profile then not running. Seen in the code only: check on a real one before changing it ([audit-2026-12-23.md](audit-2026-12-23.md), 20).
- G512 X 98: the G512 X 75's family (G HUB's firmware note), with analog switches like it, but no USB id, report or feature list here. Once a user sends a report: whether it's the G512 X 75's protocol (0x1B08 v1, 0x1B10, 0x1B20, profiles of 0x6F bytes), then the same entry in `KeyboardKinds` and its key picture. It gets the Analog view already if it lists 0x1B08 and 0x8101.
- G515 TKL, wired (#46, [G515.md](G515.md)): a profile G HUB saved is read and saved over since this fix, untried on a real one. Ask its reporter to save (a backup is taken), then send a report: the profile should keep `00 01` and the name. Then: whether the wired one dims and turns off at the saved times; what Ramp down to off (NV setting 0x0020, a row since this fix, untried) changes when turned off; key bindings through 0x1B05 ([G515.md](G515.md): the file's layout mostly read): the Bindings view (shared with the G815 and G915; keystrokes, clicks, media keys and macros tried on the real G515): a G815 or G915 owner clicking through the new view, and a G915 X or RAPID report with a key bound in G HUB, to give them KeyboardKinds.KeyFiles.
- G915 on its cable (C33E): which index it answers at. [G815-G915.md](G815-G915.md) says 0xFF, untried; keyboard-center and libratbag send to 0x01 ([research/keyboard-center.md](research/keyboard-center.md)). At 0x01 the scan would take the port for a receiver (`Devices.ScanPort` describes directly only a device that answers at 0xFF). A report from a wired G915 settles it.
- G815 on USB (#47, [reports/g815-c33f-20261219-0231.txt](reports/g815-c33f-20261219-0231.txt)): the scan now asks a lost feature-list reply again (`Devices.Describe`); its reporter confirmed 0.1.22-beta works (2026-12-20). Still to do: a rescan that loses a feature still swaps a working screen for the info page (`MainWindow.Apply`); keep the old page when a known device loses its match? Which layout 0x37 is.

- Game mode on the G915 X (#33): its numpad, G keys and media keys can be picked since 0.1.14, from the control list in its second report ([G915X.md](G915X.md), "Game mode"). To try: G5, a numpad key and a media key, each alone, in Game mode; whether G1 to G9 are in that order; Up alone (its id's place in the list looks like Down's). The G915 X TKL's and G512 X 75's lists are still unknown.
- G-Shift ([g-shift.md](g-shift.md), "As built"): the second layer of bindings, since 2026-12-22 on mice of formats 1 to 8, the G600, the G815, G915 and G915 TKL. Works on a G Pro Wireless. To try on the others: a layer G-Lite wrote, what an `FF` slot does, the G502 X's wheel rows, the G600's layer. Not done: the G510 and G19 in software; the keyboards with 0x1B05 files (G515, G915 X, RAPIDs), which need a capture of G HUB saving a G-shift key on one; the G600's G-shift colour.
- Macros: record them and save them to a button or a G key. A macro a device holds shows as `Macro: …` (what it presses); on mice of formats 1 to 5 (6 to 8 experimental), the Onboard macros view (next to Report and Backups) makes and edits them (Once, Sequence with its two parts, Repeat; the type picked while the macro is empty), Macros in the Bindings dropdown picks one from a submenu, Bind in the view sets a button and saves, and Save to mouse writes them to free sectors (the view and saving tried on the G Pro Wireless, the original G502 and the G705). The G815 too (step 5, 2026-12-15): the view on its screen, Macros in the G keys' dropdowns, Bind, Unbind and the save, tried on a real one with Once, Sequence and Repeat, keys, clicks and the wheel; traces for it still to do. Backups hold the sectors their profile's macros use, and a restore puts back those written over since (2026-12-16, tried on a real G Pro Wireless, G815 and original G502 (C07D), all work; still to try on the G9 by saving a macro, changing it twice, then restoring the first backup). Presets keep each macro button's steps and bind them again when applied (2026-12-16, to try: bind a macro, save a preset, change the button, pick the preset). Macros tell copies apart by where each device holds them (`macros.txt`), and the Onboard macros view shows and unbinds the other profiles' buttons, written in place (2026-12-16, tried on a G Pro Wireless and a G815). Accepted as it is (2026-12-17): old steps come back in the list as another macro after an edit and a read before saving, and after an edit of a macro another profile uses (its old steps read there; an edit repoints only the running profile); what the device holds, so nothing is written wrongly. Tried on a G502 LIGHTSPEED too (2026-12-17): Once, Sequence and Repeat saved and played. Next: a restore on a G9. Plan in [macros-plan.md](macros-plan.md).

## G Pro Wireless settings

G HUB has these for the G Pro Wireless (4079, firmware 15.2.26) and G-Lite doesn't yet. Which HID++ feature holds each is still to find: the report's features first ([reports/gprowireless-4079.txt](reports/gprowireless-4079.txt)), then libratbag, Solaar and OMM.

- DPI lighting: Always on (a checkbox).
- Device startup effect: Enable (a checkbox). Done for any device that advertises it in 0x8070 or 0x8071 ([startup-effect.md](startup-effect.md)); the G Pro Wireless's report shows whether it does.
- Low battery mode: Auto (on or off), then Breathing red, Breathing red (primary only), Fixed red or Off.

G HUB's screen also shows Button layout (which side buttons are fitted, four pictures) and "Restore all profile slots to default".

Host mode, if it comes back ([services.md](services.md#host-mode)): the DPI button does nothing there, so G-Lite would cycle the stages itself (the button spy, 0x8110, catching it; the stage set live with 0x2201).

## Microphones

- Yeti Orb and Yeti GX ([microphones.md](microphones.md), #36): built, untried. From the reporter: whether the Orb takes 0x8071 fn 1 without software control, which cluster is where (the meter lights them by index), and whether the voice effects feel right (sensitivity window, fall speed).
- Save to microphone: the Orb's clusters say they can store an effect (byte 6 of fn 0's cluster info is 1). Try flags 0x03 on Save, never on each change.
- The Yeti GX: a report, for its clusters, its 0x8040 brightness (not on the screen yet) and its 0x8081 LEDs (a finer meter).
- The Yeti Studio and other Logitech G microphones: a report each.

## Other Logitech devices from Solaar's and OpenLogi's dumps

Solaar's `docs/devices` has 131 dumps of real devices; [research/solaar-feature-evidence.md](research/solaar-feature-evidence.md) covers only its G devices. The other 86 (MX Keys, MX Keys Mini, MX Anywhere 3, MX Vertical, LIFT, MX Master 4, the original K380, K780, K850, Pop Keys, ERGO M575, M720, Signature M550, older K and M models) list each feature with its version, each 0x1B04 control with its flags and groups, and each setting's value. They're Solaar's decoded text, not bytes, and GPL: facts only. OpenLogi's `fixtures/devices` has raw bytes (MIT/Apache) for 19 devices, the same seven calls each; not used yet: the MX Keys for Mac, Pop Icon Keys, MX Ergo and MX Master 4.

1. An inventory of the non-G dumps, like the G one: model, ids, features, and what the other devices' screen would show for each. It picks the devices for 2 and 3.
2. Features common there that the screen doesn't have:
   - 0x40A2, F1–F12 swap (9 dumps: the original K380, K780, MX Keys…). G-Lite has 0x40A0 and 0x40A3, not this one, so the K380, which gets the K380s's picture, has no F1–F12 row. The K380's dump shows it working.
   - 0x2205, pointer speed (7 mice whose speed isn't a DPI list).
   - 0x2120, high-resolution scrolling (9), and 0x4520, keyboard layout (8): older versions of features G-Lite has.
   - 0x1B00 and 0x1B03: older 0x1B04s, which G-Lite doesn't read.
3. Demo devices and traces from the dumps for the commonest models (MX Keys, MX Anywhere 3, MX Vertical), like the M650's and K380s's from their reports.

## Texts

- Unslop the app's strings.

## Webcams: out of scope for now

The C920 and other webcams: a DirectShow scan and screen of their own, mainly to keep settings the camera forgets when unplugged. Plan in [webcams-plan.md](webcams-plan.md).

## Settings file

- `settings.txt` is replaced with `File.Replace`, which isn't one step: G-Lite killed inside it could leave only `settings.txt.new`, and the next start would write the defaults. A very small window. Reading `.new` at start when `settings.txt` is missing or empty would close it (`Settings.Init`; `macros.txt` the same).

## Code signing

Releases are signed from 0.1.18-beta (`.github/sign.ps1`, `docs/signing.md`) with the Certum open-source certificate, valid until 2027-12-11: renew before then and update `CERTUM_CERTIFICATE_SHA1`. Bitdefender (and the engines that use it: ALYac, Arcabit, Emsisoft, eScan, GData, VIPRE) flagged unsigned releases as `IL:Trojan.MSILZilla`: check whether it still flags the signed ones, and report any as a false positive.

The updater checks a download against `checksums.txt` from the same release, not the exe's signature. To decide: checking the signature too would stop a tampered release, but a mistake in the check, or a certificate changed at renewal, would stop updates for everyone.
