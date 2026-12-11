using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// What the A50 X's base station holds (docs/research/a50x.md); -1 for what it didn't answer. Volume and the game/voice mix are the
// headset's wheel and buttons, so presets keep only the rest.
class A50XSettings : ICenturionSettings<A50XSettings>
{
    public int Volume = -1, Mix = -1, Sidetone = -1, NoiseGate = -1, Light = -1, SleepMinutes = -1, Tones = -1;
    // Each equalizer's band gains (A50XProtocol.Microphone and Headphones), in steps of 0.05 dB from 0 (-6 dB) to 240 (+6 dB); null
    // without it.
    public int[][] Bands = new int[2][];

    public A50XSettings Clone()
    {
        var copy = (A50XSettings)MemberwiseClone();
        copy.Bands = Bands.Select(bands => bands == null ? null : (int[])bands.Clone()).ToArray();
        return copy;
    }

    public bool SameBands(A50XSettings other, int instance)
    {
        return Centurion.SameGains(Bands[instance], other == null ? null : other.Bands[instance]);
    }

    // The equalizers after a |, headphones then microphone, each empty without it.
    public string ToText()
    {
        var text = string.Join(",", Sidetone, NoiseGate, Light, SleepMinutes, Tones);
        if (Bands.All(bands => bands == null)) return text;
        Func<int[], string> joined = bands => bands == null ? "" : string.Join(" ", bands);
        return text + "|" + joined(Bands[A50XProtocol.Headphones]) + "|" + joined(Bands[A50XProtocol.Microphone]);
    }

    // Null when it isn't an A50 X preset.
    public static A50XSettings FromText(string text)
    {
        var sections = (text ?? "").Split('|');
        var parts = sections[0].Split(',');
        int[] values = new int[parts.Length];
        if (parts.Length != 5 || sections.Length > 3 || Enumerable.Range(0, 5).Any(i => !int.TryParse(parts[i], out values[i])))
            return null;
        var settings = new A50XSettings { Sidetone = values[0], NoiseGate = values[1], Light = values[2], SleepMinutes = values[3], Tones = values[4] };
        if (sections.Length == 3)
        {
            settings.Bands[A50XProtocol.Headphones] = Centurion.GainsFrom(sections[1], 0, A50XProtocol.MostGain, A50XProtocol.BandCount);
            settings.Bands[A50XProtocol.Microphone] = Centurion.GainsFrom(sections[2], 0, A50XProtocol.MostGain, A50XProtocol.BandCount);
        }
        return settings;
    }
}

// One of the base station's equalizers (0x020D): the bands' frequencies and Q as read, and its read-only presets' gains.
class A50XEqualizer
{
    public int[] Frequencies = new int[A50XProtocol.BandCount];
    public byte[] Qs = new byte[A50XProtocol.BandCount];
    public List<int[]> Presets = new List<int[]>();
}

class A50XState
{
    public A50XSettings Set = new A50XSettings();
    public int MostSidetone = 6;
    // The noise gates the base station offers (0x0801 fn 3), null without one.
    public int[] Gates;
    // By instance (A50XProtocol.Microphone, Headphones), null without it.
    public A50XEqualizer[] Equalizers = new A50XEqualizer[2];
    // The feature ids by index, to read events by.
    public Dictionary<int, int> Features = new Dictionary<int, int>();
}

static class A50XProtocol
{
    public const int Battery = 0x0104, Sleep = 0x0108, Light = 0x0110, Volume = 0x0200, Sidetone = 0x0604, Mix = 0x0609, Tones = 0x060B,
        NoiseGate = 0x0801, Equalizer = 0x020D, Dock = 0x020E;
    // Dock is G HUB's MicTest: only its event is known (`00` the headset off the dock or turned on, `05` docked or turned off), so its
    // functions are never called.
    public const int MostVolume = 21, MostMix = 12;
    // The equalizers' instances, ten bands each, gains 0 to 240 in steps of 0.05 dB, 120 flat; slot 3 the one written (LibreHub).
    public const int Microphone = 0, Headphones = 1, BandCount = 10, MostGain = 240, FlatGain = 120, CustomSlot = 3;
    // Their read-only presets, slots 0 to 2, as G HUB names them (LibreHub).
    public static readonly string[][] PresetNames = { new[] { "Flat", "Competition", "Broadcast" }, new[] { "Flat", "Gaming", "Media" } };
    public static readonly int[] SleepMinutes = { 0, 15, 30, 60 };

