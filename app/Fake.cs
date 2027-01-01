using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

// The fakes answer after a short pause so --demo feels like a device; the self-test sets it to 0 (on Windows a 5 ms sleep lasts about 15).
static class Latency
{
    public static int Ms = 5;
    public static void Pause() { if (Ms > 0) Thread.Sleep(Ms); }
}

// In-memory G515 that answers the HID++ calls the app makes, for running without the keyboard.
class FakeHidpp : Hidpp
{
    // The ids of 0x8071's effects for all the lights (cluster FF), from a G515's report (docs/reports/g515-40b4-20270101-2328.txt).
    public byte[] AllLights = { 0x0C, 0x13, 0x16, 0x17, 0x18, 0x19 };
    static readonly Dictionary<int, byte> Index = new Dictionary<int, byte>
    {
        { 0x8071, 9 }, { 0x8040, 14 }, { 0x8101, 15 }, { 0x8081, 16 }, { 0x4540, 17 }, { 0x1004, 18 }, { 0x1B10, 11 }, { 0x4523, 12 }
    };
    static readonly byte[] EffectIds = { 0x00, 0x01, 0x0A, 0x15, 0x16, 0x17 };
    public readonly Dictionary<int, int> Keys = new Dictionary<int, int>();
    readonly byte[] control = new byte[2];

    public void PowerCycle() { control[0] = control[1] = 0; }
    public int Frames, Battery = 82;
    public bool Charging;
    // fn 7 answers busy this many times before it shows a frame, like the G515 during Rain.
    public int BusyFrames;

    public static byte[] Hex(string hex)
    {
        return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
    }

    public Dictionary<int, byte[]> Flash = new Dictionary<int, byte[]>
    {
        { 0x0101, Hex("0101003c012cffffffffffffffffffffffffffffffffffffffffffffffff18ff008180aaff00006400000000000000000000000019ff008180aaff0000640000000000000000000000000300000000000000000010000104000200ffffffffffffffff") },
        { 0x0100, Hex("5e380925010181014063996dec0101ff") },
    };
    List<byte> buffer = new List<byte>();
    int brightness = 100, mode = 0x03;
    public byte[] Live = new byte[12];

    // Files whose write (fn 7) times out, as a save that stops halfway.
    public HashSet<int> RefusedWrites = new HashSet<int>();
    public FakeHidpp() : base(false) { }

    // The control list (0x1B10) of a real G515 TKL, and the Game mode bitmap 0x4523 fn 0 sets.
    public static readonly byte[] ControlList = Hex("014C00EF00F100F300F5014E0150004E010B014401460148014A01420153015600F600F000F200F4014D014F004C004D0143014501470149014B0158017E0116010C01380133013A012A0131015B0118010D013401270129012C015C0169011701320126013501360130015A011E011A012201250128012B012D015D015501190000010E013B01240123012E015F017C010F018B0161018D004F00EC0152011B0000016A01390137012F0160015E0115018C0180017F00340114015100EB000000000000015900000000000000000000000000000000000000000000000000000000018A01850000000000000000000000000000000000000000000000000000");
    public byte[] GameBitmap = new byte[16];

    // A full-size G915 X's (docs/reports/g915x-40b5.txt): 128 controls, the numpad, G keys and media keys among them.
    public static readonly byte[] G915XControlList = Hex("014C00EF00F100F300F5014E0150004E016D00F600F000F200F4014D014F004C004D016E010B014401460148014A0142015301560118016B0143014501470149014B0158017E0116011A016C010C01380133013A012A0131015B0117011B017801320126013501360130015A011E011901770179010D013401270129012C015C016901740176012201250128012B012D015D01550175016F010E013B01240123012E015F017C01510172016A01390137012F0160015E011501710173010F018B0161018D004F00EC00EB017B018C0180017F003401140152017A0170018F01910193019501970159018400E500E70190019201940196018A018600E400E60187");

    public static void Controls(int fn, byte[] parameters, byte[] reply) { Controls(ControlList, fn, parameters, reply); }

    // 0x8101's fn 7: a file covers a 128-byte sector and the next ones when longer, and any other file it runs into is lost.
    public static void WriteFile(Dictionary<int, byte[]> files, int address, byte[] data)
    {
        Func<int, int> sectors = length => Math.Max(1, (length + 0x7F) / 0x80);
        int end = address + sectors(data.Length);
        foreach (int other in files.Keys.Where(key => key < 0x0100 && key != address && key < end && address < key + sectors(files[key].Length)).ToList())
            files.Remove(other);
        files[address] = data;
    }

    // A G515 whose user files G HUB wrote with two key bindings (docs/G515.md): F2 types A, F6 Win + R. The directory lists the
    // profile (the factory one) and the bindings, file 0x0009, each with its CRC32.
    public static FakeHidpp WithKeyBindings()
    {
        var keyboard = new FakeHidpp();
        var profile = (byte[])keyboard.Flash[0x0101].Clone();
        // Bytes 93-94: the bindings' entry number.
        profile[93] = 0x00;
        profile[94] = 0x02;
        var bindings = Hex("0002" + "0101008000000080020004" + "0301008000000880020015");
        var directory = Hex("00000000" + "02" + "0181014063" + "00000000" + "08" + "021B0540" + bindings.Length.ToString("X2") + "00000000" + "09FF");
        Action<int, uint> put = (at, value) => { for (int i = 0; i < 4; i++) directory[at + i] = (byte)(value >> 24 - 8 * i); };
        put(10, G515Profile.Crc32(profile));
        put(20, G515Profile.Crc32(bindings));
        put(0, G515Profile.Crc32(directory.Skip(4).ToArray()));
        keyboard.Flash[0x0008] = profile;
        keyboard.Flash[0x0009] = bindings;
        keyboard.Flash[0x0000] = directory;
        return keyboard;
    }

    public static void Controls(byte[] list, int fn, byte[] parameters, byte[] reply)
    {
        if (fn == 0) reply[0] = (byte)(list.Length / 2);
        if (fn == 1) for (int i = 0; i < 16 && parameters[0] * 2 + i < list.Length; i++) reply[i] = list[parameters[0] * 2 + i];
    }

    // What the keys show now: effect ID and its 10 parameter bytes, plus brightness.
    public void State(out byte id, out byte[] parameters, out int bright)
    {
        bright = brightness;
        var live = Live;
        var listed = live[0] == 0xFF ? AllLights : EffectIds;
        if (mode == 0 && live[1] < listed.Length && live.Length == 12)
        {
            id = listed[live[1]]; parameters = live.Skip(2).ToArray(); return;
        }
        byte[] profile;
        if (!Flash.TryGetValue(0x0008, out profile)) profile = Flash[0x0101];
        int record = 30 + ((profile[74] & 1) != 0 ? 0 : 11);
        id = profile[record];
        parameters = profile.Skip(record + 1).Take(10).ToArray();
    }

    public override void Dispose() { }

    protected override void Write(byte featureIndex, int fn, byte[] parameters) { Send(featureIndex, fn, parameters); }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        Func<int, int> readUInt16 = offset => parameters[offset] << 8 | parameters[offset + 1];
        if (featureIndex == 0) { byte i; reply[0] = Index.TryGetValue(readUInt16(0), out i) ? i : (byte)0; }
        else if (featureIndex == Index[0x8040])
        {
            if (fn == 1) { reply[0] = (byte)(brightness >> 8); reply[1] = (byte)brightness; }
            if (fn == 2) brightness = readUInt16(0);
        }
        else if (featureIndex == Index[0x8071])
        {
            if (fn == 0)
            {
                if (parameters[0] == 0xFF)
                {
                    if (parameters[1] == 0xFF) return Hex("FF000100000000" + AllLights.Length.ToString("X2") + "0000000000000000");
                    if (parameters[1] < AllLights.Length) return new byte[] { 0xFF, parameters[1], 0, AllLights[parameters[1]], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
                }
                // One cluster, its Wave with the capabilities of the G515's report (DC E1: Up and Down among them).
                if (parameters[0] > 0 || parameters[1] >= EffectIds.Length) throw new HidppError(2, "invalid argument");
                reply[1] = parameters[1]; reply[3] = EffectIds[parameters[1]];
                if (reply[3] == 0x16) { reply[4] = 0xDC; reply[5] = 0xE1; }
            }
            if (fn == 1) Live = parameters.Take(12).ToArray();
            if (fn == 5 && parameters[0] == 1) { control[0] = parameters[1]; control[1] = parameters[2]; }
            if (fn == 5) { reply[1] = control[0]; reply[2] = control[1]; }
        }
        else if (featureIndex == Index[0x8081])
        {
            if (fn == 0)
            {
                reply[0] = 0; reply[1] = parameters[1];
                for (int id = parameters[1] * 112; id < parameters[1] * 112 + 112; id++)
                    if ((id >= 0x01 && id <= 0x4F) || (id >= 0x61 && id <= 0x6F))
                        reply[2 + (id - parameters[1] * 112) / 8] |= (byte)(1 << (id % 8));
            }
            if (fn == 6)
            {
                for (int i = 3; i < 16 && parameters.Length > i; i++)
                {
                    if (parameters[i] == 0 && i > 3) break;
                    if (parameters[i] < 0x01 || (parameters[i] > 0x4F && parameters[i] < 0x61) || parameters[i] > 0x6F)
                        throw new HidppError(2, "invalid argument");
                    Keys[parameters[i]] = parameters[0] << 16 | parameters[1] << 8 | parameters[2];
                }
            }
            if (fn == 1)
                for (int at = 0; at + 3 < 16 && at + 3 < parameters.Length; at += 4)
                    Keys[parameters[at]] = parameters[at + 1] << 16 | parameters[at + 2] << 8 | parameters[at + 3];
            if (fn == 7)
            {
                if (BusyFrames > 0) { BusyFrames--; throw new HidppError(8, "busy"); }
                Frames++;
            }
        }
        else if (featureIndex == Index[0x4540]) reply[0] = 0x0D;
        else if (featureIndex == Index[0x1B10]) Controls(fn, parameters, reply);
        else if (featureIndex == Index[0x4523] && fn == 0) GameBitmap = parameters.Take(16).ToArray();
        else if (featureIndex == Index[0x1004]) { reply[0] = (byte)Battery; reply[2] = (byte)(Charging ? 1 : 0); }
        else if (featureIndex == Index[0x8101])
        {
            switch (fn)
            {
                case 2: buffer.Clear(); break;
                case 3: buffer.AddRange(parameters.Take(16)); break;
                case 6: if ((parameters[0] & 1) != 0) mode = parameters[0] >> 1 & 1; reply[0] = (byte)mode; reply[2] = 1; break;
                case 7:
                    if (RefusedWrites.Contains(readUInt16(0))) throw new TimeoutException("a write the test refuses");
                    WriteFile(Flash, readUInt16(0), buffer.Take(readUInt16(2)).ToArray());
                    break;
                case 8:
                    if (!Flash.ContainsKey(readUInt16(0))) throw new HidppError(4, "HID++ error 0x04");
                    buffer = Flash[readUInt16(0)].ToList();
                    break;
                case 0xC: buffer.Skip(readUInt16(0)).Take(16).ToArray().CopyTo(reply, 0); break;
            }
        }
        return reply;
    }
}

class FakeSpeaker : Hidpp
{
    static readonly Dictionary<int, byte> Index = new Dictionary<int, byte>
    {
        { 0x8070, 4 }, { 0x8040, 8 }, { 0x4540, 9 }, { 0x4522, 10 }, { 0x8080, 11 }, { 0x40A2, 12 }
    };
    static readonly byte[] Effects = { 0x00, 0x01, 0x03, 0x07, 0x0A };
    public readonly byte[][] Live = new byte[6][];
    public int Count = 4;
    public bool G213, G413, PerKey, Mat;
    // The G413's startup effect (its fn 0 advertises it): fn 4 reads it, fn 5 sets it, 1 on, 2 off (docs/G413.md).
    public byte StartupState = 1;
    // 0x40A2 on the G413: F1–F12 as media keys.
    public bool MediaKeys;
    public readonly SortedSet<int> GameKeys = new SortedSet<int>();
    // 0x8080: colours by USB usage as fn 3 left them, and the frames fn 5 showed.
    public readonly Dictionary<int, int> KeyColors = new Dictionary<int, int>();
    public int Frames;

    public FakeSpeaker() : base(false) { }

    // From a G213's report: zone 0 is the whole keyboard, zones 1–5 (locations 6–10) take Off and Static only.
    byte[] ZoneEffects(int zone)
    {
        if (G413) return new byte[] { 0x00, 0x01, 0x0A };
        if (Mat) return new byte[] { 0x00, 0x01, 0x03, 0x0A };
        return !G213 ? Effects : zone == 0 ? new byte[] { 0x00, 0x01, 0x0A, 0x03, 0x04 } : new byte[] { 0x00, 0x01 };
    }

    // A G413 Silver, from its report (docs/reports/g413-c33a.txt): one zone, the keys, with Off, Static and Breathe, and the
    // monochrome bit in fn 0's extended capabilities.
    public static FakeSpeaker G413Silver() { return new FakeSpeaker { Count = 1, G413 = true }; }

    // A G512 or G513: the keys and the logo on 0x8070, per-key colours on 0x8080, 0x4522 (OpenLogi's G512 recording has all three).
    public static FakeSpeaker G512() { return new FakeSpeaker { Count = 2, PerKey = true }; }

    // A POWERPLAY mat, as its report reads (docs/reports/powerplay-405f.txt): one zone at the logo (location 2), Off, Static, Cycle
    // and Breathe, and the startup effect and demo settings (fn 0 bytes 1-2 `00 03`).
    public static FakeSpeaker Powerplay() { return new FakeSpeaker { Count = 1, Mat = true }; }

    // A posted call (Hidpp.PostUnlogged) gets no reply read.
    protected override void Write(byte featureIndex, int fn, byte[] parameters) { Send(featureIndex, fn, parameters); }

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (featureIndex == 0) { byte i; reply[0] = Index.TryGetValue(parameters[0] << 8 | parameters[1], out i) ? i : (byte)0; }
        else if (featureIndex == Index[0x8070])
        {
            if (fn == 0)
            {
                reply[0] = (byte)Count;
                if (G413) { reply[2] = 0x01; reply[4] = 0x08; }
                if (Mat) reply[2] = 0x03;
            }
            else if (fn == 1)
            {
                reply[0] = parameters[0];
                reply[2] = (byte)(G213 ? (parameters[0] == 0 ? 1 : parameters[0] + 5) : G413 ? 1 : Mat ? 2 : parameters[0] + 1);
                reply[3] = (byte)ZoneEffects(parameters[0]).Length;
            }
            else if (fn == 2)
            {
                var listed = ZoneEffects(parameters[0]);
                if (parameters[1] >= listed.Length) throw new HidppError(2, "invalid argument");
                reply[0] = parameters[0]; reply[1] = parameters[1]; reply[3] = listed[parameters[1]];
            }
            else if (fn == 3)
            {
                if (parameters[0] >= Count || parameters[1] >= ZoneEffects(parameters[0]).Length)
                    throw new HidppError(2, "invalid argument");
                Live[parameters[0]] = parameters.Take(12).ToArray();
            }
            else if ((fn == 4 || fn == 5) && (G413 || Mat))
            {
                bool startup = parameters[0] == 0x00 && parameters[1] == 0x01;
                if (fn == 5 && startup) StartupState = parameters[2];
                reply[0] = parameters[0]; reply[1] = parameters[1]; reply[2] = startup ? StartupState : (byte)2;
            }
        }
        else if (featureIndex == Index[0x4540] && (G213 || G413 || PerKey)) reply[0] = 0x0D;
        else if (featureIndex == Index[0x8080] && PerKey)
        {
            if (fn == 3)
            {
                if (parameters[1] != 0x01 || parameters[3] > 3) throw new HidppError(2, "invalid argument");
                for (int entry = 0; entry < parameters[3]; entry++)
                    KeyColors[parameters[4 + 4 * entry]] = parameters[5 + 4 * entry] << 16 | parameters[6 + 4 * entry] << 8 | parameters[7 + 4 * entry];
            }
            if (fn == 5) Frames++;
        }
        else if (featureIndex == Index[0x4522] && (G413 || PerKey))
        {
            if (fn == 1) foreach (var usage in parameters.TakeWhile(usage => usage != 0)) GameKeys.Add(usage);
            if (fn == 3) GameKeys.Clear();
        }
        else if (featureIndex == Index[0x40A2] && G413)
        {
            if (fn == 1) MediaKeys = parameters[0] == 1;
            reply[0] = (byte)(MediaKeys ? 1 : 0);
        }
        else if (featureIndex != Index[0x8040]) throw new HidppError(2, "invalid argument");
        return reply;
    }
}

// A G510s with the feature reports from its report (docs/G510.md).
class FakeG510 : Hidpp
{
    public readonly Dictionary<byte, byte[]> Features = new Dictionary<byte, byte[]>
    {
        { 0x04, new byte[] { 0x04, 0x80 } },
        { 0x05, new byte[] { 0x05, 0xFF, 0xFF, 0xFF } },
        { 0x06, new byte[] { 0x06, 0xFF, 0xFF, 0xFF } },
        { 0x07, new byte[] { 0x07, 0x03, 0x00 } },
    };

    // A feature report whose next write fails.
    public byte FailsOnce;

    // Input report 0x03 (hid-lg-g15): the G keys, M keys and MR as bits, and the Game mode switch, byte 3 bit 2.
    public bool GameMode;

    public FakeG510() : base(false) { }

    // A G19 with the feature reports G19Control read on one (docs/G19.md): M1 lit in 05, the colour in 07.
    public static FakeG510 G19()
    {
        var keyboard = new FakeG510();
        keyboard.Features.Clear();
        keyboard.Features[0x05] = new byte[] { 0x05, 0x80 };
        keyboard.Features[0x07] = new byte[] { 0x07, 0xFF, 0x00, 0xFF };
        return keyboard;
    }

    // A G710+ just plugged in, with the feature reports g710-keys read on one (docs/research/g710.md): no M key lit, the G keys typing
    // 1 to 6. The light is set in 08 and read in 07.
    public static FakeG510 G710()
    {
        var keyboard = new FakeG510();
        keyboard.Features.Clear();
        keyboard.Features[0x05] = new byte[] { 0x05, 0x00, 0x19, 0x49, 0x51, 0xFF, 0xFF, 0xFF };
        keyboard.Features[0x06] = new byte[] { 0x06, 0x00 };
        keyboard.Features[0x07] = new byte[] { 0x07, 0x00, 0x20, 0x8F, 0x11 };
        keyboard.Features[0x08] = new byte[] { 0x08, 0x04, 0x04, 0x00 };
        keyboard.Features[0x09] = new byte[] { 0x09, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0, 0, 0, 0, 0, 0 };
        return keyboard;
    }

    public override void Dispose() { }

    protected override byte[] ReadInput(byte id)
    {
        Latency.Pause();
        if (id != 0x03) throw new System.IO.IOException("Couldn't read input report " + id.ToString("X2") + " (error 31)");
        return new byte[] { 0x03, 0x00, 0x00, (byte)(GameMode ? 0x04 : 0x00), 0x00, 0x00, 0x00, 0x00 };
    }

    protected override byte[] ReadFeature(byte id)
    {
        Latency.Pause();
        byte[] report;
        if (!Features.TryGetValue(id, out report))
            throw new System.IO.IOException("Couldn't read feature report " + id.ToString("X2") + " (error 31)");
        var reply = new byte[258];
        Array.Copy(report, reply, report.Length);
        return reply;
    }

    protected override void WriteFeature(byte[] report)
    {
        Latency.Pause();
        byte[] old;
        bool fails = report[0] == FailsOnce;
        if (fails) FailsOnce = 0;
        if (fails || !Features.TryGetValue(report[0], out old))
            throw new System.IO.IOException("Couldn't set feature report " + report[0].ToString("X2") + " (error 31)");
        if (report[0] == 0x08)
        {
            var values = new[] { 0x2000, 0x118F, 0x07DF, 0x01DF, 0 };
            int gaming = values[report[1]], other = values[report[2]];
            Features[0x07] = new byte[] { 0x07, (byte)gaming, (byte)(gaming >> 8), (byte)other, (byte)(other >> 8) };
            return;
        }
        Features[report[0]] = report.Take(old.Length).ToArray();
    }
}

// A G29: it takes commands and answers none. Windows' calibration is in memory.
class FakeWheel : Hidpp
{
    class MemoryCalibration : WindowsCalibration
    {
        readonly AxisRange[] kept = Enumerable.Range(0, WheelState.Axes).Select(AxisRange.Whole).ToArray();

        public MemoryCalibration() : base(0xC24F) { }

        public override AxisRange[] Read() { return (AxisRange[])kept.Clone(); }

        public override string Report() { return "in memory\r\n"; }

        public override void Write(AxisRange[] ranges)
        {
            for (int axis = 0; axis < ranges.Length; axis++)
            {
                if (ranges[axis] == null) continue;
                kept[axis] = ranges[axis];
                if (Tap != null)
                    Tap("calibration " + WheelState.AxisNames[axis] + " " + kept[axis].Min + " " + kept[axis].Center + " " + kept[axis].Max);
            }
        }
    }

    public readonly WindowsCalibration Calibration = new MemoryCalibration();
    public readonly List<byte[]> Written = new List<byte[]>();
    // The next command fails, as when the connection drops.
    public bool FailsNext;

    public FakeWheel() : base(false) { }

    public override void Dispose() { }

    protected override void WriteOutput(byte[] report)
    {
        Latency.Pause();
        if (FailsNext) { FailsNext = false; throw new System.IO.IOException("The wheel stopped answering"); }
        Written.Add(report);
    }

    // The demo's wheel: it turns from side to side, the pedals and the buttons pressed in turn.
    public static WheelState Moving(DateTime time)
    {
        double seconds = time.TimeOfDay.TotalSeconds;
        var state = WheelState.AtRest();
        state.Values[WheelState.Steering] = 0x8000 + (int)(0x3000 * Math.Sin(seconds * 0.8));
        for (int axis = WheelState.Accelerator; axis < WheelState.Axes; axis++)
            state.Values[axis] = 0xFF - (int)(0xFF * Math.Max(0, Math.Sin(seconds * 1.1 + axis * 2)));
        state.Down = 1L << WheelState.Order[(int)(seconds * 1.5) % WheelState.Order.Length];
        return state;
    }
}

// An RS50 as docs/research/rs50.md describes it, on its second onboard profile: each profile's settings (0 is desktop), the axes' curves,
// and the motor behind it at 05, which keeps the center.
class FakeRs50 : RacingHidpp
{
    static readonly int[] Features = { 0x8040, 0x807A, 0x80A4, 0x80D0, 0x8133, 0x8134, 0x8136, 0x8137, 0x8138, 0x8139, 0x8140 };
    readonly Dictionary<int, byte[]>[] profiles = Enumerable.Range(0, 6).Select(profile => new Dictionary<int, byte[]>
    {
        { 0x8138, FakeHidpp.Hex(profile == 1 ? "0438" : "0384") }, { 0x8136, FakeHidpp.Hex("9FFF") }, { 0x8133, FakeHidpp.Hex("1999") },
        { 0x8140, FakeHidpp.Hex("03000B") }, { 0x8139, FakeHidpp.Hex("8000") }, { 0x8134, FakeHidpp.Hex("4CCC") },
        { 0x807A, FakeHidpp.Hex("04") }, { 0x8040, FakeHidpp.Hex("0064") }
    }).ToArray();
    // Each axis's points, input and output in turn; none for the built-in curve.
    public readonly List<int>[] Curves = Enumerable.Range(0, 5).Select(axis => new List<int>()).ToArray();
    List<int> upload;
    int uploadAxis;
    public int Profile = 2;
    byte combined;
    public readonly FakeMotor Motor = new FakeMotor();
    // A write to Refused is refused; the next one to Silent is taken, without an answer.
    public int Refused, Silent;
    // Nothing answers; the curves' points can't be read.
    public bool Dead, HidesPoints;

    public override void Dispose() { }

