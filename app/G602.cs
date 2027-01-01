using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// The G602 speaks HID++ 2.0 but has no 0x8100: its one onboard profile is behind its own 0x8080: 42 bytes, sent as 45 in three chunks. It refuses
// a DPI or a report rate set live (error 05), so a change applies when the profile is saved, then read back and compared. Layout and
// calls: docs/research/g602.md.
class G602Mouse : PlainMouse, IMouse
{
    public const int ProfileLength = 45;
    const int ChunkLength = 15, RateAt = 1, DefaultStageAt = 2, ShiftAt = 3, StagesAt = 4, StageCount = 5, DpiUnit = 250, MaxUnits = 10,
        ButtonsAt = 12, ButtonLength = 3, SavedButtons = 10;
    // By rate code; the mouse runs at 500 Hz with a code it doesn't know.
    static readonly int[] RateByCode = { 0, 500, 250, 125 };
    // DPI down, up, cycle, shift and default, tried on a real one; battery level.
    static readonly Dictionary<int, int> Specials = new Dictionary<int, int>
    {
        { 0x11, 0x04 }, { 0x12, 0x03 }, { 0x13, 0x05 }, { 0x15, 0x07 }, { 0x16, 0x06 }, { 0x1A, 0x0C },
    };

    public EffectInfo[] Effects { get { return MouseProtocol.Effects; } }
    public ButtonAction[] Actions
    {
        get
        {
            var actions = Bindings.MouseActions.Where(action => G300Mouse.Entry(action.Bytes, Specials) != null).ToList();
            actions.Insert(actions.FindIndex(action => action.Name == "DPI Shift") + 1, new ButtonAction("Default DPI", "90060000"));
            return actions.ToArray();
        }
    }
    public bool HasFactory { get { return false; } }

    public MouseProtocol.State Read(Hidpp hidpp)
    {
        return Decode(ReadMemory(hidpp), LiveStage(hidpp));
    }

    // The stage the mouse runs, which its DPI buttons change. Read at every G button press, so kept out of the log.
    public static int LiveStage(Hidpp hidpp) { return hidpp.CallUnlogged(hidpp.FeatureIndex(0x8080), 5)[0]; }

    static byte[] ReadMemory(Hidpp hidpp)
    {
        byte feature = hidpp.FeatureIndex(0x8080);
        hidpp.Call(feature, 2, 0x80, 0x2A, 0x00);
        var profile = new byte[ProfileLength];
        for (int chunk = 0; chunk < ProfileLength / ChunkLength; chunk++)
        {
            var reply = hidpp.Call(feature, 3, (byte)(chunk + 1), 0, 0);
            if (reply[0] != chunk + 1) throw new IOException("The G602 sent another part of its profile than asked");
            Array.Copy(reply, 1, profile, chunk * ChunkLength, ChunkLength);
        }
        return profile;
    }

    public static MouseProtocol.State Decode(byte[] profile, int liveStage)
    {
        var stages = StagesOf(profile);
        int stage = liveStage < stages.Length ? liveStage : -1;
        return new MouseProtocol.State
        {
            // One profile: Sector only names it, for the backups.
            SaveOnly = true, Onboard = true, Profile = profile, Sector = 1, SectorSize = ProfileLength,
            ProfileOk = profile[0] == 1 && stages.Length > 0,
            Stages = stages, Stage = stage, Dpi = stage >= 0 ? stages[stage] : 0,
            Dpis = Enumerable.Range(1, MaxUnits).Select(i => i * DpiUnit).ToArray(),
            Rate = profile[RateAt] < RateByCode.Length ? RateByCode[profile[RateAt]] : 0,
            Rates = RateByCode.Where(hz => hz > 0).OrderBy(hz => hz).ToArray(),
            ShiftDpi = profile[ShiftAt] >= 1 && profile[ShiftAt] <= MaxUnits ? profile[ShiftAt] * DpiUnit : -1,
            ShiftDpis = Enumerable.Range(1, MaxUnits).Select(i => i * DpiUnit).ToArray(), ShiftAlwaysOn = true,
            // The left button first, which the profile leaves out, so the slots are the bits of G602Buttons.
            ButtonCount = SavedButtons + 1,
            Buttons = new[] { (byte[])Bindings.MouseActions[0].Bytes.Clone() }
                .Concat(Enumerable.Range(0, SavedButtons).Select(i => G300Mouse.Binding(profile, ButtonsAt + ButtonLength * i, Specials))).ToArray(),
        };
    }

    static int[] StagesOf(byte[] profile)
    {
        return profile.Skip(StagesAt).Take(StageCount).TakeWhile(units => units >= 1 && units <= MaxUnits).Select(units => units * DpiUnit).ToArray();
    }

