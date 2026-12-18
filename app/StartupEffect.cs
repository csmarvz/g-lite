using System;
using System.Collections.Generic;
using System.Linq;

// What a device's lights do at power-on and off, kept in the device apart from its onboard profiles, so it holds at every boot
// without G-Lite or G HUB running: the startup effect (G HUB's "Device startup effect"), the shutdown effect and the demo at startup
// ("plays on start-up, stops as soon as an effect is set"; Logitech marks it unused). From Logitech's 0x8070 and 0x8071 descriptions (logirgb's research, MIT): fn 0's
// nvCapabilities bits say which a device has (0x8070 bytes 1-2, 0x8071 bytes 3-4 of `FF FF 00`); a setting's state is 1 on, 2 off,
// 0 unchanged (on). 0x8070 reads one with fn 4 `<setting BE16>` and sets it with fn 5 `<setting> <state>` (the startup effect tried on
// a G413, docs/G413.md). 0x8071 reads it with fn 3 `00 <setting>` and sets it with fn 3 `01 <setting> <state>`, then the six parameter
// bytes (the startup effect's two colours), sent back as read (Solaar writes the same; a G502 X PLUS and a G515 honour it; a G705
// its shutdown effect). See docs/startup-effect.md.
static class StartupEffect
{
    public const int Effect = 0x0001, Demo = 0x0004, RampDown = 0x0020, Shutdown = 0x0040;
    static readonly int[] Offered = { Effect, Demo };
    // The shutdown effect (G HUB's "Device shutdown effect") is a 0x8071 setting only. A G705 advertises it and answers error 01 to
    // its read (docs/reports/g705-409d-20261207-1222.txt), so it's set without one, as the G203 LIGHTSYNC's startup effect. Ramp
    // down to off too: every report that advertises it (the G515 TKL, G515 RAPID TKL, G915 X, G502 X PLUS and G705) reads it on,
    // with `1E` as its first parameter (unit unknown), which a set sends back.
    static readonly int[] OfferedRgb = { Effect, Demo, Shutdown, RampDown };

    public static string Name(int setting)
    {
        return setting == Effect ? "Startup effect" : setting == Shutdown ? "Shutdown effect" : setting == RampDown ? "Ramp down to off"
            : "Demo at startup";
    }

    // The settings the device advertises, each on or off, or null when it advertises one but refuses to read it (the G203 LIGHTSYNC
    // answers error 01 for the startup effect, docs/reports/g203lightsync-c092.txt); empty when it has none.
    public static Dictionary<int, bool?> Read(Hidpp hidpp, FoundDevice found)
    {
        var read = new Dictionary<int, bool?>();
        byte feature;
        int advertised;
        bool rgb = Rgb(hidpp, found, out feature, out advertised);
        if (!rgb && !Led(hidpp, found, out feature, out advertised)) return read;
        foreach (int setting in (rgb ? OfferedRgb : Offered).Where(setting => (advertised & setting) != 0))
            try
            {
                read[setting] = rgb ? hidpp.Call(feature, 3, 0x00, (byte)(setting >> 8), (byte)setting)[3] != 2
                    : hidpp.Call(feature, 4, (byte)(setting >> 8), (byte)setting)[2] != 2;
            }
            catch (HidppError) { read[setting] = null; }
        return read;
    }

    // What a page shows for a setting: as read, else as G-Lite last set it, else on (state 0, unchanged, is on).
    public static bool Shown(Dictionary<int, bool?> read, int setting, FoundDevice found)
    {
        bool? state;
        if (read != null && read.TryGetValue(setting, out state) && state != null) return state.Value;
        return Settings.Get(LastSetKey(setting, found)) != "0";
    }

    // Kept after every set, so a device that reads a setting only some of the time shows the last one.
    public static void Remember(int setting, FoundDevice found, bool on) { Settings.Set(LastSetKey(setting, found), on ? "1" : "0"); }

    static string LastSetKey(int setting, FoundDevice found) { return "poweron." + setting.ToString("X4") + "." + found.SettingsKey; }

