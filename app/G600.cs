using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

// The G600 doesn't speak HID++. Its vendor collection has feature report F0, the active mode and DPI level, and F3 to F5, one
// 154-byte report per mode. Layout from libratbag's driver-logitech-g600.c and tulth/g600prog (both MIT), which agree; see
// docs/G600.md. Like the G300, nothing changes live: Save writes the active mode's whole report, as g600prog and orivej/g600 do,
// and reads it back. Untried on a real one.
class G600Mouse : IMouse
{
    public const byte ActiveReport = 0xF0, FirstModeReport = 0xF3;
    public const int ModeCount = 3, ReportLength = 154, ButtonCount = 20;
    // ShiftAt: the DPI shift's DPI / 50, 0 off. DefaultLevelAt counts from 1 (orivej/g600, and G HUB's reports in it).
    const int ColorAt = 1, EffectAt = 4, DurationAt = 5, FrequencyAt = 11, ShiftAt = 12, DefaultLevelAt = 13, DpisAt = 14, LevelCount = 4,
        ButtonsAt = 31, LayerAt = 94, ButtonLength = 3, DpiUnit = 50, MinDpi = 200, MaxDpi = 8200, MaxDuration = 15;
    static readonly int[] ShownRates = { 125, 250, 500, 1000 };

    public EffectInfo[] Effects { get { return MouseProtocol.Effects; } }
    public ButtonAction[] Actions { get { return Bindings.MouseActions.Where(action => Entry(action.Bytes) != null).ToArray(); } }
    public bool HasFactory { get { return false; } }

    public MouseProtocol.State Read(Hidpp hidpp)
    {
        return Decode(ReadReport(hidpp, ActiveMode(hidpp)));
    }

    static int ActiveMode(Hidpp hidpp)
    {
        int mode = hidpp.GetFeature(ActiveReport)[1] >> 4;
        if (mode >= ModeCount) throw new IOException("The G600 reported mode " + (mode + 1) + " of " + ModeCount);
        return mode;
    }

    static byte[] ReadReport(Hidpp hidpp, int mode)
    {
        var report = hidpp.GetFeature((byte)(FirstModeReport + mode));
        if (report.Length < ReportLength || report[0] != FirstModeReport + mode)
            throw new IOException("The G600 sent an unexpected report for mode " + (mode + 1));
        return report.Take(ReportLength).ToArray();
    }

    // The stage shown is the mode's default level, the one Save writes, as on the G300: F0's level in use isn't shown, so a save doesn't
    // move the default to wherever the DPI buttons left the mouse.
    public static MouseProtocol.State Decode(byte[] report)
    {
        // A level of 0 is off; the levels after it aren't used.
        var stages = Enumerable.Range(0, LevelCount).Select(i => report[DpisAt + i] * DpiUnit).TakeWhile(dpi => dpi > 0).ToArray();
        int stage = stages.Length == 0 ? -1 : Math.Min(DefaultLevelOf(report), stages.Length - 1);
        int rate = RateOf(report);
        var state = new MouseProtocol.State
        {
            // The report id names the mode, for the backups.
            SaveOnly = true, Onboard = true, Profile = report, Sector = report[0], SectorSize = ReportLength,
            Stages = stages, Stage = stage, Dpi = stage >= 0 ? stages[stage] : 0,
            Dpis = Enumerable.Range(MinDpi / DpiUnit, (MaxDpi - MinDpi) / DpiUnit + 1).Select(i => i * DpiUnit).Concat(stages)
                .Distinct().OrderBy(dpi => dpi).ToArray(),
            Rate = rate, Rates = ShownRates.Concat(new[] { rate }).Distinct().OrderBy(hz => hz).ToArray(),
            ButtonCount = ButtonCount,
            Buttons = Enumerable.Range(0, ButtonCount).Select(i => Binding(report, ButtonsAt + ButtonLength * i)).ToArray(),
            // All zeros would disable every button, the left one too: taken as never set.
            ShiftButtons = Enumerable.Range(0, ButtonCount).Select(i => report.Skip(LayerAt).Take(ButtonLength * ButtonCount).All(value => value == 0)
                ? Bindings.Unset : Binding(report, LayerAt + ButtonLength * i)).ToArray(),
            Light = Light(report),
            ShiftDpi = report[ShiftAt] * DpiUnit,
        };
        state.ShiftDpis = state.Dpis.Concat(new[] { state.ShiftDpi }).Where(dpi => dpi > 0).Distinct().OrderBy(dpi => dpi).ToArray();
        state.Zones[0] = new Dictionary<int, int>();
        return state;
    }