    // The stages' DPI, the rate, the DPI shift and the buttons that changed; every other byte stays as read. A stage other than the one
    // the mouse runs was picked on the screen, so it's the default (where Default DPI goes) too: one the DPI buttons went to isn't.
    public static byte[] Build(byte[] old, MouseSettings want, int liveStage)
    {
        var built = (byte[])old.Clone();
        var stages = StagesOf(old);
        for (int stage = 0; stage < stages.Length; stage++)
        {
            int dpi = stage == want.Stage ? want.Dpi : want.StageDpi(stage, stages[stage]), units = dpi / DpiUnit;
            if (units < 1 || units > MaxUnits || units * DpiUnit != dpi)
                throw new RefusedException("The G602 takes 250 to 2500 DPI in steps of 250");
            built[StagesAt + stage] = (byte)units;
        }
        if (want.Stage != liveStage && want.Stage >= 0 && want.Stage < stages.Length) built[DefaultStageAt] = (byte)want.Stage;
        if (want.Rate > 0)
        {
            int code = Array.IndexOf(RateByCode, want.Rate);
            if (code < 0) throw new RefusedException("The G602 takes 125, 250 or 500 Hz");
            built[RateAt] = (byte)code;
        }
        if (want.ShiftDpi > 0)
        {
            if (want.ShiftDpi % DpiUnit != 0 || want.ShiftDpi / DpiUnit > MaxUnits)
                throw new RefusedException("The G602's DPI Shift takes 250 to 2500 DPI in steps of 250");
            built[ShiftAt] = (byte)(want.ShiftDpi / DpiUnit);
        }
        if (want.Buttons != null)
            for (int i = 1; i < Math.Min(SavedButtons + 1, want.Buttons.Length); i++)
            {
                int at = ButtonsAt + ButtonLength * (i - 1);
                if (G300Mouse.Binding(old, at, Specials).SequenceEqual(want.Buttons[i])) continue;
                var entry = G300Mouse.Entry(want.Buttons[i], Specials);
                if (entry == null) throw new RefusedException((i > 2 ? "G" + (i + 1) : i == 1 ? "Right button" : "Wheel click") + ": the G602 can't do that");
                entry.CopyTo(built, at);
            }
        return built;
    }

    static void Write(Hidpp hidpp, byte[] profile)
    {
        if (profile.Length != ProfileLength || profile[0] != 1 || StagesOf(profile).Length == 0) throw new RefusedException("Not a G602 profile");
        byte feature = hidpp.FeatureIndex(0x8080);
        hidpp.Call(feature, 2, 0x81, 0x2A, 0x00);
        for (int chunk = 0; chunk < ProfileLength / ChunkLength; chunk++)
            hidpp.Call(feature, 3, new[] { (byte)(chunk + 1) }.Concat(profile.Skip(chunk * ChunkLength).Take(ChunkLength)).ToArray());
        hidpp.Call(feature, 4, 0x82, 0x01, 0x00);
        // It refuses reads (error 05) while it stores a change: 0.4 to 0.7 s on a real one.
        for (int attempt = 0; ; attempt++)
        {
            Thread.Sleep(150);
            try
            {
                if (ReadMemory(hidpp).SequenceEqual(profile)) return;
                throw new IOException("The G602 reads back something else than what was saved");
            }
            catch (HidppError) { if (attempt == 19) throw; }
        }
    }

    public void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent) { }
    public void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight light) { }
    public void ReleaseLight(Hidpp hidpp) { }
    public void SetRate(Hidpp hidpp, int hz) { }
    public void SetInvert(Hidpp hidpp, bool on) { throw new NotSupportedException(); }
    public byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state) { return ReadMemory(hidpp); }
    public void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want) { throw new RefusedException("The G602 needs no setup"); }
    public void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want)
    {
        var built = Build(now, want, state.Stage);
        if (!built.SequenceEqual(now)) Write(hidpp, built);
        if (want.Stage >= 0) hidpp.Call(hidpp.FeatureIndex(0x8080), 6, (byte)want.Stage);
    }
    public void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data)
    {
        if (data == null) throw new RefusedException("The G602 has no factory profile to restore");
        Write(hidpp, data);
        // The mouse stays on the stage it was on, so the restored default is picked too, as HidppMouse.Restore does.
        if (DefaultStage(data) < StagesOf(data).Length) hidpp.Call(hidpp.FeatureIndex(0x8080), 6, (byte)DefaultStage(data));
    }
    public string Describe(byte[] profile) { return string.Join(", ", StagesOf(profile)) + " DPI"; }
    // Where Default DPI goes; turned on, the mouse starts on its third stage whatever this is.
    public int DefaultStage(byte[] profile) { return profile[DefaultStageAt]; }
}

// The G buttons as the receiver sends them, whatever they do: report 80 on its MI_01&COL06 (usage FF80:0080), a mask with G4 at bit 3
// to G11 at bit 10 (Marco-Christiani/logitech-g602-interposer and G-Clone, facts only; tried on a real one). The mouse announces a DPI
// stage no other way.
class G602Buttons : IDisposable
{
    readonly FileStream stream;
    volatile bool done;
    // Not listening: it couldn't open, or the receiver was unplugged.
    public volatile bool Ended;

    // devicePath: the mouse's HID++ collection, on the same receiver: \\?\HID#<ids>#<instance>&<collection>#<class>.
    public G602Buttons(string devicePath, Action<int> changed)
    {
        var instance = devicePath.Split('#')[2].ToUpperInvariant();
        var buttons = "&MI_01&COL06\\" + instance.Substring(0, instance.LastIndexOf('&') + 1);
        var id = Devices.PlainIds("C537").FirstOrDefault(candidate => candidate.Contains(buttons));
        if (id == null) { Ended = true; return; }
        var handle = Devices.Open(Devices.PathOf(id));
        if (handle.IsInvalid) { Ended = true; return; }
        stream = new FileStream(handle, FileAccess.ReadWrite, 1, true);
        Task.Run(() =>
        {
            var buffer = new byte[20];
            while (!done)
            {
                int read;
                try { read = stream.Read(buffer, 0, buffer.Length); }
                catch (Exception) { Ended = true; return; }
                if (read >= 3 && buffer[0] == 0x80) changed(buffer[1] | buffer[2] << 8);
            }
        });
    }

    public void Dispose()
    {
        done = true;
        if (stream != null) stream.Dispose();
    }
}
