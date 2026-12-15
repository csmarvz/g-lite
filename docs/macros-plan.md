# Macros: plan

**Work happens on the `macros` branch.** Steps 1 and 2 (`app/Macros.cs`, the self-test checks and traces, the G Pro Wireless report of 2026-12-11) are there, not on main, until step 3 makes writing macros safe to release (backups with the macros' sectors, presets without them, the Onboard macros view in place of Macro…).

Make macros, record them and save them to a button or a G key, in the device's onboard memory. Today a macro a device already holds shows as Macro (`Bindings.Describe`, `app/Buttons.cs`) and is kept byte for byte; none can be made or changed. Gathered 2026-12-10. The format facts are in [G815-G915.md](G815-G915.md) ("Macros"), [research/more-references.md](research/more-references.md) ("0x8100 macros") and [G9x.md](G9x.md); this file adds what people want, what other projects did, and the steps.

## How they work on the device

### 0x8100 devices (macro format 1): mice from the G502 HERO on, the G815, G915 and G915 TKL

fn 0 byte 2 is the macro format; every device seen answers 1. A button entry `00 <sector BE16> <offset BE16>` points to the macro (G815: `00 04 00 22`; libratbag reads `00 <sector> 00 <offset>`, the same below 256). From there the device runs steps until `FF`. A step's length comes from its first byte's top three bits: below 0x20 one byte, below 0x40 two, below 0x60 three, below 0x80 five.

| Byte | Step | Checked on |
|---|---|---|
| `00` | nothing for one step | |
| `01` | wait for release: the rest runs when the button is let go | G502 HERO (PeriHub) |
| `02` | start again from the top while held; ends on release, steps after it never run | G502 HERO (PeriHub) |
| `03` | start again forever; pressing again restarts it, other buttons and macros don't stop it, only a profile change does | G502 HERO (PeriHub) |
| `20 <signed>` | wheel notches, positive up | G502 HERO |
| `21 <signed>` | horizontal wheel | not seen |
| `40 <ms BE16>` | delay | G815, G502 HERO |
| `41`/`42 <bits BE16>` | mouse buttons down/up, bit 0 left to bit 4 forward | G502 HERO |
| `43`/`44 <modifiers> <usage>` | key down/up; a modifiers-only press stays held until released | G815, G502 HERO |
| `45`/`46 <usage BE16>` | consumer (media) key down/up | G502 HERO |
| `60 <memory 00> <sector> <offset BE16>` | go on elsewhere, in another sector too | G815, G502 HERO |
| `61 <BE16> <BE16>` | move the pointer (which is X unsure) | not seen |
| `FF` | end | |

PeriHub (MIT, `crates/perihub-core/src/hidpp/macros.rs`, read 2026-12-10) checked these on a real G502 HERO by pressing the buttons and recording what the mouse sent. It also found: two macros can run at once; the mouse's keyboard report takes usages up to 0xA4 and consumer usages up to 0x028C (its report descriptor). libratbag's 3-byte jump is wrong for these devices: the G815 and the G502 HERO both use 5 bytes.

**Where macros live.** Sectors that neither the directory nor a profile uses, 256 bytes (255 on the G Pro Wireless, G502 X, G604), CRC-16 in the last two bytes like a profile; they aren't listed in the directory. G HUB put the G815's at sectors 4, 5 and 12, macros starting at even offsets; omm.py writes them without a CRC, PeriHub and G HUB with one. A sector is free only if no button of any profile (main and G-shift layers) points into it, following jumps. Unused sectors read all `FF`, or all `00` without a CRC.

**What G HUB writes.** On the G815: every key down and up with a 50 ms delay between each two steps, none after the last; text kept as typed, keys overlapping; a second copy of each macro for the G-shift layer, an empty one (`FF`) when it ran out of room. At 12 bytes a character, a long text took nine sectors. A Ctrl+C, a media key or a click alone it saved as plain bindings, not macros.

On the G Pro Wireless (2026-12-11, [gprowireless-4079-20261211-1604.txt](reports/gprowireless-4079-20261211-1604.txt)): a macro tapping A on the wheel click went to sector 6, the first free one, as `43 00 04`, `40 00 32`, `44 00 04`, `FF` at offset 0 and the same again at 0x0A for the G-shift layer (button entries `00 06 00 00` and `00 06 00 0A`), with a CRC. A macro G HUB can't store onboard (one named delay) it saved as Disabled (`90 00 00 00`) on that button, without a word. G-Lite read it as Macro: A.

### HID++ 1.0 mice (G9x, G500, G500s, G700)

A button entry below 0x80 is a macro's address `<page> <offset in words> 00`, in the same 512-byte flash pages as the profiles (pages 2 to 16). Other opcodes (cvuchener/g500 `doc/macro.md`, facts only): `20`/`21` key down/up, `22`/`23` modifiers, `24` wheel, `40`/`41` mouse button, `42` consumer, `43` delay, `44` jump, `45` jump if pressed, `60` move pointer, `61` jump if released with timeout, `80`–`FE` short delays, `01` wait for release, `02` repeat while held, `03` repeat, `FF` end. LGS names its macros in page 4's name area (11 names of 17 characters). Writing goes through `G9xRegisters.Store`, page by page, as profiles do. A second step: the 0x8100 devices are more numerous.

### Others

- 0x8101 keyboards (G515 RAPID, G915 X, PRO X TKL RAPID): nothing known; their directory lists other files, a macro file may be one. A report after G HUB saves a macro to one.
- The G600 and G300 (feature reports): no onboard macros known. The G510 and G19 have no onboard memory: their G keys work only with software, which G-Lite does in [g-shift.md](g-shift.md)'s plan, not here.

## What Logitech's apps offer

- **G HUB** (its [FAQ](https://support.logi.com/hc/en-us/articles/4461144061975-Logitech-G-HUB-FAQs)): four kinds, No Repeat (once per press), Repeat While Holding, Toggle (loops until pressed again) and Sequence (separate On press, While holding, On release). Recorded keystrokes, text, delays and system actions. In onboard memory mode only No Repeat macros of keys and text work: [Logitech](https://support.logi.com/hc/en-us/articles/22102343233943-Some-macros-do-not-work-when-in-Onboard-Memory-mode) lists Repeat While Holding, Toggle, Sequence and text with emoji as not working there. Elsewhere G HUB plays macros itself, which needs it running, at the game's privilege level, and some anti-cheat blocks it ([Logitech](https://support.logi.com/hc/en-us/articles/5299965548055-My-G-HUB-macros-do-not-work-in-some-games)).
- **LGS** ([Logitech](https://support.logi.com/hc/en-us/articles/360023177534)): repeat options None, While pressed and Toggle, and "Record delays between events", all unavailable in onboard memory mode; delays between mouse events added by hand.

So the firmware runs while-held repeats and press/release sequences (`02`, `01`, checked by PeriHub), but neither Logitech app saves them onboard. That's the gap G-Lite can fill without running anything on the PC.

## What people want, and dislike about G HUB

From support articles, forums and Steam threads (no Reddit thread came up in searches; these are anecdotes, not counts):

- **Macros that work without the app running.** The point of onboard memory, and of G-Lite. G HUB's onboard macros are the simplest kind only, so most people keep G HUB running for theirs.
- **Repeat while held and toggle onboard** (auto-click, hold-to-spam). Missing onboard from both Logitech apps. Toggle isn't in the firmware: `03` only stops on a profile change.
- **Holding a key.** "Macros act as if you are just tapping the key when I want to hold it" (Tom's Guide forum): a Sequence (key down, wait for release, key up) does this onboard.
- **Macros saved onboard that disappear or don't save** (Tom's Hardware, Steam, G502 HERO). G HUB gives no feedback; G-Lite reads back after each write.
- **Text and emoji**: G HUB's onboard text breaks with emoji, and stores text as recorded keys with 50 ms between each, so long texts eat the memory. Typing text also depends on the keyboard layout (a Swiss Y was saved as the US Z).
- **The editor**: unclear recording, few explanations (Adobe forum). Delays editable only after recording.
- **Bans and anti-cheat**: software macros (G HUB's engine and Lua scripts) get blocked or flagged in some games; an onboard macro is the device typing, so Windows doesn't mark its input as injected. G-Lite says nothing about whether a game allows macros.

## Open-source projects

| Project | Licence | Macros |
|---|---|---|
| [hex-dump/perihub](https://github.com/hex-dump/perihub) | MIT | Reads and writes 0x8100 macros, checked on a real G502 HERO: Once, Sequence, While held (Forever read only). A packer that places macros in free sectors, continuing with jumps, a macro starting only where its first step and a jump fit; the same macro on two buttons written once; macro sectors written before the profile that points to them, never over sectors in use, so a save stopped halfway leaves every profile pointing to intact macros; restore writes macros first, profiles, then the directory. Also software macros (`softmacro/`). The model to follow; MIT, so its code can be read and reused with credit. |
| [lexr1/omm.py](https://github.com/lexr1/omm.py) | GPL-3.0, facts only | Reads and writes 0x8100 macros on a G502 HERO, sectors without CRC; two macro sectors per profile by default. |
| [libratbag](https://github.com/libratbag/libratbag) | MIT | Parses 00, 40, 43, 44, 60, FF; writes none (Piper has no macro editor for HID++ 2.0). Its jump length is wrong (3, not 5). |
| [ctnkyaumt/Rodent](https://github.com/ctnkyaumt/Rodent) | GPL-2.0, facts only | Stores macros on a G402 (libratbag's format). A repeating macro can't be stopped there (nor in G HUB). |
| [cvuchener/hidpp](https://github.com/cvuchener/hidpp), [cvuchener/g500](https://github.com/cvuchener/g500) | GPL-3.0, facts only | HID++ 1.0 macros: opcodes, a parser, writing on the G500 family. |
| [Sunya0804/logitech_omm](https://github.com/Sunya0804/logitech_omm) | other, facts only | Consumer down/up 45/46; reads the jump as 3 bytes (untested). |
| [A-Bomb/ghubMacroEditor](https://github.com/A-Bomb/ghubMacroEditor) | not checked | Edits G HUB's own database, not the device. |
| [TimWJT/mouse-settings](https://github.com/TimWJT/mouse-settings) | MIT | G502 HERO. An onboard codec (`src-tauri/src/macros.rs`) with its own layout: one macro per sector, a header (`MSM1`, mode, name) and steps from 0x30, the button entry `00 <sector> 00 30`, CRC-16. Steps 40, 41/42, 43/44, 02, 03, FF. It reads `03` as repeating until pressed again, which PeriHub's test contradicts. Rated low confidence by its author, unchecked against G HUB; saving macros to the mouse not done yet (read 2026-12-11). |
| [theo-antonescu/logi-ghub-linux](https://github.com/theo-antonescu/logi-ghub-linux) | GPL-2.0, facts only | G502 X LIGHTSPEED: onboard macros marked experimental, in spare sectors, one sector each (about 80 key events), played once; libratbag's format, unconfirmed there. Backs up all memory and reads each sector back. Repeats only on the PC (0x8110). The G915 X has no 0x8100. |
| [Zarshua/g502ctl](https://github.com/Zarshua/g502ctl) | MIT | G502 HERO: a binding can point to a macro already there (`macro:S:O`, `00 ss 00 oo`); `docs/PROTOCOL.md` lists sectors 6 to 15 as free, for macros. Makes none. |
| [libratbag #1898](https://github.com/libratbag/libratbag/issues/1898) | | On a G502 HERO, libratbag's "disabled" writes `00 01 00 1c`, a macro pointer. Its output shows a G HUB macro holding Alt across a Tab (`↓LEFTALT ↕TAB ↑LEFTALT`), read from the mouse. |
| [NicolasDCX/G502HeroConfig](https://github.com/NicolasDCX/G502HeroConfig), [alhafoudh/g-onboard](https://github.com/alhafoudh/g-onboard), [marco-vrinssen/logitech-onboard-memory](https://github.com/marco-vrinssen/logitech-onboard-memory) | MIT | No macros. G502HeroConfig keeps them byte for byte, as G-Lite does; g-onboard's `neutralize` overwrites every binding, macro pointers too; logitech-onboard-memory (format 7, PRO X 2 DEX) lists no macro encoding. |
| [csutcliff/gkeys-rs](https://github.com/csutcliff/gkeys-rs), [OpenLogi #2680](https://github.com/AprilNEA/OpenLogi/pull/2680) | GPL-3.0; not checked | G815 G keys on the PC only. OpenLogi notes that in onboard mode G1 to G5 send F1 to F5 and M1 to M3 and MR send nothing. |

Software macro engines (Lua scripts for G HUB, GnoHub, the G600 and G13 drivers in [research/github-search.md](research/github-search.md)) need the buttons diverted to the PC, which G-Lite doesn't do.

## G-Lite's design

Revised 2026-12-11 after a mock ([G-Lite macros mock](https://claude.ai/artifact/CJetaTyLez77jkGTzrCyUm), a private canvas: the Onboard macros view and the Bindings popup). A shared library of macros was weighed first and dropped: every device would have needed a check of which macros it can take (room, steps it may not run, key limits, HID++ 1.0's other step codes), an edit would have had to reach every device using the macro, and a device's macros would have been matched to the library by their bytes. Macros are per device instead: each device has its own list, kept by G-Lite, and only its screen sees it. The cost: a macro wanted on two devices is made twice (a Copy from another device can come if asked for).

- **Where.** An Onboard macros button next to Report and Backups, on the screens of devices that take macros (the 0x8100 mice of formats 1 to 5 now, 6 to 8 as experimental, the G815 and G915 later; not the G600, G300, G510, G19, nor the 0x8101 keyboards until step 7), opens the device's macros in its screen, under the heading ONBOARD MACROS. "Onboard", as in "Onboard profile", says the device itself holds and runs them, not G-Lite: G HUB's macros mostly need G HUB running.
- **The list.** The device's macros, each with its name and type only (not where it's used); a search box by name (placeholder Search) and New, without the word macro, which the heading ONBOARD MACROS already says; the bytes free on the device below.
- **Kept in `settings.txt`, per device.** One list per model: two of the same mouse, or one seen on its cable and through its receiver, share it. Every macro of the list, with its name, type and steps, whether a button uses it or not. The device itself holds only the macros its buttons point to (it has no list of its own): one no button uses leaves its memory at the next save, its sectors free again, and stays in G-Lite's list, ready to be picked again. Only Delete removes a macro from the list. A macro found on the device that the list doesn't have (G HUB's, say) is added to it when the screen reads it, named by what it presses ("A, S, D") until renamed; one already there is matched by its steps.
- **The editor.** Name; Type; Use standard delays (50 ms, editable; on, the delay rows are hidden and one delay goes between every two steps); Show key down and up (off, a key's down, delay and up show as one Key row); Record (red) and + Key, + Text, + Delay, + Click, + Media key, only those the device takes; the steps, each removable; the size in bytes; Delete, Reset (the macro back as last saved, unsaved edits dropped) and Save to P1. Editing changes the macro on this device only, written by its save like any other change.
- **Types**, what the firmware can store: **Once** (G HUB's No repeat); **Sequence**, steps when pressed, then `01`, steps when released (G HUB's Sequence without its while-holding part, which `02` can't be followed by); **Repeat**, repeated while held (`02`, shown as Repeat, its steps under STEPS). No Toggle: the firmware has none (`03` repeats until the profile changes, and pressing again restarts it), and G-Lite would have to play it on the PC. A device that isn't known to run a type (the G815 and G915 for `01` and `02`, open question below) shows it as untried until a report settles it.
- **On a button.** The Bindings dropdown gets Macros…, which opens a popup titled after the button: a search box, the device's macros (name and type), New macro, Cancel and Use. The button then shows `Macro: <name>`, and the device's save writes it.
- **Record:** the keystrokes and clicks typed while the editor has the focus, with their delays unless standard delays are on. Our own window's key events: no diversion, no hook.
- **Text:** typed as taps, each character turned into a usage and modifiers through the current keyboard layout (`VkKeyScanEx`, then scan code to usage), so a Swiss Y stays Y. Characters the layout can't type (emoji) refused with a message, not dropped.
- **Room:** the Onboard macros view shows the bytes free, counted from the device's free sectors, as PeriHub does; a save that doesn't fit is refused, naming the macro.
- **Saving:** as built in step 2: a backup of every sector written; macro sectors first, with their CRC, then the profile, then read back each; never a sector any profile or macro uses, nor 0x0000 or 0x0100 and up; a changed macro goes to free sectors, the old ones free for the next save; the same macro on two buttons written once. G-shift layer entries keep pointing where they did.
- **Backups hold the macros too.** A backup taken before a save holds the profile and every sector its macros use (through jumps), not only the sectors the save writes. Restoring it writes those sectors back where they're still free; where one has been reused since, the macro is placed again in free sectors and the restored profile's buttons are pointed there. Without this, a restored profile could point to a sector another macro took. A backup from before this, which holds no macro sectors, restores its profile with each macro button given its factory binding (as Unbind does), and says so.
- **Not in presets.** A G-Lite preset leaves macro buttons out: its pointers name sectors that can be reused. Applying a preset leaves those buttons as they are.
- **Delays:** 50 ms by default between steps (G HUB's own; games miss faster ones); any value, 0 too, when edited.

## Steps

1. **Read every macro.** Parse macro format 1 into steps for display (the report already reads the sectors). Done in `app/Macros.cs` (2026-12-11): the Bindings view names each macro by what it presses; read right on the G Pro Wireless. The fake G Pro Wireless holds its macro (traces gproslots and gprohost); the self-test parses it, the G815's asd across a jump, PeriHub's steps and broken macros.
2. **Write, on a mouse.** The packer and the save order above, Once and Press and release only, keys and delays. Self-test checks of the bytes against the G815's `asd` (34 bytes) and PeriHub's examples. Tried on the G Pro Wireless here, then a G502 HERO through a reporter. Done (2026-12-11) and tried on the G Pro Wireless the same day: two saves on the wheel click, the first to sector 7, the second (17 keys, 202 bytes) to sector 8, each typed as recorded; sector 7, no longer used, was free again, and G HUB's macro in sector 6 stayed, which the G-shift wheel click still pointed to. Macro… in the binding dropdown records keys as taps (Once only; replaced by the Onboard macros view in step 3); Save to mouse finds the free sectors (`MouseProtocol.FreeSectors`: not 0000, not in the directory, not the running profile, and no macro any listed profile's two layers or the buttons being saved point to, through jumps), backs up those it writes with the profile, writes the macros there with their CRC and reads them back, then the profile with pointers (`MouseProtocol.PlaceMacros`). Formats 1 to 5 only (`State.SavesMacros`). No G-shift copy: that layer isn't touched. A macro too long for one sector is refused, not continued with a jump. Self-test: G HUB's tap of A, the fake G Pro Wireless's save to sector 7; trace gpromacro.
3. **The Onboard macros view, per device.** The Onboard macros button next to Report and Backups; the list (name and type, search, bytes free); the list in `settings.txt` per model, macros found on the device added to it; the editor with Once, Sequence and Repeat while held, keys and delays, standard delays, key down and up shown or merged, Record, Reset; the Bindings dropdown's Macro… (step 2) becomes Macros… and its popup of the device's macros; backups with the macros' sectors, and their restore; presets without macro buttons. The mouse first, the same view for the G815 and G915 in step 5.
   Started 2026-12-13 (`app/MacrosView.cs`, `MacroList` in `app/Macros.cs`): the list in `settings.txt` per model, macros found on the mouse added to it; the view with search, bytes free, the editor (types, standard delays, key down and up, Record with clicks on the steps, + Key and + Click (gone since: recording does both), + Delay, Back, Delete, Revert; Bind, a list of the buttons and the save); Macros in the Bindings dropdown opens the macros as a submenu (name and type; with no macros, the view opens), not the popup with a search box; edits repoint the buttons using the macro, unless another macro of the list has the same steps (a button can't tell them apart). Tried on the G Pro Wireless throughout (2026-12-13): editing, recording keys and clicks, Bind and its save. Left: backups with the macros' sectors and their restore, presets without macro buttons, a self-test check of the editor's bodies. The self-test passes and the traces are recorded again (2026-12-13).
4. **More steps:** text through the layout, mouse buttons, media keys, wheel. The wheel (2026-12-15): recorded from the wheel turned on the steps, and Ctrl, Shift or Alt held around a click or a notch while recording, shown as one row (Ctrl + Scroll down). + Key and + Click went (2026-12-15): recording modifiers around one key makes the same key step (Ctrl + C, Ctrl + Shift + S), and clicks and the wheel are recorded on the steps.
5. **The G815 and G915**: same format, G keys and the G-shift layer copy G HUB makes. The work (listed 2026-12-13; a G815 is at hand to try it):
   - **Saving on the keyboard.** The G keys are saved through `G915Lighting.WithButtons` in `KeyboardPage`; `MouseProtocol.FreeSectors` and `PlaceMacros` work from the mouse's state and need to take the keyboard's: 16 sectors of 256 bytes, the directory's M1 to M3, the factory sectors from 0x0100 never written, and the G-shift layer at 0x60, where G HUB put a second copy of each macro, counted as used. The same order as on a mouse: a backup, the macro sectors, the profile, each read back.
   - **The Onboard macros view on the keyboard screen.** `MacrosView` lives in `MousePage`: the keyboard needs the button next to Report and Backups, the list per model, Macros in the G keys' Bindings dropdown, Bind listing G1 to G5, and the profiles as M1 to M3.
   - **Unbind** gives the G keys their factory bindings through `G915Lighting.FactoryButtons`, which Restore the factory profile already uses.
   - **Traces** for the fake G815 (make, bind, save, unbind) and self-test checks of the bytes.
   - **Tried on the G815**, which G HUB no longer saves macros to: Repeat (`02`), Sequence (`01`), a click (`41`/`42`) and a key with a modifier, a short macro of each on G1. The G502 HERO plays all of them. The G915 TKL's entries 2 bytes apart need a report first.
6. **HID++ 1.0 mice**, through `G9xRegisters.Store`. Done (2026-12-15, `G9xMacros` in `app/G9x.cs`) and tried on a real G9: its page 7 held four macros LGS wrote (Ctrl with a key held until released; Ctrl and the wheel, repeated while held, with short delays `A1 80`), decoded with the opcodes above, which libratbag (MIT) and cvuchener's hidpp agree on. They show in the Onboard macros view as macro format 1's steps; a new one is turned back (`22`/`20` for a key with modifiers, `43` for every delay, `24` for the wheel) and written to the first page from 2 to 16 that no listed profile's button points to (through jumps) and that reads all FF or holds only macros nothing uses, backed up, before the profile; after a repeat, the ups of what is still held (LGS releases Ctrl there); its entry is `<page> <offset in words> 00`. Jumps aren't read or written. Unbind gives back the bindings LGS makes a profile with (the G9's and G9x's). Experimental on the G9x, G500, G500s, G700 and G700s.
7. **0x8101 keyboards**, after a report shows where they keep macros.

## Open questions

- Recording: AltGr comes as Ctrl+Alt; keys `Bindings.Usage` doesn't map (Pause, the menu key, F13 and up) should be refused with a message, not dropped; recorded clicks mustn't press the editor's own buttons.
- Limits the editor should show before Save refuses: a delay of at most 65,535 ms (2 bytes), one sector a macro until long ones jump, text at 12 bytes a character.
- The report: list each macro decoded next to its sectors.

- Whether the G815 and G915 take `01`, `02`, mouse buttons and consumer keys as the G502 HERO does.
- What the G915 TKL's macro entries 2 bytes apart point to.
- Whether a macro sector without a CRC (omm.py) runs on every device; G-Lite writes the CRC anyway.
- `61` pointer move and `21` horizontal wheel: unchecked anywhere.
- Formats 6 to 8 (SUPERLIGHT 2, DEX, SUPERSTRIKE): fn 0 reads macro format 1, 16 sectors of 255 bytes and byte 10 `04` on the SUPERLIGHT 2 (open-mouse-memory, Featherweight), the PRO X 2 (40A9, MPM 32.05, PeriHub #207's transcript, which reads no sector; its DEX transcript is simulated) and the SUPERSTRIKE ([superstrike.md](superstrike.md)); buttons at 0x30 and the G-shift layer at 0x70 (linux-superstrike). Not known yet: whether the firmware runs one (no dump or project shows a macro on these mice: linux-superstrike, open-mouse-memory, Featherweight, GhubLite, hrtz and logitech-onboard-memory have none, OpenGear refuses formats above 4, checked 2026-12-13), and whether sectors 6 to 15 are free (what OMM's "restricted" sector rule means). Offered as experimental since 2026-12-13 (`State.MacrosExperimental`), free sectors there only those that read empty or hold a macro, as a G305 X SUPERLIGHT's 0006 to 000F read empty (docs/reports/g305xsuperlight-40bb.txt): the first macro someone presses settles whether it plays.
