# To do

Only what's left: finished work goes to the CHANGELOG and to its device's doc. The larger pieces have their own plans:

- [G502-plan.md](G502-plan.md): what each G502 still lacks (button names, the G502 X PLUS's lighting, format 10, macros).
- [G815-plan.md](G815-plan.md): the G815's onboard profiles, following M1 to M3, G1 to G5 bindings and macros (most of it for the G915 too).
- [dpi-shift.md](dpi-shift.md): the stage a DPI shift button switches to, in the profile. Left: a trace and formats 6 to 8.
- [devices-to-enable.md](devices-to-enable.md): devices shown but not changed or saved yet (profile formats 9 and 10, the G560's audio visualizer, the G700 through its receiver), and what each waits for.
- [g-shift.md](g-shift.md): the G-Shift layer. Left: in software on the G510 and G19, and the keyboards with 0x1B05 files.
- [macros-plan.md](macros-plan.md): onboard macros. Left: tries on more devices.
- [audit-2026-12-23.md](audit-2026-12-23.md): what a review of the whole project found: bugs, simplifications, devices, docs and the site, in the order to do them.
- [readability-plan.md](readability-plan.md): the code's readability.
- [webcams-plan.md](webcams-plan.md): the C920 and other webcams, out of scope for now.

## Devices that would add the most

Ranked on 2026-12-02 by how many people own them, how many models one piece of work covers, and how close the code already is.

1. **Classic HID++ headsets** (G733, G933, G935, G635, G535, G533, the other PRO variants): those with sidetone (0x8300) get the headset screen (`FoundDevice.IsHeadset`), which works on the PRO X Wireless and the G733; the others are report only, and HeadsetControl shows they use the same kind of calls (look the indexes up at runtime, don't copy its fixed ones). The G733 ([#31](https://github.com/csmarvz/g-lite/issues/31)): a nicer picture, asked for by its reporter; whether its light survives a power cycle (its zones list persistency capabilities 0, like the G213, which forgot it); whether its equalizer is heard. The G935 and the other 0x8070 headsets get the same Lighting section; their zones and names are unchecked. Facts in [research/more-references.md](research/more-references.md#headsets). The G522 uses Centurion through a bridge, as the PRO X 2 LIGHTSPEED does ([research/headsets.md](research/headsets.md)).
   - **A50 X** ([#40](https://github.com/csmarvz/g-lite/issues/40), [research/a50x.md](research/a50x.md)): the screen is untried. Ask its reporter for a report from the new build (its Centurion feature list, settings and equalizer presets) and to try each row, turn the wheel and press the mix buttons with the screen open, and dock and undock the headset. Then: whether the equalizer is heard (HeadsetControl heard it on a Gen 5), whether the battery event or the reply's third byte says charging, and the stream mix (0x0800). The A50 Gen 5 (0B1C) gets the same screen: whether its root answers a lookup (else `KnownIndexes`) needs a report from one.
2. **Saving on the 0x8101 keyboards** (PRO X 60, G512 X 75): live only today. The G515 RAPID TKL's way (`G515Profile.ReadRunning` and `StoreRunning`, [G515-RAPID.md](G515-RAPID.md)) needs their profile layout checked first, from a report that reads every file ([G512X.md](G512X.md): byte 2 and why 0x0008 doesn't answer). Nobody here has a G512 X 75: its report came from a user. The G915 X saves that way, untried: ask [#33](https://github.com/csmarvz/g-lite/issues/33)'s reporter to try a save (a backup is taken), then send a report, and whether the lighting stays after a power cycle and the keyboard dims and turns off at the saved times ([G915X.md](G915X.md), "Saving").
3. **PRO X SUPERLIGHT 2, DEX, PRO X 2 and the G502 X PLUS**: untested; a report from each, and a try. On the SUPERSTRIKE, which works, whether a click setting applies live while it runs its onboard profile, and whether Rapid trigger Off (bit 0 cleared) is taken ([superstrike.md](superstrike.md)); then 0x8090 (surface mode) and 0x80E0 (bunny hopping). Format 10, which a firmware update gives the G502 X PLUS, is only read ([newer-mice.md](newer-mice.md), [G502-plan.md](G502-plan.md) step 4).
4. **The 0x8080 keyboards** (G512, G513, G810, G910, G PRO keyboard): untested, not saved, no per-key colours of your own. One report checks the family ([keyboards-8070.md](keyboards-8070.md)). The G910's G keys could be played by G-Lite while it runs, as on the G510, once a report confirms 0x8010 and the M keys' bits ([research/g910.md](research/g910.md)).
5. **Mice on the general mouse screen that aren't named** (G703, G403, G PRO wired and HERO): probably working through `HidppMouse` (formats 2 to 4; OpenMouse saved a G703 on its cable in format 3, [research/more-references.md](research/more-references.md)). A demo device and a trace from the Solaar dump of the G703, and rows in the README, as the G903 and G903 HERO have. A G903 HERO report would give its 0x8071 clusters (two in the demo, a guess) and factory bindings.
6. **POWERPLAY** (#29, [its report](reports/powerplay-405f.txt)): G HUB turns charging off, which no project documents: the mat at index 7 lists no feature for it (0x0001, 0x0003, 0x0005, 0x00C2, 0x8070 and hidden ones), so it's probably a register of the receiver, or one of the hidden features. It also pairs or unpairs a mouse with the mat's receiver (its Connection tab: the receiver's pairing register, as Solaar does it). Unpairing is left out: a mouse with no other receiver would be stranded.
7. **Presets on mice**: a preset made on a G305 X SUPERLIGHT before 0.1.9 kept its screen at "Applied to the mouse, not saved on it yet" until it was made again ([#28](https://github.com/csmarvz/g-lite/issues/28)); why isn't known. Some settings only take effect once saved (the report rate), so a preset applied live is half applied on a mouse.

Items 3 and 4 need reports more than code: ask for them in [#11](https://github.com/csmarvz/g-lite/issues/11).

## Every device screen

- Hide settings that can't be set instead of greying them out. Hide a row when the device doesn't have the setting (Pause stream effect on low battery on a wired keyboard, the Other device toggles it doesn't answer, sidetone or idle turn-off on a headset, a mouse without report rates) and probably when the current effect doesn't use it (Speed for Static, Direction outside Wave, Intensity, Colour for Cycle, the pause rows outside stream effects, Dim to when Dim after is Never), though then rows move as the effect changes. Keep greyed out: a screen still reading or held by G HUB (the mouse's `live`, `ready` elsewhere: hiding would empty it, then pop rows in), settings blocked while an effect runs (Per zone during Screen), and buttons (Save, Revert, Update preset, Flat, Clear, Reset, Add zone). Greyed dropdown items (Ripple on the G512 X's light bar) could go too, which needs index mapping in `Dropdown`.
  - Mouse, Headset, Litra and Mic already lay out with `RowLayout`: their `.Enable(x)` calls become `ShowRow`. Keyboard, Zones, G510 and Other device have fixed layouts and move to `RowLayout` first; Keyboard last (its own lift for the Screen rows, three views).
  - One screen at a time, each with its traces recorded and checked (nearly every `app/tests/*.txt` records the `(off)` states). Then the site screenshots and the code map.
  - The pause toggles' accessible names still read "Pause when screen off or locked" and "Pause on low battery" (kept for the traces): rename them to the new row titles in the same `--record`.

## Mouse screen

- DPI: a typed value goes to the nearest 50 on a mouse with more than 1000 values (`MouseProtocol`, where `state.Dpis` is thinned), so 2111 can't be set on one that takes it.
- Sleep after and Turn off after on formats 6 to 8: the timeouts are at 0x2C and 0x2E there (seconds, little endian; lomm-web, and OpenGMice on a G305 X), where formats 1 to 5 have them at 0x1C. The G305 X SUPERLIGHT's profiles hold 60 and 300 (docs/reports/g305xsuperlight-40bb.txt), the same as its 0x8071 power settings. `MouseProtocol.TimeoutsAt` and `UsesTimeouts` by format.
- Dim lights after and Lights off after (0x1C and 0x1E) are shown only on a mouse with a battery whose factory profile sets them: a wired mouse with lighting may have them too.
- The G705's Color wave in G HUB isn't in its 0x8071 list (00, 01, 0A, 15): G-Lite could draw it over the four 0x8081 LEDs, live only, if that's how G HUB does it.
- Two-colour lighting on the 0x8071 mice that list effect 0x18 (the G305 X SUPERLIGHT): its factory light, `18 3F E1 FF FE AB FD 1B 58 64`, colour 1 at 0–2, colour 2 at 3–5, period at 6–7, intensity at 8 (OMM's smooth star breathing; OpenGMice's Dual colour). Its power-save copy is 0x19 (OMM's smooth wave, OpenGMice's Glow): one colour, the period and intensity at the same place. Today the screen shows no effect for these, and keeps them unless another is picked. Needs a second colour row.

## G602

Facts in [research/g602.md](research/g602.md). No report, no G602 here.

- Today it would get the general mouse screen with nothing to save (no 0x8100), its DPI asked of sensor 0 (libratbag uses sensor 1 and reads the list differently) and 0x8070 lighting, which libratbag skips as not following the spec. First: a report from a real one, with 0x2201 read on sensors 0 and 1 and 0x8080 read (fn 2 `80 2A 00`, fn 3 chunks 1 to 3, fn 5), to confirm the trace in the note.
- Then a `G602` mouse (`IMouse`, like `G300`), told by its wireless id 402C or 0x8080 on a mouse (the keyboards' 0x8080 is per-key lighting): DPI stages (DPI / 250, 250 to 2500) and default stage from the 45-byte profile; the report rate (LGS offers 125, 250, 500) and the DPI shift (byte 2?) once their encoding is confirmed, saved with fn 2 `81 2A 00`, three chunks and fn 4 `82 01 00` after a backup, the rest as read, then read back; the live stage with fn 5 and fn 6; no lighting.
- Bindings later, once each slot's physical button is settled ([J] and [S] in the note disagree).

## Mice and keyboards

- Full power on claim (0x8071 fn 8 `01 01 00`, `G515Profile.Claim`): untried on the G915 X, G512 X 75 and PRO X 60 in host mode.
- G515 RAPID TKL (#48, [G515-RAPID.md](G515-RAPID.md), "The Analog view"): a report after saving a distance other than 0.4 mm, for the new file and its directory entry, and whether it holds after a replug. Per-key actuation points (0x1B08 kind 0, 206 bytes); key priority and multi-action (OpenLogi's tags 3 and 2) if it takes them (its 0x1B08 fn 4 answered error 07). Where FN+F6 keeps FN+F5's value (eleven reports at each level read the same; whether each was saved isn't known). Where FN+F5 keeps its values, and whether a save could write over them: try 0x8101 fn 8 with each length on the sectors the directory doesn't list ([research/keyboards.md](research/keyboards.md), Lghub).
- G512 X 75's Analog view: ask an owner whether the values hold once G-Lite takes the lights (host mode, 0x8101 fn 6 `05`, sent after them on connecting; OpenLogi leaves the profile mode alone), and after a profile picked on the keyboard.
- PRO X2 RAPID (C364): 0x8102 and 0x1B08 v2 (0.01 mm), another protocol; needs a G HUB capture.
- The G515's key files placed by sectors: try a macro file over 128 bytes and 12 keys or more on the real G515 (a backup first); only shorter files were tried there.
- PRO X TKL RAPID (C35B): the Analog view and saves are untried. Needs a report from an owner, before a lighting save if possible: that its light records are at 0x1E to 0x4A as on the G515 RAPID (only its analog bytes are confirmed; no public project shows them), and its factory distance file. Then a try of each. Its picture lacks its five lit media keys (0x96 Brightness, 0x9B Previous, 0x98 Play, 0x9A Next, 0x99 Mute, above the F keys), so per-key colours and the live effects leave them out ([research/keyboards.md](research/keyboards.md), "The PRO X TKL RAPID's lighting").
- G512 X 75 (C35F, [G512X.md](G512X.md)): the Analog view, live only, is untried: ask an owner whether a key fires at the point set, after a replug and after a switch scan too, and whether the lighting needs sending again after the scan (OpenLogi does). Needs a report from 0.1.23-alpha.1 or later (the whole directory and files, 0x0008, which didn't answer). Whether it can store them isn't known: ask on OpenLogi's #2817 whether maxishk's G HUB captures show a stored copy.
- G512 X 75 and G915 X: "–" (no preset) may leave the keyboard in host mode (0x8101 fn 6 `05`), its own profile then not running. Seen in the code only: check on a real one before changing it ([audit-2026-12-23.md](audit-2026-12-23.md), 20).
- G512 X 98: the G512 X 75's family (G HUB's firmware note), with analog switches like it, but no USB id, report or feature list here. Once a user sends a report: whether it's the G512 X 75's protocol (0x1B08 v1, 0x1B10, 0x1B20, profiles of 0x6F bytes), then the same entry in `KeyboardKinds` and its key picture. It gets the Analog view already if it lists 0x1B08 and 0x8101.
- G515 TKL, wired (#46, [G515.md](G515.md)): saving over a profile G HUB saved is untried. Ask its reporter to save (a backup is taken), then send a report: the profile should keep `00 01` and the name. Then: whether the wired one dims and turns off at the saved times; what Ramp down to off (NV setting 0x0020) changes when turned off.
- Bindings: a G915 owner clicking through the view shared with the G515, and a G915 X or RAPID report with a key bound in G HUB, to give them KeyboardKinds.KeyFiles.
- G915 on its cable (C33E): which index it answers at. [G815-G915.md](G815-G915.md) says 0xFF, untried; keyboard-center and libratbag send to 0x01 ([research/keyboard-center.md](research/keyboard-center.md)). At 0x01 the scan would take the port for a receiver (`Devices.ScanPort` describes directly only a device that answers at 0xFF). A report from a wired G915 settles it.
- G815 on USB (#47, [reports/g815-c33f-20261219-0231.txt](reports/g815-c33f-20261219-0231.txt)): a rescan that loses a feature still swaps a working screen for the info page (`MainWindow.Apply`); keep the old page when a known device loses its match? Which layout 0x37 is.
- Game mode on the G915 X (#33): to try ([G915X.md](G915X.md), "Game mode"): G5, a numpad key and a media key, each alone, in Game mode; whether G1 to G9 are in that order; Up alone (its id's place in the list looks like Down's). The G915 X TKL's and G512 X 75's lists are still unknown.
- G-Shift ([g-shift.md](g-shift.md), "As built"), tried on a G Pro Wireless only. To try on the others: a layer G-Lite wrote, what an `FF` slot does, the G502 X's wheel rows, the G600's layer. Not done: the G510 and G19 in software; the keyboards with 0x1B05 files (G515, G915 X, RAPIDs), which need a capture of G HUB saving a G-shift key on one; the G600's G-shift colour.
- Macros ([macros-plan.md](macros-plan.md)): a restore on a G9 (save a macro, change it twice, then restore the first backup); a preset with a macro (bind one, save a preset, change the button, pick the preset); a macro played on formats 6 to 8, the G915 and the G9x family other than the G9.

## G Pro Wireless settings

G HUB has these for the G Pro Wireless (4079, firmware 15.2.26) and G-Lite doesn't yet. Which HID++ feature holds each is still to find: the report's features first ([reports/gprowireless-4079.txt](reports/gprowireless-4079.txt)), then libratbag, Solaar and OMM.

- DPI lighting: Always on (a checkbox).
- Low battery mode: Auto (on or off), then Breathing red, Breathing red (primary only), Fixed red or Off.

G HUB's screen also shows Button layout (which side buttons are fitted, four pictures) and "Restore all profile slots to default".

Host mode, if it comes back ([services.md](services.md#host-mode)): the DPI button does nothing there, so G-Lite would cycle the stages itself (the button spy, 0x8110, catching it; the stage set live with 0x2201).

## Microphones

- Yeti Orb and Yeti GX ([microphones.md](microphones.md), #36): untried. From the reporter: whether the Orb takes 0x8071 fn 1 without software control, which cluster is where (the meter lights them by index), and whether the voice effects feel right (sensitivity window, fall speed).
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

## Settings file

- `settings.txt` is replaced with `File.Replace`, which isn't one step: G-Lite killed inside it could leave only `settings.txt.new`, and the next start would write the defaults. A very small window. Reading `.new` at start when `settings.txt` is missing or empty would close it (`Settings.Init`; `macros.txt` the same).

## Code signing

The certificate ([signing.md](signing.md)) is valid until 2027-12-11: renew before then and update `CERTUM_CERTIFICATE_SHA1`. Bitdefender (and the engines that use it: ALYac, Arcabit, Emsisoft, eScan, GData, VIPRE) flagged unsigned releases as `IL:Trojan.MSILZilla`: check whether it still flags the signed ones, and report any as a false positive.

The updater checks a download against `checksums.txt` from the same release, not the exe's signature. To decide: checking the signature too would stop a tampered release, but a mistake in the check, or a certificate changed at renewal, would stop updates for everyone.
