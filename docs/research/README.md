# Logitech G device research

Research date: **2026-11-08**. This directory is a reference-backed expansion map for G-Lite, not a supported-device list. Later notes were added beside it.

## Start here

| Document | Contents |
|---|---|
| [Device map](device-map.md) | Product families, identifiers, protocol route, strongest evidence and remaining gaps |
| [Reference catalog](references.md) | Repositories, protocol documents, capture collections and licenses |
| [Mouse protocols](mice.md) | HID++ 1.0, classic HID++, newer DPI/rate features, G300/G600, profile formats and Superstrike |
| [G602](g602.md) | The G602: its features from a real one, the 0x8080 onboard profile (45 bytes: rate, DPI stages, bindings) and libratbag's quirk |
| [Keyboard protocols](keyboards.md) | Legacy LCD keyboards, older RGB boards, G915/G915 X/G515 and newer models |
| [G910 G keys](g910.md) | Taking the G910's G keys from the F keys, their reports and the M key lights (from two GPL projects, facts only) |
| [keyboard-center](keyboard-center.md) | Its G815, G915, G910, G710+, G510 and G935 facts compared with G-Lite's (GPL, facts only); the wired G915's index in question |
| [Headsets and ASTRO](headsets.md) | Device/capability declarations, HID++, Centurion and ASTRO transport boundaries |
| [ASTRO A50 X](a50x.md) | The A50 X's Centurion framing and features, byte by byte (from LibreHub) |
| [ASTRO A30](a30.md) | The A30's dongle: Centurion in F2 reports, how it's written, and the events it sends |
| [PRO X 2 LIGHTSPEED](prox2.md) | The PRO X 2's Centurion bridge, features and onboard equalizer, byte by byte (from HeadsetControl and Solaar) |
| [G522 LIGHTSPEED](g522.md) | The G522's frames, features and settings: HeadsetLink, HeadsetControl, Solaar and G HUB compared |
| [G735](g735.md) | The G735's frames, battery and live colours, from other projects, and what isn't known |
| [G321](g321.md) | The G321's battery through its dongle, from other projects |
| [G710 and G710+](g710.md) | Every report of theirs, from a dozen projects and LGS's code, and what to ask an owner |
| [Stored effects](stored-effects.md) | Custom light effects kept on a G502 X PLUS and the keyboards: the slots, G HUB's upload, replacing one |
| [Webcams](webcams.md) | The C920: UVC and DirectShow controls, Logitech's extension units, settings lost on unplug |
| [Wheels and other devices](wheels-and-other.md) | G25/G27/G29/G920/G923/PRO/RS50, POWERPLAY, G560 and flight controls |
| [G29](g29.md) | The G29 wheel: modes, input report and commands byte by byte, what G HUB does, Windows' calibration, and what G-Lite can do without a driver |
| [RS50](rs50.md) | The RS50 direct drive wheel (and the G PRO): ids, 64-byte HID++ answers, settings, safe reads, what never to send, and what to build in which order |
| [G HUB, LGS and OMM](vendor-software.md) | Official documentation, device metadata, settings formats and SDK limits |
| [Additional reference queue](additional-reference-leads.md) | Secondary links from logirgb, explicitly not independently audited |
| [Community leads](community.md) | Reddit, Hacker News, SourceForge, forums and issue threads, with evidence quality |
| [Corrections and next captures](next-captures.md) | Conflicting claims, current code coverage gaps and specific evidence still needed |
| [libratbag inventory](libratbag-device-inventory.md) | 53 G/MX518 device definition files, exact match selectors and quirks |
| [Solaar capture inventory](solaar-feature-evidence.md) | 27 checked-in G-device reports and observed feature sets |
| [LGS manifest inventory](lgs-manifest-inventory.md) | 51 physical-device manifest entries, including aliases and revisions |
| [USB ID registry cross-check](usb-id-registry.md) | 79 identifier/name records, including legacy component and mode IDs; no protocol claims |
| [Pinned reference snapshots](snapshots.md) | Exact commits for 27 inspected reference checkouts |
| [More references](more-references.md) | Second pass: the G9x flash write, profile formats 1–5, headset EQ, Centurion, G560, G600 |
| [DviZe.Logitech](dvize.md) | Battery flags and curves, the 0x1895 receivers, 0x8071's effects for all the lights, effects in step across devices, ids (#80) |
| [GitHub search results](github-search.md) | 260 more repos from model and topic searches, unread, with licence and activity |
| [OMM 2.7.4428](omm/README.md) | Read from the binary: profile layouts of formats 1–10, OMM's read, save and restore, effect parameters; the scripts that extract them |
| [App device facts](app-device-descriptors.md) | What LGS, G HUB and Options+ know about every device they support: ids, capabilities, lighting, onboard support; the G HUB receivers table. From the installed apps' descriptors (150 G HUB, 191 Options+, 48 LGS) |
| [Per-device detail](app-device-detail.md) | Per device: analog mm ranges, DPI stage tables, onboard storage route, lighting zones/effects, input/remap surface, headset audio, Options+ pointer/scroll/sensor, programmable CIDs, G-key layout |
| [LGS device detail](lgs-device-detail.md) | Classic devices (G300/400/500/600/700, G9x, G510/710/110/103/105/11/13/15, MX518): ids, DPI stages, report rate, shift modes/colors and the factory button/G-key bindings from the LGS manifests |
| [0x8102 tag store](f8102-tag-store.md) | The newest onboard-profile feature: profiles as protobuf `cards.Card`, the analog preset, the device-side tag container (tags keyed by profile_id + tag_id) |
| [0x1B05 input preset](f1b05-input-preset.md) | The FKC key-remap model: InputPreset, categories, layers, modifiers, G-Shift and the by-id vs embedded layer presets |
| [App review](app-review.md) | What the G HUB, Options+ and LGS facts change for G-Lite, by device group: fixes, additions, order |
| [G HUB's calls](ghub-calls.md) | HID++ calls read from G HUB's agent: angle snapping, DPI light mode, F1-F12 swap, auto-off, equalizer mode, bunny hopping, lift-off |
| [Logitech device models](logi-models/README.md) | The device-facing protobuf messages distilled by domain (lighting, mouse, keyboard, macros, audio, device settings, sim-racing, webcam, productivity), from the schemas the agents embed |

The combined map currently contains **136 rows** for products, aliases, variants, components and unresolved backlog groups. That is not a count of supported or independently tested devices.

## Evidence rules

- **Capture** means a checked-in diagnostic report or an author-described hardware capture. It proves what that unit/firmware/connection exposed, not every sibling model.
- **Implementation** means a source file contains the route or device declaration. It is useful evidence but does not mean it was tested on Windows or in G-Lite.
- **Vendor** means an official manual, manifest or release note. A marketing capability does not reveal its wire protocol.
- **Lead** means an issue, forum report, project claim or incomplete reference that needs confirmation.
- **Inference** is explicitly labeled. A related product name, sensor or LIGHTSPEED logo is insufficient proof of protocol compatibility.

Unless a different VID is shown, Logitech IDs use **046D**. Keep **USB PID**, **receiver USB PID**, **wireless PID (WPID)**, **Bluetooth PID**, and **HID++ device index** in different fields. Linux can expose a receiver child with its WPID as a USB match selector. A shared C539/C547/C54D receiver does not identify the paired product by itself.

Record feature **ID and version**, transport, firmware, profile format, sector size, and capabilities independently. Feature indexes are discovered at runtime and are not stable IDs. A model may have several hardware revisions and region names.

## Most useful findings

As of 2026-11-08. G-Lite has since been built on items 1, 3, 4 and 5; what it supports today is in the project's [README](../../README.md).

1. There is a large HID++ mouse expansion path, but G-Lite's `2201`-only predicate excludes newer `2202` mice. Newer `8061` rates and profile formats also require separate handling.
2. Recorded G502 X and G502 X PLUS devices still have `8060`; do not assign `8061` from the X name or price tier.
3. G300/G300s and G600 use proprietary feature reports. There is MIT-licensed reference code in libratbag; they are not generic HID++ mice.
4. G915 X lighting has concrete small-project references. It must stay separate from the original G915's `8100` profile route; newer keyboards can use `8101`.
5. PRO X 2 headset variants span HID++ and Centurion. ASTRO A50 Gen 5 uses a third protocol; Gen 4 can use VID 9886.
6. The strongest breadth references are device definition tables and hardware reports. The strongest depth references are focused projects with captures. Their claims sometimes conflict; [the open questions](next-captures.md) preserve those conflicts.
7. Logitech's support site now carries a notice saying LGS downloads/documentation were scheduled for removal on **2026-10-31**. Preserve factual manifest inventories and stable references; the old download URL in the repository is not a guarantee of continued availability.

## Scope and limitations

This pass inspected the repository and sibling libratbag/OpenLogi checkouts, fetched 25 additional public reference repositories into the system temporary directory, searched web/issue/forum references, and read installed LGS device manifests. It did not install or run the researched applications. The existing sibling repositories were not pulled or changed. Public source links and pinned commits make the notes usable without those temporary checkouts.

There is no claim that every Logitech G product has been found, that all IDs are exhaustive, or that the listed features work in G-Lite. New and undocumented products remain in the backlog with unknown identifiers instead of guessed values. This repository's MIT rule remains in force: take protocol facts from GPL/AGPL references, never their code or assets.
