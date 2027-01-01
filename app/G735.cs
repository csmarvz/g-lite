using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// The G735's LIGHTSPEED dongle (0AD8): Centurion in 271-byte F2 reports on its FF03 collection, usage 1 (docs/research/g735.md). Unlike the
// A30's, which has nearly the same frames, it answers.
class G735Dongle : CenturionDevice
{
    public const int FrameLength = 271;
    // The header's byte 11, 20, counts from byte 15: 29 bytes are left for parameters.
    const int PartAt = 15, MessageAt = 16, MostParameters = 29;
    // The same in a G HUB capture (TaskbarVitals) and logitech-g735-openrgb; what each byte means isn't known.
    static readonly byte[] Header = { 0xF2, 0x01, 0x05, 0x1E, 0xFA, 0x82, 0x40, 0xCE, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00, 0x00 };
    // The scan can't ask the dongle whether the headset is on: one that's off costs it this wait.
    readonly int secondsToAnswer = 3;

    protected G735Dongle() { }

    public G735Dongle(string path, bool probe = false) : base(path, probe, "the headset's dongle", FrameLength)
    {
        if (probe) secondsToAnswer = 1;
    }

    public static byte[] Frame(byte featureIndex, byte functionAndSoftware, byte[] parameters)
    {
        if (parameters.Length > MostParameters) throw new ArgumentException("Too long for the G735's report");
        var frame = new byte[FrameLength];
        Header.CopyTo(frame, 0);
        frame[MessageAt] = featureIndex;
        frame[MessageAt + 1] = functionAndSoftware;
        parameters.CopyTo(frame, MessageAt + 2);
        return frame;
    }

    protected override void Write(byte featureIndex, int fn, byte[] parameters)
    {
        WriteFrame(Frame(featureIndex, (byte)(fn << 4 | NextSoftwareId()), parameters));
    }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        byte tag = (byte)(fn << 4 | NextSoftwareId());
        WriteFrame(Frame(featureIndex, tag, parameters));
        var deadline = DateTime.UtcNow.AddSeconds(secondsToAnswer);
        while (true)
        {
            var reply = ReadFrame(deadline);
            if (reply == null) throw new TimeoutException("The headset didn't answer. Is it on?");
            // Byte 1 is 00 from the headset. A later part of a long message (byte 15, as on the A30) has no feature index.
            if (reply[0] != 0xF2 || reply[1] != 0x00 || reply[PartAt] >> 1 != 0) continue;
            if (reply[MessageAt] == 0xFF && reply[MessageAt + 1] == featureIndex && reply[MessageAt + 2] == tag)
                return Refused(featureIndex == 0 && fn == 0, reply[MessageAt + 3], featureIndex, fn, 16);
            if (reply[MessageAt] == featureIndex && reply[MessageAt + 1] == tag) return reply.Skip(MessageAt + 2).ToArray();
        }
    }
}

// The colours G-Lite shows on the two zones, live.
class G735Light
{
    public const int Zones = 2;
    public bool Off;
    public int[] Colors = { 0xFFFFFF, 0xFFFFFF };

    public G735Light Clone() { return new G735Light { Off = Off, Colors = (int[])Colors.Clone() }; }

    public string ToText() { return (Off ? "off" : "static") + string.Concat(Colors.Select(color => " " + color.ToString("X6"))); }

    public static G735Light FromText(string text)
    {
        var parts = text.Split(' ');
        if (parts.Length != 1 + Zones || parts[0] != "off" && parts[0] != "static"
            || parts.Skip(1).Any(part => part.Length != 6 || !part.All(Uri.IsHexDigit))) return null;
        return new G735Light { Off = parts[0] == "off", Colors = parts.Skip(1).Select(part => Convert.ToInt32(part, 16)).ToArray() };
    }

    public static bool Same(G735Light one, G735Light other)
    {
        return one == null || other == null ? one == other : one.ToText() == other.ToText();
    }
}

class G735Settings : ICenturionSettings<G735Settings>
{
    // -1 for what the headset didn't answer, or not in a known layout.
    public int Sidetone = -1, SleepMinutes = -1;
    // Null: the headset runs its own lighting.
    public G735Light Light;

    public G735Settings Clone()
    {
        return new G735Settings { Sidetone = Sidetone, SleepMinutes = SleepMinutes, Light = Light == null ? null : Light.Clone() };
    }

    public string ToText() { return Sidetone + "," + SleepMinutes + "|" + (Light == null ? "" : Light.ToText()); }

    // Null when it isn't a G735 preset.
    public static G735Settings FromText(string text)
    {
        var sections = (text ?? "").Split('|');
        var parts = sections[0].Split(',');
        int sidetone, minutes;
        if (sections.Length != 2 || parts.Length != 2 || !int.TryParse(parts[0], out sidetone) || !int.TryParse(parts[1], out minutes)) return null;
        var light = sections[1] == "" ? null : G735Light.FromText(sections[1]);
        if (sections[1] != "" && light == null) return null;
        return new G735Settings { Sidetone = sidetone, SleepMinutes = minutes, Light = light };
    }
}