    public override Hidpp Behind(byte index) { return Motor; }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (Dead) throw new TimeoutException("The device didn't answer. Is it on?");
        if (featureIndex == 0) { reply[0] = (byte)(Array.IndexOf(Features, parameters[0] << 8 | parameters[1]) + 1); return reply; }
        int feature = Features[featureIndex - 1];
        if (feature == 0x8137)
        {
            if (fn == 0) { reply[0] = 5; reply[1] = 8; }
            if (fn == 1) reply[0] = (byte)Profile;
            if (fn == 2) Profile = parameters[0];
        }
        else if (feature == 0x80D0) { if (fn == 1) combined = parameters[0]; reply[0] = combined; }
        else if (feature == 0x80A4) Curve(fn, parameters, reply);
        else if (feature == 0x8138 && fn == 0) FakeHidpp.Hex("005A0A8C0384").CopyTo(reply, 0);
        // Its lights lit by hand: nothing to keep.
        else if (feature == 0x807A && fn == 6) { }
        else
        {
            var kept = profiles[Profile];
            // Damping is read with fn 0 and set with fn 1, TrueForce read with fn 2 and set with fn 3, as the lights' effect.
            int read = feature == 0x8133 ? 0 : feature == 0x8139 || feature == 0x807A ? 2 : 1;
            if (fn != read && fn != read + 1) throw new HidppError(7, "invalid function");
            if (fn == read + 1)
            {
                if (feature == Refused) throw new HidppError(5, "HID++ error 0x05");
                kept[feature] = parameters.Take(kept[feature].Length).ToArray();
                if (feature == Silent) { Silent = 0; throw new TimeoutException("The device didn't answer. Is it on?"); }
            }
            kept[feature].CopyTo(reply, 0);
        }
        return reply;
    }

    void Curve(int fn, byte[] parameters, byte[] reply)
    {
        if (fn == 1)
        {
            reply[0] = parameters[0];
            reply[7] = (byte)(Curves[parameters[0]].Count / 2);
            reply[9] = 64;
        }
        else if (fn == 3) { uploadAxis = parameters[0]; upload = new List<int>(); }
        else if (fn == 4)
            for (int value = 0; value < parameters[0] * 2; value++) upload.Add(parameters[1 + 2 * value] << 8 | parameters[2 + 2 * value]);
        else if (fn == 5) { Curves[uploadAxis] = upload; upload = null; }
        else if (fn == 6) Curves[parameters[0]] = new List<int>();
        else if (fn == 7 && !HidesPoints)
        {
            reply[0] = parameters[0];
            int at = 2 * (parameters[1] << 8 | parameters[2]);
            for (int value = 0; value < 2; value++)
            {
                reply[1 + 2 * value] = (byte)(Curves[parameters[0]][at + value] >> 8);
                reply[2 + 2 * value] = (byte)Curves[parameters[0]][at + value];
            }
        }
        else throw new HidppError(7, "invalid function");
    }

    public class FakeMotor : Hidpp
    {
        // What it's at, and how far it turns between two reads.
        public int Position = 0x8123, Center = 0x8000, Drift;

        public FakeMotor() : base(false) { }

        public override void Dispose() { }

        protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
        {
            Latency.Pause();
            var reply = new byte[16];
            if (featureIndex == 0) { reply[0] = (byte)(parameters[0] == 0x81 && parameters[1] == 0x2C ? 3 : 0); return reply; }
            if (fn == 3) Center = parameters[0] << 8 | parameters[1];
            else if (fn != 1 && fn != 2) throw new HidppError(7, "invalid function");
            int value = fn == 1 ? Position : Center;
            if (fn == 1) Position += Drift;
            reply[0] = (byte)(value >> 8);
            reply[1] = (byte)value;
            return reply;
        }
    }

    // The demo's wheel, as FakeWheel's.
    public static WheelState Moving(DateTime time)
    {
        double seconds = time.TimeOfDay.TotalSeconds;
        var state = DirectDriveInput.AtRest();
        state.Values[WheelState.Steering] = 0x8000 + (int)(0x3000 * Math.Sin(seconds * 0.8));
        for (int axis = WheelState.Accelerator; axis < state.Values.Length; axis++)
            state.Values[axis] = (int)(0xFFFF * Math.Max(0, Math.Sin(seconds * 1.1 + axis * 2)));
        state.Down = 1L << DirectDriveInput.Order[(int)(seconds * 1.5) % DirectDriveInput.Order.Length];
        return state;
    }
}

// A G602 with a real one's profile (docs/research/g602.md): its 0x8080 only, which refuses reads for a moment after a write.
class FakeG602 : Hidpp
{
    public byte[] Profile = FakeHidpp.Hex("01010204020406080A0100000200000300000000000000190000000000000004001A0000110000120000000000");
    public byte Stage = 2;
    byte[] pending;
    int refusals;

    public FakeG602() : base(false) { }

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (featureIndex == 0) { if (parameters[0] == 0x80 && parameters[1] == 0x80) reply[0] = 0x0E; return reply; }
        if (featureIndex != 0x0E) throw new HidppError(2, "HID++ error 0x02");
        if (fn == 2) pending = parameters[0] == 0x81 ? (byte[])Profile.Clone() : null;
        if (fn == 3 && pending == null)
        {
            if (refusals > 0) { refusals--; throw new HidppError(5, "HID++ error 0x05"); }
            reply[0] = parameters[0];
            Array.Copy(Profile, 15 * (parameters[0] - 1), reply, 1, 15);
        }
        else if (fn == 3) Array.Copy(parameters, 1, pending, 15 * (parameters[0] - 1), 15);
        if (fn == 4) { Profile = pending; pending = null; refusals = 2; }
        if (fn == 5) reply[0] = Stage;
        if (fn == 6) Stage = parameters[0];
        return reply;
    }
}
class FakeLight : Hidpp
{
    static readonly Dictionary<int, byte> Index = new Dictionary<int, byte>
    {
        { 0x1990, 6 }, { 0x8040, 0x0A }, { 0x8071, 0x0B }, { 0x8081, 0x0C }
    };
    static readonly byte[][] Groups = { new byte[] { 0x01, 0x0A, 0x15 }, new byte[] { 0x13, 0x16, 0x18 } };
    public bool FrontOn = true, BackOn = true;
    public byte[] Effect;
    public bool Controlled;
    public int Lumen = 200, Kelvin = 4000, BackLevel = 80, Frames;
    public readonly int[] Colors = new int[7];

    public FakeLight() : base(false) { }

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (featureIndex == 0) { byte i; reply[0] = Index.TryGetValue(parameters[0] << 8 | parameters[1], out i) ? i : (byte)0; }
        else if (featureIndex == Index[0x1990])
        {
            if (fn == 0) reply[0] = (byte)(FrontOn ? 1 : 0);
            else if (fn == 1) FrontOn = parameters[0] == 1;
            else if (fn == 2) { reply[2] = 30; reply[3] = 0x01; reply[4] = 0x90; reply[6] = 1; }
            else if (fn == 3) { reply[0] = (byte)(Lumen >> 8); reply[1] = (byte)Lumen; }
            else if (fn == 4) Lumen = parameters[0] << 8 | parameters[1];
            else if (fn == 7) { reply[1] = 0x0A; reply[2] = 0x8C; reply[3] = 0x19; reply[4] = 0x64; reply[6] = 100; }
            else if (fn == 8) { reply[0] = (byte)(Kelvin >> 8); reply[1] = (byte)Kelvin; }
            else if (fn == 9) Kelvin = parameters[0] << 8 | parameters[1];
            else throw new HidppError(7, "invalid function");
        }
        else if (featureIndex == Index[0x8040])
        {
            if (fn == 1) { reply[1] = (byte)BackLevel; }
            else if (fn == 2) BackLevel = parameters[1];
            else if (fn == 3) reply[0] = (byte)(BackOn ? 1 : 0);
            else if (fn == 4) BackOn = parameters[0] == 1;
        }
        else if (featureIndex == Index[0x8071])
        {
            if (fn == 0)
            {
                if (parameters[0] >= Groups.Length || (parameters[1] != 0xFF && parameters[1] >= Groups[parameters[0]].Length))
                    throw new HidppError(2, "invalid argument");
                reply[0] = parameters[0];
                reply[1] = parameters[1];
                if (parameters[1] == 0xFF) reply[4] = (byte)Groups[parameters[0]].Length;
                else reply[3] = Groups[parameters[0]][parameters[1]];
            }
            // A real Beam LX answers 0x05 to fn 1 unless software holds the clusters (fn 5 bit 0).
            else if (fn == 1) { if (!Controlled) throw new HidppError(5, "Logitech internal"); Effect = parameters.Take(13).ToArray(); }
            else if (fn == 5) { if (parameters[0] == 1) Controlled = (parameters[1] & 1) != 0; reply[1] = (byte)(Controlled ? 1 : 0); }
            else throw new HidppError(7, "invalid function");
        }
        else if (featureIndex == Index[0x8081])
        {
            if (fn == 0) { reply[1] = parameters[1]; if (parameters[1] == 0) reply[2] = 0xFE; }
            else if (fn == 1)
            {
                for (int i = 0; i + 3 < parameters.Length && i < 16; i += 4)
                    if (parameters[i] >= 1 && parameters[i] <= 7)
                        Colors[parameters[i] - 1] = parameters[i + 1] << 16 | parameters[i + 2] << 8 | parameters[i + 3];
            }
            else if (fn == 7) Frames++;
        }
        else throw new HidppError(2, "invalid argument");
        return reply;
    }
}

// The Yeti Orb from its report (#36): four clusters with Off, Static, Breathe and Cycle, answering fn 0 for clusters past them too.
// The Yeti GX from yeti-gx-linux: 0x8370's fields; its clusters aren't known, so it gets the Orb's effects at other locations, and takes fn 1 only under
// software control, as the keyboards do.
class FakeMicrophone : Hidpp
{
    readonly Dictionary<int, byte> index;
    public bool NeedsControl, Controlled, Muted, SmartLock;
    public int Gain = 71;
    public readonly byte[][] Effects = new byte[4][];

    FakeMicrophone(Dictionary<int, byte> features) : base(false) { index = features; }

    public static FakeMicrophone YetiOrb()
    {
        return new FakeMicrophone(new Dictionary<int, byte> { { 0x8071, 4 } });
    }

    public static FakeMicrophone YetiGX()
    {
        return new FakeMicrophone(new Dictionary<int, byte> { { 0x8040, 10 }, { 0x8071, 11 }, { 0x8081, 12 }, { 0x8370, 13 } })
            { NeedsControl = true };
    }

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        byte listed;
        if (featureIndex == 0) { reply[0] = index.TryGetValue(parameters[0] << 8 | parameters[1], out listed) ? listed : (byte)0; return reply; }
        if (index.TryGetValue(0x8071, out listed) && featureIndex == listed)
        {
            var ids = new byte[] { 0x00, 0x01, 0x0A, 0x03 };
            if (fn == 0)
            {
                reply[0] = parameters[0];
                reply[1] = parameters[1];
                if (parameters[0] == 0xFF) reply[2] = 4;
                else if (parameters[1] == 0xFF) { reply[3] = (NeedsControl ? new byte[] { 1, 2, 3, 4 } : new byte[] { 0x81, 0x82, 0x84, 0x83 })[Math.Min(3, (int)parameters[0])]; reply[4] = 4; reply[6] = 1; }
                else if (parameters[1] < ids.Length) reply[3] = ids[parameters[1]];
            }
            else if (fn == 1)
            {
                if (NeedsControl && !Controlled) throw new HidppError(5, "Logitech internal");
                if (parameters[0] < Effects.Length) Effects[parameters[0]] = parameters.Take(13).ToArray();
            }
            else if (fn == 5) { if (parameters[0] == 1) Controlled = parameters[1] != 0; }
            else throw new HidppError(7, "invalid function");
            return reply;
        }
        if (index.TryGetValue(0x8370, out listed) && featureIndex == listed)
        {
            int field = parameters[1];
            if (fn == 2)
            {
                if (field > 2) throw new HidppError(2, "invalid argument");
                reply[1] = (byte)field;
                reply[2] = (byte)(field == 1 ? 1 : field == 2 ? 5 : 0);
                reply[3] = (byte)(field == 0 ? (Muted ? 0 : 1) : field == 1 ? Gain : SmartLock ? 1 : 0);
            }
            else if (fn == 3)
            {
                if (field == 0) Muted = parameters[2] == 0;
                else if (field == 1) Gain = parameters[2];
                else if (field == 5) SmartLock = parameters[2] == 7;
                else throw new HidppError(2, "invalid argument");
            }
            else throw new HidppError(7, "invalid function");
            return reply;
        }
        throw new HidppError(2, "invalid argument");
    }
}

class FakeG915 : Hidpp
{
    Dictionary<int, byte> Index = new Dictionary<int, byte> { { 0x8071, 10 }, { 0x8040, 20 }, { 0x8100, 21 }, { 0x4540, 16 }, { 0x4522, 8 } };
    // The Game mode list (0x4522): usages added with fn 1 and taken off with fn 2, all cleared with fn 3.
    public readonly SortedSet<int> GameKeys = new SortedSet<int>();
    public byte[] GameBitmap = new byte[16];
    public byte[] ControlList = FakeHidpp.ControlList;
    public byte[][] Ids = { new byte[] { 0x00, 0x01, 0x03, 0x0A }, new byte[] { 0x00, 0x01, 0x0A, 0x03, 0x04, 0x0B, 0x0C } };
    // Profile 1 of a real G915 TKL (Cycle at 10 s on both clusters, power save after 60 s, off after 300 s),
    // and its factory copy (Cycle at 5 s).
    public readonly Dictionary<int, byte[]> Sectors = new Dictionary<int, byte[]>
    {
        { 1, FakeHidpp.Hex("010000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFF3C002C018002003A8002003B8002003C8002003D8002003E8002003F800200408002004180020042800200438002004480020045900DFF01900DFF02900DFF03FFFFFFFF00040000000400020004000400040006000400080004000A0004000C0004000E00040010000400120004001400040016900DFF01900DFF02900DFF03FFFFFFFF500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C00540000000000000000000300000000002710320000030000000000271032000003000000000027101900000300000000002710190000004349") },
        { 0x101, FakeHidpp.Hex("010000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFF3C002C018002003A8002003B8002003C8002003D8002003E8002003F800200408002004180020042800200438002004480020045900DFF01900DFF02900D0001900D0002900D0003FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0300000000001388640000030000000000138864000003000000000013883200000300000000001388320000FFFFFF") }
    };
    public int Reloads, Power = 1, Running = 1;
    // Profile writes (0x8100) answered with an error.
    public bool RefuseWrites;
    // 0x8100's button slots: 15 on a real G915 TKL (F1-F12, M1-M3), 8 on the G815 (G1-G5, M1-M3).
    public int ButtonSlots = 15;
    public byte[] ProfilesInfo = FakeHidpp.Hex("01040103030F1000FF3604");
    // Bytes written before the keyboard stops answering, once, its sector left half written; -1 for never.
    public int StopWriteAt = -1;
    public readonly List<byte> Modes = new List<byte> { 1 };
    List<byte> pending = new List<byte>();
    int writeTo, writeLength;
    public readonly byte[][] Live = { new byte[13], new byte[13] };
    public int Brightness = 80, Claimed;
    // 0x8071 fn 7's power-save and off times (BE16 seconds), 60 and 300 as the G915's read.
    public byte[] IdleTimes = FakeHidpp.Hex("003C012C");
    // 0x8071's NV settings (StartupEffect): fn 0 `FF FF 00` bytes 3-4 advertise them, fn 3 `00 <setting>` reads `<state> <six
    // parameters>` and `01 <setting> <state> <parameters>` sets them; none unless set.
    public int NvCapabilities;
    public readonly Dictionary<int, byte[]> NvSettings = new Dictionary<int, byte[]>();
    public byte Layout = 1;
    // The light bar's ids among those 0x8081 lists: the G512 X 75's.
    public int[] Bar = Enumerable.Range(0xA0, 33).ToArray();
    // 0x8101's files on a keyboard that has them, by address, and the directory entry that runs (fn 6 `00`, fn 9); null without.
    public Dictionary<int, byte[]> Files;
    public int RunningEntry = 1;
    // fn 6's first byte: 03 on the G515 RAPID TKL's report.
    public byte State = 1;
    // 0x1B08's live tags by number, as fn 9 `1B 08 <tag> 02 …` set them from the buffer or `1B 08 <tag> <directory> <entry> …` from a
    // listed file, and its fn 2 (Rapid Trigger's switch); a profile run drops the tags, as RigDeck saw.
    public readonly Dictionary<int, byte[]> LiveTags = new Dictionary<int, byte[]>();
    public bool RapidTrigger;
    // 0x1B08 fn 0: the G515 RAPID's report's (2.5 mm the top).
    public byte[] AnalogInfo = FakeHidpp.Hex("01058019");
    List<byte> fileBuffer = new List<byte>();

    // The real keyboard's directory lists profiles 1 to 3 (docs/G815-G915.md). Profiles 2 and 3 are copies of 1 with static red and blue keys.
    public FakeG915() : base(false)
    {
        var directory = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        FakeHidpp.Hex("000101FF000201FF000301FF").CopyTo(directory, 0);
        MouseProtocol.WriteChecksum(directory);
        Sectors[0] = directory;
        Sectors[2] = Recolored(Sectors[1], "01FF0000");
        Sectors[3] = Recolored(Sectors[1], "010000FF");
        // Each profile's factory copy, as Unbind reads for M2 and M3.
        Sectors[0x102] = (byte[])Sectors[0x101].Clone();
        Sectors[0x103] = (byte[])Sectors[0x101].Clone();
    }

