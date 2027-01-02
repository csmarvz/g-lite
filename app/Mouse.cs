using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

class MouseLight
{
    public byte Effect = 0x01;
    public int Color = 0xFFFFFF, Period = 5000, Bright = 100, Direction = 6;
    // Each LED's colour for MouseProtocol.EachLed, in the order of 0x8081's ids; null otherwise.
    public int[] Leds;

    public MouseLight Clone()
    {
        var copy = (MouseLight)MemberwiseClone();
        if (Leds != null) copy.Leds = (int[])Leds.Clone();
        return copy;
    }

    // The LEDs' colours after the others, space-separated, only when there are some, so older text stays the same.
    public string ToText()
    {
        return string.Join(",", Effect, Color.ToString("X6"), Period, Bright) + (Leds == null ? "" : "," + LedsText(Leds));
    }

    public static MouseLight FromText(string text)
    {
        var parts = text.Split(',');
        return new MouseLight
        {
            Effect = byte.Parse(parts[0]), Color = int.Parse(parts[1], NumberStyles.HexNumber),
            Period = int.Parse(parts[2]), Bright = int.Parse(parts[3]), Leds = parts.Length > 4 ? LedsFrom(parts[4]) : null
        };
    }

    public static string LedsText(int[] leds) { return string.Join(" ", leds.Select(color => color.ToString("X6"))); }

    public static int[] LedsFrom(string text)
    {
        var colors = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return colors.Length == 0 ? null : colors.Select(color => int.Parse(color, NumberStyles.HexNumber) & 0xFFFFFF).ToArray();
    }

    public bool Same(MouseLight other)
    {
        // A factory effect has no parameters G-Lite sets: it's the factory profile's records (MouseProtocol.FactoryRecords).
        if (other != null && Effect == other.Effect && MouseProtocol.IsFactoryEffect(Effect)) return true;
        // With a colour for each LED the single one and the period aren't used, and a stored effect doesn't give them back (EffectStore).
        if (other != null && Effect == MouseProtocol.EachLed && other.Effect == Effect && Leds != null && other.Leds != null)
            return Bright == other.Bright && Leds.SequenceEqual(other.Leds);
        return other != null && Effect == other.Effect && Color == other.Color && Period == other.Period && Bright == other.Bright
            && (Effect != 0x04 || Direction == other.Direction)
            && (Effect != MouseProtocol.EachLed
                || (Leds == null ? other.Leds == null : other.Leds != null && Leds.SequenceEqual(other.Leds)));
    }
}

class MouseSettings
{
    public int Dpi = 800, Rate, Stage = -1;
    // Each stage's DPI as the screen shows it, edits included, in the profile's order (Dpi is the picked stage's); null on a mouse
    // without stages, and in a preset saved before stages were kept. 0 is the stage as saved (what a save passes for one not edited).
    public int[] StageDpis;
    // Seconds idle before the mouse sleeps and turns off, as its profile holds them (MouseProtocol.DefaultTimeout for its own);
    // -1 leaves them. Not in presets.
    public int Sleep = -1, PowerOff = -1;
    // The stage a DPI shift button switches to while held (MouseProtocol.State.ShiftStage), or on the G300, G600 and G602 the DPI it
    // switches to, 0 off (State.ShiftDpi); -1 on a mouse without it.
    public int ShiftStage = -1, ShiftDpi = -1;
    // 0x2230 (MouseProtocol.State.AngleSnapping); null on a mouse without it. Not in presets.
    public bool? AngleSnapping;
    // Formats 6 to 8, in the profile only, not in presets: the lift-off height every stage has (1 low, 2 medium, 3 high), 0 when they
    // differ or it's not offered, which a save leaves; and bunny hopping in units of 10 ms, 0 off, -1 not offered.
    public int LiftOff, BunnyHop = -1;
    public MouseLight Light;
    // Whether the light was set on the screen, even to the one shown: a second zone can have another, which only a pick replaces. Not in
    // presets.
    public bool LightPicked;
    public byte[][] Buttons;
    // The G-Shift layer, as MouseProtocol.State.ShiftButtons; null on a mouse without one, and in a preset without a G-Shift button.
    // ShiftWheelAt: Bindings.WheelAt, for a save; -1 otherwise.
    public byte[][] ShiftButtons;
    public int ShiftWheelAt = -1;
    // The SUPERSTRIKE's left and right click, as MouseProtocol.State.AnalogButtons; null on other mice. Not in presets.
    public byte[][] AnalogButtons;
    // A preset's macros by button slot: their steps, so applying it binds the same macro wherever the mouse holds it now; null in
    // a preset without them (docs/macros-plan.md, "In presets").
    public Dictionary<int, byte[]> MacroSteps, ShiftMacroSteps;

