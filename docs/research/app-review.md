# What the G HUB, Options+ and LGS facts change for G-Lite

A review of 2026-12-28, by device group: what to fix and what to add. The facts are in [app-device-descriptors.md](app-device-descriptors.md), [app-device-detail.md](app-device-detail.md) and [lgs-device-detail.md](lgs-device-detail.md), the calls in [ghub-calls.md](ghub-calls.md). Nothing was tried on a device for it. An app listing a feature for a device doesn't prove the device takes the call.

## Fix first

Done on 2026-12-28, untried on real devices, except as said for the equalizer. The Yeti Orb: effects on idle and in use, voice effects on in use, no Voice meter, the muted states left alone; a colour per state isn't built.

| Device | Problem | Fix |
|---|---|---|
| Yeti Orb | Its four light clusters are states (idle, in use, muted, soft-muted), not places. `MicProtocol` sets all four alike, which may hide the red mute light, and Voice meter lights them one after the other | A colour and effect per state, no Voice meter, voice effects on "in use" only. The likely order, untried: clusters 0 to 3 are idle, in use, soft-muted, muted (locations 0x81, 0x82, 0x84, 0x83) |
| G604 | G HUB gives it no lighting, only a DPI light | Hide lighting, or at least never save it |
| MX518 HERO (C08E) | `FoundDevice.LooksG` doesn't match "MX518", so it probably opens on the other-devices screen. The name it reports isn't known; "MX518", "MX518 Gaming Mouse" and "G MX518 Gaming Mouse" all fail | Recognise it as a gaming mouse |
| Rapid Trigger distance | `AnalogSettings.Within` caps it at the actuation maximum (2.5 or 4.0 mm) | 1.5 mm on the G515 RAPID; 2.0 mm on the G512 X 75 and 98, PRO X TKL RAPID, PRO X2 RAPID and G316 X RAPID |
| PRO X Wireless, G733 | G HUB doesn't flag an onboard equalizer on them, and ours is stored but not heard | The PRO X Wireless has no 0x8310 fn 4 (error 07, read on a real one on 2026-12-28, [ghub-calls.md](ghub-calls.md)), so nothing is left to try there. The equalizer stays, as experimental, in case the reason turns up (decided 2026-12-28). The G733 hasn't been asked |

## Mice

- **Angle snapping** (0x2230): the original G502, G502 Proteus Spectrum, G303, G403, G703, G900 and G903. Done (2026-12-28), set and saved on an original G502.
- **DPI lighting, always on** (0x1300 fn 7): the G502 family, G900, G903, G Pro Wireless and G402. Done (2026-12-28), tried on a G Pro Wireless and an original G502.
- **Button names** from LGS, whose numbers match our slots on the G502 and G9x. Done on 2026-12-28, untried:
  - G502 Proteus Spectrum: as the G502.
  - G500, G500s: 4 back, 5 forward, 7 and 8 tilt left and right, 9 and 10 DPI up and down.
  - G700, G700s: 4 back, 5 forward, 8 battery level, 9 DPI down, 10 DPI up, 12 and 13 tilt left and right. 6, 7 and 11 aren't known.
  - G402: 6 DPI shift, 7 DPI down, 8 DPI up. G302, G303: 6 DPI cycle.
- **G602**: G7 to G9 as labelled, G10 DPI up, G11 DPI down. Done on 2026-12-28 ([g602.md](g602.md)), with its G4 to G11 in the profile's order.
- **G305 X**: two-colour effects. G HUB's fields (two colours, period, intensity) match the layout in the TODO.
- **G705, G502 X PLUS**: Wave over the whole mouse, drawn by G-Lite LED by LED.
- **PRO X 2 generation**: lift-off and bunny hopping. Done (2026-12-28), saved in the profile, untried ([newer-mice.md](../newer-mice.md)). The G305 X has no lift-off setting.
- **Low battery lighting**: probably drawn by G HUB, not the mouse.

## Keyboards

- **G713, G715, PRO X TKL**: the biggest addition (the PRO X TKL saves its F keys and report rate since 2027-01-01, untried, #74). G HUB marks them onboard without the file system flag, like the G915 TKL, so saving, profiles and G keys could probably reuse its 0x8100 code. One report each first.
- **G413, G512 SE, G513, G PRO**: F1-F12 swap (0x40A2). Done (2026-12-28), on the K380, K780 and MX Keys too, untried.
- **G515 RAPID**: per-key actuation, in the file format already known. No key priority: G HUB doesn't support it there.
- **G915 X, G512 X, PRO X 60**: "profiles always active", like the RAPIDs, which G-Lite never puts in host mode. This may explain the host mode TODO. To try on a real one.
- **PRO X2 RAPID**: needs a capture. **G316 family, G517**: need reports. The G316 X RAPID's actuation is 0.2 to 3.4 mm.
- **G815, G915**: G HUB has M1 to M3, each with G-Shift, as planned.
- **G11, G13, G15, G103, G105, G110, G710**: only ids and default bindings. Low priority.

## Headsets, speakers, microphones

- **G535, G933, G935, then G533**: auto-off (0x1F20 fn 1 and 2), shown only if fn 1 answers. Done (2026-12-28), untried.
- **G733**: its top and bottom lights apart (report zones 1 and 0). Done (2026-12-28), untried.
- **G522, A20 X, G325, PRO X 3**: the A50's equalizer type, so one Centurion screen could cover them. Start with the G522, whose transport is documented.
- **G560**: G HUB doesn't offer the audio visualizer effect either. Its bass is 0x8305.
- **Yeti GX**: G HUB lists smooth Cycle and Wave, which `MicProtocol` doesn't encode.
- **Yeti X, Nano, Yeti 2**: no known way to control them.

## Options+ devices

- The control ids could name more mouse buttons in `OtherDevice.ButtonNames`.
- MX Master 4: haptics are 0x19B0 and force sensing 0x19C0; their calls aren't read yet.

## Order

1. The fixes and button names. Done.
2. Calls known, a device or report at hand: G733 zones (done), G515 RAPID per-key actuation.
3. Auto-off on the G535, G933 and G935 (done); lift-off and bunny hopping (done); G305 X two-colour.
4. Reports to ask for: G713, G715, PRO X TKL, G522.
