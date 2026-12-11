using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// What the PRO X 2 LIGHTSPEED holds (docs/research/prox2.md); -1 for what it didn't answer.
class ProX2Settings : ICenturionSettings<ProX2Settings>
{
    public int Sidetone = -1, SleepMinutes = -1;
    // The equalizer's band gains in dB, −12 to +12; null without it.
    public int[] Gains;

    public ProX2Settings Clone()
    {
        var copy = (ProX2Settings)MemberwiseClone();
        if (Gains != null) copy.Gains = (int[])Gains.Clone();
        return copy;
    }

    public bool SameGains(ProX2Settings other) { return Centurion.SameGains(Gains, other == null ? null : other.Gains); }

    // `<sidetone>,<minutes>`, then the gains after a | when there's an equalizer.
    public string ToText()
    {
        var text = Sidetone + "," + SleepMinutes;
        return Gains == null ? text : text + "|" + string.Join(" ", Gains);
    }

    // Null when it isn't a PRO X 2 preset.
    public static ProX2Settings FromText(string text)
    {
        var sections = (text ?? "").Split('|');
        var parts = sections[0].Split(',');
        int sidetone, minutes;
        if (sections.Length > 2 || parts.Length != 2 || !int.TryParse(parts[0], out sidetone) || !int.TryParse(parts[1], out minutes))
            return null;
        var settings = new ProX2Settings { Sidetone = sidetone, SleepMinutes = minutes };
        if (sections.Length == 2)
            settings.Gains = Centurion.GainsFrom(sections[1], -ProX2Protocol.MostGain, ProX2Protocol.MostGain, ProX2Protocol.BandCount);
        return settings;
    }
}

class ProX2State
{
    public ProX2Settings Set = new ProX2Settings();
    // The sidetone feature's version, which sets its layout, and its levels: 0 to 100 below version 2.
    public int SidetoneVersion, SidetoneLevels = 101;
    // Auto sleep's bytes as read, written back with only the minutes changed (the other timers as they were), and where the minutes are.
    public byte[] Sleep;
    public int SleepAt;
    // The equalizer's bands as read; null without one.
    public int[] Frequencies;
    public byte[] Qs;
}

static class ProX2Protocol
{
    public const int DeviceInfo = 0x0100, Battery = 0x0104, Sleep = 0x0108, MicrophoneNoise = 0x0602, Sidetone = 0x0604,
        Equalizer = 0x0636;
    // Only five bands are written: `05 5A E3 00`'s meaning is known only for them (docs/research/prox2.md).
    public const int BandCount = 5, MostGain = 12;
    // G HUB's presets for the five bands, in dB (HeadsetControl).
    public static readonly string[] PresetNames = { "Flat", "Bass Boost", "Team Chat", "Shooter", "MOBA" };
    public static readonly int[][] Presets =
    {
        new[] { 0, 0, 0, 0, 0 }, new[] { 4, 2, 0, 0, 0 }, new[] { -1, 2, 1, 3, 3 }, new[] { -1, -1, 4, 3, 2 }, new[] { 0, 1, 1, 2, 4 }
    };
    public static readonly int[] SleepMinutes = { 0, 5, 10, 15, 30, 45, 60 };

    // Root fn 0's byte 2.
    static int Version(Hidpp hidpp, int feature)
    {
        try { return hidpp.CallUnlogged(0, 0, (byte)(feature >> 8), (byte)feature)[2]; }
        catch (HidppError) { return 0; }
    }

    static int Signed(byte value) { return value >= 0x80 ? value - 0x100 : value; }