    // G HUB's names (MixerMic.NoiseGateSetting, from LibreHub).
    public static string GateName(int gate)
    {
        switch (gate)
        {
            case 0: return "Off";
            case 1: return "Home";
            case 2: return "Night";
            case 3: return "Stream";
            case 4: return "Tournament";
            case 5: return "Push to talk";
            case 6: return "ClearVoice";
        }
        return "Gate " + gate;
    }

    public static readonly string[] ToneNames = { "None", "All", "Minimal" };

    public static A50XState Read(Hidpp hidpp)
    {
        var state = new A50XState();
        var set = state.Set;
        foreach (var feature in new[] { Battery, Volume, Sidetone, Mix, Sleep, Tones, NoiseGate, Equalizer, Dock })
            try { state.Features[hidpp.FeatureIndex(feature)] = feature; }
            catch (NotSupportedException) { }
        var reply = Centurion.Read(hidpp, Volume, 0);
        if (reply != null) set.Volume = Math.Min(MostVolume, (int)reply[2]);
        reply = Centurion.Read(hidpp, Sidetone, 0);
        if (reply != null)
        {
            var info = Centurion.Read(hidpp, Sidetone, 2);
            if (info != null && info[2] > 1) state.MostSidetone = info[2] - 1;
            set.Sidetone = Math.Min(state.MostSidetone, (int)reply[3]);
        }
        // 0 all voice, 6 even, 12 all game (AstroBar, a50x-balance-lock); LibreHub's fn 2 `12` would be 18 as hex, so it isn't used.
        reply = Centurion.Read(hidpp, Mix, 0);
        if (reply != null) set.Mix = Math.Min(MostMix, (int)reply[0]);
        reply = Centurion.Read(hidpp, Sleep, 0);
        if (reply != null) set.SleepMinutes = reply[1];
        reply = Centurion.Read(hidpp, Light, 0);
        if (reply != null) set.Light = Math.Min(100, (int)reply[0]);
        reply = Centurion.Read(hidpp, Tones, 0);
        if (reply != null && reply[0] < ToneNames.Length) set.Tones = reply[0];
        reply = Centurion.Read(hidpp, NoiseGate, 1);
        var gates = Centurion.Read(hidpp, NoiseGate, 3);
        if (reply != null && gates != null && gates[0] > 0)
        {
            state.Gates = gates.Skip(1).Take(Math.Min((int)gates[0], 8)).Select(gate => (int)gate).ToArray();
            set.NoiseGate = reply[0];
        }
        for (int instance = 0; instance < 2; instance++) ReadEqualizer(hidpp, state, instance);
        return state;
    }

    // The active slot's bands (fn 3, then fn 1 `<instance> <slot>`: `00` and ten bands of `<hertz BE16> <Q> <gain BE16>`), and the
    // presets (fn 5 `<instance> <slot>`, the bands without the 00).
    static void ReadEqualizer(Hidpp hidpp, A50XState state, int instance)
    {
        var active = Centurion.Read(hidpp, Equalizer, 3, (byte)instance);
        if (active == null) return;
        var reply = Centurion.Read(hidpp, Equalizer, 1, (byte)instance, active[0]);
        if (reply == null || reply.Length < 1 + 5 * BandCount) return;
        var equalizer = new A50XEqualizer();
        var gains = Gains(reply, 1);
        for (int i = 0; i < BandCount; i++)
        {
            equalizer.Frequencies[i] = reply[1 + 5 * i] << 8 | reply[2 + 5 * i];
            equalizer.Qs[i] = reply[3 + 5 * i];
        }
        if (equalizer.Frequencies.Any(hertz => hertz == 0)) return;
        for (int slot = 0; slot < CustomSlot; slot++)
        {
            var preset = Centurion.Read(hidpp, Equalizer, 5, (byte)instance, (byte)slot);
            if (preset == null || preset.Length < 5 * BandCount) break;
            equalizer.Presets.Add(Gains(preset, 0));
        }
        state.Equalizers[instance] = equalizer;
        state.Set.Bands[instance] = gains;
    }

