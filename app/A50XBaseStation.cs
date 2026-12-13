using System;
using System.Collections.Generic;
using System.Linq;

// The A50 X's base station: Centurion over its vendor collection's report 02 (docs/research/a50x.md), HID++ 2.0 in shape with its
// own framing, `02 0C <length> 00 <feature index> <fn << 4 | swid> <parameters>` in 64 bytes, the length counting from the 00. An error
// is `02 0C 05 00 FF <feature index> <fn/swid> <code>`.
class A50XBaseStation : CenturionDevice
{
    // Only on the A50 Gen 5 (0B1C), and only while root never answered: an A50 X whose root missed one answer would otherwise
    // write features at another firmware's indexes (LibreHub's 0x14 is 0x0806, which G HUB never touches).
    protected bool FallsBack;
    bool rootSilent, rootAnswered;
    // The Gen 5 base stations whose root didn't answer, so the scan and the battery timer don't wait for it each time.
    static readonly HashSet<string> SilentRoots = new HashSet<string>();
    readonly string path;

    // Where the features are on an A50 Gen 5 whose root doesn't answer a lookup: HeadsetControl's commands, which are these indexes
    // (AstroBar's A50 X has them too); the dock at 0x12 from HeadsetControlA50Gui (docs/research/a50x.md). Untried.
    static readonly Dictionary<int, byte> KnownIndexes = new Dictionary<int, byte>
    {
        { 0x0104, 0x06 }, { 0x0200, 0x08 }, { 0x0604, 0x09 }, { 0x0609, 0x0A }, { 0x020D, 0x0D }, { 0x0110, 0x0F }, { 0x020E, 0x12 },
        { 0x0801, 0x14 }
    };

    protected A50XBaseStation() { }

    public A50XBaseStation(string path, bool probe = false) : base(path, probe, "the base station")
    {
        this.path = path;
        FallsBack = path.IndexOf("PID_0B1C", StringComparison.OrdinalIgnoreCase) >= 0;
        lock (SilentRoots) rootSilent = FallsBack && probe && SilentRoots.Contains(path);
    }

    public static byte[] Frame(byte featureIndex, byte functionAndSoftware, byte[] parameters)
    {
        var frame = new byte[ReportLength];
        frame[0] = 0x02; frame[1] = 0x0C; frame[2] = (byte)(3 + parameters.Length);
        frame[4] = featureIndex; frame[5] = functionAndSoftware;
        Array.Copy(parameters, 0, frame, 6, parameters.Length);
        return frame;
    }

    byte Tag(int fn) { return (byte)(fn << 4 | NextSoftwareId()); }

    protected override void Write(byte featureIndex, int fn, byte[] parameters) { WriteFrame(Frame(featureIndex, Tag(fn), parameters)); }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        bool lookup = featureIndex == 0 && fn == 0 && parameters.Length >= 2;
        if (lookup && rootSilent) return Known(parameters);
        byte tag = Tag(fn);
        WriteFrame(Frame(featureIndex, tag, parameters));
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (true)
        {
            var reply = ReadFrame(deadline);
            if (reply == null)
            {
                if (!lookup || !FallsBack || rootAnswered) throw new TimeoutException("The base station didn't answer. Is it plugged in?");
                rootSilent = true;
                if (path != null) lock (SilentRoots) SilentRoots.Add(path);
                return Known(parameters);
            }
            if (reply.Length < 8 || reply[0] != 0x02 || reply[1] != 0x0C || reply[3] != 0x00) continue;
            if (reply[4] == 0xFF && reply[5] == featureIndex && reply[6] == tag)
            {
                if (lookup) rootAnswered = true;
                return Refused(lookup, reply[7], featureIndex, fn, ReportLength - 6);
            }
            // The declared length isn't always right (AstroBar), so the whole report is returned. On the A50 Gen 5 a read of fn 0
            // also takes the feature's event, the same layout, as it answers its battery with one (HeadsetControl); not on the A50 X,
            // where a handle's buffered events would stand in for the reply.
            if (reply[4] == featureIndex && (reply[5] == tag || FallsBack && fn == 0 && reply[5] == 0x00))
            {
                if (lookup) rootAnswered = true;
                return reply.Skip(6).ToArray();
            }
        }
    }

    static byte[] Known(byte[] parameters)
    {
        byte index;
        var reply = new byte[ReportLength - 6];
        if (KnownIndexes.TryGetValue(parameters[0] << 8 | parameters[1], out index)) reply[0] = index;
        return reply;
    }
}
