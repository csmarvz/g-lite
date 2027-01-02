# Checklist: mistakes made before

The bugs that came back most, from the fix and review commits and the changelog up to 2026-12-29. **Coding**: read the sections your change touches before you start, and again before calling it done. **Reviewing**: go through all of them, then "How to review" at the end. The commits are examples: `git show <commit>`.

The first three sections matter most: those bugs wrote wrong data to a device or lost the user's changes.

## 1. Saving to a device

- [ ] **Write only what the user changed.** Start from the bytes just read, and change a field only when its value differs from the one read. Not "write it again, it's the same": the encoding often isn't (rounding, clamping, a 0 read as 1, an Off record with other bytes). Check every field a save touches: untouched DPI stages, a separate Y DPI, the default stage, the rate, each lighting zone, idle times. (`d23e04d`, `b2e4bc3`, `362c8ed`, `7742100`, `a3d6679`)
- [ ] **What G-Lite can't read is kept, never replaced by a default.** An unknown effect shown as Static white, or colours never picked, must not be saved, sent at the next start or put in a preset. Use a value for "not known" (-1, null), not a plausible one. (`d23e04d`, `8cfadcc`, `3aa89ba`)
- [ ] **What the device does by itself isn't the user's choice.** The stage its DPI buttons went to isn't a new default stage, the level the room's light set isn't the slider's. (`ef72e11`, `a3d6679`, `274e554`)
- [ ] **Check that the device still runs the profile shown**, right before writing: its own button may have switched it, or G HUB taken it. Refuse, and keep the changes. (`09a2795`, `ac72f58`, `e8ea1b5`)
- [ ] **A write can stop halfway.** Order: backup, new data to a free place, then what points to it, read back. On a failure put the old bytes back, and make sure restoring the backup mends a half-written device, also when the profile no longer reads. Before saying they couldn't be put back, read them: a write refused at its first call changed nothing. (`f6af813`, `91d5a2f`, `9621420`, `ceebe3e`)
- [ ] **"Free" memory is proven free**: it reads empty or holds something known that nothing points to, in any profile or in the bindings about to be saved. Files that can grow have their real size checked. (`a7cc9b8`, `c9dad67`, `05400f4`)
- [ ] **Older backups still restore.** What a save removes from the device, or no longer names, may be missing from the backups of earlier versions: restore one of those after the new save.
- [ ] **A failure after a write that took** (a timeout on the last call) isn't reported as a failed save. (`8cfadcc`, `3b240e3`)
- [ ] **After a save, a restore or a switch, send again what the device drops**: live-only light, analog values, click settings. Some devices run the old copy until made to read the profile again. (`fb504c2`, `2cd71cb`, `e2179a1`)

## 2. Changes made while work is queued

A page's work runs later, on its queue, and its result comes later still. In between the user can edit, switch profile, pick a preset, restore, or close the screen.

