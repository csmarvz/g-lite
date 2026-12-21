# G515 RAPID TKL

A wired, low-profile TKL with analog switches (USB C363). G-Lite gives it live lighting through `KeyboardKinds.For`, with the G515 TKL's picture without its top strip, its profiles in the footer, and Save, which writes the lighting into the profile it runs (`KeyboardKinds.SavesRunningProfile`). Untested: the first report ([reports/g515rapidtkl-c363.txt](reports/g515rapidtkl-c363.txt), firmware U1 78.00, build 0004, 2026-12-04) doesn't say whether the lighting worked.

## The keyboard

From Logitech's setup guide (`g515-rapid-tkl-setup-guide-emea.pdf`) and a product photo:

- The G515's main block. Above it, a round Game mode button with a small light beside it on the left, and a Caps Lock light on the right. No media keys, no roller, no brightness key.
- Three onboard profiles, picked with FN+F2, F3 and F4, each with its own LED colour, actuation point and Rapid Trigger (1.0 mm on, 1.0 mm off, 1.5 mm on). FN+F5 picks a fourth, the Customizable Analog Profile, whose actuation point (FN+F6) and Rapid Trigger (F7 in that mode) are set on the keyboard; the number keys light up to show the value.
- On the FN layer: play, stop, previous, next, mute, volume and brightness (5 levels).
- Game mode blocks the Windows and Menu keys.

## What the report shows

- The G515 TKL's features without the wireless ones (0x1004 battery, 0x1D4B, 0x0007), plus 0x00C3, 0x1B08 and hidden 0x18A1, 0x920B and 0xF008. 0x4540 gives layout 0x0F, which G-Lite takes as ISO.
- 0x8081 lists the G515's ids (0x00–0x4F, 0x61–0x6F, 0xFE) and five more: 0x96, 0x98, 0x99, 0x9A, 0x9B. On the G915 family Brightness, Play, Mute, Next and Previous are 0x99 and 0x9B–0x9E; OpenRGB has the PRO X RAPID's Brightness, Play and Next at 0x96, 0x98 and 0x9A, so these five are the same keys three ids down. This keyboard has none of them: they are probably the PRO X TKL RAPID's, from a shared firmware, or its two lights. A try would tell which, if any, lights.
- 0x8101 directory 0x0000: CRC32 `145A457F`, 5 entries (the G515's has 1, the G512 X 75's 6). The first is `01 8101 40 6D`, CRC32 `506DC513`, file 08: a profile of 0x6D (109) bytes, as on the PRO X TKL RAPID. This report read only 16 bytes of a directory, so the other four aren't shown (reports after 0.1.7-beta read it whole); from the guide and rigdeck's PRO X TKL RAPID capture (08, 09, 0A and the Rapid Trigger file 0B), they would be the other profiles and the analog settings.
- The factory directory 0x0100 has 4 entries, the first file 01 (0x6D bytes, CRC32 `3BD406DE`).
- 0x0008 answers (the G512 X 75's didn't) and differs from the factory profile, so software wrote it (G HUB, probably). Bytes 0–1 `00 01` (the factory's `01 01`), 2–5 `FF`, the name from byte 6 in UTF-16 big endian ("PROFILE_NAM", 12 characters at most), and a static colour record at 0x29 (`01 0B C7 FD 02`) where the factory has `01 FF 72 03` at 0x1E and 0x29 and `01 80 39 01` at 0x34 and 0x3F. Its CRC32 (the G515's, `G515Profile.Crc32`) is `506DC513`, the one its entry lists; the factory profile's isn't (`66B658C7` for `3BD406DE`), as on the other 0x8101 keyboards. From 0x1E the layout is the G515's: four 11-byte records, the lighting twice, then the dimmed copies at half the colour (`FF 72 03`, then `80 39 01`), and the record choice at 0x4A (0, the second of each pair, which G HUB wrote here). The header differs (bytes 0–5, no idle times on this wired keyboard, and the name), and so do the 10 bytes past the G515's 99: the analog settings, which a save keeps as read (below, "Analog settings").

## Analog settings

