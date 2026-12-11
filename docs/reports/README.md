# Device reports

Reports from G-Lite's Report button, kept as they were sent, so the facts in the other docs can be checked against the bytes. A report leaves out the unit ID (the serial), the friendly name and the device path. A device can have several reports, named `<model>-<id>-<timestamp>.txt` (older ones `<model>-<id>.txt`), each with its row. Reports from before 0.0.31 separate values with a middle dot, as G-Lite did then.

| File | Device | Firmware | Date | Used in |
|---|---|---|---|---|
| [g515-40b4.txt](g515-40b4.txt) | G515 LIGHTSPEED TKL (40B4, USB C355), Swiss layout, through its receiver | MPK 25.02, build 0013 | 2026-11-21 | `G515Profile` in `app/KeyboardLighting.cs` |
| [g915tkl-408e.txt](g915tkl-408e.txt) | G915 TKL (408E, USB C343), Swiss layout, through its receiver | MPK 14.02, build 0022 | 2026-11-17 | [G815-G915.md](../G815-G915.md) |
| [g815-c33f.txt](g815-c33f.txt) | G815 (USB C33F), Swiss layout | U1 31.02, build 0018 | 2026-11-21 | [G815-G915.md](../G815-G915.md) |
| [g512x75-c35f.txt](g512x75-c35f.txt) | G512 X 75 (USB C35F) | U1 81.05, build 0020 | 2026-11-11 | [G512X.md](../G512X.md) |
| [g515rapidtkl-c363.txt](g515rapidtkl-c363.txt) | G515 RAPID TKL (USB C363), a user's, wired, 0x4540 layout 0x0F (ISO) | U1 78.00, build 0004 | 2026-12-04 | [G515-RAPID.md](../G515-RAPID.md) |
| [g915x-40b5.txt](g915x-40b5.txt) | G915 X LIGHTSPEED, full size, "G915 X LS" (40B5, USB C356, Bluetooth B38A), a user's, through its receiver; three profiles in 0x8101, the control list (0x1B10, 128 ids) | MPK 26.00, build 0012 | 2026-12-05 | [G915X.md](../G915X.md) |
| [powerplay-405f.txt](powerplay-405f.txt) | POWERPLAY mat (405F, index 7 of its receiver, USB C53A), a user's, beside a G903 | CC 07.00, build 0010 | 2026-12-05 | `FakeSpeaker.Powerplay` in `app/Fake.cs` |
| [g413-c33a.txt](g413-c33a.txt) | G413 Silver (USB C33A), Swiss layout | U1 14.00, build 0008 | 2026-11-22 | [G413.md](../G413.md) |
| [g213-c336.txt](g213-c336.txt) | G213 (USB C336) | U1 09.00, build 0006 | 2026-11-15 | [G213.md](../G213.md) |
| [g510s-c22d.txt](g510s-c22d.txt) | G510s (USB C22D), no HID++ | | 2026-11-14 | [G510.md](../G510.md) |
| [gprowireless-4079.txt](gprowireless-4079.txt) | G Pro Wireless (4079, USB C088), through its receiver | MPM 15.02, build 0026 | 2026-11-21 | `MouseProtocol` in `app/MouseProtocol.cs` |
| [gprowireless-4079-20261211-1604.txt](gprowireless-4079-20261211-1604.txt) | G Pro Wireless (4079, USB C088), through its receiver, read here with a G HUB macro (a tap of A) on the wheel click | MPM 15.02, build 0026 | 2026-12-11 | [macros-plan.md](../macros-plan.md), `Macros` in `app/Macros.cs` |
| [g305xsuperlight-40bb.txt](g305xsuperlight-40bb.txt) | G305 X SUPERLIGHT (40BB, USB C0A4), a user's, through its receiver, profile format 7, lights on 0x8071 | MPM 39.00, build 0012 | 2026-12-05 | [newer-mice.md](../newer-mice.md), `FakeMouse.G305XSuperlight` in `app/Fake.cs` |
| [proxsuperlight-4093.txt](proxsuperlight-4093.txt) | PRO X SUPERLIGHT (4093, USB C094), through its receiver; it names itself PRO X Wireless | MPM 25.01, build 0018 | 2026-12-03 | [newer-mice.md](../newer-mice.md), `FakeMouse.Superlight` in `app/Fake.cs` |
| [g903-4067.txt](g903-4067.txt) | G903 (4067, USB C086), a user's, through the POWERPLAY's receiver (C53A), in host mode (G HUB running), profile format 3 with 256-byte sectors | MPM 07.02, build 0013 | 2026-12-05 | `FakeMouse.G903` in `app/Fake.cs` |
| [g733-0ab5.txt](g733-0ab5.txt) | G733 (USB 0AB5), a user's, through its receiver, G HUB running | U1 37.00, build 0131 | 2026-12-05 | [TODO.md](../TODO.md) item 1 |
| [g604-4085.txt](g604-4085.txt) | G604 (4085, Bluetooth B024), a user's, through its receiver, in host mode (G HUB running) | MPM 21.01, build 0014 | 2026-12-04 | [G604.md](../G604.md), `FakeMouse.G604` in `app/Fake.cs` |
| [g9x-c066.txt](g9x-c066.txt) | G9x Laser Mouse (USB C066), HID++ 1.0, three profiles from LGS, two macros on profile 3 | 58.02, build 0018 | 2026-12-04 | [G9x.md](../G9x.md), `FakeG9x` in `app/Fake.cs` |
| [g502lightspeed-407f.txt](g502lightspeed-407f.txt) | G502 LIGHTSPEED (407F, USB C08D), through its receiver | MPM 17.00, build 0008 | 2026-11-10 | `Bindings` and `ButtonSpy` in `app/Buttons.cs` |
| [g203lightsync-c092.txt](g203lightsync-c092.txt) | G203 LIGHTSYNC (USB C092), a user's | U1 52.00, build 0010 | 2026-12-01 | [G203.md](../G203.md), `FakeMouse.G203Lightsync` in `app/Fake.cs` |
| [g305-4074.txt](g305-4074.txt) | G305 (4074), through its receiver | RQM 68.02, build 0021 | 2026-11-19 | `FakeMouse.G305` in `app/Fake.cs`, [adding-a-device.md](../adding-a-device.md), [G305.md](../G305.md) |
| [a50x-0b0b-20261207-2117.txt](a50x-0b0b-20261207-2117.txt) | ASTRO A50 X base station (USB 0B0B), @JC3901's (#40), G HUB running: its FF32 collection on MI_08, report 02 of 63 bytes | none read | 2026-12-07 | [research/a50x.md](../research/a50x.md) |
| [proxwireless-0aba-20261207-1429.txt](proxwireless-0aba-20261207-1429.txt) | PRO X Wireless headset, @blindmodz's (#39), through its dongle (USB 0ABA), with its log: every 0x8310 fn 3 with persistence 0 and 1 refused with error 02, G HUB running and stopped | U1 12.01, build 0203 | 2026-12-07 | `HeadsetProtocol.SetEqualizer` in `app/HeadsetProtocol.cs` |
| [proxwireless-0aba.txt](proxwireless-0aba.txt) | PRO X Wireless headset, through its dongle (USB 0ABA) | U1 12.01, build 0203 | 2026-11-18 | `HeadsetProtocol` in `app/HeadsetProtocol.cs` |
| [g560-0a78.txt](g560-0a78.txt) | G560 speakers (USB 0A78) | U1 22.03, build 0023 | 2026-11-11 | [G560.md](../G560.md) |
| [k295-4023.txt](k295-4023.txt) | K270/K295 "Wireless Keyboard" (4023), through its receiver | RQK 49.00, build 0029 | 2026-11-19 | [K295.md](../K295.md) |
| [mxkeyss-b378.txt](mxkeyss-b378.txt) | MX Keys S (Bluetooth B378), Swiss layout | RBK 81.02, build 0017 | 2026-11-17 | [other-devices.md](../other-devices.md) |
| [mxmechanicalmini-b367.txt](mxmechanicalmini-b367.txt) | MX Mechanical Mini (Bluetooth B367), Swiss layout, after Logi Options+ updated its firmware | RBK 72.03, build 0014 | 2026-11-26 | [other-devices.md](../other-devices.md) |
| [mxmechanical-b366.txt](mxmechanical-b366.txt) | MX Mechanical (Bluetooth B366), a user's, from a macOS fork of G-Lite, after a firmware update | RBK 71.03, build 0021 | 2026-12-02 | [other-devices.md](../other-devices.md), `FakeOther.For` in `app/Fake.cs` |
| [signaturem650-b02a.txt](signaturem650-b02a.txt) | Signature M650 (Bluetooth B02A), a user's, through a Bolt receiver, from a macOS fork of G-Lite | RBM 16.10, build 0014 | 2026-12-02 | [other-devices.md](../other-devices.md), `FakeOther.M650` in `app/Fake.cs` |
| [pebblekeys2k380s-b377.txt](pebblekeys2k380s-b377.txt) | Pebble Keys 2 K380s (Bluetooth B377), a user's, from a macOS fork of G-Lite | RBK 80.00, build 0011 | 2026-12-02 | [other-devices.md](../other-devices.md), `FakeOther.K380s` in `app/Fake.cs` |
| [craft-4066.txt](craft-4066.txt) | Craft Advanced Keyboard (4066, Bluetooth B350), through a Unifying receiver | MPK 07.01, build 0015 | 2026-11-28 | [other-devices.md](../other-devices.md) |
| [mxmaster-4069.txt](mxmaster-4069.txt) | "Wireless Mouse MX Master" (4069, Bluetooth B01E), through a Unifying receiver | MPM 12.10, build 0005 | 2026-11-28 | [other-devices.md](../other-devices.md) |
| [mxcreativekeypad-c354.txt](mxcreativekeypad-c354.txt) | MX Creative Keypad (USB C354) | U1 66.00, build 0017 | 2026-11-12 | [other-devices.md](../other-devices.md) |
| [g502x-409f.txt](g502x-409f.txt) | G502 X LIGHTSPEED (409F, USB C098), through its receiver | MPM 30.00, build 0014 | 2026-11-19 | [G502X.md](../G502X.md) |
| [g502xplus-4099-20261205-1415.txt](g502xplus-4099-20261205-1415.txt) | G502 X PLUS (4099, USB C095), a user's (#34), through its receiver; profile format 5, five profiles (P1 and P2 on), 0x8071 with 0x8081 LEDs 0 to 8 | MPM 27.00, build 0016 | 2026-12-05 | [newer-mice.md](../newer-mice.md) |
| [yetiorb-0ad5-20261205-1420.txt](yetiorb-0ad5-20261205-1420.txt) | Yeti Orb (USB 0AD5), @LordWaffles42's (#36), named 888-000535 by 0x0005; 0x8071 with four clusters (Off, Static, Breathe, Cycle), no 0x8370 | CMI 02.65, build 0000 | 2026-12-05 | [microphones.md](../microphones.md) |
| [g705-409d-20261207-1222.txt](g705-409d-20261207-1222.txt) | G705 Mouse (409D, USB C096, Bluetooth B02E), through its receiver; profile format 5, one profile, 0x8071 with 0x8081 LEDs 0 to 3 | MPM 28.00, build 0012 | 2026-12-07 | [newer-mice.md](../newer-mice.md#format-5-the-g502-x-plus), `FakeMouse.G705` in `app/Fake.cs` |
| [g502spectrum-c332.txt](g502spectrum-c332.txt) | G502 Proteus Spectrum, "Tunable RGB Gaming Mouse G502" (USB C332), a user's, wired, profile format 2 with 256-byte sectors, lights on 0x8070 (two zones) and 0x1300 (DPI and profile LEDs) | U1 03.02, build 0012 | 2026-12-05 | [G502-plan.md](../G502-plan.md) |
| [g502-c07d.txt](g502-c07d.txt) | G502 Proteus Core, "Tunable FPS Gaming Mouse G502" (USB C07D), wired, profile format 1 | U 88.02, build 0017 | 2026-11-27 | [G502.md](../G502.md), `FakeMouse.ProteusCore` in `app/Fake.cs` |
