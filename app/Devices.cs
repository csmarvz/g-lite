using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

static class Devices
{
    // A receiver's 0x41 notice, 10 <index> 41 <protocol> <flags> <wireless id LE>: flags bit 6 is set while the link is down (Solaar
    // reads the byte after the protocol type; MyHUB, docs/research/more-references.md).
    public static bool LinkUp(byte[] report) { return report.Length > 4 && (report[4] & 0x40) == 0; }

    const string HidClass = "#{4d1e55b2-f16f-11cf-88cb-001111000030}";
    // GUID_DEVINTERFACE_USB_DEVICE: devices Windows has no HID driver for too.
    const string UsbClass = "#{a5dcbf10-6530-11d2-901f-00c04fb951ed}";
    public static readonly string[] Kinds = { "keyboard", "device", "device", "mouse", "mouse", "mouse", "device", "device", "headset" };

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(
        string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, short[] caps);
    [StructLayout(LayoutKind.Sequential)]
    struct HidAttributes { public int Size; public ushort Vendor, Product, Version; }
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HidAttributes attributes);
    [DllImport("hid.dll", CharSet = CharSet.Unicode)]
    static extern bool HidD_GetProductString(SafeFileHandle handle, System.Text.StringBuilder buffer, int length);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_Size(out int length, ref Guid interfaceClass, string deviceId, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List(ref Guid interfaceClass, string deviceId, char[] buffer, int length, int flags);

    static readonly Regex PlainModels = new Regex(@"PID_(C22D|C22E|C229|C24D|C216|C218|C219|004F|0050|" + RacingGear.Ids + ")", RegexOptions.IgnoreCase);
    // Audio devices, and old devices that may not speak HID++ (or answer it): listed for their report when the HID++ scan didn't find them.
    // Ids from docs/research/device-map.md and usb-id-registry.md. Each keyboard by its G-key or LCD component, so it's listed once.
    static readonly Regex UnfoundModels = new Regex(
        @"VID_046D&PID_(0[AB][0-9A-F]{2}|C01E|C041|C048|C049|C051|C066|C068|C06B|C07C|C21C|C222|C225|C227|C22B|C245|C246|C247|C248|C249|C24A|C24B|C24C|C24E|C531)", RegexOptions.IgnoreCase);
    static readonly Dictionary<string, string[]> PlainNames = new Dictionary<string, string[]>
    {
        { "C22D", new[] { "G510 Gaming Keyboard", "keyboard" } },
        { "C22E", new[] { "G510 Gaming Keyboard", "keyboard" } },
        { "004F", new[] { "ASTRO A30", "headset" } },
        { "0050", new[] { "ASTRO A30", "headset" } },
        { "0AD8", new[] { "G735 Gaming Headset", "headset" } },
        { "0B39", new[] { "G321 LIGHTSPEED Gaming Headset", "headset" } },
        { "C216", new[] { "Gamepad F310", "gamepad" } },
        { "C218", new[] { "Rumble Gamepad F510", "gamepad" } },
        { "C219", new[] { "Wireless Gamepad F710", "gamepad" } },
        { "C01E", new[] { "MX518 Optical Mouse", "mouse" } },
        { "C051", new[] { "MX518 Optical Mouse", "mouse" } },
        { "C041", new[] { "G5 Laser Mouse", "mouse" } },
        { "C049", new[] { "G5 Laser Mouse", "mouse" } },
        { "C048", new[] { "G9 Laser Mouse", "mouse" } },
        { "C066", new[] { "G9x Laser Mouse", "mouse" } },
        { "C249", new[] { "G9x Laser Mouse", "mouse" } },
        { "C068", new[] { "G500 Laser Mouse", "mouse" } },
        { "C24E", new[] { "G500s Laser Gaming Mouse", "mouse" } },
        { "C06B", new[] { "G700 Wireless Gaming Mouse", "mouse" } },
        { "C07C", new[] { "G700s Rechargeable Gaming Mouse", "mouse" } },
        { "C531", new[] { "G700 / G700s", "mouse" } },
        { "C246", new[] { "G300 Gaming Mouse", "mouse" } },
        { "C245", new[] { "G400 Optical Mouse", "mouse" } },
        { "C24C", new[] { "G400s Optical Mouse", "mouse" } },
        { "C247", new[] { "G100s Optical Gaming Mouse", "mouse" } },
        { "C24A", new[] { "G600 Gaming Mouse", "mouse" } },
        { "C225", new[] { "G11 Gaming Keyboard", "keyboard" } },
        { "C21C", new[] { "G13 Advanced Gameboard", "keyboard" } },
        { "C222", new[] { "G15 Gaming Keyboard", "keyboard" } },
        { "C227", new[] { "G15 Gaming Keyboard", "keyboard" } },
        { "C229", new[] { "G19 Gaming Keyboard", "keyboard" } },
        { "C24B", new[] { "G103 Gaming Keyboard", "keyboard" } },
        { "C248", new[] { "G105 Gaming Keyboard", "keyboard" } },
        { "C22B", new[] { "G110 Gaming Keyboard", "keyboard" } },
        { "C24D", new[] { "G710 Gaming Keyboard", "keyboard" } },
    };

    public static string[] HidIds() { return Ids(HidClass, @"\\?\HID#"); }

    // Logitech's ids Windows lists now with this interface class, and the A30's, under ASTRO's vendor id.
    static string[] Ids(string interfaceClass, string start)
    {
        var classId = new Guid(interfaceClass.Substring(2, 36));
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int length;
            if (CM_Get_Device_Interface_List_Size(out length, ref classId, null, 0) != 0) break;
            var buffer = new char[length];
            if (CM_Get_Device_Interface_List(ref classId, null, buffer, length, 0) != 0) continue;
            return new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => path.StartsWith(start, StringComparison.OrdinalIgnoreCase)
                    && Regex.IsMatch(path, "046D|VID_9886&PID_00(4F|50)", RegexOptions.IgnoreCase) && path.LastIndexOf("#{") > 4)
                .Select(path => path.Substring(4, path.LastIndexOf("#{") - 4).Replace('#', '\\').ToUpperInvariant()).ToArray();
        }
        return new string[0];
    }

    public static string PathOf(string id) { return @"\\?\" + id.Replace('\\', '#') + HidClass; }

    public static SafeFileHandle Open(string path) { return CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); }

    public static SafeFileHandle OpenSync(string path, uint access) { return CreateFile(path, access, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }

    public static string[] PlainIds(string pid)
    {
        return pid == "" ? new string[0] : HidIds().Where(id => id.Contains("PID_" + pid.ToUpperInvariant())).OrderBy(id => id).ToArray();
    }

    public static string Unfound(string id, IEnumerable<string> foundPaths)
    {
        var match = UnfoundModels.Match(id);
        if (!match.Success) return null;
        string pid = match.Groups[1].Value.ToUpperInvariant();
        return foundPaths.Any(path => path != null && path.IndexOf("PID_" + pid, StringComparison.OrdinalIgnoreCase) >= 0) ? null : pid;
    }

    // The A30's dongle has two more collections on its page, small inputs, listed before the one its reports come on, usage 1 (#60).
    public static bool IsVendorCollection(int vendorPage, int page, int usage)
    {
        return page == vendorPage && (page != 0xFF03 || usage == 1);
    }

    static List<FoundDevice> FindPlainHid(string[] ids, List<FoundDevice> found)
    {
        var foundPaths = found.Select(device => device.Path).ToList();
        var plain = new List<FoundDevice>();
        var listedPids = ids
            .Select(id => PlainModels.Match(id))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value.ToUpperInvariant())
            .Concat(ids.Select(id => Unfound(id, foundPaths)).Where(pid => pid != null))
            .Distinct();
        foreach (var pid in listedPids)
        {
            var paths = ids.Where(id => id.Contains("PID_" + pid)).OrderBy(id => id).Select(PathOf).ToList();
            string[] known;
            PlainNames.TryGetValue(pid, out known);
            var name = paths
                .Select(Product)
                .Select(product => Regex.Replace(product ?? "", @"^Logitech\s+", "", RegexOptions.IgnoreCase))
                // The G522's dongle is "G522 LIGHTSPEED - Wireless Mode" (HeadsetLink).
                .Select(product => pid == "0B18" ? Regex.Replace(product, @"\s+-\s+Wireless Mode$", "", RegexOptions.IgnoreCase) : product)
                // The G710+ says "Logitech G710 Keyboard" (lsusb in K900's g710).
                .Select(product => pid == "C24D" ? Regex.Replace(product, @"\s+Keyboard$", " Gaming Keyboard", RegexOptions.IgnoreCase) : product)
                .FirstOrDefault(FoundDevice.LooksG)
                ?? (known != null ? known[0] : null);
            // A headset charging over USB also shows its charging port, like the PRO X Wireless's 0ABB "Battery Charger": it has
            // nothing to read or change.
            string[] racing;
            if (RacingGear.Names.TryGetValue(pid, out racing)) name = RacingGear.Name(pid, paths.Select(Product));
            if (name == null || name.EndsWith("Charger", StringComparison.OrdinalIgnoreCase)) continue;
            string kind = racing != null ? racing[1] : known != null ? known[1] : name.ToUpper().Contains("SPEAKER") ? "device" : "headset";
            // The G510 takes its feature reports on its vendor collection (usage page FF00, MI_01&COL02 in its report), the G19 on
            // its MI_01&COL02 too (G19Control; FF00 in LGS's device files), the G710+ on its MI_01&COL03 (g710-keys), the G600
            // and the G300 on usage page FF80 (LGS's device files; the G300's from PeriHub, which was used on Windows), the A50 X and A50 Gen 5 on FF32 (docs/research/a50x.md), the
            // PRO X 2 LIGHTSPEED and the G522 on FFA0 (docs/research/prox2.md, g522.md), the A30 and the G735 on FF03
            // (docs/research/a30.md, g735.md), the G321 on FF00, usage 0212 (docs/research/g321.md).
            // The G29 takes its commands on its joystick collection, page 1, and the other racing gear is listened to there.
            int vendorPage = pid == "C22D" || pid == "C22E" || pid == "C229" || pid == "C24D" || pid == "0B39" ? 0xFF00 : pid == "C24A" || pid == "C246" ? 0xFF80
                : pid == "0B0B" || pid == "0B1C" ? 0xFF32 : pid == "0AF7" || pid == "0B18" ? 0xFFA0
                : pid == "004F" || pid == "0050" || pid == "0AD8" ? 0xFF03
                : racing != null ? 0x0001 : 0;
            var vendor = vendorPage != 0
                ? paths.FirstOrDefault(path =>
                {
                    int page, usage, outputLength;
                    ReadHidCaps(path, out page, out usage, out outputLength);
                    return IsVendorCollection(vendorPage, page, usage) && (pid != "0B39" || usage == 0x0212);
                })
                : null;
            var device = new FoundDevice
            {
                Key = "plain|" + pid, Path = vendor ?? paths[0], HasVendorCollection = vendor != null,
                // The PRO X 2's, the G522's, the A30's, the G735's and the G321's dongles are their LIGHTSPEED receivers, as the PRO X Wireless's is
                // (relabelled in ScanPort).
                Name = name, Kind = kind,
                Link = pid == "0AF7" || pid == "0B18" || pid == "004F" || pid == "0050" || pid == "0AD8" || pid == "0B39" ? "LIGHTSPEED" : "USB",
                Index = 0xFF, Models = "USB " + pid, PlainHid = true
            };
            if (device.IsA50X || device.IsBridgedHeadset || device.IsG735) CenturionBattery(device);
            if (device.IsG321) G321.ReadBattery(device);
            if (device.IsA30) { device.Battery = A30Protocol.LastBattery.Battery; device.Charging = A30Protocol.LastBattery.Charging; }
            if (racing != null) device.Version = Version(device.Path);
            if (device.IsG29 || device.IsG29InOtherMode) device.Name = RacingGear.Names["C24F"][0];
            plain.Add(device);
        }
        // Unplugged: the headset may come back at another level, or off.
        if (!plain.Any(device => device.IsA30)) A30Protocol.ForgetBattery();
        return plain;
    }

    // Racing gear that's plugged in with no HID device: in a console mode, or held by Logitech's WinUSB driver (docs/research/g29.md).
    static IEnumerable<FoundDevice> UnreachableRacingGear()
    {
        var usbIds = Ids(UsbClass, @"\\?\USB#");
        // Listed after the USB ids, not at the scan's start: a wheel that changed mode meanwhile would look unreachable.
        var hidIds = HidIds();
        return usbIds
            .Select(id => Regex.Match(id, "PID_(" + RacingGear.Ids + ")"))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Where(pid => !hidIds.Any(id => id.Contains("PID_" + pid)))
            .Select(pid => new FoundDevice
            {
                // Only the ids: the whole path can hold a serial number.
                Key = "plain|" + pid, Path = @"\\?\usb#vid_046d&pid_" + pid, Name = RacingGear.Names[pid][0], Kind = RacingGear.Names[pid][1],
                Link = "USB", Index = 0xFF, Models = "USB " + pid, PlainHid = true, Unreachable = true
            });
    }

    class HidPort { public string Id, Group, LongPath, ShortPath; }

    public static void ReadHidCaps(string path, out int page, out int outputLength)
    {
        int usage;
        ReadHidCaps(path, out page, out usage, out outputLength);
    }

    static void ReadHidCaps(string path, out int page, out int usage, out int outputLength)
    {
        page = 0; usage = 0; outputLength = 0;
        // Without read or write access, which the caps don't need: a direct drive wheel's force collection isn't opened to write.
        using (var handle = OpenSync(path, 0))
        {
            if (handle.IsInvalid) return;
            IntPtr data;
            if (!HidD_GetPreparsedData(handle, out data)) return;
            var caps = new short[HidCaps.Length];
            HidP_GetCaps(data, caps);
            HidD_FreePreparsedData(data);
            page = (ushort)caps[HidCaps.UsagePage];
            usage = (ushort)caps[HidCaps.Usage];
            outputLength = caps[HidCaps.OutputLength];
        }
    }

    // The USB version (bcdDevice), 0 when it can't be read.
    static int Version(string path)
    {
        using (var handle = OpenSync(path, 0))
        {
            var attributes = new HidAttributes { Size = Marshal.SizeOf(typeof(HidAttributes)) };
            return !handle.IsInvalid && HidD_GetAttributes(handle, ref attributes) ? attributes.Version : 0;
        }
    }

    static List<HidPort> Ports(string[] ids)
    {
        var groups = new Dictionary<string, HidPort>();
        foreach (var id in ids)
        {
            int colAt = id.IndexOf("&COL", StringComparison.OrdinalIgnoreCase), slash = id.LastIndexOf('\\'),
                ampAt = id.LastIndexOf('&');
            if (colAt < 0 || slash < 0 || ampAt < slash || PlainModels.IsMatch(id)
                || Regex.IsMatch(id, "PID_(" + RacingGear.FirmwareIds + ")")) continue;
            var group = id.Substring(0, colAt) + "|" + id.Substring(slash, ampAt - slash);
            int page, outputLength;
            var path = PathOf(id);
            ReadHidCaps(path, out page, out outputLength);
            if (page < 0xFF00 || (outputLength != 20 && outputLength != 7)) continue;
            HidPort port;
            if (!groups.TryGetValue(group, out port)) groups[group] = port = new HidPort { Group = group };
            if (outputLength == 20) { port.LongPath = path; port.Id = id; } else port.ShortPath = path;
        }
        return groups.Values.Where(port => port.LongPath != null).ToList();
    }

    public static Dictionary<string, string> Shorts = new Dictionary<string, string>();

    static readonly Dictionary<int, string> Others = new Dictionary<int, string> { { 0x4023, "K270/K295" } };

    // Devices that don't name themselves as sold: the original PRO X SUPERLIGHT answers PRO X Wireless, the headset's name
    // (docs/reports/proxsuperlight-4093.txt). Matched on the model IDs in 0x0003, which it gives on the cable too, or on the
    // wireless ID while it's asleep. Its backups move with the new settings key: the headset makes none. The G602 answers Wireless
    // Gaming Mouse (docs/reports/g602-402c-20261228-1213.txt).
    static readonly Dictionary<int, string> Renamed = new Dictionary<int, string> { { 0x4093, "PRO X SUPERLIGHT" }, { 0x402C, "G602" } };

    public static List<FoundDevice> Scan()
    {
        var ids = HidIds();
        var ports = Ports(ids);
        Shorts = ports
            .Where(port => port.ShortPath != null)
            .GroupBy(port => port.LongPath)
            .ToDictionary(group => group.Key, group => group.First().ShortPath);
        var tasks = ports
            .Select(port => Task.Run(() =>
            {
                try { return ScanPort(port); }
                catch (Exception) { return new List<FoundDevice>(); }
            }))
            .ToArray();
        Task.WaitAll(tasks, 20000);
        var all = tasks.Where(task => task.IsCompleted).SelectMany(task => task.Result).ToList();
        try { all.AddRange(FindPlainHid(ids, all)); } catch (Exception) { }
        try { all.AddRange(UnreachableRacingGear()); } catch (Exception) { }
        // A mouse paired with two receivers (its own and the POWERPLAY's) is listed asleep on the one it isn't using (#29). Two of the
        // same model, one asleep, show as one until it wakes.
        all.RemoveAll(device => device.Asleep && device.WirelessId != 0
            && all.Any(other => !other.Asleep && (other.WirelessId == device.WirelessId
                || Regex.IsMatch(other.Models, @"\b" + device.WirelessId.ToString("X4") + @"\b"))));
        foreach (var device in all.Where(device => !device.Asleep && device.BatteryFromVoltage))
            Remember(device, DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute);
        foreach (var device in all.Where(device => Others.ContainsKey(device.WirelessId)))
        {
            device.Name = Others[device.WirelessId];
            device.BatteryGoodOrLowOnly = true;
        }
        foreach (var device in all)
            foreach (var entry in Renamed.Where(entry => device.WirelessId == entry.Key
                || Regex.IsMatch(device.Models, @"\bLIGHTSPEED " + entry.Key.ToString("X4") + @"\b")))
            {
                var oldKey = device.SettingsKey;
                device.Name = entry.Value;
                Backups.Move(oldKey, device.SettingsKey);
            }
        foreach (var device in all.Where(device => device.IsLitra)) device.Kind = "light";
        foreach (var device in all.Where(device => device.IsMicrophone)) device.Kind = "microphone";
        foreach (var device in all.Where(device => !device.Asleep && device.WirelessId != 0))
            Settings.Set("seen." + device.WirelessId.ToString("X4"), device.Name + "|" + device.Kind);
        return all
            .Where(device => device.Name != "")
            .OrderBy(device => device.PlainHid || device.IsG || Others.ContainsKey(device.WirelessId) ? 0 : 1)
            .ThenBy(device => device.Kind == "keyboard" ? 0 : device.Kind == "mouse" ? 1 : device.Kind == "headset" ? 2 : 3)
            .ThenBy(device => device.Name)
            .ToList();
    }

    public static void Remember(FoundDevice device, long minute)
    {
        if (device.Battery < 0) return;
        var key = "battery." + device.SettingsKey;
        var saved = Settings.Get(key).Split('|');
        int level, wasCharging;
        long at;
        if (device.ExternalPower && saved.Length == 3
            && int.TryParse(saved[0], out level) && long.TryParse(saved[1], out at) && int.TryParse(saved[2], out wasCharging))
        {
            long minutes = minute - at;
            if (wasCharging == 1) device.Battery = Math.Max(device.Battery, (int)Math.Min(100, level + minutes));
            else if (minutes < 60) device.Battery = Math.Max(device.Battery, level);
        }
        Settings.Set(key, device.Battery + "|" + minute + "|" + (device.Charging ? 1 : 0));
    }

    static string LinkOf(string id)
    {
        if (id.Contains("{00001812")) return "Bluetooth";
        var match = Regex.Match(id, @"PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
        var pid = match.Success ? match.Groups[1].Value.ToUpper() : "";
        if (pid == "C52B" || pid == "C532" || pid == "C534") return "Unifying";
        if (pid == "C548") return "Bolt";
        if (pid == "C531") return "Wireless";
        return "LIGHTSPEED";
    }

    // The receiver sends 0x41 when a device's link drops or comes back only with the wireless notification flag set in register
    // 0x00 (byte 1 bit 0x01), as Solaar sets it on every receiver; it's kept in the receiver's memory until it's unplugged, so
    // G HUB may have left it on. The other flags stay as read: "software present" (byte 1 bit 0x08) changes what devices send.
    static void ConnectionNotices(ScanProbe probe, string link)
    {
        var flags = probe.Register(0xFF, 0x81, 0x00);
        if (flags == null || (flags[1] & 0x01) != 0) return;
        if (probe.Register(0xFF, 0x80, 0x00, flags[0], (byte)(flags[1] | 0x01), flags[2]) != null)
            Log.Add(link + " receiver", "sent",
                "connection notices on (register 0x00 was " + BitConverter.ToString(flags, 0, 3).Replace("-", " ") + ")");
    }

    const byte PowerplayIndex = 7;

    static List<FoundDevice> ScanPort(HidPort port)
    {
        var found = new List<FoundDevice>();
        using (var probe = new ScanProbe(port.LongPath, port.ShortPath))
        {
            if (probe.Ping(0xFF, 800) >= 2)
            {
                var device = Describe(probe, port, 0xFF, port.Id.Contains("{00001812") ? "Bluetooth" : "USB");
                if (device.Link == "USB" && device.Kind == "headset"
                    && (device.Has(0x1F20) || device.Has(0x1004) || device.Has(0x1000) || device.Has(0x1001)))
                    device.Link = "LIGHTSPEED";
                found.Add(device);
                return found;
            }
            if (port.ShortPath == null) return found;
            var link = LinkOf(port.Id);
            ConnectionNotices(probe, link);
            for (byte slot = 1; slot <= 6; slot++)
            {
                var pair = probe.Register(0xFF, 0x83, 0xB5, (byte)(0x20 + slot - 1));
                int wirelessId, kind;
                if (pair != null) { wirelessId = pair[3] << 8 | pair[4]; kind = pair[7]; }
                else
                {
                    // Bolt receivers keep pairings in 0x5N, with the wireless id's bytes swapped (Solaar's BoltReceiver).
                    pair = link == "Bolt" ? probe.Register(0xFF, 0x83, 0xB5, (byte)(0x50 + slot)) : null;
                    // The G700's receiver (C531) is a Nano receiver with one device (Solaar); whether it lists it in 0xB5 isn't known,
                    // so slot 1 is tried anyway.
                    if (pair == null && !(link == "Wireless" && slot == 1)) continue;
                    wirelessId = pair == null ? 0 : pair[3] << 8 | pair[2];
                    kind = pair == null ? 2 : pair[1] & 0x0F;
                }
                FoundDevice device;
                // A slot the receiver didn't list (the C531's slot 1) gets a short ping: an asleep or absent mouse shouldn't hold up
                // every scan.
                int protocol = probe.Ping(slot, pair == null ? 1000 : 3500);
                if (protocol >= 2) device = Describe(probe, port, slot, link);
                else if (protocol == 1) device = ProbeHidpp10(probe, port, slot, link, wirelessId);
                else
                {
                    device = new FoundDevice { Path = port.LongPath, Index = slot, Link = link, Asleep = true };
                    var seen = Settings.Get("seen." + wirelessId.ToString("X4")).Split('|');
                    device.Name = seen[0] != "" ? seen[0] : link == "LIGHTSPEED" ? "G device" : "";
                    device.Kind = seen.Length > 1 ? seen[1] : kind == 1 ? "keyboard" : kind == 2 ? "mouse" : "device";
                }
                device.WirelessId = wirelessId;
                device.Key = port.LongPath + "|" + slot;
                found.Add(device);
            }
            // The POWERPLAY's receiver (C53A) has the mat itself at index 7, which isn't among its pairings (libratbag's
            // logitech-g-powerplay.device). It names itself "Candy companion chip", a touchpad, wireless id 405F (Solaar's dump).
            // Its logo is 0x8070, at index 0x0B in Solaar's dump of one beside a G903 (firmware CC 07.00.B0010), where OpenRGB 0.5
            // sent its calls; kylejduan/OpenRGB-Fixed finds it with the root's lookup (tried on a mat). Solaar's dump of the mat alone,
            // the same firmware, stops a feature short of it, so the root is asked when the list lacks it.
            if (Regex.IsMatch(port.Id, "PID_C53A", RegexOptions.IgnoreCase) && probe.Ping(PowerplayIndex, 1000) >= 2)
            {
                var mat = Describe(probe, port, PowerplayIndex, link);
                if (!mat.Has(0x8070) && probe.Feature(PowerplayIndex, 0x8070) != 0)
                    mat.Features = mat.Features.Concat(new[] { 0x8070 }).ToArray();
                mat.Name = "POWERPLAY";
                mat.Kind = "device";
                mat.WirelessId = 0x405F;
                mat.Key = port.LongPath + "|" + PowerplayIndex;
                found.Add(mat);
            }
            if (found.Count == 0)
            {
                var firmware = probe.Register(0x00, 0x81, 0xF1, 0x01);
                var usbDevice = firmware == null ? null : ProbeHidpp10(probe, port, firmware);
                if (usbDevice != null && usbDevice.Kind != "device") found.Add(usbDevice);
            }
        }
        return found;
    }

    // Wireless HID++ 1.0 devices, named by their wireless id (Solaar's descriptors).
    public static readonly Dictionary<int, string[]> OldWireless = new Dictionary<int, string[]>
    {
        { 0x1023, new[] { "G700 Gaming Mouse", "mouse" } },
        { 0x102A, new[] { "G700s Gaming Mouse", "mouse" } },
    };

    // A HID++ 1.0 device in a receiver slot: it answered the HID++ 2.0 ping with "invalid sub-ID".
    static FoundDevice ProbeHidpp10(ScanProbe probe, HidPort port, byte slot, string link, int wirelessId)
    {
        var firmware = probe.Register(slot, 0x81, 0xF1, 0x01);
        var build = firmware == null ? null : probe.Register(slot, 0x81, 0xF1, 0x02);
        string[] known;
        if (!OldWireless.TryGetValue(wirelessId, out known)) known = new[] { link == "Wireless" ? "G700 / G700s" : "", "mouse" };
        return new FoundDevice
        {
            Path = port.LongPath, ShortPath = port.ShortPath, Index = slot, Link = link, Hidpp10 = true, Name = known[0], Kind = known[1],
            Firmware = firmware == null ? ""
                : firmware[1].ToString("X2") + "." + firmware[2].ToString("X2")
                    + (build != null ? ", build " + build[1].ToString("X2") + build[2].ToString("X2") : ""),
            Models = wirelessId == 0 ? "" : link + " " + wirelessId.ToString("X4")
        };
    }

    static FoundDevice ProbeHidpp10(ScanProbe probe, HidPort port, byte[] firmware)
    {
        var build = probe.Register(0x00, 0x81, 0xF1, 0x02);
        var name = Product(port.LongPath);
        var lower = name.ToLower();
        return new FoundDevice
        {
            Path = port.LongPath, ShortPath = port.ShortPath, Index = 0, Key = port.LongPath + "|0", Link = "USB", Hidpp10 = true,
            Name = name,
            Kind = lower.Contains("mouse") ? "mouse"
                : lower.Contains("keyboard") ? "keyboard"
                : lower.Contains("headset") ? "headset"
                : "device",
            Firmware = firmware[1].ToString("X2") + "." + firmware[2].ToString("X2")
                + (build != null ? ", build " + build[1].ToString("X2") + build[2].ToString("X2") : ""),
            Models = Regex.IsMatch(port.LongPath, @"PID_[0-9A-F]{4}", RegexOptions.IgnoreCase)
                ? "USB " + Regex.Match(port.LongPath, @"PID_([0-9A-F]{4})", RegexOptions.IgnoreCase).Groups[1].Value.ToUpper()
                : ""
        };
    }

    public static string Product(string path)
    {
        using (var handle = OpenSync(path, 0))
        {
            var text = new System.Text.StringBuilder(128);
            return !handle.IsInvalid && HidD_GetProductString(handle, text, 256) ? text.ToString().Trim() : "";
        }
    }

    static FoundDevice Describe(ScanProbe probe, HidPort port, byte index, string link)
    {
        var device = new FoundDevice { Path = port.LongPath, Index = index, Link = link, Key = port.LongPath + "|" + index };
        // A reply lost or busy drops a feature, and the screen with it (a G815 got none on 0.1.20, #47): each call is asked once
        // more, until a second ask fails too. Solaar and libratbag don't retry, but Solaar looks a missing feature up at the root.
        bool retry = true;
        byte featureSet = probe.Feature(index, 0x0001);
        if (featureSet == 0)
        {
            System.Threading.Thread.Sleep(30);
            featureSet = probe.Feature(index, 0x0001);
        }
        var list = new List<int>();
        var count = featureSet == 0 ? null : probe.Call(index, featureSet, 0);
        if (featureSet != 0 && count == null)
        {
            System.Threading.Thread.Sleep(30);
            count = probe.Call(index, featureSet, 0);
            retry = count != null;
        }
        if (count != null)
            for (int i = 1; i <= count[0]; i++)
            {
                var id = probe.Call(index, featureSet, 1, (byte)i);
                if (id == null && retry)
                {
                    System.Threading.Thread.Sleep(30);
                    id = probe.Call(index, featureSet, 1, (byte)i);
                    retry = id != null;
                }
                if (id != null) list.Add(id[0] << 8 | id[1]);
            }
        device.Features = list.ToArray();
        // The list gives each feature's index (its place, after the root at 0): a lookup each costs up to 0.15 s on a device asleep
        // between polls (a K270).
        // A late reply taken by the retry shifts the entries after it (fn 1's reply doesn't echo the entry), leaving one twice.
        bool listed = count != null && list.Count == count[0] && list.Distinct().Count() == list.Count;
        Func<int, byte> featureIndex = id => listed ? (byte)(list.IndexOf(id) + 1) : probe.Feature(index, id);
        byte nameFeature = featureIndex(0x0005);
        if (nameFeature != 0)
        {
            var nameLength = probe.Call(index, nameFeature, 0);
            var name = "";
            for (int offset = 0; nameLength != null && offset < nameLength[0]; offset += 16)
            {
                var part = probe.Call(index, nameFeature, 1, (byte)offset);
                if (part == null) break;
                name += new string(part.Take(16).TakeWhile(value => value != 0).Select(value => (char)value).ToArray());
            }
            device.Name = (nameLength == null ? name : name.Substring(0, Math.Min(name.Length, nameLength[0]))).Trim();
            var type = probe.Call(index, nameFeature, 2);
            if (type != null && type[0] < Kinds.Length) device.Kind = Kinds[type[0]];
        }
        // The Yeti Orb names itself by its part number, 888-000535 (#36): its USB product name says what it is.
        if ((device.Name == "" || Regex.IsMatch(device.Name, @"^\d{3}-\d{6}$")) && index == 0xFF)
        {
            var product = Regex.Replace(Product(port.LongPath), @"^Logitech\s+", "", RegexOptions.IgnoreCase);
            if (product != "" || device.Name == "") device.Name = product;
        }
        byte firmwareFeature = featureIndex(0x0003);
        var entities = firmwareFeature == 0 ? null : probe.Call(index, firmwareFeature, 0);
        device.Models = FoundDevice.ModelText(entities, link == "Unifying" || link == "Bolt" ? link : "LIGHTSPEED");
        if (entities != null && entities.Length >= 5 && entities.Skip(1).Take(4).Any(value => value != 0))
            device.UnitId = Macros.Key(entities.Skip(1).Take(4).ToArray());
        // The running firmware is the main application (type 0) marked active, byte 8 bit 0: "exactly one entity will return 1"
        // (spec x0003 v4).
        byte[] info = null;
        for (int entity = 0; entities != null && entity < entities[0] && (info == null || (info[8] & 1) == 0); entity++)
        {
            var reply = probe.Call(index, firmwareFeature, 1, (byte)entity);
            if (reply != null && reply[0] == 0 && (info == null || (reply[8] & 1) != 0)) info = reply;
        }
        if (info != null)
            device.Firmware = FoundDevice.FirmwareText(info);
        Battery(probe, device, featureIndex);
        return device;
    }

    static readonly int[] BatteryFeatures = { 0x1004, 0x1000, 0x1001, 0x1F20 };

    public static FoundDevice ReadBattery(FoundDevice device)
    {
        // A PRO X 2, G522, G735 or G321 that's off reads -1 while its dongle answers: a rescan wouldn't find more, and it's read again on the
        // next turn.
        if (device.IsBridgedHeadset || device.IsG735 || device.IsG321)
        {
            var reading = new FoundDevice { Name = device.Name, Path = device.Path };
            return (device.IsG321 ? G321.ReadBattery(reading) : device.IsG735 ? G735Battery(reading) : ProX2Battery(reading)) ? reading : null;
        }
        if (device.IsA50X)
        {
            var reading = new FoundDevice { Name = device.Name, Path = device.Path };
            CenturionBattery(reading);
            return reading.Battery >= 0 ? reading : null;
        }
        if (device.BatteryFeature == 0) return null;
        var copy = new FoundDevice
        {
            Name = device.Name, Path = device.Path, Index = device.Index, BatteryFeature = device.BatteryFeature, BatteryId = device.BatteryId
        };
        byte[] reply;
        try
        {
            using (var probe = new ScanProbe(device.Path, device.ShortPath))
                reply = probe.Call(device.Index, device.BatteryFeature, device.BatteryId == 0x1004 ? 1 : 0);
        }
        catch (Exception) { return null; }
        // A headset that's off: a rescan wouldn't find more, and it's read again on the next turn.
        if (reply == null) return device.BatteryId == 0x1F20 ? copy : null;
        Decode(copy, reply);
        if (copy.BatteryFromVoltage) Remember(copy, DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute);
        return copy;
    }

    // The A50 X's 0x0104 fn 0: `<percent> <percent>`, and a third byte set while the headset is on the base station, which charges
    // it (AstroBar, dockcue; docs/research/a50x.md).
    static void CenturionBattery(FoundDevice device)
    {
        if (device.IsBridgedHeadset) { ProX2Battery(device); return; }
        if (device.IsG735) { G735Battery(device); return; }
        try
        {
            using (var baseStation = new A50XBaseStation(device.Path, true))
            {
                var reply = baseStation.CallUnlogged(baseStation.FeatureIndex(A50XProtocol.Battery), 0);
                if (reply == null || reply[0] > 100) return;
                device.Battery = reply[0];
                device.Charging = (reply[2] & 1) != 0;
            }
        }
        catch (Exception) { }
    }

    // The PRO X 2 LIGHTSPEED's and the G522's 0x0104 fn 0, through the dongle's bridge: percent, a byte (the PRO X 2's percent
    // again, not the G522's), then the state, 1 and 2 charging (Solaar, HeadsetControl). The bridge is asked
    // first, so a headset that's off doesn't hold up the scan. Returns whether the dongle answered, the headset on or not.
    static bool ProX2Battery(FoundDevice device)
    {
        try
        {
            using (var dongle = new ProX2Dongle(device.Path, true))
            {
                if (!dongle.HeadsetConnected()) return true;
                var reply = dongle.CallUnlogged(dongle.FeatureIndex(ProX2Protocol.Battery), 0);
                if (reply[0] > 100) return true;
                device.Battery = reply[0];
                device.Charging = reply[2] == 1 || reply[2] == 2;
                return true;
            }
        }
        catch (Exception) { return false; }
    }

    // Returns whether the dongle could be opened: with the headset off, it answers nothing or an error.
    static bool G735Battery(FoundDevice device)
    {
        try
        {
            using (var dongle = new G735Dongle(device.Path, true))
            {
                try { G735Protocol.ReadBattery(dongle, device); }
                catch (TimeoutException) { }
                catch (HidppError) { }
                catch (NotSupportedException) { }
                return true;
            }
        }
        catch (Exception) { return false; }
    }

    static void Battery(ScanProbe probe, FoundDevice device, Func<int, byte> featureIndexOf)
    {
        foreach (var id in BatteryFeatures)
        {
            var featureIndex = featureIndexOf(id);
            if (featureIndex == 0) continue;
            var reply = probe.Call(device.Index, featureIndex, id == 0x1004 ? 1 : 0);
            // A headset that's off may answer nothing or an error: its battery is still read and heard once it's on.
            if (reply == null && id != 0x1F20) continue;
            device.BatteryFeature = featureIndex;
            device.BatteryId = id;
            if (reply == null) return;
            Decode(device, reply);
            var capability = id == 0x1000 ? probe.Call(device.Index, featureIndex, 1) : null;
            if (capability != null) device.BatteryLevels = capability[0];
            return;
        }
    }

    // 0x1004 fn 1: the percentage, the level (8 full, 4 good, 2 low, 1 critical), then the charging state (1 and 2 charging). A PRO X
    // TKL on its battery answered 0 percent with a level (keyboard-protocol, #73): then it's fromLevel, Solaar's rough percentages.
    public static int UnifiedBattery(byte[] reply, out bool fromLevel)
    {
        int rough = reply[1] == 8 ? 90 : reply[1] == 4 ? 50 : reply[1] == 2 ? 20 : reply[1] == 1 ? 5 : 0;
        fromLevel = reply[0] == 0 && reply[2] != 1 && reply[2] != 2 && rough > 0;
        return fromLevel ? rough : reply[0];
    }

    public static void Decode(FoundDevice device, byte[] reply)
    {
        if (device.BatteryId == 0x1004)
        {
            device.Charging = reply[2] == 1 || reply[2] == 2;
            bool fromLevel;
            device.Battery = UnifiedBattery(reply, out fromLevel);
            device.BatteryLevels = fromLevel ? 4 : 0;
            return;
        }
        if (device.BatteryId == 0x1000)
        {
            // Status 0 is on the battery, 3 full. A level of 0 in another state means not known (the Linux driver, OpenLogi).
            device.Battery = reply[2] == 3 ? 100 : reply[0] == 0 && reply[2] != 0 ? -1 : reply[0];
            device.Charging = reply[2] == 1 || reply[2] == 2 || reply[2] == 4;
            return;
        }
        device.Millivolts = reply[0] << 8 | reply[1];
        device.BatteryFromVoltage = true;
        if (device.BatteryId == 0x1F20)
        {
            device.ExternalPower = (reply[2] & 0x06) != 0;
            device.Charging = HeadsetCharging(reply);
            device.Battery = HeadsetLevel(reply, device.Path);
            return;
        }
        // 0x1001 on external power (bit 7), bits 0 to 2: 0 charging, 1 full, 2 not charging (the Linux driver, OpenMouse).
        int chargeState = reply[2] & 0x07;
        device.ExternalPower = (reply[2] & 0x80) != 0;
        device.Charging = device.ExternalPower && chargeState == 0;
        device.Battery = !device.ExternalPower ? FoundDevice.FromVolts(device.Millivolts)
            : chargeState == 1 ? 100
            : FoundDevice.FromChargingVolts(device.Millivolts);
    }

    // 0x1F20 fn 0 and its event: millivolts, then bit 0 the headset is on, bit 1 charging, bit 2 full (docs/research/dvize.md).
    public static bool HeadsetCharging(byte[] reply) { return (reply[2] & 0x07) == 0x03; }

    // -1 for a headset that's off.
    public static int HeadsetLevel(byte[] reply, string path)
    {
        int millivolts = reply[0] << 8 | reply[1];
        return (reply[2] & 0x01) == 0 ? -1
            : (reply[2] & 0x04) != 0 ? 100
            : HeadsetCharging(reply) ? FoundDevice.FromChargingVolts(millivolts) : FoundDevice.FromHeadsetVolts(millivolts, path);
    }
}