    // readable: Read gave the setting's state. One it couldn't read goes with six zero parameters, as g203-led sets the G203
    // LIGHTSYNC's; one it could keeps its parameters, and a failed read fails the set rather than write black colours.
    public static void Set(Hidpp hidpp, FoundDevice found, int setting, bool on, bool readable = true)
    {
        byte feature, state = (byte)(on ? 1 : 2), high = (byte)(setting >> 8), low = (byte)setting;
        int advertised;
        if (Rgb(hidpp, found, out feature, out advertised) && (advertised & setting) != 0)
        {
            var parameters = readable ? hidpp.Call(feature, 3, 0x00, high, low).Skip(4).Take(6).ToArray() : new byte[6];
            hidpp.Call(feature, 3, new byte[] { 0x01, high, low, state }.Concat(parameters).ToArray());
        }
        else if (Led(hidpp, found, out feature, out advertised) && (advertised & setting) != 0) hidpp.Call(feature, 5, high, low, state);
        else throw new NotSupportedException("The device doesn't have this setting");
    }

    // For a backup: each setting the device reads, by BackupKey, as its state and, on 0x8071, the six parameters after it.
    public static Dictionary<string, byte[]> Backup(Hidpp hidpp, FoundDevice found)
    {
        var saved = new Dictionary<string, byte[]>();
        byte feature;
        int advertised;
        bool rgb = Rgb(hidpp, found, out feature, out advertised);
        if (!rgb && !Led(hidpp, found, out feature, out advertised)) return saved;
        foreach (int setting in (rgb ? OfferedRgb : Offered).Where(setting => (advertised & setting) != 0))
            try
            {
                saved[BackupKey(setting)] = rgb ? hidpp.Call(feature, 3, 0x00, (byte)(setting >> 8), (byte)setting).Skip(3).Take(7).ToArray()
                    : hidpp.Call(feature, 4, (byte)(setting >> 8), (byte)setting).Skip(2).Take(1).ToArray();
            }
            catch (HidppError) { }
        return saved;
    }

    // A backup's key: four characters, as its files'.
    static string BackupKey(int setting) { return "N" + setting.ToString("X3"); }

    // Sets each setting a backup holds as it was; returns them, on or off, for the caller to Remember.
    public static Dictionary<int, bool> PutBack(Hidpp hidpp, FoundDevice found, Dictionary<string, byte[]> data)
    {
        var put = new Dictionary<int, bool>();
        byte feature;
        int advertised;
        bool rgb = Rgb(hidpp, found, out feature, out advertised);
        if (!rgb && !Led(hidpp, found, out feature, out advertised)) return put;
        foreach (int setting in (rgb ? OfferedRgb : Offered).Where(setting => (advertised & setting) != 0))
        {
            byte[] saved;
            if (!data.TryGetValue(BackupKey(setting), out saved) || saved == null || saved.Length != (rgb ? 7 : 1)) continue;
            byte high = (byte)(setting >> 8), low = (byte)setting;
            if (rgb) hidpp.Call(feature, 3, new byte[] { 0x01, high, low }.Concat(saved).ToArray());
            else hidpp.Call(feature, 5, high, low, saved[0]);
            put[setting] = saved[0] != 2;
        }
        return put;
    }

    // 0x8071 when it advertises the startup effect or the demo, else 0x8070, which may hold them (the shutdown effect alone doesn't
    // make 0x8071 the one).
    static bool Rgb(Hidpp hidpp, FoundDevice found, out byte feature, out int advertised)
    {
        feature = 0;
        advertised = 0;
        if (!found.Has(0x8071)) return false;
        feature = hidpp.FeatureIndex(0x8071);
        // A 0x8071 that refuses the device's info leaves 0x8070 to try.
        byte[] reply;
        try { reply = hidpp.Call(feature, 0, 0xFF, 0xFF, 0x00); }
        catch (HidppError) { return false; }
        int capabilities = reply[3] << 8 | reply[4];
        advertised = capabilities;
        return Offered.Any(setting => (capabilities & setting) != 0);
    }

    // Not a 0x8070 the device flags hidden and internal, like the PRO X SUPERLIGHT's status light.
    static bool Led(Hidpp hidpp, FoundDevice found, out byte feature, out int advertised)
    {
        feature = 0;
        advertised = 0;
        if (!found.Has(0x8070)) return false;
        feature = hidpp.FeatureIndex(0x8070);
        if (hidpp.Hidden(0x8070)) return false;
        var reply = hidpp.Call(feature, 0);
        int capabilities = reply[1] << 8 | reply[2];
        advertised = capabilities;
        return Offered.Any(setting => (capabilities & setting) != 0);
    }
}
