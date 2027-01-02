# Reference catalog

Checked/discovered 2026-11-08; the last rows of the mouse, keyboard and audio tables on 2026-12-29 (#59), of the mouse and keyboard ones on 2026-12-30 (#65), of the mouse and audio ones on 2026-12-31 (#75), and of the broad and audio ones on 2027-01-01 (#80) and 2027-01-02 (#86). **Deep** means source/recording files were inspected; **lead** means discovery/readme/issue evidence only. Licenses here describe inspected project notices, not permission to import every file or its dependencies. G-Lite's rule remains: no GPL/AGPL code. [Exact commits](snapshots.md) pin the 27 local reference checkouts; links below are navigational unless commit-pinned.

## Broad protocol and device databases

| Reference | Depth / license | Best use |
|---|---|---|
| [libratbag](https://github.com/libratbag/libratbag) | Deep; MIT | 53 G/MX518 definitions, HID++ 1.0/2.0, G300/G600, quirks, profile writes |
| [Solaar](https://github.com/pwr-Solaar/Solaar) | Deep; GPL-2.0 family | Real device dumps, feature versions, Python decoders, Centurion |
| [OpenLogi](https://github.com/AprilNEA/OpenLogi) | Deep; MIT / Apache-2.0 | Typed HID++ feature documentation, fixtures, newer DPI/rate definitions |
| [OpenLogi feature docs](https://openlogi.org/hidpp/features) | Web index inspected | Feature navigation and provenance tags; not all facts hardware-verified |
| [OpenRGB](https://github.com/CalcProgrammer1/OpenRGB) | Deep; GPL-2.0-or-later | Logitech detector, layouts, older controllers, unified HID++ and receiver handling |
| [Linux HID drivers](https://github.com/torvalds/linux/tree/master/drivers/hid) | Focused web reference; GPL family | hid-logitech-hidpp, hid-logitech-dj, hid-lg4ff and IDs; transport/quirk evidence |
| [Logitech cpg-docs](https://github.com/Logitech/cpg-docs) | Deep; vendor documentation, check file terms | Official HID++ framing/root semantics; sparse feature coverage, not the complete gaming protocol |
| [Logitech protocol files at Lekensteyn](https://lekensteyn.nl/files/logitech/) | Public specification references | HID++ 1.0 receiver excerpt and HID++ 2.0 draft |
| [Solaar HID++ document pointer](https://github.com/pwr-Solaar/Solaar/blob/e7304c4c451cc9bb4f206a914844525e67856a28/docs/hidpp-documentation.txt) | Deep | Points to the public Logitech feature-document Drive folder |
| [logirgb research](https://github.com/mevdschee/logirgb/tree/4282d82e00ffb5bd79f96088500a930ca32bc05f/research) | Deep; project MIT, vendor PDFs separate | 8040/8070/8071 specs, G515/G502 hardware logs |
| [DviZe.Logitech](https://github.com/kwerty/DviZe.Logitech) | Battery, lighting and device table code read; GPL-3.0, facts only | C# library: 0x1F20's flags and link event, keeping effects in step across devices as G HUB does, ids of about 200 devices, quirks of some (G915 and G915 TKL zones swapped in effect events). Doesn't say what was tried on real devices |
| [control-logitech](https://github.com/Danix502/control-logitech) | Engine notes and battery code read; MIT | G502 X PLUS, G815 and G733 on real ones: a list of traps (calls that restart a G815, lost replies, per-key frames answered busy), G HUB's battery curve for the G733 0AB5. In Spanish |

The [USB ID registry cross-check](usb-id-registry.md) adds 79 pinned identifier/name records, including legacy component/mode IDs. It is community identifier evidence, not an official Logitech capability list.

## Focused mouse implementations

| Reference | Depth / license | Best use |
|---|---|---|
| [logirgb](https://github.com/mevdschee/logirgb) | Deep; MIT | G502 C08B and wired G515 C358, persistent lighting |
| [OpenMouse mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol) | Deep; AGPL-3.0-or-later package notice | Numeric profile layouts, DPI/LOD/rate and OMM provenance; conflicting/stale prose needs caution |
| [linux-superstrike](https://github.com/mclol0/linux-superstrike) | Deep; MIT | Actual Superstrike identity, profiles, haptics and rate measurements |
| [superstrike-sdk](https://github.com/fawhfi/superstrike-sdk) | Deep; MIT | Windows analog-button travel telemetry, 1B0C event 1 |
| [logi-cli](https://github.com/meech-io/logi-cli) | Deep; MIT | PRO X 2 DEX, IOKit transport and onboard mutations |
| [opengcontrol](https://github.com/kasik96/opengcontrol) | Deep; README says Apache-2.0, inspect file terms | Minimal Rust CLI; default-branch README contains an ID collision |
| [opengcontrol G502 PR #1](https://github.com/kasik96/opengcontrol/pull/1) | PR description inspected; open at inspection | G502/X sector profiles and cross-model button mapping; **not merged default-branch support** |
| [orthory/lowtech](https://github.com/orthory/lowtech) | Lead; README says GPL-2.0-or-later | SUPERLIGHT 2c format-7 read/remap research; its “Bolt” receiver wording needs confirmation |
| [Ahmedxsaad/g502-hub](https://github.com/Ahmedxsaad/g502-hub) | Lead; license not checked | G502 HERO protocol.md, layered minimal implementation |
| [zeex64/openghub](https://github.com/zeex64/openghub) | Lead; license not checked | Superstrike-focused reverse-engineering notes; different project from Slyvan25/OpenGHub |
| [mayankkumar-cmd/G-Zero](https://github.com/mayankkumar-cmd/G-Zero) | Reddit-linked lead; repository not audited | Windows G304/G305 DPI utility and binding problems |
| [AngeloCore/gpx-battery](https://github.com/AngeloCore/gpx-battery) | Readme lead; license not checked | Small Windows native mouse battery utility |
| [lomoco](https://github.com/dougvj/lomoco) | Legacy lead; not audited | Early Logitech USB mouse control; do not assume all G100/G400/MX518 revisions |
| [g502x-onboard-rgb](https://github.com/itsNintu/g502x-onboard-rgb) | Protocol page read; MIT | G502 X PLUS C095: a colour per LED kept on the mouse as a custom effect (0x00D0 upload, 0x8071 slots), done on a real one; its readme warns that this way of writing can damage a mouse |
| [g515-konfigurator](https://github.com/werty1st/g515-konfigurator) | Its storing code read; AGPL-3.0, facts only | G515 LIGHTSPEED TKL: custom effects kept in its one slot and replaced, confirmed on a real one ([stored-effects.md](stored-effects.md)) |
| [keyboard-protocol](https://github.com/OpenMouse-Project/keyboard-protocol) | Its animation code read; AGPL-3.0, facts only | G915 X TKL: an animation uploaded and played from a profile ([stored-effects.md](stored-effects.md)); PRO X TKL: its profile and battery ([keyboards.md](keyboards.md)) |
| [Lares](https://github.com/NahuelGenchi/lares) | Issues #23 and #57 and its HID++ notes read; GPL-2.0, facts only | G715: its profile, and which effects its lighting records play ([keyboards.md](keyboards.md)) |
| [macos-utilities](https://github.com/CarlosMatheus/macos-utilities) | `keyboard_color_picker`'s notes and profile code read; no licence, facts only | PRO X TKL: Static, idle times and brightness saved on a real one ([keyboards.md](keyboards.md)) |
| [G715Customizer](https://github.com/catpuriel/G715Customizer) | Its protocol file and tests read; MIT | G715: lighting, idle times and F keys saved to its format 5 profile, with a saved sector ([keyboards.md](keyboards.md)) |
| [g604-configurator](https://github.com/frenchieb/g604-configurator) | Protocol page read; MIT | G604 measured on a real one: format 3, sleep and reply times, fn 8 stores a sector without a CRC but answers error 04 |
| [ratslap-g305x](https://github.com/pablobc-mx/ratslap-g305x) | Readme read; GPL-3.0, facts only | G305 X SUPERLIGHT 40BB and C0A4, format 7, reading and backup tried on MPM 39.00 build 0012 |
| [LightMouse](https://github.com/Emre1001/LightMouse) | Readme and fixture seen; AGPL-3.0, facts only | G502 X PLUS format 5, with a real one's factory profile in `tests/fixtures` |
| [g703-mac-config](https://github.com/m-try1/g703-mac-config) | Readme read; GPL-2.0-or-later, facts only | G703 HERO, firmware 22.02: rate and DPI saved on a real one |
| [Tavo](https://github.com/ndbeals/Tavo) | Protocol page read; AGPL-3.0, facts only | G502 LIGHTSPEED 407F on a real one: G HUB captures described, macros that repeat and the binding that stops them, 0x8110, the factory profile |
| [Logi-Mouse](https://github.com/AeroCrafter/Logi-Mouse) | Readme read; MIT | G304 X LIGHTSPEED C0A7 and 40BC: ids, firmware and profile format read from a real one |
| [AetherControl](https://github.com/michael-systems/AetherControl) | Readme and capability page read; MIT | G502 X PLUS 4099 on format 5, tried on a real one: rate, DPI and lighting, and the LampArray service locking its light until the mouse is switched off and on |
| [gshift](https://github.com/atharvrawal/gshift) | Readme read; MIT | G402 C07E, firmware 90.03: button order (`src/binding.cpp`), G-shift layer and onboard macros tried on a real one |
| [superlight-pair](https://github.com/mirandsadriu2-hash/superlight-pair) | Pairing code read; MIT | PRO X SUPERLIGHT C094 paired with and removed from a C547 receiver, on real ones: receiver registers 0x00, 0x02, 0xB2 and 0xB5 |
| [AltHub](https://github.com/sdigo-tech/AltHub) | HID++ code and feature page read; PolyForm Noncommercial, facts only | Macros stored on a G502 X LIGHTSPEED, key assignments on a Japanese G515 RAPID TKL, a G813's G keys and a G512 Carbon's lighting, each on a real one |

## Keyboards and legacy GamePanel

| Reference | Depth / license | Best use |
|---|---|---|
| [g810-led](https://github.com/MatMoul/g810-led) | Deep; GPL-3.0 | Exact 13 PID entries, per-key/native effects and keyboard families |
| [g810-led-resources](https://github.com/MatMoul/g810-led-resources) | Linked capture collection; not fully read | USB dumps separated from source repository |
| [keyleds](https://github.com/keyleds/keyleds) | Readme/project lead; GPL-3.0 | 8080 key/zone discovery and animations |
| [logitech-g515-onboard](https://github.com/federico-duppa/logitech-g515-onboard) | Deep/reference reviewed with existing repo; GPL-3.0 | G515 8101 storage layout |
| [g915x-heatmap](https://github.com/TheMorpheus407/g915x-heatmap) | Deep; MIT | C356 8081 protocol, software ownership, LED IDs and capture pitfalls |
| [g915x-rgb](https://github.com/joshman1019/g915x-rgb) | Deep/readme/source identity; MIT | C359 per-key lighting and host profiles |
| [g910-gkey-macro-support](https://github.com/JSubelj/g910-gkey-macro-support) | Readme/wiki lead; file license not checked | G-key capture and disabling default F-key mapping |
| [LogiGSK](https://github.com/MohamadSaada/LogiGSK) | Readme lead; GPL-3.0 | Historical G410/G610/G810/G910 UI/layout and effects |
| [logitech-led-control](https://github.com/peppapig450/logitech-led-control) | Readme lead; GPL-3.0 | Rust g810-led-style native effects and profiles |
| [libg15, netfab fork](https://github.com/netfab/libg15) | Deep; GPL-2.0 | G11/G13/G15/G110/G510 device table, color, LCD and events |
| [ecraven/g13](https://github.com/ecraven/g13) | Deep/readme; public-domain files plus per-file MIT-style notices | Focused G13 input, joystick, color and LCD |
| [g15tools](https://sourceforge.net/projects/g15tools/) | Project/archive inspected; GPL-2.0 | libg15/g15render/daemon history, mailing lists and old patches |
| [G19Linux](https://sourceforge.net/projects/g19linux/) | Project inspected; GPL-2.0, inactive | libg19/libg19draw/g19d and older G19 protocol |
| [G19Control](https://github.com/Deluxxfreak/G19Control) | Deep; GPL-3.0, facts only | G19 on Windows, measured on a real one: backlight 07, M key lights 05, G keys in input report 02, onboard memory 04/06, LCD over libusbK or LGPBTDD. See [G19.md](../G19.md) |
| [henninglive/logitech-led](https://github.com/henninglive/logitech-led/blob/master/DEVICES.md) | Capability-document lead; not a raw driver | Old SDK lighting limitations by product; recheck primary SDK/manual before asserting hardware behavior |
| [RGB.NET](https://github.com/DarthAffe/RGB.NET) | PR/release lead; file terms not checked here | New model names/layouts, G515 RAPID PR #447; identify SDK dependency before calling it direct hardware support |
| [G316X](https://github.com/OnlyTegra/G316X) | Lighting code read; MIT | G316 X 98 C36B: 97 key ids and the 30 light bar zones over 0x8081, from [a SignalRGB plugin](https://github.com/purrk0t/g316x-signalrgb-plugin) (MIT). See [G316X.md](../G316X.md) |
| [g710-keys](https://github.com/kelno/g710-keys) | Protocol page read; MIT | G710+ C24D on a real one: backlight levels, G-key table, M lights, with captures |
| [K900/g710](https://github.com/K900/g710), [g710plus-linux](https://github.com/nirenjan/g710plus-linux), [logitech-g710-linux-driver](https://github.com/Wattos/logitech-g710-linux-driver), [libg710p](https://github.com/jgeboski/libg710p), [g710-linux-drivers-ui](https://github.com/dilo00o/g710-linux-drivers-ui), [G710-Remapper](https://github.com/KrantuZiru/G710-Remapper), [krantu-gmacro](https://github.com/KrantuZiru/krantu-gmacro), [logitech-g710-macos](https://github.com/jk8978/logitech-g710-macos), [g710plus](https://github.com/halo/g710plus), [sidewinderd](https://github.com/tolga9009/sidewinderd) | Code read; licences in [g710.md](g710.md), some none (facts only) | G710+ C24D: light, G keys, M lights, Game mode |

## Audio, wheels and applications

| Reference | Depth / license | Best use |
|---|---|---|
| [HeadsetControl](https://github.com/Sapd/HeadsetControl) | Deep; GPL-3.0 | 10 Logitech/ASTRO implementations, PID variants, selector/capability tables |
| [g933-utils](https://github.com/ashkitten/g933-utils) | Reference/source attribution inspected; MIT | Early G933 protocol reference credited by HeadsetControl |
| [LGSTrayEx](https://github.com/strain08/LGSTrayEx) | Deep; GPL-3.0 | Windows native HID++, Centurion and separate G HUB websocket route |
| [LGSTrayBattery](https://github.com/andyvorld/LGSTrayBattery) | Project/issues lead; check terms | Older native/G HUB telemetry and new-device enumeration issues |
| [Oversteer](https://github.com/berarma/oversteer) | Deep; GPL-3.0 | Wheel IDs and config model |
| [new-lg4ff](https://github.com/berarma/new-lg4ff) | Deep/reference; GPL-2.0-derived | Legacy wheel protocol and force feedback |
| [TrueForce Linux driver](https://github.com/mescon/logitech-trueforce-linux-driver) | Deep; GPL-2.0 | RS50/PRO/G923 protocol, 64-byte reports, actual capture references |
| [Slyvan25/OpenGHub](https://github.com/Slyvan25/OpenGHub) | Deep; MIT | Broad app, G HUB device/depot metadata and profile import; breadth claims are not hardware validation |
| [logi-ghub-linux](https://github.com/theo-antonescu/logi-ghub-linux) | Readme lead; GPL-2.0-or-later | Author-tested G502 X LIGHTSPEED, G915 X TKL, G600; limitations are useful |
| [LogitechGDeviceInfo](https://github.com/infinitysky/LogitechGDeviceInfo) | Readme lead; terms not checked | Windows dynamic-feature discovery and candid unsupported-family list |
| [HaloDaemon-plugins](https://github.com/TimP4w/HaloDaemon-plugins) | Published index lead; terms not checked | Separate Logitech G560 and HID++ protocol documents |
| [hypercolor](https://github.com/hyperb1iss/hypercolor) | Compatibility index lead; terms not checked | Logitech G13/G19/G560/G600 driver-family pointers; not independent device verification |
| [headsetlink](https://github.com/JOCKER3201/headsetlink) | Protocol page and source read; MIT | G522 0B18: Centurion frames, feature list and settings, on firmware 7.126; its writes only put back the value read ([g522.md](g522.md)) |
| [logitech-g735-openrgb](https://github.com/hieulekmt111-cyber/logitech-g735-openrgb) | Controller code read; GPL-2.0-or-later in its source header, facts only | G735 0AD8: Centurion in 271-byte F2 reports on FF03, live colours for both sides ([g735.md](g735.md)) |
| [TaskbarVitals](https://github.com/symNistaken/TaskbarVitals), [Wireless-Device-Battery-Monitor](https://github.com/ferloom/Wireless-Device-Battery-Monitor), [battery-hub](https://github.com/battery-hub/battery-hub) | Their G735 drivers read; GPL-3.0, GPL-3.0 and MIT, facts only | G735 0AD8: the battery, from a G HUB capture; a scan of what a real one sends ([g735.md](g735.md)) |
| [LogiWheelHost](https://github.com/botsofcog/LogiWheelHost) | Header read; MIT | G923 PlayStation: switch to PC mode (C267, report 30, `F8 09 07 01 01`), buttons and rev lights confirmed on a C266 |
| [g321-studio](https://github.com/gleyssonsc/g321-studio) | Battery code read; MIT | G321 0B39: the battery through its dongle |
| [Logitech-G321](https://github.com/0707soo/Logitech-G321) | Protocol page read; no licence, facts only | G321 0B39: the battery read checked on a real one, the dongle's collections and report ids |
| [g435-hub](https://github.com/minchiki/g435-hub) | Battery page read; MIT | G435 0ACB on a real one: the battery's voltage through its dongle's bridge mode, with a measured discharge curve. No percentage or charging state; the sound may drop for about a second while reading |
| [deskgear](https://github.com/Cristianperezd/deskgear) | Protocol page read; MIT | PRO X 2 LIGHTSPEED 0AF7 on a real one: feature table with fn 0 replies, how the battery percentage behaves after charging, and the mute button, which reports nothing but leaves exact silence on the microphone |
| [hidpilot](https://github.com/leandrodaf/hidpilot) | Zone Vibe protocol page read; MIT | Zone Vibe Wireless 0AF0: Centurion on report 22, address F1, its 12 features (battery, auto sleep, five-band equalizer, sidetone, mute), read from a real one and from Logi Tune. Warns that a write sent without its parameters is applied with whatever follows |

## Vendor configuration tools and research

- [Official G HUB release notes](https://marketplace.logi.com/releasenotes/ghub/en), [official OMM landing page](https://support.logi.com/hc/en-us/articles/360059641133-Onboard-Memory-Manager), [official developer SDKs](https://www.logitechg.com/en-us/programs/developer-alliance). See [vendor notes](vendor-software.md) for actual observations and inaccessible content.
- [G HUB settings extractor](https://github.com/gabfv/logitech-g-hub-settings-extractor), MIT: SQLite/JSON representation.
- [ghubMacroEditor](https://github.com/A-Bomb/ghubMacroEditor): macro schema and assignments, license not checked.
- [G HUB configuration incident](https://github.com/xcogito/Logitech_GHub_Fix): version-specific database bloat investigation; not generalized to every installation.
- [Logitech G15 SDK mirror](https://github.com/DY357LX/Logitech-G15-SDK): historical GamePanel docs; vendor terms, no code/assets imported.

## Efficient search strategy used

First enumerate source tables and capture directories, then search exact model + PID/WPID + issue terms. Use focused implementation docs to fill protocol details. Follow useful HN/Reddit posts back to source/PRs, and record whether a claimed implementation is on the default branch. Use forums for mode/firmware quirks, not authoritative command bytes. Keep negative/ambiguous results in the backlog instead of inventing IDs. Search exact Logitech product phrases: short G-series numbers collide with laptops, GPUs and unrelated products.

## Direct follow-ups from logirgb's reference index

- [RigDeck](https://github.com/gabriellaines/rigdeck), GPL-3.0, directly inspected: unusually detailed PRO X TKL RAPID C35B capture/feature/storage/analog/lighting document. It distinguishes live file application from flash persistence. See [keyboard follow-up](keyboards.md#pro-x-tkl-rapid-direct-capture-follow-up).
- [loxsmoke/openlogi-net](https://github.com/loxsmoke/openlogi-net), MIT, directly inspected: Windows C#/.NET 10 HID++ implementation, receiver/POWERPLAY discovery, legacy read-only catalog and RGB/onboard features. Its modern runtime and dependencies are unsuitable for direct drop-in reuse in G-Lite's C# 5 target, but the Windows transport/provenance is useful.
- [Xteom/logitech_linux_controllers](https://github.com/Xteom/logitech_linux_controllers), direct README + source identity/handshake inspection; license not established in root: G560 0A78 and G815 C33F implementations. The root README understates newer G815 source coverage. Do not mistake its test fakes for capture evidence.
- [Secondary reference queue](additional-reference-leads.md): more specialized projects found in logirgb's research, with the originating source file. These are unverified leads, not a support or license claim.