    // A PRO X TKL LIGHTSPEED as other projects describe it (#74, docs/research/keyboards.md), not from a report: one format 5 profile
    // of 255 bytes with 12 button slots, F1 to F12, one cluster, Static.
    public static FakeG915 ProXTkl()
    {
        var keyboard = new FakeG915
        {
            Index = new Dictionary<int, byte>
            {
                { 0x8071, 10 }, { 0x8081, 11 }, { 0x8040, 20 }, { 0x8100, 21 }, { 0x4540, 16 }, { 0x8060, 22 }
            },
            Ids = new[] { new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x16, 0x17 } },
            ButtonSlots = 12, Brightness = 50, ProfilesInfo = FakeHidpp.Hex("01050101010C0600FF0A04")
        };
        keyboard.Sectors.Clear();
        foreach (int sector in new[] { 0, 1, 0x101 }) keyboard.Sectors[sector] = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        FakeHidpp.Hex("000101FF").CopyTo(keyboard.Sectors[0], 0);
        foreach (int sector in new[] { 1, 0x101 })
        {
            var profile = keyboard.Sectors[sector];
            FakeHidpp.Hex("010100900120034006800C0000FFFFFFFF00FFFFFFFFFFFFFFFFFFFF2C012C01").CopyTo(profile, 0);
            for (int slot = 0; slot < 12; slot++) new byte[] { 0x80, 0x02, 0x00, (byte)(0x3A + slot) }.CopyTo(profile, 0x20 + 4 * slot);
            FakeHidpp.Hex("0100DCFF000000000000000100DCFF0000000000000001006E800000000A00000001006E800000000A000000" + "00").CopyTo(profile, 0xD0);
        }
        foreach (var data in keyboard.Sectors.Values) MouseProtocol.WriteChecksum(data);
        return keyboard;
    }

    // A G715: its info, clusters and factory profile from a wired one's log (piper#1123), its saved profile the one in
    // G715Customizer's tests (MIT, catpuriel), with the lighting pink and the dim time never.
    public static FakeG915 G715()
    {
        var keyboard = ProXTkl();
        keyboard.Ids = new[] { new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x16, 0x17 }, new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x16 } };
        keyboard.ProfilesInfo = FakeHidpp.Hex("01050101010C0600FF0A04");
        const string keys = "8002003A8002003B8002003C8002003D8002003E8002003F800200408002004180020042800200438002004480020045";
        string head = "010100900120034006800C0000FFFFFFFF00FFFFFFFFFFFFFFFFFFFF", bindings = keys;
        string unset = new string('F', 32);
        keyboard.Sectors[1] = FakeHidpp.Hex(head + "FFFF2C01" + bindings + unset + bindings + unset
            + "500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C0054000000000000000000"
            + "01F552FF0200000000000001F552FF02000000000000017A297F02000000000000017A297F0200000000000000EF4D");
        keyboard.Sectors[0x101] = FakeHidpp.Hex(head + "3C002C01" + bindings + new string('F', 256)
            + "18000000000000000000000A00FF001100000000000019000000000000000000000A0000FF11000000000000" + "03A9F7");
        return keyboard;
    }

    static byte[] Recolored(byte[] profile, string record)
    {
        var copy = (byte[])profile.Clone();
        for (int at = 0xD0; at < 0xE6; at += 11)
        {
            for (int i = 0; i < 11; i++) copy[at + i] = 0;
            FakeHidpp.Hex(record).CopyTo(copy, at);
        }
        MouseProtocol.WriteChecksum(copy);
        return copy;
    }

    // A G515 RAPID TKL: its directory lists three profiles and an analog settings file. P1 is the user profile from its report
    // (docs/reports/g515rapidtkl-c363.txt), P2 and P3 its factory profile; the directory is built as G-Lite reads one, with the CRC32s,
    // and ends with FF as the G515's does, or not (docs/G515-RAPID.md).
    public static FakeG915 RapidTkl(bool directoryEnd = true)
    {
        var keyboard = G512X();
        var user = FakeHidpp.Hex("0001FFFFFFFF00500052004F00460049004C0045005F004E0041004D00000000000000000000000000010BC7FD02000000000000000000"
            + "00000000000000000000000000000000000000000000000000000000080100000000000014000006FFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        var factory = FakeHidpp.Hex("0101FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF01FF72030000000000000001FF720300000000000000018039"
            + "0100000000000000018039010000000000000000000000000000000008010000000000000A01FFFF0104FFFFFFFFFFFFFFFFFFFFFFFF");
        var analog = new byte[0x10];
        keyboard.Files = new Dictionary<int, byte[]>
        {
            { 0x0008, user }, { 0x0009, (byte[])factory.Clone() }, { 0x000A, (byte[])factory.Clone() }, { 0x000B, analog },
            { 0x0101, factory }
        };
        var directory = new List<byte> { 0, 0, 0, 0, 4 };
        var files = new[] { 0x08, 0x09, 0x0A, 0x0B };
        for (int i = 0; i < files.Length; i++)
        {
            var file = keyboard.Files[files[i]];
            uint checksum = G515Profile.Crc32(file);
            directory.AddRange(new byte[]
            {
                (byte)(i + 1), (byte)(i < 3 ? 0x81 : 0x1B), (byte)(i < 3 ? 0x01 : 0x08), 0x40, (byte)file.Length,
                (byte)(checksum >> 24), (byte)(checksum >> 16), (byte)(checksum >> 8), (byte)checksum, (byte)files[i]
            });
        }
        if (directoryEnd) directory.Add(0xFF);
        var bytes = directory.ToArray();
        uint directoryChecksum = G515Profile.Crc32(bytes.Skip(4).ToArray());
        bytes[0] = (byte)(directoryChecksum >> 24); bytes[1] = (byte)(directoryChecksum >> 16);
        bytes[2] = (byte)(directoryChecksum >> 8); bytes[3] = (byte)directoryChecksum;
        keyboard.Files[0x0000] = bytes;
        return keyboard;
    }

    // The G515 RAPID TKL of docs/reports/g515rapidtkl-c363-20261219-0930.txt (#48), every file byte for byte as its report read them
    // (copied from the report, not retyped): P1 (G HUB's, per-key actuation file 0F), P2 and P3, the Rapid Trigger file 0B, the factory
    // directory and files, its 0x1B10 control list and its state, P1 running. 0x1B08 takes live tags through 0x8101 fn 9 (LiveTags,
    // RapidTrigger); for the demo and the Analog view's trace.
    public static FakeG915 RapidTklReport()
    {
        var keyboard = G512X();
        keyboard.Index[0x1B08] = 15;
        keyboard.State = 3;
        keyboard.Layout = 0x0F;
        keyboard.Brightness = 20;
        keyboard.ControlList = FakeHidpp.Hex("014C00F600EF00F000F100F200F300F400F5014D014E014F0150010B0143014401450146014701480149014A014B0142015801530156010C01320138012601330127012501340122010D010E013B013901240135013A0136012A0130012D012C012B0129012801370123012F012E01600131015A015B011E0155015D015C015F015E0115010F018C018B0161018D0034004F0114004C004E004D011A0118011601170119011B015100EB015200EC0185018400E400E500E600E70000000000000000000000000000017E0169016A017C0180017F017D000000000000018601870000000000000000000000000000000000000000000000000000000000000000");
        keyboard.Files = new Dictionary<int, byte[]>
        {
            { 0x0000, FakeHidpp.Hex("5632ADA405018101406D02E9395908028101406DB45B723B09038101406D483140D20A041B0840BE89C47AA00B061B0800CED08373580FFF") },
            { 0x0008, FakeHidpp.Hex("0001FFFFFFFF00500052004F00460049004C0045005F004E0041004D0000000000000000000000000001FFFFFF020000000000000000000000000000000000017F7F7F02000000000000000000000000000000080100000000000014000006FFFFFFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x0009, FakeHidpp.Hex("0201FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF010000FF00000000000000010000FF000000000000000100008000000000000000010000800000000000000000000000000000000008010000000000000A00FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x000A, FakeHidpp.Hex("0301FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF01FF00D70000000000000001FF00D7000000000000000180006B000000000000000180006B0000000000000000000000000000000008010000000000000F01FFFF0004FFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x000B, FakeHidpp.Hex("005E00040104020403040404050406040704080409040A040B040C040D040E040F0410041104120413041404150416041704180419041A041B041C041D041E041F0420042104220423042404250426042704280429042A042B042C042D042E042F0430043104320433043404350436043704380439043A043B043C043D043E043F0440044104420443044404450446044704480449044A044B044C044D044E044F0450045104520453045404550456046404650466046704680469046A04") },
            { 0x000F, FakeHidpp.Hex("0066000D010D020D030D040D050D060D070D080D090D0A0D0B0D0C0D0D0D0E0D0F0D100D110D120D130D140D150D160D170D180D190D1A0D1B0D1C0D1D0D1E0D1F0D200D210D220D230D240D250D260D270D280D290D2A0D2B0D2C0D2D0D2E0D2F0D300D310D320D330D340D350D360D370D380D390D3A0D3B0F3C0D3D0D3E0D3F0D400D410D420D430D440D450D460D470D480D490D4A0D4B0D4C0D4D0D4E0D4F0D500D510D520D530D540D550D560D570F580F590F5A0F5B0F5C0F640F650D660D670F680F690F6A0F6E0F6F0F") },
            { 0x0100, FakeHidpp.Hex("1BC0C0DB04018101406D3BD406DE01028101406D9C0CEC2502038101406D08A4AAF003041B0840BE808221EE04") },
            { 0x0101, FakeHidpp.Hex("0101FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF01FF72030000000000000001FF7203000000000000000180390100000000000000018039010000000000000000000000000000000008010000000000000A01FFFF0104FFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x0102, FakeHidpp.Hex("0201FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF010000FF00000000000000010000FF000000000000000100008000000000000000010000800000000000000000000000000000000008010000000000000A00FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x0103, FakeHidpp.Hex("0301FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF01FF00D70000000000000001FF00D7000000000000000180006B000000000000000180006B0000000000000000000000000000000008010000000000000F01FFFF0104FFFFFFFFFFFFFFFFFFFFFFFF") },
            { 0x0104, FakeHidpp.Hex("005E00040104020403040404050406040704080409040A040B040C040D040E040F0410041104120413041404150416041704180419041A041B041C041D041E041F0420042104220423042404250426042704280429042A042B042C042D042E042F0430043104320433043404350436043704380439043A043B043C043D043E043F0440044104420443044404450446044704480449044A044B044C044D044E044F0450045104520453045404550456046404650466046704680469046A04") },
        };
        return keyboard;
    }

    // A full-size G915 X with the onboard files of its report (docs/reports/g915x-40b5.txt): three profiles in the G515's layout,
    // their factory copies, and each directory, every CRC32 checking.
    public static FakeG915 G915X()
    {
        var keyboard = G512X();
        // Its report's NV settings: the startup effect, the demo, ramp down to off and the shutdown effect (0x0063), the two effects on.
        keyboard.NvCapabilities = 0x0063;
        keyboard.NvSettings[StartupEffect.Effect] = FakeHidpp.Hex("01FF002C80AAFF");
        keyboard.NvSettings[0x0002] = FakeHidpp.Hex("02000000000000");
        keyboard.NvSettings[StartupEffect.RampDown] = FakeHidpp.Hex("011E0000000000");
        keyboard.NvSettings[StartupEffect.Shutdown] = FakeHidpp.Hex("01FF008180AAFF");
        keyboard.Files = new Dictionary<int, byte[]>
        {
            { 0x0000, FakeHidpp.Hex("B83806B203018101406331DC3109080281014063F502350E090381014063006734CC0AFF") },
            { 0x0100, FakeHidpp.Hex("B6035B3503018101406331DC3109010281014063F502350E020381014063006734CC03FF") },
        };
        foreach (int number in new[] { 1, 2, 3 })
        {
            var profile = FakeHidpp.Hex("0101003C012CFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF18FF008180AAFF000064000000000000000000"
                + "00000019FF008180AAFF0000640000000000000000000000000300000000000000000000000044001808FFFFFFFFFFFFFFFF");
            profile[0] = (byte)number;
            keyboard.Files[0x0007 + number] = profile;
            keyboard.Files[0x0100 + number] = (byte[])profile.Clone();
        }
        return keyboard;
    }

    // With 0x1B08 version 1 (4.0 mm the top, in two bytes: OpenLogi) and its report's directory, which reads no further.
    public static FakeG915 G512XAnalog()
    {
        var keyboard = G512X();
        keyboard.Index[0x1B08] = 15;
        keyboard.AnalogInfo = FakeHidpp.Hex("0105800028");
        keyboard.Files = new Dictionary<int, byte[]> { { 0x0000, FakeHidpp.Hex("B81BC3CF06018101406F15ED975F0802") } };
        return keyboard;
    }

    // The G512 X 75's features with the G316 X's light bar: no report from one yet (docs/G316X.md).
    public static FakeG915 G316X()
    {
        var keyboard = G512X();
        keyboard.Bar = KeyboardKinds.G316XBar;
        return keyboard;
    }

    public static FakeG915 G512X()
    {
        return new FakeG915
        {
            Index = new Dictionary<int, byte>
            {
                { 0x8071, 6 }, { 0x8081, 7 }, { 0x8040, 8 }, { 0x8101, 9 }, { 0x4540, 10 }, { 0x1B10, 11 }, { 0x4523, 12 }
            },
            Ids = new[] { new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x16, 0x17, 0x18 }, new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x16, 0x18 } }
        };
    }

    public override void Dispose() { }

    // fn 0 the G515 RAPID's (128-byte sectors up to 7F), fn 6 the state (onboard, the running entry), fn 8 and 0xC a file's bytes (error 4 past its end), fn 2 and 3 stage bytes, fn 7
    // writes them to a file (never one of the factory's), fn 9 runs an entry its directory lists.
    void OnboardFile(int fn, byte[] parameters, byte[] reply)
    {
        if (fn == 0) FakeHidpp.Hex("0102008005807F7F0714FFFFFF200307").CopyTo(reply, 0);
        else if (fn == 6) { reply[0] = State; reply[2] = (byte)RunningEntry; }
        else if (fn == 8)
        {
            byte[] file;
            if (!Files.TryGetValue(parameters[0] << 8 | parameters[1], out file) || (parameters[2] << 8 | parameters[3]) > file.Length)
                throw new HidppError(4, "HID++ error 0x04");
            fileBuffer = file.ToList();
        }
        else if (fn == 2) fileBuffer = new List<byte>();
        else if (fn == 3) fileBuffer.AddRange(parameters.Take(16));
        else if (fn == 7)
        {
            int address = parameters[0] << 8 | parameters[1];
            if (address >= 0x0100) throw new InvalidOperationException("a factory file written");
            var written = fileBuffer.Take(parameters[2] << 8 | parameters[3]).ToArray();
            uint checksum = (uint)(parameters[4] << 24 | parameters[5] << 16 | parameters[6] << 8 | parameters[7]);
            if (checksum != G515Profile.Crc32(address == 0 ? written.Skip(4).ToArray() : written)) throw new HidppError(5, "HID++ error 0x05");
            FakeHidpp.WriteFile(Files, address, written);
        }
        else if (fn == 0xC) fileBuffer.Skip(parameters[0] << 8 | parameters[1]).Take(16).ToArray().CopyTo(reply, 0);
        else if (fn == 9 && parameters[0] == 0x1B && parameters[1] == 0x08) LiveTag(parameters);
        else if (fn == 9)
        {
            if (!OnboardEntry.Read(Files[0x0000]).Any(entry => entry.Number == parameters[4] && entry.IsProfile))
                throw new HidppError(2, "HID++ error 0x02");
            RunningEntry = parameters[4];
            LiveTags.Clear();
        }
    }

    // Only the staged form, `1B 08 <tag> 02 00 <length BE16> <CRC32>`, the one G-Lite sends.
    void LiveTag(byte[] parameters)
    {
        uint checksum = (uint)(parameters[7] << 24 | parameters[8] << 16 | parameters[9] << 8 | parameters[10]);
        int length = parameters[5] << 8 | parameters[6];
        var data = fileBuffer.Take(length).ToArray();
        if (parameters[3] != 0x02 || parameters[4] != 0 || data.Length != length || G515Profile.Crc32(data) != checksum)
            throw new HidppError(5, "HID++ error 0x05");
        LiveTags[parameters[2]] = data;
    }

    protected override void Write(byte featureIndex, int fn, byte[] parameters) { Send(featureIndex, fn, parameters); }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (featureIndex == 0) { byte i; reply[0] = Index.TryGetValue(parameters[0] << 8 | parameters[1], out i) ? i : (byte)0; }
        else if (featureIndex == Index[0x4540]) reply[0] = Layout;
        else if (Files != null && featureIndex == Index[0x8101]) OnboardFile(fn, parameters, reply);
        else if (Index.ContainsKey(0x1B10) && featureIndex == Index[0x1B10]) FakeHidpp.Controls(ControlList, fn, parameters, reply);
        else if (Index.ContainsKey(0x1B08) && featureIndex == Index[0x1B08])
        {
            // fn 1 all zeros, as the G515 RAPID's report reads it.
            if (fn == 0) AnalogInfo.CopyTo(reply, 0);
            else if (fn == 2) RapidTrigger = parameters[0] == 1;
            else if (fn != 1) throw new HidppError(7, "invalid function");
        }
        else if (Index.ContainsKey(0x4523) && featureIndex == Index[0x4523] && fn == 0) GameBitmap = parameters.Take(16).ToArray();
        else if (Index.ContainsKey(0x4522) && featureIndex == Index[0x4522])
        {
            if (fn == 0) reply[0] = 0xFF;
            if (fn == 1) foreach (var usage in parameters.TakeWhile(usage => usage != 0)) GameKeys.Add(usage);
            if (fn == 2) foreach (var usage in parameters.TakeWhile(usage => usage != 0)) GameKeys.Remove(usage);
            if (fn == 3) GameKeys.Clear();
        }
        else if (Index.ContainsKey(0x8100) && featureIndex == Index[0x8100])
        {
            if (fn == 0) { ProfilesInfo.CopyTo(reply, 0); reply[5] = (byte)ButtonSlots; }
            if (fn == 1) Modes.Add(parameters[0]);
            if (fn == 2) reply[0] = Modes.Last();
            if (fn == 3) { Reloads++; Running = parameters[0] << 8 | parameters[1]; }
            // Off its onboard profiles (G HUB running), the G815 answers 0 (2026-11-21).
            if (fn == 4) reply[1] = Modes.Last() == 1 ? (byte)Running : (byte)0;
            if (fn == 5 && !Sectors.ContainsKey(parameters[0] << 8 | parameters[1])) throw new HidppError(2, "invalid argument");
            if (fn == 5)
                Sectors[parameters[0] << 8 | parameters[1]].Skip(parameters[2] << 8 | parameters[3]).Take(16).ToArray().CopyTo(reply, 0);
            if (fn == 6 && RefuseWrites) throw new HidppError(5, "HID++ error 0x05");
            if (fn == 6)
            {
                writeTo = parameters[0] << 8 | parameters[1]; writeLength = parameters[4] << 8 | parameters[5]; pending.Clear();
            }
            if (fn == 7) pending.AddRange(parameters.Take(16));
            if (fn == 7 && pending.Count == StopWriteAt)
            {
                StopWriteAt = -1;
                Sectors[writeTo] = pending.Concat(Enumerable.Repeat((byte)0xFF, writeLength)).Take(writeLength).ToArray();
                throw new TimeoutException("no answer");
            }
            if (fn == 8) Sectors[writeTo] = pending.Take(writeLength).ToArray();
        }
        else if (featureIndex == Index[0x8040])
        {
            if (fn == 1) { reply[0] = (byte)(Brightness >> 8); reply[1] = (byte)Brightness; }
            if (fn == 2) Brightness = parameters[0] << 8 | parameters[1];
        }
        else if (Index.ContainsKey(0x8060) && featureIndex == Index[0x8060])
        {
            // 1000, 500, 250 and 125 Hz; the setter is refused while a profile runs.
            if (fn == 2) throw new HidppError(2, "invalid argument");
            reply[0] = fn == 0 ? (byte)0x8B : Sectors[Running][0];
        }
        else if (featureIndex == Index[0x8071])
        {
            if (fn == 0 && parameters[0] == 0xFF)
            {
                reply[0] = 0xFF;
                reply[2] = (byte)Ids.Length;
                reply[3] = (byte)(NvCapabilities >> 8);
                reply[4] = (byte)NvCapabilities;
                return reply;
            }
            if (fn == 3)
            {
                int setting = parameters[1] << 8 | parameters[2];
                byte[] value;
                if ((NvCapabilities & setting) == 0 || !NvSettings.TryGetValue(setting, out value)) throw new HidppError(2, "invalid argument");
                if (parameters[0] == 1) NvSettings[setting] = value = parameters.Skip(3).Take(7).ToArray();
                reply[1] = parameters[1];
                reply[2] = parameters[2];
                value.CopyTo(reply, 3);
                return reply;
            }
            if (fn == 0 || fn == 1)
            {
                if (parameters[0] >= Ids.Length || parameters[1] >= Ids[parameters[0]].Length) throw new HidppError(2, "invalid argument");
                if (fn == 0) { reply[0] = parameters[0]; reply[1] = parameters[1]; reply[3] = Ids[parameters[0]][parameters[1]]; }
                else Live[parameters[0]] = parameters.Take(13).ToArray();
            }
            if (fn == 5 && parameters[0] == 1) Claimed = parameters[1];
            if (fn == 5) reply[1] = (byte)Claimed;
            if (fn == 8 && parameters[0] == 1) Power = parameters[1];
            if (fn == 8) reply[1] = (byte)Power;
            if (fn == 7 && parameters[0] == 1) IdleTimes = parameters.Skip(3).Take(4).ToArray();
            if (fn == 7) IdleTimes.CopyTo(reply, 3);
        }
        else if (Index.ContainsKey(0x8081) && featureIndex == Index[0x8081] && fn == 0)
        {
            reply[1] = parameters[1];
            for (int id = parameters[1] * 112; id < parameters[1] * 112 + 112; id++)
                if (id <= 0x6F || Bar.Contains(id) || (id >= 0xF2 && id <= 0xFE))
                    reply[2 + (id - parameters[1] * 112) / 8] |= (byte)(1 << ((id - parameters[1] * 112) % 8));
        }
        else if (!Index.ContainsValue(featureIndex)) throw new HidppError(2, "invalid argument");
        return reply;
    }
}

// A G600 with tulth/g600prog's defaults.json: mode 1 rainbow with the keypad as 1 to =, mode 2 white with the numeric keypad,
// mode 3 a green pulse with DPI buttons. 400, 1200, 2000 and 3200 DPI, 1000 Hz. Each report is the 154 bytes G600Mouse reads; a
// mode's write is kept.
class FakeG600 : Hidpp
{
    public int Mode, Level = 1;
    public readonly byte[][] Modes =
    {
        Report(0xF3, 0x000000, 2, 6, "010000020000030000040000050000170000000205140000"
            + "00001E00001F000020000021000022000023000024000025000026000027"+ "00002D00002E"),
        Report(0xF4, 0xFFFFFF, 0, 0, "010000020000030000040000050000170000000205140000"
            + "00005900005A00005B00005C00005D00005E00005F000060000061000062" + "000056000057"),
        Report(0xF5, 0x00FF00, 1, 4, "010000020000030000040000050000150000130000140000"
            + "00001E00001F000020000021000022000023" + "110000160000050000120000000008040000"),
    };

    public FakeG600() : base(false) { }

    static byte[] Report(byte id, int color, byte effect, byte duration, string buttons)
    {
        var report = new byte[G600Mouse.ReportLength];
        report[0] = id;
        report[1] = (byte)(color >> 16); report[2] = (byte)(color >> 8); report[3] = (byte)color;
        report[4] = effect;
        report[5] = duration;
        FakeHidpp.Hex("000802" + "08182840").CopyTo(report, 11);
        FakeHidpp.Hex(buttons).CopyTo(report, 31);
        report[91] = report[92] = report[93] = 0xFF;
        FakeHidpp.Hex("010000020000030000").CopyTo(report, 94);
        return report;
    }

    public override void Dispose() { }

    protected override byte[] ReadFeature(byte id)
    {
        Latency.Pause();
        var reply = new byte[G600Mouse.ReportLength];
        if (id == G600Mouse.ActiveReport) { reply[0] = id; reply[1] = (byte)(Mode << 4 | Level << 1); return reply; }
        if (id < G600Mouse.FirstModeReport || id >= G600Mouse.FirstModeReport + G600Mouse.ModeCount)
            throw new System.IO.IOException("Couldn't read feature report " + id.ToString("X2") + " (error 31)");
        Array.Copy(Modes[id - G600Mouse.FirstModeReport], reply, reply.Length);
        return reply;
    }

    protected override void WriteFeature(byte[] report)
    {
        Latency.Pause();
        if (report.Length != G600Mouse.ReportLength || report[0] < G600Mouse.FirstModeReport
            || report[0] >= G600Mouse.FirstModeReport + G600Mouse.ModeCount)
            throw new System.IO.IOException("Couldn't set feature report " + report[0].ToString("X2") + " (error 87)");
        Modes[report[0] - G600Mouse.FirstModeReport] = (byte[])report.Clone();
    }
}

// A G300: three profiles like those read in PeriHub's issue #16, green, blue and off; a DPI shift button on profile 2, Ctrl
// alone on profile 3's G7. Profile writes are kept, so a save reads back.
class FakeG300 : Hidpp
{
    public int Profile, Level = 1;
    public readonly byte[][] Profiles =
    {
        FakeHidpp.Hex("F302000284060A40" + "010000020000030000" + "0A00000B00000C0000" + "040000050000" + "0D0000"),
        FakeHidpp.Hex("F4040304880A0804" + "010000020000030000" + "0A00000B0000000106" + "040000050000" + "0E0000"),
        FakeHidpp.Hex("F500020204860A40" + "010000020000030000" + "0C00000D00000F0000" + "000100050000" + "040000"),
    };

    public FakeG300() : base(false) { }

    public override void Dispose() { }

    protected override byte[] ReadFeature(byte id)
    {
        Latency.Pause();
        if (id == G300Mouse.ActiveReport) return new byte[] { id, (byte)(Profile << 4 | Level << 1), 0, 0 };
        if (id < G300Mouse.FirstProfileReport || id >= G300Mouse.FirstProfileReport + G300Mouse.ProfileCount)
            throw new System.IO.IOException("Couldn't read feature report " + id.ToString("X2") + " (error 31)");
        return (byte[])Profiles[id - G300Mouse.FirstProfileReport].Clone();
    }

    protected override void WriteFeature(byte[] report)
    {
        Latency.Pause();
        if (report.Length != G300Mouse.ReportLength || report[0] < G300Mouse.FirstProfileReport
            || report[0] >= G300Mouse.FirstProfileReport + G300Mouse.ProfileCount)
            throw new System.IO.IOException("Couldn't set feature report " + report[0].ToString("X2") + " (error 87)");
        Profiles[report[0] - G300Mouse.FirstProfileReport] = (byte[])report.Clone();
    }
}

class FakeMouse : Hidpp
{
    public int Dpi = 1600, Stage = 2, Reloads, Rate = 1, ZoneCount = 2;
    public string Info = "0103010501081000ff0a04";
    public bool Wheel, Wide, HiddenLight;
    // 0x2202 fn 1 byte 2 and fn 4: a sensor with its own Y and a lift-off to set (bits 0 and 1); a G305 X SUPERLIGHT reads 0D and no list.
    public byte SensorBits = 0x03;
    // 0x2202 fn 2: 13 bytes a page, 100 to 32000 in steps of 50 unless set.
    public string[] WideDpiPages = { "0064e0327d000000" };
    // Profile writes answered with an error.
    public bool RefuseWrites;
    // 0x1300: its LEDs' info replies (the original G502's and the G Pro Wireless's, each with a DPI LED that keeps DpiLightMode), the
    // software control and the logo's state as set last.
    public string[] Leds;
    public byte DpiLightMode = 4;
    // 0x2230, on the original G502.
    public bool? AngleSnapping;
    public byte LedControl;
    public byte[] LogoState = FakeHidpp.Hex("02800000FF");
    public byte WheelMode;
    // 0x8100 fn 2: 1 onboard, 2 host (run from the PC, as G HUB leaves it).
    public byte Mode = 1;
    // The startup effect and the demo at startup (StartupEffect): advertised in 0x8070's nvCapabilities, or with Rgb on a 0x8071
    // at index 11 (the G203 LIGHTSYNC's lights are 0x8071, per lghub-linux); 1 on, 2 off, and the colours a set must send back as read.
    // That 0x8071 has one cluster with g203-led's effects, in its order (Off, Static, Cycle, Wave, Breathe; RgbEffects), and takes
    // fn 5 and fn 1 (Control, Cluster); with Strip, a 0x8081 at index 12 lists the first StripLeds LEDs from 0 (0 to 3, as the G203
    // LIGHTSYNC's report does), and takes their colours (LedColors, Frames).
    public bool LedStartup, Rgb, Strip;
    public int StripLeds = 4;
    public byte Control;
    public byte[] Cluster;
    public readonly Dictionary<int, int> LedColors = new Dictionary<int, int>();
    public int Frames;
    public byte[] RgbEffects = { 0x00, 0x01, 0x03, 0x04, 0x0A };
    public byte StartupState = 1, DemoState = 1, ShutdownState;
    public byte[] StartupColors = FakeHidpp.Hex("FF00000000FF");
    // 0x8071 fn 0's device info (bytes 3-4 the NV settings: 1 and 4 here), and a startup effect whose read answers error 01.
    public string RgbInfo = "FF000100050002";
    // 0x2201 fn 1: the DPI range, 100 to 25600 in steps of 50 unless set.
    public string DpiRange = "000064e0326400";
    public int ClusterCount = 1;
    public bool StartupUnreadable;
    // A SUPERSTRIKE's 0x1B0C at index 13: left and right click's records as fn 2 reads them, loaded from a profile's 0x26 with fn 3.
    public byte[][] AnalogButtons;

    byte[] PowerOn(int setting, byte[] parameters, bool set)
    {
        // The shutdown effect: set, but its read refused with error 01, as on a G705 (docs/reports/g705-409d-20261207-1222.txt).
        if (setting == StartupEffect.Shutdown)
        {
            if (!set) throw new HidppError(1, "HID++ error 0x01");
            ShutdownState = parameters[0];
            return new[] { ShutdownState }.Concat(new byte[6]).ToArray();
        }
        if (setting != StartupEffect.Effect && setting != StartupEffect.Demo) throw new HidppError(2, "HID++ error 0x02");
        if (set && setting == StartupEffect.Effect) StartupState = parameters[0];
        if (set && setting == StartupEffect.Demo) DemoState = parameters[0];
        if (set && setting == StartupEffect.Effect && parameters.Length > 1) StartupColors = parameters.Skip(1).Take(6).ToArray();
        return new[] { setting == StartupEffect.Effect ? StartupState : DemoState }
            .Concat(setting == StartupEffect.Effect ? StartupColors : new byte[6]).ToArray();
    }
    public readonly byte[][] Zones = { new byte[12], new byte[12] };
    public readonly Dictionary<int, byte[]> Sectors = new Dictionary<int, byte[]>();
    static readonly byte[] Ids = { 0x00, 0x01, 0x03, 0x0A };
    List<byte> pending = new List<byte>();
    int writeTo, writeLength, current = 1;

    public FakeMouse() : this(false) { }

    public FakeMouse(bool fresh, bool wired = false) : base(false, (byte)(wired ? 0xFF : 1))
    {
        var rom = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        rom[0] = 1; rom[1] = 2; rom[2] = 2;
        var stages = new[] { 400, 800, 1600, 3200, 6400 };
        for (int i = 0; i < 5; i++) { rom[3 + 2 * i] = (byte)stages[i]; rom[4 + 2 * i] = (byte)(stages[i] >> 8); }
        var cycle = FakeHidpp.Hex("0300000000001f40000000");
        cycle.CopyTo(rom, 0xD0);
        cycle.CopyTo(rom, 0xDB);
        var user = (byte[])rom.Clone();
        Encoding.Unicode.GetBytes("Default").CopyTo(user, 0xA0);
        int crc = MouseProtocol.Crc(user, 253);
        user[253] = (byte)(crc >> 8);
        user[254] = (byte)crc;
        Sectors[0x0101] = rom;
        Sectors[0x0001] = user;
        Sectors[0x0000] = FakeHidpp.Hex("00010100").Concat(Enumerable.Repeat((byte)0xFF, 251)).ToArray();
        if (!fresh) return;
        Sectors.Remove(0x0000);
        Sectors.Remove(0x0001);
        current = 0x0101;
    }

    public static FakeMouse G502()
    {
        var mouse = new FakeMouse { Info = "01030105010B1000ff0a04", Wheel = true };
        var bindings = new[]
        {
            "80010001", "80010002", "80010004", "80010008", "80010010",
            "90070000", "90040000", "90030000", "90080000", "90020000", "90010000"
        };
        foreach (var sector in new[] { 0x0001, 0x0101 })
        {
            var profile = mouse.Sectors[sector];
            for (int i = 0; i < bindings.Length; i++) FakeHidpp.Hex(bindings[i]).CopyTo(profile, 0x20 + 4 * i);
        }
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        return mouse;
    }

    // A G502 HERO that has only run its factory profile: the 0x8100 fn 0 reply, the factory bindings (specials end FF FF)
    // and the directory of zeros are from g502-hub's docs/protocol.md and Solaar #2313.
    public static FakeMouse Hero()
    {
        var mouse = new FakeMouse(true) { Info = "01020105050B1000FF0A01" };
        var bindings = new[]
        {
            "80010001", "80010002", "80010004", "80010008", "80010010",
            "9007FFFF", "9004FFFF", "9003FFFF", "900AFFFF", "9002FFFF", "9001FFFF"
        };
        for (int i = 0; i < bindings.Length; i++) FakeHidpp.Hex(bindings[i]).CopyTo(mouse.Sectors[0x0101], 0x20 + 4 * i);
        mouse.Sectors[0x0000] = new byte[255];
        return mouse;
    }

    // A profile turned off in the directory, which a G Pro Wireless refuses to run.
    bool Off(int sector)
    {
        var directory = Sectors.ContainsKey(0x0000) ? Sectors[0x0000] : new byte[0];
        for (int i = 0; 4 * i + 3 < directory.Length && directory[4 * i] != 0xFF; i++)
            if ((directory[4 * i] << 8 | directory[4 * i + 1]) == sector) return directory[4 * i + 2] == 0;
        return false;
    }