    // The buttons, then their G-Shift layer when there's one, by one slot number: what a macro can be bound to.
    public byte[][] AllButtons { get { return Bindings.Both(Buttons, ShiftButtons); } }

    public void SetButton(int slot, byte[] binding)
    {
        if (slot < Buttons.Length) Buttons[slot] = binding; else ShiftButtons[slot - Buttons.Length] = binding;
    }

    public MouseSettings Clone()
    {
        return new MouseSettings
        {
            Dpi = Dpi, Rate = Rate, Stage = Stage, Sleep = Sleep, PowerOff = PowerOff, ShiftStage = ShiftStage, ShiftDpi = ShiftDpi,
            AngleSnapping = AngleSnapping, LiftOff = LiftOff, BunnyHop = BunnyHop,
            StageDpis = StageDpis == null ? null : (int[])StageDpis.Clone(),
            Light = Light == null ? null : Light.Clone(), LightPicked = LightPicked,
            Buttons = Bindings.Copy(Buttons), ShiftButtons = Bindings.Copy(ShiftButtons), ShiftWheelAt = ShiftWheelAt,
            AnalogButtons = Bindings.Copy(AnalogButtons)
        };
    }

    // A stage's DPI as shown: its edit, or as saved.
    public int StageDpi(int stage, int saved)
    {
        return StageDpis != null && stage >= 0 && stage < StageDpis.Length && StageDpis[stage] > 0 ? StageDpis[stage] : saved;
    }

    // Each LED's colours (MouseLight.Leds) after the buttons, then the stages' DPIs, the picked stage, the DPI shift stage and the
    // DPI shift's DPI; a field left empty when there's none, and left out at the end, so older text stays the same.
    // Then each macro button's slot and steps (macroSteps gives them, null for another binding), as <slot>:<steps> apart by
    // spaces. A new macro's slot holds the saved binding in the buttons (00000000 without one): an older G-Lite reads only the
    // buttons, and 00000000 would point it to sector 0.
    // Last, with a button set to G-Shift: its layer and that layer's macros, the same way (a new macro's slot unset).
    public string ToText() { return ToText(null, null); }

    public string ToText(Func<byte[], byte[]> macroSteps, byte[][] saved)
    {
        var light = Light ?? new MouseLight();
        var fields = new List<string> { string.Join(",", Dpi, light.Effect, light.Color.ToString("X6"), light.Period, light.Bright, Rate) };
        fields.Add(Buttons == null ? ""
            : string.Concat(Buttons.Select((binding, slot) => !Macros.IsNew(binding) ? Macros.Key(binding)
                : saved != null && slot < saved.Length && saved[slot] != null && saved[slot].Length == 4 ? Macros.Key(saved[slot])
                : "00000000")));
        fields.Add(light.Leds == null ? "" : MouseLight.LedsText(light.Leds));
        fields.Add(StageDpis == null ? "" : string.Join(" ", StageDpis));
        fields.Add(StageDpis == null ? "" : Stage.ToString());
        fields.Add(ShiftStage < 0 ? "" : ShiftStage.ToString());
        fields.Add(ShiftDpi < 0 ? "" : ShiftDpi.ToString());
        fields.Add(StepsText(Buttons, macroSteps));
        // As shown, so a layer never written matches its preset once saved, and without the slots G-Lite doesn't list.
        var layer = Bindings.HasGShift(Buttons) && ShiftButtons != null
            ? Bindings.ShownLayer(Buttons, ShiftButtons, ShiftWheelAt).Take(ShiftWheelAt >= 0 ? ShiftWheelAt + 2 : Buttons.Length).ToArray() : null;
        fields.Add(layer == null ? "" : string.Concat(layer.Select(binding => Macros.Key(Macros.IsNew(binding) ? Bindings.Unset : binding))));
        fields.Add(StepsText(layer, macroSteps));
        while (fields.Count > 1 && fields[fields.Count - 1] == "") fields.RemoveAt(fields.Count - 1);
        return string.Join(",", fields);
    }