// Windows' HIDP_CAPS read as 16-bit values, and its HIDP_BUTTON_CAPS and HIDP_VALUE_CAPS records as bytes (hidpi.h).
static class HidCaps
{
    public const int Length = 32, Usage = 0, UsagePage = 1, InputLength = 2, OutputLength = 3, FeatureLength = 4;

    // For each report type (input, output, feature: 0, 1, 2), its count of button caps, then of value caps, 3 values apart.
    public const int ButtonCaps = 23, ValueCaps = 24, PerType = 3, FeatureType = 2;

    public const int RecordLength = 72, UsagePageAt = 0, ReportIdAt = 2, IsRangeAt = 12, HasNullAt = 16, BitSizeAt = 18,
        ReportCountAt = 20, LogicalMinAt = 40, LogicalMaxAt = 44, UsageAt = 56, UsageMaxAt = 58;
}

class DeviceWatcher : IDisposable
{
    readonly List<FileStream> streams = new List<FileStream>();
    volatile bool done;
    // A listener couldn't start, or stopped on an error, as when its device was unplugged: MainWindow.Listen then makes a new watcher.
    public volatile bool Ended;

    // widePaths: the A50 X's base stations, whose events are 64-byte reports (A50XBaseStation), and the A30's dongles, whose
    // collection may have a longer one than its events (A30Dongle).
    public DeviceWatcher(IEnumerable<string> paths, IEnumerable<string> widePaths, Action<string, byte[]> heard)
    {
        foreach (var path in widePaths)
            using (var handle = Devices.OpenSync(path, 0))
                Listen(path, path, Math.Max(A50XBaseStation.ReportLength, handle.IsInvalid ? 0 : Hidpp.InputLength(handle)), heard);
        foreach (var path in paths)
        {
            Listen(path, path, 20, heard);
            string shortPath;
            if (Devices.Shorts.TryGetValue(path, out shortPath)) Listen(shortPath, path, 7, heard);
        }
    }

