using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// The light a microphone shows: one of its own 0x8071 effects on every cluster, or a voice effect G-Lite draws from the
// microphone's level (docs/microphones.md).
class MicLight
{
    public const int VoiceBrightness = 0x100, VoiceColor = 0x101, VoiceMeter = 0x102;
    public static readonly int[] VoiceEffects = { VoiceBrightness, VoiceColor, VoiceMeter };
    public const int MinPeriod = 1000, MaxPeriod = 20000;
    // Effect: an 0x8071 effect id, or a voice effect. Color is the quiet colour of Voice color and Voice meter, Loud their loud one.
    public int Effect = 0x01, Color = 0xFFFFFF, Loud = 0xFF2020, Period = 5000, Sensitivity = 50;

    public bool Voice { get { return Effect >= VoiceBrightness; } }
    public bool TwoColors { get { return Effect == VoiceColor || Effect == VoiceMeter; } }

    public MicLight Clone() { return (MicLight)MemberwiseClone(); }

    // A Voice meter kept from when the Yeti Orb had one runs as Voice color, the same two colours: a meter needs more than one light.
    public MicLight For(int lights)
    {
        if (Effect != VoiceMeter || lights != 1) return this;
        var fitting = Clone();
        fitting.Effect = VoiceColor;
        return fitting;
    }

    public string ToText()
    {
        return string.Join(",", Effect.ToString("X"), Color.ToString("X6"), Loud.ToString("X6"), Period, Sensitivity);
    }

    public static MicLight FromText(string text)
    {
        var parts = (text ?? "").Split(',');
        int effect, color, loud, period, sensitivity;
        if (parts.Length != 5
            || !int.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out effect)
            || !int.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out color)
            || !int.TryParse(parts[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out loud)
            || !int.TryParse(parts[3], out period) || !int.TryParse(parts[4], out sensitivity))
            return null;
        return new MicLight
        {
            Effect = effect, Color = color & 0xFFFFFF, Loud = loud & 0xFFFFFF,
            Period = Math.Max(MinPeriod, Math.Min(MaxPeriod, period)), Sensitivity = Math.Max(0, Math.Min(100, sensitivity))
        };
    }
}

// 0x8370's fields, on the Yeti GX (yeti-gx-linux): 0 mute (0 muted), 1 the gain (0-100), 2 Smart Audio Lock (read; written as field
// 5, 06 off and 07 on).
class MicSettings
{
    public bool Muted, SmartLock;
    public int Gain;
}

class MicState
{
    // Each cluster's effect ids, in the order of their indexes.
    public List<byte[]> Clusters;
    // Each cluster's location. The Yeti Orb's clusters are its light's states, not places on it: G HUB lists idle, in use, muted and
    // soft-muted, taken to be 0x81 to 0x84 in that order (docs/microphones.md, untried).
    public int[] Locations = new int[0];
    // The cluster that shows while the microphone is in use; -1 when the clusters are places.
    public int InUse { get { return Locations.Length > 0 && Locations.All(location => location >= 0x81 && location <= 0x84) ? Array.IndexOf(Locations, 0x82) : -1; } }
    // The colours the light shows at once.
    public int Lights { get { return InUse >= 0 ? 1 : Clusters.Count; } }
    // The muted states stay the microphone's: its red says it's muted.
    public bool Muted(int cluster) { return InUse >= 0 && Locations[cluster] >= 0x83; }
    // Null without 0x8370.
    public MicSettings Settings;
    // Set once the microphone refused fn 1 with error 5 and software control was taken. Device queue only.
    public bool Controlled;
}

static class MicProtocol
{
    public const int MuteField = 0, GainField = 1, SmartLockField = 2, SmartLockWrite = 5;

    public static string EffectName(int id)
    {
        switch (id)
        {
            case 0x00: return "Off";
            case 0x01: return "Static";
            case 0x03: return "Cycle";
            case 0x0A: return "Breathe";
            case MicLight.VoiceBrightness: return "Voice brightness";
            case MicLight.VoiceColor: return "Voice color";
            case MicLight.VoiceMeter: return "Voice meter";
        }
        return "Effect " + id.ToString("X2");
    }