    public static ProX2State Read(Hidpp hidpp)
    {
        var state = new ProX2State();
        var set = state.Set;
        // Version 0 and 1 read `<microphones> <id> <level>`, version 2 and up `<microphones> <id> <reserved> <level>`, with fn 2 byte 2
        // counting the levels (Solaar).
        var reply = Centurion.Read(hidpp, Sidetone, 0);
        if (reply != null)
        {
            state.SidetoneVersion = Version(hidpp, Sidetone);
            if (state.SidetoneVersion >= 2)
            {
                var info = Centurion.Read(hidpp, Sidetone, 2);
                if (info != null && info[2] > 1) state.SidetoneLevels = info[2];
            }
            set.Sidetone = Math.Min(state.SidetoneLevels - 1, (int)reply[state.SidetoneVersion >= 2 ? 3 : 2]);
        }
        // One byte below version 3, `<reserved> <minutes>` at 3 (the A50 X's `3C <minutes>`), `<minutes> <light> <light>` from 4 (Solaar).
        reply = Centurion.Read(hidpp, Sleep, 0);
        if (reply != null)
        {
            int version = Version(hidpp, Sleep);
            int length = version >= 4 ? 3 : version == 3 ? 2 : 1;
            state.SleepAt = length == 2 ? 1 : 0;
            state.Sleep = reply.Take(length).ToArray();
            set.SleepMinutes = reply[state.SleepAt];
        }
        ReadEqualizer(hidpp, state);
        return state;
    }

    // fn 0 byte 0 bit 7 says the headset has one and byte 4 counts the bands; fn 1 `00`, slot 0, gives `<slot> <bands>` and for each `<hertz BE16> <gain dB signed> <Q>`.
    static void ReadEqualizer(Hidpp hidpp, ProX2State state)
    {
        var info = Centurion.Read(hidpp, Equalizer, 0);
        var reply = Centurion.Read(hidpp, Equalizer, 1, 0x00);
        if (info == null || reply == null || (info[0] & 0x80) == 0 || info[4] != BandCount || reply[1] != BandCount) return;
        var frequencies = new int[BandCount];
        var qs = new byte[BandCount];
        var gains = new int[BandCount];
        for (int i = 0; i < BandCount; i++)
        {
            int at = 2 + 4 * i;
            frequencies[i] = reply[at] << 8 | reply[at + 1];
            gains[i] = Math.Max(-MostGain, Math.Min(MostGain, Signed(reply[at + 2])));
            qs[i] = reply[at + 3];
        }
        if (frequencies.Any(hertz => hertz == 0)) return;
        state.Frequencies = frequencies;
        state.Qs = qs;
        state.Set.Gains = gains;
    }

    // fn 1 `01 <level>` below version 2, `01 FF <level>` from it: microphone 1 (HeadsetControl, Solaar).
    public static void SetSidetone(Hidpp hidpp, ProX2State state, int level)
    {
        var parameters = state.SidetoneVersion >= 2 ? new byte[] { 0x01, 0xFF, (byte)level } : new byte[] { 0x01, (byte)level };
        hidpp.Call(hidpp.FeatureIndex(Sidetone), 1, parameters);
    }

    // The bytes as read with the minutes changed: a G522 refuses a write that changes its light timers (HeadsetControl).
    public static void SetSleep(Hidpp hidpp, ProX2State state, int minutes)
    {
        var parameters = (byte[])state.Sleep.Clone();
        parameters[state.SleepAt] = (byte)minutes;
        hidpp.Call(hidpp.FeatureIndex(Sleep), 1, parameters);
    }

    // fn 2 into slot 0, which plays, then slot 80, which Solaar writes so it stays after a power cycle (whether it is slot 80 that keeps it isn't known): a refusal or no answer
    // there is only logged, since slot 0 already plays the new gains.
    public static void SetEqualizer(Hidpp hidpp, ProX2State state, int[] gains)
    {
        byte feature = hidpp.FeatureIndex(Equalizer);
        WriteEqualizer(hidpp, feature, EqualizerPayload(0x00, state.Frequencies, gains, state.Qs));
        try { WriteEqualizer(hidpp, feature, EqualizerPayload(0x80, state.Frequencies, gains, state.Qs)); }
        catch (HidppError) { }
        catch (TimeoutException) { }
    }

