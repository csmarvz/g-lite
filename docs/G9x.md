# G9x support

How to add the G9x Laser Mouse, and with it other HID++ 1.0 mice. Facts come from libratbag (MIT, cloned at `C:\Users\csmar\dev\libratbag`, commit `8235b5b`): `src/hidpp10.c`, `src/hidpp10.h`, `data/devices/logitech-g9x-Original.device`. Each one marked "checked" was read from a real G9x (USB 046D:C066, firmware 58.02 build 0018), with reads only.

Status: done on the G9x, everything about it below checked on a real one (the other mice under Other mice this covers are untested, but the G9's, checked on a real one, its save included). G-Lite shows the G9x on the mouse screen: colour and brightness (or off), DPI, the stages of the active profile, and the report rate, all set live through registers, and the buttons in the Bindings view. Save to mouse writes them into the active profile page, after a backup. The directory's profiles are in the footer, P1 to P3 by their place in it, as LGS numbers them; picking one sends 0x0F `00 <index>` (`G9xRegisters.Run`). They're shown only when every entry is a page from 2 to 16, as the index counts every entry and the screen can't show one outside them. The mouse sends no event when a button switches its profile or its DPI: while the screen shows, it reads 0x0F and 0x63 every second and follows them (`MousePage.Follow`; a profile switched by the mouse drops unsaved edits, as on the 0x8100 mice), and a save first reads 0x0F and refuses if it isn't the profile shown (`G9xRegisters.CheckRunning`). The report lists the registers and the profile pages. See also [lgs.md](lgs.md) for what LGS knows about the G9x.

## The device

- USB 046D:C066, wired. HID++ 1.0 on interface MI_01: short reports (7 bytes) on COL03, long (20 bytes) on COL04, both usage page 0xFF00.
- Device index 0x00. Index 0xFF answers error 08 (unknown device). Checked.
- No HID++ 2.0: the root ping (`10 00 00 1D ...`) answers error 01. Checked.
- No name register. The name comes from the USB product string, "G9x Laser Mouse".
- libratbag: DPI 200 to 5700 in steps of 50, five profiles, one LED, profile type G500. The DPI part looks wrong; see DPI.

## HID++ 1.0 messages

| Sub-id | Request | Reply |
|---|---|---|
| 0x80 | Set short register: `10 <idx> 80 <reg> p0 p1 p2` | `10 <idx> 80 <reg> ...` |
| 0x81 | Get short register: `10 <idx> 81 <reg> p0 p1 p2` | `10 <idx> 81 <reg> 3 bytes` |
| 0x82 | Set long register: `11 <idx> 82 <reg> 16 bytes` | short `10 <idx> 82 <reg> ...` |
| 0x83 | Get long register: `10 <idx> 83 <reg> p0 p1 p2` | long `11 <idx> 83 <reg> 16 bytes` |
| 0x8F | Error: `10 <idx> 8F <sub> <reg> <code> 00` | |

Error codes: 01 invalid sub-id, 02 invalid address, 03 invalid value, 07 busy, 08 unknown device, 0A unavailable, 0B invalid parameter. Errors and short replies come on the short collection, long replies on the long one. Read both, with one pending read per collection (a new read per call loses replies).

## Registers

| Register | Get | Set | Checked value |
|---|---|---|---|
| short 0x0F | Current profile: `00 <index>` (index type), `01 <page> <offset>` (address type), `FF` (factory) | Same bytes | `00 00 00`, profile 0 |
| short 0x51 | LED state: one nibble per LED, low nibble first. 0 no change, 1 off, 2 on, 3 blink, 4 heartbeat, 5 slow on, 6 slow off. On the G9x these are the four DPI LEDs, and they show the current stage's LED pattern from the profile | Same | `22 12 00` on the 800 stage, whose pattern is `22 12` |
| short 0x54 | LED brightness: one nibble per LED, in 10% steps, 0 = no change | Same | error 02, not on the G9x |
| short 0x57 | LED colour: R G B | Same. Changes the colour only; 0x51 turns it on and off | `FF 00 00`, red |
| short 0x61 | Sensor: byte 0 surface reflectivity, the rest unknown | | changes as the mouse moves |
| long 0x63 | Current DPI: X at 0–1, Y at 2–3, little endian, raw units. Bytes 4–5 unknown (`80 01`). The rest of the reply is whatever the mouse sent last (the end of the last page read), not part of the register | long set: bytes 0–5, zeros after | `88 00 88 00 80 01` |
| short 0x64 | Report interval in ms | Same | `02`, 500 Hz |
| short 0xF1 | Firmware: param 01 gives major and minor, 02 the build | | `58 02`, `00 18` |
| long 0xA2 | Read flash: params `<page> <offset / 2>`, 16 bytes | | see Profiles |
| short 0x01, 0x78, 0xD0, 0xD2 | Unknown | | `00 00 00`, `00 00 FF`, `00 00 00`, `00 00 BF` |

libratbag's set for 0x64 sends sub-id 0x81 (get), so it never changes the rate. Use 0x80.

## DPI

The four stages in the profile are raw 17, 34, 68 and 136. libratbag's G9x file says 200 to 5700 in steps of 50, which maps raw `n` to `200 + 50n` and makes 136 into 7000, above the G9x's 5700. That's wrong for the G9x.

Checked with the DPI buttons: 0x63 steps through 17, 34, 68 and 136 and back, the four stages of the active profile, and bytes 4–5 stay `80 01`. So the register and the profile use the same raw units, and the fifth (blank) stage is skipped.

Checked against Logitech Gaming Software 9.04.49: it shows the same profile as 400, 800, 1600 and 3200 dpi. So `dpi = raw × 400 / 17` (about 23.5 dpi per unit), not libratbag's 50.

Checked at the top: LGS set to 5700 stores raw 242 (`00 F2`), and 0x63 reads `F2 00 F2 00`. 5700 × 17 / 400 = 242.25, so LGS rounds the raw value down or to the nearest. It's linear from 200 to 5700.

- Raw from dpi: `round(dpi × 17 / 400)`.
- Dpi from raw: `raw × 400 / 17`, rounded to the nearest 50. That gives 400, 800, 1600, 3200 and 5700 for 17, 34, 68, 136 and 242.
- The lowest, 200, is raw 8.5. LGS shows Profile 2's raw 9 as 200 (and 85 as 2000), so rounding to the nearest 50 matches LGS. Profile 5 stores raw 8 for its first stage, which also rounds to 200. Either is fine when writing 200; use 8 or 9 consistently.

Saving from LGS rewrote all three profile pages, not only the one changed. Unused stages got LED bytes where they had `00 00` (`12 22` or `12 21`), and on page 2 the default stage went from 2 to 1 and the report interval from 2 to 1 ms.

LGS also shows: report rates 125, 200, 250, 333, 500 and 1000 (intervals 8, 5, 4, 3, 2 and 1 ms), five profile slots of which three are on (the directory lists three), the profile colours red, green and blue, and the buttons as decoded under Profiles (scroll left and right, DPI up and down, forward, back).

## Profiles

Flash is in pages of 512 bytes. Page 0 is RAM (only its first 400 bytes can be written), page 1 the directory, pages 2 to 16 profiles and macros; 17 and up are factory profiles on the G500 (17, 18) and G700s (25, 26) (cvuchener's g500 `doc/memory.md`), so G-Lite writes pages 2 to 16 only. The directory is 3-byte entries (page, offset in words, LEDs) ended by one `FF` (`G9xRegisters.Entry`); with a bad checksum on page 1 the mouse loads its factory profile. A profile page's CRC isn't checked by the mouse, but LGS won't overwrite a page whose CRC is bad, and neither does G-Lite. If a save fails after the erase, the page may be half written and the mouse is on its factory profile (0x0F `FF`): `G9xRegisters.Store` writes the page as it was before (read just before, and backed up) and loads it again. Only if that fails too does the mouse stay on its factory profile, and the error says to restore the backup. A profile whose directory entry has a word offset (it doesn't start its page) isn't read or written: G-Lite reads and writes whole pages. Each page ends with a CRC-16 (CCITT, start 0xFFFF, big endian) over the first 510 bytes, the same as `MouseProtocol.Crc`. Checked on pages 1 to 4.

### Directory (page 1)

3 bytes per profile: page, offset (in words), LED pattern. 0xFF ends the list. Checked: `02 00 01`, `03 00 03`, `04 00 07`, so three profiles on pages 2, 3 and 4. The rest of the page holds macros and a name in UTF-16 (from Logitech Gaming Software).

### Profile page (G500 layout)

| Offset | Size | What | Checked (page 2) |
|---|---|---|---|
| 0x00 | 3 | LED colour R G B | `FF 00 00` (pages 3 and 4: green, blue) |
| 0x03 | 1 | Unknown | `80` |
| 0x04 | 5 × 6 | DPI stages: X (2, big endian), Y (2, big endian), 4 LED nibbles (1 off, 2 on) | `00 11 00 11 22 11`, then 0x22, 0x44, 0x88, then a blank stage |
| 0x22 | 1 | Angle snapping | `01` |
| 0x23 | 1 | Default stage | `02` |
| 0x24 | 2 | Unknown | `10 10` |
| 0x26 | 1 | Report interval in ms | `02` (page 3: `01`) |
| 0x27 | 13 × 3 | Buttons | see below |
| 0x4E | 425 | `LGS02`, then the profile name (23 UTF-16 characters) and 11 macro names (17 characters each), zero-filled. 0xFF if never set | After LGS's Restore Defaults: `LGS02` and "Profile 1" |
| 0x1F7 | 7 | 0xFF | |
| 0x1FE | 2 | CRC | |

libratbag reads the DPI stages as little endian. On the G9x they are big endian: `00 11` is 17. Register 0x63 is little endian.

Buttons, 3 bytes each:

| Type | Meaning |
|---|---|
| `81 <flags 2, little endian>` | Mouse button: 0x0001 left, 0x0002 right, 0x0004 middle, 0x0008 back, 0x0010 forward, up to 0x0800 |
| `82 <modifiers> <key>` | Keyboard key |
| `83 <special 2>` | 0x01 wheel left, 0x02 wheel right, 0x04 DPI up, 0x08 DPI down, 0x10 profile up, 0x20 profile down (and cycle variants 0x05, 0x09, 0x11, 0x21) |
| `84 <usage 2>` | Consumer control |
| `8F 00 00` | Off |
| other | Macro: `<page> <offset in words>` (page 4 has `01 66 00`; in the 2026-12-04 report, profile 3's thumb buttons have `07 00 00` and `07 09 00`, on page 7). See Macros below |

The slots, from what LGS restores on every profile: 1 left, 2 right, 3 middle, 4 back, 5 forward, 6 off, 7 and 8 scroll left and right (the wheel's tilt), 9 and 10 DPI up and down, 11 to 13 off. Profile 3 of the report has the tilt as mouse buttons `81 40 00` and `81 80 00`. The Bindings view shows nine (`Bindings.Order`), names the thumb buttons Thumb, front and Thumb, back (listed in that order, as on every mouse), and hides 6 and 11 to 13.

`G9xRegisters.Binding` shows each as the HID++ 2.0 binding that does the same, and `ButtonEntry` turns it back: `81` is a mouse button (`80 01`, flags big endian), `82` a key (`80 02`), `8F` Disabled, the `83` specials Scroll left and right, DPI up and down, DPI cycle (`05`), Next and Previous profile (`10`, `20`) and Cycle profile (`11`). A macro is `00` and its address, named Macro; one kept as read is Other action. What has no HID++ 2.0 binding (`83 09`, `83 21`, a profile by number, `84`) is kept as read. A save writes only the buttons that changed. The Bindings view offers only what `ButtonEntry` can write (`G9xMouse.Actions`): not DPI shift, G-shift, battery or the media keys, and a save refuses them if they come from elsewhere.

### Factory defaults

What LGS's Restore Defaults wrote (checked):

- Five profile pages, 2 to 6, in the order of LGS's Profile 1 to 5, coloured red, green, blue, magenta and orange (`FF 9B 00`). Only pages 2, 3 and 4 are in the directory, so profiles 4 and 5 are off. A profile that's off keeps its page.
- Profile 1: 400, 800, 1600 and 3200 dpi, starting on 800 (default stage 1), 500 Hz, angle snapping on.
- Profile 2: three stages, raw 9, 34 and 85 (800 and 2000 dpi for the last two), 1000 Hz. Profile 5: raw 8, 34 and 85, 1000 Hz. 9 and 8 are both near 200 dpi (8.5), so LGS's display for these two answers how it rounds.
- Page 6 has `FF 81` at 0x22–0x23 where the others have angle snapping and the default stage. Not understood.

## Saving

Not like the 0x8100 mice. libratbag:

1. Switches to the factory profile (0x0F `FF`) so a button press can't switch profiles midway.
2. Uploads the first 256 bytes to RAM: 0xA1 `01` resets, then long messages with sub-id 0x92 (first, with a header: `01 <page> <offset/2> 00 00 <size, 2 BE> 00 00`) and 0x93 (the rest), each answered by 0x50.
3. Erases the profile page: long set 0xA0 `02 00 00 00 00 00 <page>`.
4. Copies RAM to flash: long set 0xA0 `03 00 <src page> <src off/2> 00 00 <dst page> <dst off/2> 00 00 <size, 2 BE>`.
5. Uploads and copies the second 256 bytes the same way.
6. Switches back to the profile (0x0F `00 <index>`).

An LGS capture of a G700s save shows the same sequence byte for byte, and cvuchener's hidpp and g500 agree; see [more references](research/more-references.md#g9x-saving-hid-10-flash-write). The 0x50 ack is `10 00 50 <status> <seq>`, status 01 for OK. The second half is copied to word offset 0x80 without a second erase. The CRC is the host's job.

A test that writes no flash: upload a page to RAM page 0 only, then 0x0F `01 00 00` loads the profile from RAM. g500-control does this for live changes. If the G9x shows the uploaded profile, the upload works, and a replug undoes it.

An erase that is cut off leaves a blank page. Before any of this: a backup of the page, as for the mice, and a safety rule like the others: never write page 0 or 1, only pages the directory lists, and for a new macro a page that reads all FF or holds only macros nothing points to (Macros below).

## Macros

A button entry below 0x80 points to a macro: `<page> <offset in words> 00`. Its steps run to `FF` in that page, which ends with a CRC like a profile; LGS puts them after the profiles (page 7 on the G9 and G9x reports) and doesn't list that page in the directory. The opcodes, from libratbag (MIT) and cvuchener's hidpp (GPL-3.0, facts only), which agree:

| Opcode | Step |
|---|---|
| `00` | nothing |
| `01`, `02`, `03` | wait for the button's release; repeat while held; repeat forever |
| `20`/`21 <usage>` | key down/up |
| `22`/`23 <modifiers>` | modifiers down/up (bit 0 left Ctrl) |
| `24 <signed>` | wheel, positive up |
| `40`/`41 <bits LE16>` | mouse buttons down/up |
| `42 <usage BE16>` | consumer key |
| `43 <ms BE16>` | delay |
| `44`, `45 <page> <offset>` | jump; jump if pressed |
| `60 <x BE16> <y BE16>` | move the pointer |
| `61 <ms BE16> <page> <offset>` | jump if released within the time |
| `80`–`FE` | short delay: 8 + 4 × (op − 0x80) ms to 0x9F, 132 + 8 × (op − 0x9F) to 0xBF, 388 + 16 × (op − 0xBF) to 0xDF, 900 + 32 × (op − 0xDF) |
| `FF` | end |

A real G9's page 7 (2026-12-15, read for its report of the same day, which didn't include it) holds four LGS macros of 10 bytes, at word offsets 0, 5, 10 and 15: `22 01 20 31 01 23 01 21 31 FF` (Ctrl and key 0x31 held until the button is let go), the same with 0x34 (its key released before Ctrl), and `22 01 24 FF A1 80 02 23 01 FF` (Ctrl, a notch down, 148 and 8 ms, repeated while held: zoom out), the same with `24 01`. Its CRC is `F4 5C`, as computed.

G-Lite (`G9xMacros`) shows them as macro format 1's steps ([macros-plan.md](macros-plan.md)) and saves a new one turned back: modifiers and a key as `22`/`20` and `21`/`23`, every delay as `43`, the wheel as `24`, a click as `40`/`41`; the horizontal wheel and a consumer key held aren't offered here. After a repeat (`02`, `03`) LGS releases Ctrl, so the steps after one run once the button is let go; the editor keeps none, so a new macro gets the ups of what it still holds there. It goes to the first page from 2 to 16 that isn't in the directory, that no listed profile's button nor the buttons being saved point to (through their jumps), and that reads all FF or holds only macros nothing points to any more (`Reusable`: each from an even offset, known steps, a valid CRC; a profile page left out of the directory doesn't parse so). Page 8 on that G9. It's written like a profile, backed up first and only after checking the mouse still runs the profile shown, before the profile that points to it; a failed write puts the page back as it was. Jumps aren't read (such a macro shows as Macro and is kept) or written. Unbind gives a button the binding LGS makes a profile with (`G9xModel.DefaultButtons`: the G9's and the G9x's from their reports; on the others Disabled). Tried on that G9: its macros read, new ones saved and played. The editor counts a macro's size in these steps, and a report reads every page from 2 to 16, so the macros show in it.

## Other mice this covers

From libratbag's device files:

| Mouse | USB | Profile layout |
|---|---|---|
| G9x (and Call of Duty MW3) | C066, C249 | G500 |
| G500, G500s | C068, C24E | G500 |
| G5 (2nd edition) | C049 | G500 |
| G700, G700s | C06B, C07C, receiver C531 | G700: other DPI and button layout |
| G9 | C048 | G9: 1-byte DPI stages, 10 buttons |

The G700 is wireless behind its own receiver too, where it isn't at index 0x00: there it stays live only (see below).

cvuchener's hidpp (GPL-3.0, facts only: `src/libhidpp/hidpp/DeviceInfo.cpp`, `hidpp10/Sensor.cpp`, `profile_format.md`) agrees on the G9x, G500 and G500s sharing the G500 profile layout and adds their sensors:

| Mouse | 0x63 unit | DPI |
|---|---|---|
| G9x, G500 | 400/17 DPI (`RangeSensor (200, 5700, 50, 17, 400)`) | 200–5700 |
| G500s, G700s | 50 DPI (`RangeSensor (200, 8200, 50, 1, 50)`) | 200–8200 |
| G9 | short 0x63, `0x80 | index` into 0–3200 in steps of 200 | 0–3200 |
| G5 | short 0x63, `0x80 | index` into 400, 800, 1600, 2000; no profiles | 400–2000 |

It disagrees with libratbag on the G5: no profiles. So the G500 (C068) and G500s (C24E) get the G9x's screen (`FoundDevice.IsG500`, `G9xModel`), with their own DPI unit and range and no colour light (they have no 0x57). Untested on real mice.

The G5 gets `G5Mouse`: short 0x63 read and set as `0x80 +` an index (400, 800, 1600, 2000), short 0x64 the interval in ms. Live only: it has no profile registers. The G9 gets the G9x's screen with `G9xModel.G9`: short 0x63 as `0x80 +` dpi / 200 (index 1 to 16 for 200 to 3200), and the G9x's colour register 0x57 (g9led, GPL-3.0, facts only, sends it to C048 and C066).

The G9's profile is 56 bytes (g500 `doc/profile/g9.md`: colour 0–2, byte 3 unknown, five 3-byte modes from 4 with `0x80 | dpi/200` then two bytes of LED nibbles, default mode at 19 (1-based, says the doc; 0-based on a real G9, below), bytes 20–21 unknown (usually `21 A2`), interval at 22, ten 3-byte buttons from 23 to 52, bytes 53–55 unknown (`8F 00 00` in profiles 1 to 4, `FF FF FF` in 5)). The doc's "78 bytes" is the G500's size: its own table ends at 55, and hidpp's `ProfileFormatG9.h` (`ProfileSize = 56`), libratbag's `_hidpp10_profile_9` and PeriHub's `docs/protocols/logitech-hidpp10.md` (MIT) agree on 56.

The DPI code: G-Lite's `0x81` for 200 is g500's doc ("0x00 means off") and hidpp's. libratbag's `0x80` for 200 comes from its 2017 commit "G9: remove DPI 0", which dropped the first entry of the device file's `DpiList` (0) and so moved every code down by one; PeriHub (read-only for the G9) follows it. Solaar gives the G9 its MX Performance DPI setting (`0x81`–`0x8F`, 100 to 1500), likely reused, not checked. A real G9's profiles fit G-Lite's code (see A real G9).

Saving would be the G9x's sequence, but neither existing writer fits (checked 2026-12-10, no G9 changes in either since 2023):
- libratbag (`hidpp10_write_profile`) builds the page from `FF` and writes 13 buttons into the G9's 10 (`PROFILE_NUM_BUTTONS`), over bytes 53–55 and into its name metadata.
- cvuchener's hidpp (`ProfileFormatG9.cpp`) writes 10 buttons from 23 and keeps 53–55, but puts the modes at byte 2 and an unknown at byte 1, over the colour, against the same author's g500 doc and libratbag.

So G-Lite's G9 save is its own: `G9xRegisters.Build` with `G9xModel.G9` changes only the fields the screen sets (a mode's code byte, its LED bytes kept; the default mode at 19; the interval at 22; the colour; the buttons that changed, from 23) and keeps the rest as read, then `G9xRegisters.Store` writes it with the G9x's sequence. The directory and profile switching (0x0F `00 <index>`) are the G9x's. Tried on a real G9 on 2026-12-15: saves to P1 and P2 read back the same, the buttons kept their bindings, and P1 to P3 switch.

### A real G9

From a report of a G9 (USB C048, firmware 50.00 build 0029, `docs/reports/g9-c048-20261215-0741.txt`, German LGS profiles, reads only). On it, G-Lite's DPI, report rate, colour, brightness and Off worked live (2026-12-15); there was no Save then.

- Same registers as the G9x: 0x0F `00 01` (index type, profile 1), 0x51, 0x57 (`00 FF 00`, the running profile's colour), 0x64 (`01`, the running profile's 1 ms), 0x01, 0x78, 0xD0 and 0xD2 read as on the G9x. 0x63 is short: `86 00 80`, the running stage's code, then `00 80` (unknown).
- Page 1 is the G9x's directory, byte for byte at 0x000: `02 00 01`, `03 00 03`, `04 00 07`, so pages 2 to 4, the LGS profile LEDs 1, 3 and 7. Every page's CRC checks with the G9x's CRC-16 (the report flags none).
- The pages follow g500's `doc/profile/g9.md` and libratbag's `_hidpp10_profile_9`, not hidpp's offsets: colour at 0–2 (red, green, blue, as on the G9x), byte 3 `00`, modes from 4 (`82 22 11`, `84 22 12`, `88 22 22` on pages 2 and 4; `86`, `88`, `8A` on page 3), the two unused ones `00 12 22` and `00 12 21` (code 00, the LED bytes LGS writes on the G9x's blank stages), bytes 20–21 `21 A2`, the interval at 22 (`02`, `01`, `02`), ten buttons from 23, bytes 53–55 `8F 00 00`.
- The default mode at 19 reads `00`, `00` and `01`: 0-based, as hidpp's code reads it, not 1-based as g500's doc says. The running profile's is `00`, and 0x63 reads its first mode, `86`.
- DPI codes: pages 2 and 4 hold 0x82, 0x84 and 0x88. With 0x81 for 200 (G-Lite, g500, hidpp) that's 400, 800 and 1600, the G9x's LGS defaults without 3200; with libratbag's 0x80 for 200 it would be 600, 1000 and 1800. So G-Lite's code fits; LGS showing one of them would settle it.
- Buttons, page 2: `81 01 00`, `81 02 00`, `81 04 00`, `81 08 00`, `81 10 00` (left, right, middle, back, forward), `8F 00 00` (off), `81 40 00` and `81 80 00` (the tilt), `83 04 00` and `83 08 00` (DPI up and down): the G9x's first ten slots. Pages 3 and 4 have macros on the thumb buttons, `07 00 00` and `07 05 00`, `07 0A 00` and `07 0F 00` (page 7, not in the report).
- Metadata from 56 (0x38): `LGS02`, the name in 23 UTF-16 characters from 61 ("Profil 2"), then 11 macro names of 17 characters from 0x6B to 0x1E0 (page 3: "Makro mit mehrer" in slots 1 and 2), `FF` to 0x1FD, the CRC. The G9x's metadata, 0x16 bytes earlier.

The G700 and G700s get the G9x screen: long 0x63 in the G500's and G500s's units. Their profile (g500 `doc/profile/g700s.md`, hidpp's `ProfileFormatG700`) is 74 bytes: five 4-byte modes (X byte, Y byte, LEDs), default at 20, angle snap at 22, interval at 24, energy mode at 29, thirteen buttons from 35; factory profiles on pages 25 and 26 (never written: G-Lite writes pages 2 to 16). The g500 docs mark 0xA0 and 0xA1 "?" for them, but an LGS capture of a G700s save on its cable (index 00) shows the G9x's sequence byte for byte, so on their cable they're saved as the G9x is (`G9xModel.G700`, `G700s`): the mode's X and Y bytes, the default mode (0-based, as on the G9x and G9), the interval and the buttons that changed; the LED bytes, angle snap, energy mode and the rest stay as read. Untried on a real one. Through the receiver the upload isn't known to work, so they stay live only (`G700Wireless`, `G700sWireless`). Through their receiver (C531) they're at a device index: Solaar lists C531 as a Nano receiver (one device) and the G700 and G700s with wireless ids 1023 and 102A. `Devices.Scan` pings each slot; a HID++ 1.0 device answers with error `01` (invalid sub-ID), which Solaar's `base.ping` reads as HID++ 1.0, and the slot becomes a `FoundDevice.Hidpp10` at that index with the receiver's short collection. Whether C531 answers 0xB5 for its slot isn't known, so slot 1 is tried anyway; without a wireless id the mouse is named "G700 / G700s" and gets the info page, since the two count DPI in different units. Untested: a report will tell.

## Code

| File | Change |
|---|---|
| `app/Devices.cs`, `app/FoundDevice.cs` | Done: the scan finds HID++ 1.0 devices at index 0x00 (`FoundDevice.Hidpp10`, `FoundDevice.ShortPath`). `FoundDevice.IsG9x`: Hidpp10, PID C066 or C249. |
| `app/Hidpp.cs` | Done: `Hidpp.Register(subId, register, parameters)` sends HID++ 1.0 register calls on the short collection (long sets on the long one) and reads replies from both. Sets are logged as `register XX`. |
| `app/G9x.cs` | Done: `G9xRegisters` reads the colour, DPI, rate and the active profile's stages, and sets colour, DPI and rate live. `G9xRegisters.Build` puts the DPI (in the chosen stage, made the default), the rate and the colour into the page; `G9xRegisters.Store` writes it as above and reads it back. It refuses any page the directory doesn't point to as the active profile, and pages 0 and 1. |
| `app/MousePage.cs` | Done: the mouse screen, with the G9x's effects (Off, Static), Save to mouse and Backups. No factory restore: the G9x has no factory profile page to copy. |
| `app/Fake.cs` | Done: `FakeG9x` with registers and pages, uploads to RAM, erase and copy, for `--demo` and the self-tests. |
| `app/SelfTest.cs` | Done: DPI conversion, reading, setting, saving (the exact erase and copy calls, other pages untouched) and the report. |
| `app/Report.cs` | Done: `Report.Registers` lists the registers, the directory and each profile page. |

## Order

1. Done: the DPI unit is 400/17 dpi, linear from 200 to 5700, shown rounded to the nearest 50 as LGS does.
2. Done: the report has the directory and profile pages.
3. Done. Checked on the real mouse: report rate (125 and 500 Hz), DPI (400 to 5700, and the stages), colour (white and red), Off (`00 00 00` turns the LED off) and dimmed colours.
4. Built. Checked on the real mouse: 0xA1 then the 0x92/0x93 upload of 256 bytes to RAM page 0, 17 reports, each acked with status 01; RAM read back the same, flash untouched. Then a full save from G-Lite on 2026-11-08: backup, 0x0F `FF`, erase and copy of page 2 in two halves, 0x0F `00 00`, read back matched, and the mouse kept the settings after a replug.
5. Done: profile switching and buttons. Checked on the real mouse on 2026-12-04: P1 to P3 switch with 0x0F `00 <index>`, and a binding saved works.
