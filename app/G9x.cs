using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// The mice that share the G9x's profile page and registers. From cvuchener's hidpp (GPL-3.0, facts only): the G500 has the G9x's sensor
// (0x63 in units of 400/17 DPI, 200–5700), the G500s another (units of 50 DPI, 200–8200), and neither has the G9x's colour light (0x57).
class G9xModel
{
    // The G9x's buttons as LGS makes a profile (docs/reports/g9x-c066.txt, page 2): mouse buttons 1 to 5, the tilt as scroll left and
    // right, DPI up and down; what Unbind gives back, these mice having no factory profile to read.
    public static readonly G9xModel G9x = new G9xModel(17, 400, 5700, true, true)
    {
        DefaultButtons = "810100810200810400810800811000" + "8F0000" + "830100830200830400830800" + "8F00008F00008F0000"
    },
        G500 = new G9xModel(17, 400, 5700, false, true),
        G500s = new G9xModel(1, 50, 8200, false, true);

    // The G700 and G700s have the G500's and G500s's sensors, but another profile layout (g500 doc/profile/g700s.md, libratbag's
    // _hidpp10_profile_700, PeriHub's notes): five 4-byte modes from 0 (an X byte, a Y byte, two LED bytes), the default mode at 20,
    // the interval at 24, thirteen buttons from 35; the default mode read as on the G500 (libratbag takes both as stored, and the
    // G9x's and G9's are 0-based on real ones). On their cable they're saved with the G9x's sequence, which an LGS capture of a
    // G700s save shows byte for byte at index 00 (docs/research/more-references.md). Through their receiver, live DPI and rate only.
    public static readonly G9xModel G700 = G700Layout(new G9xModel(17, 400, 5700, false, true)),
        G700s = G700Layout(new G9xModel(1, 50, 8200, false, true)),
        G700Wireless = new G9xModel(17, 400, 5700, false, false), G700sWireless = new G9xModel(1, 50, 8200, false, false);

    static G9xModel G700Layout(G9xModel model)
    {
        model.ByteAxes = true; model.StagesAt = 0; model.StageLength = 4; model.DefaultStageAt = 20; model.ReportIntervalAt = 24;
        model.ButtonsAt = 35;
        return model;
    }

    // The G9 (docs/G9x.md, "A real G9"): one-byte DPI codes, 0x80 + dpi / 200 (index 0 is off, so 200 is 0x81; a real one's LGS
    // profiles read 0x82, 0x84, 0x88: 400, 800, 1600; libratbag's 0x80 for 200 comes from its 2017 "G9: remove DPI 0", which dropped
    // the list's 0 and so shifted every code), in short 0x63 and in 3-byte modes. Its 56-byte profile (g500 doc/profile/g9.md,
    // libratbag): the default mode at 19 (0-based, as hidpp reads it and the real one's pages hold), the interval at 22, ten buttons
    // from 23. Its colour is the G9x's register 0x57, as g9led (GPL-3.0, facts only) sets it.
    public static readonly G9xModel G9 = new G9xModel(1, 200, 3200, true, true)
    {
        OneByte = true, StageLength = 3, DefaultStageAt = 19, ReportIntervalAt = 22, ButtonsAt = 23, ButtonCount = 10,
        // As LGS makes a profile (docs/reports/g9-c048-20261215-0741.txt, page 2): the tilt as mouse buttons 7 and 8.
        DefaultButtons = "810100810200810400810800811000" + "8F0000" + "814000818000830400830800"
    };

    readonly int rawPerStep, dpiPerStep;
    public readonly int Max;
    public readonly bool Light, Pages;
    public bool OneByte { get; private set; }
    // A mode's X and Y as one byte each (the G700 and G700s), not two big-endian bytes each (the G9x).
    public bool ByteAxes { get; private set; }
    public int StagesAt { get; private set; }
    public int StageLength { get; private set; }
    public int DefaultStageAt { get; private set; }
    public int ReportIntervalAt { get; private set; }
    public int ButtonsAt { get; private set; }
    public int ButtonCount { get; private set; }
    // The buttons' entries as LGS makes a profile, in hex; null when not known.
    public string DefaultButtons { get; private set; }

    G9xModel(int rawPerStep, int dpiPerStep, int max, bool light, bool pages)
    {
        this.rawPerStep = rawPerStep; this.dpiPerStep = dpiPerStep; Max = max; Light = light; Pages = pages;
        StagesAt = G9xRegisters.StagesAt; StageLength = G9xRegisters.StageLength; DefaultStageAt = G9xRegisters.DefaultStageAt;
        ReportIntervalAt = G9xRegisters.ReportIntervalAt; ButtonsAt = G9xRegisters.ButtonsAt; ButtonCount = G9xRegisters.ButtonCount;
    }

    public int Dpi(int raw)
    {
        if (OneByte) return (raw & 0x80) != 0 && (raw & 0x7F) * dpiPerStep <= Max ? (raw & 0x7F) * dpiPerStep : 0;
        return (int)Math.Round(raw * (double)dpiPerStep / rawPerStep / 50) * 50;
    }

    public int DpiToRaw(int dpi)
    {
        if (OneByte) return 0x80 | (int)Math.Round(Math.Max(200, Math.Min(Max, dpi)) / (double)dpiPerStep);
        return (int)Math.Round(Math.Max(200, Math.Min(Max, dpi)) * (double)rawPerStep / dpiPerStep);
    }

    public int[] Dpis()
    {
        int step = OneByte ? dpiPerStep : 50;
        return Enumerable.Range(0, (Max - 200) / step + 1).Select(index => 200 + step * index).ToArray();
    }
}

class G9xMouse : IMouse
{
    readonly G9xModel model;

    public G9xMouse(G9xModel model) { this.model = model; }

    public bool Pages { get { return model.Pages; } }

