# Keyboard protocol research

Research date 2026-11-08. [Existing keyboard notes](../device-research.md), [G915](../G815-G915.md) and [older effects](../keyboards-8070.md) remain useful. This file adds broader model coverage and distinguishes confirmed feature reports from family assumptions.

## Older RGB keyboards: exact product table

Extracted from [g810-led's Keyboard.h](https://github.com/MatMoul/g810-led/blob/efa3c35e74f01a2ed2346320da8bad411bfe8ed8/src/classes/Keyboard.h), with [pinned snapshot](snapshots.md). g810-led is GPL-3.0; facts only.

| Product | USB PID | Useful reference route |
|---|---|---|
| G213 Prodigy | C336 | 8070 zone effects; five regions, not per-key RGB |
| G410 Atlas Spectrum | C330 | g810-led, keyleds, older per-key protocol |
| G413 Carbon | C33A | g810-led and libratbag; single-color limitations |
| G512 Carbon | C342 | g810-led's named product entry |
| G512 RGB / G513 | C33C | OpenLogi recording says G512, libratbag/g810-led call it G513; retain alias |
| G610 Orion | C333, C338 | g810-led; intensity rather than arbitrary RGB |
| G810 Orion Spectrum | C331, C337 | g810-led/keyleds, per-key lighting |
| G815 | C33F | g810-led and actual Solaar capture; newer 8071/8081 route |
| G910 Spark / Spectrum | C32B, C335 | g810-led; two PIDs, do not retain C335 alone |
| PRO keyboard | C339 | g810-led, keyleds and libratbag |

This table does not claim every non-G815 board exposes exactly the same feature versions. [keyleds](https://github.com/keyleds/keyleds), GPL-3.0, is especially useful for 8080 key enumeration, host animation, device descriptors and layouts. [g810-led-resources](https://github.com/MatMoul/g810-led-resources) holds separate keyboard captures, rather than forcing protocol conclusions from a README support list.

For G910 G-keys, [JSubelj/g910-gkey-macro-support](https://github.com/JSubelj/g910-gkey-macro-support) and its wiki explain disabling the default F-key behavior, consuming G-key reports and emitting host key events. This is a different feature from lighting and from onboard macro storage. It is useful even if G-Lite initially implements lighting only. The bytes, with CReimer/g910-gkey-uinput's: [g910.md](g910.md).

The C33C alias is a concrete naming collision, not resolved by choosing one application's label. Existing OpenLogi fixtures contain a G512 recording with no 8100/8101. A libratbag keyboard definition does not independently prove onboard profiles on that same device revision.

## Original G915 / G913 and G815 / G813

| Family | USB | WPID | Bluetooth | Receiver evidence |
|---|---|---|---|---|
| G915 full-size | C33E | 407C | B354 | OpenRGB C541 and shared C547 |
| G915 TKL | C343 | 408E | B35F | OpenRGB C545 and shared C547 |
| G815 | C33F | — | — | Wired |
| G813 | C232 | — | — | OpenRGB detector; regional-family lead |

References: [Solaar feature captures](solaar-feature-evidence.md) and [OpenRGB detector](https://github.com/CalcProgrammer1/OpenRGB/blob/029758e2260208c6de06eefc7106cd5c462c2310/Controllers/LogitechController/LogitechControllerDetect.cpp). C547 is shared by other keyboards, including the G515. OpenRGB's detector explicitly probes the paired name and sends the G915 X family elsewhere.

Original G915 and G815 reports have `8071`, `8081`, `8040`, `8100`, `8060`, `8010`, `8020` and `8030`; they have no listed `8101`. The original G915 TKL capture also advertises G/M/MR feature IDs, even though its physical layout differs. A feature advertisement must not create nonexistent physical controls in the UI.

The G915 capture filename ending **407E** actually reports **407C** in its contents. This is a filename typo, not a second verified WPID. The [generated table](solaar-feature-evidence.md) retains the source filename but uses its labeled transport IDs.

The hardware profile format remains a capture requirement before saving. The existing G-Lite doc describes format 4 as G915-like; [mouse research](mice.md) adds evidence of format 4 on an original SUPERLIGHT mouse, so this label cannot be used as a device-type discriminator.

## G915 X is a separate family

Read in full on 2026-11-22, with the pictures G-Lite took from them: [../G915X.md](../G915X.md).

Two MIT-licensed focused references were inspected:

- [TheMorpheus407/g915x-heatmap](https://github.com/TheMorpheus407/g915x-heatmap), especially [PROTOCOL.md](https://github.com/TheMorpheus407/g915x-heatmap/blob/50e72459d4e03f1aff7fff41b99f749545ea7b0a/PROTOCOL.md): an author-verified **C356** path, `8071` effects and `8081` per-key batches/commit, G-key/media/logo IDs, host ownership and capture extraction.
- [joshman1019/g915x-rgb](https://github.com/joshman1019/g915x-rgb): author-tested **C359**, 118-address lighting implementation and host profile service. The README's “no existing tool supports it” claim is historical and is not used as a current support fact.

These references refer to different PIDs and have transport wording that needs care. The heatmap document says index FF for its wireless unit and 01 for wired, the reverse of the usual raw receiver convention. This may reflect the Linux virtual HID node and routing level; it must not replace a Windows receiver probe rule without a capture.

[OpenRGB #4461](https://gitlab.com/CalcProgrammer1/OpenRGB/-/issues/4461) is a capture lead cited by the heatmap author. [Solaar #3137](https://github.com/pwr-Solaar/Solaar/issues/3137) is cited for edge/media LED ownership errors. Current [OpenRGB unified HID++ controller](https://github.com/CalcProgrammer1/OpenRGB/tree/029758e2260208c6de06eefc7106cd5c462c2310/Controllers/LogitechController/LogitechHIDPP20Controller) contains G915 X handling, so old claims that only a single small project can control it have aged.

[theo-antonescu/logi-ghub-linux](https://github.com/theo-antonescu/logi-ghub-linux), GPL-2.0-or-later, reports actual testing on **G915 X LIGHTSPEED TKL** and describes `1B05` full-key customization and `8101` profile management instead of original G915 `8010`/`8100`. It claims host lighting works but key remapping/onboard keyboard profiles are incomplete. This is evidence for keeping the families separate, not a complete 8101 schema.

Map full-size wired, full-size LIGHTSPEED, and TKL LIGHTSPEED separately. C356/C359 here are reference-reported identifiers; exact retail variant, WPID and Bluetooth association still need a real G-Lite report. Do not infer all variant IDs from one report.

## G515 mechanical and RAPID

| Model / connection | Evidence | Relevant distinction |
|---|---|---|
| G515 LIGHTSPEED TKL | Solaar capture: USB C355, WPID 40B4, BLE B389; G-Lite tested receiver C547 | 8071v4, 8081, 8040, 8101 |
| G515 TKL wired | logirgb hardware log: C358 | Separate wired product; 8101-based persistent lighting documented |
| G515 RAPID TKL | [logirgb issue search](https://github.com/mevdschee/logirgb/issues?q=Rapid), [RGB.NET PR #447](https://github.com/DarthAffe/RGB.NET/pull/447) | New analog-switch model; do not assign the mechanical G515 file layout |

MIT [logirgb](https://github.com/mevdschee/logirgb) and its [research directory](https://github.com/mevdschee/logirgb/tree/4282d82e00ffb5bd79f96088500a930ca32bc05f/research) provide actual G515 C358 and G502 C08B observations plus mirrors of Logitech feature PDFs. [logitech-g515-onboard](https://github.com/federico-duppa/logitech-g515-onboard), GPL-3.0, is the focused 8101 file-layout reference already used by G-Lite. Respect the existing factory/user file separation and preserve unknown bytes.

The report distinguishes `8071` **version 4** on G515 from older G915 versions. For persistence, idle and software ownership, use the existing [lighting-control notes](../lighting-control.md), but validate each operation on the actual feature version. A PC-side “Save profile” in a small RGB utility may only save its JSON file; it is not evidence of onboard persistence.

## Non-backlit G613

Solaar's report identifies **WPID 4065 / BLE B34F**, battery `1000`, `8010`, `8060`, `1B04`, `1BC0`, keyboard layout/disable and host-switch features. There is no listed RGB feature. It is a useful expansion target for battery/G-key behavior, not a lighting page. Its Bluetooth and LIGHTSPEED modes can have different configurable functions.

## Legacy G-key / LCD generation

| Product | IDs from local LGS | Main references | What to map |
|---|---|---|---|
| G11 | C225 | libg15, g15tools | G/M keys, monochrome backlight; no LCD |
| G13 gameboard | C21C | ecraven/g13, libg15 | RGB backlight, joystick, G/M/L keys, monochrome LCD |
| G15 v1 / v2 | C222 / C227 | libg15, g15daemon, g15tools | 160×43 monochrome LCD, extra keys, fixed-color backlight |
| G19 / G19s | C229 | G19Linux/libg19, Gnome15 leads | 320×240 color LCD, RGB backlight, key events |
| G510 / G510s | C22D / C22E | libg15 forks, Arch threads | LCD and G-keys require separate validation; integrated audio is another interface |
| G103 | C24B | LGS manifests | Extra keys; protocol capture still needed |
| G105 / COD | C248 | LGS manifests, LED SDK capability notes | Single-color backlight and G-key route; no generic 8071 assumption |
| G110 | C22B | LGS manifests, libg15 forks | Red/blue backlight plus G-keys and separate audio |
| G710 / G710+ | C24D in local manifest | LGS, LED capability references | White intensity and key groups; verify exact revision and G-key route |

[netfab/libg15](https://github.com/netfab/libg15) is GPL-2.0, forked from a Gnome15 variant. Inspect its device table and report functions rather than assuming its README list is exhaustive. [ecraven/g13](https://github.com/ecraven/g13) has a focused userspace driver and LCD/input mapping; its README places files without copyright notices in the public domain and identifies MIT-style notices on some files; inspect each file before reuse. [g15tools on SourceForge](https://sourceforge.net/projects/g15tools/) is GPL-2.0 and includes rendering/daemon history. [G19Linux](https://sourceforge.net/projects/g19linux/) is explicitly inactive, GPL-2.0, with separate libg19/libg19draw/g19d repositories.

Historical libraries use libusb and may claim entire interfaces. Their existence does not prove a Windows userspace transport can coexist with the normal keyboard driver. Record GET/SET_REPORT versus interrupt/control endpoint access separately from key decoding.

## Newer-model backlog

G713, G715, PRO X wired/hot-swap, PRO X TKL LIGHTSPEED, PRO X 60, G515 RAPID TKL, G512 X 75 and G512 X 98 need distinct entries and hardware reports. [Solaar #3277](https://github.com/pwr-Solaar/Solaar/issues/3277) is a PRO X RAPID enumeration lead. G512 X 75/98 are named in an [official G HUB firmware note](https://support.logi.com/hc/en-au/articles/43643050172055-Logitech-G-HUB); this establishes product support, not feature IDs. Avoid web searches for bare “G713” or “G715”: they often return ASUS laptop models or Arm GPU names rather than Logitech keyboards.

G413 SE and G413 TKL SE must be distinguished from C33A G413 Carbon. A similar name and white backlight do not prove programmable lighting or software support. Confirm against the model's official support/manual before adding a control path.

## PRO X TKL LIGHTSPEED

From OpenMouse's [keyboard-protocol](https://github.com/OpenMouse-Project/keyboard-protocol/blob/main/docs/logitech-support.md) (AGPL-3.0, facts only, read 2027-01-01), tried there on a real one: USB C352, 40B0 through its receiver, B382 over Bluetooth, firmware 40.00. G-Lite has no report of one.

- 0x8100, not 0x8101 nor 0x1B05: profile format 5, one profile in sector 1, 255 bytes, 12 button slots, F1–F12 by default, laid out as the mice's format 5. F12 (to Ctrl+B and back) and the report rate (byte 0, the interval in ms) were saved, and the rate held after a sleep. 0x8060's setter is refused while the profile runs.
- 0x8071 has one cluster, the keys: Off, Static, Breathing, Cycling, Wave, Ripple (not tried live there). Where the profile keeps its lighting wasn't tried.
- Brightness: 0, 25, 50 and 100 were taken; 55, 60, 75 and 80 read back as 50.
- 0x4523 and 0x1B10 (128 controls) with the G915 X TKL's five factory blocks; its Game mode writes weren't tried.
- 0x1004 fn 1 answered 0 percent with the level at critical, on its battery; G-Lite then goes by the level (`Devices.UnifiedBattery`).

### The PRO X TKL's profile lighting

[macos-utilities](https://github.com/CarlosMatheus/macos-utilities) `keyboard_color_picker` (no licence, facts only, read 2027-01-01 at f5b07bc) saves a colour to a real PRO X TKL (40B0 through a C547), this model only:

- 0x8100 fn 0 `01 05 01 01 01 0C 06 00 FF 0A 04`, the G715's.
- It writes the same Static to all four records, `01 R G B` then zeros, only with 00 at 0xFC; dim and off times little-endian at 0x1C and 0x1E; then fn 1 `01`, fn 3 `00 01` and 0x8071 fn 5 `01 00 00`. Its notes say the read back, the activation and the times were checked on the keyboard; not that the lights were looked at, nor a power cycle.
- Its test's factory profile (how it was read isn't said, its CRC field is FFFF): 00 at 0xFC, records 0 and 1 `01 00 DC FF`, 2 and 3 `01 00 6E 80 00 00 00 0A` (half: the dimmed ones), both times 300 s, 0x50 to 0xCF all FF, so no G-Shift layer.
- A keyboard never saved to can have a blank directory and run 0x0101; it then writes sector 1 and the directory. G-Lite refuses to save there (`ReadProfile`: "runs a factory profile").
- 0x8040 keeps 0, 12, 25, 50 and 100; 37 became 25.
- One 0x8071 cluster, so a record each for keys and edge has no meaning there. No saved Breathing, Cycle, Wave or Ripple record was found.

### The G715's profile lighting

[Lares](https://github.com/NahuelGenchi/lares) (GPL-2.0, facts only, read at aea92ca; issues #23 and #57), tried on a real G715 (40A2, MPK 17.03 build 0017) through its receiver:

- 0x8100, one profile in sector 1, 255 bytes, the CRC last, factory copy at 0x0101, no 0x8101. Byte 0 the interval in ms, F1–F12 from 0x20, dim and off times at 0x1C and 0x1E (60 and 300 s), 0xFF from 0x50 to 0xCF, four records of 11 bytes from 0xD0, 03 at 0xFC. It's format 5 (the log below).
- Factory records: `18` at 0xD0 and `19` at 0xE6 (an effect only the all-cluster list, 0x8071 fn 0 with cluster FF, names), `0A` with a colour at 0xDB and 0xF1.
- 0xD0 is for all the lights and plays only what that all-cluster list has: Wave 0x16, Ripple 0x17, 0x18, 0x19 (also 0x13 and 0x0C, effects uploaded to it). Wave written there played at once and after a power cycle. Static 0x01 and Breathing 0x0A there left every key dark, after a power cycle too; the factory records put back restored it.
- G HUB didn't write these records: it plays its presets live (0x8071 fn 5 `01 03 06`, then fn 1 for each cluster).
- Lares kept the factory's 03 at 0xFC, which is probably why Static stayed dark: see the sector below.

[G715Customizer](https://github.com/catpuriel/G715Customizer) (MIT, read at edecd21; its author has a G715) saves colours, effects, idle times and F1–F12 to sector 1, and its tests hold a real sector whose lighting isn't the factory's (by its comments G HUB's; CRC EF4D):

- 00 at 0xFC and Static in all four records, `01 F5 52 FF 02` at 0xD0 and 0xDB, `01 7A 29 7F 02` (half) at 0xE6 and 0xF1. So 00 is an effect per record and 03 the factory effect over all the lights, as on the G502 X PLUS. The project keeps the byte as read, so a save over the factory profile would leave 03.
- Its comments, "verified on hardware", have the edge lights in records 0 and 2 and the keys in 1 and 3, the other way round from 0x8071's clusters (0 the keys, 1 the edge). Not confirmed elsewhere; the sector has the same colour in both.
- The G-Shift layer is at 0x60, filled with F1–F12; the name at 0xA0. The dim time reads FFFF (never), the off time 300 s.

A wired G715's log ([piper#1123](https://github.com/libratbag/piper/issues/1123), C347): 0x8100 fn 0 `01 05 01 01 01 0C 06 00 FF 0A 04` (format 5, one profile, one factory profile, 12 buttons, 6 sectors, 255 bytes, a G-Shift layer by byte 9), directory `00 01 01 FF`, sector 1 as Lares' (CRC A9F7). 0x8071 cluster 0 (location 1): Off, Static, Breathing, Cycle, Wave, Ripple; cluster 1 (location 5): five, no Ripple. 0x8060 `8B`: 125 to 1000 Hz.

Its brightness has the same five levels (0, 12, 25, 50, 100; 60 read back as 50, [lares#58](https://github.com/NahuelGenchi/lares/pull/58)).

G713 (C348, AB16): an owner's feature list ([OpenLogi#886](https://github.com/AprilNEA/OpenLogi/issues/886#issuecomment-5428204596), 2026-08-26, U158.01 build 0014) has the G715's 0x8071 v3, 0x8081 v2, 0x8010, 0x4522, 0x8040, 0x8060 and 0x8100, and no 0x8101. Its 0x8100 info and profile weren't found; G HUB's descriptor ([app-device-detail.md](app-device-detail.md)) gives it the G715's zones, effects and F-key row.

## PRO X TKL RAPID direct capture follow-up

[Gabriellaines/RigDeck's hardware document](https://github.com/gabriellaines/rigdeck/blob/b9a89b3d8a141922c54b4ba6de3eaae1bcf980e6/docs/protocols/logitech-pro-x-tkl-rapid.md), GPL-3.0, was inspected directly after discovery through logirgb. It records **USB 046D:C35B**, wired interface 2, index FF, firmware U1 70.04 build 0020, HID++ 4.2. The recorded feature list includes **8071v4, 8081v0, 8040v0, 8101v0, 1B05v1, 1B08v0**, keyboard layout/disable and control-list features.

This gives a concrete new device row, rather than just the earlier Solaar enumeration issue. Its reported observations include:

- 8101 files tagged 1B08 for per-key actuation/rapid trigger, 1B05 for key customization, and 8101 for profiles; CRC-32 accompanies file operations.
- Analog key IDs follow a physical matrix order and do **not** match USB HID usages or RGB LED IDs. Do not reuse the RGB layout map for switch-depth settings.
- 1B08 function 2 enables rapid trigger; function 3 controls a key-depth stream. The author measured dropped depth events while typing quickly, so it is diagnostic telemetry rather than a complete reliable key-state feed.
- A single-key actuation write was experimentally observed live, but the stored directory/profile was unchanged and a profile switch reset the value. Therefore “commit” in this file API is not by itself proof of permanent saving.
- Host per-key lighting needs an ownership handshake and frame commit. Media/brightness LED IDs differ from the original G915. Profile changes can wipe host settings; a background service reapplies them.

[OpenMouse-Project/keyboard-protocol](https://github.com/OpenMouse-Project/keyboard-protocol/blob/main/docs/logitech-support.md), AGPL-3.0, facts only, read 2026-12-19: its author inspected G HUB 2026.10 and lists 0x1B08's functions as 0 capabilities (long), 1 get Rapid Trigger, 2 set Rapid Trigger, 3 set key-travel events, 4 get key priority, 5 set key priority; its driver calls them on a G915 X TKL (which, per its own notes, doesn't list 0x1B08). G HUB's per-key actuation rows (`F1b08AnalogKeysTag`) are `<control index> <value BE16>`, sent through 0x8102's tags on the keyboards that have it, and its legacy profile tags are 0x0123 (actuation point) and 0x0124 (Rapid Trigger). The G515 RAPID TKL (C363) and PRO X TKL RAPID (C35B) are listed by id only. The G515 RAPID's own files hold 2-byte `<key> <value>` pairs instead ([../G515-RAPID.md](../G515-RAPID.md), "Analog settings"). G-Lite's report calls fn 0, 1 and 4, the getters.

### RigDeck's analog details, read 2026-12-20

From the same RigDeck document (GPL-3.0, facts only; G HUB 2026 captures over usbmon, tried on a real PRO X TKL RAPID, C35B, U1 70.04). Its features are the G515 RAPID TKL's, the hidden ones included (0x18A1, 0x920B, 0xF008), and its storage matches the G515 RAPID's report (profiles of 0x6D bytes in files 08 to 0A, a 0x1B08 file of 0xBE bytes in 0B, one of 0xCE bytes, 102 keys, listed as entry 7 in file 10 there and entry 06 in file 0F on the G515 RAPID).

- 0x8101 fn 0 answers `01 02 00 80 05 80 7F 7F 07 14 FF FF FF 20 03 07`; fn 1 `00 <offset> 00` (offsets 0x00, 0x10, 0x20) lists file slots: `01 02 12 13 03 0C 0D 0E 0F 07 30 40`, then 3-byte slots `E0 1B 08`, `E1 1B 08`… (0x1B08 E0 to E3, 0x1B05 E1 to E3), `FF` ends. Not known to only read, so not in `Report.Reads`.
- 0x8101 fn 8 `<bank> <sector> <length BE16>` opens a file for reading (bank 1 the factory copies, 0 the writable flash), fn 12 `<offset BE16>` reads 16 bytes of it: the calls G-Lite's report and `G515Profile` already make. The directory is 0x400 bytes at most.
- The 0x1B08 files are a count (BE16), then `<key id> <value>` pairs, values in 0.1 mm. Live file 0: the actuation point per key (102 ids; G HUB's default 0x14, 2.0 mm, on that keyboard; G HUB's "all keys" changes 0x00 to 0x56, the 87 keys, the other 15 ids being other layouts' keys). Live file 1: the Rapid Trigger keys and their distance, one value per key for press and release (empty is off; `00 01 1D 0A` is W at 1.0 mm). Live files 2 and 3: unknown, G HUB writes them empty (`00 00`), and 0x1B05's files 1 to 3 too at its start.
- Key ids follow the switch matrix (ANSI, mapped with the depth stream): 0x00 to 0x0C Esc, F1 to F12; 0x0D to 0x1A `` ` `` 1 2 3 4 5 6 7 8 9 0 - = Backspace; 0x1B to 0x24 Tab Q W E R F D S A CapsLock; 0x25 to 0x36 LShift Z X C T Y U I O L K J H G V B N M; 0x37 to 0x41 , P [ ] \ Enter ' ; . / RShift; 0x42 to 0x49 LCtrl LWin LAlt Space RAlt Fn Menu RCtrl; 0x4A to 0x56 PrtSc ScrollLock Pause PgUp Home Insert Delete End PgDn Up Right Down Left. Not the lighting's ids (those are HID usage − 3, as on the G515).
- Setting them live (G HUB's order: file 0, then 1, then 3): 0x8101 fn 2 `<length BE16> 00`, fn 3 with 16 bytes at a time (each answered `00 <chunk counter>`), then fn 9 `1B 08 <file> 02 <length, 3 bytes BE> <CRC32 BE>` (standard CRC32 of the data). Takes effect at once, in onboard mode (fn 6 state `03 00 01`), no host mode. Tried: W alone at 1.0 mm fired at 1.0 mm, E at 2.0 mm (CRC32 `F41D75CF`, G HUB's).
- Live only: the directory and profiles are unchanged afterwards, and a profile switch (FN+F2 to F4) brings back the stored values; RigDeck watches fn 6's state and sends them again (within about a second). fn 9 `1B 08 <file> 00 <entry> <length BE16> <CRC32>` puts back the stored copy of a listed entry (G HUB's reset to default; G-Lite's profile pick is the same call with `81 01`).
- Rapid Trigger also needs 0x1B08 fn 2 `01` (its master switch, `00` off), which G HUB sends before the files; with file 1 alone, keys still released at about 1.5 mm.
- 0x1B08 fn 0 answers `01 05 80 28` there, `28` read as 4.0 mm of travel (the G515 RAPID answers `01 05 80 19`, 2.5 mm, its top actuation level); fn 1 `00…`; fn 3 `01` starts a key-depth stream (events fn 0 `<key id> <depth in 0.1 mm>`), lossy when typing fast, `00` stops it.
- Storing: 0x8101 fn 7 `<bank 0> <sector> <length BE16> <CRC32>` writes the staged buffer to a sector. G HUB's onboard save it captured wrote an empty directory (`<CRC32> 00 FF`) first, then the profiles (08 to 0A) and the Rapid Trigger file (0B), then the new directory, and put all three profiles back to their factory copies. RigDeck doesn't store yet.
- Not covered: the Customizable Analog Profile (the G515 RAPID's FN+F5, state entry FD), and the 0xBE file's meaning (94 keys, `05` there, `04` on the G515 RAPID; the G515 RAPID's profiles name it at 0x5F when Rapid Trigger is on, so probably the stored Rapid Trigger distances).

### OpenLogi's G512 X 75 analog adapter, read 2026-12-20

[AprilNEA/OpenLogi #2817](https://github.com/AprilNEA/OpenLogi/issues/2817) and its stacked pull requests by maxishk, open and unmerged then (Apache-2.0; [#2818](https://github.com/AprilNEA/OpenLogi/pull/2818) the HID++ features, [#2821](https://github.com/AprilNEA/OpenLogi/pull/2821) the analog adapter, files `crates/openlogi-hidpp/src/feature/{analog_keys,control_list,switch_swapability,profile_management}.rs` and `crates/openlogi-device/src/write/analog/{tags.rs,golden.json,keymap.json}`): from G HUB 39.1.2 USB captures, checked on a wired G512 X 75 (C35F, U1 81.05 build 0020) under Linux. Its features: 0x1B08 v1, 0x1B10, 0x1B20 v0, 0x8101, 0x8071 v6 (two clusters, keys and a 33-LED bar), 0x8061.

- **Key ids are the keyboard's own 0x1B10 control list indexes** ("ControlList slot"), not a fixed map: 0x1B10 fn 1 `<index>` gives eight control ids (BE16). The G512 X 75's list starts Tab, `` ` ``, 0x014C, Caps Lock, LShift, F1… (W at 0x10, A at 0x19), not the RAPIDs' order, so each keyboard's ids come from its list. On the G515 RAPID's report this holds too: file 0F's 102 ids are exactly the 102 non-empty entries of its control list (index 0 0x014C Esc, 1 0x00F6 F1, 0x0D 0x010B `` ` ``, 0x3B 0x011E `\`), so G-Lite's `GameMode.Controls` and `ControlUsage` (control id to HID usage) name every analog key on any layout.
- Four live tags of 0x1B08, written with 0x8101 fn 2 `<length BE16>`, fn 3 (16 bytes each; the reply's counter ignored, a failed block restarts from fn 2) and fn 9 `1B 08 <tag> 02 00 <length BE16> <CRC32 BE>` (golden: `1B 08 00 02 00 00 B8 BF 33 2F 86` for a 184-byte actuation tag):
  - tag 0, actuation: count (BE16), then `<index> <0.1 mm>`; G HUB lists every analog key (91 on the G512 X 75; 2.0 mm `14` by default, one key at 1.2 mm in its sample).
  - tag 1, Rapid Trigger distances: the same (`00 01 19 03`: A at 0.3 mm).
  - tag 2, multi-action (at most 50): count, then per key `<index> <second point, 0.1 mm> <2 or 4 actions>` and 6-byte actions, `80 02 00 <usage> <event> <event>` or `90 00 00 00 00 00` for none (events `12 31` combined, `32 32` alternate, `20 03` the second point's); the second point at least 0.2 mm below the key's actuation.
  - tag 3, key priority: count, then `<index a> <index b> <mode> <fully pressed>`, mode 0 distance, 1 last, 2 first, 3 second, 4 neutral (`00 01 19 1B 01 00`: A and D, last pressed wins).
  - After the upload, 0x1B08 fn 2 (Rapid Trigger), fn 3 (travel events) and fn 5 (key priority) take `01` or `00` in their first byte.
- Volatile: the G512 X 75 forgets them at every power cycle, and G HUB writes the four tags again; OpenLogi does too, after a reconnect and after the keyboard's switch scan. Nothing written to flash, the profile mode left alone.
- 0x1B08 v1 fn 0: the travel limit is bytes 3 and 4 (BE16, 0.1 mm), the first three bytes unknown (the RAPIDs' v0 answers one byte there: `01 05 80 19`, `… 28`). Travel events (fn 0, after fn 3 `01`): `00`, then up to five `<index> <travel BE16>`, `FF` for an empty slot (the PRO X TKL RAPID's v0: `<key> <depth>`, per RigDeck).
- 0x1B20 (the G512 X 75's swappable switches; the RAPIDs don't list it): fn `<selector>` reads a 16-byte mask, a bit per control list index (selector 0 the installed TMR switches), a scan can be started, its event fn 0 reports a change, and 0x8071's event fn 3 `02 00 80` the end of the scan's animation. Analog settings apply only to TMR keys.
- 0x8101 fn 6 `0F` reads the active slot without changing mode (`03 00 01`; G-Lite sends `00`), `05` host mode, `00` onboard; profiles are 111 bytes (0x6F) in files 8 + slot, its stored Game mode mask at bytes 76 to 91. Host mode is needed for live lighting on that keyboard.

Do not transfer G-Lite's mechanical G515 persistent-lighting encoder wholesale into this analog keyboard just because both have 8101. Preserve feature-tagged files and the separate matrix/key/LED identifier spaces.

### 0x8101's storage: which files are free, read 2026-12-22

From OpenMouse's onboard driver ([keyboard-protocol](https://github.com/OpenMouse-Project/keyboard-protocol) `src/logitech/onboard.ts`, AGPL-3.0, facts only; saves tried on a G915 X TKL LIGHTSPEED) and G HUB's USB captures on a G515 RAPID TKL (chrisheib in [mevdschee/logirgb#4](https://github.com/mevdschee/logirgb/issues/4), U1 78.00 build 0004), checked against our own reports:

- A "file" number is a **128-byte sector**, and a longer file takes the sectors after it too. fn 0's bytes 2-3 are the sector size (`00 80`) and byte 7 the last user sector (`7F`): the same on the G515 TKL (C358, logirgb), G515 RAPID TKL, PRO X TKL RAPID and G915 X. The user directory has 0x400 bytes, sectors 00 to 07, so files start at 08.
- It explains every directory seen: on the G515 RAPID, 0B (190 bytes) takes 0B and 0C, and the per-key file (206 bytes) is at 0D, or at 0F (0F and 10). No directory in `docs/reports` overlaps read this way.
- A free place is a run of enough sectors from 08 to 7F that no listed file covers. OpenMouse writes there, reads it back, then moves the directory.
- An entry's bytes 3-4: the top two bits a kind, the low 14 the length. The kind is fn 9's tag: 0x1B08 kind 0 the actuation points, 1 Rapid Trigger's distances; 0x1B05 kind 0 the macros, 1 the bindings; 0x8101 kind 1 a profile.
- **G HUB stores Rapid Trigger's distance as such a file.** Copying a desktop profile to M1, it wrote the profile (109 bytes, 08), the actuation points (206 bytes, 09), the distances (178 bytes, 88 keys at `04`, 0B, entry 06) and a six-entry directory; all read back after unplugging. The actuation point then changed to 1.0 mm: a new file at 0D, entry 05 replaced by 07, the profile's byte 94 (0x5E) `07`; the distance's entry 06 and file as they were. How the keys behaved wasn't checked.
- On FN+F5 there, a lighting save by logirgb ran profile 1 and FN+F5 stopped switching until the keyboard was unplugged.

### The PRO X TKL RAPID's analog settings, saved on a real one, read 2026-12-22

[HolyJoey/Lghub#3](https://github.com/HolyJoey/Lghub/pull/3) by RetroGamerGER (MIT, open then; `rapid_profile.py`), developed on a wired PRO X TKL RAPID (C35B, U1 70.04 build 0020) and read back there after a replug:

- Its 109-byte profiles hold the G515 RAPID's analog bytes at the same places: 0x5B the actuation point, 0x5C Rapid Trigger, then four links of two bytes, 0x5D the actuation file, 0x5F the distances, 0x61 and 0x63 (probably 0x1B08's tags 2 and 3, multi-action and key priority). `FF` none, `00 <number>` a user directory entry.
- It saves both files: the new file, the profile, then the directory, each read back; both kinds of file with an entry of kind 0 (G HUB gives the distances kind 1), 102 keys (0x00 to 0x5C, 0x64 to 0x6A, 0x6E, 0x6F), values 1 to 40. A file another profile names is copied, else written in place. That a key fires at the saved values isn't said.
- Files take 128-byte sectors there too. **0x8101 fn 8 answers error 4 for a length that matches no file at that sector**, so it tries every length from 1 to 1024 to tell a free sector from one holding a file the directory doesn't list. The same try on a G515 RAPID could find where FN+F5's values are.
- After a save it loads the file without running the profile, which would reset the lighting: fn 9 `1B 08 00 00 <entry> <length BE16> <CRC32>`.
- 0x1B08 v0 there: fn 1 reads Rapid Trigger's switch; fn 4 to 6 answer invalid function (its [issue 2](https://github.com/HolyJoey/Lghub/issues/2)), as fn 4 does on the G515 RAPID. Live lighting with 0x8071 fn 5 and fn 1 alone, no host mode.

### The PRO X TKL RAPID's lighting, read 2026-12-22

Three projects drove the lights of a real one (C35B, U1 70.04 build 0020), all live:

- [undownding/MyDeviceCenter#4](https://github.com/undownding/MyDeviceCenter/pull/4) (no licence, facts only; its `docs/hardware-controls.md`): 0x8071 v4 with one cluster of 6 effects, 0x8081 v0, 0x8040, US layout 1. 0x8071 fn 5 `01 03 00`, a Static with flag 01 (RAM), then 0x8081: the colours held over 3 minutes, **without host mode**, and fn 5 `01 00 00` gave the profile's own light back at once. The colours can't be read back.
- RigDeck (GPL, facts only): fn 5 `01 03 07`, fn 8 `01 01 00`, fn 5 `01 03 05`, then the same; `01 00 00` to give them back. A profile switch brings the profile's light back.
- Lghub#3 (above): fn 5 and fn 1 with flag 01, no host mode.

G-Lite sends fn 5 `01 03 04` and fn 8 `01 01 00`, as on the G515 RAPID.

- 92 keys light, each checked by eye: the 87 at the G515's ids (Fn 0x6F, Menu 0x62), and five round keys above the F row, Brightness 0x96, Previous 0x9B, Play 0x98, Next 0x9A, Mute 0x99. RigDeck and [Solaar#3276](https://github.com/pwr-Solaar/Solaar/pull/3276) found the same five. RigDeck says Fn has no LED; MyDeviceCenter lit it.
- Not lit: the G logo, the Game mode key, the volume wheel. Caps Lock's light is a white one of its own. 0x8081 also lists 0x2F, 0x61, 0x63 to 0x67 and 0xFE, which light nothing.
- 0x8081 answers error 8 (busy) when pushed. A full frame takes 21 messages, about 46 ms.

**Its profile's light records are in no public project.** RigDeck read the 0x6D bytes and gives only the name; Lghub#3 reads and writes the analog bytes and its tests' profiles are made up; PeriHub reads nothing of the profile ([its #146](https://github.com/hex-dump/perihub/issues/146)). G HUB sends the onboard effect live as fn 1 `00 01 <colour> 02 00 00 00 00 00 00 01`, the G515 RAPID's record of a Static (`01 <colour> 02`), which fits the same records but doesn't say where they are.

mevdschee/logirgb (its #4, on a G515 RAPID): a lighting saved into P1 while FN+F5's profile ran switched the keyboard to P1, and FN+F5 then did nothing until it was replugged. G-Lite refuses to save while FN+F5's runs.

### PRO X2 RAPID (C364), read 2026-12-22

From PashOK7/HallJoy's notes (`docs/current/LOGITECH_RAPID_2026-10-05.md`, AGPL-3.0, facts only; testers' logs): 0x8102 v2 and 0x8103 v1 in place of 0x8101, 0x1B08 v2, whose fn 0 answers `02 05 80 01 90`: the travel in 0.01 mm (BE16 at byte 3, 4.00 mm), with 0.05 mm steps. Travel events are `<more> 5 x <key> <depth BE16>`. How 0x8102 stores or sets analog settings isn't described, so G-Lite offers none there.

## Legacy USB identity cross-check

The pinned [USB ID registry](usb-id-registry.md) adds component labels C221 (G11/G15 keyboard), C223 (hub), C226/C227 (G15 refresh), C228 (G19 keyboard), C229 (G19 macro component), C22A/C22B (G110 keyboard/G-keys), C231 (G13 virtual mouse) and C2AB (G13 joystick). These are useful discovery leads, not a replacement for a full descriptor capture.

It also labels **C232 “Gaming Virtual Keyboard,” conflicting with OpenRGB's G813 detector label**. Keep the G813 association as an implementation claim only until actual hardware identity establishes whether the PID is a virtual component, shared value or bad reference label. The registry's C53D “G631 Keyboard” is another unresolved-name lead, not enough evidence to invent a supported G631 protocol.
