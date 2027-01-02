using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

class MicrophoneCapture : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Caps
    {
        public short Mid, Pid;
        public int Driver;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public int Formats;
        public short Channels, Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public IntPtr Data; public int Length, Recorded; public IntPtr User;
        public int Flags, Loops; public IntPtr Next, Reserved;
    }

    [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCapsW(IntPtr id, ref Caps caps, int size);
    [DllImport("winmm.dll")]
    static extern int waveInOpen(out IntPtr waveIn, IntPtr id, ref Format format, IntPtr callback, IntPtr instance, int flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr waveIn, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr waveIn, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr waveIn, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr waveIn);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr waveIn);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr waveIn);

    static readonly int Size = Marshal.SizeOf(typeof(Header));
    static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(Header), "Flags");
    static readonly int RecordedAt = (int)Marshal.OffsetOf(typeof(Header), "Recorded");
    IntPtr handle;
    readonly IntPtr[] headers;
    short[] samples = new short[0];

    public static int Find(string name)
    {
        if (string.IsNullOrEmpty(name)) return -1;
        var part = name.Substring(0, Math.Min(name.Length, 16));
        for (int i = 0; i < waveInGetNumDevs(); i++)
        {
            var caps = new Caps();
            if (waveInGetDevCapsW((IntPtr)i, ref caps, Marshal.SizeOf(typeof(Caps))) == 0 && caps.Name != null
                && caps.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
                return i;
        }
        return -1;
    }

    public MicrophoneCapture(int device) : this(device, 2, 48000) { }

    // device -1: Windows' default microphone (WAVE_MAPPER). 48 kHz mono, 16 bits: bufferBytes 4800 is 50 ms.
    public MicrophoneCapture(int device, int buffers, int bufferBytes)
    {
        var format = new Format { Tag = 1, Channels = 1, Rate = 48000, Bits = 16, Align = 2, Bytes = 96000 };
        var id = (IntPtr)device;
        int result = waveInOpen(out handle, id, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0) throw new InvalidOperationException("Couldn't open the microphone (error " + result + ")");
        headers = new IntPtr[buffers];
        for (int i = 0; i < headers.Length; i++)
        {
            headers[i] = Marshal.AllocHGlobal(Size);
            Marshal.StructureToPtr(new Header { Data = Marshal.AllocHGlobal(bufferBytes), Length = bufferBytes }, headers[i], false);
            waveInPrepareHeader(handle, headers[i], Size);
            waveInAddBuffer(handle, headers[i], Size);
        }
        waveInStart(handle);
    }

    // The loudest of the buffers recorded since the last call, as its RMS in dB below full scale, and the buffers queued again;
    // null when none was recorded.
    public double? Loudest()
    {
        double? loudest = null;
        foreach (var header in headers)
        {
            int flags = Marshal.ReadInt32(header, FlagsAt);
            if ((flags & 1) == 0) continue;
            int count = Marshal.ReadInt32(header, RecordedAt) / 2;
            if (samples.Length < count) samples = new short[count];
            Marshal.Copy(Marshal.ReadIntPtr(header), samples, 0, count);
            double sum = 0;
            for (int i = 0; i < count; i++) sum += (double)samples[i] * samples[i];
            double decibels = count == 0 ? -100 : 10 * Math.Log10(sum / count / (32768.0 * 32768.0) + 1e-10);
            if (loudest == null || decibels > loudest) loudest = decibels;
            Marshal.WriteInt32(header, FlagsAt, flags & ~1);
            waveInAddBuffer(handle, header, Size);
        }
        return loudest;
    }

    public void RequeueBuffers()
    {
        foreach (var header in headers)
        {
            int flags = Marshal.ReadInt32(header, FlagsAt);
            if ((flags & 1) == 0) continue;
            Marshal.WriteInt32(header, FlagsAt, flags & ~1);
            waveInAddBuffer(handle, header, Size);
        }
    }

    public void Dispose()
    {
        if (handle == IntPtr.Zero) return;
        waveInReset(handle);
        foreach (var header in headers)
        {
            waveInUnprepareHeader(handle, header, Size);
            Marshal.FreeHGlobal(((Header)Marshal.PtrToStructure(header, typeof(Header))).Data);
            Marshal.FreeHGlobal(header);
        }
        waveInClose(handle);
        handle = IntPtr.Zero;
    }
}

class HeadsetSettings
{
    public int Sidetone, AutoOffMinutes = -1;
    // The equalizer's bands in dB, null without one. In a preset after a second comma, space-separated (older presets have none).
    public int[] Bands;
    // Each 0x8070 zone's light, null without lighting, a zone null while its effect isn't known. In a preset after a `|`
    // (ZoneLighting.ToText; older presets have none).
    public MouseLight[] Lights;