    // No factory profile: the bindings LGS makes a profile with (G9xModel.DefaultButtons); null when not known.
    public byte[][] FactoryButtons(Hidpp hidpp, MouseProtocol.State state, int count, int sector) { return DefaultButtons; }

    public byte[][] DefaultButtons
    {
        get
        {
            if (model.DefaultButtons == null) return null;
            var page = Enumerable.Range(0, model.DefaultButtons.Length / 2)
                .Select(i => Convert.ToByte(model.DefaultButtons.Substring(i * 2, 2), 16)).ToArray();
            return Enumerable.Range(0, page.Length / G9xRegisters.ButtonLength)
                .Select(i => G9xRegisters.Binding(page, G9xRegisters.ButtonLength * i)).ToArray();
        }
    }

    public List<int> FreeMacroSpace(Hidpp hidpp, MouseProtocol.State state, byte[] now) { return G9xMacros.FreePages(hidpp, state, now, model); }

    public void PlaceMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        G9xMacros.Place(hidpp, state, now, buttons, model, backup);
    }

    byte[][] ButtonsOf(byte[] page)
    {
        return Enumerable.Range(0, model.ButtonCount)
            .Select(i => G9xRegisters.Binding(page, model.ButtonsAt + G9xRegisters.ButtonLength * i)).ToArray();
    }

    public Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, MouseProtocol.State state, byte[] profile)
    {
        return state.SavesMacros ? G9xMacros.Backup(hidpp, ButtonsOf(profile)) : new Dictionary<string, byte[]>();
    }

    // Another profile's page is read to show where macros are bound; writing it isn't done (G9xRegisters.StorePage's checks are for
    // the running profile's save).
    public byte[][] ProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, out Dictionary<string, byte[]> macros)
    {
        macros = null;
        if (!state.SavesMacros) return null;
        var page = G9xRegisters.ReadPage(hidpp, sector);
        if (!G9xRegisters.Valid(page)) return null;
        var buttons = ButtonsOf(page);
        macros = G9xMacros.Read(hidpp, buttons);
        return buttons;
    }
    public void SaveProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, byte[][] before, byte[][] after,
        Action<Dictionary<string, byte[]>> backup)
    {
        throw new RefusedException("This mouse's other profiles can't be written");
    }

    public byte[] WithMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] profile, Func<int, byte[]> backupSector,
        Action<Dictionary<string, byte[]>> backup)
    {
        if (!state.SavesMacros) return profile;
        var pages = new Dictionary<int, byte[]>();
        var buttons = Macros.Revive(ButtonsOf(profile), backupSector, number =>
        {
            byte[] page;
            if (!pages.TryGetValue(number, out page)) pages[number] = page = G9xRegisters.ReadPage(hidpp, number);
            return page;
        }, G9xMacros.BodyAt);
        var placed = Enumerable.Range(0, buttons.Length).Where(i => Macros.IsNew(buttons[i])).ToList();
        if (placed.Count == 0) return profile;
        G9xMacros.Place(hidpp, state, now, buttons, model, backup);
        var built = (byte[])profile.Clone();
        // Only those: the others keep their bytes, which Binding doesn't always turn back (an 8F entry's).
        foreach (int i in placed) G9xRegisters.ButtonEntry(buttons[i]).CopyTo(built, model.ButtonsAt + G9xRegisters.ButtonLength * i);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    public EffectInfo[] Effects { get { return G9xRegisters.Effects; } }
    public ButtonAction[] Actions
    {
        get { return Bindings.MouseActions.Where(action => G9xRegisters.ButtonEntry(action.Bytes) != null).ToArray(); }
    }
    public bool HasFactory { get { return false; } }
    public MouseProtocol.State Read(Hidpp hidpp) { return G9xRegisters.Read(hidpp, model); }

    public void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent)
    {
        if (sent == null || want.Dpi != sent.Dpi) G9xRegisters.SetDpi(hidpp, want.Dpi, model);
    }

    // The DPI and the running profile's place in the directory (-1 when not by index, or without pages), as the mouse's buttons left them.
    public void ReadRunning(Hidpp hidpp, out int dpi, out int profile)
    {
        dpi = G9xRegisters.ReadDpi(hidpp, model);
        profile = -1;
        if (!model.Pages) return;
        var current = hidpp.Register(0x81, 0x0F);
        if (current[0] == 0x00) profile = current[1];
    }

    public void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight light)
    {
        if (!model.Light) throw new RefusedException("This mouse has no colour light");
        G9xRegisters.SetLight(hidpp, light);
    }

    public void ReleaseLight(Hidpp hidpp) { }
    public void SetRate(Hidpp hidpp, int hz) { G9xRegisters.SetRate(hidpp, hz); }
    public void SetInvert(Hidpp hidpp, bool on) { throw new RefusedException("This mouse can't invert its wheel"); }
    public byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state) { return G9xRegisters.ReadPage(hidpp, state.Sector); }
    public void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want)
    {
        throw new RefusedException("Saving isn't supported on this mouse");
    }
    public void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want)
    {
        G9xRegisters.CheckRunning(hidpp, state);
        G9xRegisters.Store(hidpp, state, G9xRegisters.Build(now, want, model), now);
    }

    public void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data)
    {
        if (data == null) throw new RefusedException("G-Lite can't restore the factory profile on this mouse");
        G9xRegisters.Store(hidpp, state, data, now);
    }

    public string Describe(byte[] profile) { return G9xRegisters.Describe(profile, model); }
    public int DefaultStage(byte[] profile) { return profile[model.DefaultStageAt]; }
}

// The G5: short register 0x63 holds 0x80 + an index into its DPI list, 0x64 the report interval in ms. From cvuchener's g500 docs
// (commands/63-resolution.md, 64-usbrate.md) and hidpp's sensors (GPL-3.0, facts only). Live only: it has no profile memory.
class G5Mouse : IMouse
{
    public static G5Mouse G5() { return new G5Mouse(); }