- [ ] **Take a snapshot before queueing** (`startedAt = sequence`, a clone of the settings) and compare it in the work and in the callback. The work must not read fields the UI thread changes.
- [ ] **Every kind of edit counts.** Bindings, keys and drags don't all go through `sequence`: see `buttonEdits` in `MousePage`, `edits` and `keyEdits` in `KeyboardPage`. A new kind of edit needs to be in the comparison. (`41a832d`)
- [ ] **After a save, `dirty` is "changed since it began"**, not `false`. A value saved along with others needs the same as they get when it ends: the stored copy and the edited one, which a read landing meanwhile may have put back. Save is off while a save runs or another profile is read. (`41a832d`, `50530d8`)
- [ ] **A read of another profile replaces everything.** Never half its values and half the ones shown; a change made meanwhile is for the old profile, so it isn't sent to the new one. (`d23e04d`, `3aa89ba`)
- [ ] **When one kind of device keeps something outside the profile** (its live lighting), what a save, a restore or a load cancels may be the only copy: send it first.
- [ ] **Don't read a control's `Enabled` back** to set another: it's false while a restore has the whole screen off.
- [ ] **A device that gains saving has old remembered lighting**: what the old version never read (idle times) is a default in it, not a choice. Read it from the device before the first save.
- [ ] **A test that sets a value by hand before comparing** hides what the decoder gives: compare what was read.
- [ ] **A read landing during a drag** doesn't move the slider, and doesn't lose the drag's last value. (`3db0d16`, `86e2841`, `dbdf447`)
- [ ] **Try each pair**: edit, save, profile switch (on the screen and by the device's button), preset, Revert, restore, Screen effect; the second one started while the first runs. A restore goes through `RunRestore`, which turns the screen off meanwhile. (`d8e91c2`, `1dc20db`)

## 3. Failures, sleep and reconnecting

- [ ] **Pass a `failed` callback** to `RunOnDevice` when buttons were turned off or a flag set: it puts them back (`ShowFailed`). Flags like `busy` or `saving` are cleared on every way out. (`41a832d`, `917bd08`)
- [ ] **The next change after a failed call is sent.** `sent` says what the device holds, so forget it when that's no longer known. A loop or animation starts again too. (`dbdf447`, `ac4f248`)
- [ ] **Catch what can be thrown**: `HidppError` (the device refused), `TimeoutException` (asleep or away), `RefusedException` (G-Lite refused), `IOException` (unplugged). Catching only the first is the usual mistake.
- [ ] **A timeout or an unplug isn't turned into a `RefusedException`**: that keeps the connection, with the device in an unknown state (Each LED's upload).
- [ ] **One refused read loses only its own row**, not the whole screen or section. (`e6dcc59`, `f9abf48`, `f6af813`) In a report too: one that fails costs its own line, and shows its error code.
- [ ] **Several settings in one send**: each one taken is noted as sent, so a refusal in the middle neither hides those before it nor drops those after (`SettingsWrite`). (`744cf57`)
- [ ] **A quick replug can go unseen by the scan**, so the page stays but its listener has ended. A listener has an `Ended` flag and is started again in `SetFound`; a page that must send again has `ReopensWhenFound`. (`dbdf447`, `8a4cd75`, `a3d6679`)
- [ ] **In the tray a page has no window handle**, and `RunOnDevice` callbacks are dropped. What G-Lite keeps for a device is sent through `SendsAgain`, not by a `Load` in the constructor. (`dbdf447`)
- [ ] **Control taken is given back** on every way out: failure, screen hidden or closed, quit, Windows shutdown. At quit use `RunIfOpen`, so a sleeping device doesn't hold it up. (`de49d05`, `14d538d`, `dbfe9b8`)
- [ ] **"Never changed" and "not known, a write failed" are two values**: with one for both, what G-Lite took isn't given back after a failed write (the G710+'s G keys).
- [ ] **Whether a device is there is shown by a call it answers**, not by a feature index: that stays known from an earlier read, and a dongle may refuse calls while its headset is off, which reads as a headset with no settings (the G735).
- [ ] **No reload loop**: a load that opens the connection must not queue another one through `Opened`. (`f6af813`)
- [ ] **Polling and events**: doesn't keep a wireless device awake, isn't logged each time (`CallUnlogged`), and stops when the screen is hidden. (`1d8389b`, `a3d6679`)

## 4. Presets, Revert and Save