    public HeadsetSettings Clone()
    {
        var copy = (HeadsetSettings)MemberwiseClone();
        if (Bands != null) copy.Bands = (int[])Bands.Clone();
        if (Lights != null) copy.Lights = Lights.Select(light => light == null ? null : light.Clone()).ToArray();
        return copy;
    }

    public bool SameBands(HeadsetSettings other)
    {
        return Bands == null ? other.Bands == null : other.Bands != null && Bands.SequenceEqual(other.Bands);
    }

    // The same lights as sent: the effect and its 0x8070 parameters, a zone null in either standing for any light.
    public static bool SameLights(MouseLight[] lights, MouseLight[] others)
    {
        if (lights == null || others == null) return lights == others;
        return lights.Length == others.Length && Enumerable.Range(0, lights.Length).All(zone => lights[zone] == null || others[zone] == null
            || lights[zone].Effect == others[zone].Effect && ZoneLighting.Encode(lights[zone]).SequenceEqual(ZoneLighting.Encode(others[zone])));
    }

    public string ToText()
    {
        return Sidetone + "," + AutoOffMinutes + (Bands == null ? "" : "," + string.Join(" ", Bands))
            + (Lights == null ? "" : "|" + ZoneLighting.ToText(Lights));
    }

    public static HeadsetSettings FromText(string text)
    {
        var pieces = text.Split(new[] { '|' }, 2);
        var parts = pieces[0].Split(',');
        if (parts.Length != 2 && parts.Length != 3) throw new FormatException();
        return new HeadsetSettings
        {
            Sidetone = int.Parse(parts[0]), AutoOffMinutes = int.Parse(parts[1]),
            Bands = parts.Length == 3 ? parts[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray() : null,
            Lights = pieces.Length == 2 ? ZoneLighting.FromText(pieces[1], pieces[1].Split(';').Length) : null
        };
    }
}

static class HeadsetProtocol
{
    public static readonly int[] OffMinutes = { 0, 5, 10, 15, 30, 60, 90 };

    public class State
    {
        public bool HasSidetone, HasOff, Charging;
        // 0 while the headset is off.
        public int Millivolts;
        public HeadsetSettings Set = new HeadsetSettings();
        // The equalizer (0x8310), when the headset has one: each band's frequency in Hz, and the most dB a band goes up or down.
        public int[] Frequencies;
        public int Range;
        // The equalizer refused persistence 1 (error 02) and took 2, as the G733's does (oma-logitech): it's written with 2 only.
        // RefusedDrag: it refused 0, so nothing is written while a band is dragged. Set by SetEqualizer on the device queue.
        public bool StoredOnly, RefusedDrag;
        // The lights (0x8070), when the headset has them: each zone's effect ids and their indexes, with its location at
        // ZoneLighting.Place; and the power-on settings it advertises (StartupEffect), null when it has none.
        public List<Dictionary<int, int>> Zones;
        public Dictionary<int, bool?> PowerOn;
    }

    public static State Read(Hidpp hidpp, FoundDevice found, bool autoOff)
    {
        var state = new State();
        if (found.Has(0x8070))
            try { ReadLights(hidpp, found, state); }
            catch (NotSupportedException) { }
            catch (HidppError) { }
        try { state.Set.Sidetone = hidpp.Call(hidpp.FeatureIndex(0x8300), 0)[0]; state.HasSidetone = true; }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        try
        {
            var reply = hidpp.Call(hidpp.FeatureIndex(0x1F20), 0);
            if (Devices.HeadsetLevel(reply, found.Path) >= 0) state.Millivolts = reply[0] << 8 | reply[1];
            state.Charging = Devices.HeadsetCharging(reply);
        }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        try { ReadEqualizer(hidpp, state); }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        if (!autoOff) return state;
        try { state.Set.AutoOffMinutes = hidpp.Call(hidpp.FeatureIndex(0x1F20), 1)[0]; state.HasOff = true; }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        // An older headset may leave it unanswered; the rest is read.
        catch (TimeoutException) { }
        return state;
    }

    // 0x8310, from Logitech's spec (x8310) and the PRO X's report: fn 0 gives the band count and the dB range, fn 1 the frequencies
    // from a band (7 per call, big endian), fn 2 one signed byte per band (location 0, the stored equalizer). The PRO X refuses 0
    // and 1 and takes 2, but isn't heard to play the bands, even after a power cycle (CLAUDE.md); this writes persistence 1, RAM and EEPROM, and 0 while a band is
    // dragged, or 2 on a headset that refuses those (SetEqualizer). Experimental.
    static void ReadEqualizer(Hidpp hidpp, State state)
    {
        byte feature = hidpp.FeatureIndex(0x8310);
        var info = hidpp.Call(feature, 0);
        // fn 3 writes a persistence byte before the bands, in a 16-byte report.
        int count = Math.Min((int)info[0], 15);
        if (count == 0) return;
        var frequencies = new int[count];
        for (int start = 0; start < count; start += 7)
        {
            var reply = hidpp.Call(feature, 1, (byte)start);
            for (int i = 0; i < 7 && start + i < count; i++) frequencies[start + i] = reply[1 + 2 * i] << 8 | reply[2 + 2 * i];
        }
        var bands = hidpp.Call(feature, 2, 0);
        state.Range = Math.Max(1, (int)info[1]);
        state.Set.Bands = Enumerable.Range(0, count).Select(i => Math.Max(-state.Range, Math.Min(state.Range, (int)(sbyte)bands[i]))).ToArray();
        state.Frequencies = frequencies;
    }