    static string StepsText(byte[][] bindings, Func<byte[], byte[]> macroSteps)
    {
        if (bindings == null || macroSteps == null) return "";
        return string.Join(" ", Enumerable.Range(0, bindings.Length).Where(i => macroSteps(bindings[i]) != null)
            .Select(i => i + ":" + Macros.Key(macroSteps(bindings[i]))));
    }

    static byte[][] BindingsFrom(string[] parts, int field)
    {
        if (parts.Length <= field || parts[field].Length == 0 || parts[field].Length % 8 != 0) return null;
        return Enumerable.Range(0, parts[field].Length / 8)
            .Select(i => Enumerable.Range(0, 4).Select(byteIndex => Convert.ToByte(parts[field].Substring(i * 8 + byteIndex * 2, 2), 16)).ToArray())
            .ToArray();
    }

    static Dictionary<int, byte[]> StepsFrom(string[] parts, int field)
    {
        if (parts.Length <= field || parts[field].Length == 0) return null;
        return parts[field].Split(' ').Select(entry => entry.Split(':')).ToDictionary(entry => int.Parse(entry[0]), entry => Backups.Bytes(entry[1]));
    }

    public static MouseSettings FromText(string text)
    {
        var parts = text.Split(',');
        return new MouseSettings
        {
            Dpi = int.Parse(parts[0]),
            Light = new MouseLight
            {
                Effect = byte.Parse(parts[1]), Color = int.Parse(parts[2], NumberStyles.HexNumber),
                Period = int.Parse(parts[3]), Bright = int.Parse(parts[4]), Leds = parts.Length > 7 ? MouseLight.LedsFrom(parts[7]) : null
            },
            Rate = parts.Length > 5 ? int.Parse(parts[5]) : 0,
            Buttons = BindingsFrom(parts, 6), ShiftButtons = BindingsFrom(parts, 13),
            StageDpis = parts.Length > 8 && parts[8].Length > 0 ? parts[8].Split(' ').Select(int.Parse).ToArray() : null,
            Stage = parts.Length > 9 && parts[9].Length > 0 ? int.Parse(parts[9]) : -1,
            ShiftStage = parts.Length > 10 && parts[10].Length > 0 ? int.Parse(parts[10]) : -1,
            ShiftDpi = parts.Length > 11 && parts[11].Length > 0 ? int.Parse(parts[11]) : -1,
            MacroSteps = StepsFrom(parts, 12), ShiftMacroSteps = StepsFrom(parts, 14),
        };
    }
}

interface IMouse
{
    EffectInfo[] Effects { get; }
    // What the Bindings view offers: what the mouse's profile can hold.
    ButtonAction[] Actions { get; }
    bool HasFactory { get; }
    MouseProtocol.State Read(Hidpp hidpp);
    void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent);
    void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight light);
    // Gives back a light control SetLight kept (the original G502's 0x1300); nothing on the others.
    void ReleaseLight(Hidpp hidpp);
    void SetRate(Hidpp hidpp, int hz);
    void SetInvert(Hidpp hidpp, bool on);
    byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state);
    void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want);
    void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want);
    void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data);
    string Describe(byte[] profile);
    int DefaultStage(byte[] profile);
    // The bindings Unbind gives back (the factory profile's, or what the mouse's software makes a profile with); null when none.
    // sector: the profile they're for, the running one or another.
    byte[][] FactoryButtons(Hidpp hidpp, MouseProtocol.State state, int count, int sector);
    // Where new macros can go (sectors or pages), each taking a sector's size less its CRC, and their placing before a save: the
    // new macros in buttons (Macros.IsNew) written, each sector or page backed up first by backup, and pointers put in their place.
    List<int> FreeMacroSpace(Hidpp hidpp, MouseProtocol.State state, byte[] now);
    void PlaceMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup);
    // The sectors or pages the profile's macros use, under Macros.BackupKey, for its backup; empty on a mouse G-Lite saves no
    // macros to.
    Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, MouseProtocol.State state, byte[] profile);
    // A backup's profile to restore, with the macros the device no longer holds placed again (each sector or page backed up first by
    // backup) and pointed to; backupSector gives the backup's sectors or pages.
    byte[] WithMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] profile, Func<int, byte[]> backupSector,
        Action<Dictionary<string, byte[]>> backup);
    // Another profile's buttons, its G-Shift layer after them where State.ShiftButtons is one (sector: its sector or page), read without running it, and the macros they point to by Macros.Key;
    // null on a mouse whose other profiles aren't read, or one that doesn't check.
    byte[][] ProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, out Dictionary<string, byte[]> macros);
    // Writes another profile than the one running, read again: each button that changed from before to after, and still holds
    // before, takes after. Backed up first by backup (under its sector, with its macros' sectors); nothing written when no button
    // changes. The mouse keeps running its profile. Refused where not supported.
    void SaveProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, byte[][] before, byte[][] after,
        Action<Dictionary<string, byte[]>> backup);
}