    static int DefaultLevelOf(byte[] report) { return Math.Max(0, report[DefaultLevelAt] - 1); }

    static int RateOf(byte[] report) { return 1000 / (report[FrequencyAt] + 1); }

    // Solid in black is how libratbag turns the light off.
    static MouseLight Light(byte[] report)
    {
        int color = report[ColorAt] << 16 | report[ColorAt + 1] << 8 | report[ColorAt + 2];
        // libratbag caps the duration at 15 s; MouseProtocol.Effects' periods run from 1 to 20 s.
        int period = Math.Min(20000, Math.Max(1000, report[DurationAt] * 1000));
        switch (report[EffectAt])
        {
            case 0: return color == 0 ? new MouseLight { Effect = 0x00, Color = 0 } : new MouseLight { Effect = 0x01, Color = color };
            case 1: return new MouseLight { Effect = 0x0A, Color = color, Period = period };
            case 2: return new MouseLight { Effect = 0x03, Color = color, Period = period };
            default: return null;
        }
    }

    // A G600 button is a mouse code, then a modifier and a key that count when the code is 0. Shown as the HID++ binding that does the
    // same, so the Bindings view names it; Entry turns it back.
    public static byte[] Binding(byte[] report, int at)
    {
        byte code = report[at], modifiers = report[at + 1], key = report[at + 2];
        if (code >= 0x01 && code <= 0x07) return new byte[] { 0x80, 0x01, 0x00, (byte)(1 << (code - 1)) };
        int special;
        if (Specials.TryGetValue(code, out special)) return new byte[] { 0x90, (byte)special, 0x00, 0x00 };
        if (code == 0x00) return modifiers == 0 && key == 0 ? new byte[] { 0x80, 0x00, 0x00, 0x00 } : Bindings.Key(modifiers, key);
        return new byte[] { 0xA6, code, modifiers, key };
    }

    // The G600 entry for a binding, or null when the G600 has nothing for it.
    public static byte[] Entry(byte[] binding)
    {
        if (binding == null || binding.Length < 4) return null;
        if (binding[0] == 0x80 && binding[1] == 0x00) return new byte[3];
        if (binding[0] == 0x80 && binding[1] == 0x01)
        {
            int mask = binding[2] << 8 | binding[3];
            for (int code = 1; code <= 7; code++) if (mask == 1 << (code - 1)) return new byte[] { (byte)code, 0, 0 };
            return null;
        }
        if (binding[0] == 0x80 && binding[1] == 0x02) return new byte[] { 0x00, binding[2], binding[3] };
        if (binding[0] == 0x90)
            foreach (var pair in Specials) if (pair.Value == binding[1]) return new byte[] { (byte)pair.Key, 0, 0 };
        if (binding[0] == 0xA6) return new byte[] { binding[1], binding[2], binding[3] };
        return null;
    }

    // DPI up, down, cycle; mode switch (the next mode, like Cycle profile); DPI shift, default DPI, G-Shift.
    static readonly Dictionary<int, int> Specials = new Dictionary<int, int>
    {
        { 0x11, 0x03 }, { 0x12, 0x04 }, { 0x13, 0x05 }, { 0x14, 0x0A }, { 0x15, 0x07 }, { 0x16, 0x06 }, { 0x17, 0x0B },
    };

    // The mode with what's wanted: the levels' DPIs, the picked one as the default, the rate, the light, the DPI shift, the 20
    // buttons and their G-Shift layer. A field the screen didn't change keeps its bytes as read (a level outside 200 to 8200, a rate off the four offered, a
    // duration past 15 s), and so does everything else: bytes 6-10 and 18-30, the G-Shift colour.
    public static byte[] Build(byte[] old, MouseSettings want)
    {
        var built = (byte[])old.Clone();
        var read = Decode(old);
        var stages = read.Stages;
        int stage = want.Stage >= 0 && want.Stage < stages.Length ? want.Stage : -1;
        for (int level = 0; level < stages.Length; level++)
        {
            int levelDpi = level == stage ? want.Dpi : want.StageDpi(level, stages[level]);
            if (levelDpi == stages[level]) continue;
            built[DpisAt + level] = DpiByte(levelDpi, "A DPI level");
        }
        // Decode clamps a default of 0 or past the levels in use, so it's written only when picked.
        if (stage >= 0 && stage != read.Stage) built[DefaultLevelAt] = (byte)(stage + 1);
        if (want.Rate > 0 && want.Rate != RateOf(old))
        {
            int code = 1000 / want.Rate - 1;
            if (code < 0 || code > 7 || 1000 / (code + 1) != want.Rate) throw new RefusedException("The G600 takes 125, 250, 500 or 1000 Hz");
            built[FrequencyAt] = (byte)code;
        }
        if (want.Light != null && !want.Light.Same(read.Light)) WriteLight(built, want.Light, read.Light);
        if (want.ShiftDpi >= 0 && want.ShiftDpi != old[ShiftAt] * DpiUnit)
            built[ShiftAt] = want.ShiftDpi == 0 ? (byte)0 : DpiByte(want.ShiftDpi, "The DPI Shift");
        if (want.Buttons != null) WriteButtons(built, want.Buttons, ButtonsAt);
        if (want.Buttons != null && want.ShiftButtons != null)
            WriteButtons(built, Bindings.CompleteLayer(want.Buttons, want.ShiftButtons), LayerAt);
        return built;
    }

