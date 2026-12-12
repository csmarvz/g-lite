# DPI shift plan

The stage a DPI shift button (`90 07`, Sniper on a G502) switches to while held, as G HUB's Assign DPI Shift sets it. Written and built on 2026-12-09. Tried on a G Pro Wireless (format 3) the same day: a new shift stage works once saved.

## What's known

- The shift stage is an index into the five stages, like the default stage before it: byte 2 on formats 1 to 5 ([G502.md](G502.md), OMM, omm.py in [research/more-references.md](research/more-references.md)), byte 3 on formats 6 to 8 (lomm-web, OpenGMice, OMM, [newer-mice.md](newer-mice.md)).
- The G600 and G300 keep a DPI instead: G600 byte 12, × 50, 0 off ([G600.md](G600.md)); G300 byte 7, / 250 in the low nibble, 0x40 none ([G300.md](G300.md)).
- The G300's byte 7, from PeriHub's `g300.rs` (MIT): the shift is off when 0x40 is set or the low nibble is 0. Turning it off sets 0x40 and keeps the DPI nibble, as Logitech Gaming Software does; turning it on clears 0x40 and writes the nibble; the other bits stay as read. A G300 profile with DPI shift on G9 reads `04` (1000).
- libratbag reads the shift stage (`switched_dpi`) and writes it back as read; it doesn't offer it. lomm (MIT) doesn't edit it either.
- The button action, `90 07`, is in the Bindings list already. The G502 HERO and the original G502 have it on Sniper from the factory ([G502.md](G502.md)).
- 0x8100 fn 0 byte 9, the mechanical layout: G-shift, DPI shift and M keys, each 0 unknown, 1 no, 2 yes ([research/omm/](research/omm/README.md)). Bits 0–1 are G-shift and bits 2–3 DPI shift (libratbag's `hidpp20.c`, MIT: `has_g_shift`, `has_dpi_shift`). Every mouse report that has it reads `0A` (G-shift and DPI shift yes): the G203 LIGHTSYNC, G305 X SUPERLIGHT, G502 (C07D), G502 X, G502 X PLUS, G705 and G903. The G203 and G705 have no sniper button, so it says what the profile format holds, not which buttons the mouse has.
- The reports in [reports/](reports/README.md) hold every profile sector (`0001=…`). The shift byte is never `FF`: it's always a stage index, 0 on every factory profile and most user ones (the G502's factory 1200, 2400, 3200, 6400 with 2400 the default: Sniper drops to 1200). Others set: G502 LIGHTSPEED profile 1 (stage 1, 1000), G604 profile 1 (1), G502 Proteus Spectrum profile 3 (2). On format 7 (the G305 X SUPERLIGHT) byte 3 reads 0.

## Design

**Data.** `State.ShiftStage`, read from byte 2 or 3, and `MouseSettings.ShiftStage`, written by `Build` and `BuildWide`. Presets carry it like the default stage.

**View.** Since 2026-12-13, no row of its own: a diamond before its DPI marks the shift stage in the DPI stage row, and a right click on a stage offers Assign DPI shift (the row's hint says so). Shown on every mouse that supports it, whatever its buttons do: formats 1 to 8 unless fn 0 byte 9 says no (none does so far). The status line says the change waits for the save.

On the G600 and G300, which keep a DPI and not a stage, there is a DPI shift row, a slider like DPI's, its lowest position Off: the G600 200 to 8200 in steps of 50 (0 Off), saved like the G300's; the G300 250 to 2500 in steps of 250 (Off sets 0x40 and keeps the DPI nibble, as PeriHub does), written by Save to mouse with the rest of its report.

**Saving.** The firmware runs the shift, so nothing is sent live: a change waits for Save to mouse, through the same write, backup and CRC. The screen can't remove a stage, so the shift stage stays one of them. A byte read past the stages isn't shown and stays as read.

## Steps

1. Done: read and shown, edited and saved on formats 1 to 8 (`MouseProtocol.ShiftStageAt`, `WideShiftStageAt`), the G300's and G600's sliders, in presets; self-test checks (`SelfTest.CheckDpiShift`).
2. A trace of a save with a new shift stage on a fake mouse.
3. Try it on a format 6 to 8 mouse, and on the G300.

## Tried

- G Pro Wireless, 2026-12-09: the stage picked runs while the DPI shift button is held once Save to mouse wrote it and reloaded the profile (0x8100 fn 3); nothing changes before the save, as intended (the firmware reads it only from the profile).