    // Logged with the bands only, not the 227 bytes of coefficients after them.
    static void WriteEqualizer(Hidpp hidpp, byte feature, byte[] payload)
    {
        var logged = payload.Take(2 + 4 * BandCount).ToArray();
        try
        {
            hidpp.CallUnlogged(feature, 2, payload);
            if (hidpp.DeviceLabel != null) Log.Sent(hidpp.DeviceLabel, Equalizer, 2, logged, "ok");
        }
        catch (HidppError ex)
        {
            if (hidpp.DeviceLabel != null) Log.Sent(hidpp.DeviceLabel, Equalizer, 2, logged, "error " + ex.Code.ToString("X2"));
            throw;
        }
        catch (TimeoutException)
        {
            if (hidpp.DeviceLabel != null) Log.Sent(hidpp.DeviceLabel, Equalizer, 2, logged, "no answer");
            throw;
        }
    }

    // `<slot> <bands>`, each band `<hertz BE16> <gain> <Q>`, `05 5A E3 00`, the header `03 0E 00 02 00 00 00` and the coefficients for
    // playback (type 1, 48 kHz) and the microphone (type 2, 16 kHz) (docs/research/prox2.md, from HeadsetControl and Solaar).
    public static byte[] EqualizerPayload(byte slot, int[] frequencies, int[] gains, byte[] qs)
    {
        var payload = new List<byte> { slot, (byte)frequencies.Length };
        for (int i = 0; i < frequencies.Length; i++)
            payload.AddRange(new[] { (byte)(frequencies[i] >> 8), (byte)frequencies[i], (byte)(gains[i] & 0xFF), qs[i] });
        payload.AddRange(new byte[] { 0x05, 0x5A, 0xE3, 0x00, 0x03, 0x0E, 0x00, 0x02, 0x00, 0x00, 0x00 });
        payload.AddRange(Coefficients(1, 48000, frequencies, gains, qs));
        payload.AddRange(Coefficients(2, 16000, frequencies, gains, qs));
        return payload.ToArray();
    }

    // `<type> 00 <count LE16>`, then count 16-bit words, little-endian: the band count, ten per band, two for the rescale. The b
    // coefficients are divided by the rescale (the largest b0, at least 1, with 19% headroom), which the headset multiplies back.
    static byte[] Coefficients(byte type, double rate, int[] frequencies, int[] gains, byte[] qs)
    {
        int bandCount = frequencies.Length;
        var filters = Enumerable.Range(0, bandCount).Select(i => Peaking(frequencies[i], gains[i], Math.Max(0.1, qs[i]), rate)).ToList();
        double rescale = Math.Max(1, filters.Max(filter => Math.Abs(filter[0]))) * 1.19;
        var words = new List<int> { bandCount };
        foreach (var filter in filters)
            words.AddRange(Quantized(new[] { filter[0] / rescale, filter[1] / rescale, filter[2] / rescale, filter[3], filter[4] }));
        words.AddRange(Words(rescale * (1L << 26)));
        int count = bandCount * 10 + 3;
        var bytes = new List<byte> { type, 0x00, (byte)count, (byte)(count >> 8) };
        foreach (var word in words) { bytes.Add((byte)word); bytes.Add((byte)(word >> 8)); }
        return bytes.ToArray();
    }

    // The Audio EQ Cookbook's peaking filter (R. Bristow-Johnson): b0, b1, b2, a1 and a2, over a0.
    static double[] Peaking(double hertz, double decibels, double q, double rate)
    {
        double amplitude = Math.Pow(10, decibels / 40), omega = 2 * Math.PI * hertz / rate, cosine = Math.Cos(omega);
        double alpha = Math.Sin(omega) / (2 * q), a0 = 1 + alpha / amplitude;
        return new[]
        {
            (1 + alpha * amplitude) / a0, -2 * cosine / a0, (1 - alpha * amplitude) / a0, -2 * cosine / a0, (1 - alpha / amplitude) / a0
        };
    }

    // b0, b2 and a2 in 2^31ths, b1 and a1 in 2^30ths, two words each, high first.
    public static int[] Quantized(double[] coefficients)
    {
        var words = new List<int>();
        for (int i = 0; i < 5; i++) words.AddRange(Words(coefficients[i] * (i == 1 || i == 3 ? 1L << 30 : 1L << 31)));
        return words.ToArray();
    }

