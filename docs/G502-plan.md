# G502 family plan

What each G502 still lacks, and the order to work on it. Written on 2026-11-27, after the original G502 (Proteus Core) was saved on and lit from a real one ([G502.md](G502.md)). The README's Supported devices table has each model's status.

## Where each model is

| Model | USB / wireless ID | Status | What's missing |
|---|---|---|---|
| G502 Proteus Core | C07D | Partial, tried on a real one, macros too | Trying the G-Shift layer |
| G502 Proteus Spectrum | C332 | Untested | Button names (only C07D, C08B, 407F, 409F and 4099 get them). Its report ([reports/g502spectrum-c332.txt](reports/g502spectrum-c332.txt), #30): format 2 read as G-Lite reads it, and written and restored on a real one, same firmware, by omalogi (PR #100, its LED records left alone) (256-byte sectors, stages at 3, LED records at 0xD0 and 0xDB, CRC at 0xFE, three profiles and three factory ones), two 0x8070 zones (Off, Static, Breathe, Cycle), and a 0x1300 with the DPI and profile LEDs, no logo, which G-Lite doesn't touch. Its reporter says the profile lights don't glow with G-Lite: which lights, and when, isn't known yet |
| G502 HERO and HERO SE | C08B | Works, confirmed by a user on a real HERO (#49, [reports/g502hero-c08b-20261221-0522.txt](reports/g502hero-c08b-20261221-0522.txt), 0.1.22-beta, wired): lighting, bindings, DPI stages saved and kept after a replug | Trying the G-Shift layer |
| G502 LIGHTSPEED | 407F | Partial, tried | Trying the G-Shift layer |
| G502 X (wired, no lights) | C099 | Untested | Shares the G502 X LIGHTSPEED's open question below |
| G502 X LIGHTSPEED | 409F (USB C098) | Partly tried | After a save, the reload (0x8100 fn 3) answered error 02; the profile read back the same ([G502X.md](G502X.md)) |
| G502 X PLUS | 4099 (USB C095) | Untested, a report ([reports/g502xplus-4099-20261205-1415.txt](reports/g502xplus-4099-20261205-1415.txt), #34) | Its light (0x8071) is saved in format 5's records; nothing tried on a real one in G-Lite yet, but PeriHub saved a stage on one, records left as read (perihub#149, [newer-mice.md](newer-mice.md#format-5-the-g502-x-plus)). G-shift layer, macros. After a firmware update its profiles are format 10, which G-Lite only reads ([newer-mice.md](newer-mice.md)) |

## Steps

1. **Button names for the whole family.** The Proteus Spectrum has the HERO's slots; the G502 X and X PLUS get the names from the G502 X LIGHTSPEED's factory bindings ([reports/g502x-409f.txt](reports/g502x-409f.txt)). Done for the X PLUS, whose factory bindings match (#34). `Bindings.Names` picks them by USB or wireless id, as `FoundDevice.IsOriginalG502` does for C07D. Cheap.
2. **The G-shift layer** (built 2026-12-22, [g-shift.md](g-shift.md), to try on each). Every G502 has a G-shift button. In formats 1 to 5 the layer is at 0x60, 4 bytes per button like the main buttons at 0x20; formats 6 to 8 have it at 0x70 (OMM's builders, [research/omm/](research/omm/README.md)). A second set of rows in the Bindings view, saved like the buttons. It can be tried on the original G502: its profile 3 has a real layer (G-shift on the sniper, key shortcuts on the other buttons, [reports/g502-c07d.txt](reports/g502-c07d.txt)).
3. **G502 X PLUS lighting through 0x8071,** reusing the keyboards' 0x8071 code (`G915Lighting`). Done for every 0x8071 mouse with the G203 LIGHTSYNC ([G203.md](G203.md)): live, one effect for all its clusters, Each LED over its 0x8081 LEDs. On the G502 X PLUS (format 5) the light is saved in the profile and lighting control handed back, so the mouse's own idle dimming runs ([newer-mice.md](newer-mice.md)). Untested on one, which may need host mode for it (efaraz27/g502x-control).
4. **Format 10 and the G502 X reload error.** Both need a report and a try from someone with the mouse: format 10's stages and buttons read at their offsets first, then writing.
5. **Macros.** The largest piece, the same for every mouse: [macros-plan.md](macros-plan.md).
