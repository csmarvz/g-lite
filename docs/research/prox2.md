# PRO X 2 LIGHTSPEED (USB 0AF7): Centurion through its dongle

Facts only, from three sources (both GPL: no code taken, see the repository's rules):

- HeadsetControl at its current main (2026-12), `lib/devices/logitech_gpro_x2_lightspeed.hpp`, `lib/devices/protocols/logitech_centurion_protocol.hpp` and `tests/test_protocols.cpp`. Battery, sidetone, auto-off and the onboard equalizer, used on real headsets by its contributors.
- Solaar at its current main (2026-12), `lib/logitech_receiver/centurion.py`, `base.py`, `device.py`, `onboard_eq.py` and `settings_templates.py`, and its dump of a real headset, `docs/devices/PRO X 2 LIGHTSPEED 0AF7.text` (Solaar 1.1.19).
- The reports from @Fofonew's headset: [reports/prox2-0af7-20261210-2305.txt](../reports/prox2-0af7-20261210-2305.txt), its collections, before G-Lite could talk to it; [reports/prox2-0af7-20261211-0039.txt](../reports/prox2-0af7-20261211-0039.txt), from its G-Lite screen (below, "On a real one").

Not to be confused with the PRO X 2 that HeadsetControl lists under 0AFB and 0AFC (HID++, [headsets.md](headsets.md)).

## Transport

- The dongle's interface 3 has three collections: `000C:0001` (media keys), `FF13:0001` (reports 06 and 07, 62 bytes, unused here) and `FFA0:0001`, report **51**, 64 bytes in and out (`MI_03&COL03` in the report). Everything goes through the last.
- A frame is `51 <length> <flags> <payload>`, padded with zeros to 64 bytes. The length counts the flags byte and the payload (a 3-byte payload gives `51 04 00 …`, HeadsetControl's test). Flags are 0 for a message that fits one frame.
- The payload is HID++ 2.0 in shape without the device index: `<feature index> <fn << 4 | software id> <parameters>`. An error is `FF <feature index> <fn/swid> <code>`, as in HID++.
- The G522 frames it as `50 <address> <length> <flags>` instead: [g522.md](g522.md).

## The dongle and its bridge

Solaar's dump: the dongle has five features, `0000` root, `0001` FeatureSet, `0100` device info, `0003` the bridge (CentPP bridge) and `010A` firmware update. The headset sits behind the bridge.

- Find the bridge with the dongle's root: fn 0 `00 03` gives `<index> <type> <version>`, as HID++. On Solaar's dongle it's index 3.
- A request to the headset is a bridge fn 1 call: `<bridge> <1 << 4 | swid> <0 << 4 | length high> <length low>` and the sub-message `00 <feature index> <fn << 4 | swid> <parameters>`; the length (12 bits, at most 0x0FFF) counts the sub-message. The high nibble of the first length byte is the sub-device, 0 for the headset (Solaar).
- A sub-message longer than 56 bytes goes in several frames, back to back without waiting: the first carries the bridge's four bytes and 56 bytes of it, the next ones 60 bytes each and nothing else. Each frame's flags are `<fragment index> << 1 | <1 if more follow>`; the dongle answers once, after the last (HeadsetControl and Solaar).
- The dongle first acknowledges: `<bridge> <1 << 4 | swid>` with the request's software id. Then the answer comes as a bridge event (software id 0): `<bridge> 10 <length high> <length low> 00 <feature index> <fn/swid> <reply>`. The event can come before the acknowledgement (Solaar). The headset echoes the sub-message's function and software id (Solaar matches on it).
- A headset error is `<bridge> 10 <length> 00 FF <feature index> <fn/swid> <code>` (Solaar; HeadsetControl's test `07 10 00 05 00 FF 04 20 01`).
- A notification from the headset has `FF` where the `00` is (Solaar). Not read here.
- With the headset off the dongle can refuse the bridge call (`FF <bridge> <1 << 4 | swid> <code>`), or acknowledge it and never answer. The bridge's fn 0 says whether it's connected: `03 E8 00 01 01` on, `03 E8 00 00 01` off (bytes 2 and 3) (HeadsetControl).
- The dongle sends `<bridge> 00 00 <connected>` (fn 0, software id 0) when the headset turns on (1) or off (0) (HeadsetControl).

## The headset's features

Solaar's dump (firmware 0.02, model 26, product 0508), at these indexes, all version 0 there (a real one's report gives their versions, below in "On a real one"):

| Index | Id | What |
|---|---|---|
| 0 | 0000 | root |
| 1 | 0001 | FeatureSet |
| 2 | 0101 | name |
| 3 | 0100 | device info |
| 4 | 0104 | battery |
| 5 | 010A | firmware update: never written |
| 6 | 0108 | auto sleep: read 10 |
| 7 | 0604 | sidetone: read 55 |
| 8 | 0602 | microphone SNR: read on |
| 9 | 0636 | onboard equalizer: 80, 240, 750, 2200 and 6600 Hz, all 0 dB |

Look the indexes up through the bridge's root anyway (HeadsetControl does, by id).

- FeatureSet (0x0001): fn 0 the count; fn 1 `<index>` gives `<n>` and n records `<id high> <id low> <type> <version>` from that index (HeadsetControl reads the id at bytes 1 and 2; the A50 X's base station answers 14 a reply, [a50x.md](a50x.md)).
- Device info (0x0100): fn 0 `<model> <hardware revision> <product BE16>`; fn 1 `<entity>` `<type> ? <version BE16> <name length> <name>`, version shown as `<high>.<low as two digits>`; fn 2 the serial (not read here).
- Battery (0x0104) fn 0: `<percent> <percent> <state>`, state 0 discharging, 1 and 2 charging, 3 full (Solaar; HeadsetControl takes 1 and 2 as charging).
- Auto sleep (0x0108): fn 0 reads, fn 1 writes, in minutes, 0 never (Solaar). The layout depends on the feature's version (Solaar): below 3 one byte, the timer; version 3 two bytes, the timer second (the A50 X's `3C <minutes>`); version 4 and up three bytes, the timer first and the two light timers, which must be written back as read or the headset refuses (HeadsetControl, on the G522). HeadsetControl's PRO X 2 writes the one byte, 0 to 255.
- Sidetone (0x0604): version 0 and 1, fn 0 reads `<microphones> <microphone id> <level>` and fn 1 writes `01 <level>`; version 2 and up, fn 0 reads `<microphones> <microphone id> <reserved> <level>`, fn 1 writes `01 FF <level>`, and fn 2 byte 2 is the number of steps N, the level 0 to N − 1 (Solaar). Version 0 and 1 levels are 0 to 100 (both). Microphone id 1 (HeadsetControl).
- Microphone SNR (0x0602): fn 0 one byte, on or off (Solaar). Not used here.
- Onboard equalizer (0x0636):
  - fn 0 (`GetEQInfos`): byte 0 bit 7 says there's an equalizer in the headset, byte 4 counts the bands (Solaar).
  - fn 1 `00` (`GetEQParameters` of slot 0): `<slot> <bands>` and for each band `<hertz BE16> <gain dB, signed> <Q>` (both).
  - fn 2 (`SetEQParameters`): `<slot> <bands>`, the bands as fn 1 gives them, `05 5A E3 00`, then the coefficients (below). Gains −12 to +12 dB in steps of 1 (both). HeadsetControl writes slot 0; Solaar slot 0, then the same with slot `80` "so the EQ survives a power cycle". Q as read, written back unchanged.
  - The coefficients: a 7-byte header `03 0E 00 02 00 00 00` (02: two sections), then two sections, one for playback at 48 kHz (type 1) and one for the microphone at 16 kHz (type 2), each from the same bands. A section is `<type> 00 <count LE16>`, count = 10 × bands + 3, then count 16-bit little-endian words: the band count, ten words per band, two words for the rescale.
  - A band's five coefficients are the peaking filter of the Audio EQ Cookbook (R. Bristow-Johnson), with A = 10^(gain / 40), w0 = 2π × hertz / rate, α = sin(w0) / (2Q), Q at least 0.1, all divided by a0 = 1 + α / A: b0 = 1 + αA, b1 = −2 cos w0, b2 = 1 − αA, a1 = −2 cos w0, a2 = 1 − α / A.
  - Rescale = max(1, the largest |b0| of the section's bands) × 1.19. b0, b1 and b2 are divided by it, a1 and a2 aren't.
  - Each coefficient as a 32-bit fixed-point number: b0, b2 and a2 × 2^31, b1 and a1 × 2^30, rounded, clamped to 32 bits signed, the low byte cleared. Written high 16 bits first, then low 16 bits, each word little-endian. HeadsetControl's test: −100 / 2^30 in b1 gives the words `FFFF FF00`.
  - The rescale, × 2^26, rounded, clamped and low byte cleared the same way, as two words, high first.
  - For five bands the coefficients are 7 + 2 × (4 + 53 × 2) = 227 bytes, 0x00E3, which is what `05 5A E3 00`'s last two bytes say; the 05 matches the band count (Solaar's note). What 5A means isn't known, so only five bands are written.
  - G HUB's five presets for these bands, in dB (HeadsetControl): Flat 0 0 0 0 0, Bass Boost 4 2 0 0 0, Team Chat −1 2 1 3 3, Shooter −1 −1 4 3 2, MOBA 0 1 1 2 4.

## On a real one

@Fofonew's headset, through G-Lite's screen with G HUB stopped ([reports/prox2-0af7-20261211-0039.txt](../reports/prox2-0af7-20261211-0039.txt)). Every read above answered as described, and the screen showed what the headset held.

- The headset's ten features are at the indexes of Solaar's dump. Their versions (FeatureSet fn 1's last byte): root 2, FeatureSet 1, 0101 1, 0100 5, 0104 2, 010A 5, 0108 1, 0604 1, 0602 1, 0636 1. The dongle's five: root 2, FeatureSet 1, 0100 5, bridge 1, 010A 5.
- Sidetone version 1: fn 0 `01 01 00`, the level at byte 2 (0, off); no fn 2.
- Auto sleep version 1: fn 0 `0A`, one byte, 10 minutes.
- Battery version 2: fn 0 `3B 3B 00`, 59%, discharging.
- Device info fn 0 `1A FF 05 08` (model 1A, product 0508) and fn 1 `00` `01 02 00 02`, firmware 0.02, as Solaar's dump. The dongle answers both the same.
- The bridge's fn 0: `03 7A 00 01 01`, connected (bytes 2 and 3); byte 1 is 7A where HeadsetControl has E8.
- Equalizer fn 0: `80 18 F4 0C 05`. Bit 7 set, five bands; bytes 2 and 3 read −12 and +12, the gain range, and byte 1 is 0x18, 24, their span.
- Equalizer fn 1 `00`: `80 05`, then the five bands with **Q 2** on each (written back as read), holding G HUB's Shooter (−1 −1 4 3 2). Byte 0 is `80` though slot 0 was asked.
- Sidetone fn 1 `01 <level>` was taken and heard (2026-12-11), from 0 to 100 (`64`).
- Equalizer fn 2 was taken and heard (2026-12-11): G HUB's presets written to slot 0, then slot `80`, each acknowledged, with Q 2 written back. The headset kept it after a power cycle.
- Auto sleep fn 1 `05` was taken (2026-12-11): left idle (not worn, nothing playing), the headset turned off by itself within the next 7 minutes, and read `05` again once turned back on. It turned off the same way with G-Lite reading its battery (0x0104 fn 0 through the bridge) every 60 s, so that read doesn't keep it awake.

## deskgear's measurements

[deskgear](https://github.com/Cristianperezd/deskgear) (MIT, `docs/PROTOCOLS.md`, 9fa42a8, read 2027-01-01, #80), on one real headset; its feature table and fn 0 replies match ours.

- Battery request `51 08 00 03 1A 00 03 00 04 0A`, acknowledged by `51 03 00 03 1A`. Charging at 34%: `51 0B 00 03 10 00 06 00 04 0A 22 22 02`; discharging at 39%: `... 27 27 00`.
- The percentage is off around a charge: 34% for a while once plugged in, 100% within about 5 minutes; unplugged, 100, 97, 92, 88 and 86% over 5 minutes, then steady. G-Lite shows it as sent.
- Errors: `51 0A 00 03 10 00 05 00 FF <index> <fn/swid> <code>`. fn 0 of 0x0101 answers 0B, of 0x010A 03.
- On or off: `51 05 00 <bridge> 00 00 <0 off, else on>`; it reads the battery 1.5 s after on. In its code and HeadsetControl's, without a capture.
- The mute button sends nothing and Windows' mute stays off, but the microphone then gives exact silence: a peak of 0.0, against 1e-7 to 1e-3 live, 13 toggles of 13. Seen only while another program records.

## Not known yet

- What the dongle sends when the battery changes.
- Whether slot `80` is what keeps the equalizer after a power cycle (both slots were written), and what fn 1's byte 0 (`80` for slot 0) means: the slot the headset plays from, perhaps.
- Answers longer than one frame (none of the reads here are; the G522's come in parts, [g522.md](g522.md)).