class G735State
{
    public G735Settings Set = new G735Settings();
    // How its sidetone and auto sleep are written, as on the PRO X 2 and G522.
    public readonly ProX2State Layout = new ProX2State();
    public bool HasLight;
}

static class G735Protocol
{
    const int Battery = ProX2Protocol.Battery, Sleep = ProX2Protocol.Sleep, Sidetone = ProX2Protocol.Sidetone;
    const int Effects = 0x0600, OnboardProfiles = 0x0634, Streaming = 0x0635;

    // `<percent> <next level> <state>`, state 1 and 2 charging (TaskbarVitals); false for an answer that isn't one.
    public static bool ReadBattery(Hidpp hidpp, FoundDevice device)
    {
        var reply = hidpp.CallUnlogged(hidpp.FeatureIndex(Battery), 0);
        if (reply[0] > 100) return false;
        device.Battery = reply[0];
        device.Charging = reply[2] == 1 || reply[2] == 2;
        return true;
    }

    // Nobody is known to have read the sidetone or auto sleep of a G735: they're taken only in a layout another Centurion headset has,
    // with nothing after it.
    public static G735State Read(Hidpp hidpp)
    {
        // The headset off, its dongle may refuse calls rather than stay silent (TaskbarVitals); every G735 has the battery. Called, not
        // only looked up: the index stays known from an earlier read.
        try { hidpp.CallUnlogged(hidpp.FeatureIndex(Battery), 0); }
        catch (HidppError) { throw new TimeoutException("The headset didn't answer. Is it on?"); }
        catch (NotSupportedException) { throw new TimeoutException("The headset didn't answer. Is it on?"); }
        var state = new G735State();
        ReadSidetone(hidpp, state);
        ReadSleep(hidpp, state);
        state.HasLight = new[] { Effects, OnboardProfiles, Streaming }.All(feature => Has(hidpp, feature));
        return state;
    }

    static bool Has(Hidpp hidpp, int feature)
    {
        try { return hidpp.FeatureIndex(feature) != 0; }
        catch (HidppError) { return false; }
        catch (NotSupportedException) { return false; }
    }

    static bool EndsAt(byte[] reply, int length) { return reply.Skip(length).Take(16 - length).All(value => value == 0); }

    // One microphone, 1: `01 01 <level>` below version 2, 0 to 100; `01 01 <reserved> <level>` from it, with the levels counted by fn 2.
    static void ReadSidetone(Hidpp hidpp, G735State state)
    {
        var reply = Centurion.Read(hidpp, Sidetone, 0);
        if (reply == null || reply[0] != 1 || reply[1] != 1) return;
        var layout = state.Layout;
        layout.SidetoneVersion = ProX2Protocol.Version(hidpp, Sidetone);
        int levelAt = layout.SidetoneVersion >= 2 ? 3 : 2;
        if (levelAt == 3)
        {
            var info = Centurion.Read(hidpp, Sidetone, 2);
            if (info == null || info[2] < 2) return;
            layout.SidetoneLevels = info[2];
        }
        if (reply[levelAt] < layout.SidetoneLevels && EndsAt(reply, levelAt + 1)) state.Set.Sidetone = reply[levelAt];
    }

    // As ProX2Protocol.Read: one byte below version 3, two at 3 with the minutes second, three from 4.
    static void ReadSleep(Hidpp hidpp, G735State state)
    {
        var reply = Centurion.Read(hidpp, Sleep, 0);
        if (reply == null) return;
        int version = ProX2Protocol.Version(hidpp, Sleep), length = version >= 4 ? 3 : version == 3 ? 2 : 1;
        if (!EndsAt(reply, length)) return;
        state.Layout.SleepAt = length == 2 ? 1 : 0;
        state.Layout.Sleep = reply.Take(length).ToArray();
        state.Set.SleepMinutes = reply[state.Layout.SleepAt];
    }

    // logitech-g735-openrgb's calls: 0x0634 fn 1 `02` (host mode), 0x0600 fn 5 `01 03 05` (software control), fn 1 effect 5 (streaming)
    // on every cluster, in RAM only (the last 01, as in 0x8071), then 0x0635 fn 1 with each zone's colour and fn 7 to show them.
    // All of them each time: the headset forgets them when it turns off, which G-Lite may not see.
    public static void SetLight(Hidpp hidpp, G735Light light)
    {
        byte effects = hidpp.FeatureIndex(Effects), profiles = hidpp.FeatureIndex(OnboardProfiles), streaming = hidpp.FeatureIndex(Streaming);
        var colors = new List<byte>();
        for (int zone = 0; zone < G735Light.Zones; zone++)
        {
            int color = light.Off ? 0 : light.Colors[zone];
            colors.AddRange(new[] { (byte)zone, (byte)(color >> 16), (byte)(color >> 8), (byte)color });
        }
        // The two places left, unused.
        colors.AddRange(new byte[] { 0xFF, 0, 0, 0, 0xFF, 0, 0, 0 });
        try
        {
            hidpp.Call(profiles, 1, 0x02);
            hidpp.Call(effects, 5, 0x01, 0x03, 0x05);
            hidpp.Call(effects, 1, 0xFF, 0x05, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x01);
            hidpp.Call(streaming, 1, colors.ToArray());
            hidpp.Call(streaming, 7, 0x01);
        }
        catch (Exception ex)
        {
            // Stopped halfway, the lights could stay off.
            try { HandBack(hidpp); }
            catch (IOException) { }
            // The headset off, its dongle may refuse calls rather than stay silent (TaskbarVitals): then the battery's too, and the light
            // isn't one the headset won't take.
            if (ex is HidppError && Centurion.Read(hidpp, Battery, 0) == null) throw new TimeoutException("The headset didn't answer. Is it on?");
            throw;
        }
    }