- [ ] **A new setting goes everywhere**: `Clone`, the comparison, the preset text (or a comment saying it's not in presets), `Matches`, `ApplyPreset`, `Revert` and `Unsaved`, with a preset picked and without. Revert with a preset picked is easy to forget. (`e0f62e6`)
- [ ] **Old presets and settings still load**, and still match what they set. (`7a2d7cb`, `a884278`)
- [ ] **A preset can come from another mouse, link or firmware**: leave out what this one doesn't offer (rate, stages, DPI shift). (`d23e04d`, `86e2841`)
- [ ] **Compare as the device reads it back** (rounded, dimmed), or the preset is sent at each start and always looks changed. A looser `Same` needs the preset text's comparison (`Matches`) looser too. (`a884278`, `ae3d140`)
- [ ] **The status line is true** for this device: live only, saved only (`SaveOnly`), and "Saved" isn't replaced at once by "Matches". (`55b442a`, `a3d6679`)

## 5. Protocol facts and device families

- [ ] **Check a byte offset against a real report**, not only the notes or another project's code. Say where the fact comes from. (`9e2313e`: a flag read one byte off)
- [ ] **What one model does, its family may not**: limit a save, a feature or a claim ("works", "saved") to the models it's known on, and mark the rest untested. A guess never shows in the UI as a fact. (`91d5a2f`, `2567edc`, `e6a8f96`)
- [ ] **A shared change is checked for every device that uses the code**: formats 1 to 8 and 10, the G9x family, the G300, G600 and G602, receiver, cable and Bluetooth, one zone and several.
- [ ] **A damaged or odd answer is refused**, not decoded: CRC, lengths, indexes, a count of 0, and a value outside the known ones (left as read).
- [ ] **A feature's index proven once isn't proven for good**: what settings.txt remembers doesn't allow a write next to a dangerous feature until this connection's lookup showed it. "Elsewhere" and "no such feature" both take it back, with what else was inferred from the same feature list. (`862bdd3`)
- [ ] **Several HID collections can share a usage page**: pick by usage too, not the first one. (`2d90e6c`)
- [ ] **Recognising a device** works on the real one: the demo and traces set `Models` by hand. While asleep it may have only its wireless id. (`de49d05`, `6e9657b`)
- [ ] **Before asking owners for a report, check what it reads on that device**: `PlainHidReport` reads every feature report, and one may hold an address or do something (the G321).

## 6. The window

- [ ] **At 150%, and moved between screens of different scale**: positions set after the page is built go through `Scaled`, fonts and heights are set again. (`c3f4440`, `9920866`, `29fe965`)
- [ ] **Resized**: maximized and restored, minimized, resized while the page was hidden. The footer stays, nothing overlaps or is cut. (`9920866`)
- [ ] **`Visible` reads false on a hidden page or in the tray**: keep the choice in a field or local, don't read it back from the control. (`0d44826`, `50530d8`)
- [ ] **A drag** ends when the capture is lost, only follows the left button, and a click that changes nothing sends nothing. New sliders send when let go. (`9920866`, `3db0d16`, `ceebe3e`)
- [ ] **Keyboard**: Tab order and focus, Esc, arrow keys, the wheel over a control that isn't focused. (`5d81896`, `29dc9d7`)
- [ ] **A key has one name on the screen**: the picture, the rows and the screen reader names all follow what it types (`GameModeKeys.Typed`). Try a Windows layout that isn't US.
- [ ] **A key pressed is matched by its place**, not by its virtual key: on QWERTZ and AZERTY, letters and punctuation are elsewhere (`GameModeKeys.Pressed`).
- [ ] **Hiding a focused control doesn't move the focus**: give it to what takes its place, or Tab is stuck.
- [ ] **Names for screen readers** on controls that show only a picture or an icon. (`9178ada`)
- [ ] **What's created is disposed**: timers, event handlers on long-lived objects, hooks, listeners, menus. A closed screen must leave memory (`SelfTest.ClosedScreen`), and timers stop while hidden or in the tray. (`dbdf447`)

## 7. Settings and threads

- [ ] **`settings.txt` is never written from defaults after a failed read**, and always through `Settings` (its lock, retries and safe write). (`061e8a6`, `1dc20db`)
- [ ] **The demo touches nothing real**: settings, backups, startup, devices.
- [ ] **Callbacks from other threads** check `IsHandleCreated`, then `BeginInvoke`; an exception on a worker thread is caught and logged.

## 8. Before calling it done

- [ ] **A test that fails without the fix**: a `SelfTest` check for bytes, a trace for what a screen sends. Lost edits go in the `edits` trace, failed calls in `lost`.
- [ ] **The fake behaves like the real device**: built from its report's bytes, refusing what it refuses. (`3b240e3`, `a7cc9b8`)
- [ ] **Read the trace diff line by line** after `--record`, and explain each change. A changed trace of another device is a bug until shown otherwise.
- [ ] **The same bug elsewhere**: search the other pages (mouse, keyboard, zones, Litra, headset, mic, G510) for the same pattern. (`dbdf447` changed seven of them)
- [ ] **Text that's now wrong**: comments naming the devices ("the G300 and G600"), `docs/code-map.md`, `docs/protocol.md`, the device's doc, README and site, TODO, CHANGELOG. Many reviews found some.
- [ ] **CLAUDE.md's conventions**: full names, no parameter or local named like a field, C# 5, no middle dot.

## How to review

1. Get the diff and read the whole methods around it, and their callers: the bug is often in what the diff doesn't show (another way out, another device).
2. For each save: list every byte it can write, and ask for each one "what if the user didn't touch it?"
3. For each queued call: ask "what if the user edits, switches or closes now?" and "what if it throws here?"
4. For each condition on a device: name one device it's true for and one it isn't, and follow both.
5. **Review the fixes too.** Fixes caused new bugs: the review of `d23e04d` found a regression in it, and the one of `41a832d` seven more cases.
6. For each finding: `file:line`, what the user does, what goes wrong, and whether it was reproduced, read in the code, or depends on something not known.

## Keeping it useful

When a fix or review finds a kind of mistake that isn't here, add a line with its commit. When it's here already, add the commit only if it's a clearer example. Keep the file short: a rule the self-test now catches by itself can go.