    readonly int[] dpis = { 400, 800, 1600, 2000 };

    public int Dpi(int raw)
    {
        int index = raw & 0x7F;
        return (raw & 0x80) != 0 && index < dpis.Length ? dpis[index] : 0;
    }

    public int DpiToRaw(int dpi)
    {
        int index = Array.IndexOf(dpis, dpi);
        if (index < 0) throw new RefusedException("This mouse has no " + dpi + " DPI setting");
        return 0x80 | index;
    }

    public EffectInfo[] Effects { get { return G9xRegisters.Effects; } }
    public ButtonAction[] Actions { get { return Bindings.MouseActions; } }
    public bool HasFactory { get { return false; } }

    public MouseProtocol.State Read(Hidpp hidpp)
    {
        var state = new MouseProtocol.State { ProfileOk = true, Effects = G9xRegisters.Effects, Rates = G9xRegisters.Rates, Dpis = dpis };
        state.Dpi = Dpi(hidpp.Register(0x81, 0x63)[0]);
        int interval = hidpp.Register(0x81, 0x64)[0];
        state.Rate = interval > 0 ? 1000 / interval : 0;
        return state;
    }

    public void SendDpi(Hidpp hidpp, MouseProtocol.State state, MouseSettings want, MouseSettings sent)
    {
        if (sent == null || want.Dpi != sent.Dpi) hidpp.Register(0x80, 0x63, (byte)DpiToRaw(want.Dpi));
    }

    public void SetLight(Hidpp hidpp, MouseProtocol.State state, MouseLight newLight)
    {
        throw new RefusedException("This mouse has no colour light");
    }
    public void ReleaseLight(Hidpp hidpp) { }
    public void SetRate(Hidpp hidpp, int hz) { G9xRegisters.SetRate(hidpp, hz); }
    public void SetInvert(Hidpp hidpp, bool on) { throw new RefusedException("This mouse can't invert its wheel"); }
    public byte[] ReadProfile(Hidpp hidpp, MouseProtocol.State state) { return null; }
    public void Setup(Hidpp hidpp, MouseProtocol.State state, MouseSettings want)
    {
        throw new RefusedException("Saving isn't supported on this mouse");
    }
    public void Save(Hidpp hidpp, MouseProtocol.State state, byte[] now, MouseSettings want)
    {
        throw new RefusedException("Saving isn't supported on this mouse");
    }
    public void Restore(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] data)
    {
        throw new RefusedException("Saving isn't supported on this mouse");
    }
    public string Describe(byte[] profile) { return ""; }
    public int DefaultStage(byte[] profile) { return 0; }
    // No onboard macros on this mouse.
    public byte[][] FactoryButtons(Hidpp hidpp, MouseProtocol.State state, int count, int sector) { return null; }
    public List<int> FreeMacroSpace(Hidpp hidpp, MouseProtocol.State state, byte[] now) { return new List<int>(); }
    public void PlaceMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        if (buttons.Any(Macros.IsNew)) throw new RefusedException("This mouse can't save macros");
    }
    public Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, MouseProtocol.State state, byte[] profile) { return new Dictionary<string, byte[]>(); }
    public byte[][] ProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, out Dictionary<string, byte[]> macros)
    {
        macros = null;
        return null;
    }
    public void SaveProfileButtons(Hidpp hidpp, MouseProtocol.State state, int sector, byte[][] before, byte[][] after,
        Action<Dictionary<string, byte[]>> backup)
    {
        throw new RefusedException("This mouse's other profiles can't be written");
    }
    public byte[] WithMacros(Hidpp hidpp, MouseProtocol.State state, byte[] now, byte[] profile, Func<int, byte[]> backupSector,
        Action<Dictionary<string, byte[]>> backup)
    {
        return profile;
    }
}

static class G9xRegisters
{
    public static readonly EffectInfo[] Effects = MouseProtocol.Effects.Where(effect => effect.Id <= 0x01).ToArray();
    public static readonly int[] Rates = { 125, 200, 250, 333, 500, 1000 };

    // A profile page (docs/G9x.md): the LED colour, five 6-byte stages (X and Y, big-endian, then the LED nibbles), the default stage,
    // the report interval in ms. The CRC is in the last two bytes.
    public const int PageSize = 512, ColorAt = 0x00, StagesAt = 0x04, StageCount = 5, StageLength = 6, DefaultStageAt = 0x23,
        ReportIntervalAt = 0x26, ButtonsAt = 0x27, ButtonCount = 13, ButtonLength = 3;

    public static bool Valid(byte[] page) { return page.Length == PageSize && MouseProtocol.Valid(page); }

    public static byte[] ReadPage(Hidpp device, int pageNumber)
    {
        var page = new byte[PageSize];
        for (int offset = 0; offset < PageSize; offset += 16)
            Array.Copy(device.Register(0x83, 0xA2, (byte)pageNumber, (byte)(offset / 2)), 0, page, offset, 16);
        return page;
    }

    // The directory's entries are 3 bytes (page, offset in words, LEDs), ended by one 0xFF; past it page 1 holds macros and names.
    public static int Entry(byte[] directory, int index)
    {
        for (int entry = 0; entry * 3 + 2 < directory.Length - 2 && directory[entry * 3] != 0xFF; entry++)
            if (entry == index) return directory[entry * 3];
        return 0xFF;
    }

    public static int[] DirectoryPages(byte[] directory)
    {
        var pages = new List<int>();
        for (int page = Entry(directory, 0); page != 0xFF; page = Entry(directory, pages.Count)) pages.Add(page);
        return pages.ToArray();
    }