    void Listen(string path, string key, int size, Action<string, byte[]> heard)
    {
        var handle = Devices.Open(path);
        if (handle.IsInvalid) { Ended = true; return; }
        var stream = new FileStream(handle, FileAccess.ReadWrite, 1, true);
        streams.Add(stream);
        // Awaited: a blocking read would hold a thread pool thread for each port watched, and the pool adds new ones slowly.
        Task.Run(async () =>
        {
            var buffer = new byte[size];
            while (!done)
            {
                int read;
                try { read = await stream.ReadAsync(buffer, 0, size).ConfigureAwait(false); }
                catch (Exception ex)
                {
                    // Dispose closes the stream under the read: neither an error nor an end to report.
                    if (done) return;
                    Log.Add("G-Lite", "error", "stopped listening to a device's events: " + ex.Message);
                    Ended = true;
                    return;
                }
                try { if (read >= 7) heard(key, (byte[])buffer.Clone()); }
                catch (Exception ex) { Log.Add("G-Lite", "error", "a device event failed: " + ex.GetType().Name + ", " + ex.Message); }
            }
        });
    }

    public void Dispose() { done = true; foreach (var stream in streams) stream.Dispose(); }
}

class ScanProbe : IDisposable
{
    // 0x0D to 0x0F in turn (Hidpp takes 1 to 12), so a late reply isn't taken for the next call's.
    static int calls;
    readonly FileStream longStream, shortStream;
    readonly byte[] longBuffer = new byte[20], shortBuffer = new byte[7];
    Task<int> longRead, shortRead;

