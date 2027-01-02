# To do

Only what's left: finished work goes to the CHANGELOG and to its device's doc. The larger pieces have their own plans:

- [G502-plan.md](G502-plan.md): what each G502 still lacks (button names, the G502 X PLUS's lighting, format 10, macros).
- [research/stored-effects.md](research/stored-effects.md): a colour per LED kept on a G502 X PLUS (#54). Saving is built (`EffectStore`), untried: ask an owner for a report first, then a save on the cable, a replug, a second and a third save (the third replaces the first's effect), and whether the lights play from power-on. Not known: what a slot reads after an upload cut halfway (if neither empty nor G-Lite's, it's never used again); how to free one.
- [G815-plan.md](G815-plan.md): the G815's onboard profiles, following M1 to M3, G1 to G5 bindings and macros (most of it for the G915 too).
- [dpi-shift.md](dpi-shift.md): the stage a DPI shift button switches to, in the profile. Left: a trace and formats 6 to 8.
- [devices-to-enable.md](devices-to-enable.md): devices shown but not changed or saved yet (profile formats 9 and 10, the G560's audio visualizer, the G700 through its receiver), and what each waits for.
- [g-shift.md](g-shift.md): the G-Shift layer. Left: in software on the G510, G19 and G710+, and the keyboards with 0x1B05 files.
- [macros-plan.md](macros-plan.md): onboard macros. Left: tries on more devices.
- [audit-2026-12-23.md](audit-2026-12-23.md): what a review of the whole project found: bugs, simplifications, devices, docs and the site, in the order to do them.
- [readability-plan.md](readability-plan.md): the code's readability.
- [research/app-review.md](research/app-review.md): what the facts from G HUB, Options+ and LGS say to fix and add, by device group, and in which order. The calls are in [research/ghub-calls.md](research/ghub-calls.md).
- [research/g29.md](research/g29.md): the G29 works (@jmapagchema). Left: how long the wheel turns by itself when plugged in (the spring waits 5 s, a guess), whether it has a spring of its own then (Linux and SDL send off at the start, G-Lite nothing), the dial's clicks in the picture and as bound keys (a click may be too short for a game), the shifter, the switch to PC mode, which games follow the calibration, and whether the pedals' sensitivity bends them (`joy.cpl`: half pressed no longer reads half).
- [research/rs50.md](research/rs50.md): the RS50 has its screen, untested: an owner's report and tries answer its "To find out" list. Then the lights' colours, dead zones and profile names, and the G PRO wheel, which should work the same: turn it on in `FoundDevice.IsRs50` once a report is in. The other wheels, pedals and shifters are listed with a report, untested. The G27, G25, Driving Force GT and G923 PlayStation share most of the G29's commands ([research/wheels-and-other.md](research/wheels-and-other.md)).
- [webcams-plan.md](webcams-plan.md): the C920 and other webcams, out of scope for now.

## Devices that would add the most

Ranked on 2026-12-02 by how many people own them, how many models one piece of work covers, and how close the code already is.

1. **Classic HID++ headsets** (G733, G933, G935, G635, G535, G533, the other PRO variants): those with sidetone (0x8300) get the headset screen (`FoundDevice.IsHeadset`), which works on the PRO X Wireless and the G733; the others are report only, and HeadsetControl shows they use the same kind of calls (look the indexes up at runtime, don't copy its fixed ones). The G733 ([#31](https://github.com/csmarvz/g-lite/issues/31)): a nicer picture, asked for by its reporter; whether its light survives a power cycle (its zones list persistency capabilities 0, like the G213, which forgot it); whether its equalizer is heard (control-logitech says G HUB's is played by Logitech's audio driver, [research/more-references.md](research/more-references.md#headsets-and-speakers): hide ours there?); its battery on G HUB's curve (#85), against G HUB's own percentage; whether the lights show on one with USB id 0AFE that refuses 0x8070 fn 0, and whether its fn 14 answers; whether Top and Bottom light the right part (the names are G HUB's, matched by location). The G533, G535, G933 and G935: whether Turn off after shows and works. The G935 and the other 0x8070 headsets get the same Lighting section; their zones and names are unchecked. Facts in [research/more-references.md](research/more-references.md#headsets).
   - **G522** ([#56](https://github.com/csmarvz/g-lite/issues/56), [research/g522.md](research/g522.md#to-ask-a-tester)): untried; needs a report and each setting tried, and whether the lights and equalizer survive a power cycle. If not, send them again when the battery check sees the headset go from off to on. Then its cable (0B19). The PRO X 3, G325 and A20 X use the same frames (HeadsetControl).
   - **G735** ([#55](https://github.com/csmarvz/g-lite/issues/55), [research/g735.md](research/g735.md#to-ask-a-tester)): untried; needs a report, then the equalizer it has, its zones' names, and whether a live colour lasts.
   - **G321** ([#72](https://github.com/csmarvz/g-lite/issues/72), [research/g321.md](research/g321.md#to-ask-a-tester)): battery only, untried; needs a report and the percentage checked.
   - **A50 X** ([#40](https://github.com/csmarvz/g-lite/issues/40), [research/a50x.md](research/a50x.md)): volume, mix and sidetone work on a real one (EmperorRosko, Reddit). Ask whether Sidetone Boost is heard as louder (if not, remove it: the headset refused step 7), and whether it distorts. Ask its reporter for a report from the new build (its Centurion feature list, settings and equalizer presets) and to try each row, turn the wheel and press the mix buttons with the screen open, and dock and undock the headset. Then: whether the equalizer is heard (HeadsetControl heard it on a Gen 5), whether the battery event or the reply's third byte says charging, and the stream mix (0x0800). The A50 Gen 5 (0B1C) gets the same screen: whether its root answers a lookup (else `KnownIndexes`) needs a report from one.
   - **A30** ([research/a30.md](research/a30.md#to-ask-a-tester)): works on @felipepastorecosta's (tr3yff on Reddit, #60) since 0.1.32-alpha.1's header. To confirm: Turn off after, the settings read at start, and which end of the mix is the game. Its owner says the microphone's level drops by itself, which no known feature explains. Left out: tones (0x060B), which the phone app has. A third dongle, 9886:0062 (battery-hub #279), isn't listed by G-Lite yet.
2. **Saving on the 0x8101 keyboards** (PRO X 60, G512 X 75): live only today. The G515 RAPID TKL's way (`G515Profile.ReadRunning` and `StoreRunning`, [G515-RAPID.md](G515-RAPID.md)) needs their profile layout checked first, from a report that reads every file ([G512X.md](G512X.md): byte 2 and why 0x0008 doesn't answer). Nobody here has a G512 X 75: its report came from a user. The G915 X saves that way, untried: ask [#33](https://github.com/csmarvz/g-lite/issues/33)'s reporter to try a save (a backup is taken), then send a report, and whether the lighting stays after a power cycle and the keyboard dims and turns off at the saved times ([G915X.md](G915X.md), "Saving").
3. **PRO X SUPERLIGHT 2, DEX, PRO X 2 and the G502 X PLUS**: untested; a report from each, and a try. On the SUPERSTRIKE, which works, whether a click setting applies live while it runs its onboard profile, and whether Rapid trigger Off (bit 0 cleared) is taken ([superstrike.md](superstrike.md)); then 0x8090 (surface mode). On any of them, whether Lift-off distance, Bunny hopping, Sleep after and Turn off after work once saved, at once or after a power cycle ([newer-mice.md](newer-mice.md)). Format 10, which a firmware update gives the G502 X PLUS, is only read ([newer-mice.md](newer-mice.md), [G502-plan.md](G502-plan.md) step 4).
   - **G304 X LIGHTSPEED** ([#64](https://github.com/csmarvz/g-lite/issues/64)): a report, for its factory bindings: the names of its side and DPI buttons are the G305's ([newer-mice.md](newer-mice.md#the-g304-x-lightspeed)).
4. **G710+** ([#63](https://github.com/csmarvz/g-lite/issues/63), [research/g710.md](research/g710.md#to-ask-a-tester)): untried; needs a report and each setting tried.
5. **The 0x8080 keyboards** (G512, G513, G810, G910, G PRO keyboard): untested, not saved. One report checks the family ([keyboards-8070.md](keyboards-8070.md)). Next to build, no tester needed: per-key colours of your own on the G512, G513, G810 and G910, set live and sent again at each start, over the per-key calls the live effects already use; nothing is written to the keyboard's memory. The G910's G keys could be played by G-Lite while it runs, as on the G510, once a report confirms 0x8010 and the M keys' bits ([research/g910.md](research/g910.md)).
6. **G703, G403, G PRO wired and their HERO versions**: untested, probably working through `HidppMouse` (formats 2 to 4). A report from any of them would give its profile format and factory bindings, for the button names (the demo's G703 guesses six buttons). A G903 HERO report would give its 0x8071 clusters (two in the demo, a guess) and factory bindings.
7. **POWERPLAY** (#29, [its report](reports/powerplay-405f.txt)): G HUB turns charging off, which no project documents: the mat at index 7 lists no feature for it (0x0001, 0x0003, 0x0005, 0x00C2, 0x8070 and hidden ones), so it's probably a register of the receiver, or one of the hidden features. It also pairs or unpairs a mouse with the mat's receiver (its Connection tab: the receiver's pairing register, as Solaar does it). Unpairing is left out: a mouse with no other receiver would be stranded.
8. **Presets on mice**: a preset made on a G305 X SUPERLIGHT before 0.1.9 kept its screen at "Applied to the mouse, not saved on it yet" until it was made again ([#28](https://github.com/csmarvz/g-lite/issues/28)); why isn't known. Some settings only take effect once saved (the report rate), so a preset applied live is half applied on a mouse.

Items 3 to 5 need reports more than code: ask for them in [#11](https://github.com/csmarvz/g-lite/issues/11).

## From DviZe.Logitech and deskgear (#80)

Facts and sources in [research/dvize.md](research/dvize.md) and [research/prox2.md](research/prox2.md). Tried on real devices: a PRO X Wireless switched off and on with G-Lite open, and the G515's live Pulsar Point.

- Battery fixes of 2027-01-01, to try: a headset full on its cable; an MX Master or Craft charging; a G Pro Wireless's percentage near empty against G HUB's. The headsets but the G733 (0AB5) keep the straight line from voltage to percent: Solaar's curve fits the G535 better, the others worse.
- Headsets: a Microphone section with Level and Mute, asked for on the G733 by @xvms333 ([#31](https://github.com/csmarvz/g-lite/issues/31)). Its report (0AB5) lists no microphone feature, so both would be Windows' recording level and mute (`IAudioEndpointVolume`), on the microphone Test sidetone finds by name; nothing is sent to the headset. Blue VO!CE is left out: it needs Logitech's audio driver, installed with G HUB ([research/more-references.md](research/more-references.md#headsets-and-speakers)).
- Headsets: a preset picked on the screen while the headset is off isn't sent once it's on, and its name then shows over the headset's own values (`DevicePage.PickSet`).
- PRO X3 SUPERSTRIKE through its receiver (C54F, 0x1895): probably not found. Needs a report from an owner first.
- PRO X 2 and G522: the headset's on/off notice ([research/prox2.md](research/prox2.md)), which would show it at once instead of within 60 s.
- Per-key frames answered busy on the G515 (`KeyboardPage.releaseFirst`): try control-logitech's way on the G815, the last reply waited for before the frame's end and uneven pauses between tries ([G815-G915.md](G815-G915.md)).
- G502 X PLUS: control-logitech says its eight LEDs, left to right, are 3 4 8 7 6 5 2 1. Each LED numbers them (`MousePage.LedNames`): once an owner confirms, name or order them so.
- 0x8071's effects for all the lights (cluster `FF`): reports list them since 2027-01-01. The G515's Pulsar Point plays live since then. With a report of each, add the G705's Color wave, the G502 X PLUS's Wave, and the Litra Beam LX's Try effect with `FF`.
- G203 LIGHTSYNC: Wave (0x04) and Blend (0x0E). G512 X 75: its three signature effects (0x18).
- G515 watch: whether an idle keyboard's unsaved lights go off and on, which setting the idle times (fn 7) before fn 8 would stop. Try on the real one.
- Effects in step across devices: possible on 0x8071 while G-Lite holds the lights. Later.

## Every device screen

- Hide settings that can't be set instead of greying them out. Hide a row when the device doesn't have the setting (Pause stream effect on low battery on a wired keyboard, the Other device toggles it doesn't answer, sidetone or idle turn-off on a headset, a mouse without report rates) and probably when the current effect doesn't use it (Speed for Static, Direction outside Wave, Intensity, Colour for Cycle, the pause rows outside stream effects, Dim to when Dim after is Never), though then rows move as the effect changes. Keep greyed out: a screen still reading or held by G HUB (the mouse's `live`, `ready` elsewhere: hiding would empty it, then pop rows in), settings blocked while an effect runs (Per zone during Screen), and buttons (Save, Revert, Update preset, Flat, Clear, Reset, Add zone). Greyed dropdown items (Ripple on the G512 X's light bar) could go too, which needs index mapping in `Dropdown`.
  - Mouse, Headset, Litra and Mic already lay out with `RowLayout`: their `.Enable(x)` calls become `ShowRow`. Keyboard, Zones, G510 and Other device have fixed layouts and move to `RowLayout` first; Keyboard last (its own lift for the Screen rows, three views).
  - One screen at a time, each with its traces recorded and checked (nearly every `app/tests/*.txt` records the `(off)` states). Then the site screenshots and the code map.
  - The pause toggles' accessible names still read "Pause when screen off or locked" and "Pause on low battery" (kept for the traces): rename them to the new row titles in the same `--record`.

## Mouse screen

- Dim lights after and Lights off after (0x1C and 0x1E) are shown only on a mouse with a battery whose factory profile sets them: a wired mouse with lighting may have them too.
- The G705's Color wave in G HUB isn't in its 0x8071 list (00, 01, 0A, 15): G-Lite could draw it over the four 0x8081 LEDs, live only, if that's how G HUB does it.
- Two-colour lighting on the 0x8071 mice that list effect 0x18 (the G305 X SUPERLIGHT): its factory light, `18 3F E1 FF FE AB FD 1B 58 64`, colour 1 at 0–2, colour 2 at 3–5, period at 6–7, intensity at 8 (OMM's smooth star breathing; OpenGMice's Dual colour). Its power-save copy is 0x19 (OMM's smooth wave, OpenGMice's Glow): one colour, the period and intensity at the same place. Today the screen shows no effect for these, and keeps them unless another is picked. Needs a second colour row.

## G602

- Macros on G4 to G11, played by G-Lite while it runs: the profile has no room for them (3 bytes a button, [research/g602.md](research/g602.md)), but the receiver reports every G button, one set to Disabled too (`G602Buttons`). Needs a macro player (`BindingInput` sends single keys and clicks only), the macros kept on the PC, and listening all the time instead of only while the screen shows. The G510 and G19 could use the same player.

## Mice and keyboards

- Full power on claim (0x8071 fn 8 `01 01 00`, `G515Profile.Claim`): untried on the G915 X, G512 X 75 and PRO X 60 in host mode.
- G515 RAPID TKL (#48, [G515-RAPID.md](G515-RAPID.md), "The Analog view"): a report after saving a distance other than 0.4 mm, for the new file and its directory entry, and whether it holds after a replug. Keys with their own values (#71) are untried on a real one: ask its reporter, who offered to try a build, whether they fire at their points live, after a save and after a replug, and whether a key with Rapid Trigger off among others has it off; their two reports aren't attached to the issue, so ask for them too, for `docs/reports/`. Key priority and multi-action (OpenLogi's tags 3 and 2) if it takes them (its 0x1B08 fn 4 answered error 07). Where FN+F6 keeps FN+F5's value (eleven reports at each level read the same; whether each was saved isn't known). Where FN+F5 keeps its values, and whether a save could write over them: try 0x8101 fn 8 with each length on the sectors the directory doesn't list ([research/keyboards.md](research/keyboards.md), Lghub).
- G512 X 75's Analog view: ask an owner whether the values hold once G-Lite takes the lights (host mode, 0x8101 fn 6 `05`, sent after them on connecting; OpenLogi leaves the profile mode alone), and after a profile picked on the keyboard.
- PRO X2 RAPID (C364): 0x8102 and 0x1B08 v2 (0.01 mm), another protocol; needs a G HUB capture.
- The G515's key files placed by sectors: try a macro file over 128 bytes and 12 keys or more on the real G515 (a backup first); only shorter files were tried there.
- PRO X TKL LIGHTSPEED (C352, 40B0), saving experimental (#74): ask an owner for a report, then to save Static, Wave, an F key and the report rate, and whether they hold after a replug; and whether a G-Shift layer G HUB saves is at 0x60 (not offered until then). One never saved to may run its factory profile, where G-Lite can't save ([research/keyboards.md](research/keyboards.md), "The PRO X TKL's profile lighting").
- G715 (C347, 40A2), saving experimental: ask an owner for a report, then to save Static, Ripple and an F key, and whether they hold after a replug. Ripple shows which record is the keys (G-Lite puts the edge's first, as G715Customizer says; if it's the other way round the keys stay Static). G713 (C348): the same features by an owner's list; needs a report for its 0x8100 profile.
- PRO X TKL RAPID (C35B): the Analog view and saves are untried. Needs a report from an owner, before a lighting save if possible: that its light records are at 0x1E to 0x4A as on the G515 RAPID (only its analog bytes are confirmed; no public project shows them), and its factory distance file. Then a try of each. Its picture lacks its five lit media keys (0x96 Brightness, 0x9B Previous, 0x98 Play, 0x9A Next, 0x99 Mute, above the F keys), so per-key colours and the live effects leave them out ([research/keyboards.md](research/keyboards.md), "The PRO X TKL RAPID's lighting").
- G512 X 75 (C35F, [G512X.md](G512X.md)): the Analog view, live only, is untried: ask an owner whether a key fires at the point set, after a replug and after a switch scan too, and whether the lighting needs sending again after the scan (OpenLogi does). Needs a report from 0.1.23-alpha.1 or later (the whole directory and files, 0x0008, which didn't answer). Whether it can store them isn't known: ask on OpenLogi's #2817 whether maxishk's G HUB captures show a stored copy.
- G512 X 75, G915 X and G316 X (if it has 0x8101): "–" (no preset) may leave the keyboard in host mode (0x8101 fn 6 `05`), its own profile then not running. Seen in the code only: check on a real one before changing it ([audit-2026-12-23.md](audit-2026-12-23.md), 20).
- G512 X 98: the G512 X 75's family (G HUB's firmware note), with analog switches like it, but no USB id, report or feature list here. Once a user sends a report: whether it's the G512 X 75's protocol (0x1B08 v1, 0x1B10, 0x1B20, profiles of 0x6F bytes), then the same entry in `KeyboardKinds` and its key picture. It gets the Analog view already if it lists 0x1B08 and 0x8101.
- G316 X 98 and 75 (#57, [G316X.md](G316X.md)): untested. A report from each: whether the light bar is its own 0x8071 cluster, the 75's lit ids (its bar's are a guess), and the ids of `#` and `<>` on an ISO one. Then ask whether the left Ctrl lights with the live effects.
- G515 TKL, wired (#46, [G515.md](G515.md)): saving over a profile G HUB saved is untried. Ask its reporter to save (a backup is taken), then send a report: the profile should keep `00 01` and the name. Then: whether the wired one dims and turns off at the saved times; what Ramp down to off (NV setting 0x0020) changes when turned off.
- Bindings: a G915 owner clicking through the view shared with the G515, and a G915 X or RAPID report with a key bound in G HUB, to give them KeyboardKinds.KeyFiles.
- G915 on its cable (C33E): which index it answers at. [G815-G915.md](G815-G915.md) says 0xFF, untried; keyboard-center and libratbag send to 0x01 ([research/keyboard-center.md](research/keyboard-center.md)). At 0x01 the scan would take the port for a receiver (`Devices.ScanPort` describes directly only a device that answers at 0xFF). A report from a wired G915 settles it.
- G815: a report from a build after 0.1.34, to see it no longer restarts the keyboard (#84).
- G815 on USB (#47, [reports/g815-c33f-20261219-0231.txt](reports/g815-c33f-20261219-0231.txt)): a rescan that loses a feature still swaps a working screen for the info page (`MainWindow.Apply`); keep the old page when a known device loses its match? Which layout 0x37 is.
- Game mode on the G915 X (#33): to try ([G915X.md](G915X.md), "Game mode"): G5, a numpad key and a media key, each alone, in Game mode; whether G1 to G9 are in that order; Up alone (its id's place in the list looks like Down's). The G915 X TKL's and G512 X 75's lists are still unknown.
- G-Shift ([g-shift.md](g-shift.md), "As built"), tried on a G Pro Wireless only. To try on the others: a layer G-Lite wrote, what an `FF` slot does, the G502 X's wheel rows, the G600's layer. Not done: the G510, G19 and G710+ in software; the keyboards with 0x1B05 files (G515, G915 X, RAPIDs), which need a capture of G HUB saving a G-shift key on one; the G600's G-shift colour.
- Macros ([macros-plan.md](macros-plan.md)): a restore on a G9 (save a macro, change it twice, then restore the first backup); a preset with a macro (bind one, save a preset, change the button, pick the preset); a macro played on formats 6 to 8, the G915 and the G9x family other than the G9.
- Toggle macros ([#51](https://github.com/csmarvz/g-lite/issues/51), asked for on a G102): one press starts the macro over and over, the next stops it. The firmware has none (`03` repeats until the profile changes, and pressing again restarts it, [macros-plan.md](macros-plan.md)), so G-Lite would play it while it runs, and the screen must say so. It must stop, with every key and button released, when the device goes away, the profile changes or G-Lite closes. Not known: how G-Lite hears the button on a G102 without the button doing its own action too. Some anti-cheats may object to input sent from the PC.

## G Pro Wireless settings

G HUB has these for the G Pro Wireless (4079, firmware 15.2.26) and G-Lite doesn't yet. Which HID++ feature holds each is still to find: the report's features first ([reports/gprowireless-4079.txt](reports/gprowireless-4079.txt)), then libratbag, Solaar and OMM.

- Low battery mode: Auto (on or off), then Breathing red, Breathing red (primary only), Fixed red or Off. Probably drawn by G HUB while it runs: no call for it was found in its agent.

G HUB's screen also shows Button layout (which side buttons are fitted, four pictures) and "Restore all profile slots to default".

Host mode, if it comes back ([services.md](services.md#host-mode)): the DPI button does nothing there, so G-Lite would cycle the stages itself (the button spy, 0x8110, catching it; the stage set live with 0x2201).

## Microphones

- Yeti Orb and Yeti GX ([microphones.md](microphones.md), #36): untried. From the reporter: whether the Orb takes 0x8071 fn 1 without software control, whether its clusters are the light's states (idle, in use, soft-muted, muted) and the mute light stays red with an effect set, then a colour per state; and whether the voice effects feel right (sensitivity window, fall speed).
- Save to microphone: the Orb's clusters say they can store an effect (byte 6 of fn 0's cluster info is 1). Try flags 0x03 on Save, never on each change.
- The Yeti GX: a report, for its clusters, its 0x8040 brightness (not on the screen yet) and its 0x8081 LEDs (a finer meter).
- The Yeti Studio and other Logitech G microphones: a report each.

## Other Logitech devices from Solaar's and OpenLogi's dumps

Solaar's `docs/devices` has 131 dumps of real devices; [research/solaar-feature-evidence.md](research/solaar-feature-evidence.md) covers only its G devices. The other 86 (MX Keys, MX Keys Mini, MX Anywhere 3, MX Vertical, LIFT, MX Master 4, the original K380, K780, K850, Pop Keys, ERGO M575, M720, Signature M550, older K and M models) list each feature with its version, each 0x1B04 control with its flags and groups, and each setting's value. They're Solaar's decoded text, not bytes, and GPL: facts only. OpenLogi's `fixtures/devices` has raw bytes (MIT/Apache) for 19 devices, the same seven calls each; not used yet: the MX Keys for Mac, Pop Icon Keys, MX Ergo and MX Master 4.

1. An inventory of the non-G dumps, like the G one: model, ids, features, and what the other devices' screen would show for each. It picks the devices for 2 and 3.
2. Features common there that the screen doesn't have:
   - 0x40A2, F1–F12 as media keys, is in the app, untried (the G413, the original K380): whether on means media keys, and whether it lasts after a replug.
   - 0x2205, pointer speed (7 mice whose speed isn't a DPI list).
   - 0x2120, high-resolution scrolling (9), and 0x4520, keyboard layout (8): older versions of features G-Lite has.
   - 0x1B00 and 0x1B03: older 0x1B04s, which G-Lite doesn't read.
3. Demo devices and traces from the dumps for the commonest models (MX Keys, MX Anywhere 3, MX Vertical), like the M650's and K380s's from their reports.

## Texts

- Unslop the app's strings.

## Code signing

The certificate ([signing.md](signing.md)) is valid until 2027-12-11: renew before then and update `CERTUM_CERTIFICATE_SHA1`. Bitdefender (and the engines that use it: ALYac, Arcabit, Emsisoft, eScan, GData, VIPRE) flagged unsigned releases as `IL:Trojan.MSILZilla`: check whether it still flags the signed ones, and report any as a false positive.

The updater checks a download against `checksums.txt` from the same release, not the exe's signature. To decide: checking the signature too would stop a tampered release, but a mistake in the check, or a certificate changed at renewal, would stop updates for everyone.