    public static FakeMouse For(FoundDevice found)
    {
        return found.Models.Contains("C08B") ? Hero()
            : found.IsOriginalG502 ? ProteusCore()
            : found.WirelessId == 0x407F ? G502()
            : found.WirelessId == 0x4074 ? G305()
            : found.WirelessId == 0x4079 ? ProWireless()
            : found.WirelessId == 0x4093 ? Superlight()
            : found.IsG502XPlus ? G502XPlus(found.Index == 0xFF)
            : found.WirelessId == 0x409D ? G705()
            : found.WirelessId == 0x4085 ? G604()
            : found.WirelessId == 0x4087 ? G903Hero()
            : found.WirelessId == 0x4067 ? G903()
            : found.WirelessId == 0x4070 ? G703()
            : found.Models.Contains("C084") ? G203()
            : found.Models.Contains("C092") ? G203Lightsync()
            : new FakeMouse();
    }

    // The G203s, for their power-on settings (docs/startup-effect.md): the first one (C084) with its light on 0x8070, not read yet,
    // advertising the startup effect and the demo at startup. The LIGHTSYNC (C092) as its report has it
    // (docs/reports/g203lightsync-c092.txt): lights on 0x8071 only, the startup effect, which it refuses to read, and the demo, its
    // cluster's seven effects and four LEDs, profile format 4 with the directory, profile and factory profile as read (its lighting
    // Off, the factory's a colour wave) and the live DPI at the fifth stage. The rest is the default fake's.
    public static FakeMouse G203() { return new FakeMouse { ZoneCount = 1, LedStartup = true }; }

