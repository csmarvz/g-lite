using System;
using System.Collections.Generic;
using System.Linq;

// The PRO X 2 LIGHTSPEED's dongle (0AF7): Centurion on its FFA0 collection, report 51 of 64 bytes, `51 <length> <flags> <payload>`
// (docs/research/prox2.md). The headset sits behind the dongle's bridge (0x0003): Hidpp's calls and feature lookups go to the headset
// through it, DongleCall to the dongle itself.
class ProX2Dongle : CenturionDevice
{
    const byte ReportId = 0x51;
    // A sub-message's bytes in the first frame, after the bridge's four, then in each next one; at most 12 bits of length.
    const int FirstPart = 56, NextPart = 60, MostMessage = 0x0FFF;
    byte bridge;

    protected ProX2Dongle() { }

    public ProX2Dongle(string path, bool probe = false) : base(path, probe, "the headset's dongle") { }

    public static byte[] Frame(byte flags, IList<byte> payload)
    {
        var frame = new byte[ReportLength];
        frame[0] = ReportId; frame[1] = (byte)(payload.Count + 1); frame[2] = flags;
        for (int i = 0; i < payload.Count; i++) frame[3 + i] = payload[i];
        return frame;
    }

    // A call to the headset: the bridge's fn 1 `<sub-device 0, length high> <length low>` and the sub-message `00 <feature index>
    // <fn/swid> <parameters>`, in as many frames as it takes, each flagged `<part> << 1 | <more follow>`.
    public static List<byte[]> BridgeFrames(byte bridgeIndex, byte softwareId, byte featureIndex, int fn, byte[] parameters)
    {
        var message = new List<byte> { 0x00, featureIndex, (byte)(fn << 4 | softwareId) };
        message.AddRange(parameters);
        if (message.Count > MostMessage) throw new ArgumentException("Too long for the headset's bridge");
        var frames = new List<byte[]>();
        int offset = 0;
        for (int part = 0; offset < message.Count; part++)
        {
            int size = Math.Min(part == 0 ? FirstPart : NextPart, message.Count - offset);
            var payload = part == 0
                ? new List<byte> { bridgeIndex, (byte)(0x10 | softwareId), (byte)(message.Count >> 8 & 0x0F), (byte)message.Count }
                : new List<byte>();
            payload.AddRange(message.GetRange(offset, size));
            offset += size;
            frames.Add(Frame((byte)(part << 1 | (offset < message.Count ? 1 : 0)), payload));
        }
        return frames;
    }

    // A call to the dongle itself (its root, FeatureSet, the bridge), answered `<feature index> <fn/swid> <reply>`.
    public byte[] DongleCall(byte featureIndex, int fn, params byte[] parameters)
    {
        byte tag = (byte)(fn << 4 | NextSoftwareId());
        WriteFrame(Frame(0, new[] { featureIndex, tag }.Concat(parameters).ToList()));
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (true)
        {
            var reply = ReadFrame(deadline);
            if (reply == null) throw new TimeoutException("The headset's dongle didn't answer. Is it plugged in?");
            if (reply[0] != ReportId) continue;
            if (reply[3] == 0xFF && reply[4] == featureIndex && reply[5] == tag)
                throw new HidppError(reply[6], string.Format("Centurion error 0x{0:x2} (dongle feature {1}, fn {2})", reply[6], featureIndex, fn));
            if (reply[3] == featureIndex && reply[4] == tag) return reply.Skip(5).ToArray();
        }
    }

    byte Bridge()
    {
        if (bridge == 0)
        {
            var reply = DongleCall(0, 0, 0x00, 0x03);
            if (reply[0] == 0) throw new NotSupportedException("The dongle has no bridge to the headset");
            bridge = reply[0];
        }
        return bridge;
    }

    // The bridge's fn 0: bytes 2 and 3 count the headsets connected, `03 E8 00 01 01` while it's on (HeadsetControl).
    public byte[] BridgeStatus() { return DongleCall(Bridge(), 0); }

    public bool HeadsetConnected()
    {
        var reply = BridgeStatus();
        return reply[2] != 0 || reply[3] != 0;
    }

    protected override void Write(byte featureIndex, int fn, byte[] parameters)
    {
        foreach (var frame in BridgeFrames(Bridge(), NextSoftwareId(), featureIndex, fn, parameters)) WriteFrame(frame);
    }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        byte bridgeIndex = Bridge(), softwareId = NextSoftwareId();
        byte bridgeTag = (byte)(0x10 | softwareId), tag = (byte)(fn << 4 | softwareId);
        foreach (var frame in BridgeFrames(bridgeIndex, softwareId, featureIndex, fn, parameters)) WriteFrame(frame);
        bool lookup = featureIndex == 0 && fn == 0;
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (true)
        {
            var reply = ReadFrame(deadline);
            if (reply == null) throw new TimeoutException("The headset didn't answer. Is it on?");
            if (reply[0] != ReportId) continue;
            // The dongle refuses the bridge call while the headset is off. Its `<bridge> 00 00 00` event (turned off) isn't taken: one
            // left in the handle's buffer may be older than the headset turning on again.
            if (reply[3] == 0xFF && reply[4] == bridgeIndex && reply[5] == bridgeTag)
                throw new TimeoutException("The headset didn't answer. Is it on?");
            // The acknowledgement (`<bridge> <1 << 4 | swid>`) is skipped; the answer is the bridge's event, software id 0.
            if (reply[3] != bridgeIndex || reply[4] != 0x10 || reply[7] != 0x00) continue;
            if (reply[8] == 0xFF && reply[9] == featureIndex && reply[10] == tag)
                return Refused(lookup, reply[11], featureIndex, fn, ReportLength - 10);
            if (reply[8] == featureIndex && reply[9] == tag) return reply.Skip(10).ToArray();
        }
    }
}