    // Rounded, held to 32 bits signed, the low byte cleared (the DSP's 24 bits): its high 16 bits, then its low 16.
    static int[] Words(double value)
    {
        long fixedPoint = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        fixedPoint = Math.Max(int.MinValue, Math.Min(int.MaxValue, fixedPoint)) & ~0xFFL;
        return new[] { (int)(fixedPoint >> 16 & 0xFFFF), (int)(fixedPoint & 0xFFFF) };
    }

    // Writes what differs from sent (null: everything known).
    public static void Write(Hidpp hidpp, ProX2State state, ProX2Settings want, ProX2Settings sent)
    {
        if (want.Sidetone >= 0 && (sent == null || want.Sidetone != sent.Sidetone)) SetSidetone(hidpp, state, want.Sidetone);
        if (want.SleepMinutes >= 0 && state.Sleep != null && (sent == null || want.SleepMinutes != sent.SleepMinutes))
            SetSleep(hidpp, state, want.SleepMinutes);
        if (state.Frequencies != null && want.Gains != null && !want.SameGains(sent)) SetEqualizer(hidpp, state, want.Gains);
    }

    // FeatureSet (0x0001): fn 0 the count, fn 1 `<index>` the records from there; the first one's id is at bytes 1 and 2
    // (HeadsetControl, Solaar). Each index is asked on its own, with the reply's first five bytes shown.
    static void ListFeatures(StringBuilder text, Func<byte, int, byte[], byte[]> call, byte featureSet)
    {
        int count = call(featureSet, 0, new byte[0])[0];
        for (int index = 0; index < count; index++)
        {
            var reply = call(featureSet, 1, new[] { (byte)index });
            text.AppendLine(string.Format("{0:X2} {1:X2}{2:X2}  {3}", index, reply[1], reply[2], Centurion.Hex(reply, 5)));
        }
    }

    // The getters known to only read. Not the serial (0x0100 fn 2) or the name given to the headset (0x0101).
    static readonly int[][] Getters =
    {
        new[] { DeviceInfo, 0 }, new[] { Battery, 0 }, new[] { Sleep, 0 }, new[] { Sidetone, 0, 2 }, new[] { MicrophoneNoise, 0 },
        new[] { Equalizer, 0 }
    };

    // The dongle's features, the bridge's state, then the headset's features and what the getters answer, for a report.
    public static string Report(ProX2Dongle dongle)
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine("Dongle features");
        try
        {
            ListFeatures(text, (index, fn, parameters) => dongle.DongleCall(index, fn, parameters), dongle.DongleCall(0, 0, 0x00, 0x01)[0]);
            var info = dongle.DongleCall(0, 0, 0x01, 0x00)[0];
            if (info != 0)
            {
                text.AppendLine("0100 fn0=" + Centurion.Hex(dongle.DongleCall(info, 0), 16));
                text.AppendLine("0100 fn1 00=" + Centurion.Hex(dongle.DongleCall(info, 1, 0x00), 16));
            }
            text.AppendLine("bridge fn0=" + Centurion.Hex(dongle.BridgeStatus(), 16));
        }
        catch (Exception ex) { text.AppendLine("stopped: " + ex.Message); }
        text.AppendLine();
        text.AppendLine("Headset features");
        try
        {
            ListFeatures(text, (index, fn, parameters) => dongle.CallUnlogged(index, fn, parameters), dongle.FeatureIndex(0x0001));
            Centurion.Getters(text, dongle, Getters);
            var firmware = Centurion.Read(dongle, DeviceInfo, 1, 0x00);
            text.AppendLine("0100 fn1 00=" + (firmware == null ? "none" : Centurion.Hex(firmware, 16)));
            var bands = Centurion.Read(dongle, Equalizer, 1, 0x00);
            text.AppendLine("0636 fn1 00=" + (bands == null ? "none" : Centurion.Hex(bands, 2 + 4 * 10)));
            foreach (var feature in new[] { Sidetone, Sleep })
                text.AppendLine(string.Format("{0:X4} version {1}", feature, Version(dongle, feature)));
        }
        catch (Exception ex) { text.AppendLine("stopped: " + ex.Message); }
        return text.ToString();
    }
}