    public static int[] StagesOf(byte[] page, G9xModel model)
    {
        return Enumerable.Range(0, StageCount)
            .Select(stage => model.StagesAt + model.StageLength * stage)
            .Select(at => model.OneByte || model.ByteAxes ? page[at] : page[at] << 8 | page[at + 1])
            .TakeWhile(raw => raw != 0 && raw != (model.OneByte || model.ByteAxes ? 0xFF : 0xFFFF))
            .Select(model.Dpi)
            .ToArray();
    }

    public static MouseLight Light(byte[] color)
    {
        int brightest = Math.Max(color[0], Math.Max(color[1], color[2]));
        if (brightest == 0) return new MouseLight { Effect = 0x00 };
        return new MouseLight
        {
            Effect = 0x01,
            Color = (color[0] * 255 / brightest) << 16 | (color[1] * 255 / brightest) << 8 | color[2] * 255 / brightest,
            Bright = Math.Max(1, (brightest * 100 + 127) / 255)
        };
    }

    public static MouseProtocol.State Read(Hidpp device, G9xModel model)
    {
        var state = new MouseProtocol.State
        {
            ProfileOk = true, Flash = model.Pages, Effects = Effects, Rates = Rates, Dpis = model.Dpis()
        };
        state.Dpi = ReadDpi(device, model);
        int interval = device.Register(0x81, 0x64)[0];
        state.Rate = interval > 0 ? 1000 / interval : 0;
        if (model.Light)
        {
            state.Light = Light(device.Register(0x81, 0x57));
            state.Zones[0] = new Dictionary<int, int> { { 0x00, 0 }, { 0x01, 1 } };
        }
        if (model.Pages) try
        {
            var current = device.Register(0x81, 0x0F);
            var directory = current[0] == 0x00 && current[1] < 16 ? ReadPage(device, 1) : null;
            int pageNumber = directory != null && Valid(directory) ? Entry(directory, current[1]) : 0xFF;
            // A profile that doesn't start its page (a word offset in its entry) would be read and written at the wrong place.
            if (pageNumber != 0xFF && directory[current[1] * 3 + 1] != 0) pageNumber = 0xFF;
            var profile = pageNumber >= 2 && pageNumber < 32 ? ReadPage(device, pageNumber) : null;
            if (profile != null)
            {
                state.Sector = pageNumber;
                state.SectorSize = PageSize;
                state.Current = new[] { current[1] };
                state.Profile = profile;
                state.ProfileOk = Valid(profile);
                if (state.ProfileOk)
                {
                    state.Stages = StagesOf(profile, model);
                    state.ButtonCount = model.ButtonCount;
                    state.Buttons = Enumerable.Range(0, model.ButtonCount)
                        .Select(i => Binding(profile, model.ButtonsAt + ButtonLength * i)).ToArray();
                    state.Macros = G9xMacros.Read(device, state.Buttons);
                    state.PageMacros = true;
                    state.MacrosTried = model == G9xModel.G9;
                }
                // Only when every entry is a page G-Lite can read and write: Run counts by place in the directory, and a profile
                // picked that the screen can't show would leave no way back.
                var pages = DirectoryPages(directory);
                if (pages.Length > 1 && pages.All(page => page >= 2 && page <= 16)) state.Profiles = pages;
            }
        }
        catch (HidppError) { }
        state.Stage = Array.IndexOf(state.Stages, state.Dpi);
        return state;
    }

    public static int ReadDpi(Hidpp device, G9xModel model)
    {
        if (model.OneByte) return model.Dpi(device.Register(0x81, 0x63)[0]);
        var resolution = device.Register(0x83, 0x63);
        return model.Dpi(resolution[0] | resolution[1] << 8);
    }

    // 0x0F takes the profile's place in the directory, as the mouse's own profile buttons count them.
    public static void Run(Hidpp hidpp, MouseProtocol.State state, int pageNumber)
    {
        int index = Array.IndexOf(state.Profiles, pageNumber);
        if (index < 0) throw new RefusedException("That profile isn't in the mouse's profile list");
        hidpp.Register(0x80, 0x0F, 0x00, (byte)index);
    }

    // A button bound to Next profile may have moved the mouse since the screen read it; it sends no event when it does.
    public static void CheckRunning(Hidpp hidpp, MouseProtocol.State state)
    {
        var current = hidpp.Register(0x81, 0x0F);
        if (current[0] != 0x00 || current[1] != state.Current[0])
            throw new RefusedException("The mouse is on another profile now, not the one shown: nothing was saved");
    }

    // A button (docs/G9x.md) shown as the HID++ 2.0 binding that does the same, so the Bindings view names it; ButtonEntry turns it
    // back. A macro is 00 and its address, named Macro; what has no HID++ 2.0 binding (the cycling DPI down and previous profile, a
    // profile by number, a consumer usage, whose byte order the references dispute) is A6 and its bytes, kept as read.
    public static byte[] Binding(byte[] page, int at)
    {
        byte type = page[at], low = page[at + 1], high = page[at + 2];
        if (type == 0x81) return new byte[] { 0x80, 0x01, high, low };
        if (type == 0x82) return Bindings.Key(low, high);
        if (type == 0x8F) return new byte[] { 0x80, 0x00, 0x00, 0x00 };
        int special;
        if (type == 0x83 && high == 0 && Specials.TryGetValue(low, out special)) return new byte[] { 0x90, (byte)special, 0x00, 0x00 };
        if (type < 0x80) return new byte[] { 0x00, type, low, high };
        return new byte[] { 0xA6, type, low, high };
    }

