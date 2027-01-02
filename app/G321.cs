using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// The G321 LIGHTSPEED's battery, through its dongle (0B39), which doesn't speak HID++ (docs/research/g321.md).
static class G321
{
    public const int ReplyLength = 61;
    // A headset that's off answers nothing, which costs the scan this wait.
    const int RequestLength = 67, PercentAt = 14, MillisecondsToAnswer = 1000;

    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] buffer, int length);

    // -1 for any other report.
    public static int Percent(byte[] report, int length)
    {
        return length == ReplyLength && report[0] == 0x27 && report[1] == 0x2B && report[2] == 0x00 && report[3] == 0x0B
            && report[PercentAt] <= 100 ? report[PercentAt] : -1;
    }

    // Returns whether the dongle could be opened, the headset on or not.
    public static bool ReadBattery(FoundDevice device)
    {
        try
        {
            using (var stream = new FileStream(Devices.Open(device.Path), FileAccess.ReadWrite, 1, true))
            using (var writer = Devices.OpenSync(device.Path, 0xC0000000))
            {
                var reply = new byte[ReplyLength];
                // Waiting before the request is sent, or the answer can be missed.
                var pending = stream.ReadAsync(reply, 0, reply.Length);
                var request = new byte[RequestLength];
                request[0] = 0x24;
                request[1] = 0x2B;
                if (!HidD_SetFeature(writer, request, request.Length)) return true;
                var deadline = DateTime.UtcNow.AddMilliseconds(MillisecondsToAnswer);
                while (true)
                {
                    int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0 || !pending.Wait(left)) return true;
                    int percent = Percent(reply, pending.Result);
                    if (percent >= 0) { device.Battery = percent; return true; }
                    pending = stream.ReadAsync(reply, 0, reply.Length);
                }
            }
        }
        catch (Exception) { return false; }
    }
}