    // The clusters fn 0 `FF FF 00` counts (byte 2): the Yeti Orb answers for clusters past its four too (docs/reports, #36).
    public static List<byte[]> Clusters(Hidpp hidpp, out int[] locations)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        int count = hidpp.Call(feature, 0, 0xFF, 0xFF, 0)[2];
        var all = new List<byte[]>();
        locations = new int[Math.Min(8, count)];
        for (int cluster = 0; cluster < locations.Length; cluster++)
        {
            var info = hidpp.Call(feature, 0, (byte)cluster, 0xFF, 0);
            locations[cluster] = info[2] << 8 | info[3];
            int effects = info[4];
            var ids = new List<byte>();
            for (int effectIndex = 0; effectIndex < effects; effectIndex++)
                ids.Add(hidpp.CallUnlogged(feature, 0, (byte)cluster, (byte)effectIndex, 0)[3]);
            all.Add(ids.ToArray());
        }
        return all;
    }

    // fn 1's ten parameters for the microphone's own effects, as lumen sends them to a Yeti Orb: Static the colour; Breathe the colour,
    // the period (big endian) at 3 and the intensity at 6; Cycle the period at 5 and the intensity at 7.
    public static byte[] Parameters(int id, int color, int period)
    {
        var parameters = new byte[10];
        if (id == 0x01 || id == 0x0A) { parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color; }
        if (id == 0x0A) { parameters[3] = (byte)(period >> 8); parameters[4] = (byte)period; parameters[6] = 100; }
        if (id == 0x03) { parameters[5] = (byte)(period >> 8); parameters[6] = (byte)period; parameters[7] = 100; }
        return parameters;
    }

    // The effect on every cluster that lists it, but the muted states. Flags 01: shown now, not stored.
    public static void SetEffect(Hidpp hidpp, MicState state, MicLight light)
    {
        var parameters = Parameters(light.Effect, light.Color, light.Period);
        for (int cluster = 0; cluster < state.Clusters.Count; cluster++)
        {
            if (state.Muted(cluster)) continue;
            int index = Array.IndexOf(state.Clusters[cluster], (byte)light.Effect);
            if (index >= 0) Write(hidpp, state, cluster, index, parameters, false);
        }
    }

    // A voice frame: Static in each light's colour (MicState.Lights), only for the ones whose colour changed from shown (-1 unknown).
    public static void SetColors(Hidpp hidpp, MicState state, int[] colors, int[] shown)
    {
        for (int light = 0; light < state.Lights && light < colors.Length; light++)
        {
            if (shown != null && light < shown.Length && shown[light] == colors[light]) continue;
            int cluster = state.InUse >= 0 ? state.InUse : light, index = Array.IndexOf(state.Clusters[cluster], (byte)0x01);
            if (index >= 0) Write(hidpp, state, cluster, index, Parameters(0x01, colors[light], 0), true);
        }
    }

    // A microphone that answers error 5 takes fn 1 only once software control is taken (fn 5 `01 03 04`, as lumen does on its error 5
    // and the keyboards need); it lasts until it loses power.
    static void Write(Hidpp hidpp, MicState state, int cluster, int index, byte[] parameters, bool quiet)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        var message = new byte[13];
        message[0] = (byte)cluster;
        message[1] = (byte)index;
        Array.Copy(parameters, 0, message, 2, 10);
        message[12] = 0x01;
        try
        {
            if (quiet) hidpp.CallUnlogged(feature, 1, message); else hidpp.Call(feature, 1, message);
        }
        catch (HidppError ex)
        {
            if (ex.Code != 5 || state.Controlled) throw;
            hidpp.Call(feature, 5, 0x01, 0x03, 0x04);
            state.Controlled = true;
            if (quiet) hidpp.CallUnlogged(feature, 1, message); else hidpp.Call(feature, 1, message);
        }
    }

    // A read answers the field, its type and its value.
    static int Field(Hidpp hidpp, int field) { return hidpp.Call(hidpp.FeatureIndex(0x8370), 2, 0, (byte)field)[3]; }

    public static MicSettings ReadSettings(Hidpp hidpp)
    {
        return new MicSettings
        {
            Muted = Field(hidpp, MuteField) == 0, Gain = Math.Max(0, Math.Min(100, Field(hidpp, GainField))),
            SmartLock = Field(hidpp, SmartLockField) != 0
        };
    }

    // A write sends no event, so the caller reads the fields again.
    public static void SetMuted(Hidpp hidpp, bool muted) { hidpp.Call(hidpp.FeatureIndex(0x8370), 3, 0, MuteField, (byte)(muted ? 0 : 1)); }

    public static void SetGain(Hidpp hidpp, int gain) { hidpp.Call(hidpp.FeatureIndex(0x8370), 3, 0, GainField, (byte)gain); }

    public static void SetSmartLock(Hidpp hidpp, bool on)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8370), 3, 0, SmartLockWrite, (byte)(on ? 0x07 : 0x06));
    }

    // The level from 0 to 1 for a loudness in dB below full scale: a 30 dB window, from -45 to -15 dB at sensitivity 50, 20 dB lower
    // at 100 and 20 higher at 0.
    public static double Level(double decibels, int sensitivity)
    {
        double floor = -45 - (sensitivity - 50) * 0.4;
        return Math.Max(0, Math.Min(1, (decibels - floor) / 30));
    }

    // Each cluster's colour for a level from 0 to 1. Voice brightness: the colour scaled by the level; Voice color: the quiet colour
    // turning into the loud one; Voice meter: the clusters lit one after the other, in the order of their indexes, from the quiet
    // colour to the loud one.
    public static int[] Frame(MicLight light, double level, int clusters)
    {
        var frame = new int[clusters];
        for (int cluster = 0; cluster < clusters; cluster++)
        {
            if (light.Effect == MicLight.VoiceBrightness) frame[cluster] = Scale(light.Color, level);
            else if (light.Effect == MicLight.VoiceColor) frame[cluster] = Mix(light.Color, light.Loud, level);
            else
            {
                double lit = Math.Max(0, Math.Min(1, level * clusters - cluster));
                frame[cluster] = Scale(Mix(light.Color, light.Loud, clusters > 1 ? cluster / (double)(clusters - 1) : 0), lit);
            }
        }
        return frame;
    }

    static int Scale(int color, double factor)
    {
        return (int)Math.Round((color >> 16 & 0xFF) * factor) << 16 | (int)Math.Round((color >> 8 & 0xFF) * factor) << 8
            | (int)Math.Round((color & 0xFF) * factor);
    }

    static int Mix(int from, int to, double amount)
    {
        Func<int, int> channel = shift =>
            (int)Math.Round((from >> shift & 0xFF) + ((to >> shift & 0xFF) - (from >> shift & 0xFF)) * amount);
        return channel(16) << 16 | channel(8) << 8 | channel(0);
    }
}