    public static FakeMouse G203Lightsync()
    {
        var mouse = new FakeMouse
        {
            ZoneCount = 0, Rgb = true, Strip = true, RgbInfo = "FF000100030004", StartupUnreadable = true,
            RgbEffects = new byte[] { 0x00, 0x01, 0x03, 0x04, 0x0A, 0x0D, 0x0E }, Info = "0104010101061000FF0A01",
            Dpi = 3200, Stage = 4
        };
        mouse.Sectors[0x0000] = FakeHidpp.Hex(
            "000101FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF68CE");
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "010400900120034006B80B800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048000000080000000" +
            "80000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C0054000000000000000000" +
            "0000000000000000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFF0000000000000000000000008622");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "010100900120034006800C0000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "9005FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "040000000000004001001F040000000000004001001F00FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        return mouse;
    }

    // An original G903 (4067), from a report (docs/reports/g903-4067.txt): its 0x8100 fn 0 reply (format 3, 12 buttons, 256-byte
    // sectors), G HUB's directory (profile 1 on, 2 to 5 off), its five profiles and the factory one as read, and two 0x8070 zones
    // with Off, Static, Cycle and Breathe. Its startup effect and demo at power-on (nvCapabilities 0003) aren't modelled.
    public static FakeMouse G903()
    {
        var mouse = new FakeMouse { Info = "01030105010C1001000A04", Dpi = 6400, Stage = 4 };
        mouse.Sectors[0x0000] = FakeHidpp.Hex(
            "0001010000020000000300000004000000050000FFFF0000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFD2AA");
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "0101009001EE024006800C0019FFFFFFFF000800FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001080010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500072006F00660069006C00200031000000000000000000000000000000000000000000000000000000000000000000" +
            "0300000000001F406400000300000000001F40640000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF497");
        mouse.Sectors[0x0002] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF000300FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001080010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500072006F00660069006C00200032000000000000000000000000000000000000000000000000000000000000000000" +
            "0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF6CBA");
        mouse.Sectors[0x0003] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF000300FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001080010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500072006F00660069006C00200033000000000000000000000000000000000000000000000000000000000000000000" +
            "0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF338D");
        mouse.Sectors[0x0004] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF000300FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001080010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500072006F00660069006C00200034000000000000000000000000000000000000000000000000000000000000000000" +
            "0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFBE29");
        mouse.Sectors[0x0005] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF000300FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "80010004800100088001001080010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500072006F00660069006C00200035000000000000000000000000000000000000000000000000000000000000000000" +
            "0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFE11E");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010" +
            "80010008800100109004FFFF9003FFFF9001FFFF9002FFFF900AFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        return mouse;
    }

    // A G703, from Solaar's dump (G703 Wired-Wireless Gaming Mouse 4070): 1600 DPI, angle snapping, no wheel feature. Profile format 3,
    // as OpenMouse saved on one, with two 0x8070 zones (docs/research/more-references.md). No report has its fn 0 reply nor its
    // bindings: six buttons, bound as a G305's, are a guess, and the rest is the default fake's.
    public static FakeMouse G703()
    {
        var mouse = new FakeMouse { Info = "01030105010610" + "00FF0A04", AngleSnapping = false };
        foreach (var sector in new[] { 0x0001, 0x0101 })
        {
            FakeHidpp.Hex("800100018001000280010004800100088001001090050000").CopyTo(mouse.Sectors[sector], 0x20);
            mouse.Sectors[sector][MouseProtocol.AngleSnappingAt] = 0;
        }
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        return mouse;
    }

    // A G903 HERO, from Solaar's dump (G903 LIGHTSPEED Wireless Gaming Mouse 4087) and its 0x8100 fn 0 reply (shefben's
    // open_logitech_GHUB, PeriHub #115): profile format 4, 12 buttons, lights on 0x8071 only, the wheel on 0x2121. Two clusters, as the
    // original G903 has two 0x8070 zones (docs/reports/g903-4067.txt), is a guess: no report has its 0x8071 info, nor its factory
    // bindings, so only the first five buttons are bound. The rest is the default fake's.
    public static FakeMouse G903Hero()
    {
        var mouse = new FakeMouse
        {
            Info = "01040105010C1000FF0A04", Wheel = true, ZoneCount = 0, Rgb = true, ClusterCount = 2,
            RgbInfo = "FF0002000100", Dpi = 6400, Stage = 4
        };
        foreach (var sector in new[] { 0x0001, 0x0101 })
            FakeHidpp.Hex("8001000180010002800100048001000880010010").CopyTo(mouse.Sectors[sector], 0x20);
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        return mouse;
    }

    // A G502 X PLUS, from its report (docs/reports/g502xplus-4099-20261205-1415.txt): profile format 5, G HUB's directory of five
    // profiles (1 and 2 on), profile 1 with its user's bindings and its light Off, 2 to 5 and the factory copies 0x0101 and 0x0102 with
    // the factory light (effects 0x0F and 0x10, flags 03), the timeouts set only in the factory profiles, a 0x8071 cluster with Off,
    // Static, Breathe and Cycle, and a 0x8081 with LEDs 0 to 8. Its slots for light effects as g502x-onboard-rgb found them: two used,
    // four empty, then Logitech's four.
    public static FakeMouse G502XPlus(bool wired = false)
    {
        var mouse = new FakeMouse(false, wired)
        {
            StoredEffects = new[]
            {
                new StoredEffect(136, "First"), new StoredEffect(576, "Second"), new StoredEffect(), new StoredEffect(), new StoredEffect(),
                new StoredEffect(), new StoredEffect(1, ""), new StoredEffect(1, ""), new StoredEffect(1, ""), new StoredEffect(1, "")
            },
            Info = "01050105020B1000FF0A04", Wheel = true, ZoneCount = 0, Dpi = 1600, Stage = 2, Rgb = true, Strip = true, StripLeds = 9,
            RgbInfo = "FF000100010004", RgbEffects = new byte[] { 0x00, 0x01, 0x0A, 0x03 }, StartupState = 2
        };
        mouse.Sectors[0x0000] = FakeHidpp.Hex(
            "000101FF000201FF000300FF000400FF000500FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8232");
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "0202002003B00440066009B80BFFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000890070000" +
            "8001001090010000900200008002032980020028800300CD9010000090110000FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "8001000480010008900700008001001090010000900200008002032980020028800300CD9010000090110000FFFFFFFFFFFFFFFF" +
            "FFFFFFFF500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C0054000000000000000000" +
            "000000000000000000000000000000000000000000001000000000000020640000000000000000000000000002DA32");
        mouse.Sectors[0x0002] = FakeHidpp.Hex(
            "0202002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C0180010001800100028001000480010008900B0000" +
            "800100109001000090020000900A000090030000900400009010000090110000FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "8002011780010008FFFFFFFF800100108002032B8002012B800201278002011D8002011B800300EA800300E9FFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "0F000000000000006400000F0000000000000064000010000000000000006400001000000000000000640000030B6E");
        mouse.Sectors[0x0003] = FakeHidpp.Hex(
            "0102002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C018001000180010002800100048001000890070000" +
            "800100109001000090020000900A00009003000090040000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "0F000000000000006400000F00000000000000640000100000000000000064000010000000000000006400000394FB");
        mouse.Sectors[0x0100] = FakeHidpp.Hex(
            "010101FF010201FFFFFF5247425F5630303030000070030000D00300003004000090040000F00400005005000080050000E00500" +
            "00A0060000600700001003000070030000D00300003004000090040000F00400005005000080050000E0050000A0060084030000" +
            "85030000860300008703000088030000890300008A0300008B0300008C0300008D0300005247425F563030303000000102030405" +
            "0600000009000000D007000000000000C5C9010000000000E5C90100000000000338FDD870474D504D32372E30305F4230303136" +
            "00000000DDBD0100F40100000000000000000000000000008C190020206A02000100010381000000D4010020010000");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "0102002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C018001000180010002800100048001000890070000" +
            "800100109001000090020000900A00009003000090040000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "0F000000000000006400000F000000000000006400001000000000000000640000100000000000000064000003FFFF");
        mouse.Sectors[0x0102] = FakeHidpp.Hex(
            "0202002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C0180010001800100028001000480010008900B0000" +
            "800100109001000090020000900A000090030000900400009010000090110000FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002" +
            "8002011780010008FFFFFFFF800100108002032B8002012B800201278002011D8002011B800300EA800300E9FFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "0F000000000000006400000F000000000000006400001000000000000000640000100000000000000064000003FFFF");
        foreach (var sector in new[] { 0x0004, 0x0005 }) mouse.Sectors[sector] = (byte[])mouse.Sectors[0x0003].Clone();
        return mouse;
    }

    // A G705, from its report (docs/reports/g705-409d-20261207-1222.txt): profile format 5, the directory with profile 1 on, the profile
    // and the factory one alike (six buttons: Back, Forward and DPI cycle on the thumb and behind the wheel; 800, 1600 and 3200, the
    // second the default; the timeouts 60 and 300; the factory light, effects 0x18 and 0x19 with flags 03), 0x8071 with one cluster
    // (Off, Static, Breathe and the smooth Cycle 0x15), its startup effect on and the demo off, a 0x8081 with LEDs 0 to 3, and DPI
    // from 100 to 8200 in steps of 50.
    public static FakeMouse G705()
    {
        var mouse = new FakeMouse
        {
            Info = "0105010101061000FF0A04", ZoneCount = 0, Dpi = 1600, Stage = 1, Rgb = true, Strip = true,
            RgbInfo = "FF00010063000405", RgbEffects = new byte[] { 0x00, 0x01, 0x0A, 0x15 }, StartupColors = FakeHidpp.Hex("FF8DAA8BE4E9"),
            DemoState = 2, DpiRange = "000064E0322008"
        };
        mouse.Sectors[0x0000] = FakeHidpp.Hex(
            "000101FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF68CE");
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "01000020034006800C00000000FFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C018001000180010002800100048001000880010010" +
            "9005FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "1800000000000000000000FFFFFFFFFFFFFFFFFFFFFF1900000000000000000000FFFFFFFFFFFFFFFFFFFFFF03F65F");
        mouse.Sectors[0x0100] = FakeHidpp.Hex(
            "010101FF010201FFFFFF5247425F563030303000000000005006000000000000000000000000000000000000C005000000000000" +
            "000000000000000000000084030000850300008603000087030000990300005247425F5630303030000001020304050700000009" +
            "000000DC0500000A000000090E0300000000005D0E03000000000000000000000000000338FDD870474D504D32382E30305F4230" +
            "3031320000000061F70200F4010000000000000000000000000000604F002018EC03000100010381000000803100200100000001" +
            "020000804F00203CE0030034E003007C6100208DF702008C3100200CF003007C4F002001000000884F002001000000");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "01000020034006800C00000000FFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C018001000180010002800100048001000880010010" +
            "9005FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "1800000000000000000000FFFFFFFFFFFFFFFFFFFFFF1900000000000000000000FFFFFFFFFFFFFFFFFFFFFF03FFFF");
        return mouse;
    }

    public static FakeMouse G305()
    {
        var mouse = new FakeMouse(true) { ZoneCount = 1, Info = "0103010101060600ff0a02", Dpi = 800, Stage = 1 };
        mouse.Sectors[0x0101] = FakeHidpp.Hex("010100900120034006800C0000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF800100018001000280010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        return mouse;
    }

    // A G Pro Wireless as G HUB left it: five profiles in the directory, only the first on, 2 to 5 G HUB's defaults. The 0x8100 fn 0
    // reply, the directory, the profiles and the factory profile are from docs/reports/gprowireless-4079.txt.
    public static FakeMouse ProWireless()
    {
        var mouse = new FakeMouse { Info = "0103010501081000FF0A04", Dpi = 2000, Stage = 2,
            Leds = new[] { "000103000300", "010203000307", "020303000300" } };
        mouse.Sectors[0x0000] = FakeHidpp.Hex("000101FF000200FF000300FF000400FF000500FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF4037");
        mouse.Sectors[0x0001] = FakeHidpp.Hex("01020090012003D007800C0019FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900500008001000880010010FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF440065006600610075006C00740000000000000000000000000000000000000000000000000000000000000000000000017F7F7F00000000000000017F7F7F00000000000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF30BA");
        for (int sector = 2; sector <= 5; sector++)
            mouse.Sectors[sector] = FakeHidpp.Hex("010100900120034006800C0019FFFFFFFF000100FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900500008001000880010010FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900500008001000880010010FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFAE6E");
        mouse.Sectors[0x0101] = FakeHidpp.Hex("010100900120034006800C0019FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900500008001000880010010FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0300000000001F400000000300000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        // The macro G HUB saved on the wheel click, a tap of A, with the copy it makes for the G-shift layer at 0x0A
        // (docs/reports/gprowireless-4079-20261211-1604.txt).
        FakeHidpp.Hex("00060000").CopyTo(mouse.Sectors[0x0001], 0x28);
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        mouse.Sectors[0x0006] = FakeHidpp.Hex("430004400032440004FF430004400032440004FF").Concat(Enumerable.Repeat((byte)0xFF, 235)).ToArray();
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0006]);
        // The other sectors of its 16 unused, all FF.
        for (int sector = 7; sector < 16; sector++) mouse.Sectors[sector] = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        return mouse;
    }

    // The original G502 (Proteus Core, C07D), wired: profile format 1, three profiles of 256 bytes, 11 buttons and no 0x8070 (its
    // lights are 0x1300). The 0x8100 fn 0 reply, the directory, the three profiles and their factory copies are from
    // docs/reports/g502-c07d.txt.
    public static FakeMouse ProteusCore()
    {
        var mouse = new FakeMouse { Info = "01010103030B1001000A01", ZoneCount = 0, Dpi = 2400, Stage = 1,
            Leds = new[] { "000203000307", "010303000300", "020401008000" }, AngleSnapping = false };
        mouse.Sectors[0x0000] = FakeHidpp.Hex("000101000002010000030100FFFF0000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFDA84");
        mouse.Sectors[0x0001] = FakeHidpp.Hex("010100B0046009800C00190000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF500072006F00660069006C00200031000000000000000000000000000000000000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFC775");
        mouse.Sectors[0x0002] = FakeHidpp.Hex("01020090012003400660090000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF500072006F00660069006C00200032000000000000000000000000000000000000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFD6F");
        mouse.Sectors[0x0003] = FakeHidpp.Hex("010000EE1B60220A288E2B0000FFFFFFFF000400FFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900BFFFF8002010680020119900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800201178002013D80020317FFFFFFFF8002011B8002011D800201278002012B8002032BFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF500072006F00660069006C00200033000000000000000000000000000000000000000000000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF5E7E");
        mouse.Sectors[0x0101] = FakeHidpp.Hex("010100B0046009800C00190000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        mouse.Sectors[0x0102] = FakeHidpp.Hex("01020090012003400660090000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100109007FFFF9004FFFF9003FFFF900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        mouse.Sectors[0x0103] = FakeHidpp.Hex("02000060090000000000000000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010900BFFFF8002010680020119900AFFFF9002FFFF9001FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800201178002013D80020317FFFFFFFF8002011B8002011D800201278002012B8002032BFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        return mouse;
    }

    // An original PRO X SUPERLIGHT, from a report (docs/reports/proxsuperlight-4093.txt): its 0x8100 fn 0 reply, G HUB's directory
    // of five profiles, all on, profile 1 with four stages and keys on the side buttons (7 and L), profiles 2 to 5 as the factory
    // one with a CRC, the factory one without, and a hidden 0x8070.
    public static FakeMouse Superlight()
    {
        var mouse = new FakeMouse { Info = "0104010501051000ff0a04", HiddenLight = true, ZoneCount = 1, Dpi = 800, Stage = 2 };
        var directory = FakeHidpp.Hex("000101FF000201FF000301FF000401FF000501FF").Concat(Enumerable.Repeat((byte)0xFF, 235)).ToArray();
        MouseProtocol.WriteChecksum(directory);
        mouse.Sectors[0x0000] = directory;
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "010200900158022003E8030000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF800100018001000280010004800200248002000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF800100018001000280010004800200248002000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C00540000000000000000000000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF29AF");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "010100900120034006800C0019FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF8001000180010002800100048001000880010010FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        for (int sector = 2; sector <= 5; sector++)
        {
            mouse.Sectors[sector] = (byte[])mouse.Sectors[0x0101].Clone();
            MouseProtocol.WriteChecksum(mouse.Sectors[sector]);
        }
        return mouse;
    }

    // A G604, from a report (docs/reports/g604-4085.txt): its 0x8100 fn 0 reply (format 3, 16 buttons), the directory as read
    // (profiles 1 and 2 on, 3 to 5 off), G HUB's profiles 1 and 2 (keys on the thumb buttons, stages 1000, 2000 and 3000), profiles 3
    // to 5 as the factory one with a CRC, the factory one without, and the wheel. Running profile 1 at its default stage, 2000.
    public static FakeMouse G604()
    {
        var mouse = new FakeMouse { Info = "0103010501101000FF0A04", Wheel = true, ZoneCount = 1, LedStartup = true, Dpi = 2000, Stage = 1 };
        var directory = FakeHidpp.Hex("00010100000201FF000300FF000400FF000500FF").Concat(Enumerable.Repeat((byte)0xFF, 235)).ToArray();
        MouseProtocol.WriteChecksum(directory);
        mouse.Sectors[0x0000] = directory;
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "010101E803D007B80B00000000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100108002005E8002005F800200608002006180020056800200578002000C8002001090100000901100009000000080010001800100028001000480010008800100108002005E8002005F800200608002006180020056800200578002000C80020010901000009011000090000000500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C00540000000000000000000000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF273D");
        mouse.Sectors[0x0002] = FakeHidpp.Hex(
            "010001E803D007B80B00000000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF80010001800100028001000480010008800100108002004A8002004E8002004B8002004D8002004C80020049900100009002000090100000901100009000000080010001800100028001000480010008800100108002004A8002004E8002004B8002004D8002004C8002004990010000900200009010000090110000900000004E00650077002000500072006F00660069006C00650000000000000000000000000000000000000000000000000000000000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF2133");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "010100900120034006800C0000FFFFFFFF00FFFFFFFFFFFFFFFFFFFFFFFFFFFF800100018001000280010004900700008001000880010010800200208002001F8002001E900400009003000090010000900200009010000090110000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF0000000000001F400000000000000000001F40000000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        for (int sector = 3; sector <= 5; sector++)
        {
            mouse.Sectors[sector] = (byte[])mouse.Sectors[0x0101].Clone();
            MouseProtocol.WriteChecksum(mouse.Sectors[sector]);
        }
        return mouse;
    }

    // A PRO X SUPERLIGHT 2: Featherweight's 0x8100 fn 0 reply (format 7, 255-byte sectors, 5 buttons), docs/newer-mice.md.
    public static FakeMouse ProX2() { return Wider("0107010501051000ff0a04", "80010001800100028001000480010008" + "80010010"); }

    // A PRO X 2 DEX, the same format; the thumb buttons swapped to show the bindings come from the profile, and the timeouts one read
    // (60 and 300 s, PeriHub #32).
    public static FakeMouse Dex()
    {
        var mouse = Wider("0107010501051000ff0a04", "80010001800100028001000480010010" + "80010008");
        foreach (int sector in new[] { 0x0001, 0x0101 }) FakeHidpp.Hex("3C002C01").CopyTo(mouse.Sectors[sector], MouseProtocol.WideTimeoutsAt);
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        return mouse;
    }

    // A G305 X SUPERLIGHT (docs/reports/g305xsuperlight-40bb.txt): profile format 7, lights on 0x8071 only, one cluster with the
    // report's six effects. The directory lists five profiles, 3 to 5 off; P1 is the profile G HUB left (a Static at 0xD0, half
    // its colour at 0xE6) and P2 to P5 copies of the factory profile, as read.
    public static FakeMouse G305XSuperlight()
    {
        var mouse = new FakeMouse
        {
            // The report's two pages; it has none past 10000.
            WideDpiPages = new[] { "0064E00100C8E00201F4E00503", "E8E00A07D0E0141388E0322710" },
            Wide = true, SensorBits = 0x0D, ZoneCount = 0, Rgb = true, RgbInfo = "FF0001000100", RgbEffects = new byte[] { 0x00, 0x01, 0x0A, 0x15, 0x18, 0x19 },
            Info = "01070105010610" + "00FF0A04", Dpi = 800, Stage = 0, Rate = 3
        };
        mouse.Sectors[0x0000] = FakeHidpp.Hex(
            "000101FF000201FF000300FF000400FF000500FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF8232");
        mouse.Sectors[0x0001] = FakeHidpp.Hex(
            "030300002003200300B004B0040040064006000000000000000000000000000000FF00FFFF00FFFFFFFFFFFF3C002C0180010001" +
            "8001000280010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFF800100018001000280010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF500052004F00460049004C0045005F004E0041004D0045005F00440045004600410055004C0054000000000000000000" +
            "010BC7FD0200000000000000000000000000000000000105637E020000000000000000000000000000000000008BD1");
        mouse.Sectors[0x0002] = FakeHidpp.Hex(
            "030300002003200300B004B0040040064006006009600900800C800C0000000000FF00FFFFFFFFFFFFFFFFFF3C002C0180010001" +
            "8001000280010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "183FE1FFFEABFD1B586400000000000000000000000019FEABFD0000000FA06400000000000000000000000000C103");
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "030300002003200300B004B0040040064006006009600900800C800C0000000000FF00FFFFFFFFFFFFFFFFFF3C002C0180010001" +
            "8001000280010004800100088001001090050000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "183FE1FFFEABFD1B586400000000000000000000000019FEABFD0000000FA06400000000000000000000000000FFFF");
        foreach (var sector in new[] { 0x0003, 0x0004, 0x0005 }) mouse.Sectors[sector] = (byte[])mouse.Sectors[0x0002].Clone();
        Unused(mouse, 6);
        return mouse;
    }

    // A PRO X2 SUPERSTRIKE: format 8 (0x8100 fn 0 as docs/superstrike.md gives it), 0x1B0C's limits as read on one (actuation 10, rapid
    // trigger and haptics 5). Its profile sets actuation 3, rapid trigger 2 on and haptics 3 on both clicks; the factory profile 5,
    // 2 off and 3, superstrike-studio's factory default. The directory as xatuke read one: five profiles, only the first on; 2 to 5
    // copies of the factory profile with a CRC.
    public static FakeMouse Superstrike()
    {
        var mouse = Wider("0108010501051000ff0a04", "80010001800100028001000480010008" + "80010010");
        FakeHidpp.Hex("0C090C0C090C").CopyTo(mouse.Sectors[0x0001], MouseProtocol.AnalogButtonsAt);
        FakeHidpp.Hex("14080C14080C").CopyTo(mouse.Sectors[0x0101], MouseProtocol.AnalogButtonsAt);
        MouseProtocol.WriteChecksum(mouse.Sectors[0x0001]);
        var directory = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        FakeHidpp.Hex("000101FF000200FF000300FF000400FF000500FF").CopyTo(directory, 0);
        MouseProtocol.WriteChecksum(directory);
        mouse.Sectors[0x0000] = directory;
        for (int sector = 2; sector <= 5; sector++)
        {
            mouse.Sectors[sector] = (byte[])mouse.Sectors[0x0101].Clone();
            MouseProtocol.WriteChecksum(mouse.Sectors[sector]);
        }
        mouse.AnalogButtons = new[] { FakeHidpp.Hex("0C090C"), FakeHidpp.Hex("0C090C") };
        return mouse;
    }

    // A G502 X LIGHTSPEED after its firmware update (MPM 30.01, build 0019), running a factory profile: 0x8100 fn 0, the DPI list,
    // the user directory never written and its two factory profiles as read from a real one (g502-hub #29).
    public static FakeMouse G502XUpdated()
    {
        var mouse = new FakeMouse
        {
            Wide = true, SensorBits = 0x0D, ZoneCount = 0, Info = "010A0105020B1000FF0A04", Dpi = 1600, Stage = 2, Rate = 3, Wheel = true,
            WideDpiPages = new[] { "0064E00100C8E00201F4E00503", "E8E00A07D0E0141388E0322710", "E0644E20E07D7D00E0C8ABE000", "00" }
        };
        mouse.Sectors.Clear();
        mouse.Sectors[0x0000] = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        mouse.Sectors[0x0101] = FakeHidpp.Hex(
            "0102002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C0180010001800100028001000480010008900700" +
            "00800100109001000090020000900A00009003000090040000FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF0F000000000000006400000F0000000000000064000010000000000000006400001000000000000000640000000000");
        mouse.Sectors[0x0102] = FakeHidpp.Hex(
            "0202002003B00440066009800CFFFFFFFF00FFFFFFFFFFFFFFFFFFFF3C002C0180010001800100028001000480010008900B00" +
            "00800100109001000090020000900A000090030000900400009010000090110000FFFFFFFFFFFFFFFFFFFFFFFF800100018001" +
            "00028002011780010008FFFFFFFF800100108002032B8002012B800201278002011D8002011B800300EA800300E9FFFFFFFFFF" +
            "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF" +
            "FFFFFFFF0F000000000000006400000F0000000000000064000010000000000000006400001000000000000000640000000000");
        mouse.current = 0x0101;
        return mouse;
    }

    static FakeMouse Wider(string info, string buttons)
    {
        var mouse = new FakeMouse { Wide = true, ZoneCount = 0, Info = info, Dpi = 800, Stage = 1, Rate = 3 };
        var profile = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        FakeHidpp.Hex("03030100" + "9001900102" + "2003200302" + "4006400602" + "800C800C02" + "0000000000").CopyTo(profile, 0);
        FakeHidpp.Hex(buttons).CopyTo(profile, 0x30);
        MouseProtocol.WriteChecksum(profile);
        mouse.Sectors[0x0001] = profile;
        mouse.Sectors[0x0101] = (byte[])profile.Clone();
        Unused(mouse, 2);
        return mouse;
    }

    // The sectors from first to 000F, all FF, as a G305 X SUPERLIGHT reads its unused ones (docs/reports/g305xsuperlight-40bb.txt).
    static void Unused(FakeMouse mouse, int first)
    {
        for (int sector = first; sector <= 0x0F; sector++) mouse.Sectors[sector] = Enumerable.Repeat((byte)0xFF, 255).ToArray();
    }

    // Profile format 10 (G502XUpdated): format 1's stages, and no DPI set live, a stage's neither.
    bool Updated { get { return Info.StartsWith("010A", StringComparison.OrdinalIgnoreCase); } }

    int[] Stages
    {
        get { return Wide && !Updated ? MouseProtocol.WideStages(Sectors[current], new[] { 100, 32000 }) : MouseProtocol.StagesOf(Sectors[current]); }
    }

    // The DPI button under the wheel: the next stage, as the mouse does on its own before it sends 0x8100 event fn 1.
    public void PressDpiButton() { Stage = (Math.Max(0, Stage) + 1) % Stages.Length; Dpi = Stages[Stage]; }

    public override void Dispose() { }

    protected override void Write(byte featureIndex, int fn, byte[] parameters) { Send(featureIndex, fn, parameters); }

    public class StoredEffect
    {
        public bool Used;
        public int Frames = 0xFFFF;
        public byte[] Name = Enumerable.Repeat((byte)0xFF, 32).ToArray(), Id = Enumerable.Repeat((byte)0xFF, 16).ToArray(), Commands;

        public StoredEffect() { }

        public StoredEffect(int frames, string name)
        {
            Used = true;
            Frames = frames;
            Name = Encoding.ASCII.GetBytes(name.PadRight(32, '\0'));
            Id = Enumerable.Repeat((byte)0x55, 16).ToArray();
        }
    }

    // The custom effects kept on the mouse, null on one without; with them it lists its firmware entities (0x0003), the two of its
    // firmware first, and takes uploads (0x00D0).
    public StoredEffect[] StoredEffects;
    // The packet its upload stops at with an error, or without an answer, or -1. What a cut upload leaves in the slot isn't known: here
    // its old name and frames.
    public int FailsAtPacket = -1, SilentAtPacket = -1;
    // What was opened besides a slot of the user's: firmware, or Logitech's effects.
    public bool WroteElsewhere;
    int uploadSlot = -1, uploadPacket;
    readonly List<byte> uploaded = new List<byte>();

    byte[] StoredEffectPage(int slot, int page)
    {
        if (StoredEffects == null || slot >= StoredEffects.Length) throw new HidppError(2, "HID++ error 0x02");
        var effect = StoredEffects[slot];
        bool empty = effect.Frames == 0xFFFF;
        var data = page == 0 ? new[] { (byte)(effect.Used ? 1 : 0), (byte)(effect.Frames >> 8), (byte)effect.Frames }
            : page == 1 ? empty ? Enumerable.Repeat((byte)0xFF, 7).ToArray() : new byte[] { 0, 0, (byte)(effect.Frames >> 8), (byte)effect.Frames, 0, 32, 100 }
            : page < 4 ? effect.Id.Skip(11 * (page - 2)).Take(11).ToArray() : effect.Name.Skip(11 * (page - 4)).Take(11).ToArray();
        return new byte[] { 0xFF, 0x01, 0x01, 0x00, 0x00 }.Concat(data).Concat(new byte[11 - data.Length]).ToArray();
    }

    // 0x00D0 as g502x-onboard-rgb saw it: opening answers 3, then an event; a packet out of turn is refused; the slot is marked unused
    // until its last packet.
    byte[] Upload(int fn, byte[] parameters)
    {
        if (fn == 4)
        {
            if (parameters[0] < 2 || parameters[0] > 7 || parameters[1] != 1 || Encoding.ASCII.GetString(parameters, 2, 9) != "RGB_V0000")
            {
                WroteElsewhere = true;
                throw new HidppError(2, "HID++ error 0x02");
            }
            uploadSlot = parameters[0] - 2;
            uploadPacket = 0;
            uploaded.Clear();
            StoredEffects[uploadSlot].Used = false;
            return new byte[] { 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        }
        uploadPacket++;
        if (uploadPacket == SilentAtPacket) throw new TimeoutException("The device didn't answer. Is it on?");
        if (uploadSlot < 0 || fn != uploadPacket % 4 || uploadPacket == FailsAtPacket) { uploadSlot = -1; throw new HidppError(5, "HID++ error 0x05"); }
        uploaded.AddRange(parameters);
        bool last = uploadPacket == 18;
        if (last)
        {
            if (parameters[0] != 3 || uploaded[0] != 1 || uploaded[7] != 1) throw new HidppError(5, "HID++ error 0x05");
            var body = uploaded.Skip(16).Take(256).ToArray();
            StoredEffects[uploadSlot] = new StoredEffect
            {
                Used = true, Frames = body[48] << 8 | body[49], Name = body.Take(32).ToArray(), Id = body.Skip(32).Take(16).ToArray(),
                Commands = body.Skip(59).ToArray()
            };
            uploadSlot = -1;
        }
        return new byte[] { 0, 0, 0, (byte)uploadPacket, (byte)(last ? 2 : 1), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
    }

    protected override byte[] NextEvent(byte featureIndex) { return new byte[] { 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }; }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        Func<int, int> readUInt16 = offset => parameters[offset] << 8 | parameters[offset + 1];
        switch (featureIndex)
        {
            case 0:
                int id = readUInt16(0);
                reply[0] = (byte)(id == 0x0003 && StoredEffects != null ? 16 : id == 0x00D0 && StoredEffects != null ? 17 : id == 0x2201 ? 1 : id == 0x8060 ? 2 : id == 0x8070 ? 3 : id == 0x8100 ? 4
                    : id == 0x2121 && Wheel ? 5 : id == 0x1D4B ? 9 : id == 0x1300 && Leds != null ? 10 : id == 0x2230 && AngleSnapping != null ? 14 : id == 0x8071 && Rgb ? 11
                    : id == 0x8081 && Strip ? 12 : 0);
                if (Wide) reply[0] = (byte)(id == 0x2202 ? 6 : id == 0x8061 ? 7 : id == 0x8100 ? 4 : id == 0x8071 && Rgb ? 11
                    : id == 0x1B0C && AnalogButtons != null ? 13 : id == 0x80E0 ? 15 : 0);
                if (HiddenLight && id == 0x8070) reply[1] = 0x60;
                break;
            case 6:
                if (fn == 1) { reply[1] = 5; reply[2] = SensorBits; }
                if (fn == 4 && (SensorBits & 0x02) != 0) FakeHidpp.Hex("010203").CopyTo(reply, 0);
                if (fn == 2)
                {
                    reply[2] = parameters[2];
                    if (parameters[2] < WideDpiPages.Length) FakeHidpp.Hex(WideDpiPages[parameters[2]]).CopyTo(reply, 3);
                }
                if (fn == 5)
                {
                    reply[1] = reply[5] = (byte)(Dpi >> 8); reply[2] = reply[6] = (byte)Dpi;
                    reply[3] = 0x03; reply[4] = 0x20; reply[9] = 2;
                }
                if (fn == 6)
                {
                    if (Updated || Array.IndexOf(Stages, readUInt16(1)) < 0) throw new HidppError(5, "HID++ error 0x05");
                    Dpi = readUInt16(1);
                    Stage = Array.IndexOf(Stages, Dpi);
                }
                break;
            case 7:
                if (fn == 1) reply[1] = 0x7F;
                if (fn == 2) reply[0] = (byte)(parameters[0] == 1 ? Rate : 0);
                if (fn == 3) throw new HidppError(5, "HID++ error 0x05");
                break;
            case 10:
                if (fn == 0) reply[0] = (byte)Leds.Length;
                if (fn == 1 || fn == 6 || fn == 7)
                {
                    if (parameters[0] >= Leds.Length) throw new HidppError(2, "HID++ error 0x02");
                    var info = FakeHidpp.Hex(Leds[parameters[0]]);
                    if (fn == 1) info.CopyTo(reply, 0);
                    if (fn == 7 && (info[5] & parameters[1]) == 0) throw new HidppError(2, "HID++ error 0x02");
                    if (fn == 7) DpiLightMode = parameters[1];
                    if (fn != 1) { reply[0] = parameters[0]; reply[1] = info[5] == 0 ? (byte)0 : DpiLightMode; }
                }
                if (fn == 2) reply[0] = LedControl;
                if (fn == 3) LedControl = parameters[0];
                if (fn == 5)
                {
                    if (LedControl != 1 || parameters[0] != 2 || parameters[1] != 0 || parameters[2] != 0x80)
                        throw new HidppError(2, "HID++ error 0x02");
                    LogoState = parameters.Take(7).ToArray();
                }
                break;
            case 14:
                if (fn == 1) AngleSnapping = parameters[0] == 1;
                reply[0] = (byte)(AngleSnapping == true ? 1 : 0);
                break;
            case 1:
                if (fn == 1) FakeHidpp.Hex(DpiRange).CopyTo(reply, 0);
                if (fn == 2) { reply[1] = (byte)(Dpi >> 8); reply[2] = (byte)Dpi; reply[3] = 0x03; reply[4] = 0x20; }
                if (fn == 3) { Dpi = readUInt16(1); Stage = Array.IndexOf(Stages, Dpi); }
                break;
            case 2:
                if (fn == 0) reply[0] = 0x8B;
                if (fn == 1) reply[0] = (byte)Rate;
                if (fn == 2) throw new HidppError(5, "HID++ error 0x05");
                break;
            case 17: return Upload(fn, parameters);
            case 16:
                if (fn == 0) reply[0] = (byte)(2 + StoredEffects.Length);
                if (fn == 1) reply[0] = (byte)(parameters[0] == 0 ? 1 : parameters[0] == 1 ? 0 : 8);
                break;
            case 11:
                if (fn == 0 && parameters[0] == 0xFF && parameters[2] == 1) StoredEffectPage(parameters[3], parameters[4]).CopyTo(reply, 0);
                else if (fn == 0 && parameters[0] == 0xFF) FakeHidpp.Hex(RgbInfo).CopyTo(reply, 0);
                else if (fn == 0)
                {
                    if (parameters[0] >= ClusterCount || (parameters[1] != 0xFF && parameters[1] >= RgbEffects.Length))
                        throw new HidppError(2, "HID++ error 0x02");
                    reply[0] = parameters[0]; reply[1] = parameters[1];
                    if (parameters[1] == 0xFF) { reply[3] = 0x01; reply[4] = (byte)RgbEffects.Length; }
                    else reply[3] = RgbEffects[parameters[1]];
                }
                if (fn == 1)
                {
                    if (Control == 0) throw new HidppError(5, "HID++ error 0x05");
                    Cluster = parameters.Take(13).ToArray();
                }
                if (fn == 5) Control = parameters[1];
                if (fn == 3)
                {
                    if (StartupUnreadable && parameters[0] == 0 && readUInt16(1) == StartupEffect.Effect) throw new HidppError(1, "HID++ error 0x01");
                    var answer = PowerOn(readUInt16(1), parameters.Skip(3).ToArray(), parameters[0] == 1);
                    new byte[] { parameters[0], parameters[1], parameters[2] }.Concat(answer).ToArray().CopyTo(reply, 0);
                }
                break;
            case 12:
                if (fn == 0 && parameters[1] == 0)
                    for (int led = 0; led < StripLeds; led++) reply[2 + led / 8] |= (byte)(1 << (led % 8));
                if (fn == 1)
                    for (int entry = 0; entry + 3 < 16; entry += 4)
                        LedColors[parameters[entry]] = parameters[entry + 1] << 16 | parameters[entry + 2] << 8 | parameters[entry + 3];
                if (fn == 7) Frames++;
                break;
            case 3:
                if (fn == 0) { reply[0] = (byte)ZoneCount; reply[2] = (byte)(LedStartup ? 0x05 : 0x00); }
                if (fn == 4 || fn == 5)
                {
                    if (!LedStartup) throw new HidppError(7, "HID++ error 0x07");
                    var answer = PowerOn(readUInt16(0), parameters.Skip(2).Take(1).ToArray(), fn == 5);
                    reply[0] = parameters[0]; reply[1] = parameters[1]; reply[2] = answer[0];
                }
                if (fn == 1) { reply[0] = parameters[0]; reply[2] = (byte)(parameters[0] + 1); reply[3] = 4; }
                if (fn == 2)
                {
                    if (parameters[1] >= Ids.Length) throw new HidppError(2, "invalid argument");
                    reply[0] = parameters[0]; reply[1] = parameters[1]; reply[3] = Ids[parameters[1]];
                }
                if (fn == 3) Zones[parameters[0]] = parameters.Take(12).ToArray();
                break;
            case 4:
                if (fn == 0) FakeHidpp.Hex(Info).CopyTo(reply, 0);
                if (fn == 1) Mode = parameters[0];
                if (fn == 2) reply[0] = Mode;
                if (fn == 3)
                {
                    if (Off(readUInt16(0))) throw new HidppError(2, "HID++ error 0x02");
                    var prof = Sectors[readUInt16(0)];
                    current = readUInt16(0);
                    Reloads++;
                    Rate = prof[0];
                    Stage = prof[Wide ? MouseProtocol.WideDefaultStageAt : MouseProtocol.DefaultStageAt];
                    Dpi = Stages[Stage];
                    // As a real G502 does on a profile switch (docs/G502.md).
                    if (AngleSnapping != null) AngleSnapping = prof[MouseProtocol.AngleSnappingAt] == 1;
                    Zones[0] = new byte[] { 0, 0 }.Concat(prof.Skip(0xD1).Take(10)).ToArray();
                    Zones[1] = new byte[] { 1, 0 }.Concat(prof.Skip(0xDC).Take(10)).ToArray();
                    if (AnalogButtons != null)
                        for (int button = 0; button < 2; button++)
                            AnalogButtons[button] = prof.Skip(MouseProtocol.AnalogButtonsAt + 3 * button).Take(3).ToArray();
                }
                if (fn == 4) { reply[0] = (byte)(current >> 8); reply[1] = (byte)current; }
                if (fn == 5)
                {
                    if (!Sectors.ContainsKey(readUInt16(0))) throw new HidppError(2, "HID++ error 0x02");
                    Sectors[readUInt16(0)].Skip(readUInt16(2)).Take(16).ToArray().CopyTo(reply, 0);
                }
                if (fn == 6 && RefuseWrites) throw new HidppError(5, "HID++ error 0x05");
                if (fn == 6) { writeTo = readUInt16(0); writeLength = readUInt16(4); pending.Clear(); }
                if (fn == 7) pending.AddRange(parameters.Take(16));
                if (fn == 8) Sectors[writeTo] = pending.Take(writeLength).ToArray();
                if (fn == 0xB) reply[0] = (byte)Math.Max(0, Stage);
                if (fn == 0xC) { Stage = parameters[0]; Dpi = Stages[Stage]; }
                break;
            case 13:
                if (fn == 0) FakeHidpp.Hex("000328141401").CopyTo(reply, 0);
                if (fn == 1 || fn == 2)
                {
                    if (parameters[0] > 1) throw new HidppError(2, "HID++ error 0x02");
                    // Out of range or bit 1 set: refused, as the mouse refuses them (docs/superstrike.md).
                    if (fn == 1 && ((parameters[1] | parameters[2] | parameters[3]) & 0x02) != 0 || fn == 1 && (parameters[1] < 4
                        || parameters[1] > 0x28 || parameters[2] >> 2 < 1 || parameters[2] >> 2 > 5 || parameters[3] > 0x14))
                        throw new HidppError(2, "HID++ error 0x02");
                    if (fn == 1) AnalogButtons[parameters[0]] = parameters.Skip(1).Take(3).ToArray();
                    reply[0] = parameters[0];
                    AnalogButtons[parameters[0]].CopyTo(reply, 1);
                }
                break;
            case 5:
                if (fn == 0) { reply[0] = 0x08; reply[1] = 0x0C; }
                if (fn == 1) reply[0] = WheelMode;
                if (fn == 2) { WheelMode = parameters[0]; reply[0] = WheelMode; }
                break;
        }
        return reply;
    }
}

class FakeG9x : Hidpp
{
    public readonly Dictionary<int, byte[]> Registers = new Dictionary<int, byte[]>();
    public readonly Dictionary<int, byte[]> Pages = new Dictionary<int, byte[]>();

    public FakeG9x() : base(false)
    {
        Registers[0x0F] = new byte[3];
        Registers[0x51] = FakeHidpp.Hex("221200");
        Registers[0x57] = FakeHidpp.Hex("FF0000");
        Registers[0x64] = FakeHidpp.Hex("020000");
        Registers[0x63] = FakeHidpp.Hex("22002200800100000000000000000000");
        Registers[0xF1] = FakeHidpp.Hex("015802");
        Pages[0] = new byte[512];
        Pages[1] = Page("020001030003040007");
        // The buttons as a real one's pages have them (docs/reports/g9x-c066.txt): LGS's defaults, the tilt as mouse buttons 7 and 8
        // on page 3, two macros (on page 7) on page 4.
        Pages[2] = Page("FF00008000110011221100220022221200440044222200880088122200000000122101011010028101008102008104008108008110008F00008301008302008304008308008F00008F00008F0000");
        Pages[3] = Page("00FF00800009000922110022002222120055005522220000000012220000000012210101101001"
            + "8101008102008104008108008110008F00008140008180008304008308008F00008F00008F0000");
        Pages[4] = Page("0000FF800011001122110022002222120044004422220000000012220000000012210101101002"
            + "8101008102008104000700000709008F00008301008302008304008308008F00008F00008F0000");
    }

    // A G500s: no colour light (0x57), DPI in units of 50 (cvuchener's hidpp), stages 400, 800, 1600, 3200 on page 2.
    public static FakeG9x G500s()
    {
        var mouse = new FakeG9x();
        mouse.Registers.Remove(0x57);
        mouse.Registers[0x63] = FakeHidpp.Hex("10001000800100000000000000000000");
        mouse.Pages[2] = Page("000000800008000822110010001022120020002022220040004012220000000012210101101002");
        return mouse;
    }

    // A G700s on its cable: the G500s's DPI units, its pages in the G700 layout (modes of an X byte, a Y byte and two LED bytes from 0,
    // the default mode at 20, the interval at 24, buttons from 35), with libratbag's defaults for the unknown bytes 21–23 and 25–34.
    public static FakeG9x G700s()
    {
        var mouse = G500s();
        mouse.Pages[2] = Page("08082211101022122020222240401222000012210180011002012C025864FFBC000931"
            + "8101008102008104008108008110008F00008F00008F00008F00008F00008F00008F00008F0000");
        mouse.Pages[3] = Page("10102211202022124040222200001222000012210080011001012C025864FFBC000931"
            + "8101008102008104008108008110008F00008F00008F00008F00008F00008F00008F00008F0000");
        mouse.Pages[4] = Page("08082211000012220000122200001222000012210080011008012C025864FFBC000931"
            + "8101008102008104008108008110008F00008F00008F00008F00008F00008F00008F00008F0000");
        return mouse;
    }

    // A G700 on its cable: the G700s's pages with its modes in the G9x's units (400/17 DPI), 800 DPI running.
    public static FakeG9x G700()
    {
        var mouse = G700s();
        mouse.Registers[0x63] = FakeHidpp.Hex("22002200800100000000000000000000");
        foreach (var page in new[] { mouse.Pages[2], mouse.Pages[3], mouse.Pages[4] })
        {
            for (int mode = 0; mode < 5; mode++)
                page[mode * 4] = page[mode * 4 + 1] = (byte)Math.Round(page[mode * 4] * 50 * 17 / 400.0);
            MouseProtocol.WriteChecksum(page);
        }
        return mouse;
    }

    // A G9 as a real one read (docs/reports/g9-c048-20261215-0741.txt): a one-byte 0x63 (0x80 + dpi / 200), on profile 2 (page 3),
    // its pages' first 56 bytes: LGS's three profiles, two macros (on page 7) on the thumb buttons of pages 3 and 4.
    public static FakeG9x G9()
    {
        var mouse = new FakeG9x();
        mouse.Registers[0x0F] = FakeHidpp.Hex("000100");
        mouse.Registers[0x51] = FakeHidpp.Hex("221100");
        mouse.Registers[0x57] = FakeHidpp.Hex("00FF00");
        mouse.Registers[0x63] = FakeHidpp.Hex("860080");
        mouse.Registers[0x64] = FakeHidpp.Hex("010000");
        mouse.Registers[0xF1] = FakeHidpp.Hex("015000");
        mouse.Pages[2] = Page("FF0000008222118422128822220012220012210021A202810100810200810400"
            + "8108008110008F0000814000818000830400830800" + "8F0000");
        mouse.Pages[3] = Page("00FF00008622118822128A22220012220012210021A201810100810200810400"
            + "0700000705008F0000814000818000830400830800" + "8F0000");
        mouse.Pages[4] = Page("0000FF008222118422128822220012220012210121A202810100810200810400"
            + "070A00070F008F0000814000818000830400830800" + "8F0000");
        // Its macros page, read from it: Ctrl+0x31 and Ctrl+0x34 held, Ctrl and the wheel down, then up, repeated while held.
        mouse.Pages[7] = Page("2201203101230121 31FF2201203401213423 01FF220124FFA18002 2301FF22012401A1 80022301FF".Replace(" ", ""));
        for (int number = 8; number <= 16; number++) mouse.Pages[number] = Enumerable.Repeat((byte)0xFF, 512).ToArray();
        return mouse;
    }

    // A G5: a one-byte 0x63 (0x80 + index), no colour light and no profile memory.
    public static FakeG9x Short(byte resolution)
    {
        var mouse = new FakeG9x();
        mouse.Registers.Remove(0x57);
        mouse.Registers.Remove(0x0F);
        mouse.Registers[0x63] = new byte[] { resolution, 0, 0 };
        mouse.Pages.Clear();
        return mouse;
    }

    public static byte[] Page(string start)
    {
        var page = Enumerable.Repeat((byte)0xFF, 512).ToArray();
        FakeHidpp.Hex(start).CopyTo(page, 0);
        MouseProtocol.WriteChecksum(page);
        return page;
    }

    public readonly List<string> Writes = new List<string>();
    // The next copy of a second half fails once, after its page was erased: a save cut off halfway.
    public bool FailSecondHalf;
    int nextSequence = -1, uploadPage, uploadOffset, uploadLeft;

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters) { throw new HidppError(1, "HID++ 1.0 only"); }

    protected override void SendUpload(byte subId, byte sequence, byte[] data)
    {
        if (sequence != nextSequence || (subId == 0x92) != (sequence == 0)) throw new HidppError(0x05, "out of sequence");
        nextSequence++;
        int start = 0;
        if (subId == 0x92)
        {
            uploadPage = data[1];
            uploadOffset = data[2] * 2;
            uploadLeft = data[5] << 8 | data[6];
            start = 9;
        }
        if (uploadPage != 0) throw new HidppError(0x07, "uploads go to RAM");
        for (int i = start; i < 16 && uploadLeft > 0; i++, uploadLeft--) Pages[0][uploadOffset++] = data[i];
    }

    protected override byte[] SendRegister(byte subId, byte register, byte[] parameters)
    {
        var reply = new byte[16];
        if (subId == 0x80 && register == 0xA1) { nextSequence = 0; return reply; }
        if (subId == 0x82 && register == 0xA0)
        {
            int target = parameters[6], wordOffset = parameters[7], length = parameters[10] << 8 | parameters[11];
            if (target < 2) throw new HidppError(0x07, "protected page");
            if (FailSecondHalf && parameters[0] == 0x03 && wordOffset == 0x80)
            {
                FailSecondHalf = false; throw new HidppError(0x04, "copy failed");
            }
            Writes.Add((parameters[0] == 0x02 ? "erase " : "copy ") + target + ":" + wordOffset);
            if (parameters[0] == 0x02) Pages[target] = Enumerable.Repeat((byte)0xFF, 512).ToArray();
            else for (int i = 0; i < length; i++) Pages[target][wordOffset * 2 + i] &= Pages[parameters[2]][parameters[3] * 2 + i];
            return reply;
        }
        if (subId == 0x83 && register == 0xA2)
        {
            byte[] page;
            int pageNumber = parameters.Length > 0 ? parameters[0] : 0, offset = parameters.Length > 1 ? parameters[1] * 2 : 0;
            if (!Pages.TryGetValue(pageNumber, out page)) throw new HidppError(3, "no such page");
            Array.Copy(page, offset, reply, 0, 16);
            return reply;
        }
        byte[] value;
        if (!Registers.TryGetValue(register, out value)) throw new HidppError(2, "no such register");
        if (subId == 0x80 || subId == 0x82)
        {
            var stored = new byte[value.Length];
            Array.Copy(parameters, stored, Math.Min(parameters.Length, stored.Length));
            Registers[register] = stored;
            return reply;
        }
        Array.Copy(value, reply, value.Length);
        return reply;
    }
}

// What the fake Centurion devices (FakeA50X, FakeProX2) answer alike.
static class FakeCenturion
{
    public static void Need(byte[] parameters, int count) { if (parameters.Length < count) throw new HidppError(3, "too few parameters"); }

    // Root's fn 0: `<index> <type> <version>`, error 05 for a feature the device lacks.
    public static byte[] Lookup(int[] features, byte[] parameters, byte version)
    {
        Need(parameters, 2);
        int index = Array.IndexOf(features, parameters[0] << 8 | parameters[1]);
        if (index < 0) throw new HidppError(5, "unknown feature");
        return new byte[] { (byte)index, 0, version };
    }
}

// The A50 X's base station, answering Centurion frames (A50XBaseStation.WriteFrame) with LibreHub's feature table for firmware 1.2.18
// (docs/research/a50x.md): what it was read to hold, and what writes set. Unknown features answer error 05, a function a feature
// lacks 02, a write is answered by an empty frame. Its equalizers have LibreHub's frequencies and presets; SilentRoot makes root
// not answer, as the A50 Gen 5 might.
class FakeA50X : A50XBaseStation
{
    public int Battery = 89, Volume = 15, Mix = 6, Sidetone = 3, NoiseGate = 0, Light = 50, SleepMinutes = 30, Tones = 1;
    public bool Docked;
    // The features whose calls are refused.
    public HashSet<int> RefusedFeatures = new HashSet<int>();
    bool silentRoot;
    // Root answers nothing, as on an A50 Gen 5 that falls back to the known indexes.
    public bool SilentRoot { get { return silentRoot; } set { silentRoot = FallsBack = value; } }
    // By instance, 0 the microphone and 1 the headphones: the custom slot's gains (120 flat, 0.05 dB steps) and Q as last written.
    public int[][] Bands = { new int[10], new int[10] };
    public byte[][] Qs = { Enumerable.Repeat((byte)0x16, 10).ToArray(), Enumerable.Repeat((byte)0x16, 10).ToArray() };
    static readonly int[][] Frequencies =
    {
        new[] { 80, 150, 250, 400, 800, 1500, 2500, 5000, 10000, 19000 }, new[] { 20, 50, 125, 250, 500, 1000, 2500, 5000, 10000, 20000 }
    };
    // Slots 0 to 2 in dB: flat, then Competition and Broadcast on the microphone, Gaming and Media on the headphones.
    static readonly double[][][] Presets =
    {
        new[] { new double[10], new[] { -3, -3, -1.5, 0, 0, 1, 1.5, 1.5, 1.5, 2 }, new[] { 4, 4, 2.5, 1.5, 0, 0, 0, 0, 0.5, 1 } },
        new[] { new double[10], new[] { -5, -4.5, -3.5, -2, 0, 2, 3, 3, 3, 3 }, new[] { 4, 3, 2, -0.5, -0.5, 1, 2, 1.5, 0.5, -0.5 } }
    };

    public FakeA50X()
    {
        for (int instance = 0; instance < 2; instance++) Bands[instance] = Enumerable.Repeat(120, 10).ToArray();
        Bands[1] = Gains(Presets[1][1]);
    }

    static int[] Gains(double[] decibels) { return decibels.Select(decibel => (int)Math.Round(120 + decibel * 20)).ToArray(); }

    public static int IndexOf(int feature) { return Array.IndexOf(Features, feature); }

    // An event as the base station sends it: software id 0.
    public static byte[] Event(int feature, params byte[] payload) { return Frame((byte)IndexOf(feature), 0x00, payload); }

    // A preset reads Q 0 on the microphone (LibreHub).
    static byte[] BandBytes(int instance, int[] gains, byte[] qs)
    {
        var bytes = new List<byte>();
        for (int i = 0; i < 10; i++)
            bytes.AddRange(new[] { (byte)(Frequencies[instance][i] >> 8), (byte)Frequencies[instance][i], qs[i], (byte)(gains[i] >> 8), (byte)gains[i] });
        return bytes.ToArray();
    }
    static readonly int[] Features =
    {
        0x0000, 0x0001, 0x010A, 0x0102, 0x0100, 0x0101, 0x0104, 0x0108, 0x0200, 0x0604, 0x0609, 0x0303, 0x0800, 0x020D, 0x0305,
        0x0110, 0x060B, 0x0103, 0x0004, 0x020E, 0x0806, 0x0805, 0x0801, 0x0807
    };
    readonly Queue<byte[]> replies = new Queue<byte[]>();

    public override void Dispose() { }

    protected override void WriteFrame(byte[] frame)
    {
        Latency.Pause();
        byte featureIndex = frame[4], tag = frame[5];
        if (SilentRoot && featureIndex == 0) return;
        int fn = tag >> 4, length = frame[2] - 3;
        var parameters = frame.Skip(6).Take(length).ToArray();
        byte[] reply;
        try { reply = Answer(featureIndex < Features.Length ? Features[featureIndex] : -1, fn, parameters); }
        catch (HidppError ex)
        {
            replies.Enqueue(new byte[] { 0x02, 0x0C, 0x05, 0x00, 0xFF, featureIndex, tag, (byte)ex.Code });
            return;
        }
        replies.Enqueue(Frame(featureIndex, tag, reply));
    }

    protected override byte[] ReadFrame(DateTime deadline)
    {
        if (replies.Count == 0) return null;
        var reply = replies.Dequeue();
        return reply.Concat(new byte[ReportLength - reply.Length]).ToArray();
    }

    byte[] Answer(int feature, int fn, byte[] parameters)
    {
        var none = new byte[0];
        if (RefusedFeatures.Contains(feature)) throw new HidppError(5, "HID++ error 0x05");
        switch (feature)
        {
            case 0x0000: if (fn == 0) return FakeCenturion.Lookup(Features, parameters, 1); break;
            case 0x0104: if (fn == 0) return new byte[] { (byte)Battery, (byte)Battery, (byte)(Docked ? 1 : 0) }; break;
            case 0x0108:
                if (fn == 0) return new byte[] { 0x3C, (byte)SleepMinutes };
                if (fn == 1) { FakeCenturion.Need(parameters, 2); SleepMinutes = parameters[1]; return none; }
                break;
            case 0x0110:
                if (fn == 0) return new byte[] { (byte)Light };
                if (fn == 1) { FakeCenturion.Need(parameters, 1); if (parameters[0] > 100) throw new HidppError(0x0B, "out of range"); Light = parameters[0]; return none; }
                break;
            case 0x0200:
                if (fn == 0) return new byte[] { (byte)(Volume * 31 / 21), 0, (byte)Volume };
                if (fn == 1)
                {
                    FakeCenturion.Need(parameters, 2);
                    if (parameters[0] != 0xFF) throw new HidppError(5, "only the render channel");
                    if (parameters[1] > 21) throw new HidppError(0x0B, "out of range");
                    Volume = parameters[1];
                    return none;
                }
                if (fn == 3) return new byte[] { 22 };
                break;
            case 0x0604:
                if (fn == 0) return new byte[] { 0x01, 0x01, 0xFF, (byte)Sidetone };
                if (fn == 1) { FakeCenturion.Need(parameters, 3); if (parameters[2] > 6) throw new HidppError(0x0B, "out of range"); Sidetone = parameters[2]; return none; }
                if (fn == 2) return new byte[] { 0xEE, 0x00, 0x07 };
                break;
            case 0x0609:
                if (fn == 0) return new byte[] { (byte)Mix };
                if (fn == 1) { FakeCenturion.Need(parameters, 1); if (parameters[0] > 12) throw new HidppError(0x0B, "out of range"); Mix = parameters[0]; return none; }
                break;
            case 0x060B:
                if (fn == 0) return new byte[] { (byte)Tones };
                if (fn == 1) { FakeCenturion.Need(parameters, 1); if (parameters[0] > 2) throw new HidppError(0x0B, "out of range"); Tones = parameters[0]; return none; }
                break;
            case 0x0801:
                if (fn == 0) return new byte[] { 0x40 };
                if (fn == 1) return new byte[] { (byte)NoiseGate };
                if (fn == 2)
                {
                    FakeCenturion.Need(parameters, 1);
                    if (!new byte[] { 0, 1, 2, 4 }.Contains(parameters[0])) throw new HidppError(0x0B, "out of range");
                    NoiseGate = parameters[0];
                    return none;
                }
                if (fn == 3) return new byte[] { 0x04, 0x00, 0x01, 0x02, 0x04 };
                break;
            case 0x020D:
                if (fn == 0) return new byte[] { 0x02 };
                if (fn == 3) { FakeCenturion.Need(parameters, 1); if (parameters[0] > 1) throw new HidppError(5, "no such instance"); return new byte[] { 3, 0 }; }
                if (fn == 1 || fn == 5)
                {
                    FakeCenturion.Need(parameters, 2);
                    int instance = parameters[0], slot = parameters[1];
                    if (instance > 1 || slot > (fn == 1 ? 3 : 2)) throw new HidppError(5, "no such slot");
                    var bands = slot == 3 ? BandBytes(instance, Bands[instance], Qs[instance])
                        : BandBytes(instance, Gains(Presets[instance][slot]), instance == 0 ? new byte[10] : Enumerable.Repeat((byte)0x16, 10).ToArray());
                    return fn == 1 ? new byte[] { 0x00 }.Concat(bands).ToArray() : bands;
                }
                if (fn == 2)
                {
                    FakeCenturion.Need(parameters, 53);
                    int instance = parameters[0];
                    if (instance > 1 || parameters[1] != 3) throw new HidppError(5, "only the custom slot");
                    for (int i = 0; i < 10; i++)
                    {
                        int at = 3 + 5 * i, gain = parameters[at + 3] << 8 | parameters[at + 4];
                        if ((parameters[at] << 8 | parameters[at + 1]) != Frequencies[instance][i] || gain > 240) throw new HidppError(0x0B, "out of range");
                        Bands[instance][i] = gain;
                        Qs[instance][i] = parameters[at + 2];
                    }
                    return none;
                }
                break;
        }
        throw new HidppError(2, "no such function");
    }
}

// The A30's dongle, which only takes writes (docs/research/a30.md): the last frame, for the tests, and the headset's events, as its
// notes have them captured.
class FakeA30 : A30Dongle
{
    public byte[] LastFrame;
    // What the headset sends when it connects: volume, sidetone, noise gate, mix, equalizer, battery.
    public static readonly string[] Connecting = { "07001000", "080002002801 28", "09000200000100", "0A000A", "0E00040000000000", "0200484600" };

    public override void Dispose() { }

    protected override void WriteFrame(byte[] frame)
    {
        Latency.Pause();
        LastFrame = frame;
        Asked.Add(frame);
        if (Answer == null) return;
        // The demo's headset answers for Turn off after only.
        if (frame[16] == 0 && frame[17] == SleepLookupId) Answer(new byte[] { 0, SleepLookupId, 0x0C });
        else if (frame[16] == 0x0C)
        {
            if (frame[17] >> 4 == 1) sleepMinutes = frame[18];
            Answer(new byte[] { 0x0C, frame[17], sleepMinutes, sleepMinutes });
        }
    }

    public Action<byte[]> Answer;
    byte sleepMinutes = 30;

    // What comes after each question, for the tests.
    public readonly List<byte[]> Asked = new List<byte[]>();
    public readonly Queue<byte[]> Heard = new Queue<byte[]>();
    protected override byte[] ReadFrame(DateTime deadline) { return Heard.Count == 0 ? null : Heard.Dequeue(); }

    // The demo's headset has been heard before.
    public static Hidpp For(FoundDevice found)
    {
        var settings = A30Protocol.Remembered(found.SettingsKey);
        if (settings.Volume < 0) foreach (var message in Connecting) A30Protocol.Heard(FakeHidpp.Hex(message.Replace(" ", "")), settings);
        A30Protocol.Remember(found.SettingsKey, settings);
        return new FakeA30();
    }
}

// The PRO X 2 LIGHTSPEED's dongle and the headset behind its bridge, answering Centurion frames (ProX2Dongle.WriteFrame) with the
// features and values of Solaar's dump of a real one (docs/research/prox2.md): the dongle's five features, the bridge at 3, and the
// headset's ten. A bridge call is acknowledged, then answered by the bridge's event; a long one is taken in parts. Unknown features
// answer error 05, a function a feature lacks 02, a value out of range 0B. Off: the dongle refuses the bridge call. The equalizer's
// Q is 2, as a real one reads (docs/reports/prox2-0af7-20261211-0039.txt).
class FakeProX2 : ProX2Dongle
{
    public int Battery = 97, Sidetone = 55, SleepMinutes = 10;
    public bool Charging, Off;
    // A feature whose calls get no answer.
    public int Silent = -1;
    public int[] Gains = new int[5], SavedGains = new int[5];
    public static readonly int[] Frequencies = { 80, 240, 750, 2200, 6600 };
    // The last equalizer payload written, whole, for the self-test.
    public byte[] LastEqualizer;
    const byte BridgeIndex = 3;
    protected int[] DongleFeatures = { 0x0000, 0x0001, 0x0100, 0x0003, 0x010A };
    protected int[] HeadsetFeatures = { 0x0000, 0x0001, 0x0101, 0x0100, 0x0104, 0x010A, 0x0108, 0x0604, 0x0602, 0x0636 };
    readonly Queue<byte[]> replies = new Queue<byte[]>();
    // A bridge call that comes in parts: its bridge tag, the length the first part announced, and what came so far.
    List<byte> message;
    int messageLength;
    byte messageTag;

    public FakeProX2() : this(Unaddressed) { }

    protected FakeProX2(byte[] framePrefix) : base(framePrefix) { }

    public override void Dispose() { }

    protected override void WriteFrame(byte[] frame)
    {
        Latency.Pause();
        if (frame.Length != ReportLength || !frame.Take(Prefix.Length).SequenceEqual(Prefix)) return;
        byte flags = frame[Prefix.Length + 1];
        var payload = frame.Skip(Prefix.Length + 2).Take(frame[Prefix.Length] - 1).ToArray();
        if (message != null && (flags >> 1) > 0)
        {
            message.AddRange(payload);
            if ((flags & 1) == 0) Bridged();
            return;
        }
        byte featureIndex = payload[0], tag = payload[1];
        if (featureIndex == BridgeIndex && tag >> 4 == 1)
        {
            if (Off) { replies.Enqueue(Frame(Prefix, 0, new byte[] { 0xFF, BridgeIndex, tag, 0x05 })); return; }
            messageTag = tag;
            messageLength = (payload[2] & 0x0F) << 8 | payload[3];
            message = payload.Skip(4).ToList();
            if ((flags & 1) == 0) Bridged();
            return;
        }
        try { replies.Enqueue(Frame(Prefix, 0, new[] { featureIndex, tag }.Concat(DongleAnswer(featureIndex, tag >> 4, payload.Skip(2).ToArray())).ToList())); }
        catch (HidppError ex) { replies.Enqueue(Frame(Prefix, 0, new byte[] { 0xFF, featureIndex, tag, (byte)ex.Code })); }
    }

    void Bridged()
    {
        var subMessage = message.Take(messageLength).ToArray();
        message = null;
        replies.Enqueue(Frame(Prefix, 0, new byte[] { BridgeIndex, messageTag }));
        byte featureIndex = subMessage[1], tag = subMessage[2];
        if (featureIndex < HeadsetFeatures.Length && HeadsetFeatures[featureIndex] == Silent) return;
        byte[] answer;
        try { answer = new[] { featureIndex, tag }.Concat(HeadsetAnswer(featureIndex, tag >> 4, subMessage.Skip(3).ToArray())).ToArray(); }
        catch (HidppError ex) { answer = new byte[] { 0xFF, featureIndex, tag, (byte)ex.Code }; }
        foreach (var frame in Parts(Prefix, BridgeIndex, 0x10, new byte[] { 0x00 }.Concat(answer).ToList())) replies.Enqueue(frame);
    }

    protected override byte[] ReadFrame(DateTime deadline) { return replies.Count == 0 ? null : replies.Dequeue(); }

    static byte[] FeatureRecord(int[] features, byte[] parameters)
    {
        FakeCenturion.Need(parameters, 1);
        if (parameters[0] >= features.Length) throw new HidppError(0x0B, "out of range");
        int id = features[parameters[0]];
        return new byte[] { 1, (byte)(id >> 8), (byte)id, 0, 0 };
    }

    protected virtual byte[] DongleAnswer(byte featureIndex, int fn, byte[] parameters)
    {
        int feature = featureIndex < DongleFeatures.Length ? DongleFeatures[featureIndex] : -1;
        switch (feature)
        {
            case 0x0000: if (fn == 0) return FakeCenturion.Lookup(DongleFeatures, parameters, 0); break;
            case 0x0001:
                if (fn == 0) return new[] { (byte)DongleFeatures.Length };
                if (fn == 1) return FeatureRecord(DongleFeatures, parameters);
                break;
            case 0x0100:
                if (fn == 0) return new byte[] { 26, 0xFF, 0x05, 0x08 };
                if (fn == 1) return new byte[] { 1, 0, 0x00, 0x02, 0 };
                break;
            case 0x0003: if (fn == 0) return new byte[] { 0x03, 0xE8, 0x00, (byte)(Off ? 0 : 1), 0x01 }; break;
            case -1: throw new HidppError(5, "unknown feature");
        }
        throw new HidppError(2, "no such function");
    }

    protected virtual byte[] HeadsetAnswer(byte featureIndex, int fn, byte[] parameters)
    {
        var none = new byte[0];
        int feature = featureIndex < HeadsetFeatures.Length ? HeadsetFeatures[featureIndex] : -1;
        switch (feature)
        {
            case 0x0000: if (fn == 0) return FakeCenturion.Lookup(HeadsetFeatures, parameters, 0); break;
            case 0x0001:
                if (fn == 0) return new[] { (byte)HeadsetFeatures.Length };
                if (fn == 1) return FeatureRecord(HeadsetFeatures, parameters);
                break;
            case 0x0100:
                if (fn == 0) return new byte[] { 26, 0xFF, 0x05, 0x08 };
                if (fn == 1) return new byte[] { 1, 0, 0x00, 0x02, 0 };
                break;
            case 0x0104: if (fn == 0) return new byte[] { (byte)Battery, (byte)Battery, (byte)(Charging ? 2 : 0) }; break;
            case 0x0108:
                if (fn == 0) return new[] { (byte)SleepMinutes };
                if (fn == 1) { FakeCenturion.Need(parameters, 1); SleepMinutes = parameters[0]; return none; }
                break;
            case 0x0604:
                if (fn == 0) return new byte[] { 0x01, 0x01, (byte)Sidetone };
                if (fn == 1)
                {
                    FakeCenturion.Need(parameters, 2);
                    if (parameters[0] != 0x01 || parameters[1] > 100) throw new HidppError(0x0B, "out of range");
                    Sidetone = parameters[1];
                    return none;
                }
                break;
            case 0x0602: if (fn == 0) return new byte[] { 0x01 }; break;
            case 0x0636:
                if (fn == 0) return new byte[] { 0x80, 0x00, 0x00, 0x00, 0x05 };
                if (fn == 1)
                {
                    FakeCenturion.Need(parameters, 1);
                    var bands = new List<byte> { parameters[0], 5 };
                    var gains = parameters[0] == 0x80 ? SavedGains : Gains;
                    for (int i = 0; i < 5; i++)
                        bands.AddRange(new[] { (byte)(Frequencies[i] >> 8), (byte)Frequencies[i], (byte)(gains[i] & 0xFF), (byte)2 });
                    return bands.ToArray();
                }
                if (fn == 2)
                {
                    FakeCenturion.Need(parameters, 2 + 4 * 5 + 11);
                    if (parameters[1] != 5 || (parameters[0] != 0x00 && parameters[0] != 0x80)) throw new HidppError(0x0B, "out of range");
                    var written = new int[5];
                    for (int i = 0; i < 5; i++)
                    {
                        int at = 2 + 4 * i, gain = parameters[at + 2] >= 0x80 ? parameters[at + 2] - 0x100 : parameters[at + 2];
                        if ((parameters[at] << 8 | parameters[at + 1]) != Frequencies[i] || Math.Abs(gain) > 12) throw new HidppError(0x0B, "out of range");
                        written[i] = gain;
                    }
                    if (parameters[0] == 0x80) SavedGains = written; else Gains = written;
                    LastEqualizer = parameters;
                    return none;
                }
                break;
            case -1: throw new HidppError(5, "unknown feature");
        }
        throw new HidppError(2, "no such function");
    }
}

// The G522's dongle and headset (docs/research/g522.md): HeadsetLink's feature lists of a real one and the values HeadsetControl and
// HeadsetLink read. FeatureSet's fn 1 answers every record from the index on, three frames for the headset's. A sidetone level past 9
// is ignored, a sleep write without the light timers refused, and the mute's fn 1, which sets it, refused without a value.
class FakeG522 : FakeProX2
{
    public byte[] SleepTimers = { 0x1E, 0x01, 0x10 };
    // 0x020D's ten bands and 0x0621's cluster 0, as written: flat at G HUB's frequencies, and G HUB's capture of two colours.
    public byte[] BandBytes = new[] { 20, 50, 125, 250, 500, 1000, 2500, 5000, 10000, 20000 }
        .SelectMany(hertz => new byte[] { (byte)(hertz >> 8), (byte)hertz, 0x16, 0x00, 0x78 }).ToArray();
    public byte[] Light = { 0x00, 0x00, 0x04, 0x00, 0xB8, 0xFC, 0xFF, 0x00, 0xAB, 0x64 };
    static readonly int[] HeadsetVersions =
        { 3, 2, 1, 6, 6, 3, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 1, 1, 1, 4, 2, 4, 2, 1, 1, 2, 1, 1, 1 };
    static readonly int[] DongleVersions = { 3, 2, 6, 1, 6, 3 };

    public FakeG522() : base(Addressed)
    {
        Battery = 47;
        Sidetone = 4;
        DongleFeatures = new[] { 0x0000, 0x0001, 0x0100, 0x0003, 0x010A, 0x0309 };
        HeadsetFeatures = new[]
        {
            0x0000, 0x0001, 0x0005, 0x0100, 0x010A, 0x0104, 0x0900, 0x0903, 0x0904, 0x0905, 0x0907, 0x0902, 0x0901, 0x0604, 0x020E,
            0x020D, 0x0908, 0x0620, 0x0621, 0x0622, 0x0108, 0x0601, 0x0004, 0x0002, 0x0617, 0x0618, 0x060B, 0x0611, 0x0623, 0x0305
        };
    }

    static byte[] Records(int[] features, int[] versions, byte[] parameters)
    {
        FakeCenturion.Need(parameters, 1);
        if (parameters[0] >= features.Length) throw new HidppError(0x0B, "out of range");
        var records = new List<byte> { (byte)(features.Length - parameters[0]) };
        for (int i = parameters[0]; i < features.Length; i++)
            records.AddRange(new byte[] { (byte)(features[i] >> 8), (byte)features[i], 0, (byte)versions[i] });
        return records.ToArray();
    }

    protected override byte[] DongleAnswer(byte featureIndex, int fn, byte[] parameters)
    {
        if (featureIndex == 1 && fn == 1) return Records(DongleFeatures, DongleVersions, parameters);
        if (featureIndex == 2 && fn == 0) return new byte[] { 0x32, 0xFF, 0x05, 0x08 };
        if (featureIndex == 2 && fn == 1) return new byte[] { 0x01, 0x03, 0x07, 0x7E };
        return base.DongleAnswer(featureIndex, fn, parameters);
    }

    protected override byte[] HeadsetAnswer(byte featureIndex, int fn, byte[] parameters)
    {
        var none = new byte[0];
        int feature = featureIndex < HeadsetFeatures.Length ? HeadsetFeatures[featureIndex] : -1;
        switch (feature << 4 | fn)
        {
            // The headset answers index 0 for a feature it lacks (HeadsetLink), its dongle error 05.
            case 0x00000:
                FakeCenturion.Need(parameters, 2);
                int index = Math.Max(0, Array.IndexOf(HeadsetFeatures, parameters[0] << 8 | parameters[1]));
                return new byte[] { (byte)index, 0, (byte)(index == 0 ? 0 : HeadsetVersions[index]) };
            case 0x00011: return Records(HeadsetFeatures, HeadsetVersions, parameters);
            case 0x01000: return new byte[] { 0x33, 0xFF, 0x05, 0x08 };
            case 0x01001: return new byte[] { 0x01, 0x03, 0x07, 0x7E };
            case 0x01080: return (byte[])SleepTimers.Clone();
            case 0x01081:
                FakeCenturion.Need(parameters, 3);
                if (parameters[1] == 0 || parameters[2] == 0) throw new HidppError(0x0B, "out of range");
                SleepTimers = parameters.Take(3).ToArray();
                return none;
            case 0x020D0: return new byte[] { 0, 0, 0xFA, 0x06, 0x00, 0xF1, 0, 1, 0, 0, 16, 0, 0 };
            // The direction, ten bands and three bytes more: one past what a single frame holds.
            case 0x020D1:
                FakeCenturion.Need(parameters, 2);
                if (parameters[1] != 0) throw new HidppError(0x0B, "out of range");
                return new[] { parameters[0] }.Concat(BandBytes).Concat(new byte[3]).ToArray();
            case 0x020D2:
                FakeCenturion.Need(parameters, 53);
                if (parameters[0] != 0 || parameters[1] != 0 || parameters[2] != 0) throw new HidppError(0x0B, "out of range");
                BandBytes = parameters.Skip(3).Take(50).ToArray();
                return none;
            case 0x020D3: return new byte[] { 0 };
            case 0x06010: return new byte[] { 0 };
            case 0x06011: FakeCenturion.Need(parameters, 1); return none;
            case 0x06040: return new byte[] { 0x01, 0x01, (byte)(Sidetone == 0 ? 0 : 0x39), (byte)Sidetone };
            case 0x06041:
                FakeCenturion.Need(parameters, 3);
                if (parameters[0] != 0x01 || parameters[1] != 0xFF) throw new HidppError(0x0B, "out of range");
                if (parameters[2] < 10) Sidetone = parameters[2];
                return none;
            case 0x06042: return new byte[] { 0, 0, 10 };
            case 0x06110: return new byte[] { 0xF4, 0x0F };
            case 0x06111: return new byte[] { 0 };
            case 0x06180: return new byte[] { 0 };
            case 0x06212: return (byte[])Light.Clone();
            case 0x06213:
                FakeCenturion.Need(parameters, 10);
                if (parameters[0] != 0 || parameters[1] != 0 || parameters[2] > 4) throw new HidppError(0x0B, "out of range");
                Light = parameters.Take(10).ToArray();
                return none;
            case 0x00010: case 0x01040: return base.HeadsetAnswer(featureIndex, fn, parameters);
        }
        throw new HidppError(2, "no such function");
    }
}

// The G735's dongle and headset (docs/research/g735.md): the battery at 2 (TaskbarVitals), 0x0635, 0x0634 and 0x0600 at 0E, 0F and 10
// (logitech-g735-openrgb, battery-hub's scan). The rest of the list, and the sidetone and auto sleep, are the G522's: not known for a
// G735. Colours show only in host mode, under software control, with the streaming effect on; turning off forgets all three.
class FakeG735 : G735Dongle
{
    public int Battery = 41, Sidetone = 4;
    public byte[] SleepTimers = { 0x1E, 0x01, 0x10 };
    public bool Charging;
    // An A30's sidetone, with two microphones.
    public bool TwoMicrophones;
    // A feature whose fn 1 is refused.
    public int Refusing = -1;
    public bool HostMode, Controlled, Streaming;
    // By zone, null while the headset runs its own lighting.
    public int[] Shown;
    int[] sent;
    bool off;
    // Off, its dongle refuses calls rather than leave them unanswered.
    public bool RefusesWhenOff;
    readonly Queue<byte[]> replies = new Queue<byte[]>();
    static readonly int[] Features =
    {
        0x0000, 0x0001, 0x0104, 0x0100, 0x010A, 0x0004, 0x0101, 0x0108, 0x0601, 0x0604, 0x0200, 0x0609, 0x0201, 0x060B, 0x0635, 0x0634, 0x0600
    };

    public bool Off
    {
        get { return off; }
        set { off = value; if (off) { HostMode = Controlled = Streaming = false; Shown = null; } }
    }

    public override void Dispose() { }

    protected override void WriteFrame(byte[] frame)
    {
        Latency.Pause();
        if (off && !RefusesWhenOff || frame.Length != FrameLength || !frame.Take(16).SequenceEqual(Frame(0, 0, new byte[0]).Take(16))) return;
        byte featureIndex = frame[16], tag = frame[17];
        try { Reply(new[] { featureIndex, tag }.Concat(Answer(featureIndex, tag >> 4, frame.Skip(18).Take(29).ToArray()))); }
        catch (HidppError ex) { Reply(new byte[] { 0xFF, featureIndex, tag, (byte)ex.Code }); }
    }

    protected override byte[] ReadFrame(DateTime deadline) { return replies.Count == 0 ? null : replies.Dequeue(); }

    void Reply(IEnumerable<byte> message)
    {
        var frame = new byte[FrameLength];
        new byte[] { 0xF2, 0x00, 0x00, 0x0C, 0x1E, 0x82, 0x40, 0x00, 0x00, 0xF2, 0x00, 0x13 }.CopyTo(frame, 0);
        message.ToArray().CopyTo(frame, 16);
        replies.Enqueue(frame);
    }

    byte[] Answer(byte featureIndex, int fn, byte[] parameters)
    {
        var none = new byte[0];
        if (off) throw new HidppError(0x04, "off");
        int feature = featureIndex < Features.Length ? Features[featureIndex] : -1;
        if (feature == Refusing && fn == 1) throw new HidppError(0x0B, "out of range");
        switch (feature << 4 | fn)
        {
            case 0x00000: return FakeCenturion.Lookup(Features, parameters, (byte)((parameters[0] << 8 | parameters[1]) == 0x0108 ? 4 : 2));
            case 0x00010: return new[] { (byte)Features.Length };
            case 0x00011:
                if (parameters[0] >= Features.Length) throw new HidppError(0x0B, "out of range");
                return new byte[] { 1, (byte)(Features[parameters[0]] >> 8), (byte)Features[parameters[0]], 0, 2 };
            case 0x01040: return new byte[] { (byte)Battery, 0x1E, (byte)(Charging ? 1 : 0) };
            case 0x01080: return (byte[])SleepTimers.Clone();
            case 0x01081: SleepTimers = parameters.Take(3).ToArray(); return none;
            case 0x06040: return TwoMicrophones ? new byte[] { 2, 0, 30, 1, 3 } : new byte[] { 0x01, 0x01, 0x39, (byte)Sidetone };
            case 0x06041:
                if (parameters[0] != 0x01 || parameters[1] != 0xFF || parameters[2] > 9) throw new HidppError(0x0B, "out of range");
                Sidetone = parameters[2];
                return none;
            case 0x06042: return new byte[] { 0, 0, 10 };
            case 0x06341:
                HostMode = parameters[0] == 0x02;
                if (!HostMode) { Streaming = false; Shown = null; }
                return none;
            case 0x06342: return new byte[] { (byte)(HostMode ? 2 : 1) };
            case 0x06005: Controlled = parameters[1] != 0; return none;
            case 0x06001:
                if (!Controlled) throw new HidppError(5, "not allowed");
                Streaming = parameters[0] == 0xFF && parameters[1] == 0x05 && parameters[12] == 0x01;
                return none;
            case 0x06351:
                sent = new[] { 0, 1 }.Select(zone => parameters[4 * zone + 1] << 16 | parameters[4 * zone + 2] << 8 | parameters[4 * zone + 3]).ToArray();
                return none;
            case 0x06357: if (HostMode && Streaming) Shown = sent; return none;
        }
        throw new HidppError(feature < 0 ? 5 : 2, "unknown");
    }
}

class FakeHeadset : Hidpp
{
    public int Sidetone = 30, AutoOffMinutes = 30;
    // The PRO X's equalizer, from its report: ten bands from 32 Hz to 16 kHz, 12 dB up or down, stored as below.
    public sbyte[] Bands = { 0, 0, 0, 0, 0, 1, 3, 5, 6, 6 };
    public int Persistence = -1;
    // The G733's equalizer, which refuses persistence 0 and 1 (oma-logitech).
    public bool StoredOnly;
    // A headset whose 0x1F20 has no auto-off, as an old one may.
    public bool NoAutoOff;
    // One that leaves the call unanswered.
    public bool SilentAutoOff;
    // Its dongle then refuses each call, as OpenLogi captured of a G733 (docs/research/dvize.md).
    public bool Off;
    static readonly int[] Frequencies = { 32, 64, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
    // The G733's lights (0x8070 at index 4, with Lights), from its report: zone 0 the logo (location FF 02), 1 the strips (FF 01),
    // each with Off, Static, Breathe and Cycle as these fn 2 replies, fn 14 readable, the startup effect on. Each zone runs Cycle at
    // first; Slots and Parameters are what fn 3 set, LightPersistence its last byte.
    public bool Lights;
    // A G733 whose 0x8070 fn 0 answers an internal error, as some 0AFE firmware does (libratbag).
    public bool LightsInfoRefused;
    // Its fn 14 not answered.
    public bool SilentLights;
    public int[] Slots = { 3, 3 };
    public byte[][] Parameters = { new byte[] { 0, 0, 0, 0, 0, 0x27, 0x10, 100, 0, 0 }, new byte[] { 0, 0, 0, 0, 0, 0x27, 0x10, 100, 0, 0 } };
    public int LightPersistence = -1;
    public bool Startup = true;
    static readonly byte[][] Effects =
    {
        new byte[] { 0x00, 0x00, 0x00, 0x00 }, new byte[] { 0x00, 0x01, 0x00, 0x01 },
        new byte[] { 0x00, 0x0A, 0xC1, 0x15, 0x00, 0x04 }, new byte[] { 0x00, 0x03, 0xC0, 0x05, 0x00, 0x06 }
    };

    public FakeHeadset() : base(false) { }

    // The demo's G733 by its USB id: an equalizer that refuses persistence 0 and 1, and lights.
    public static FakeHeadset For(FoundDevice found)
    {
        bool g733 = found.Path != null && found.Path.IndexOf("pid_0ab5", StringComparison.OrdinalIgnoreCase) >= 0;
        return new FakeHeadset { StoredOnly = g733, Lights = g733 };
    }

    public override void Dispose() { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        var reply = new byte[16];
        if (featureIndex == 0)
        {
            int id = parameters[0] << 8 | parameters[1];
            reply[0] = (byte)(id == 0x8300 ? 1 : id == 0x1F20 ? 2 : id == 0x8310 ? 3 : id == 0x8070 && Lights ? 4 : 0);
        }
        else if (Off) throw new HidppError(5, "internal error");
        else if (featureIndex == 4)
        {
            int zone = parameters.Length > 0 ? parameters[0] : 0;
            if (fn != 0 && fn != 4 && fn != 5 && zone > 1) throw new HidppError(2, "invalid argument");
            if (fn == 0 && LightsInfoRefused) throw new HidppError(5, "internal error");
            if (fn == 14 && SilentLights) throw new TimeoutException("no answer");
            if (fn == 0) { reply[0] = 2; reply[2] = 0x01; reply[4] = 0x03; }
            if (fn == 1) { reply[0] = (byte)zone; reply[1] = 0xFF; reply[2] = (byte)(zone == 0 ? 2 : 1); reply[3] = 4; }
            if (fn == 2)
            {
                if (parameters[1] > 3) throw new HidppError(2, "invalid argument");
                reply[0] = (byte)zone;
                reply[1] = parameters[1];
                Array.Copy(Effects[parameters[1]], 0, reply, 2, Effects[parameters[1]].Length);
            }
            if (fn == 3)
            {
                if (parameters[1] > 3) throw new HidppError(2, "invalid argument");
                Slots[zone] = parameters[1];
                Parameters[zone] = parameters.Skip(2).Take(10).ToArray();
                LightPersistence = parameters[12];
            }
            if (fn == 14) { reply[0] = (byte)zone; reply[1] = (byte)Slots[zone]; Array.Copy(Parameters[zone], 0, reply, 2, 10); }
            if (fn == 4) { reply[0] = parameters[0]; reply[1] = parameters[1]; reply[2] = (byte)(Startup ? 1 : 2); }
            if (fn == 5) Startup = parameters[2] == 1;
        }
        else if (featureIndex == 3)
        {
            if (fn == 0) { reply[0] = (byte)Bands.Length; reply[1] = 12; reply[2] = 1; }
            if (fn == 1)
            {
                reply[0] = parameters[0];
                for (int i = 0; i < 7 && parameters[0] + i < Frequencies.Length; i++)
                {
                    reply[1 + 2 * i] = (byte)(Frequencies[parameters[0] + i] >> 8);
                    reply[2 + 2 * i] = (byte)Frequencies[parameters[0] + i];
                }
            }
            if (fn == 2) for (int i = 0; i < Bands.Length; i++) reply[i] = (byte)Bands[i];
            if (fn == 3 && StoredOnly && parameters[0] != 2) throw new HidppError(2, "invalid argument");
            if (fn == 3) { Persistence = parameters[0]; for (int i = 0; i < Bands.Length; i++) Bands[i] = (sbyte)parameters[1 + i]; }
        }
        else if (featureIndex == 1) { if (fn == 0) reply[0] = (byte)Sidetone; if (fn == 1) Sidetone = parameters[0]; }
        else if (featureIndex == 2)
        {
            if (fn == 0) { reply[0] = 0x0F; reply[1] = 0x56; reply[2] = 1; }
            if (fn != 0 && SilentAutoOff) throw new TimeoutException("no answer");
            if (fn != 0 && NoAutoOff) throw new HidppError(7, "HID++ error 0x07");
            if (fn == 1) reply[0] = (byte)AutoOffMinutes;
            if (fn == 2) AutoOffMinutes = parameters[0];
        }
        return reply;
    }
}

// Answers like the MX Master 3S, MX Keys S and MX Creative Keypad in OpenLogi's captures and the keypad's report, and the
// MX Mechanical Mini in its report: a device only calls the features its FoundDevice lists.
class FakeOther : Hidpp
{
    static readonly Dictionary<int, byte> Index = new Dictionary<int, byte>
    {
        { 0x8040, 2 }, { 0x2201, 3 }, { 0x2110, 4 }, { 0x2121, 5 }, { 0x2150, 6 }, { 0x1982, 7 }, { 0x1814, 8 }, { 0x1815, 9 }, { 0x4540, 10 }, { 0x40A3, 11 },
        { 0x4521, 12 }, { 0x1B04, 13 }, { 0x4600, 14 }, { 0x4531, 15 }, { 0x6501, 16 }, { 0x1C00, 17 }, { 0x40A2, 18 }
    };
    // 0x1B04's fn 1 rows: five of the MX Mechanical Mini's controls (docs/mx-key-bindings.md), as Logi Options+ left them: F1
    // (Easy-Switch, not divertable), F4, F5, Vol- and Page Up, with F4, Vol- and Page Up diverted. Remaps holds what fn 3 remapped
    // each to (0: itself).
    byte[][] Controls = new[] { 0x00D1, 0x00E2, 0x00E3, 0x00E8, 0x011A }
        .Zip(new byte[] { 0x0A, 0x3A, 0x3A, 0x34, 0x30 }, (id, flags) => new byte[] { (byte)(id >> 8), (byte)id, 0, 0, flags, 0, 0, 0, 0x04 })
        .ToArray();
    public byte[] Reporting = { 0x00, 0x01, 0x00, 0x01, 0x01 };
    public int[] Remaps = new int[5];
    // 0x6501: natural scrolling (gesture 45, on) and the thumb wheel (gesture 46, on, divertable), as Solaar's dump of an MX Master
    // lists them; a bit each in fn 1 (on) and fn 3 (diverted).
    public byte Gestures = 0x03, DivertedGestures;
    public byte WheelMode = 2;
    // 0x1982 fn 2 b0, the backlight's levels.
    public byte Levels = 8;
    // fn 0 reads the stored level as 0 while the backlight is off, as a real MX Mechanical Mini did for the macOS port.
    public bool NoLevelWhileOff;
    // 0x1C00: a key each, with what fn 3 reads for it from b3: action, code (2 bytes), modifiers, status (bit 0: changed).
    public int[] PersistentKeys = new int[0];
    public byte[][] Persistent = new byte[0][];
    byte[][] persistentDefaults = new byte[0][];
    // 0x1815's computers: null is one not paired.
    public string[] HostNames = { "Desk PC", "MacBook", null };
    // 0x2201 fn 1: the MX Master 3S's DPIs, 200 to 8000 in steps of 50.
    public byte[] DpiList = { 0x00, 0x00, 0xC8, 0xE0, 0x32, 0x1F, 0x40 };
    // 0x4521 fn 0: Caps Lock, Scroll Lock, Insert and the Windows key, as on the MX Mechanical Mini.
    public byte Disableable = 0x1D;
    public int Bright = 100, Dpi = 1000, Shift = 10, Wheel, ThumbInvert, Level = 3, Host, Effect, MediaKeys = 1, DisabledKeys;
    // The Craft's crown, reporting natively (2: diverted to software, as Logi Options+ leaves it) with its ratchet on; and its layout
    // for each computer (0x4531: Windows, macOS, iOS, as in Solaar issue #1644).
    public byte CrownReporting = 1, CrownRatchet = 2;
    public byte[] Platforms = { 0, 0, 0 };
    public int[] PlatformSystems = { 0x0100, 0x2000, 0x4000 };
    public bool RefuseDpi;
    // Out of reach (switched to another computer, off): every call times out, as a real device's would.
    public bool Away;
    // An MX Keys S's 0x1982 fn 0, from its report: manual, level 3, fading after 30 s, 30 s and 300 s.
    public byte[] Backlight = { 0x01, 0x1D, 0x3D, 0x03, 0x00, 0x03, 0x06, 0x00, 0x06, 0x00, 0x3C, 0x00, 0x00, 0x00, 0x00, 0x00 };

    // A Swiss layout, like the MX Mechanical Mini's report.
    public byte LayoutCode = 0x0D;

    public FakeOther() : base(false) { }

    // The MX Master's eight controls and how they report, from its report (docs/reports/mxmaster-4069.txt): Logi Options+ left Back,
    // Forward, the gesture button (raw XY too) and the wheel mode button diverted.
    public static FakeOther MxMaster()
    {
        var device = new FakeOther();
        device.Controls = new[]
        {
            "005000380100010100", "005100390100010100", "0052003A3100030701", "0053003C3100020301",
            "0056003E3100020301", "00C300A93100030701", "00C4009D3100030701", "00D700B4A000040003"
        }.Select(FakeHidpp.Hex).ToArray();
        device.Reporting = new byte[] { 0x00, 0x00, 0x00, 0x01, 0x01, 0x11, 0x01, 0x00 };
        device.Remaps = new int[8];
        return device;
    }

    // The Craft (docs/reports/craft-4066.txt): its 24 controls and how they report, Logi Options+ having diverted all 17 keys but the
    // backlight's two; its backlight only on and off; and 0x1C00's 17 keys, in 0x1B04's order (Solaar's dump of a Craft lists the same).
    // What fn 3 reads for a key no one changed isn't in a report: these are what Logi Options+ shows the keys doing on Windows.
    public static FakeOther Craft()
    {
        var device = new FakeOther();
        device.Controls = new[]
        {
            "00D100AE6400000000", "00D200AF6400000000", "00D300B06400000000", "00C700A37A01000000", "00C800A47A02000000",
            "00E000BF7A03000000", "00E100C07A04000000", "006E00437A05000000", "00E200C17A06000000", "00E300C27A07000000",
            "00E400067A08000000", "00E500047A09000000", "00E600057A0A000000", "00E700037A0B000000", "00E800027A0C000000",
            "00E900017400000000", "000A000A7400000000", "00BF009B7400000000", "00EA00C37400000000", "006F00447400000000",
            "00EC00B86400000000", "00EB00B66400000000", "00DE00620200000000", "003400620400000000"
        }.Select(FakeHidpp.Hex).ToArray();
        device.Reporting = Enumerable.Range(0, 24).Select(index => (byte)(index >= 3 && index < 20 && index != 8 && index != 9 ? 1 : 0)).ToArray();
        device.Remaps = new int[24];
        device.Backlight = new byte[] { 0x01, 0x01, 0x01, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        device.Levels = 16;
        device.Level = 9;
        device.PersistentKeys = new[] { 0xC7, 0xC8, 0xE0, 0xE1, 0x6E, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x0A, 0xBF, 0xEA, 0x6F };
        // Brightness, Task View (Win+Tab), Action Center (Win+A), Show desktop (Win+D), the backlight (the keyboard's own), the media
        // keys, Calculator, Print Screen, the context menu key, Lock (Win+L).
        device.persistentDefaults = new[]
        {
            "0700700000", "07006F0000", "01002B0800", "0100040800", "0100070800", "0800010000", "0800020000", "0700B60000",
            "0700CD0000", "0700B50000", "0700E20000", "0700EA0000", "0700E90000", "0701920000", "0100460000", "0100650000",
            "01000F0800"
        }.Select(FakeHidpp.Hex).ToArray();
        device.Persistent = device.persistentDefaults.Select(action => (byte[])action.Clone()).ToArray();
        return device;
    }

    // The Signature M650 (docs/reports/signaturem650-b02a.txt): its six controls and how they report, Logi Options+ having diverted
    // Back and Forward; 400 to 4000 DPI in steps of 100.
    public static FakeOther M650()
    {
        var device = new FakeOther();
        device.Controls = new[]
        {
            "005000380100010004", "005100390100010004", "0052003A3100030705", "0053003C310002030D", "0056003E310002030D",
            "00D700B4A000040003"
        }.Select(FakeHidpp.Hex).ToArray();
        device.Reporting = new byte[] { 0x00, 0x00, 0x00, 0x01, 0x01, 0x00 };
        device.Remaps = new int[6];
        device.DpiList = new byte[] { 0x00, 0x01, 0x90, 0xE0, 0x64, 0x0F, 0xA0 };
        device.HostNames = new[] { "Desk PC" };
        return device;
    }

    // The Pebble Keys 2 K380s (docs/reports/pebblekeys2k380s-b377.txt): its 15 controls and how they report, Logi Options+ having
    // diverted F4 to F12 and Volume up; Caps Lock, Insert and the Windows key can be disabled; the second computer isn't paired (it
    // reads layout FF); four layouts, ChromeOS the fourth. The report came from the third computer, a Mac; here the first is in use.
    public static FakeOther K380s()
    {
        var device = new FakeOther();
        device.Controls = new[]
        {
            "00D100AE0A01000004", "00D200AF0A02000004", "00D300B00A03000004", "006E00433A04000004", "00D400B13A05000004",
            "00CE00AB3A06000004", "010300D83A07000004", "010800DD3A08000004", "010A00DF3A09000004", "00E500043A0A000004",
            "00E700033A0B000004", "00E800023A0C000004", "00E900013400000004", "011700EC2400000004", "00DE00620000000004"
        }.Select(FakeHidpp.Hex).ToArray();
        device.Reporting = Enumerable.Range(0, 15).Select(index => (byte)(index >= 3 && index <= 12 ? 1 : 0)).ToArray();
        device.Remaps = new int[15];
        device.Disableable = 0x19;
        device.HostNames = new[] { "Desk PC", null, "MacBook" };
        device.Platforms = new byte[] { 0, 0xFF, 1 };
        device.PlatformSystems = new[] { 0x1500, 0x2000, 0x4000, 0x0800 };
        device.LayoutCode = 0x02;
        return device;
    }

    // The MX Mechanical Mini's 0x1982 on firmware 72.00 (v2), from its first report: on, and neither automatic nor set by
    // software in what it supports.
    public static readonly byte[] FirstMiniBacklight = { 0x01, 0x05, 0x05, 0x7F, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

    // The MX Mechanical Mini on firmware 72.03 (v3), from its report: manual, level 7, the seven effects, fading after 10 min. The
    // MX Mechanical on firmware 71.03 (v3), from its report: automatic, battery saving, the seven effects, fading after 30 s, 30 s
    // and 300 s, level 2 of 8 lit and Random.
    public static FakeOther For(FoundDevice found)
    {
        if (OtherDevice.Picture(found) == "craft.json") return Craft();
        if (OtherDevice.Picture(found) == "k380.json") return K380s();
        if (found.ShortName.StartsWith("Signature M650", StringComparison.OrdinalIgnoreCase)) return M650();
        var device = new FakeOther();
        if (OtherDevice.Picture(found) == "mx-mechanical.json")
        {
            device.Backlight = new byte[] { 0x01, 0x0D, 0x3D, 0x7F, 0x00, 0x02, 0x06, 0x00, 0x06, 0x00, 0x3C, 0x00, 0, 0, 0, 0 };
            device.Level = 2;
            device.Effect = 5;
            return device;
        }
        if (OtherDevice.Picture(found) != "mx-mechanical-mini.json") return device;
        device.Backlight = new byte[] { 0x01, 0x1D, 0x3D, 0x7F, 0x00, 0x07, 0x78, 0x00, 0x78, 0x00, 0x78, 0x00, 0, 0, 0, 0 };
        device.Level = 7;
        device.NoLevelWhileOff = true;
        return device;
    }

    public override void Dispose() { }

    protected override void Write(byte featureIndex, int fn, byte[] parameters)
    {
        if (featureIndex == Index[0x1814] && fn == 1) Host = parameters[0];
    }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        Latency.Pause();
        if (Away) throw new TimeoutException("No answer from the device");
        var reply = new byte[16];
        if (featureIndex == 0)
        {
            byte index; reply[0] = Index.TryGetValue(parameters[0] << 8 | parameters[1], out index) ? index : (byte)0; return reply;
        }
        int id = Index.First(pair => pair.Value == featureIndex).Key;
        switch (id)
        {
            case 0x8040:
                if (fn == 0) { reply[1] = 100; reply[2] = 0x65; reply[3] = 0x10; }
                if (fn == 1) { reply[0] = (byte)(Bright >> 8); reply[1] = (byte)Bright; }
                if (fn == 2) Bright = parameters[0] << 8 | parameters[1];
                break;
            case 0x2201:
                if (fn == 1) Array.Copy(DpiList, reply, DpiList.Length);
                if (fn == 2) { reply[1] = (byte)(Dpi >> 8); reply[2] = (byte)Dpi; reply[3] = 0x03; reply[4] = 0xE8; }
                if (fn == 3 && RefuseDpi) throw new HidppError(5, "refused");
                if (fn == 3) Dpi = parameters[1] << 8 | parameters[2];
                break;
            case 0x2110:
                if (fn == 1 && parameters[0] != 0) WheelMode = parameters[0];
                if (fn == 1 && parameters[1] != 0) Shift = parameters[1];
                reply[0] = WheelMode; reply[1] = (byte)Shift; reply[2] = 10;
                break;
            case 0x6501:
                if (fn == 0 && parameters[1] == 0) { reply[0] = 0xA1; reply[1] = 45; reply[2] = 0xA3; reply[3] = 46; reply[4] = 0x01; }
                if (fn == 2) Gestures = (byte)(Gestures & ~parameters[2] | parameters[3] & parameters[2]);
                if (fn == 4) DivertedGestures = (byte)(DivertedGestures & ~parameters[2] | parameters[3] & parameters[2]);
                if (fn == 1 || fn == 2) reply[0] = Gestures;
                if (fn == 3 || fn == 4) reply[0] = DivertedGestures;
                break;
            case 0x2121:
                if (fn == 0) { reply[0] = 15; reply[1] = 0x0C; reply[2] = 24; reply[3] = 26; }
                if (fn == 2) Wheel = parameters[0];
                if (fn == 1 || fn == 2) reply[0] = (byte)Wheel;
                break;
            case 0x2150:
                if (fn == 2) ThumbInvert = parameters[1] & 1;
                if (fn == 1 || fn == 2) reply[1] = (byte)ThumbInvert;
                break;
            case 0x1982:
                if (fn == 0) Array.Copy(Backlight, reply, 16);
                if (fn == 0 && NoLevelWhileOff && (Backlight[0] & 1) == 0) reply[5] = 0;
                if (fn == 1)
                {
                    Backlight[0] = parameters[0]; Backlight[1] = parameters[1]; Backlight[5] = parameters[3];
                    if (parameters[2] != 0xFF) Effect = parameters[2];
                    Array.Copy(parameters, 4, Backlight, 6, 6);
                    if ((parameters[1] >> 3 & 3) == 3) Level = parameters[3];
                }
                if (fn == 2)
                {
                    reply[0] = Levels; reply[1] = (byte)Level;
                    reply[2] = (byte)((Backlight[0] & 1) == 0 ? 0 : (Backlight[1] >> 3 & 3) == 1 ? 2 : 5);
                    reply[3] = (byte)Effect;
                }
                break;
            case 0x1814:
                if (fn == 0) { reply[0] = (byte)HostNames.Length; reply[1] = (byte)Host; reply[2] = 1; }
                break;
            case 0x4540:
                if (fn == 0) reply[0] = LayoutCode;
                break;
            case 0x40A2:
                if (fn == 1) MediaKeys = parameters[0];
                reply[0] = (byte)MediaKeys; reply[1] = 1;
                break;
            case 0x40A3:
                if (fn == 1) MediaKeys = parameters[1];
                reply[0] = parameters[0]; reply[1] = (byte)MediaKeys; reply[2] = 1; reply[3] = 1;
                break;
            case 0x1B04:
                {
                    if (fn == 0) { reply[0] = (byte)Controls.Length; break; }
                    int control = fn == 1 ? parameters[0]
                        : Array.FindIndex(Controls, row => row[0] == parameters[0] && row[1] == parameters[1]);
                    if (fn == 1) { Array.Copy(Controls[control], reply, Controls[control].Length); break; }
                    reply[0] = Controls[control][0];
                    reply[1] = Controls[control][1];
                    if (fn == 3 && (parameters[3] != 0 || parameters[4] != 0))
                        Remaps[control] = parameters[3] << 8 | parameters[4];
                    // fn 3: each flag (bits 0, 2, 4, 6) changes only with its valid bit, one above.
                    if (fn == 3)
                        for (int flag = 1; flag < 0x100; flag <<= 2)
                            if ((parameters[2] & flag << 1) != 0) Reporting[control] = (byte)(Reporting[control] & ~flag | parameters[2] & flag);
                    int remap = Remaps[control] != 0 ? Remaps[control] : reply[0] << 8 | reply[1];
                    if (fn == 2 || fn == 3) { reply[2] = Reporting[control]; reply[3] = (byte)(remap >> 8); reply[4] = (byte)remap; }
                    break;
                }
            case 0x4600:
                if (fn == 2 && parameters[0] != 0) CrownReporting = parameters[0];
                if (fn == 2 && parameters[1] != 0) CrownRatchet = parameters[1];
                if (fn == 0) { reply[0] = 0x07; reply[1] = 0x0F; reply[3] = 24; reply[5] = 24; }
                if (fn == 1) { reply[0] = CrownReporting; reply[1] = CrownRatchet; reply[2] = 0x40; }
                break;
            case 0x4531:
                if (fn == 0)
                {
                    reply[0] = 0x03; reply[2] = reply[3] = (byte)PlatformSystems.Length; reply[4] = (byte)Platforms.Length;
                    reply[5] = (byte)Host; reply[6] = Platforms[Host];
                }
                if (fn == 1)
                {
                    reply[0] = parameters[0]; reply[1] = parameters[0];
                    reply[2] = (byte)(PlatformSystems[parameters[0]] >> 8); reply[3] = (byte)PlatformSystems[parameters[0]];
                }
                if (fn == 3) Platforms[parameters[0]] = parameters[1];
                if (fn == 2 || fn == 3) { reply[0] = parameters[0]; reply[2] = Platforms[parameters[0]]; reply[3] = 3; }
                break;
            case 0x1C00:
                {
                    // fn 0: keys and consumer codes (0x0041), as Solaar's settings take the Craft's.
                    if (fn == 0) { reply[1] = 0x41; break; }
                    if (fn == 1) { reply[0] = (byte)PersistentKeys.Length; reply[1] = 3; break; }
                    if (fn == 2) { reply[1] = (byte)PersistentKeys[parameters[0]]; break; }
                    int key = Array.IndexOf(PersistentKeys, parameters[0] << 8 | parameters[1]);
                    if (key < 0) throw new HidppError(2, "invalid argument");
                    if (fn == 4) Persistent[key] = new[] { parameters[3], parameters[4], parameters[5], parameters[6], (byte)1 };
                    if (fn == 5) Persistent[key] = (byte[])persistentDefaults[key].Clone();
                    if (fn == 3) { reply[0] = parameters[0]; reply[1] = parameters[1]; reply[2] = parameters[2]; Array.Copy(Persistent[key], 0, reply, 3, 5); }
                    break;
                }
            case 0x4521:
                if (fn == 2) DisabledKeys = parameters[0];
                reply[0] = fn == 0 ? Disableable : (byte)DisabledKeys;
                break;
            case 0x1815:
                if (fn == 0) { reply[0] = 0x1F; reply[1] = 0x0E; reply[2] = (byte)HostNames.Length; reply[3] = 0xFF; }
                if (fn == 1)
                {
                    bool paired = parameters[0] < HostNames.Length && HostNames[parameters[0]] != null;
                    reply[0] = parameters[0]; reply[1] = (byte)(paired ? 1 : 0); reply[2] = 5;
                    reply[4] = (byte)(paired ? HostNames[parameters[0]].Length : 0); reply[5] = 32;
                }
                if (fn == 3 && parameters[0] < HostNames.Length && HostNames[parameters[0]] != null)
                {
                    reply[0] = parameters[0]; reply[1] = parameters[1];
                    var name = System.Text.Encoding.UTF8.GetBytes(HostNames[parameters[0]]);
                    for (int offset = 0; offset < 14 && parameters[1] + offset < name.Length; offset++)
                        reply[2 + offset] = name[parameters[1] + offset];
                }
                break;
        }
        return reply;
    }
}

// The devices --demo finds in place of a scan; DeviceTable gives each its simulated device from this file.
static class DemoDevices
{
    // --few: a keyboard, a mouse, a headset and a light, for the site's and README's screenshots.
    public static bool Few;
    static readonly string[] FewKeys = { "demo|keyboard", "demo|mouse", "demo|headset", "demo|litra" };

    public static List<FoundDevice> Scan()
    {
        Thread.Sleep(400);
        var all = new List<FoundDevice>
        {
            new FoundDevice { Key = "demo|keyboard", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard",
                Link = "LIGHTSPEED", WirelessId = 0x40B4, Battery = 82, Firmware = "MPK 25.02, build 0016",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B05, 0x1B10, 0x4523, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g915full", Name = "G915 LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 2, WirelessId = 0x407C, Battery = 40, BatteryFromVoltage = true, Millivolts = 3780,
                Firmware = "MPK 12.01, build 0019",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x4522, 0x8040, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|g915", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E, Battery = 70, BatteryFromVoltage = true, Millivolts = 3923,
                Firmware = "MPK 14.01, build 0021",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x4522, 0x8040, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|g915x", Name = "G915 X LIGHTSPEED", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 2, WirelessId = 0x40B5, Battery = 68, Firmware = "MPK 27.00, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g915xtkl", Name = "G915 X LIGHTSPEED TKL", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 3, WirelessId = 0x40B6, Battery = 91, Firmware = "MPK 27.00, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g815", Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 31.02, build 0018",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8040, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|g512x", Name = "G512 X 75", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 81.05, build 0020",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B08, 0x1B10, 0x1B20, 0x4523, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g316x98", Name = "G316 X 98", Kind = "keyboard", Link = "USB", Index = 0xFF,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g316x75", Name = "G316 X 75", Kind = "keyboard", Link = "USB", Index = 0xFF,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g515rapid", Name = "G515 RAPID TKL", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 78.00, build 0004",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B05, 0x1B08, 0x1B10, 0x4523, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            // Nearly empty, with a level and no percentage, as the one in #73.
            new FoundDevice { Key = "demo|proxtkl", Name = "PRO X TKL LIGHTSPEED", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B0, Battery = 5, BatteryLevels = 4,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8060, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|g715", Name = "G715 Wireless Gaming Keyboard", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40A2, Battery = 64,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4522, 0x4540, 0x8010, 0x8040, 0x8060, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|prox60", Name = "PRO X 60", Kind = "keyboard",
                Link = "LIGHTSPEED", Index = 5, WirelessId = 0x40C1, Battery = 77, Firmware = "MPK 21.01, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 } },
            new FoundDevice { Key = "demo|g512", Name = "G512 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 38.03, build 0015",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            new FoundDevice { Key = "demo|g413", Name = "G413 Silver Mechanical Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 14.00, build 0008",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8070, 0x40A2 } },
            new FoundDevice { Key = "demo|g213", Name = "Gaming Keyboard G213", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 12.01, build 0007",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8070 } },
            new FoundDevice { Key = "demo|g513", Name = "G513 Carbon RGB Mechanical Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 38.03, build 0015",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            // Zone keyboards without a key picture yet.
            new FoundDevice { Key = "demo|gprokeyboard", Name = "G PRO RGB Mechanical Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 36.02, build 0011",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            new FoundDevice { Key = "demo|g810", Name = "G810 Orion Spectrum", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 35.04, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            new FoundDevice { Key = "demo|g910", Name = "G910 Orion Spectrum", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 34.01, build 0009",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            new FoundDevice { Key = "demo|g410", Name = "G410 Atlas Spectrum", Kind = "keyboard",
                Link = "USB", Index = 0xFF, Firmware = "U1 33.00, build 0008",
                Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 } },
            new FoundDevice { Key = "demo|g510", Name = "G510s Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c22d&mi_01&col02" },
            new FoundDevice { Key = "demo|g19", Name = "G19 Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c229&mi_01&col02" },
            new FoundDevice { Key = "demo|g710", Name = "G710 Gaming Keyboard", Kind = "keyboard",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24d&mi_01&col03" },
            new FoundDevice { Key = "demo|mouse", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4079, Battery = 52, BatteryFromVoltage = true, Millivolts = 3824,
                Firmware = "MPM 15.02, build 0017",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|superlight", Name = "PRO X SUPERLIGHT", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 7, WirelessId = 0x4093, Battery = 71, Firmware = "MPM 25.01, build 0018",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|g604", Name = "G604 Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 2, WirelessId = 0x4085, Battery = 30, Firmware = "MPM 21.01, build 0014",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1300, 0x1814, 0x1815, 0x1D4B, 0x2121, 0x2201, 0x8060, 0x8070, 0x8100, 0x8110 } },
            new FoundDevice { Key = "demo|g502xplus", Name = "G502 X PLUS", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 3, WirelessId = 0x4099, Battery = 82, Firmware = "MPM 30.00, build 0014",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2121, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|g705", Name = "G705 Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 5, WirelessId = 0x409D, Battery = 96, Firmware = "MPM 28.00, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 } },
            new FoundDevice { Key = "demo|superlight2", Name = "PRO X SUPERLIGHT 2", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 4, WirelessId = 0x40A9, Battery = 63, Firmware = "MPM 31.01, build 0018",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8100 } },
            new FoundDevice { Key = "demo|g903original", Name = "Logitech G903 Wired/Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 10, WirelessId = 0x4067, Battery = 95, BatteryFromVoltage = true, Millivolts = 4135,
                Firmware = "MPM 07.02, build 0013", Models = "USB C086",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x1300, 0x2201, 0x8060, 0x8070, 0x8100, 0x8110 } },
            new FoundDevice { Key = "demo|g703", Name = "G703 Wired/Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 11, WirelessId = 0x4070, Battery = 48, BatteryFromVoltage = true, Millivolts = 3807,
                Firmware = "MPM 14.02, build 0007",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x2230, 0x8060, 0x8070, 0x8100, 0x8110 } },
            new FoundDevice { Key = "demo|g903", Name = "G903 LIGHTSPEED Wireless Gaming Mouse w/ HERO", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 9, WirelessId = 0x4087, Battery = 91, BatteryFromVoltage = true, Millivolts = 4079,
                Firmware = "MPM 23.01, build 0013",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x1D4B, 0x2121, 0x2201, 0x8060, 0x8071, 0x8100, 0x8110 } },
            new FoundDevice { Key = "demo|g305x", Name = "G305 X SUPERLIGHT", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 8, WirelessId = 0x40BB, Battery = 48, Firmware = "MPM 39.00, build 0012",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8071, 0x8100 } },
            new FoundDevice { Key = "demo|superstrike", Name = "PRO X2 SUPERSTRIKE", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 11, WirelessId = 0x40BD, Battery = 71,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B0C, 0x2202, 0x8061, 0x8100 } },
            new FoundDevice { Key = "demo|dex", Name = "PRO X 2 DEX", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 6, WirelessId = 0x40B8, Battery = 88, Firmware = "MPM 33.00, build 0010",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8100 } },
            new FoundDevice { Key = "demo|g203", Name = "G203 Prodigy Gaming Mouse", Kind = "mouse", Models = "USB C084",
                Link = "USB", Index = 0xFF, Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|g203lightsync", Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse", Models = "USB C092",
                Link = "USB", Index = 0xFF, Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8071, 0x8100 } },
            new FoundDevice { Key = "demo|g502core", Name = "Tunable FPS Gaming Mouse G502", Kind = "mouse", Models = "USB C07D",
                Link = "USB", Index = 0xFF, Firmware = "U 88.02, build 0017",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1300, 0x2201, 0x2230, 0x2240, 0x8060, 0x8100, 0x8110 } },
            new FoundDevice { Key = "demo|g602", Name = "G602", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 1, WirelessId = 0x402C, Battery = 90, Firmware = "RQM 47.00, build 0010",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1D4B, 0x2100, 0x2200, 0x2201, 0x8080, 0x8060, 0x8070 } },
            new FoundDevice { Key = "demo|g600", Name = "G600 Gaming Mouse", Kind = "mouse", Models = "USB C24A",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24a&mi_01&col03" },
            new FoundDevice { Key = "demo|g300", Name = "G300 Gaming Mouse", Kind = "mouse", Models = "USB C246",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c246&mi_01&col03" },
            new FoundDevice { Key = "demo|g9x", Name = "G9x Laser Mouse", Kind = "mouse",
                Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c066&mi_01&col04", Firmware = "58.02, build 0018" },
            new FoundDevice { Key = "demo|g560", Name = "G560 Gaming Speaker", Kind = "device",
                Link = "USB", Index = 0xFF, Firmware = "U1 22.03, build 0023",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070, 0x8010, 0x8310, 0x8320, 0x8040, 0x8305 } },
            new FoundDevice { Key = "demo|powerplay", Name = "POWERPLAY", Kind = "device",
                Link = "LIGHTSPEED", Index = 7, WirelessId = 0x405F, Firmware = "CC 07.00, build 0010",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070 } },
            new FoundDevice { Key = "demo|g29", Name = "G29 Driving Force", Kind = "wheel", Models = "USB C24F",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24f&mi_00" },
            new FoundDevice { Key = "demo|rs50", Name = "RS50 Racing Wheel", Kind = "wheel", Models = "USB C276",
                Link = "USB", Index = 0xFF, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c276&mi_00" },
            new FoundDevice { Key = "demo|litra", Name = "Litra Beam LX", Kind = "light",
                Link = "USB", Index = 0xFF, Firmware = "U1 03.02, build 0011",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1990, 0x8040, 0x8071, 0x8081 } },
            new FoundDevice { Key = "demo|yetiorb", Name = "Yeti Orb", Kind = "microphone", Models = "USB 0AD5",
                Link = "USB", Index = 0xFF, Firmware = "CMI 02.65, build 0000", Path = @"\\?\hid#vid_046d&pid_0ad5&mi_02",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8071, 0x0011, 0x1807 } },
            new FoundDevice { Key = "demo|yetigx", Name = "Yeti GX", Kind = "microphone",
                Link = "USB", Index = 0xFF, Firmware = "02.00",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x0011, 0x00C2, 0x1602, 0x180A, 0x1E81, 0x4610, 0x8040, 0x8071, 0x8081, 0x8370 } },
            new FoundDevice { Key = "demo|mxmaster", Name = "MX Master 3S", Kind = "mouse",
                Link = "Bolt", Index = 2, WirelessId = 0xB034, Battery = 70, Firmware = "RBM 21.00, build 0013",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x2110, 0x2121, 0x2150, 0x2201 } },
            new FoundDevice { Key = "demo|mxkeys", Name = "MX Keys S", Kind = "keyboard",
                Link = "Bolt", Index = 3, WirelessId = 0xB378, Battery = 55, Firmware = "RBK 74.00, build 0024",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x40A3, 0x4521, 0x4540 } },
            new FoundDevice { Key = "demo|mxmini", Name = "MX Mechanical Mini", Kind = "keyboard",
                Link = "Bluetooth", Index = 0xFF, Battery = 50, Firmware = "RBK 72.03, build 0014",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x40A3, 0x4521, 0x4540 } },
            new FoundDevice { Key = "demo|mxmechanical", Name = "MX Mechanical", Kind = "keyboard",
                Link = "Bluetooth", Index = 0xFF, Battery = 30, Firmware = "RBK 71.03, build 0021",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x1B04, 0x40A3, 0x4521, 0x4531, 0x4540 } },
            new FoundDevice { Key = "demo|craft", Name = "Craft Advanced Keyboard", Kind = "keyboard",
                Link = "Unifying", Index = 1, WirelessId = 0x4066, Battery = 90, Firmware = "MPK 07.01, build 0015",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1814, 0x1815, 0x1982, 0x1B04, 0x1C00, 0x40A3, 0x4521, 0x4531, 0x4600 } },
            new FoundDevice { Key = "demo|k380s", Name = "Pebble Keys 2 K380s", Kind = "keyboard",
                Link = "Bluetooth", Index = 0xFF, Battery = 100, Firmware = "RBK 80.00, build 0011",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B04, 0x1814, 0x1815, 0x40A3, 0x4521, 0x4531, 0x4540 } },
            new FoundDevice { Key = "demo|m650", Name = "Signature M650", Kind = "mouse",
                Link = "Bolt", Index = 4, WirelessId = 0xB02A, Battery = 100, Firmware = "RBM 16.10, build 0014",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B04, 0x1815, 0x2201 } },
            new FoundDevice { Key = "demo|keypad", Name = "MX Creative Keypad", Kind = "device",
                Link = "USB", Index = 0xFF, Firmware = "U1 66.00, build 0017",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B04, 0x8040 } },
            new FoundDevice { Key = "demo|g305", Name = "G305 Lightspeed Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 6, WirelessId = 0x4074, Battery = 90, BatteryLevels = 4, Firmware = "RQM 68.02, build 0021",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1D4B, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|g502", Name = "G502 LIGHTSPEED Wireless Gaming Mouse", Kind = "mouse",
                Link = "LIGHTSPEED", Index = 3, WirelessId = 0x407F, Battery = 83, BatteryFromVoltage = true, Millivolts = 4020,
                Firmware = "MPM 16.01, build 0020",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|g9", Name = "G9 Laser Mouse", Kind = "mouse",
                Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c048&mi_01&col04", Firmware = "50.00, build 0029" },
            new FoundDevice { Key = "demo|g700s", Name = "G700s Gaming Mouse", Kind = "mouse",
                Link = "Wireless", Index = 1, WirelessId = 0x102A, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c531&mi_01&col02",
                Models = "Wireless 102A", Firmware = "79.02, build 0016" },
            new FoundDevice { Key = "demo|g700s-usb", Name = "G700s Rechargeable Gaming Mouse", Kind = "mouse",
                Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c07c&mi_01&col04", Firmware = "79.02, build 0016" },
            new FoundDevice { Key = "demo|g500s", Name = "G500s Laser Gaming Mouse", Kind = "mouse",
                Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c24e&mi_01&col04", Firmware = "86.01, build 0003" },
            new FoundDevice { Key = "demo|g502hero", Name = "G502 HERO Gaming Mouse", Kind = "mouse",
                Link = "USB", Index = 0xFF, Models = "USB C08B", Firmware = "U1 69.00, build 0009",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8070, 0x8100 } },
            new FoundDevice { Key = "demo|headset", Name = "PRO X Wireless Gaming Headset", Kind = "headset",
                Link = "LIGHTSPEED", Index = 0xFF, Battery = 71, BatteryFromVoltage = true, Millivolts = 3926,
                Firmware = "U1 12.01, build 0203",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8310, 0x8300, 0x1F20 } },
            // From its report (docs/reports/g733-0ab5.txt, #31); its equalizer takes persistence 2 only (FakeHeadset.For).
            new FoundDevice { Key = "demo|g733", Name = "G733 Gaming Headset", Kind = "headset",
                Link = "LIGHTSPEED", Index = 0xFF, Battery = 98, BatteryFromVoltage = true, Millivolts = 4089,
                Path = @"\\?\hid#vid_046d&pid_0ab5&mi_03&col01", Models = "USB 0AB5", Firmware = "U1 37.00, build 0131",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070, 0x8010, 0x8310, 0x8300, 0x1F20 } },
            // Found as the scan finds it (docs/reports/a50x-0b0b-20261207-2117.txt, #40): its FF32 collection, MI_08.
            new FoundDevice { Key = "demo|a50x", Name = "A50 X", Kind = "headset", Link = "USB", Index = 0xFF, Models = "USB 0B0B",
                PlainHid = true, HasVendorCollection = true, Battery = 89, Path = @"\\?\hid#vid_046d&pid_0b0b&mi_08" },
            // As the scan would find it (docs/research/a30.md).
            new FoundDevice { Key = "demo|a30", Name = "ASTRO A30", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 004F",
                PlainHid = true, HasVendorCollection = true, Battery = 72, Path = @"\\?\hid#vid_9886&pid_004f&mi_00&col04" },
            // Found as the scan finds it (docs/reports/prox2-0af7-20261210-2305.txt): its FFA0 collection, MI_03&COL03.
            new FoundDevice { Key = "demo|prox2", Name = "PRO X 2 LIGHTSPEED", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF,
                Models = "USB 0AF7", PlainHid = true, HasVendorCollection = true, Battery = 97,
                Path = @"\\?\hid#vid_046d&pid_0af7&mi_03&col03" },
            // As the scan would find it (docs/research/g522.md).
            new FoundDevice { Key = "demo|g522", Name = "G522 LIGHTSPEED", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF,
                Models = "USB 0B18", PlainHid = true, HasVendorCollection = true, Battery = 47,
                Path = @"\\?\hid#vid_046d&pid_0b18&mi_03&col03" },
            // As the scan would find it (docs/research/g735.md).
            new FoundDevice { Key = "demo|g735", Name = "G735 Gaming Headset", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF,
                Models = "USB 0AD8", PlainHid = true, HasVendorCollection = true, Battery = 41,
                Path = @"\\?\hid#vid_046d&pid_0ad8&mi_00&col04" },
        };
        return Few ? all.Where(device => FewKeys.Contains(device.Key)).ToList() : all;
    }
}