    public ScanProbe(string longPath, string shortPath)
    {
        var longHandle = Devices.Open(longPath);
        if (longHandle.IsInvalid) throw new IOException("can't open " + longPath);
        longStream = new FileStream(longHandle, FileAccess.ReadWrite, 1, true);
        if (shortPath == null) return;
        var shortHandle = Devices.Open(shortPath);
        if (!shortHandle.IsInvalid) shortStream = new FileStream(shortHandle, FileAccess.ReadWrite, 1, true);
    }

    public void Dispose() { longStream.Dispose(); if (shortStream != null) shortStream.Dispose(); }

    byte[] Next(DateTime end)
    {
        if (longRead == null) longRead = longStream.ReadAsync(longBuffer, 0, 20);
        if (shortStream != null && shortRead == null) shortRead = shortStream.ReadAsync(shortBuffer, 0, 7);
        int milliseconds = (int)(end - DateTime.UtcNow).TotalMilliseconds;
        if (milliseconds <= 0) return null;
        var reads = shortStream == null ? new Task[] { longRead } : new Task[] { longRead, shortRead };
        int which = Task.WaitAny(reads, milliseconds);
        if (which < 0) return null;
        Hidpp.CheckRead(reads[which]);
        if (which == 0) { longRead = null; return (byte[])longBuffer.Clone(); }
        shortRead = null;
        var message = new byte[20];
        Array.Copy(shortBuffer, message, 7);
        return message;
    }