    static int[] Gains(byte[] bands, int start)
    {
        return Enumerable.Range(0, BandCount).Select(i => Math.Min(MostGain, bands[start + 5 * i + 3] << 8 | bands[start + 5 * i + 4])).ToArray();
    }

    // fn 2 `<instance> 03 00` and the ten bands, into the custom slot, which plays (LibreHub; HeadsetControl's A50 Gen 5 writes the
    // same). Q as read; a preset reads Q 0, which G HUB writes as 16.
    public static void SetEqualizer(Hidpp hidpp, A50XEqualizer equalizer, int instance, int[] gains)
    {
        var parameters = new List<byte> { (byte)instance, CustomSlot, 0x00 };
        for (int i = 0; i < BandCount; i++)
            parameters.AddRange(new[] { (byte)(equalizer.Frequencies[i] >> 8), (byte)equalizer.Frequencies[i],
                equalizer.Qs[i] == 0 ? (byte)0x16 : equalizer.Qs[i], (byte)(gains[i] >> 8), (byte)gains[i] });
        hidpp.Call(hidpp.FeatureIndex(Equalizer), 2, parameters.ToArray());
    }

    // An event (software id 0) from the base station, into each of targets: what the headset's controls, G HUB or G-Lite's own
    // writes changed. LibreHub's layouts: fn 0's reply, but the equalizer's `<instance> <slot> 00` and ten bands, taken only when
    // its frequencies are the ones read. Returns the feature's id, or 0.
    public static int Heard(A50XState state, byte[] report, params A50XSettings[] targets)
    {
        int feature;
        if (report.Length < 10 || report[0] != 0x02 || report[1] != 0x0C || report[5] != 0x00
            || !state.Features.TryGetValue(report[4], out feature)) return 0;
        var payload = report.Skip(6).ToArray();
        foreach (var target in targets)
            switch (feature)
            {
                case Volume: if (target.Volume >= 0) target.Volume = Math.Min(MostVolume, (int)payload[2]); break;
                case Mix: if (target.Mix >= 0) target.Mix = Math.Min(MostMix, (int)payload[0]); break;
                case Sidetone: if (target.Sidetone >= 0) target.Sidetone = Math.Min(state.MostSidetone, (int)payload[3]); break;
                case Sleep: if (target.SleepMinutes >= 0) target.SleepMinutes = payload[1]; break;
                case Tones: if (target.Tones >= 0 && payload[0] < ToneNames.Length) target.Tones = payload[0]; break;
                case NoiseGate: if (target.NoiseGate >= 0 && state.Gates != null && state.Gates.Contains(payload[0])) target.NoiseGate = payload[0]; break;
                case Equalizer:
                    int instance = payload[0];
                    var equalizer = instance < 2 ? state.Equalizers[instance] : null;
                    if (equalizer != null && report[2] >= 3 + 3 + 5 * BandCount
                        && Enumerable.Range(0, BandCount).All(i => (payload[3 + 5 * i] << 8 | payload[4 + 5 * i]) == equalizer.Frequencies[i]))
                        target.Bands[instance] = Gains(payload, 3);
                    break;
            }
        return feature;
    }

    // Each write as G HUB sends it (LibreHub): volume only on the render channel FF, sidetone `01 FF <step>`, sleep both bytes.
    public static void SetVolume(Hidpp hidpp, int level) { hidpp.Call(hidpp.FeatureIndex(Volume), 1, 0xFF, (byte)level); }

    public static void SetSidetone(Hidpp hidpp, int step) { hidpp.Call(hidpp.FeatureIndex(Sidetone), 1, 0x01, 0xFF, (byte)step); }

    public static void SetMix(Hidpp hidpp, int mix) { hidpp.Call(hidpp.FeatureIndex(Mix), 1, (byte)mix); }

    // A single byte stores never (LibreHub).
    public static void SetSleep(Hidpp hidpp, int minutes) { hidpp.Call(hidpp.FeatureIndex(Sleep), 1, 0x3C, (byte)minutes); }

    public static void SetLight(Hidpp hidpp, int percent) { hidpp.Call(hidpp.FeatureIndex(Light), 1, (byte)percent); }

    public static void SetTones(Hidpp hidpp, int tones) { hidpp.Call(hidpp.FeatureIndex(Tones), 1, (byte)tones); }