    // The button's 3 bytes for a binding, or null when the mouse has nothing for it.
    public static byte[] ButtonEntry(byte[] binding)
    {
        // A new macro (Macros.IsNew, longer) not placed yet has no entry: written, it would point to page 0.
        if (binding == null || binding.Length != 4) return null;
        if (binding[0] == 0x80 && binding[1] == 0x00) return new byte[] { 0x8F, 0x00, 0x00 };
        if (binding[0] == 0x80 && binding[1] == 0x01) return new byte[] { 0x81, binding[3], binding[2] };
        if (binding[0] == 0x80 && binding[1] == 0x02) return new byte[] { 0x82, binding[2], binding[3] };
        if (binding[0] == 0x90)
            foreach (var pair in Specials) if (pair.Value == binding[1]) return new byte[] { 0x83, (byte)pair.Key, 0x00 };
        if ((binding[0] == 0x00 && binding[1] < 0x80) || (binding[0] == 0xA6 && binding[1] >= 0x80))
            return new byte[] { binding[1], binding[2], binding[3] };
        return null;
    }

    // The 0x83 specials by their HID++ 2.0 function: scroll left and right, DPI up and down, DPI cycle (the cycling DPI up), next
    // and previous profile, cycle profile (the cycling next profile).
    static readonly Dictionary<int, int> Specials = new Dictionary<int, int>
    {
        { 0x01, 0x01 }, { 0x02, 0x02 }, { 0x04, 0x03 }, { 0x08, 0x04 }, { 0x05, 0x05 }, { 0x10, 0x08 }, { 0x20, 0x09 }, { 0x11, 0x0A },
    };

    public static void SetDpi(Hidpp device, int dpi, G9xModel model)
    {
        int raw = model.DpiToRaw(dpi);
        if (model.OneByte) { device.Register(0x80, 0x63, (byte)raw); return; }
        var resolution = new byte[16];
        Array.Copy(device.Register(0x83, 0x63), resolution, 6);
        resolution[0] = resolution[2] = (byte)raw;
        resolution[1] = resolution[3] = (byte)(raw >> 8);
        device.Register(0x82, 0x63, resolution);
    }

    public static void SetRate(Hidpp device, int hz) { device.Register(0x80, 0x64, (byte)(1000 / hz)); }

    public static string Describe(byte[] page, G9xModel model)
    {
        if (!Valid(page)) return "damaged, can't be restored";
        var stages = StagesOf(page, model);
        int defaultStage = page[model.DefaultStageAt], interval = page[model.ReportIntervalAt];
        var dpi = defaultStage < stages.Length ? stages[defaultStage] + " DPI" : "DPI stages";
        return interval > 0 ? dpi + ", " + 1000 / interval + " Hz" : dpi;
    }

    public static byte[] Build(byte[] old, MouseSettings want, G9xModel model)
    {
        var page = (byte[])old.Clone();
        var stages = StagesOf(page, model);
        if (stages.Length == 0) throw new RefusedException("The profile on the mouse has no DPI stages, not touching it");
        int stage = want.Stage >= 0 && want.Stage < stages.Length ? want.Stage : Array.IndexOf(stages, want.Dpi);
        if (stage < 0) stage = Math.Min((int)page[model.DefaultStageAt], stages.Length - 1);
        // The picked stage takes Dpi, the others their edits (MouseSettings.StageDpis); one that didn't change keeps its own Y. A stage's
        // LED bytes stay.
        for (int index = 0; index < stages.Length; index++)
        {
            int stageDpi = index == stage ? want.Dpi : want.StageDpi(index, stages[index]);
            if (stageDpi == stages[index]) continue;
            int raw = model.DpiToRaw(stageDpi), stageAt = model.StagesAt + model.StageLength * index;
            if (model.OneByte) { page[stageAt] = (byte)raw; continue; }
            if (model.ByteAxes) { page[stageAt] = page[stageAt + 1] = (byte)raw; continue; }
            page[stageAt] = page[stageAt + 2] = (byte)(raw >> 8);
            page[stageAt + 1] = page[stageAt + 3] = (byte)raw;
        }
        page[model.DefaultStageAt] = (byte)stage;
        if (want.Rate > 0) page[model.ReportIntervalAt] = (byte)(1000 / want.Rate);
        if (want.Light != null && model.Light)
        {
            var color = want.Light.Effect == 0x01 ? MouseProtocol.Encode(want.Light) : new byte[3];
            Array.Copy(color, 0, page, ColorAt, 3);
        }
        if (want.Buttons != null)
            for (int i = 0; i < Math.Min(model.ButtonCount, want.Buttons.Length); i++)
            {
                int at = model.ButtonsAt + ButtonLength * i;
                if (Binding(old, at).SequenceEqual(want.Buttons[i])) continue;
                var entry = ButtonEntry(want.Buttons[i]);
                if (entry == null) throw new RefusedException("This mouse's buttons can't do " + Bindings.Describe(want.Buttons[i]));
                entry.CopyTo(page, at);
            }
        MouseProtocol.WriteChecksum(page);
        return page;
    }

    // previous: the page as it was before (backed up), written back if the write fails after the erase.
    public static void Store(Hidpp device, MouseProtocol.State state, byte[] page, byte[] previous)
    {
        StorePage(device, state, state.Sector, page, previous);
    }