From [reports/g515rapidtkl-c363-20261219-0930.txt](reports/g515rapidtkl-c363-20261219-0930.txt) (@jmapagchema, #48; G-Lite 0.1.21-beta, the first report to read every file, G HUB not running and, per its owner, not starting on that PC). Nothing here has been written or tried yet.

- The user directory (CRC32 `5632ADA4`, 5 entries, then `FF`): entries 01 to 03, profiles of 0x6D bytes in files 08, 09 and 0A; entry 04, `1B08 40 BE` (190 bytes) in file 0B; entry 06, `1B08 00 CE` (206 bytes, byte 3 `00` where every other entry has `40`, meaning unknown) in file 0F. The factory directory (`1BC0C0DB`, 4 entries): profiles 01 to 03 in files 01 to 03, and `1B08 40 BE` in file 04, byte for byte file 0B (CRC32 `89C47AA0`).
- State `03 00 01`: P1 (entry 01, file 08) runs.
- The factory profiles start with their number (`01 01`, `02 01`, `03 01`); G HUB's P1 with `00 01` and its name. P2 (file 09) is the factory's 0x0102 byte for byte; P3 (file 0A) the factory's 0x0103 but for byte 0x5F.
- Bytes 0x5B to 0x60 (an earlier note here said 0x5C: it's 0x5B, in both reports), matching the guide's three factory profiles (1.0 mm with Rapid Trigger, 1.0 mm without, 1.5 mm with):

| Profile | 0x5B | 0x5C | 0x5D–0x5E | 0x5F–0x60 |
|---|---|---|---|---|
| factory 1 | `0A` | `01` | `FF FF` | `01 04` |
| factory 2 | `0A` | `00` | `FF FF` | `FF FF` |
| factory 3 | `0F` | `01` | `FF FF` | `01 04` |
| P1 (G HUB) | `14` | `00` | `00 06` | `FF FF` |
| P2 | `0A` | `00` | `FF FF` | `FF FF` |
| P3 | `0F` | `01` | `FF FF` | `00 04` |

  So 0x5B is the actuation point in 0.1 mm (1.0, 1.5, 2.0; the guide's levels are 0.1, 0.5, 0.8, 1.0, 1.3, 1.5, 1.8, 2.0, 2.3, 2.5), 0x5C Rapid Trigger on, 0x5F–0x60 the entry of its 0x1B08 file (`01 04` the factory directory's entry 04, `00 04` the user one's, a guess from the storage bit the other addresses use), and 0x5D–0x5E the entry of a second 0x1B08 file, `00 06`, only on P1.
- The 0x1B08 files: a count (big endian), then `<key> <value>` pairs, the keys in the analog matrix's ids (not the lighting's; RigDeck's notes say the same of the PRO X TKL RAPID). File 0B (and the factory's 04): 94 keys, 0x00 to 0x56 and 0x64 to 0x6A, every value `04`: Rapid Trigger's distance per key, probably 0.4 mm. File 0F: 102 keys, 88 at `0D` and 14 (0x3B, 0x57 to 0x5C, 0x64, 0x67 to 0x6A, 0x6E, 0x6F) at `0F`: probably per-key actuation points (1.3 and 1.5 mm) that P1's 2.0 mm at 0x5B gives way to; that G HUB wrote it isn't known.
- The Customizable Analog Profile (FN+F5) isn't in either directory.
- A second G515 RAPID TKL, in [mevdschee/logirgb#2](https://github.com/mevdschee/logirgb/issues/2) (MIT; a user's `logirgb dump-profile`, 2026-11-08 to 11-18, read-only, then a save tried): every factory file byte for byte ours, and 0x8101 fn 0 `01 02 00 80 05 80 7F 7F 07 14 FF FF FF 20 03 07`, RigDeck's PRO X TKL RAPID's exactly. Its user directory lists the same five kinds of entry with other numbers and files: the per-key actuation file is entry 05 in file 0D (byte 3 `00` again, where the others have `40`), and that keyboard's P1 has `00 05` at 0x5D: so 0x5D–0x5E is the entry's number, not a file, and a save must look it up in the directory. Its P1 is G HUB's too, with `14` (2.0 mm) at 0x5B and Rapid Trigger off, as ours, but its file has every key at 1.5 mm (ours 1.3 mm): G HUB seems to leave 0x5B at 2.0 mm and keep the real values in the file. P3 names `00 04` at 0x5F (the user directory's entry 04, file 0B) where the factory's P3 names `01 04` (the factory directory's entry 04, file 04), the high byte the storage, as in G-Lite's profile pick. The state read `03 00 03` (P3 running), and logirgb's save, the same as G-Lite's (that profile's light records, its CRC32 and the directory's), wrote P3 (file 0A) red, kept after unplugging, every analog byte from 0x4B and every other file unchanged: a lighting save on a second real one, on P3. F1 and F4 lit white for a few seconds at power-on before the profile's red (the firmware's, per logirgb's author).
- RigDeck's notes on the PRO X TKL RAPID, the same features and storage ([research/keyboards.md](research/keyboards.md), "RigDeck's analog details"), confirm the files' format (count, then `<key id> <value>` in 0.1 mm), name the 102-key file the actuation points and the key ids (0x00 to 0x56, the switch matrix: 0x3B, the one key of the 87 at 1.5 mm in file 0F, is `\`), and give a live way in: 0x1B08 file 0 (actuation) and file 1 (Rapid Trigger) staged with 0x8101 fn 2 and fn 3 and set with fn 9, Rapid Trigger switched on with 0x1B08 fn 2 `01`, lost at a profile switch. Untried on a G515 RAPID.
- The key ids are the keyboard's 0x1B10 control list indexes (OpenLogi's G512 X 75 adapter, [research/keyboards.md](research/keyboards.md)): file 0F's 102 ids are exactly the 102 non-empty entries of this report's control list, so `GameMode.Controls` and `ControlUsage` name each one, ISO included. The 14 at 1.5 mm are all keys this ISO keyboard doesn't have (0x011E `\`, the media keys 0x00E4 to 0x00E7, the JIS keys 0x017C to 0x0180, and 0x0184 to 0x0187); every key it has is at 1.3 mm. File 0B's 94 leave out 0x57 to 0x5C, 0x6E and 0x6F.
- Eleven reports from 0.1.23-alpha.1 (2026-12-19 18:40 to 18:45, `reports/g515rapidtkl-c363-20261219-18*`), on FN+F5 with the actuation point set with FN+F6 to each of the guide's ten levels, and one in setup mode: every byte the same in all of them but the time and, in setup mode, 0x8040's brightness (`64` for `14`: the number keys lit). The state reads `03 00 FD` on FN+F5 (entry FD, listed nowhere), and every file reads as in the 09:30 report, on P1. So the profile's actuation point is kept where no report reads: not the listed files, nor 0x1B08 fn 1. Whether each value was saved (FN+F6 again) before its report isn't known.
- 0x1B08 on FN+F5: fn 0 `01 05 80 19` (`19` is 25: 2.5 mm, the top level, in 0.1 mm; `01` would be 0.1 mm, the lowest; `05` and `80` unknown), fn 1 all zeros (Rapid Trigger off?), fn 4 error 07.
- To find out: which keys the matrix ids are; whether 0x5B applies when 0x5D–0x5E names a file; where FN+F6 stores its value (perhaps a file the directory doesn't list: user files 0C to 0E sit between the listed ones, or NV settings no report reads); 0x1B08's capabilities (fn 0), Rapid Trigger (fn 1) and key priority (fn 4), which reports from 0.1.23-alpha.1 read (G HUB's names, [research/keyboards.md](research/keyboards.md)).

## The Analog view

Built 2026-12-20 from the facts above and in [research/keyboards.md](research/keyboards.md) ("RigDeck's analog details", "OpenLogi's G512 X 75 analog adapter") (`app/Analog.cs`, tried on a fake built from the 09:30 report: `FakeG915.RapidTklReport`, the self-test's `CheckRapidAnalog` and the `rapidanalog` trace). A view of the keyboard screen beside Settings, when the keyboard has 0x1B08 (`KeyboardKinds.AnalogSwitches`): one actuation point for every key, from 0.1 mm to 0x1B08 fn 0's byte 3 (2.5 mm), Rapid Trigger and its distance. Per-key values aren't offered yet. Simplified on 2026-12-21: no note, no Settings from choice, no hints, no question before saving over a per-key file.

- The values start from the running profile's (0x5B, or the most common value of the per-key file 0x5D names; 0x5C; the most common value of the file 0x5F names), read each time it loads, and are G-Lite's only while changed in the view (`AnalogSettings.Edited`); nothing is kept in settings.txt.
- Sent live (`Analog.SetLive`): 0x1B08 fn 2 `01` or `00`, then tag 0 (count BE16, then `<index> <0.1 mm>` for every non-empty index of the 0x1B10 control list, 102 here), then tag 1 (the same at the distance, or `00 00` with Rapid Trigger off), each through 0x8101 fn 2 `<length BE16>`, fn 3 16 bytes at a time, read back with fn 0xC, then fn 9 `1B 08 <tag> 02 00 <length BE16> <CRC32>`. Never fn 7. Sent once a change is final (a slider let go; keyboard steps at most every 250 ms), and, while they differ from the profile's, again on each connection and after a profile run from the screen (a lighting or analog save, a backup restored), since fn 9 drops them (RigDeck); only to the profile they came from, and not while fn 6 names entry FD (FN+F5), which the status says. A switch (FN+F2 to F4, or the footer's) drops them: the view shows the new profile's. Values past fn 0's top are sent at the top.
- Save (in the Analog view, the analog settings only; Save to P1… as for the lighting): into the profile that runs, through the lighting save's path (`ReadRunning`, a backup of the directory and the profile, `StoreRunning`: the profile, its entry's CRC32 and the directory's, fn 9), with 0x5B the actuation point, 0x5C Rapid Trigger, 0x5D `FF FF` when it names a per-key file (the file and its entry stay), and 0x5F `01 04` (the factory directory's entry 04, 0.4 mm on every key, as the factory profiles name) when Rapid Trigger is on and it names none; every other byte as read. A profile with a per-key file (P1 here) is saved without asking (backed up first). Refused on FN+F5. A distance the profile's file doesn't hold goes to a new file (next).
- The distance saved (built 2026-12-22, `Analog.Prepare`, not tried on a real one; sources in [research/keyboards.md](research/keyboards.md), "0x8101's storage"): in a new 0x1B08 file, as G HUB does, holding the factory file's 94 keys at the new distance, with the directory entry `<number> 1B 08 40 BE <CRC32> <file>` (the lowest free number) and the profile's 0x5F-0x60 `00 <number>`. A file number is a 128-byte sector, so its 190 bytes need two free ones in a row (`OnboardEntry.FreeFile`): 0D and 0E on #48's keyboard, whose 0B covers 0B and 0C and whose 0F covers 0F and 10. The file is written first, then the profile, then the directory, then fn 9. The entry takes the place of the one the profile named, unless another profile names that one too. Refused unless 0x8101 fn 0 gives 128-byte sectors up to 7F.
- Backups hold the distance file the profile names too. A restore writes it again, to free room, when the directory no longer lists it, and is refused when the backup (one from before 2026-12-22) doesn't hold it.
- Reported working on a real one by #48's reporter on 0.1.23-alpha.2 (2026-12-21, "It's working perfect!", with a screenshot of the view); which parts were tried (live, a save, Rapid Trigger, a power cycle) wasn't said.
- Still to find out: whether a key fires at the point set live and after a save, on P2 or P3 first (no per-key file); whether 0x5B applies once 0x5D is `FF FF`; whether the settings hold after a power cycle; whether running the profile again brings its stored values back.

## Profiles

G-Lite shows the profiles its directory lists as P1, P2… in the footer (in the directory's order, so P1 should be FN+F2's). The calls are the G915 X's (docs/G915X.md), untried on this keyboard:

- The running profile: 0x8101 fn 6 `00` answers `<mode> 00 <entry>`, read when the screen loads, when the keyboard sends an 0x8101 event, and when the window is activated (for a switch made while it was in the tray).
- Picking one: 0x8071 fn 5 `01 00 00` (the lighting back to the keyboard), fn 6 `0B`, fn 9 `81 01 01 00 <entry> 00 6D <CRC32>` with the CRC the entry lists, then fn 6 `00` must name the entry. G-Lite's lighting, when there is one, is set again over it (0x8071 fn 5 and fn 8, without host mode: below).
- To find out on a real one: whether FN+F2 to F4 send the event, and whether the state names the entry while G-Lite holds the lighting.

## Taking the lighting

[wentyss/signalrgb-logitech-g515-rapid-tkl](https://github.com/wentyss/signalrgb-logitech-g515-rapid-tkl) (MIT), a SignalRGB plugin tested on a G515 RAPID TKL (C363, interface 2), sends the start-up G HUB sent, captured. With this keyboard's feature indexes (0x06 is 0x8071, 0x07 0x8081, 0x0D 0x1B05):

- 0x8071 fn 8 `00 00 00`, fn 7 `00…`, fn 3 `00 00 20`, fn 5 `00 00 00` (the power mode, power settings, an NV setting and the control, read), then fn 5 `01 03 07`, fn 8 `01 01 00` (full power), fn 5 `01 03 05`; then fn 1 `00 01 00 00 00 02 …` (cluster 0 Static) and 0x1B05 fn 1 `00 00 00`.
- No 0x8101 call: G HUB doesn't put it in host mode. G-Lite takes it without host mode too, with its own control call (0x8071 fn 5 `01 03 04`, as on every keyboard, where G HUB sends `01 03 07` then `01 03 05`) and fn 8 `01 01 00` (`G915Lighting.Claim`), where it sends 0x8101 fn 6 `05` first on the other 0x8101 keyboards (`KeyboardPage.HostMode`), so the profile's actuation point and Rapid Trigger should stay in force. G-Lite 0.1.7-beta did put it in host mode and never back: unplugging it once, or picking a profile in the footer (fn 6 `0B`), ends that.
- Per-key colours as on the G515: 0x8081 fn 1 (four `id R G B`), fn 5 (three ranges), fn 3 (5-bit deltas from an id) and fn 7 to show the frame. Its 87 ids are the G515's (0x01–0x6F); it lights none of 0x96–0x9B. It answers 0x08, busy, to commits sent too fast; the plugin sends a frame at most every 50 ms.
- Its README: the keyboard can show its onboard lighting briefly before the plugin takes it, and Windows Dynamic Lighting turned on from G HUB froze the lighting after a while.

## Saving

Save (Save to P1 when the footer shows the profiles) writes into the profile the keyboard runs (`G515Profile.ReadRunning`, `BuildRapid`, `StoreRunning`; tried on a fake built from the report's bytes, not on a real one):

1. The state names the entry that runs; a keyboard that switched since the footer last showed it is refused, and so is one whose state names none while its directory lists several profiles.
2. The directory is read whole: its entries (5 + 10 bytes an entry) first, then with the FF that ends the G515's when the CRC32 doesn't check without it; one that doesn't check either way is refused, so a directory read short is never written back.
3. The entry must be a profile of 0x6D bytes in user storage, its file listed by no other entry, and the profile's CRC32 the entry's.
4. A backup of the directory and the profile (Backups restores one into the same profile).
5. The profile with only its light records and the record choice changed (`G515Profile.BuildProfile`, the G515's, keeping bytes 0–29 and from 0x4B as read), written to its file; then the directory with that entry's CRC32 and its own; then fn 9 runs it, and the keyboard shows the saved lighting.

The other files (the other profiles, the analog settings) are never written by a lighting save, nor anything from 0x0100 by any. mevdschee/logirgb (MIT) changes only the active profile's entry the same way on a G515 Rapid TKL ([G915X.md](G915X.md)). No factory restore: the factory files don't carry a plain CRC32.

A save that stops between the profile and the directory (the cable pulled) leaves a profile that doesn't match its entry: Save then refuses and says to restore the last backup, and Backups writes it back, accepted because its CRC32 is the one the directory still lists (`ReadRunning`'s `repairWith`).

Only the G515 RAPID TKL saves (a name with G515 and RAPID, and 0x8101): the PRO X TKL RAPID's profiles have the same length, but no report shows their layout. Its key picture isn't marked as a guess, since the plugin above maps its 87 keys to the G515's ids.

Its reporter confirmed on 0.1.8-beta that it works and that a save stays in the keyboard's memory (#27, 2026-12-05). A report from 0.1.8-beta would still show the whole directory and the other files.