// A mouse G-Lite keeps no macros on, and whose other profiles it doesn't write: the G5, G300, G600 and G602.
abstract class PlainMouse
{
    public byte[][] FactoryButtons(Hidpp hidpp, MouseProtocol.State state, int count, int sector) { return null; }
    public List<int> FreeMacroSpace(Hidpp hidpp, MouseProtocol.State state, byte[] now) { return new List<int>(); }
    public void PlaceMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        if (buttons.Any(Macros.IsNew)) throw new RefusedException("This mouse can't save macros");
    }
    public Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, MouseProtocol.State state, byte[] profile) { return new Dictionary<string, byte[]>(); }
    public byte[][] ProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, out Dictionary<string, byte[]> macros)
    {
        macros = null;
        return null;
    }
    public void SaveProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, byte[][] before, byte[][] after,
        Action<Dictionary<string, byte[]>> backup)
    {
        throw new RefusedException("This mouse's other profiles can't be written");
    }
    public byte[] WithMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] profile, Func<int, byte[]> backupSector,
        Action<Dictionary<string, byte[]>> backup)
    {
        return profile;
    }
}

class HidppMouse : IMouse
{
    // The last profile format and factory profile count read: formats 6 to 8 have their own layout.
    int format, factoryProfiles = -1;
    // The G604 lists an 0x8070 zone, but G HUB offers it no lighting: its one LED shows the battery, the DPI and the connection, which
    // an effect may hide. Not shown nor written, so its profiles keep their LED records.
    public bool NoLight;
    // The G502 X PLUS, which keeps Each LED's colours in a slot of its own (EffectStore).
    public bool HasEffectSlots;
    bool Wide { get { return MouseProtocol.State.WideFormat(format); } }

    public EffectInfo[] Effects { get { return MouseProtocol.Effects; } }
    public ButtonAction[] Actions { get { return Bindings.MouseActions; } }
    public bool HasFactory { get { return factoryProfiles != 0; } }
    public MouseProtocol.State Read(Hidpp hidpp)
    {
        var state = MouseProtocol.Read(hidpp);
        if (NoLight) { state.Zones.Clear(); state.Light = null; }
        format = state.Format;
        factoryProfiles = state.FactoryProfiles;
        if (HasEffectSlots && state.Format == 5 && state.Savable && state.SavesRgbLight && state.Leds.Length == EffectStore.Leds)
        {
            state.Light = state.Light ?? EffectStore.LightOf(hidpp, state.Profile);
            // Every upload known to have worked was over USB.
            state.SavesEachLed = state.Wired && EffectStore.Present(hidpp);
            state.SavesEachLedOnCable = !state.Wired;
        }
        return state;
    }