    // A profile page, or a page of macros (G9xMacros.Place), written while the mouse runs its factory profile, as LGS does.
    public static void StorePage(Hidpp device, MouseProtocol.State state, int number, byte[] page, byte[] previous)
    {
        if (!state.Flash || !state.Writable || number < 2 || number > 16) throw new RefusedException("Saving isn't supported on this mouse");
        string what = number == state.Sector ? "profile" : "page of macros";
        if (page.Length != PageSize || !Valid(page)) throw new RefusedException("Refusing to write a " + what + " with a bad checksum");
        byte pageNumber = (byte)number;
        device.Register(0x80, 0x0F, 0xFF);
        bool erased = false;
        try { WritePage(device, pageNumber, page, () => erased = true); }
        catch (Exception ex)
        {
            if (!erased)
            {
                try { device.Register(0x80, 0x0F, 0x00, state.Current[0]); }
                catch (Exception) { }
                throw;
            }
            // The page may be half written, and the mouse is on its factory profile (0x0F FF): put the page back as it was, then load it.
            try
            {
                // A page that was empty (a page of new macros) is empty again after the erase.
                bool wasEmpty = previous != null && previous.Length == PageSize && previous.All(value => value == 0xFF);
                if (!wasEmpty && (previous == null || previous.Length != PageSize || !Valid(previous)))
                    throw new RefusedException("no good copy to put back");
                WritePage(device, pageNumber, previous, () => { });
                device.Register(0x80, 0x0F, 0x00, state.Current[0]);
            }
            catch (Exception)
            {
                throw new IOException("Saving failed halfway (" + ex.Message
                    + "). The mouse is on its factory profile: restore the backup from Backups, or replug it and save again.", ex);
            }
            throw new IOException("Saving failed (" + ex.Message + "), so the " + what + " as it was is back on the mouse.", ex);
        }
        device.Register(0x80, 0x0F, 0x00, state.Current[0]);
        if (!ReadPage(device, pageNumber).SequenceEqual(page))
            throw new IOException("The " + what + " on the mouse didn't read back the same after saving");
    }

    static void WritePage(Hidpp device, byte pageNumber, byte[] page, Action erasing)
    {
        for (int half = 0; half < 2; half++)
        {
            var data = new byte[PageSize / 2];
            Array.Copy(page, PageSize / 2 * half, data, 0, PageSize / 2);
            Upload(device, data);
            if (half == 0) { erasing(); device.Register(0x82, 0xA0, 0x02, 0, 0, 0, 0, 0, pageNumber, 0, 0, 0, 0x01, 0x00); }
            device.Register(0x82, 0xA0, 0x03, 0, 0, 0, 0, 0, pageNumber, (byte)(0x80 * half), 0, 0, 0x01, 0x00);
        }
    }

    static void Upload(Hidpp device, byte[] data)
    {
        device.Register(0x80, 0xA1, 0x01);
        var first = new byte[16];
        new byte[] { 0x01, 0x00, 0x00, 0x00, 0x00, (byte)(data.Length >> 8), (byte)data.Length, 0x00, 0x00 }.CopyTo(first, 0);
        Array.Copy(data, 0, first, 9, 7);
        device.Upload(0x92, 0, first);
        for (int offset = 7, sequence = 1; offset < data.Length; offset += 16, sequence++)
        {
            var chunk = Enumerable.Repeat((byte)0xFF, 16).ToArray();
            Array.Copy(data, offset, chunk, 0, Math.Min(16, data.Length - offset));
            device.Upload(0x93, (byte)sequence, chunk);
        }
    }

    public static void SetLight(Hidpp device, MouseLight light)
    {
        var color = light.Effect == 0x01 ? MouseProtocol.Encode(light) : new byte[3];
        device.Register(0x80, 0x57, color[0], color[1], color[2]);
    }
}

// HID++ 1.0 macros (docs/G9x.md): a button entry below 0x80 is `<page> <offset in words> 00`, its steps run to FF in that flash page.
// The opcodes are libratbag's (MIT) and cvuchener's hidpp's (GPL-3.0, facts only), which agree; a real G9's page 7 holds four
// macros LGS wrote with them. They're shown as macro format 1's steps (Macros), which the Onboard macros view edits, and turned back
// when placed. Jumps aren't followed: a macro with one reads as broken.
static class G9xMacros
{
    // The steps from offset to FF; null when broken.
    public static List<byte[]> Steps(byte[] page, int offset)
    {
        var steps = new List<byte[]>();
        while (offset < G9xRegisters.PageSize - 2)
        {
            byte code = page[offset];
            if (code == 0xFF) return steps;
            int length = code >= 0x80 ? 1 : code < 0x20 ? 1 : code < 0x40 ? 2 : code < 0x60 ? 3 : 5;
            if (offset + length > G9xRegisters.PageSize - 2) return null;
            steps.Add(page.Skip(offset).Take(length).ToArray());
            offset += length;
        }
        return null;
    }

    // A short delay's milliseconds (80 to FE): libratbag and hidpp give the same four ranges.
    static int ShortDelay(byte code)
    {
        if (code < 0xA0) return 8 + (code - 0x80) * 4;
        if (code < 0xC0) return 132 + (code - 0x9F) * 8;
        if (code < 0xE0) return 388 + (code - 0xBF) * 16;
        return 900 + (code - 0xDF) * 32;
    }

