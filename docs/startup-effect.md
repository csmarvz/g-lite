# The startup effect

The animation a device plays when it powers on: G HUB's "Device startup effect". It's kept in the device apart from its onboard profiles, so turning it off holds at every boot, with no G-Lite or G HUB running. Onboard Memory Manager doesn't touch it: it only writes profiles.

## Why it came up

A G203 owner (in a Logitech support thread) set an onboard profile with every light off in OMM. The mouse kept it through replugs, but at every PC boot it cycled through bright colours, cutting out every few seconds, until a few seconds after the Windows login, when G HUB took over. Two settings below match that: the startup effect, which plays on each power-on (the BIOS and Windows reset the USB ports several times while booting), and "demo at startup", which Logitech describes as a demo that plays at start-up and stops as soon as an effect is set. G-Lite offers both. A G203 LIGHTSYNC's report has the startup effect and not the demo at startup ([G203.md](G203.md)).

## Protocol

From Logitech's 0x8070 and 0x8071 descriptions, as collected in [logirgb's research](https://github.com/mevdschee/logirgb/tree/4282d82e00ffb5bd79f96088500a930ca32bc05f/research) (MIT): `8070-color-led-effects.md` and `8071-rgb-effects.md`.

fn 0 lists the NV settings a device has, as bits: 0x8070 in bytes 1–2 of its reply, 0x8071 in bytes 3–4 of the reply to `FF FF 00`.

| Bit | Setting |
|---|---|
| 0x0001 | Startup effect ("when off, the effect does not play on power reset") |
| 0x0002 | Demo (point-of-purchase firmware) |
| 0x0004 | Demo at startup: plays on start-up, stops as soon as an effect is set |
| 0x0008 | Events display, like the DPI shown for a few seconds (0x8071) |
| 0x0010 | Active dimming (0x8071) |
| 0x0020 | Ramp down to off (0x8071) |
| 0x0040 | Shutdown effect (0x8071) |

A setting's state is 1 on, 2 off, 0 unchanged (on).

- **0x8070:** fn 4 `<setting BE16>` reads it, `<setting> <state> <param1> <param2>`; fn 5 `<setting> <state>` sets it. Tried on a G413: fn 4 `00 01` read `00 01 01`, fn 5 `00 01 02` turned it off and fn 4 then read `00 01 02` ([G413.md](G413.md)).
- **0x8071:** fn 3 `00 <setting>` reads it, `00 <setting> <state> <param1..6>`; fn 3 `01 <setting> <state> <param1..6>` sets it. For the startup and shutdown effects the six parameters are two colours. Solaar writes the same (`_RgbBootEffectSetting`), for models on an allowlist since the write is persistent; a G515 LIGHTSPEED TKL honours both colours, a G502 X PLUS only the state. G-Lite sends back the colours it read. The G815 and G915 don't advertise it (fn 0 `FF 00 02 00 02 00 04`: only demo), and their fn 3 answers error 02.

See [G203.md](G203.md) for the mouse itself. The G203 LIGHTSYNC (C092) has its lights on 0x8071 ([lghub-linux](https://github.com/Airp2008/lghub-linux), MIT, tested on one); the first G203 (C084, Prodigy) on 0x8070. [smasty/g203-led](https://github.com/smasty/g203-led) (MIT, both models) sends the startup effect the same way on each: the Prodigy's "intro" is 0x8070 fn 5 `00 01 01|02` (feature index 0x0E there), the LIGHTSYNC's 0x8071 fn 3 `01 00 01 01|02` (also index 0x0E). Its other LIGHTSYNC commands: software control with 0x8071 fn 5 `01 03 05`, then fn 1 `00 <effect index> <colour> …` with byte 12 `01` (01 solid, 02 cycle, 03 wave, 04 breathe, 06 blend), and the strip's three LEDs left to right with 0x8081 fn 1 `01 RGB 02 RGB 03 RGB` then fn 7 (index 0x12); it notes the LIGHTSYNC's lighting doesn't persist that way. pinkwerks/g203led (PowerShell, no licence) builds the same bytes; carlos-menezes/libg203lightsync has no licence.

## What G-Lite does

`StartupEffect` (`app/StartupEffect.cs`) reads and sets four of these: the startup effect (0x0001), the demo at startup (0x0004) and, on 0x8071 only, the shutdown effect (0x0040, G HUB's "Device shutdown effect", a row on the mouse screen; a G705 advertises it and refuses its read with error 01, and set with six zero parameters it still plays, off and back on, [reports/g705-409d-20261207-1222.txt](reports/g705-409d-20261207-1222.txt)) and ramp down to off (0x0020, a row on the mouse and keyboard screens), the first two on 0x8071 when the device advertises either there, else on 0x8070 (not one flagged hidden and internal, like the PRO X SUPERLIGHT's status light). The mouse screen has a Startup effect row and a Demo at startup row in Lighting, and the zones screen (the G560, the 0x8070 keyboards and the POWERPLAY mat, whose report advertises the startup effect and demo, `00 03`, and reads the startup effect on: [reports/powerplay-405f.txt](reports/powerplay-405f.txt)) the same in Saving, each shown when the device advertises it. The keyboard screen (`KeyboardPage`: the G515, G915 X and the other 0x8071 keyboards) has them in a Startup and shutdown section, the shutdown effect too; the G915 X's report advertises the startup and shutdown effects, both on, each with two colours ([reports/g915x-40b5.txt](reports/g915x-40b5.txt)), untried there; a G515 LIGHTSPEED (40B4) answers both, and both play there, the shutdown effect when its idle time turns it off but not with its switch (2026-12-11); the G815 and G915 advertise neither. Ramp down to off is advertised by every report from a device that has it (the G515 TKL, G515 RAPID TKL, G915 X, G502 X PLUS and G705), each reading it on with `01 1E` (state, then 30 in a unit not known); the row sends the parameters back as read. What it changes (likely a fade when the lights turn off) hasn't been seen on a device. Logitech marks the demo at startup unused, so a device may refuse it: the status line then says so. Switching it writes to the device at once; it isn't part of Save to mouse, presets or what G-Lite sends again on load.

Each setting is read on its own. One the device advertises but refuses to read (the G203 LIGHTSYNC answers error 01 for the startup effect) still gets its row, shown as G-Lite last set it (`poweron.<setting>.<device>` in `settings.txt`), else on. On 0x8071 it's then set with six zero parameters, without the read, as g203-led sets the LIGHTSYNC's, since there are no colours to send back. A setting read at load keeps its colours: if their read fails when it's switched, nothing is written. One whose read failed at load only by chance (a busy device) would be set with zero colours, which on a device that shows them (the G515) means black.

The demo has both G203s (`FakeMouse.G203`, `G203Lightsync`) with a picture on the G305's outline with the logo and the rear strip lit (`G203Shape`, from a photo of the LIGHTSYNC). The LIGHTSYNC advertises what the report shows, the startup effect unreadable and the demo; the Prodigy, not read yet, both rows.

The report reads every NV setting fn 0 advertises, on both features (0x8070 fn 4, 0x8071 fn 3 with `00`), and sets none.

## Next

1. On the G203 LIGHTSYNC: turn the startup effect off, shut the PC down and start it: does the boot light show stop?
2. If it doesn't: its demo (0x0002) reads off, so the light show may be the onboard profile's or the firmware's own.
3. The demo (0x0002, a store display mode) isn't offered. The G203 LIGHTSYNC advertises it and reads it (`00 00 02 02 3F`, off), so it could be set like the startup effect (0x8071 fn 3 `01 00 02 <state>` and the six parameters read). If it's added, show its row only while a device reads it on, so it can be turned off but not on: nothing says how each firmware behaves in that mode or leaves it.