    // keep: persistence 1, RAM and EEPROM; otherwise 0, RAM only (while a band is dragged, sparing the EEPROM). A headset that takes
    // only 2, EEPROM, like the G733 (oma-logitech, checked on one; g733-control and Solaar write 2), gets 2 once a band is let go and
    // nothing while it's dragged.
    public static void SetEqualizer(Hidpp hidpp, State state, int[] bands, bool keep)
    {
        // Error 02 is also any invalid argument: StoredOnly only once 2 worked, so a headset that plays 1 isn't left on 2.
        if (keep ? !state.StoredOnly : !state.StoredOnly && !state.RefusedDrag)
        {
            try { WriteBands(hidpp, keep ? 1 : 0, bands); return; }
            catch (HidppError ex)
            {
                if (ex.Code != 2) throw;
                if (!keep) { state.RefusedDrag = true; return; }
            }
        }
        if (!keep) return;
        WriteBands(hidpp, 2, bands);
        state.StoredOnly = true;
    }

    static void WriteBands(Hidpp hidpp, int persistence, int[] bands)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8310), 3, new[] { (byte)persistence }.Concat(bands.Select(band => (byte)(sbyte)band)).ToArray());
    }

    // 0x8070 (docs/lighting-control.md; the G733's from its report, docs/reports/g733-0ab5.txt, and g733-control): fn 14
    // `<zone> 00 00` reads what a zone runs (source 0), its effect index at 1 and the parameters at 2–11, when fn 0's extended
    // capabilities have bit 0. A zone that won't say stays null: the headset's own lighting until one is picked.
    // Some G733 firmware (0AFE) answers fn 0 with an internal error though it has the two zones, and fn 1 and fn 3 work (libratbag
    // 1aec93b, tried on one): they're taken as there, and fn 14 is asked without its capability known, so it may go unanswered.
    static void ReadLights(Hidpp hidpp, FoundDevice found, State state)
    {
        bool monochrome;
        var zones = ZoneLighting.Zones(hidpp, out monochrome, found.IsG733 ? 2 : 0);
        if (zones.Count == 0) return;
        byte feature = hidpp.FeatureIndex(0x8070);
        bool readable = true;
        try { readable = (hidpp.Call(feature, 0)[4] & 0x01) != 0; }
        catch (HidppError) { }
        var lights = new MouseLight[zones.Count];
        for (int zone = 0; readable && zone < zones.Count; zone++)
            try
            {
                var reply = hidpp.Call(feature, 0x0E, (byte)zone, 0, 0);
                var listed = zones[zone].Where(effect => effect.Key != ZoneLighting.Place && effect.Value == reply[1]).ToList();
                if (listed.Count == 0) continue;
                var record = new byte[11];
                record[0] = (byte)listed[0].Key;
                Array.Copy(reply, 2, record, 1, 10);
                lights[zone] = MouseProtocol.Decode(record);
            }
            catch (HidppError) { }
            catch (TimeoutException) { break; }
        state.Zones = zones;
        state.Set.Lights = lights;
        try { state.PowerOn = StartupEffect.Read(hidpp, found); }
        catch (HidppError) { }
    }

    // fn 3 `<zone> <effect index> <10 parameters> <persistence>`: 1 keeps it over a power cycle (g733-control sends it on a real
    // G733), 0 is live only, sent while a slider is dragged, sparing the EEPROM.
    public static void SetLight(Hidpp hidpp, State state, int zone, MouseLight light, bool keep)
    {
        int index;
        if (!state.Zones[zone].TryGetValue(light.Effect, out index)) return;
        hidpp.Call(hidpp.FeatureIndex(0x8070), 3,
            new[] { (byte)zone, (byte)index }.Concat(ZoneLighting.Encode(light)).Concat(new[] { (byte)(keep ? 1 : 0) }).ToArray());
    }

    public static void SetSidetone(Hidpp hidpp, int level)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8300), 1, (byte)Math.Max(0, Math.Min(100, level)));
    }

    public static void SetOff(Hidpp hidpp, int minutes)
    {
        hidpp.Call(hidpp.FeatureIndex(0x1F20), 2, (byte)Math.Max(0, Math.Min(90, minutes)));
    }
}