    public static void SetNoiseGate(Hidpp hidpp, int gate) { hidpp.Call(hidpp.FeatureIndex(NoiseGate), 2, (byte)gate); }

    // The base station's features (FeatureSet, 0x0001 fn 1 from each start, 14 a reply) and what the known getters answer, for a
    // report. Not the serial (0x0100 fn 2) or the name given to the headset (0x0101 fn 0).
    static readonly int[][] Getters =
    {
        new[] { 0x0100, 0, 1 }, new[] { 0x0101, 2 }, new[] { Battery, 0 }, new[] { Sleep, 0 }, new[] { Light, 0 },
        new[] { Volume, 0, 3 }, new[] { Sidetone, 0, 2 }, new[] { Mix, 0, 2 }, new[] { Tones, 0 }, new[] { NoiseGate, 0, 1, 3 },
        new[] { 0x0305, 0 }, new[] { 0x0004, 0 }
    };

    public static string Report(Hidpp hidpp)
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine("Centurion features");
        // A base station whose root doesn't answer has no list (A50XBaseStation.KnownIndexes).
        var countReply = Centurion.Read(hidpp, 0x0001, 0);
        int count = countReply == null ? -1 : countReply[0];
        if (count < 0) text.AppendLine("none: root or FeatureSet didn't answer");
        for (int start = 0; start <= count; start += 14)
        {
            var reply = Centurion.Read(hidpp, 0x0001, 1, (byte)start);
            if (reply == null) break;
            for (int i = 0; i < Math.Min(14, (int)reply[0]); i++)
                text.AppendLine(string.Format("{0:X2} {1:X2}{2:X2} type {3:X2} v{4}", start + i, reply[1 + 4 * i], reply[2 + 4 * i],
                    reply[3 + 4 * i], reply[4 + 4 * i]));
        }
        Centurion.Getters(text, hidpp, Getters);
        // Each equalizer instance's description, active slot and that slot's bands (0x020D, read only).
        for (int instance = 0; instance < 2; instance++)
        {
            var active = Centurion.Read(hidpp, 0x020D, 3, (byte)instance);
            text.AppendLine(string.Format("020D instance {0} active={1}", instance,
                active == null ? "none" : Centurion.Hex(active, 16)));
            if (active == null) continue;
            var bands = Centurion.Read(hidpp, 0x020D, 1, (byte)instance, active[0]);
            text.AppendLine(string.Format("020D instance {0} slot {1}={2}", instance, active[0],
                bands == null ? "none" : Centurion.Hex(bands, 51)));
        }
        for (int instance = 0; instance < 2; instance++)
            for (int slot = 0; slot < CustomSlot; slot++)
            {
                var preset = Centurion.Read(hidpp, Equalizer, 5, (byte)instance, (byte)slot);
                text.AppendLine(string.Format("020D fn5 {0} {1}={2}", instance, slot,
                    preset == null ? "none" : Centurion.Hex(preset, 50)));
            }
        var info = Centurion.Read(hidpp, 0x020D, 0);
        text.AppendLine("020D fn0=" + (info == null ? "none" : Centurion.Hex(info, 37)));
        return text.ToString();
    }

    // Writes what differs from sent (null: everything known).
    public static void Write(Hidpp hidpp, A50XState state, A50XSettings want, A50XSettings sent)
    {
        Func<Func<A50XSettings, int>, bool> changed = field => field(want) >= 0 && (sent == null || field(want) != field(sent));
        if (changed(settings => settings.Volume)) SetVolume(hidpp, want.Volume);
        if (changed(settings => settings.Mix)) SetMix(hidpp, want.Mix);
        if (changed(settings => settings.Sidetone)) SetSidetone(hidpp, want.Sidetone);
        if (changed(settings => settings.NoiseGate)) SetNoiseGate(hidpp, want.NoiseGate);
        if (changed(settings => settings.Light)) SetLight(hidpp, want.Light);
        if (changed(settings => settings.SleepMinutes)) SetSleep(hidpp, want.SleepMinutes);
        if (changed(settings => settings.Tones)) SetTones(hidpp, want.Tones);
        for (int instance = 0; instance < 2; instance++)
            if (state.Equalizers[instance] != null && want.Bands[instance] != null && !want.SameBands(sent, instance))
                SetEqualizer(hidpp, state.Equalizers[instance], instance, want.Bands[instance]);
    }
}