    // A format 7 mouse refuses a DPI that isn't one of its stages while it runs its profile (logi-cli, OpenGMice), and 6 and 8 are
    // taken to do the same: an edited stage goes on the mouse when saved, so only the stage is picked.
    public void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent)
    {
        if (sent != null && want.Dpi == sent.Dpi && want.Stage == sent.Stage) return;
        bool staged = state.Onboard && want.Stage >= 0 && want.Stage < state.Stages.Length;
        bool saved = staged && state.Stages[want.Stage] == want.Dpi;
        if (saved)
        {
            MouseProtocol.SetStage(hidpp, want.Stage);
            // A DPI set live on the stage it's already on stays when the stage is picked again (a mouse needn't apply a stage it runs):
            // the stage's DPI is sent too.
            if (!(Wide && state.Savable) && sent != null && sent.Stage == want.Stage && sent.Dpi != want.Dpi)
                MouseProtocol.SetDpi(hidpp, want.Dpi);
        }
        else if (Wide && state.Savable) { if (staged && (sent == null || sent.Stage != want.Stage)) MouseProtocol.SetStage(hidpp, want.Stage); }
        else
        {
            // A stage picked with an edited DPI: picked on the mouse first, so its DPI button goes on from there.
            if (staged && sent != null && sent.Stage != want.Stage) MouseProtocol.SetStage(hidpp, want.Stage);
            MouseProtocol.SetDpi(hidpp, want.Dpi);
        }
    }

    // Whether G-Lite holds 0x1300's software control: here rather than in the State each load replaces, which forgot it was held.
    // Only the page's work queue touches it.
    bool ledsHeld;

    public void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight light)
    {
        if (state.LedLogo < 0) { MouseProtocol.SetLight(hidpp, state, light); return; }
        if (!ledsHeld) { MouseProtocol.TakeLeds(hidpp); ledsHeld = true; }
        MouseProtocol.SetLogo(hidpp, state.LedLogo, light);
    }

    public void ReleaseLight(Hidpp hidpp)
    {
        if (!ledsHeld) return;
        MouseProtocol.ReleaseLeds(hidpp);
        ledsHeld = false;
    }
    public void SetRate(Hidpp hidpp, int hz) { MouseProtocol.SetRate(hidpp, hz); }
    public void SetInvert(Hidpp hidpp, bool on) { MouseProtocol.SetInvert(hidpp, on); }
    public byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state)
    {
        return MouseProtocol.ReadSector(hidpp, state.Sector, state.SectorSize);
    }
    // Formats 4 and 5 keep their 0x8070 LED records (format 1 has none): a zone count of 0 leaves them. Formats 4 and 5 on a 0x8071
    // mouse, and 6 to 8, get their light written (State.SavesRgbLight). Any light is written only when it changed: written again, one
    // read from the profile would lose what G-Lite doesn't read (Breathe's waveform byte, a second zone's own light) and the
    // power-save record would be replaced.
    byte[] Build(byte[] now, MouseSettings want, MouseProtocol.State state)
    {
        bool lightChanged = want.Light != null && !want.Light.Same(state.Light);
        if (Wide)
            return MouseProtocol.BuildWide(now, want, state.Wired, state.SavesRgbLight && lightChanged ? state.Clusters : null,
                state.SavesAnalogButtons, state.AllDpis.Length > 0 ? state.AllDpis.Max() : 0xFFFF);
        return MouseProtocol.Build(now, want, MouseProtocol.State.KnownFormat(format) ? ZonesToWrite(want, state) : 0,
            state.SavesRgbLight && lightChanged ? state.Clusters : null, format == 5, state.FactoryLight);
    }

    static int ZonesToWrite(MouseSettings want, MouseProtocol.State state)
    {
        return want.Light != null && (want.LightPicked || !want.Light.Same(state.Light)) ? state.Zones.Count : 0;
    }

    public void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want)
    {
        MouseProtocol.Setup(hidpp, state,
            MouseProtocol.Build(MouseProtocol.ReadSector(hidpp, state.Sector, state.SectorSize), want, ZonesToWrite(want, state)));
    }
    public void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want)
    {
        var built = Build(now, want, state);
        if (state.SavesEachLed && want.Light != null && want.Light.Effect == MouseProtocol.EachLed && !want.Light.Same(state.Light))
            StoreWithEachLed(hidpp, state, now, built, want.Light);
        else MouseProtocol.Store(hidpp, state, built);
        if (state.SavesAnalogButtons) MouseProtocol.SendProfileAnalogButtons(hidpp, MouseProtocol.AnalogButtonsOf(built));
    }

    // Uploaded while the mouse runs its own lights, as g502x-onboard-rgb requires; the colours set live come back if the mouse refuses
    // the upload or the profile. Not after a timeout or an unplug, which drop the connection.
    static void StoreWithEachLed(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] built, MouseLight light)
    {
        EffectStore.Saving = true;
        try
        {
            G915Lighting.Release(hidpp);
            EffectStore.Play(built, EffectStore.Keep(hidpp, state.Leds, light.Leds, now, MouseProtocol.OtherProfiles(hidpp, state)), light.Bright);
            MouseProtocol.Store(hidpp, state, built);
        }
        catch (Exception ex)
        {
            if (ex is HidppError || ex is RefusedException)
                try { MouseProtocol.SetLight(hidpp, state, light); }
                catch (Exception) { }
            throw;
        }
        finally { EffectStore.Saving = false; }
    }
    // Reloading the active profile (fn 3) leaves a G305's DPI as it was set live, so the restored default stage is set too. Live
    // changes the restored profile doesn't hold (a light, a DPI) stay too: leaving onboard mode and coming back drops them (fn 1
    // `02` then `01`, tried by PeriHub on a G502 HERO), done only when the mouse runs its onboard profiles.
    public void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data)
    {
        var restored = data ?? MouseProtocol.Factory(MouseProtocol.ReadSector(hidpp, MouseProtocol.FactorySector(state), state.SectorSize), now, state);
        MouseProtocol.Store(hidpp, state, restored);
        if (state.SavesAnalogButtons) MouseProtocol.SendProfileAnalogButtons(hidpp, MouseProtocol.AnalogButtonsOf(restored));
        if (state.Onboard)
        {
            byte profiles = hidpp.FeatureIndex(0x8100);
            bool refused = false;
            // `01` follows unless `02` was refused, even when `02` timed out and may have been taken: tried twice and not swallowed,
            // since a mouse left out of onboard mode would ignore its profiles.
            try { hidpp.Call(profiles, 1, 0x02); }
            catch (HidppError) { refused = true; }
            finally
            {
                if (!refused)
                    try { hidpp.Call(profiles, 1, 0x01); }
                    catch (HidppError) { hidpp.Call(profiles, 1, 0x01); }
            }
        }
        int stage = DefaultStage(restored);
        if (stage < (Wide ? MouseProtocol.WideStagesOf(restored) : MouseProtocol.StagesOf(restored)).Length)
            try { MouseProtocol.SetStage(hidpp, stage); }
            catch (HidppError) { }
    }
    public string Describe(byte[] profile) { return Wide ? MouseProtocol.DescribeWide(profile) : MouseProtocol.Describe(profile); }
    public int DefaultStage(byte[] profile) { return profile[Wide ? MouseProtocol.WideDefaultStageAt : MouseProtocol.DefaultStageAt]; }
    public byte[][] FactoryButtons(Hidpp hidpp, MouseProtocol.State state, int count, int sector)
    {
        return HasFactory ? MouseProtocol.FactoryButtons(hidpp, state, count, sector) : null;
    }
    public List<int> FreeMacroSpace(Hidpp hidpp, MouseProtocol.State state, byte[] now) { return MouseProtocol.FreeSectors(hidpp, state, now); }
    public void PlaceMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        MouseProtocol.PlaceMacros(hidpp, state, now, buttons, backup);
    }
    public Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, MouseProtocol.State state, byte[] profile)
    {
        return state.SavesMacros ? MouseProtocol.MacroBackup(hidpp, profile, state.SectorSize, Wide) : new Dictionary<string, byte[]>();
    }
    public byte[][] ProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, out Dictionary<string, byte[]> macros)
    {
        macros = null;
        if (!state.SavesMacros) return null;
        var profile = MouseProtocol.ReadSector(hidpp, sector, state.SectorSize);
        if (!MouseProtocol.Valid(profile)) return null;
        var buttons = MouseProtocol.ProfileButtons(profile, state, Wide);
        macros = Macros.Read(hidpp, buttons, state.SectorSize);
        return buttons;
    }
    public void SaveProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, byte[][] before, byte[][] after,
        Action<Dictionary<string, byte[]>> backup)
    {
        var profile = MouseProtocol.ReadSector(hidpp, sector, state.SectorSize);
        var buttons = MouseProtocol.ProfileButtons(profile, state, Wide);
        bool changed = false;
        for (int i = 0; i < buttons.Length && i < before.Length && i < after.Length; i++)
            if (!before[i].SequenceEqual(after[i]) && buttons[i].SequenceEqual(before[i])) { buttons[i] = after[i]; changed = true; }
        if (!changed) return;
        var data = MacroBackup(hidpp, state, profile);
        data[sector.ToString("X4")] = profile;
        backup(data);
        MouseProtocol.SaveProfileButtons(hidpp, state, sector, profile, buttons, Wide);
    }
    public byte[] WithMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] profile, Func<int, byte[]> backupSector,
        Action<Dictionary<string, byte[]>> backup)
    {
        if (!state.SavesMacros) return profile;
        return MouseProtocol.WithMacros(hidpp, profile, Wide, state.SectorSize, backupSector,
            kept => MouseProtocol.FreeSectors(hidpp, state, now, kept), backup);
    }
}
