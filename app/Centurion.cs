using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// What the Centurion devices share (the A50 X's base station, A50XBaseStation; the PRO X 2 LIGHTSPEED's dongle, ProX2Dongle): 64-byte
// reports on a vendor collection, each device with its own framing around a message shaped like HID++ 2.0's. Calls, the log and
// feature lookup are Hidpp's.
abstract class CenturionDevice : Hidpp
{
    public const int ReportLength = 64;
    readonly FileStream stream;
    readonly byte[] buffer = new byte[ReportLength];
    Task<int> pending;
    int calls = new Random().Next(14);
    // The scan and the battery timer's connection (Devices.CenturionBattery) tags its calls 15, others 1 to 14: both can be open on the
    // device at once, and each handle sees every reply.
    readonly bool probe;

    protected CenturionDevice() : base(false) { }

    protected CenturionDevice(string path, bool probe, string what) : base(false)
    {
        this.probe = probe;
        var handle = Devices.Open(path);
        if (handle.IsInvalid) throw new IOException("Can't open " + what + " (error " + Marshal.GetLastWin32Error() + ")");
        stream = new FileStream(handle, FileAccess.ReadWrite, 1, true);
    }

    public override void Dispose() { if (stream != null) stream.Dispose(); }

    // Root answers error 05 for a feature the device lacks, where HID++ answers index 0.
    protected static byte[] Refused(bool lookup, byte code, byte featureIndex, int fn, int replyLength)
    {
        if (lookup && code == 0x05) return new byte[replyLength];
        throw new HidppError(code, string.Format("Centurion error 0x{0:x2} (feature {1}, fn {2})", code, featureIndex, fn));
    }

    // 1 to 15: 0 marks the device's own events.
    protected byte NextSoftwareId() { return (byte)(probe ? 15 : 1 + (Interlocked.Increment(ref calls) & 0x7FFFFFFF) % 14); }

    protected virtual void WriteFrame(byte[] frame) { stream.Write(frame, 0, frame.Length); }

    protected virtual byte[] ReadFrame(DateTime deadline)
    {
        if (pending == null) pending = stream.ReadAsync(buffer, 0, buffer.Length);
        var milliseconds = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
        if (milliseconds <= 0 || !pending.Wait(milliseconds)) return null;
        pending = null;
        return (byte[])buffer.Clone();
    }
}

// What a Centurion headset's screen holds and its presets keep (A50XSettings, ProX2Settings; CenturionPage).
interface ICenturionSettings<TSettings>
{
    TSettings Clone();
    string ToText();
}

// What the Centurion headsets' protocols share (A50XProtocol, ProX2Protocol).
static class Centurion
{
    // Unlogged, since the log's list of reads is by HID++ id. Null for a feature the device lacks or a read it refuses.
    public static byte[] Read(Hidpp hidpp, int feature, int fn, params byte[] parameters)
    {
        try { return hidpp.CallUnlogged(hidpp.FeatureIndex(feature), fn, parameters); }
        catch (NotSupportedException) { return null; }
        catch (HidppError) { return null; }
    }

    public static string Hex(byte[] bytes, int count)
    {
        return BitConverter.ToString(bytes, 0, Math.Min(count, bytes.Length)).Replace("-", " ");
    }

    // Each getter is `<feature id>, <fn>…`: one line per function, its reply's first 16 bytes.
    public static void Getters(StringBuilder text, Hidpp hidpp, int[][] getters)
    {
        foreach (var getter in getters)
            for (int i = 1; i < getter.Length; i++)
            {
                var reply = Read(hidpp, getter[0], getter[i]);
                text.AppendLine(string.Format("{0:X4} fn{1}={2}", getter[0], getter[i], reply == null ? "none" : Hex(reply, 16)));
            }
    }

    public static bool SameGains(int[] gains, int[] others)
    {
        return gains == null ? others == null : others != null && gains.SequenceEqual(others);
    }

    // An equalizer's gains as a preset keeps them, separated by spaces; null unless there are count of them, each in range.
    public static int[] GainsFrom(string text, int least, int most, int count)
    {
        var parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var gains = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], out gains[i]) || gains[i] < least || gains[i] > most) return null;
        return gains.Length == count ? gains : null;
    }
}