    static void WriteButtons(byte[] built, byte[][] buttons, int buttonsAt)
    {
        for (int i = 0; i < Math.Min(ButtonCount, buttons.Length); i++)
        {
            int at = buttonsAt + ButtonLength * i;
            if (buttons[i].SequenceEqual(Bindings.Unset) || Binding(built, at).SequenceEqual(buttons[i])) continue;
            var entry = Entry(buttons[i]);
            if (entry == null) throw new RefusedException("G" + (i + 1) + ": the G600 can't do that");
            entry.CopyTo(built, at);
        }
    }

    static byte DpiByte(int dpi, string what)
    {
        if (dpi < MinDpi || dpi > MaxDpi || dpi % DpiUnit != 0)
            throw new RefusedException(what + " on the G600 takes 200 to 8200 DPI in steps of 50");
        return (byte)(dpi / DpiUnit);
    }

    // Off is solid black (libratbag); the duration in seconds, up to 15 (libratbag's cap), kept as read while the speed is (Light reads
    // 0 as 1 s).
    static void WriteLight(byte[] built, MouseLight light, MouseLight old)
    {
        int color = light.Effect == 0x00 ? 0 : light.Color & 0xFFFFFF;
        built[ColorAt] = (byte)(color >> 16);
        built[ColorAt + 1] = (byte)(color >> 8);
        built[ColorAt + 2] = (byte)color;
        built[EffectAt] = (byte)(light.Effect == 0x0A ? 1 : light.Effect == 0x03 ? 2 : 0);
        if ((light.Effect == 0x0A || light.Effect == 0x03) && (old == null || light.Period != old.Period))
            built[DurationAt] = (byte)Math.Max(1, Math.Min(MaxDuration, (int)Math.Round(light.Period / 1000.0)));
    }

    // One write of the whole report, then read back: orivej/g600 waits 400 ms after a mode's write ("300 not enough: leads to
    // intermixed profiles"), and the read is tried a few times in case the mouse is slower.
    static void Write(Hidpp hidpp, byte[] report)
    {
        if (report.Length != ReportLength || report[0] < FirstModeReport || report[0] >= FirstModeReport + ModeCount)
            throw new RefusedException("Not a G600 mode");
        hidpp.SetFeature(report);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Thread.Sleep(attempt == 0 ? 400 : 200);
            if (ReadReport(hidpp, report[0] - FirstModeReport).SequenceEqual(report)) return;
        }
        throw new IOException("The G600 reads back something else than what was saved");
    }

    public void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent) { }
    public void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight light) { }
    public void ReleaseLight(Hidpp hidpp) { }
    public void SetRate(Hidpp hidpp, int hz) { }
    public void SetInvert(Hidpp hidpp, bool on) { throw new NotSupportedException(); }
    public byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state) { return ReadReport(hidpp, state.Profile[0] - FirstModeReport); }
    public void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want) { throw new RefusedException("The G600 needs no setup"); }
    // The mouse's mode switch may have moved it to another mode since the screen read this one, and Save is for the one in use.
    public void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want)
    {
        int active = ActiveMode(hidpp);
        if (FirstModeReport + active != now[0])
            throw new RefusedException("The G600 is on mode " + (active + 1) + " now, not the one shown: nothing was saved");
        Write(hidpp, Build(now, want));
    }
    public void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data)
    {
        if (data == null) throw new RefusedException("The G600 has no factory profile to restore");
        Write(hidpp, data);
    }
    public string Describe(byte[] profile) { return "mode " + (profile[0] - FirstModeReport + 1); }
    public int DefaultStage(byte[] profile) { return DefaultLevelOf(profile); }
    // No onboard macros on this mouse.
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