    // The macro format 1 body of these steps; null for one with a jump or an opcode without its like there. A modifier pressed
    // just before a key, or released next to one, is one step there.
    public static byte[] Body(List<byte[]> steps)
    {
        var body = new List<byte[]>();
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var next = i + 1 < steps.Count ? steps[i + 1] : new byte[] { 0x00 };
            switch (step[0])
            {
                case 0x00: break;
                case 0x01: case 0x02: case 0x03: body.Add(new[] { step[0] }); break;
                case 0x20: body.Add(new byte[] { 0x43, 0x00, step[1] }); break;
                case 0x22:
                    if (next[0] == 0x20) { body.Add(new byte[] { 0x43, step[1], next[1] }); i++; }
                    else body.Add(new byte[] { 0x43, step[1], 0x00 });
                    break;
                case 0x21:
                    if (next[0] == 0x23) { body.Add(new byte[] { 0x44, next[1], step[1] }); i++; }
                    else body.Add(new byte[] { 0x44, 0x00, step[1] });
                    break;
                case 0x23:
                    if (next[0] == 0x21) { body.Add(new byte[] { 0x44, step[1], next[1] }); i++; }
                    else body.Add(new byte[] { 0x44, step[1], 0x00 });
                    break;
                case 0x24: body.Add(new byte[] { 0x20, step[1] }); break;
                // Mouse buttons: a little-endian bit mask here, big-endian there.
                case 0x40: body.Add(new byte[] { 0x41, step[2], step[1] }); break;
                case 0x41: body.Add(new byte[] { 0x42, step[2], step[1] }); break;
                // One consumer opcode, no up: taken as a press and release.
                case 0x42: body.Add(new byte[] { 0x45, step[1], step[2] }); body.Add(new byte[] { 0x46, step[1], step[2] }); break;
                case 0x43: body.Add(new byte[] { 0x40, step[1], step[2] }); break;
                case 0x60: body.Add(new byte[] { 0x61, step[1], step[2], step[3], step[4] }); break;
                default:
                    if (step[0] < 0x80) return null;
                    int delay = ShortDelay(step[0]);
                    body.Add(new byte[] { 0x40, (byte)(delay >> 8), (byte)delay });
                    break;
            }
        }
        return Macros.Body(body);
    }

    // The steps here for a macro format 1 body, ending FF; null when one has no like here (the horizontal wheel, a consumer key
    // not pressed and released at once). After a repeat (02, 03), what is still held is let go: LGS releases Ctrl there in a real
    // G9's zoom macros, so the steps after a repeat run once the button is let go, and the editor keeps none after one.
    public static byte[] FromBody(byte[] body)
    {
        var steps = Macros.Parse(body);
        if (steps == null) return null;
        var bytes = new List<byte>();
        var heldKeys = new List<byte>();
        int heldModifiers = 0, heldButtons = 0;
        bool repeats = false;
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            switch (step[0])
            {
                case 0x01: bytes.Add(step[0]); break;
                case 0x02: case 0x03: bytes.Add(step[0]); repeats = true; break;
                case 0x20: bytes.AddRange(new byte[] { 0x24, step[1] }); break;
                case 0x40: bytes.AddRange(new byte[] { 0x43, step[1], step[2] }); break;
                case 0x41: bytes.AddRange(new byte[] { 0x40, step[2], step[1] }); heldButtons |= step[1] << 8 | step[2]; break;
                case 0x42: bytes.AddRange(new byte[] { 0x41, step[2], step[1] }); heldButtons &= ~(step[1] << 8 | step[2]); break;
                case 0x43:
                    if (step[1] != 0) bytes.AddRange(new byte[] { 0x22, step[1] });
                    if (step[2] != 0) bytes.AddRange(new byte[] { 0x20, step[2] });
                    heldModifiers |= step[1];
                    if (step[2] != 0 && !heldKeys.Contains(step[2])) heldKeys.Add(step[2]);
                    break;
                case 0x44:
                    if (step[2] != 0) bytes.AddRange(new byte[] { 0x21, step[2] });
                    if (step[1] != 0) bytes.AddRange(new byte[] { 0x23, step[1] });
                    heldModifiers &= ~step[1];
                    heldKeys.Remove(step[2]);
                    break;
                case 0x45:
                    if (i + 1 >= steps.Count || steps[i + 1][0] != 0x46 || steps[i + 1][1] != step[1] || steps[i + 1][2] != step[2]) return null;
                    bytes.AddRange(new byte[] { 0x42, step[1], step[2] });
                    i++;
                    break;
                case 0x61: bytes.AddRange(new byte[] { 0x60, step[1], step[2], step[3], step[4] }); break;
                default: return null;
            }
        }
        if (repeats)
        {
            foreach (var key in heldKeys) bytes.AddRange(new byte[] { 0x21, key });
            if (heldButtons != 0) bytes.AddRange(new byte[] { 0x41, (byte)heldButtons, (byte)(heldButtons >> 8) });
            if (heldModifiers != 0) bytes.AddRange(new byte[] { 0x23, (byte)heldModifiers });
        }
        bytes.Add(0xFF);
        return bytes.ToArray();
    }

    static bool PointsToPage(byte[] binding) { return Macros.IsMacro(binding) && binding[1] >= 2 && binding[1] <= 16 && binding[3] == 0; }

    // Each macro the bindings point to, by Macros.Key, as a macro format 1 body; one that can't be read or turned is left out.
    public static Dictionary<string, byte[]> Read(Hidpp device, byte[][] bindings)
    {
        var bodies = new Dictionary<string, byte[]>();
        var pages = new Dictionary<int, byte[]>();
        foreach (var binding in bindings.Where(PointsToPage))
        {
            byte[] page;
            try
            {
                if (!pages.TryGetValue(binding[1], out page)) pages[binding[1]] = page = G9xRegisters.ReadPage(device, binding[1]);
            }
            catch (HidppError) { continue; }
            if (!G9xRegisters.Valid(page)) continue;
            var steps = Steps(page, binding[2] * 2);
            var body = steps == null ? null : Body(steps);
            if (body != null) bodies[Macros.Key(binding)] = body;
        }
        return bodies;
    }

    // The macro format 1 body a button points to; null when it isn't a page's macro, or the page isn't held or valid, or its steps
    // have no like there (a jump).
    public static byte[] BodyAt(Func<int, byte[]> readPage, byte[] binding)
    {
        if (!PointsToPage(binding)) return null;
        var page = readPage(binding[1]);
        if (page == null || !G9xRegisters.Valid(page)) return null;
        var steps = Steps(page, binding[2] * 2);
        return steps == null ? null : Body(steps);
    }

    // The pages the buttons' macros are in, under Macros.BackupKey, for the profile's backup; jumps aren't followed (BodyAt reads a
    // macro with one as broken). A page the mouse refuses to read is left out.
    public static Dictionary<string, byte[]> Backup(Hidpp device, byte[][] buttons)
    {
        var pages = new Dictionary<string, byte[]>();
        foreach (var binding in buttons.Where(PointsToPage))
        {
            string key = Macros.BackupKey(binding[1]);
            if (pages.ContainsKey(key)) continue;
            try { pages[key] = G9xRegisters.ReadPage(device, binding[1]); }
            catch (HidppError) { }
        }
        return pages;
    }

    // The pages new macros can take: 2 to 16 (the flash), out of the directory, that no button of a profile in it points to, nor
    // one of kept (the bindings about to be saved), nor a jump of their macros, and that read all FF or hold only macros (Reusable).
    // now: the running profile as just read.
    public static List<int> FreePages(Hidpp device, MouseProtocol.State state, byte[] now, G9xModel model, IEnumerable<byte[]> kept = null)
    {
        var directory = G9xRegisters.ReadPage(device, 1);
        if (!G9xRegisters.Valid(directory)) throw new RefusedException("The mouse's profile list is damaged, not touching it");
        var used = new HashSet<int>(G9xRegisters.DirectoryPages(directory)) { 0, 1, state.Sector };
        var pages = new Dictionary<int, byte[]> { { state.Sector, now } };
        Func<int, byte[]> readPage = number =>
        {
            byte[] page;
            if (!pages.TryGetValue(number, out page)) pages[number] = page = G9xRegisters.ReadPage(device, number);
            return page;
        };
        // Each pointer is a page and an offset in words.
        var pointers = new Queue<int[]>();
        foreach (int profile in used.Where(page => page >= 2 && page <= 16).ToList())
        {
            var page = readPage(profile);
            for (int at = model.ButtonsAt; at < model.ButtonsAt + G9xRegisters.ButtonLength * model.ButtonCount; at += G9xRegisters.ButtonLength)
                if (page[at] < 0x80) pointers.Enqueue(new int[] { page[at], page[at + 1] });
        }
        if (kept != null) foreach (var binding in kept.Where(Macros.IsMacro)) pointers.Enqueue(new int[] { binding[1], binding[2] });
        var followed = new HashSet<int>();
        while (pointers.Count > 0)
        {
            var pointer = pointers.Dequeue();
            used.Add(pointer[0]);
            if (pointer[0] < 2 || pointer[0] > 16 || !followed.Add(pointer[0] << 8 | pointer[1])) continue;
            List<byte[]> steps;
            try { steps = Steps(readPage(pointer[0]), pointer[1] * 2); }
            catch (HidppError) { continue; }
            if (steps == null) continue;
            // A jump's target page is used too, whatever its offset's unit (the references don't say).
            foreach (var step in steps)
            {
                if (step[0] == 0x44 || step[0] == 0x45) pointers.Enqueue(new int[] { step[1], step[2] });
                if (step[0] == 0x61) pointers.Enqueue(new int[] { step[3], step[4] });
            }
        }
        var free = new List<int>();
        for (int number = 2; number <= 16; number++)
        {
            if (used.Contains(number)) continue;
            try { if (Reusable(readPage(number))) free.Add(number); }
            catch (HidppError) { }
        }
        return free;
    }

    // A page that reads all FF, or holds only macros (each from an even offset to its FF, FF between them, every step a known one,
    // the CRC valid), as G-Lite and LGS write them: once nothing points to them, it can take new ones, as the HID++ 2.0 mice's sectors
    // do. A profile page left out of the directory (a real G9 has two) doesn't parse so: its first bytes are a colour, or FF 00.
    static bool Reusable(byte[] page)
    {
        if (page.All(value => value == 0xFF)) return true;
        if (!G9xRegisters.Valid(page)) return false;
        for (int offset = 0; offset < G9xRegisters.PageSize - 2; )
        {
            if (page[offset] == 0xFF) { offset++; continue; }
            if (offset % 2 != 0) return false;
            var steps = Steps(page, offset);
            if (steps == null || steps.Count == 0 || !steps.All(step => Known(step[0]))) return false;
            offset += steps.Sum(step => step.Length) + 1;
        }
        return true;
    }

    static bool Known(byte code)
    {
        return (code >= 0x01 && code <= 0x03) || (code >= 0x20 && code <= 0x24) || (code >= 0x40 && code <= 0x45) || code == 0x60
            || code == 0x61 || code >= 0x80;
    }

    // Writes the new macros in buttons (Macros.IsNew) to free pages, each backed up first by backup, and puts their entries
    // (00 <page> <offset in words> 00) in their place, before the profile that points to them is written.
    public static void Place(Hidpp device, MouseProtocol.State state, byte[] now, byte[][] buttons, G9xModel model,
        Action<Dictionary<string, byte[]>> backup)
    {
        if (!buttons.Any(Macros.IsNew)) return;
        if (!state.SavesMacros) throw new RefusedException("This mouse can't save macros");
        // Before anything is written: writing a page loads the profile read again (0x0F), which would hide a switch made since.
        G9xRegisters.CheckRunning(device, state);
        var turned = new byte[buttons.Length][];
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!Macros.IsNew(buttons[i])) { turned[i] = buttons[i]; continue; }
            var steps = FromBody(Macros.NewBody(buttons[i]));
            if (steps == null) throw new RefusedException("This mouse's macros can't do a step of one: the horizontal wheel, or a media key held");
            turned[i] = Macros.NewBinding(steps, Macros.NewNumber(buttons[i]));
        }
        var pages = Macros.Place(turned, FreePages(device, state, now, model, buttons), G9xRegisters.PageSize);
        // A reused page held macros nothing points to: on a failed write it gets them back.
        var previous = pages.ToDictionary(pair => pair.Key, pair => G9xRegisters.ReadPage(device, pair.Key));
        backup(previous.ToDictionary(pair => pair.Key.ToString("X4"), pair => pair.Value));
        foreach (var pair in pages)
        {
            MouseProtocol.WriteChecksum(pair.Value);
            G9xRegisters.StorePage(device, state, pair.Key, pair.Value, previous[pair.Key]);
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            if (!Macros.IsNew(buttons[i])) continue;
            int offset = turned[i][2] << 8 | turned[i][3];
            buttons[i] = new byte[] { 0x00, turned[i][1], (byte)(offset / 2), 0x00 };
        }
    }
}