    // 1 for a HID++ 1.0 device: it answers with error 01, invalid sub-ID (Solaar's base.ping). 0 for no answer.
    public int Ping(byte index, int timeout)
    {
        lastError = -1;
        var reply = Send(index, 0, 1, timeout, 0, 0, 0x5A);
        return reply != null ? reply[0] : lastError == 0x01 ? 1 : 0;
    }

    int lastError;

    public byte Feature(byte index, int id)
    {
        var reply = Call(index, 0, 0, (byte)(id >> 8), (byte)id);
        return reply == null ? (byte)0 : reply[0];
    }

    public byte[] Call(byte index, byte feature, int fn, params byte[] parameters) { return Send(index, feature, fn, 3000, parameters); }

    byte[] Send(byte index, byte feature, int fn, int timeout, params byte[] parameters)
    {
        var message = new byte[20];
        int softwareId = 0x0D + (System.Threading.Interlocked.Increment(ref calls) & 0x7FFFFFFF) % 3;
        message[0] = 0x11; message[1] = index; message[2] = feature; message[3] = (byte)(fn << 4 | softwareId);
        Array.Copy(parameters, 0, message, 4, Math.Min(parameters.Length, 16));
        longStream.Write(message, 0, 20);
        var end = DateTime.UtcNow.AddMilliseconds(timeout);
        while (true)
        {
            var reply = Next(end);
            if (reply == null) return null;
            if (reply[1] != index) continue;
            if (reply[2] == 0x8F && reply[3] == feature) { lastError = reply[5]; return null; }
            if (reply[2] == 0xFF && reply[3] == feature && reply[4] == message[3]) return null;
            if (reply[2] == feature && reply[3] == message[3]) return reply.Skip(4).ToArray();
        }
    }

    public byte[] Register(byte index, byte subId, byte register, params byte[] parameters)
    {
        if (shortStream == null) return null;
        var message = new byte[] { 0x10, index, subId, register, 0, 0, 0 };
        Array.Copy(parameters, 0, message, 4, Math.Min(3, parameters.Length));
        shortStream.Write(message, 0, 7);
        var end = DateTime.UtcNow.AddMilliseconds(1000);
        while (true)
        {
            var reply = Next(end);
            if (reply == null) return null;
            if (reply[1] != index) continue;
            if (reply[2] == 0x8F && reply[3] == subId) return null;
            if (reply[2] == subId && reply[3] == register) return reply.Skip(4).ToArray();
        }
    }
}
