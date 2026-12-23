# What G-Lite can do on each device

The details behind the README's [Supported devices](../README.md#supported-devices), which has each one's status.

## Keyboards

| Device | Connection | What G-Lite can do |
|---|---|---|
| G915 TKL | LIGHTSPEED receiver | Lighting effects, colour, speed, direction, brightness, the Screen effect, idle dimming and turn-off, profiles, and saving to the keyboard's onboard profile, with backups. Experimental, not tried yet: F1–F12 (its G keys) set to a key, a media key, a mouse click or nothing, and the keys Game mode turns off. See [G815-G915.md](G815-G915.md). |
| G213 | USB | Off, Static, Breathe, Cycle and Wave on the whole keyboard, Off and Static on each of its five areas, with colour, speed, direction and brightness, a live key picture, and profiles. The keyboard can't store lighting (G HUB can't either), so G-Lite sets it again at each start. See [G213.md](G213.md). |
| G815 | USB | Lighting effects, colour, speed, direction, its five brightness levels, the Screen effect, profiles, and saving to the keyboard's onboard profiles, with backups. M1–M3 switch the profile from G-Lite and are followed when pressed, as is the brightness key. G1–G5 can be set to a key, a media key, a mouse click, an onboard macro or nothing, and the factory profile restored. Pick the keys the Game mode key turns off. See [G815-G915.md](G815-G915.md). |
| G413 | USB | Off, Static and Breathe with brightness (one colour: G-Lite's brightness works within the keyboard's own level, Fn+F7), speed and profiles, an Audio effect (the lighting follows the PC's sound), a live key picture, and the Game mode keys. The keyboard's lighting is set again at each start. See [G413.md](G413.md). |
| G515 LIGHTSPEED TKL | LIGHTSPEED receiver or USB | Lighting effects, colour, speed, direction, brightness, idle dimming and turn-off, profiles, saving to the keyboard, backups and restoring them, factory reset, bindings and onboard macros, and the keys Game mode turns off (Windows and Menu too, if you pick them) |
| G512 X 75 | USB | Lighting effects, colour, speed, direction, brightness, the Screen effect, the live effects and profiles, on the keys and the light bar, together or each with its own effect. Experimental: the keys Game mode turns off, and the actuation point for all keys and Rapid Trigger, live (untried). Not yet: saving to the keyboard, and the knobs. See [G512X.md](G512X.md). |
| G512, G513, G PRO keyboard, G810, G910, G410 and other older G keyboards | USB | Off, Static, Breathe and Cycle with colour, speed and brightness, on all zones or each one (keys, logo), and profiles. An Audio effect (the lighting follows the PC's sound). A key picture on the G512, G513, G PRO keyboard, G810, G910 and G410, and with it, experimental: G-Lite's live effects drawn key by key (Starlight, Echo, Audio, Rain, Fire, Aurora) where the keyboard has per-key colours, and the keys Game mode turns off where it has Game mode. Wave where the keyboard lists it. Not saved to the keyboard. Not yet: per-key colours of your own. See [keyboards-8070.md](keyboards-8070.md). |
| G915 | LIGHTSPEED receiver | The same as the G915 TKL, with G1–G5 in place of F1–F12 for the bindings, and onboard macros on G1–G5, experimental. |
| G515 RAPID TKL | USB | Lighting effects, colour, speed, direction, brightness, the Screen and live effects, and profiles. Its onboard profiles (FN+F2 to F4) as P1, P2…: picked from G-Lite and followed when picked on the keyboard, each with its actuation and Rapid Trigger. Saving the lighting into the running profile, with backups. The actuation point for all keys, Rapid Trigger and its distance, live and saved into the running profile. Confirmed by a user. See [G515-RAPID.md](G515-RAPID.md). |
| PRO X TKL RAPID | USB | The same as the G515 RAPID TKL, saving included, with an actuation point up to 4.0 mm. The key picture is the G515's. See [G515-RAPID.md](G515-RAPID.md). |
| G915 X, G713, G715, PRO X TKL, PRO X 60, G512 X 98 and other newer G keyboards | LIGHTSPEED receiver or USB | Lighting effects, colour, speed, direction, brightness, the Screen effect and profiles. Not saved to the keyboard, except on the G915 X and G915 X TKL: Save writes the lighting and idle times into the profile they run (untried on a real one). The key picture is picked from the keyboard's name (TKL, 60%, 75%, full size) and may not match, except on the G915 X and G915 X TKL, which have their own (G1–G9, the media keys, the logo); picking their Game mode keys is experimental. See [G915X.md](G915X.md). |
| G510 and G510s | USB | Backlight Off, Static, Breathe and Cycle, with colour, brightness and speed, and profiles, on a picture of the keyboard. M1–M3 each have their own lighting: pick one in G-Lite and its M key lights. Bindings for G1–G18 in each M set (clicks, keystrokes, media keys), sent by G-Lite while it runs; the keyboard's M keys switch the set. The Game mode switch's state. Breathe and Cycle are run by G-Lite, so they stop when it quits. Not saved to the keyboard. Not yet: the LCD. See [G510.md](G510.md). |
| G19 and G19s | USB | The same as the G510, with G1–G12 for the bindings. A G key left on Default types its F key, as the G19 does without Logitech software; Disabled makes it do nothing, and G-Lite hides that F key for the keys it acts on. The LCD is left out. |

## Mice

| Device | Connection | What G-Lite can do |
|---|---|---|
| G305 LIGHTSPEED | LIGHTSPEED receiver | DPI and DPI stage, lighting of the status light, report rate, profiles, saving to the mouse (the first save adds a profile next to the factory one), backups and restoring them, factory profile |
| G Pro Wireless | LIGHTSPEED receiver | DPI and DPI stage, logo lighting, report rate, profiles, saving to the mouse, backups and restoring them, factory profile |
| G9x Laser Mouse | USB | DPI and DPI stage, colour (Off and Static), report rate, profiles and switching between them, bindings, saving to the mouse, backups and restoring them. See [G9x.md](G9x.md). |
| G502 LIGHTSPEED | LIGHTSPEED receiver | DPI and DPI stage, lighting (both zones get the same effect), report rate, profiles, saving to the mouse, backups and restoring them, factory profile, invert scrolling, bindings. |
| G502 HERO | USB | DPI and DPI stage, lighting, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, bindings. Confirmed on a real one by a user (lighting, bindings, DPI stages saved and kept after a replug). |
| G303 and G502 Proteus Spectrum | USB | The same as the G502 HERO, whose profiles they share. Built from the protocol notes of libratbag, Solaar and g502-hub. |
| G502 (Proteus Core, the original) | USB | DPI and DPI stage, report rate, its three profiles, saving to the mouse, backups and restoring them, factory profile, bindings, the logo (off, static or breathing, live only). The DPI and profile lights stay the mouse's. See [G502.md](G502.md). |
| PRO X SUPERLIGHT 2, PRO X 2 DEX, PRO X 2, G502 X and other newer G mice | LIGHTSPEED receiver or USB | DPI, switching between the DPI stages saved on the mouse, the report rate up to 8000 Hz, and bindings. On the SUPERLIGHT 2, the DEX and other mice with profile format 6, 7 or 8: saving the DPI stages, report rate and buttons to the mouse, with backups, and restoring the factory profile. On the PRO X3 SUPERSTRIKE, the clicks' actuation point, rapid trigger and haptics, live and saved ([superstrike.md](superstrike.md)). Some of these mice only accept their saved DPI stages. See [newer-mice.md](newer-mice.md). |
| PRO X2 SUPERSTRIKE | LIGHTSPEED receiver or USB | DPI stages, report rate up to 8000 Hz, bindings, the clicks' actuation point, rapid trigger and haptics ([superstrike.md](superstrike.md)), saving to the mouse, backups, factory profile |
| G305 X SUPERLIGHT | LIGHTSPEED receiver | DPI stages, report rate up to 8000 Hz, profiles, bindings, lighting, saving them to the mouse with backups, factory profile. Built from a user's report and confirmed by them, its lighting saved too. See [newer-mice.md](newer-mice.md). |
| G604 LIGHTSPEED | LIGHTSPEED receiver | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, invert scrolling, bindings for its 15 buttons. Its one light zone is offered, but which light it drives isn't known yet. Built from a user's report. See [G604.md](G604.md). |
| G903 and G903 HERO | LIGHTSPEED receiver, POWERPLAY or USB | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, lighting (saved to the mouse too), bindings for its 12 buttons, invert scrolling on the HERO. The G903 built from a user's report, the HERO from Solaar's and PeriHub's notes. |
| PRO X SUPERLIGHT (the first one) | LIGHTSPEED receiver or USB | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, bindings. Its lighting record is kept as it is. See [newer-mice.md](newer-mice.md#format-4-the-original-pro-x-superlight). |
| G502 X PLUS | LIGHTSPEED receiver or USB | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, factory profile, bindings. Lighting with its factory effects, saved to the mouse too, untried on one. Saving needs the firmware with profile format 5: after a firmware update that moves it to format 10, G-Lite only reads it. Built from OMM's profile layouts and GOMM; PeriHub saved a DPI stage on a real one the same way (its issue #149). See [newer-mice.md](newer-mice.md#format-5-the-g502-x-plus). |
| G705 | LIGHTSPEED receiver, Bluetooth or USB | DPI and DPI stage, report rate, saving to the mouse, backups and restoring them, factory profile, bindings, lighting (Static, Breathe, Cycle and Immerse, each of its four LEDs live) saved in the profile, the shutdown effect, when the lights dim and go off. Built from a report and tried on a real one. See [newer-mice.md](newer-mice.md#format-5-the-g502-x-plus). |
| G203 (Prodigy and LIGHTSYNC), G102 | USB | DPI and DPI stage, report rate, profiles, saving to the mouse, backups and restoring them, lighting (saved to the mouse, but for a colour of its own on each of the LIGHTSYNC's three LEDs, live only), and the startup effect and demo at startup turned off on the mouse. See [G203.md](G203.md). |
| G300, G300s | USB | The active profile's DPI levels (250 to 2500), report rate, colour (eight) and bindings, saved to the mouse with backups. Nothing changes until you save. Built from PeriHub, which saved on a G300. See [G300.md](G300.md). |
| G600 | USB | The active mode's DPI levels (200 to 8200), report rate, lighting, DPI Shift and 20 buttons, saved to the mouse with backups. Nothing changes until you save. See [G600.md](G600.md). |
| G500 and G500s | USB | DPI and DPI stage (up to 8200 on the G500s), report rate, profiles and switching between them, bindings (named Button 4 to 13 until a report tells which is which), saving to the mouse, backups and restoring them. They save like the G9x. See [G9x.md](G9x.md). |
| G5, G9, G700 and G700s | USB | DPI (from the G5's four settings, the G9's 200–3200, or 200–5700 / 8200 on the G700 and G700s), report rate and the G9's colour, set while G-Lite runs. Not saved to the mouse, except on the G9 (tried on a real one) and the G700 and G700s on their cable (untried): Save to mouse writes the DPI stages, report rate, buttons and the G9's colour into the profile it runs, and its profiles can be switched. The G700 and G700s on their cable or through their receiver, which stays live only. See [G9x.md](G9x.md). |

**G-Shift** (the G-Shift toggle in Bindings, and when binding a macro): a second set of bindings, used while the button or key bound to G-Shift is held. On the G815, G915 and G915 TKL, and on the mice above that G-Lite saves profiles to, except the G300 and the G9x family (G5, G9, G9x, G500, G500s, G700 and G700s). On the G502 X and G502 X PLUS, for the wheel too. Tried on a G Pro Wireless, experimental on the others. See [g-shift.md](g-shift.md).

**Onboard macros** (the Onboard macros button on the mouse's or keyboard's screen): make, record and edit macros, and save them to a button, on the mice above that G-Lite saves profiles to, except the G300 and G600, and to the G815's G1–G5 (tried on a real one). Experimental on the G915's G1–G5: nobody has saved a macro to one yet, so after saving one, press the key and tell us in an issue whether it played. Recording takes keys with any of Ctrl, Shift, Alt and Win (Ctrl + Shift + S), clicks and the wheel, with a modifier too (Ctrl + Scroll down). Tried on a G Pro Wireless, the original G502, a G705 and a G9 (whose macros LGS saved show too). Experimental on the G9x, G500, G500s, G700 and G700s, which keep theirs the G9's way. Experimental on the newer mice (profile format 6, 7 or 8: the PRO X SUPERLIGHT 2, the PRO X 2 and PRO X 2 DEX mice, the PRO X2 SUPERSTRIKE, the G305 X SUPERLIGHT and others): nobody has seen a macro play on these yet, so after saving one, press the button and tell us in an issue whether it played. See [macros-plan.md](macros-plan.md).

## Headsets

| Device | Connection | What G-Lite can do |
|---|---|---|
| PRO X Wireless | Its own LIGHTSPEED receiver | Sidetone, turning off when idle, battery, profiles. Equalizer: experimental. |
| G733 | Its own LIGHTSPEED receiver | Lighting (every zone at once), sidetone, turning off when idle, battery, profiles. Equalizer: experimental. Confirmed by a user. |
| A50 X, A50 Gen 5 | Its base station, USB | Volume, the game and voice mix, sidetone, headset tones, the microphone's noise gate, the headphones' and microphone's equalizers, the base station's light, turning off when idle, battery, profiles. See [research/a50x.md](research/a50x.md). |
| PRO X 2 LIGHTSPEED (USB 0AF7) | Its own LIGHTSPEED receiver | Sidetone, the equalizer (five bands, G HUB's presets), turning off when idle, battery, profiles. See [research/prox2.md](research/prox2.md). |
| G735, G522 and other G headsets | USB | Listed in the sidebar so a report can be sent. Nothing can be changed yet. |

## Speakers and POWERPLAY

| Device | Connection | What G-Lite can do |
|---|---|---|
| G560 Gaming Speaker | USB | Lighting effects, colour, speed, brightness and profiles, on all four zones or each one (bottom left, bottom right, top left, top right), on a picture of the speakers, and the Screen effect. Not saved to the speaker. Not yet: the audio visualizer effect, the equalizer. See [G560.md](G560.md). |
| POWERPLAY (the mat, on its receiver) | LIGHTSPEED receiver | The logo's lighting: Off, Static, Cycle and Breathe, colour, brightness and speed, set live and set again when G-Lite starts. Its startup effect is shown; switching it is untried. Not yet: turning charging off. |

## Lights

| Device | Connection | What G-Lite can do |
|---|---|---|
| Litra Beam LX, Beam and Glow | USB | Front light on and off, brightness and colour temperature. On the Beam LX, the back light: on and off, brightness, Static, Breathe, Cycle, Wave and the Screen effect, with a colour for all seven zones or each one, and a live picture of the light. Profiles. See [Litra.md](Litra.md). |

## Microphones

| Device | Connection | What G-Lite can do |
|---|---|---|
| Yeti Orb | USB | The light: Off, Static, Breathe and Cycle, and voice effects that follow your voice (brightness, a colour from quiet to loud, a meter across its four light zones). Set again when G-Lite starts. See [microphones.md](microphones.md). |
| Yeti GX | USB | Mute, gain and Smart Audio Lock, and the light as on the Yeti Orb. See [microphones.md](microphones.md). |

Devices that aren't saved to are set again by G-Lite each time it starts.

## Other Logitech devices

| Device | Connection | What G-Lite can do |
|---|---|---|
| MX Mechanical Mini | Bluetooth or Bolt receiver | The backlight: on and off, automatic or a level from 0 (off) to 7, its effects (Static, Contrast, Breathing, Waves, Reaction, Random), how long before it fades, and battery saving, on a picture of the keyboard (with ISO's Enter when its layout is ISO). F1–F12 as media keys or standard keys, turning off Caps Lock, Scroll Lock, Insert or the Windows key, and Easy-Switch with each computer's name. Levels and automatic need firmware 72.03 or later (Logi Options+ updates it). Tried on a real keyboard over Bluetooth; battery saving not tried yet. |
| MX Master, MX Anywhere, MX Keys, MX Mechanical, Craft, Signature M650, K380s, MX Creative Keypad and other Logitech devices | Bolt or Unifying receiver, or USB | Pointer speed, SmartShift and the wheel's mode, inverted scrolling, the thumb wheel's direction, a mouse's buttons swapped among those it allows, the backlight and its effects, brightness, F1–F12 as media keys, turning off keys, the Craft's crown, layout and key assignments, and switching computers (Easy-Switch), when the device has them. The MX Keys S, the MX Mechanical, the Craft and the K380s get a picture of their keys, like the MX Mechanical Mini; F1–F12 as media keys was tried on a real MX Keys S. G-Lite sets your changes again when the device comes back. Shortcuts and apps on buttons, gestures and per-app settings stay in Logi Options+. See [other-devices.md](other-devices.md). |

Logitech devices with none of these settings show up in the sidebar with their connection, battery and firmware. Devices that could come next are listed in [#11](https://github.com/csmarvz/g-lite/issues/11).
