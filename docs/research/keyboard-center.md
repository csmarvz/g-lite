# keyboard-center

Facts gathered 2026-12-19 from [zocker-160/keyboard-center](https://github.com/zocker-160/keyboard-center) (GPL-3.0, Python, Linux only; commit cfbad31, 2025-10-15), compared with G-Lite's notes. Facts only, no code taken. Nothing was sent to a device. Its device data is in `keyboard_center/devices/keyboard.py`; its G815 notes and captures in `testing/G815/` (the captures, pcapng, weren't read).

It never reads the feature list or replies: every message is a fixed 20-byte `11 <index> …` report at fixed feature indexes, written 200 ms apart (`config.py` usbSendDelay), and only events are read. It has nothing on busy or lost replies: its only retries are opening the device (5 tries, 5 s apart) and up to 5 read errors in a row. On exit it gives nothing back: host mode, diverted keys and software lighting control stay.

## G815 (C33F)

Its data comes from a G815 on U1 31.02, build 0018 (`testing/G815/G815info.txt`), the firmware of [reports/g815-c33f.txt](../reports/g815-c33f.txt). Everything goes to index 0xFF on USB interface 1, long reports.

- Fixed indexes 0x0A for 0x8010, 0x0B 0x8020, 0x0C 0x8030, 0x0F 0x8071, 0x11 0x8100: the same as G-Lite's reports on that firmware.
- 0x8071 fn 5 `01 03 07` takes the lighting (the variant [G815-G915.md](../G815-G915.md) notes beside `01 03 04`). Its Cycle (cluster 0, effect 2: period `08 34` at bytes 5–6, intensity `64` at 7) and Wave (cluster 1, effect 4: period low at 6, direction at 7, intensity at 8, period high at 9) decode with G-Lite's layouts.
- It puts the keyboard in host mode (0x8100 fn 1 `02`), which, its comment says, "disables everything but the normal keys", then diverts the G keys and takes the lighting again: the reason G-Lite doesn't use host mode for live lighting.
- In host mode, with 0x8010 fn 2 `01`: G1–G5 come as `11 FF 0A 00 <mask>` (01 to 10), release all zeros; M1–M3 as `11 FF 0B 00 <mask>` (01, 02, 04); MR as `11 FF 0C 00 01`. M key lights: 0x8020 fn 1 `<mask>`. Whether the 0x8020 events come in onboard mode too isn't shown.
- The 0x8100 event on an M key press, `11 FF 11 00 00 0N`, matches G-Lite's.
- Media keys: report `03 <mask>`: 01 next, 02 previous, 04 stop, 08 play, 10 volume up, 20 volume down, 40 mute.
- Its note "Disable Mkey lights (?)" for `11 FF 0A 2B 01` is 0x8010 fn 2 `01` with software id B.

## G915 on its cable (C33E)

It sends everything to index **0x01**, as libratbag's C33E file does ([libratbag-device-inventory.md](libratbag-device-inventory.md)), and reads the G keys as a plain report `02 <mask>` (9 bytes). [G815-G915.md](../G815-G915.md) says index 0xFF, untried. The G915 isn't in keyboard-center's README list, so it may be untried there too. If 0x01 is right, `Devices.ScanPort` would take the port for a receiver, since only a device that answers at 0xFF is described directly. In [TODO.md](../TODO.md).

## G910

- C335: `11 FF 08 2E 01` diverts the G keys; G1–G8 at byte 4, G9 at byte 5 bit 0; M key lights `11 FF 09 1B <mask>`: as in [g910.md](g910.md).
- M1 `01`, M2 `02`, M3 `04`, as JSubelj's has it: a second source against CReimer's ([g910.md](g910.md)).
- The Spark (C32B) gets the same divert, but on USB interface 0, its keys still read on interface 1.
- Its "keyboard reset", from LGS captures in `testing/G910/`: `11 FF 10 3E 00 04 00 00 00 00 00 00 D0 01 64 07`, no persistence byte. If index 0x10 is 0x8070 (inferred), that's fn 3, zone 0, effect 4 with period `07D0` (2000 ms, low byte at 6, high at 9), direction 1, intensity 100: the G915's Wave layout on 0x8070, still to check in [keyboards-8070.md](../keyboards-8070.md).

## G710+ (C24D)

Not HID++: report `03`, G1–G6 in byte 1, M1–M3 at byte 2 bits 0x10, 0x20, 0x40 and MR 0x80; M key lights with feature report `06 <mask>`; the G keys diverted with feature report `09` and 12 zeros.

## G510 (C22D)

- Report `03`: G1–G18 in bytes 1–3, M1–M3 at byte 3 bits 0x10, 0x20, 0x40: as in [G510.md](../G510.md).
- G key divert: feature reports `01` (18 zeros), `07 03 00`, then `01` again. G-Lite reads 0x07 as `03 00` and doesn't write 0x01.
- Media keys: report `02`: 01 next, 02 previous, 04 stop, 08 play, 10 mute, 20 and 40 volume (which is up, it isn't sure).
- M key lights: "command is unknown" there; G-Lite uses feature report 0x04 (hid-lg-g15, a G510s report).

## G935 headset (0A87)

On interface 3: G1–G3 as `11 FF 05 00 <mask>` after `11 FF 05 2A 01` (probably 0x8010 at index 5); mic boom in report `08`, `10` muted, `20` unmuted; a connect event `11 FF 08 00 0E 63 01` looks like a battery voltage (3683 mV).