    // Back to the headset's own lighting, answered, so a headset that didn't take it is asked again at quit.
    static void Release(Hidpp hidpp)
    {
        hidpp.Call(hidpp.FeatureIndex(Effects), 5, 0x01, 0x00, 0x00);
        hidpp.Call(hidpp.FeatureIndex(OnboardProfiles), 1, 0x01);
    }

    // The same without waiting for an answer: at quit, a headset that's off would hold it up.
    public static void HandBack(Hidpp hidpp)
    {
        hidpp.SendWithoutReply(hidpp.FeatureIndex(Effects), 5, 0x01, 0x00, 0x00);
        hidpp.SendWithoutReply(hidpp.FeatureIndex(OnboardProfiles), 1, 0x01);
    }

    // Writes what differs from sent, and notes there what was taken.
    public static void Write(Hidpp hidpp, G735State state, G735Settings want, G735Settings sent)
    {
        var write = new SettingsWrite();
        write.Do(want.Sidetone >= 0 && want.Sidetone != sent.Sidetone,
            () => ProX2Protocol.SetSidetone(hidpp, state.Layout, want.Sidetone), () => sent.Sidetone = want.Sidetone);
        write.Do(want.SleepMinutes >= 0 && state.Layout.Sleep != null && want.SleepMinutes != sent.SleepMinutes,
            () => ProX2Protocol.SetSleep(hidpp, state.Layout, want.SleepMinutes), () => sent.SleepMinutes = want.SleepMinutes);
        write.Do(state.HasLight && !G735Light.Same(want.Light, sent.Light), () =>
        {
            if (want.Light == null) { Release(hidpp); return; }
            try { SetLight(hidpp, want.Light); }
            // Refused, and handed back: the light sent before is gone too.
            catch (HidppError) { sent.Light = null; throw; }
        }, () => sent.Light = want.Light == null ? null : want.Light.Clone());
        write.Finish();
    }

    // `<feature>, <fn>, <parameters>`: the reads the other Centurion headsets answer (docs/research/prox2.md, g522.md, a30.md), 0x0600's
    // information, and 0x0634's fn 0 and 2, which G HUB calls without parameters. Not the serial (0x0100 fn 2) or the name (0x0101).
    static readonly int[][] Reads =
    {
        new[] { 0x0100, 0 }, new[] { 0x0100, 1, 0x00 }, new[] { Battery, 0 }, new[] { Sleep, 0 }, new[] { Sidetone, 0 }, new[] { Sidetone, 2 },
        new[] { 0x0200, 0 }, new[] { 0x0601, 0 }, new[] { 0x0602, 0 }, new[] { 0x0608, 0 }, new[] { 0x0609, 0 },
        new[] { 0x0201, 0 }, new[] { 0x020D, 0 }, new[] { 0x020D, 1, 0x00, 0x00 }, new[] { 0x020D, 3, 0x00 }, new[] { 0x0636, 0 },
        new[] { 0x0636, 1, 0x00 }, new[] { Effects, 0, 0xFF, 0xFF, 0x00 }, new[] { OnboardProfiles, 0 }, new[] { OnboardProfiles, 2 }
    };

    public static string Report(Hidpp hidpp)
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine("Headset features");
        try
        {
            ProX2Protocol.ListFeatures(text, (index, fn, parameters) => hidpp.CallUnlogged(index, fn, parameters), hidpp.FeatureIndex(0x0001));
        }
        catch (Exception ex) { text.AppendLine("stopped: " + ex.Message); }
        try
        {
            foreach (var feature in new[] { Sidetone, Sleep, 0x0201, 0x020D, 0x0636 })
                text.AppendLine(string.Format("{0:X4} version {1}", feature, ProX2Protocol.Version(hidpp, feature)));
            foreach (var read in Reads)
            {
                var parameters = read.Skip(2).Select(value => (byte)value).ToArray();
                text.AppendLine(string.Format("{0:X4} fn{1}{2}={3}", read[0], read[1],
                    parameters.Length == 0 ? "" : " " + Centurion.Hex(parameters, parameters.Length),
                    Centurion.Answer(hidpp, read[0], read[1], 54, parameters)));
            }
        }
        catch (Exception ex) { text.AppendLine("stopped: " + ex.Message); }
        return text.ToString();
    }
}
