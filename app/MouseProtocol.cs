using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class MouseProtocol
{
    // Button spy (0x8110): fn 1 starts it, the mouse then reporting each press as event fn 0 (ButtonSpy reads them); fn 2 stops it.
    // It only reports: the buttons keep working. Returns the feature's index, which the events carry.
    public static byte StartButtonSpy(Hidpp hidpp)
    {
        byte feature = hidpp.FeatureIndex(0x8110);
        hidpp.Call(feature, 1);
        return feature;
    }

    public static void StopButtonSpy(Hidpp hidpp) { hidpp.Call(hidpp.FeatureIndex(0x8110), 2); }

    public static readonly EffectInfo[] Effects =
    {
        new EffectInfo { Id = 0x00, Name = "Off" },
        new EffectInfo { Id = 0x01, Name = "Static", Color = true },
        new EffectInfo
        {
            Id = 0x0A, Name = "Breathe", Color = true, Speed = true, MinPeriod = 1000, MaxPeriod = 20000, DefaultPeriod = 5000
        },
        new EffectInfo { Id = 0x03, Name = "Cycle", Speed = true, MinPeriod = 1000, MaxPeriod = 20000, DefaultPeriod = 8000 },
    };

    public static EffectInfo EffectById(byte id) { return Effects.FirstOrDefault(effect => effect.Id == id); }

    // Effects a profile record can hold but the mouse's 0x8071 list doesn't offer, so they can't be set live: a G502 X PLUS's
    // factory profiles hold 0x0F at 0xD0 and 0x10 at 0xE6 (docs/reports/g502xplus-4099-20261205-1415.txt), named as LibreHub
    // names them for that mouse (OMM's library: 15 and 16, period at 5-6 and intensity at 7, docs/research/omm); a G705's 0x18 at
    // 0xD0 and 0x19 at 0xE6, every parameter 0 (docs/reports/g705-409d-20261207-1222.txt), which its owner saw run as G HUB's
    // Immerse (a breathing that changes colour). Offered, badged Factory, on a format 5 mouse whose factory profile holds them
    // (State.FactoryLight), and written by a save (FactoryRecords); never sent live.
    public static readonly Dictionary<byte, string> SavedOnlyEffects = new Dictionary<byte, string>
    {
        { 0x0F, "Pulsar Point" }, { 0x10, "Neutron Null" }, { 0x18, "Immerse" },
    };

    public static bool IsFactoryEffect(byte effect) { return SavedOnlyEffects.ContainsKey(effect); }

    // G-Lite's own id, not one a mouse lists: every cluster Static, then a colour for each of 0x8081's LEDs (id 0 left out, LedIds: the G203
    // LIGHTSYNC's left, middle and right). Not saved, since a profile record has one colour, but on a G502 X PLUS (EffectStore).
    public const byte EachLed = 0xF0;
    static readonly EffectInfo EachLedEffect = new EffectInfo { Id = EachLed, Name = "Each LED", Color = true };

    // A 0x1300 logo light that only takes breathing (the original G502's, docs/G502.md), without colour: breathing with a period of 0
    // is static (it read so as the mouse came, lit steadily), and Off is taken to be a brightness of 0.
    public static readonly EffectInfo[] LogoEffects =
    {
        new EffectInfo { Id = 0x00, Name = "Off" },
        new EffectInfo { Id = 0x01, Name = "Static" },
        new EffectInfo { Id = 0x0A, Name = "Breathe", Speed = true, MinPeriod = 1000, MaxPeriod = 20000, DefaultPeriod = 5000 }
    };

    public class State
    {
        public int Dpi, Stage = -1, Rate;
        // The profile's sleep and power-off timeouts (TimeoutsAt, WideTimeoutsAt); -1 when the mouse isn't taken to use them (ReadTimeouts).
        public int Sleep = -1, PowerOff = -1;
        // The stage a DPI shift button switches to while held, formats 1 to 8 and 10 (ShiftStageAt, WideShiftStageAt); -1 otherwise.
        public int ShiftStage = -1;
        // Every slot of the G-Shift layer, the ones past the buttons too (LayerSlots; the G600's 20 buttons), as read; null without one.
        public byte[][] ShiftButtons;
        public byte[][] AllButtons { get { return Bindings.Both(Buttons, ShiftButtons); } }
        // The G300's, G600's and G602's DPI shift, a DPI (0 off), and what it can be set to; -1 and empty on the others.
        public int ShiftDpi = -1;
        public int[] ShiftDpis = new int[0];
        // The DPI shift has no Off: only a button set to it switches (the G602).
        public bool ShiftAlwaysOn;
        // Every DPI the sensor takes, for one typed, in a preset or in a profile: allDpis when Dpis (the slider's) leaves some out.
        public int[] AllDpis { get { return allDpis ?? Dpis; } set { allDpis = value; } }
        int[] allDpis;
        public int[] Dpis = new int[0], Stages = new int[0], Rates = new int[0];
        public bool Onboard, ProfileOk = true, Flash, Fresh, CanInvert, Inverted, Wired;
        // 0x8100 fn 2 answered other than 1: run from the PC, its onboard profiles ignored (DevicePage.LeaveHostMode).
        public bool Host;
        // Nothing is set live: every change waits for Save to mouse, which writes the whole profile (the G300's report).
        public bool SaveOnly;
        public byte ProfilesFeature;
        public MouseLight Light;
        // The name of an effect the profile holds at 0xD0 that G-Lite can't set (SavedOnlyEffects), or null.
        public string SavedEffect;
        // 0xD0 to 0xFC of the factory profile when it holds a factory effect (SavedOnlyEffects), for a save that picks one; null
        // otherwise.
        public byte[] FactoryLight;
        public EffectInfo[] Effects = MouseProtocol.Effects;
        public Dictionary<int, Dictionary<int, int>> Zones = new Dictionary<int, Dictionary<int, int>>();
        public int Sector = -1, SectorSize, Format, ButtonCount;
        // 0x8100 fn 0 byte 4; -1 until read. OMM offers no restore on a mouse that has none.
        public int FactoryProfiles = -1;
        // The profiles' sectors in the directory's order, read only when there are two or more to pick from, and those turned off
        // (G HUB lists five on a G Pro Wireless with only the first on, docs/reports/gprowireless-4079.txt). One that's off is shown
        // like the others and turned on when it's picked (RunProfile).
        public int[] Profiles = new int[0], OffProfiles = new int[0];
        // A mouse without 0x8070 whose 0x1300 has a logo LED that breathes: its index, or -1.
        public int LedLogo = -1;
        // The DPI lights, on a mouse whose 0x1300 has a DPI LED that keeps a mode: the LED or -1, the modes it can keep and the one
        // it keeps (DpiLightsOn...).
        public int DpiLed = -1, DpiLightMode;
        public int[] DpiLightModes = new int[0];
        // 0x2230, live, and what the profile holds (AngleSnappingAt), which the mouse goes back to at power-on; null on a mouse
        // without it.
        public bool? AngleSnapping, SavedAngleSnapping;
        // Formats 6 to 8: the lift-off heights the sensor takes (empty when it can't be set), the one every stage has and the bunny
        // hopping time, as in MouseSettings.
        public int[] LiftOffs = new int[0];
        public int LiftOff, BunnyHop = -1;
        // A mouse whose lights are 0x8071 (the G203 LIGHTSYNC, the G502 X PLUS): each cluster's effect ids, by effect index; and
        // 0x8081's LED ids, which take a colour each (Each LED).
        public List<byte[]> Clusters = new List<byte[]>();
        public int[] Leds = new int[0];
        // Each LED can be saved (EffectStore), and could be on the mouse's cable; both false on every mouse but the G502 X PLUS.
        public bool SavesEachLed, SavesEachLedOnCable;
        public bool HasLight { get { return Zones.Count > 0 || LedLogo >= 0 || Clusters.Count > 0; } }
        public byte[][] Buttons;
        // The macros Buttons point to, their bodies by binding (Macros.Read); empty when none or not macro format 1.
        public Dictionary<string, byte[]> Macros = new Dictionary<string, byte[]>();
        // 0x8100 fn 0 bytes 2 and 6: the macro format and the sector count.
        public int MacroFormat, SectorCount;
        // New macros are saved on formats 1 to 5, and on 6 to 8 as experimental: no macro has been seen on one, nor played
        // (docs/macros-plan.md), so there they go only to sectors that read empty or hold a macro (MouseProtocol.FreeSectors).
        // The G9x family's macros, in their flash pages (G9xMacros), saved as experimental but on the G9, tried on a real one
        // (2026-12-15): LGS's macros read, new ones saved and played.
        public bool PageMacros, MacrosTried;
        public bool SavesMacros
        {
            get { return (MacroFormat == 1 && (ClassicFormat(Format) || WideFormat(Format)) && !Fresh && SectorCount > 2 || PageMacros) && Savable; }
        }
        public bool MacrosExperimental { get { return (WideFormat(Format) || PageMacros) && !MacrosTried; } }
        public byte[] Current, Profile;
        // The SUPERSTRIKE's left and right click (0x1B0C), as fn 2 reads them: actuation, rapid trigger and haptics, each a level
        // shifted left by 2 (docs/superstrike.md); null without the feature. AnalogLimits: fn 0's top levels, in that order.
        public byte[][] AnalogButtons;
        public int[] AnalogLimits;
        // The records at 0x26 of the running profile, read from a format 8 one; null otherwise. They can differ from the live ones.
        public byte[][] ProfileAnalogButtons;
        // Format 8 keeps them in the profile: Save to mouse writes them there.
        public bool SavesAnalogButtons { get { return AnalogButtons != null && Format == 8 && Writable; } }

        public bool Writable
        {
            get
            {
                if (SaveOnly) return Profile != null;
                // Pages 1–16 are the flash; 17 and up hold the G500's and G700s's factory profiles (cvuchener's g500 doc/memory.md).
                if (Flash) return Sector >= 2 && Sector <= 16 && SectorSize == G9xRegisters.PageSize && Current != null;
                return Onboard && (ClassicFormat(Format) || WideFormat(Format)) && SectorSize >= 0xF0
                    && ((Sector > 0 && Sector < 0x100) || Fresh);
            }
        }

        // Format 7 (PRO X SUPERLIGHT 2, PRO X 2 DEX): written by Featherweight on a SUPERLIGHT 2 and by
        // marco-vrinssen/logitech-onboard-memory on a DEX, each read back byte for byte (docs/newer-mice.md). Formats 6 and 8 (a
        // SUPERSTRIKE, per superstrike-studio) have the same layout at every byte BuildWide writes, per OMM's layout builders
        // (docs/research/omm): 6 lacks bunny-hop prevention at 0x25, 8 adds analog buttons at 0x26. OMM refuses format 9, and 10 is
        // another layout (UpdatedG502X).
        public static bool WideFormat(int format) { return format >= 6 && format <= 8; }

        // The G502 X family after a firmware update: format 1's stages, default and shift stage, buttons and G-Shift layer, with a Y DPI
        // table at 0x56 and the rates moved (docs/newer-mice.md). Read, not saved.
        public const int UpdatedG502X = 10;

        // It refuses every DPI set live while it runs its profile, a stage's too (g502-hub #29, tried on a real one): only a stage
        // can be picked.
        public bool RefusesLiveDpi { get { return Onboard && Format == UpdatedG502X; } }

        // Format 2 (G502 HERO, G303, G502 Proteus Spectrum) has format 3's layout up to the LED blocks at 0xD0 and 0xDB:
        // libratbag, Solaar and cvuchener's hidpp agree (summed up in g502-hub's docs/protocol.md). Format 1 ends at 0xD0; 4 keeps
        // the same records at 0xD0 and 0xDB and adds power-save copies at 0xE6 and 0xF1, and 5 has 0x8071 records there and flags at
        // 0xFC (OMM's builders, docs/research/omm). Only these get their 0x8070 LED records written (the 0x8071 ones of formats 4
        // to 8: SavesRgbLight) and a profile set up from the factory one.
        public static bool KnownFormat(int format) { return format == 2 || format == 3; }

        // Format 4 (the original PRO X SUPERLIGHT) has format 3's layout up to 0xD0: GFlick (wrote one and read it back) and
        // onboard-lite (saved on one, wired and over LIGHTSPEED) both use it, and with g502-hub and libratbag treat formats 1–5 alike
        // there. So does format 5 (the G502 X PLUS: GOMM), per OMM's layout builders too (docs/research/omm). Both have a write counter
        // at 0x12, which G-Lite doesn't touch, and their LED records are left as they are, but on a mouse that lights through 0x8071
        // (SavesRgbLight) (docs/newer-mice.md). Format 1 (the original G502, C07D)
        // has it too, with nothing from 0xD0 (its lights are 0x1300) and 256-byte sectors: its report (docs/reports/g502-c07d.txt) has the live DPI at the default stage, the buttons at 0x20, the name
        // at 0xA0 and a valid CRC in the last two bytes; libratbag and g502-hub read formats 1 to 5 alike there.
        public static bool ClassicFormat(int format) { return KnownFormat(format) || format == 1 || format == 4 || format == 5; }
        public bool Savable { get { return Writable && ProfileOk; } }

        // Formats 4 and 5 on a mouse that lights through 0x8071 (the G203 LIGHTSYNC, the G903 HERO, the G502 X PLUS), and formats 6
        // to 8: the light is saved in the profile, a record per cluster at 0xD0 and 0xDB and a power-save copy of each at 0xE6 and
        // 0xF1. OMM's builders put these formats' records there (and the lighting flags at 0xFC from format 5), a G502 X PLUS's
        // factory profile has its records there with flags 03 (docs/reports/g502xplus-4099-20261205-1415.txt), its effect parameters the same on 0x8070 and 0x8071 (docs/research/omm), and G-Lite saves a
        // G915's the same way (G915Lighting.Build); which record a second cluster takes isn't checked on a mouse. A G305 X
        // SUPERLIGHT's format 7 profile, as G HUB left it, holds a Static at 0xD0 and the same at half the colour at 0xE6, byte for
        // byte what G-Lite writes (docs/reports/g305xsuperlight-40bb.txt). The records reach 0xFB, before the CRC of a 254-byte sector.
        public bool SavesRgbLight
        {
            get
            {
                return (Format == 4 || Format == 5 || WideFormat(Format)) && Clusters.Count > 0 && Zones.Count == 0 && Writable && SectorSize >= 0xFE;
            }
        }
        public string Key { get { return Sector.ToString("X4"); } }
        // A G9x's profiles are pages 2 and up: they're named by their place in the directory, as LGS numbers them.
        public string ProfileName(int sector)
        {
            int place = Array.IndexOf(Profiles, sector);
            return "P" + (Flash && place >= 0 ? place + 1 : sector);
        }
    }

    public const int RomSector = 0x0101;

    // Profile N's factory copy is 0x0100 + N when the mouse has that many (the G502's 0x0102 and 0x0103 are its profiles 2 and 3 as
    // they left the factory, docs/reports/g502-c07d.txt); otherwise the first.
    public static int FactorySector(State state) { return FactorySector(state, state.Sector); }

    // The factory profile of the profile at sector, as FactorySector(state) gives the running one's.
    public static int FactorySector(State state, int sector)
    {
        return sector >= 1 && sector <= state.FactoryProfiles ? 0x0100 + sector : RomSector;
    }

    // The directory: 4 bytes per profile, its sector (big-endian), enabled, then 00 (LGS, G-Lite) or FF (G HUB), up to FF FF. Only
    // its first entries are read (one or two calls rather than 16 for the whole sector), so without its CRC an entry that isn't
    // like these makes it no list at all.
    public static int[] DirectoryProfiles(byte[] directory, int count, out int[] off)
    {
        var sectors = new List<int>();
        var offSectors = new List<int>();
        off = new int[0];
        for (int i = 0; i < count && 4 * i + 3 < directory.Length; i++)
        {
            int sector = ReadUInt16BigEndian(directory, 4 * i);
            if (sector == 0xFFFF) break;
            if (sector == 0 || sector >= 0x100 || directory[4 * i + 2] > 1 || sectors.Contains(sector)) return new int[0];
            sectors.Add(sector);
            if (directory[4 * i + 2] == 0) offSectors.Add(sector);
        }
        off = offSectors.ToArray();
        return sectors.ToArray();
    }

    // Sets a profile's enabled byte in the directory (libratbag writes the same byte, hidpp20_onboard_profiles_write_dict). Only that
    // byte and the CRC change. The mouse's own profile button then cycles through it too. The directory as read goes in the log rather
    // than Backups, whose menu restores profiles only.
    static void TurnOn(Hidpp hidpp, State state, int sector)
    {
        var directory = ReadSector(hidpp, 0x0000, state.SectorSize);
        int entry = -1;
        for (int i = 0; 4 * i + 3 < directory.Length && ReadUInt16BigEndian(directory, 4 * i) != 0xFFFF; i++)
            if (ReadUInt16BigEndian(directory, 4 * i) == sector) { entry = i; break; }
        if (!Valid(directory) || entry < 0 || directory[4 * entry + 2] > 1)
            throw new RefusedException("The profile list on the mouse isn't as read, so P" + sector + " wasn't turned on");
        if (directory[4 * entry + 2] == 1) return;
        if (!Valid(ReadSector(hidpp, sector, state.SectorSize)))
            throw new RefusedException("P" + sector + " holds no valid profile, so it wasn't turned on");
        var asRead = (byte[])directory.Clone();
        directory[4 * entry + 2] = 1;
        WriteChecksum(directory);
        if (hidpp.DeviceLabel != null)
            Log.Add(hidpp.DeviceLabel, "backup", "Directory at 0000 before turning on profile " + sector.ToString("X4") + ": "
                + BitConverter.ToString(asRead).Replace("-", ""), "");
        // A write cut off halfway (the link dropping) would leave the list damaged: it goes back as read, as G9xRegisters.Store does.
        try { Write(hidpp, 0x0000, directory); }
        catch (Exception ex)
        {
            if (!(ex is IOException || ex is HidppError || ex is TimeoutException)) throw;
            try { Write(hidpp, 0x0000, asRead); }
            catch (Exception)
            {
                throw new IOException("Turning on P" + sector + " failed (" + ex.Message + ") and the profile list couldn't be put back; log.txt has it as it was.", ex);
            }
            throw new IOException("Turning on P" + sector + " failed (" + ex.Message + "), so the profile list as it was is back on the mouse.", ex);
        }
        if (hidpp.DeviceLabel != null)
            Log.Add(hidpp.DeviceLabel, "sent", "Profile " + sector.ToString("X4") + " turned on in the directory at 0000", "ok");
    }

    static byte[] ReadDirectory(Hidpp hidpp, byte feature, int count)
    {
        var directory = new List<byte>();
        for (int offset = 0; offset < 4 * count + 4; offset += 16) directory.AddRange(Memory(hidpp, feature, 0x0000, offset));
        return directory.ToArray();
    }

    // The profiles the footer shows, from fn 0's reply, the directory's first bytes (null when it couldn't be read) and the running
    // sector; when none, why.
    public static int[] ShownProfiles(byte[] info, byte[] directory, int running, out int[] off, out string why)
    {
        off = new int[0];
        why = null;
        if (info[3] < 2) why = "one profile";
        else if (!State.ClassicFormat(info[1]) && !State.WideFormat(info[1])) why = "profile format " + info[1] + " isn't saved by G-Lite";
        else if (directory == null) why = "no directory";
        else
        {
            var listed = DirectoryProfiles(directory, info[3], out off);
            // The running profile listed as off: the enabled byte means something else on this mouse (OMM writes 00 for on and FF
            // for off on the original SUPERLIGHT, docs/research/more-references.md), so no list, and G-Lite never turns one on.
            if (Array.IndexOf(off, running) >= 0) why = "the running profile reads as off, so on and off may mean something else";
            else if (listed.Length == 0) why = "a directory entry isn't as expected";
            else if (listed.Length == 1) why = "one profile listed";
            else return listed;
        }
        off = new int[0];
        return new int[0];
    }

    // fn 3 runs a profile, as the mouse's profile button does. A G Pro Wireless refuses one that's off (error 02, tried 2026-11-28), so
    // it's turned on first.
    public static void RunProfile(Hidpp hidpp, State state, int sector)
    {
        if (Array.IndexOf(state.Profiles, sector) < 0) throw new RefusedException("That profile isn't on the mouse");
        if (Array.IndexOf(state.OffProfiles, sector) >= 0) TurnOn(hidpp, state, sector);
        byte profilesFeature = hidpp.FeatureIndex(0x8100);
        hidpp.Call(profilesFeature, 3, (byte)(sector >> 8), (byte)sector);
        if (state.SavesAnalogButtons)
        {
            var chunk = Memory(hidpp, profilesFeature, sector, AnalogButtonsAt & 0xF0);
            int at = AnalogButtonsAt & 0x0F;
            SendProfileAnalogButtons(hidpp, new[] { chunk.Skip(at).Take(3).ToArray(), chunk.Skip(at + 3).Take(3).ToArray() });
        }
    }

    // Where things are in an onboard profile, formats 2 and 3 (libratbag, Solaar and cvuchener's hidpp agree): the report interval in ms,
    // the default DPI stage, five 2-byte stages (little-endian), 4 bytes per button, the name in UTF-16, then an 11-byte LED record per
    // zone (the effect id, then the 0x8070 parameters). The CRC is in the last two bytes.
    public const int ReportIntervalAt = 0x00, DefaultStageAt = 0x01, StagesAt = 0x03, StageCount = 5, ButtonsAt = 0x20, ButtonLength = 4,
        NameAt = 0xA0, NameLength = 0x30, LightRecordsAt = 0xD0, LightRecordLength = 11;

    // Formats 1 to 5: the sleep and power-off timeouts in seconds, little-endian, at 0x1C and 0x1E (libratbag, GFlick, g502-hub). A
    // G502 X LIGHTSPEED's profiles read 60 and 300 there (docs/reports/g502x-409f.txt), which only little-endian makes sense of
    // (OMM's builders write them big-endian); FFFF, as on a G Pro Wireless and a PRO X SUPERLIGHT, leaves the mouse's own.
    // Formats 6 to 8 have them at 0x2C and 0x2E, little-endian too: a G305 X SUPERLIGHT's factory profile holds 60 and 300, as its
    // 0x8071 power settings (docs/reports/g305xsuperlight-40bb.txt), and a PRO X 2 DEX's reads the same (PeriHub #32).
    public const int TimeoutsAt = 0x1C, WideTimeoutsAt = 0x2C, DefaultTimeout = 0xFFFF;

    // Angle snapping on formats 1 to 5, 1 on (libratbag, g502-hub). A G502 set with 0x2230 alone lost it at a power cycle
    // (2026-12-28), its profile holding 0 (docs/reports/g502-c07d.txt).
    public const int AngleSnappingAt = 0x11;

    // The DPI shift stage, an index into the stages: byte 2 on formats 1 to 5, 3 on 6 to 8 (OMM, omm.py, lomm-web, OpenGMice). Every
    // report's profiles hold one, 0 on the factory ones (docs/dpi-shift.md). 0x8100 fn 0 byte 9 bits 2-3 at 1: no DPI shift
    // (libratbag's has_dpi_shift).
    public const int ShiftStageAt = 0x02, WideShiftStageAt = 0x03;

    // Formats 6 to 8: the rate as a 0x8061 index, the receiver's at 0 and the cable's at 1 (Featherweight changed byte 0 on a
    // SUPERLIGHT 2 and its live rate over the receiver followed), the default stage at 2, five 5-byte stage records from 4 (X and Y
    // little-endian, lift-off), the buttons from 0x30 (docs/newer-mice.md).
    public const int WideRateAt = 0, WideWiredRateAt = 1, WideDefaultStageAt = 2;
    // The G-Shift layers: 0x60 on formats 1 to 5 (docs/G502.md), 0x70 on 6 to 8 (OMM's builders, linux-superstrike).
    const int WideStagesAt = 4, WideStageLength = 5, WideButtonsAt = 0x30, ShiftAt = 0x60, WideShiftAt = 0x70;
    // Formats 5 to 8: the lighting flags after the 0x8071 records (OMM's builders; format 4 has none).
    public const int LightFlagsAt = 0xFC;
    // Format 8 (the SUPERSTRIKE): left and right click's analog settings at 0x26, 3 bytes each as 0x1B0C fn 2 reads them, which the
    // mouse loads at power-on (docs/superstrike.md).
    public const int AnalogButtonsAt = 0x26;
    // Formats 7 and 8, on a mouse with 0x80E0: bunny hopping in units of 10 ms, 0 or FF off (OMM, lomm-web, GFlick).
    public const int BunnyHopAt = 0x25;
    static readonly int[] WideRateValues = { 125, 250, 500, 1000, 2000, 4000, 8000 };

    public static ushort Crc(byte[] data, int length)
    {
        int crc = 0xFFFF;
        for (int i = 0; i < length; i++)
        {
            crc ^= data[i] << 8;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 0x8000) != 0 ? (crc << 1 ^ 0x1021) & 0xFFFF : crc << 1 & 0xFFFF;
        }
        return (ushort)crc;
    }

    public static bool Valid(byte[] profile)
    {
        return profile != null && profile.Length >= 0xF0
            && Crc(profile, profile.Length - 2) == ReadUInt16BigEndian(profile, profile.Length - 2);
    }

    public static void WriteChecksum(byte[] profile)
    {
        int crc = Crc(profile, profile.Length - 2);
        profile[profile.Length - 2] = (byte)(crc >> 8);
        profile[profile.Length - 1] = (byte)crc;
    }

    public static int[] StagesOf(byte[] profile)
    {
        return Enumerable.Range(0, StageCount)
            .Select(i => profile[StagesAt + 2 * i] | profile[StagesAt + 1 + 2 * i] << 8)
            .TakeWhile(x => x != 0 && x != 0xFFFF)
            .ToArray();
    }

    public static int[] WideStages(byte[] profile, int[] dpis)
    {
        var stages = Enumerable.Range(0, StageCount)
            .Select(i => profile[WideStagesAt + WideStageLength * i] | profile[WideStagesAt + 1 + WideStageLength * i] << 8)
            .TakeWhile(x => x != 0 && x != 0xFFFF)
            .ToArray();
        return stages.All(x => InRange(x, dpis)) && dpis.Length > 0 ? stages : new int[0];
    }

    static bool InRange(int dpi, int[] dpis) { return dpis.Length > 0 && dpi >= dpis[0] && dpi <= dpis[dpis.Length - 1]; }

    static byte[][] ButtonsOf(byte[] profile, int at, int count)
    {
        return Enumerable.Range(0, count).Select(i => profile.Skip(at + ButtonLength * i).Take(ButtonLength).ToArray()).ToArray();
    }

    static int LayerSlots(bool wide) { return wide ? 12 : 16; }

    public static byte[][] LayerOf(byte[] profile, bool wide) { return ButtonsOf(profile, wide ? WideShiftAt : ShiftAt, LayerSlots(wide)); }

    // Format 1 to 5's layer, from one profile to another, whose CRC is left to write.
    public static void CopyLayer(byte[] from, byte[] to) { Array.Copy(from, ShiftAt, to, ShiftAt, ButtonLength * LayerSlots(false)); }

    // 0x8100 fn 0 byte 9, bits 0-1: 2 says the profiles have a G-Shift layer (libratbag's has_g_shift).
    static bool HasLayer(byte[] info) { return info.Length > 9 && (info[9] & 0x03) == 0x02; }

    // The wanted layer, completed (Bindings.CompleteLayer) from the buttons just written. wheelAt: the G502 X's wheel slots, whose own
    // bindings are written too, as G HUB does (docs/G502X.md), while a button is G-Shift.
    public static void WriteLayer(byte[] built, byte[][] layer, int wheelAt, bool wide)
    {
        int buttonsAt = wide ? WideButtonsAt : ButtonsAt, layerAt = wide ? WideShiftAt : ShiftAt, slots = LayerSlots(wide);
        if (layer.Any(binding => binding == null || binding.Length != ButtonLength))
            throw new RefusedException("A button's macro wasn't placed, not saving");
        for (int slot = 0; slot < Math.Min(slots, layer.Length); slot++) layer[slot].CopyTo(built, layerAt + ButtonLength * slot);
        var buttons = ButtonsOf(built, buttonsAt, slots);
        if (!Bindings.HasGShift(buttons)) return;
        for (int up = 0; wheelAt >= 0 && up < 2; up++)
            if (buttons[wheelAt + up][0] == 0xFF)
            {
                buttons[wheelAt + up] = Bindings.Wheel(up);
                buttons[wheelAt + up].CopyTo(built, buttonsAt + ButtonLength * (wheelAt + up));
            }
        var completed = Bindings.CompleteLayer(buttons, LayerOf(built, wide));
        for (int slot = 0; slot < slots; slot++) completed[slot].CopyTo(built, layerAt + ButtonLength * slot);
    }

    // A profile's buttons, as State.Buttons holds the running one's, then its G-Shift layer on a mouse with one.
    public static byte[][] ProfileButtons(byte[] profile, State state, bool wide)
    {
        var buttons = ButtonsOf(profile, wide ? WideButtonsAt : ButtonsAt, state.ButtonCount);
        return state.ShiftButtons == null ? buttons : buttons.Concat(LayerOf(profile, wide)).ToArray();
    }

    // Writes another listed profile than the one running, as read (profile), with buttons (ProfileButtons) in place of its own and its CRC, and reads it
    // back. Not reloaded: the mouse keeps running its profile.
    public static void SaveProfileButtons(Hidpp hidpp, State state, int sector, byte[] profile, byte[][] buttons, bool wide)
    {
        if (!state.Writable || state.Fresh || sector == state.Sector || Array.IndexOf(state.Profiles, sector) < 0 || !Valid(profile))
            throw new RefusedException("Refusing to write that profile");
        // A profile picked on the mouse since the read would be written without a reload: it would keep playing what it held.
        var running = hidpp.Call(hidpp.FeatureIndex(0x8100), 4);
        if ((running[0] << 8 | running[1]) == sector) throw new RefusedException("That profile runs now: nothing unbound there");
        var built = (byte[])profile.Clone();
        int at = wide ? WideButtonsAt : ButtonsAt;
        for (int i = 0; i < Math.Min(state.ButtonCount, buttons.Length); i++) buttons[i].CopyTo(built, at + ButtonLength * i);
        if (state.ShiftButtons != null) WriteLayer(built, buttons.Skip(state.ButtonCount).ToArray(), -1, wide);
        WriteChecksum(built);
        WriteSector(hidpp, sector, built);
    }

    // The shift stage read, or -1 when fn 0 says the mouse has no DPI shift or the byte isn't one of its stages.
    static int ShiftStageOf(byte[] info, byte stage, int stages)
    {
        bool none = info.Length > 9 && (info[9] >> 2 & 3) == 1;
        return none || stage >= stages ? -1 : stage;
    }

    public static int[] WideRates(byte bits)
    {
        return Enumerable.Range(0, 7).Where(i => (bits >> i & 1) != 0).Select(i => 125 << i).ToArray();
    }

    static void ReadWideDpi(Hidpp hidpp, State state)
    {
        byte feature = hidpp.FeatureIndex(0x2202);
        var list = new List<byte> { 0 };
        bool ended = false;
        for (int page = 0; page < 16 && !ended; page++)
        {
            list.AddRange(hidpp.Call(feature, 2, 0, 0, (byte)page).Skip(3).Take(13));
            for (int at = 1; at + 1 < list.Count; at += 2) ended |= list[at] == 0 && list[at + 1] == 0;
        }
        state.Dpis = DpiList(list.ToArray());
        if (state.Dpis.Length > 1000)
        {
            state.AllDpis = state.Dpis;
            state.Dpis = state.Dpis.Where(x => x % 50 == 0).ToArray();
        }
        state.Dpi = ReadUInt16BigEndian(hidpp.Call(feature, 5, 0), 1);
    }

    // 0x2202 fn 1 byte 2 bit 1: lift-off can be set; fn 4 lists its heights, 1 to 3 (G HUB's calls, docs/research/ghub-calls.md). A
    // G305 X SUPERLIGHT has neither. It's set in the profile's stages: fn 6 is refused while the mouse runs its profile.
    static void ReadLiftOffAndBunnyHop(Hidpp hidpp, State state)
    {
        try
        {
            byte dpiFeature = hidpp.FeatureIndex(0x2202);
            if ((hidpp.Call(dpiFeature, 1, 0)[2] & 0x02) != 0)
                state.LiftOffs = hidpp.Call(dpiFeature, 4, 0).Select(height => (int)height).Where(height => height >= 1 && height <= 3)
                    .Distinct().OrderBy(height => height).ToArray();
            var heights = Enumerable.Range(0, state.Stages.Length)
                .Select(stage => (int)state.Profile[WideStagesAt + WideStageLength * stage + 4]).Distinct().ToArray();
            if (heights.Length == 1 && state.LiftOffs.Contains(heights[0])) state.LiftOff = heights[0];
        }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        catch (TimeoutException) { }
        if (state.Format < 7) return;
        try
        {
            hidpp.FeatureIndex(0x80E0);
            state.BunnyHop = BunnyHopOf(state.Profile);
        }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        catch (TimeoutException) { }
    }

    static int BunnyHopOf(byte[] profile) { return profile[BunnyHopAt] == 0xFF ? 0 : profile[BunnyHopAt]; }

    public static string Describe(byte[] profile)
    {
        if (!Valid(profile)) return "damaged, can't be restored";
        var stages = StagesOf(profile);
        var light = Decode(profile.Skip(LightRecordsAt).Take(LightRecordLength).ToArray());
        int defaultStage = profile[DefaultStageAt], interval = profile[ReportIntervalAt];
        return (defaultStage < stages.Length ? stages[defaultStage] + " DPI" : "DPI stages")
            + (light == null ? "" : ", " + EffectById(light.Effect).Name)
            + ", " + (interval > 0 ? 1000 / interval + " Hz" : "");
    }

    // clusters: a format 4 or 5 mouse's 0x8071 clusters, whose light goes in its records (WriteRgbLight); null leaves them.
    // lightFlags: format 5, whose lighting flags at 0xFC go to 0 with the records, as on formats 6 to 8.
    // factoryLight: State.FactoryLight, which a factory effect's records come from (FactoryRecords).
    public static byte[] Build(byte[] old, MouseSettings want, int zones, List<byte[]> clusters = null, bool lightFlags = false,
        byte[] factoryLight = null)
    {
        var built = (byte[])old.Clone();
        var stages = StagesOf(built);
        if (stages.Length == 0) throw new RefusedException("The profile on the mouse has no DPI stages, not touching it");
        int i = want.Stage >= 0 && want.Stage < stages.Length ? want.Stage : Array.IndexOf(stages, want.Dpi);
        if (i < 0) i = Math.Min((int)built[DefaultStageAt], stages.Length - 1);
        built[StagesAt + 2 * i] = (byte)want.Dpi;
        built[StagesAt + 1 + 2 * i] = (byte)(want.Dpi >> 8);
        // The other stages edited on the screen (MouseSettings.StageDpis), only those that changed.
        for (int stage = 0; stage < stages.Length; stage++)
        {
            int stageDpi = want.StageDpi(stage, stages[stage]);
            if (stage == i || stageDpi == stages[stage]) continue;
            built[StagesAt + 2 * stage] = (byte)stageDpi;
            built[StagesAt + 1 + 2 * stage] = (byte)(stageDpi >> 8);
        }
        built[DefaultStageAt] = (byte)i;
        if (want.ShiftStage >= 0 && want.ShiftStage < stages.Length) built[ShiftStageAt] = (byte)want.ShiftStage;
        if (want.Rate > 0 && want.Rate <= 1000) built[ReportIntervalAt] = (byte)(1000 / want.Rate);
        if (want.Buttons != null) CopyButtons(built, want.Buttons, ButtonsAt);
        if (want.ShiftButtons != null) WriteLayer(built, want.ShiftButtons, want.ShiftWheelAt, false);
        if (want.AngleSnapping != null && want.AngleSnapping != (built[AngleSnappingAt] == 1))
            built[AngleSnappingAt] = (byte)(want.AngleSnapping == true ? 1 : 0);
        WriteTimeouts(built, want, TimeoutsAt);
        if (want.Light != null)
            for (int zone = 0; zone < Math.Min(zones, 2); zone++)
            {
                int recordAt = LightRecordsAt + LightRecordLength * zone;
                // A record holding the light shown stays as read: Off with a breathing period left in it (a G604's, `1F 40`) would
                // otherwise be rewritten as zeros.
                var read = Decode(built.Skip(recordAt).Take(LightRecordLength).ToArray());
                if (read != null && read.Effect == want.Light.Effect && Encode(read).SequenceEqual(Encode(want.Light))) continue;
                built[recordAt] = want.Light.Effect;
                Encode(want.Light).CopyTo(built, recordAt + 1);
            }
        if (want.Light != null && clusters != null && IsFactoryEffect(want.Light.Effect))
        {
            var records = FactoryRecords(factoryLight, want.Light.Effect);
            if (records == null) throw new RefusedException("Couldn't read the factory light this effect comes from, not saving");
            records.CopyTo(built, LightRecordsAt);
        }
        else if (want.Light != null && clusters != null)
        {
            // With no record written (Each LED, or an effect no cluster has), the flags and slot 1 stay as read.
            bool recordsWritten = WriteRgbLight(built, clusters, want.Light);
            if (recordsWritten && lightFlags) built[LightFlagsAt] = 0;
            // The format 5 mice (the G502 X PLUS and the G705) light their one cluster from slot 1 once the flags are 0 (libratbag's
            // G502X_PLUS quirk, docs/research/more-references.md): a G705 saved with only slot 0 written went dark, and stayed dark
            // after a restart. The light goes in both slots, and so does its power-save copy.
            if (recordsWritten && lightFlags && clusters.Count == 1)
            {
                Array.Copy(built, LightRecordsAt, built, LightRecordsAt + LightRecordLength, LightRecordLength);
                Array.Copy(built, LightRecordsAt + 2 * LightRecordLength, built, LightRecordsAt + 3 * LightRecordLength, LightRecordLength);
            }
        }
        WriteChecksum(built);
        return built;
    }

    public static int[] WideStagesOf(byte[] profile) { return WideStages(profile, new[] { 1, 0xFFFE }); }

    // Formats 6 to 8: only the DPI stages, their lift-off, bunny hopping, the timeouts, the default stage, the rate for the link in use, the buttons and, on a 0x8071 mouse
    // (SavesRgbLight), the light records change; the rest stays as read. The lighting flags at 0xFC go to 0 with the records, as
    // OMM writes them for an effect per cluster (3 is one effect across both clusters, docs/research/omm).
    public static byte[] BuildWide(byte[] old, MouseSettings want, bool wired, List<byte[]> clusters = null, bool analogButtons = false,
        int highestDpi = 0xFFFF)
    {
        var built = (byte[])old.Clone();
        var stages = WideStagesOf(built);
        if (stages.Length == 0) throw new RefusedException("The profile on the mouse has no DPI stages, not touching it");
        int i = want.Stage >= 0 && want.Stage < stages.Length ? want.Stage : Array.IndexOf(stages, want.Dpi);
        if (i < 0) i = Math.Min((int)built[WideDefaultStageAt], stages.Length - 1);
        // A stage is only rewritten when its DPI changed, and a Y set apart from X (in G HUB) keeps its ratio to X. The picked stage
        // takes Dpi, the others their edits (MouseSettings.StageDpis).
        for (int stage = 0; stage < stages.Length; stage++)
        {
            int stageDpi = stage == i ? want.Dpi : want.StageDpi(stage, stages[stage]);
            int at = WideStagesAt + WideStageLength * stage, x = stages[stage], y = built[at + 2] | built[at + 3] << 8;
            if (stageDpi == x) continue;
            int newY = y == x || y == 0 || y == 0xFFFF ? stageDpi : (int)Math.Min(highestDpi, Math.Round((double)y * stageDpi / x));
            built[at] = (byte)stageDpi;
            built[at + 1] = (byte)(stageDpi >> 8);
            built[at + 2] = (byte)newY;
            built[at + 3] = (byte)(newY >> 8);
        }
        WriteTimeouts(built, want, WideTimeoutsAt);
        if (want.LiftOff > 0)
            for (int stage = 0; stage < stages.Length; stage++) built[WideStagesAt + WideStageLength * stage + 4] = (byte)want.LiftOff;
        if (want.BunnyHop >= 0 && want.BunnyHop != BunnyHopOf(built)) built[BunnyHopAt] = (byte)(want.BunnyHop == 0 ? 0xFF : want.BunnyHop);
        built[WideDefaultStageAt] = (byte)i;
        if (want.ShiftStage >= 0 && want.ShiftStage < stages.Length) built[WideShiftStageAt] = (byte)want.ShiftStage;
        int rate = Array.IndexOf(WideRateValues, want.Rate);
        if (rate >= 0) built[wired ? WideWiredRateAt : WideRateAt] = (byte)rate;
        if (want.Buttons != null) CopyButtons(built, want.Buttons, WideButtonsAt);
        if (want.ShiftButtons != null) WriteLayer(built, want.ShiftButtons, want.ShiftWheelAt, true);
        if (want.Light != null && clusters != null && WriteRgbLight(built, clusters, want.Light)) built[LightFlagsAt] = 0;
        if (analogButtons && want.AnalogButtons != null) WriteAnalogButtons(built, want.AnalogButtons);
        WriteChecksum(built);
        return built;
    }

    public static byte[][] AnalogButtonsOf(byte[] profile)
    {
        return Enumerable.Range(0, 2).Select(button => profile.Skip(AnalogButtonsAt + 3 * button).Take(3).ToArray()).ToArray();
    }

    // The live records with the bits a save writes (WriteAnalogButtons) as the profile holds them: what the mouse keeps, to compare
    // with what's live. The live records on a mouse that doesn't save them.
    public static byte[][] SavedAnalogButtons(State state)
    {
        if (state.AnalogButtons == null) return null;
        if (!state.SavesAnalogButtons || state.ProfileAnalogButtons == null)
            return state.AnalogButtons.Select(record => (byte[])record.Clone()).ToArray();
        return state.AnalogButtons.Select((live, button) =>
        {
            var saved = state.ProfileAnalogButtons[button];
            return new[]
            {
                (byte)(saved[0] & 0xFC | live[0] & 0x03), (byte)(saved[1] & 0xFD | live[1] & 0x02), (byte)(saved[2] & 0xFC | live[2] & 0x03)
            };
        }).ToArray();
    }

    // Sends a profile's records with fn 1 after it's run, saved or restored: whether the mouse loads them itself (0x8100 fn 3) isn't
    // known, and superstrike-studio sends them after a save. A refusal is left: the profile holds them.
    public static void SendProfileAnalogButtons(Hidpp hidpp, byte[][] records)
    {
        for (int button = 0; button < records.Length; button++)
            try { SetAnalogButton(hidpp, button, records[button]); }
            catch (HidppError) { }
    }

    // The levels only: bits 0 and 1 stay as the profile has them, but for rapid trigger's on bit (0), as superstrike-studio saves them.
    static void WriteAnalogButtons(byte[] built, byte[][] records)
    {
        for (int button = 0; button < Math.Min(2, records.Length); button++)
        {
            int at = AnalogButtonsAt + 3 * button;
            var record = records[button];
            built[at] = (byte)(record[0] & 0xFC | built[at] & 0x03);
            built[at + 1] = (byte)(record[1] & 0xFD | built[at + 1] & 0x02);
            built[at + 2] = (byte)(record[2] & 0xFC | built[at + 2] & 0x03);
        }
    }

    public static string DescribeWide(byte[] profile)
    {
        if (!Valid(profile)) return "damaged, can't be restored";
        var stages = WideStagesOf(profile);
        int defaultStage = profile[WideDefaultStageAt];
        return defaultStage < stages.Length ? stages[defaultStage] + " DPI" : "DPI stages";
    }

    static void CopyButtons(byte[] built, byte[][] buttons, int at)
    {
        int count = Math.Min(buttons.Length, 16);
        var before = ButtonsOf(built, at, count);
        if (Bindings.HasLeft(before, count) && !Bindings.HasLeft(buttons, count))
            throw new RefusedException("No button is set to Left click, not saving");
        // A binding of another length (a new macro not placed) would leave part of the old one behind: a G Pro Wireless was saved
        // with 00 FF 00 00 from an empty macro's 00 FF over a pointer (2026-12-13).
        if (buttons.Take(count).Any(binding => binding == null || binding.Length != ButtonLength))
            throw new RefusedException("A button's macro wasn't placed, not saving");
        for (int button = 0; button < count; button++) buttons[button].CopyTo(built, at + ButtonLength * button);
    }

    // OMM restores a profile by copying a factory one over it, so the factory profiles have the user profiles' layout, formats 6 to 8
    // too (docs/research/omm). Featherweight read the SUPERLIGHT 2's with no valid CRC, so its rate bytes, stages (in the mouse's
    // range) and default stage are what tell it's a profile; the checksum is written here.
    public static byte[] Factory(byte[] rom, byte[] current, State state)
    {
        bool usable;
        if (State.WideFormat(state.Format))
        {
            int stages = WideStages(rom, state.AllDpis).Length;
            usable = rom[WideRateAt] < WideRateValues.Length && rom[WideWiredRateAt] < WideRateValues.Length && stages > 0
                && rom[WideDefaultStageAt] < stages;
        }
        else usable = rom[ReportIntervalAt] >= 1 && rom[ReportIntervalAt] <= 8 && StagesOf(rom).Length > 0;
        if (!usable)
            throw new RefusedException("Couldn't read the mouse's factory profile, not restoring it (it starts "
                + BitConverter.ToString(rom, 0, Math.Min(13, rom.Length)).Replace("-", " ") + ")");
        var built = (byte[])rom.Clone();
        if (Valid(current)) Array.Copy(current, NameAt, built, NameAt, NameLength);
        WriteChecksum(built);
        return built;
    }

    // The factory profile's buttons: what each does by default, for Unbind. Read, never written.
    // sector: the profile they're for, the running one or another.
    public static byte[][] FactoryButtons(Hidpp hidpp, State state, int count, int sector)
    {
        var bytes = new byte[count * ButtonLength];
        int buttonsAt = State.WideFormat(state.Format) ? WideButtonsAt : ButtonsAt;
        if (sector >= 0x100) Array.Copy(state.Profile, buttonsAt, bytes, 0, bytes.Length);
        else
        {
            byte feature = hidpp.FeatureIndex(0x8100);
            for (int offset = 0; offset < bytes.Length; offset += 16)
                Array.Copy(Memory(hidpp, feature, FactorySector(state, sector), buttonsAt + offset), 0, bytes, offset, Math.Min(16, bytes.Length - offset));
        }
        return Enumerable.Range(0, count).Select(i => bytes.Skip(i * ButtonLength).Take(ButtonLength).ToArray()).ToArray();
    }

    public static byte[] ReadSector(Hidpp hidpp, int sector, int size)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        var data = new byte[size];
        for (int offset = 0; offset < size; offset += 16)
        {
            int at = Math.Min(offset, size - 16);
            var chunk = Memory(hidpp, feature, sector, at);
            Array.Copy(chunk, offset - at, data, offset, Math.Min(16, size - offset));
        }
        return data;
    }

    public static void WriteSector(Hidpp hidpp, int sector, byte[] profile)
    {
        if (sector <= 0 || sector >= 0x100) throw new RefusedException("Refusing to write that part of the mouse's memory");
        if (!Valid(profile)) throw new RefusedException("Refusing to write a profile with a bad checksum");
        Write(hidpp, sector, profile);
    }

    static void Write(Hidpp hidpp, int sector, byte[] profile)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        hidpp.Call(feature, 6, (byte)(sector >> 8), (byte)sector, 0, 0, (byte)(profile.Length >> 8), (byte)profile.Length);
        for (int i = 0; i < profile.Length; i += 16)
        {
            var chunk = new byte[16];
            Array.Copy(profile, i, chunk, 0, Math.Min(16, profile.Length - i));
            hidpp.Call(feature, 7, chunk);
        }
        hidpp.Call(feature, 8);
        if (!ReadSector(hidpp, sector, profile.Length).SequenceEqual(profile))
            throw new IOException("The profile on the mouse didn't read back the same after saving");
    }

    // An empty directory, or a sector never written: all 00 on a G502 HERO (Solaar #2313), all FF on a G502 X LIGHTSPEED (omalogi).
    // Solaar treats both as no directory, and the mouse runs its factory profiles.
    public static bool Unwritten(byte[] directory)
    {
        return (Valid(directory) && ReadUInt16BigEndian(directory, 0) == 0xFFFF)
            || directory.All(value => value == 0x00)
            || directory.All(value => value == 0xFF);
    }

    public static byte[] Directory(int size, int profiles)
    {
        if (profiles < 1 || profiles > 8 || size < 0xF0) throw new RefusedException("Refusing to build that profile directory");
        var directory = Enumerable.Repeat((byte)0xFF, size).ToArray();
        for (int i = 0; i < profiles; i++)
        {
            directory[4 * i] = 0;
            directory[4 * i + 1] = (byte)(i + 1);
            directory[4 * i + 2] = (byte)(i == 0 ? 1 : 0);
            directory[4 * i + 3] = 0;
        }
        directory[4 * profiles + 2] = 0;
        directory[4 * profiles + 3] = 0;
        WriteChecksum(directory);
        return directory;
    }

    public static void Setup(Hidpp hidpp, State state, byte[] profile)
    {
        if (!state.Fresh || !State.KnownFormat(state.Format) || profile.Length != state.SectorSize)
            throw new RefusedException("Saving isn't supported on this mouse");
        WriteSector(hidpp, 1, profile);
        var directory = Directory(state.SectorSize, 1);
        Write(hidpp, 0x0000, directory);
        try { hidpp.Call(hidpp.FeatureIndex(0x8100), 3, 0x00, 0x01); }
        catch (HidppError) { }
        if (hidpp.DeviceLabel != null)
            Log.Add(hidpp.DeviceLabel, "sent",
                "Onboard memory set up: the profile at 0001, built from the factory profile at " + state.Sector.ToString("X4")
                    + ", and the directory at 0000",
                "ok");
    }

    // The user sectors no profile in the directory, nor the running one, uses, nor any macro a button of theirs points to, in either
    // layer (0x20 and 0x60; 0x30 and 0x70 on formats 6 to 8), through its jumps. now: the running profile as just read. On formats 6
    // to 8, whose fn 0 byte 10 OMM calls a restricted sector rule nobody has explained, only a sector that reads all FF or all 00, or
    // holds a macro from its start, counts as free: a G305 X SUPERLIGHT's sectors 0006 to 000F read empty
    // (docs/reports/g305xsuperlight-40bb.txt).
    // kept: the bindings about to be saved; a pointer among them (a preset's, a backup's) keeps its macro's sectors too, though no
    // profile on the mouse points there any more.
    public static List<int> FreeSectors(Hidpp hidpp, State state, byte[] now, IEnumerable<byte[]> kept = null)
    {
        return FreeSectors(hidpp, state.Sector, state.SectorSize, state.SectorCount, State.WideFormat(state.Format), now, kept);
    }

    // The same from the running sector, the sector size and count (0x8100 fn 0) and the layout: the G815's profile is format 4's.
    public static List<int> FreeSectors(Hidpp hidpp, int running, int sectorSize, int sectorCount, bool wide, byte[] now,
        IEnumerable<byte[]> kept = null)
    {
        var sectors = new Dictionary<int, byte[]> { { running, now } };
        Func<int, byte[]> readSector = sector =>
        {
            byte[] data;
            if (!sectors.TryGetValue(sector, out data)) sectors[sector] = data = ReadSector(hidpp, sector, sectorSize);
            return data;
        };
        var directory = readSector(0x0000);
        var used = new HashSet<int> { 0x0000, running };
        for (int i = 0; i + 1 < directory.Length - 2; i += 4)
        {
            int sector = ReadUInt16BigEndian(directory, i);
            if (sector == 0xFFFF) break;
            used.Add(sector);
        }
        foreach (var profile in used.Where(sector => sector > 0 && sector < 0x100).ToList())
            foreach (var binding in BindingsOf(readSector(profile), wide).Where(global::Macros.IsMacro))
                used.UnionWith(global::Macros.SectorsUsed(readSector, binding));
        if (kept != null)
            foreach (var binding in kept.Where(global::Macros.IsMacro))
                used.UnionWith(global::Macros.SectorsUsed(readSector, binding));
        return Enumerable.Range(1, Math.Min(sectorCount, 0x100) - 1)
            .Where(sector => !used.Contains(sector) && (!wide || Reusable(readSector, sector)))
            .ToList();
    }

    // Where a profile's bindings are, both layers: 16 from 0x20 and 0x60, 12 from 0x30 and 0x70 on formats 6 to 8.
    static IEnumerable<int> BindingPlaces(int length, bool wide)
    {
        foreach (int layerAt in wide ? new[] { WideButtonsAt, WideShiftAt } : new[] { ButtonsAt, ShiftAt })
            for (int at = layerAt; at < layerAt + (wide ? 12 : 16) * ButtonLength && at + ButtonLength <= length; at += ButtonLength)
                yield return at;
    }

    public static byte[][] BindingsOf(byte[] profile, bool wide)
    {
        return BindingPlaces(profile.Length, wide).Select(at => profile.Skip(at).Take(ButtonLength).ToArray()).ToArray();
    }

    // The profile with bindings (BindingsOf's order) in place, and its CRC.
    public static byte[] WithBindings(byte[] profile, byte[][] bindings, bool wide)
    {
        var built = (byte[])profile.Clone();
        int i = 0;
        foreach (int at in BindingPlaces(profile.Length, wide)) bindings[i++].CopyTo(built, at);
        WriteChecksum(built);
        return built;
    }

    // The sectors the profile's macros use, both layers, through their jumps, under Macros.BackupKey: kept in the profile's backup,
    // so restoring it can put back a macro written over since. A sector the device refuses to read is left out.
    public static Dictionary<string, byte[]> MacroBackup(Hidpp hidpp, byte[] profile, int sectorSize, bool wide)
    {
        var sectors = new Dictionary<int, byte[]>();
        var readSector = SectorReader(hidpp, sectorSize, sectors);
        foreach (var binding in BindingsOf(profile, wide).Where(global::Macros.IsMacro)) global::Macros.SectorsUsed(readSector, binding);
        return sectors.ToDictionary(pair => global::Macros.BackupKey(pair.Key), pair => pair.Value);
    }

    // Reads each sector once, into sectors.
    static Func<int, byte[]> SectorReader(Hidpp hidpp, int sectorSize, Dictionary<int, byte[]> sectors)
    {
        return sector =>
        {
            byte[] data;
            if (!sectors.TryGetValue(sector, out data)) sectors[sector] = data = ReadSector(hidpp, sector, sectorSize);
            return data;
        };
    }

    // A backup's profile to write back, with its macros (Macros.Revive): those the device no longer holds as backed up are placed in
    // free sectors (freeSectors, given the bindings to keep), after backup gets those sectors as they were.
    public static byte[] WithMacros(Hidpp hidpp, byte[] profile, bool wide, int sectorSize, Func<int, byte[]> backupSector,
        Func<byte[][], List<int>> freeSectors, Action<Dictionary<string, byte[]>> backup)
    {
        // A sector whose CRC doesn't check (a save stopped halfway) holds nothing to trust, on the device or in the backup.
        Func<Func<int, byte[]>, Func<int, byte[]>> checkedSectors = readSector => sector =>
        {
            var data = readSector(sector);
            return data != null && Valid(data) ? data : null;
        };
        var bindings = global::Macros.Revive(BindingsOf(profile, wide), checkedSectors(backupSector),
            checkedSectors(SectorReader(hidpp, sectorSize, new Dictionary<int, byte[]>())), global::Macros.BodyAt);
        if (!bindings.Any(global::Macros.IsNew)) return profile;
        WriteMacros(hidpp, freeSectors(bindings), sectorSize, bindings, backup);
        return WithBindings(profile, bindings, wide);
    }

    // A sector the mouse refuses to read, or whose macro jumps to one, isn't free; nor one whose bytes only happen to parse as steps:
    // each must be a step macro format 1 is known to have (docs/macros-plan.md).
    static readonly byte[] KnownSteps = { 0x01, 0x02, 0x03, 0x20, 0x40, 0x41, 0x42, 0x43, 0x44, 0x45, 0x46 };

    static bool Reusable(Func<int, byte[]> readSector, int sector)
    {
        try
        {
            var data = readSector(sector);
            if (data.All(value => value == 0xFF) || data.All(value => value == 0x00)) return true;
            if (!Valid(data)) return false;
            var steps = global::Macros.Steps(readSector, sector, 0);
            return steps != null && steps.Count > 0 && steps.All(step => KnownSteps.Contains(step[0]));
        }
        catch (HidppError) { return false; }
    }

    // Writes the new macros in want's buttons to free sectors, each backed up first by backup, and puts pointers to them in their
    // place, before the profile that points to them is written: a save stopped halfway leaves every profile pointing to intact macros.
    public static void PlaceMacros(Hidpp hidpp, State state, byte[] now, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        if (!buttons.Any(global::Macros.IsNew)) return;
        if (!state.SavesMacros) throw new RefusedException("This mouse can't save macros");
        WriteMacros(hidpp, FreeSectors(hidpp, state, now, buttons.ToList()), state.SectorSize, buttons, backup);
    }

    public static void WriteMacros(Hidpp hidpp, List<int> free, int sectorSize, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        var sectors = global::Macros.Place(buttons, free, sectorSize);
        backup(sectors.ToDictionary(pair => pair.Key.ToString("X4"), pair => ReadOrUnwritten(hidpp, pair.Key, sectorSize)));
        foreach (var pair in sectors)
        {
            WriteChecksum(pair.Value);
            WriteSector(hidpp, pair.Key, pair.Value);
        }
    }

    // A sector never written reads as error 02 on a G305 (its directory did too before the first save; its free sector 0002 at a macro's
    // save, 2026-12-15): it holds nothing to keep, so it's backed up as all FF. Any other error stops the save.
    static byte[] ReadOrUnwritten(Hidpp hidpp, int sector, int size)
    {
        try { return ReadSector(hidpp, sector, size); }
        catch (HidppError ex)
        {
            if (ex.Code != 2) throw;
            return Enumerable.Repeat((byte)0xFF, size).ToArray();
        }
    }

    // Profiles 1 to 5 but the one running, listed in the directory or not: one that's off can be turned on again.
    public static byte[][] OtherProfiles(Hidpp hidpp, State state)
    {
        return Enumerable.Range(1, 5).Where(sector => sector != state.Sector)
            .Select(sector => ReadOrUnwritten(hidpp, sector, state.SectorSize)).ToArray();
    }

    public static void Store(Hidpp hidpp, State state, byte[] profile)
    {
        if (!state.Writable || state.Fresh || profile.Length != state.SectorSize)
            throw new RefusedException("Saving isn't supported on this mouse");
        WriteSector(hidpp, state.Sector, profile);
        try { hidpp.Call(hidpp.FeatureIndex(0x8100), 3, state.Current); }
        catch (HidppError) { }
    }

    static int ReadUInt16BigEndian(byte[] bytes, int offset) { return bytes[offset] << 8 | bytes[offset + 1]; }

    public static int[] DpiList(byte[] reply)
    {
        var dpis = new List<int>();
        for (int at = 1; at + 1 < reply.Length; at += 2)
        {
            int x = ReadUInt16BigEndian(reply, at);
            if (x == 0) break;
            if ((x & 0xE000) == 0xE000)
            {
                int step = x & 0x1FFF;
                if (dpis.Count == 0 || step == 0 || at + 3 >= reply.Length) break;
                int end = ReadUInt16BigEndian(reply, at + 2);
                for (int dpi = dpis[dpis.Count - 1] + step; dpi < end; dpi += step) dpis.Add(dpi);
                continue;
            }
            dpis.Add(x);
        }
        return dpis.ToArray();
    }

    public static int[] RateList(byte bits)
    {
        return Enumerable.Range(0, 8).Where(i => (bits >> i & 1) != 0).Select(i => 1000 / (i + 1)).OrderBy(x => x).ToArray();
    }

    public static byte[] Encode(MouseLight light)
    {
        var parameters = new byte[10];
        int color = light.Color, brightness = Math.Max(1, Math.Min(100, light.Bright));
        if (light.Effect == 0x01)
            color = ((color >> 16 & 0xFF) * brightness / 100) << 16
                | ((color >> 8 & 0xFF) * brightness / 100) << 8
                | (color & 0xFF) * brightness / 100;
        switch (light.Effect)
        {
            case 0x01: parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color; break;
            case 0x0A:
                parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color;
                parameters[3] = (byte)(light.Period >> 8); parameters[4] = (byte)light.Period; parameters[6] = (byte)brightness;
                break;
            case 0x03:
                parameters[5] = (byte)(light.Period >> 8); parameters[6] = (byte)light.Period; parameters[7] = (byte)brightness;
                break;
        }
        return parameters;
    }

    public static MouseLight Decode(byte[] record)
    {
        var effect = EffectById(record[0]);
        if (effect == null) return null;
        var light = new MouseLight { Effect = record[0] };
        int color = record[1] << 16 | record[2] << 8 | record[3];
        switch (record[0])
        {
            case 0x01:
                int max = Math.Max(record[1], Math.Max(record[2], record[3]));
                if (max == 0) { light.Bright = 100; break; }
                light.Color = (record[1] * 255 / max) << 16 | (record[2] * 255 / max) << 8 | record[3] * 255 / max;
                light.Bright = Math.Max(1, (max * 100 + 127) / 255);
                break;
            case 0x0A:
                light.Color = color; light.Period = ReadUInt16BigEndian(record, 4); light.Bright = record[7] == 0 ? 100 : record[7];
                break;
            case 0x03: light.Period = ReadUInt16BigEndian(record, 6); light.Bright = record[8] == 0 ? 100 : record[8]; break;
        }
        if (effect.Speed) light.Period = Math.Max(effect.MinPeriod, Math.Min(effect.MaxPeriod, light.Period));
        light.Bright = Math.Min(100, light.Bright);
        return light;
    }

    // A 0x8071 record (RgbParameters) has Off, Static, Breathe and the older Cycle where an 0x8070 one does; the smooth cycle 0x15
    // has its period at 7 and its intensity at 9. Null for an effect G-Lite doesn't offer (the G203 LIGHTSYNC's factory profile
    // holds 0x04, a colour wave).
    public static MouseLight DecodeRgb(byte[] record)
    {
        if (record[0] != 0x15) return Decode(record);
        var cycle = EffectById(0x03);
        return new MouseLight
        {
            Effect = 0x03, Period = Math.Max(cycle.MinPeriod, Math.Min(cycle.MaxPeriod, ReadUInt16BigEndian(record, 7))),
            Bright = record[9] == 0 ? 100 : Math.Min(100, (int)record[9])
        };
    }

    // The factory effects a factory light offers: its active one (0xD0) and its power-save one (0xE6), when named.
    public static byte[] FactoryEffects(byte[] factoryLight)
    {
        if (factoryLight == null) return new byte[0];
        return new[] { factoryLight[0], factoryLight[2 * LightRecordLength] }.Where(IsFactoryEffect).Distinct().ToArray();
    }

    // 0xD0 to 0xFC for a factory effect. The factory's active one (Immerse, Pulsar Point) is the factory light as it is, which an
    // Immerse saved on a G705 ran; one only in its power-save records (Neutron Null) goes in all four records, the power-save ones at
    // half intensity (byte 7 of the parameters, OMM's library), with the factory's flags. Null when the factory light doesn't hold it.
    public static byte[] FactoryRecords(byte[] factoryLight, byte effect)
    {
        if (factoryLight == null) return null;
        if (factoryLight[0] == effect) return (byte[])factoryLight.Clone();
        int powerSaveAt = 2 * LightRecordLength;
        if (factoryLight[powerSaveAt] != effect) return null;
        var records = (byte[])factoryLight.Clone();
        var record = factoryLight.Skip(powerSaveAt).Take(LightRecordLength).ToArray();
        var dimmed = (byte[])record.Clone();
        dimmed[8] = (byte)(record[8] / 2);
        for (int slot = 0; slot < 4; slot++) (slot < 2 ? record : dimmed).CopyTo(records, slot * LightRecordLength);
        return records;
    }

    // The factory profile's records and flags, 0xD0 to 0xFC, when they hold a factory effect: three reads of 16 bytes, the last at
    // 0xEF so it ends inside a 255-byte sector.
    static byte[] FactoryLightOf(Hidpp hidpp, byte feature, State state)
    {
        try
        {
            var lights = new byte[0x30];
            if (state.Sector >= 0x100) Array.Copy(state.Profile, LightRecordsAt, lights, 0, 0x2D);
            else
            {
                int sector = FactorySector(state);
                Array.Copy(Memory(hidpp, feature, sector, 0xD0), 0, lights, 0, 0x10);
                Array.Copy(Memory(hidpp, feature, sector, 0xE0), 0, lights, 0x10, 0x10);
                Array.Copy(Memory(hidpp, feature, sector, 0xEF), 0, lights, 0x1F, 0x10);
            }
            var light = lights.Take(0x2D).ToArray();
            return FactoryEffects(light).Length > 0 ? light : null;
        }
        catch (HidppError) { return null; }
    }

    // Only a mouse whose factory profile sets the timeouts is taken to use them: a PRO X SUPERLIGHT, whose factory profile leaves
    // them at FFFF, turned off after 5 minutes with 10 saved, after the save's reload and after a restart (2026-12-03). A G502 X
    // LIGHTSPEED's holds 60 and 300 (docs/reports/g502x-409f.txt).
    static bool UsesTimeouts(Hidpp hidpp, byte feature, State state, int at)
    {
        try
        {
            var factory = state.Sector >= 0x100 ? state.Profile.Skip(at) : Memory(hidpp, feature, FactorySector(state), at & 0xF0).Skip(at & 0x0F);
            return factory.Take(4).Any(value => value != 0xFF);
        }
        catch (HidppError) { return false; }
    }

    static void ReadTimeouts(Hidpp hidpp, byte feature, State state, int at)
    {
        if (!UsesTimeouts(hidpp, feature, state, at)) return;
        state.Sleep = state.Profile[at] | state.Profile[at + 1] << 8;
        state.PowerOff = state.Profile[at + 2] | state.Profile[at + 3] << 8;
    }

    static void WriteTimeouts(byte[] built, MouseSettings want, int at)
    {
        int[] timeouts = { want.Sleep, want.PowerOff };
        for (int i = 0; i < 2; i++)
            if (timeouts[i] > 0)
            {
                built[at + 2 * i] = (byte)timeouts[i];
                built[at + 1 + 2 * i] = (byte)(timeouts[i] >> 8);
            }
    }

    static byte[] Memory(Hidpp hidpp, byte feature, int sector, int offset)
    {
        return hidpp.Call(feature, 5, (byte)(sector >> 8), (byte)sector, (byte)(offset >> 8), (byte)offset);
    }

    public static State Read(Hidpp hidpp)
    {
        var state = new State { Wired = hidpp.Direct };
        try
        {
            byte dpiFeature = hidpp.FeatureIndex(0x2201);
            state.Dpis = DpiList(hidpp.Call(dpiFeature, 1, 0));
            state.Dpi = ReadUInt16BigEndian(hidpp.Call(dpiFeature, 2, 0), 1);
        }
        catch (NotSupportedException) { ReadWideDpi(hidpp, state); }
        try
        {
            byte rateFeature = hidpp.FeatureIndex(0x8060);
            state.Rates = RateList(hidpp.Call(rateFeature, 0)[0]);
            int interval = hidpp.Call(rateFeature, 1)[0];
            state.Rate = interval > 0 ? 1000 / interval : 0;
        }
        catch (NotSupportedException)
        {
            try
            {
                byte rateFeature = hidpp.FeatureIndex(0x8061);
                state.Rates = WideRates(hidpp.Call(rateFeature, 1)[1]);
                int index = hidpp.Call(rateFeature, 2, (byte)(hidpp.Direct ? 0 : 1))[0];
                state.Rate = index < 7 ? 125 << index : 0;
            }
            catch (NotSupportedException) { }
            catch (HidppError) { }
        }
        catch (HidppError) { }
        try
        {
            byte lightFeature = hidpp.FeatureIndex(0x8070);
            // The original PRO X SUPERLIGHT flags 0x8070 internal and hidden: its status light, which refuses fn 1 with error 5
            // (Solaar's PRO X Wireless 4093 report; GFlick doesn't show it either).
            int zones = hidpp.Hidden(0x8070) ? 0 : hidpp.Call(lightFeature, 0)[0];
            for (int zone = 0; zone < zones; zone++)
            {
                var info = hidpp.Call(lightFeature, 1, (byte)zone, 0xFF, 0);
                var map = new Dictionary<int, int>();
                for (int effect = 0; effect < info[3]; effect++)
                    map[ReadUInt16BigEndian(hidpp.Call(lightFeature, 2, (byte)zone, (byte)effect, 0xFF, 0), 2)] = effect;
                state.Zones[zone] = map;
            }
        }
        catch (NotSupportedException) { }
        catch (HidppError) { state.Zones.Clear(); }
        if (state.Zones.Count == 0)
        {
            try
            {
                state.Clusters = G915Lighting.Clusters(hidpp);
                state.Leds = LedIds(hidpp);
                state.Effects = Effects.Where(effect => state.Clusters.Any(ids => RgbIndex(effect.Id, ids) >= 0))
                    .Concat(state.Leds.Length > 0 ? new[] { EachLedEffect } : new EffectInfo[0]).ToArray();
            }
            catch (NotSupportedException) { state.Clusters.Clear(); }
            catch (HidppError) { state.Clusters.Clear(); }
        }
        ReadLeds(hidpp, state);
        try { state.AngleSnapping = hidpp.Call(hidpp.FeatureIndex(0x2230), 0)[0] == 1; }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        try
        {
            byte wheelFeature = hidpp.FeatureIndex(0x2121);
            state.CanInvert = (hidpp.Call(wheelFeature, 0)[1] & 0x08) != 0;
            state.Inverted = (hidpp.Call(wheelFeature, 1)[0] & 0x04) != 0;
        }
        catch (NotSupportedException) { }
        catch (HidppError) { state.CanInvert = false; }
        ReadAnalogButtons(hidpp, state);
        try
        {
            byte profilesFeature = hidpp.FeatureIndex(0x8100);
            state.ProfilesFeature = profilesFeature;
            state.Onboard = hidpp.Call(profilesFeature, 2)[0] == 1;
            state.Host = !state.Onboard;
            if (state.Onboard)
            {
                var info = hidpp.Call(profilesFeature, 0);
                state.ProfileOk = false;
                state.ButtonCount = Math.Min(16, (int)info[5]);
                state.Format = info[1];
                state.FactoryProfiles = info[4];
                state.MacroFormat = info[2];
                state.SectorCount = info[6];
                // Formats 1 to 5 keep the rate as an interval in ms, so a faster rate couldn't be saved.
                if (State.ClassicFormat(state.Format)) state.Rates = state.Rates.Where(hz => hz <= 1000).ToArray();
                state.SectorSize = ReadUInt16BigEndian(info, 7);
                var current = hidpp.Call(profilesFeature, 4);
                state.Current = new[] { current[0], current[1] };
                state.Sector = ReadUInt16BigEndian(current, 0);
                if (state.SectorSize >= 0xF0 && state.SectorSize <= 0x1000)
                {
                    state.Profile = ReadSector(hidpp, state.Sector, state.SectorSize);
                    state.ProfileOk = Valid(state.Profile) || state.Sector >= 0x100;
                    if (info[3] >= 2 && (State.ClassicFormat(state.Format) || State.WideFormat(state.Format)))
                    {
                        byte[] directory = null;
                        try { directory = ReadDirectory(hidpp, profilesFeature, info[3]); }
                        catch (HidppError) { }
                        string why;
                        state.Profiles = ShownProfiles(info, directory, state.Sector, out state.OffProfiles, out why);
                    }
                    if (state.Format >= 6)
                    {
                        bool wide = State.WideFormat(state.Format);
                        // Their buttons take 48 bytes from 0x30, then reserved bytes up to the G-Shift layer at 0x70 (OMM's builders).
                        if (wide) state.ButtonCount = Math.Min(12, state.ButtonCount);
                        // Read at these offsets another format's stages can come out wrong but in range, so formats past 8 show none
                        // but for 10, read at its own.
                        if (state.ProfileOk && wide)
                        {
                            state.Stages = WideStages(state.Profile, state.AllDpis);
                            state.Buttons = ButtonsOf(state.Profile, WideButtonsAt, state.ButtonCount);
                            if (HasLayer(info)) state.ShiftButtons = LayerOf(state.Profile, true);
                            if (info[2] == 1) state.Macros = global::Macros.Read(hidpp, ProfileButtons(state.Profile, state, true), state.SectorSize);
                            state.ShiftStage = ShiftStageOf(info, state.Profile[WideShiftStageAt], state.Stages.Length);
                            if (state.Format == 8) state.ProfileAnalogButtons = AnalogButtonsOf(state.Profile);
                            ReadLiftOffAndBunnyHop(hidpp, state);
                            ReadTimeouts(hidpp, profilesFeature, state, WideTimeoutsAt);
                            if (state.Clusters.Count > 0)
                                state.Light = DecodeRgb(state.Profile.Skip(LightRecordsAt).Take(LightRecordLength).ToArray());
                        }
                        else if (state.ProfileOk && state.Format == State.UpdatedG502X)
                        {
                            // 13 slots from 0x20 at most, then the Y table.
                            state.ButtonCount = Math.Min(13, state.ButtonCount);
                            state.Stages = StagesOf(state.Profile);
                            if (state.Stages.Any(dpi => !InRange(dpi, state.AllDpis))) state.Stages = new int[0];
                            state.Buttons = ButtonsOf(state.Profile, ButtonsAt, state.ButtonCount);
                            if (HasLayer(info)) state.ShiftButtons = LayerOf(state.Profile, false);
                            if (info[2] == 1) state.Macros = global::Macros.Read(hidpp, ProfileButtons(state.Profile, state, false), state.SectorSize);
                            state.ShiftStage = ShiftStageOf(info, state.Profile[ShiftStageAt], state.Stages.Length);
                        }
                        state.Profile = null;
                        // Only formats 6 to 8 are saved, so only their damage matters (shown, and no save); the others are just read.
                        if (!wide) state.ProfileOk = true;
                    }
                    else
                    {
                        state.Stages = StagesOf(state.Profile);
                        state.Buttons = ButtonsOf(state.Profile, ButtonsAt, state.ButtonCount);
                        if (HasLayer(info) && State.ClassicFormat(state.Format) && state.ProfileOk) state.ShiftButtons = LayerOf(state.Profile, false);
                        if (info[2] == 1) state.Macros = global::Macros.Read(hidpp, ProfileButtons(state.Profile, state, false), state.SectorSize);
                        if (State.ClassicFormat(state.Format) && state.ProfileOk)
                            state.ShiftStage = ShiftStageOf(info, state.Profile[ShiftStageAt], state.Stages.Length);
                        if (state.AngleSnapping != null && State.ClassicFormat(state.Format) && state.ProfileOk
                            && state.Profile[AngleSnappingAt] <= 1)
                            state.SavedAngleSnapping = state.Profile[AngleSnappingAt] == 1;
                        if (State.ClassicFormat(state.Format) && state.ProfileOk) ReadTimeouts(hidpp, profilesFeature, state, TimeoutsAt);
                        // The logo's record is the one at 0xD0, though the logo is 0x8070 zone 1: PeriHub saw it on a wired G502 HERO
                        // (0xD0 lit the logo, 0xDB the DPI lights) and a G502 LIGHTSPEED (its #28), logirgb on a G502 SE HERO, and
                        // libhidpp names 0xD0 the logo effect (PeriHub's docs/protocols/logitech-onboard-profiles.md).
                        if (state.Zones.Count > 0)
                            state.Light = Decode(state.Profile.Skip(LightRecordsAt).Take(LightRecordLength).ToArray());
                        else if ((state.Format == 4 || state.Format == 5) && state.Clusters.Count > 0)
                        {
                            state.Light = DecodeRgb(state.Profile.Skip(LightRecordsAt).Take(LightRecordLength).ToArray());
                            // Only where a save can write it: on the factory sector or a broken profile the pick would do nothing.
                            if (state.Format == 5 && state.Clusters.Count == 1 && state.Savable && state.SavesRgbLight)
                                state.FactoryLight = FactoryLightOf(hidpp, profilesFeature, state);
                            var factoryEffects = FactoryEffects(state.FactoryLight);
                            state.Effects = state.Effects.Concat(factoryEffects.Select(id => new EffectInfo { Id = id, Name = SavedOnlyEffects[id] }))
                                .ToArray();
                            if (state.Light == null && factoryEffects.Contains(state.Profile[LightRecordsAt]))
                                state.Light = new MouseLight { Effect = state.Profile[LightRecordsAt] };
                            if (state.Light == null) SavedOnlyEffects.TryGetValue(state.Profile[LightRecordsAt], out state.SavedEffect);
                        }
                    }
                }
                if (state.Sector >= 0x100 && State.KnownFormat(state.Format) && info[3] >= 1
                    && state.SectorSize >= 0xF0 && state.SectorSize <= 0x1000)
                {
                    try { state.Fresh = Unwritten(ReadSector(hidpp, 0x0000, state.SectorSize)); }
                    catch (HidppError ex) { state.Fresh = ex.Code == 2; }
                }
                state.Stage = hidpp.Call(profilesFeature, 0xB)[0];
                if (state.Stage >= state.Stages.Length) state.Stage = -1;
            }
        }
        catch (NotSupportedException) { }
        catch (HidppError) { }
        return state;
    }

    // After the mouse's own DPI button, which 0x8100 reports as event fn 1 (MyHUB, docs/research/more-references.md).
    public static void ReadDpiAndStage(Hidpp hidpp, State state, out int dpi, out int stage)
    {
        var now = new State();
        try { now.Dpi = ReadUInt16BigEndian(hidpp.Call(hidpp.FeatureIndex(0x2201), 2, 0), 1); }
        catch (NotSupportedException) { ReadWideDpi(hidpp, now); }
        dpi = now.Dpi;
        stage = hidpp.Call(state.ProfilesFeature, 0xB)[0];
        if (stage >= state.Stages.Length) stage = -1;
    }

    public static void SetDpi(Hidpp hidpp, int dpi)
    {
        byte high = (byte)(dpi >> 8), low = (byte)dpi;
        try { hidpp.Call(hidpp.FeatureIndex(0x2201), 3, 0, high, low); return; }
        catch (NotSupportedException) { }
        byte feature = hidpp.FeatureIndex(0x2202);
        bool both = (hidpp.Call(feature, 1, 0)[2] & 1) != 0;
        byte lift = hidpp.Call(feature, 5, 0)[9];
        try { hidpp.Call(feature, 6, 0, high, low, both ? high : (byte)0, both ? low : (byte)0, lift); }
        catch (HidppError) { throw new RefusedException("The mouse refused this DPI. It may only take its saved DPI stages."); }
    }

    // 0x1300 fn 1: the LED, its type (2 the DPI lights, 4 the logo), the modes it takes (big-endian bits, 0x80 breathing), per
    // libratbag's hidpp20.h, and at 5 the modes it can keep; fn 6 the one it keeps (docs/research/ghub-calls.md).
    static void ReadLeds(Hidpp hidpp, State state)
    {
        try
        {
            byte ledFeature = hidpp.FeatureIndex(0x1300);
            int count = Math.Min(8, (int)hidpp.Call(ledFeature, 0)[0]);
            for (int led = 0; led < count; led++)
            {
                var info = hidpp.Call(ledFeature, 1, (byte)led);
                if (info[1] == 4 && (ReadUInt16BigEndian(info, 3) & 0x80) != 0 && state.Zones.Count == 0 && state.Clusters.Count == 0)
                    state.LedLogo = led;
                if (info[1] != 2 || info[5] == 0 || state.DpiLed >= 0) continue;
                try { state.DpiLightMode = hidpp.Call(ledFeature, 6, (byte)led)[1]; }
                catch (HidppError) { continue; }
                state.DpiLed = led;
                state.DpiLightModes = new[] { DpiLightsOn, DpiLightsAfterChange, DpiLightsOff }.Where(mode => (info[5] & mode) != 0).ToArray();
            }
            if (state.LedLogo >= 0) state.Effects = LogoEffects;
        }
        catch (NotSupportedException) { }
        catch (HidppError) { state.LedLogo = state.DpiLed = -1; }
    }

    // The modes a DPI LED keeps, as G HUB's agent numbers them.
    public const int DpiLightsOff = 1, DpiLightsOn = 2, DpiLightsAfterChange = 4;

    public static void SetDpiLights(Hidpp hidpp, int led, int mode) { hidpp.Call(hidpp.FeatureIndex(0x1300), 7, (byte)led, (byte)mode); }

    public static void SetAngleSnapping(Hidpp hidpp, bool on) { hidpp.Call(hidpp.FeatureIndex(0x2230), 1, (byte)(on ? 1 : 0)); }

    public static void SetInvert(Hidpp hidpp, bool on)
    {
        byte feature = hidpp.FeatureIndex(0x2121);
        var mode = hidpp.CallUnlogged(feature, 1);
        bool now = (mode[0] & 0x04) != 0;
        if (now == on) return;
        hidpp.Call(feature, 2, (byte)(on ? mode[0] | 0x04 : mode[0] & ~0x04), mode[1], mode[2]);
    }

    public static void SetStage(Hidpp hidpp, int stage) { hidpp.Call(hidpp.FeatureIndex(0x8100), 0xC, (byte)stage); }

    // 0x1B0C fn 0: flags, the button count, then the top actuation, rapid trigger and haptics levels, each shifted left by 2. fn 2
    // `<button>` reads a button's record after its number. Only left (0) and right (1): the third button counted answers nothing
    // (docs/superstrike.md).
    static void ReadAnalogButtons(Hidpp hidpp, State state)
    {
        try
        {
            byte feature = hidpp.FeatureIndex(0x1B0C);
            var info = hidpp.Call(feature, 0);
            if (info[1] < 2) return;
            state.AnalogLimits = new[] { info[2] >> 2, info[3] >> 2, info[4] >> 2 };
            state.AnalogButtons = Enumerable.Range(0, 2).Select(button => hidpp.Call(feature, 2, (byte)button).Skip(1).Take(3).ToArray())
                .ToArray();
        }
        catch (NotSupportedException) { }
        catch (HidppError) { state.AnalogButtons = null; state.AnalogLimits = null; }
    }

    // fn 1 takes the whole record, applied at once (kazehana99k's capture of G HUB, superstrike-studio).
    public static void SetAnalogButton(Hidpp hidpp, int button, byte[] record)
    {
        hidpp.Call(hidpp.FeatureIndex(0x1B0C), 1, (byte)button, record[0], record[1], record[2]);
    }

    public static void SetRate(Hidpp hidpp, int hz)
    {
        try { hidpp.Call(hidpp.FeatureIndex(0x8060), 2, (byte)(1000 / hz)); return; }
        catch (NotSupportedException) { }
        int index = Array.IndexOf(new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }, hz);
        if (index < 0) throw new RefusedException("This mouse has no " + hz + " Hz rate");
        hidpp.Call(hidpp.FeatureIndex(0x8061), 3, (byte)index);
    }

    public static void SetLight(Hidpp hidpp, State state, MouseLight light)
    {
        if (state.LedLogo >= 0) { TakeLeds(hidpp); SetLogo(hidpp, state.LedLogo, light); return; }
        if (state.Clusters.Count > 0) { SetRgbLight(hidpp, state, light); return; }
        byte feature = hidpp.FeatureIndex(0x8070);
        foreach (var zone in state.Zones)
        {
            int effectIndex;
            if (!zone.Value.TryGetValue(light.Effect, out effectIndex)) continue;
            hidpp.Call(feature, 3, new byte[] { (byte)zone.Key, (byte)effectIndex }.Concat(Encode(light)).ToArray());
        }
    }

    // Tried on the original G502 (docs/G502.md): fn 5 is refused (error 02) until software control is 01 (fn 3), then takes the LED,
    // the mode as two bytes (00 80, breathing), the brightness and the period in ms (two bytes each); brightness and speed showed on
    // the logo. The brightness is taken to be 0 to 255, since the logo read FF lit steadily as it came. Control goes back to the
    // firmware after (fn 3 00), as libratbag's driver does: the logo kept what was set and the DPI lights showed the DPI as before.
    // Given back on each change, the logo flickered while a slider moved, so HidppMouse holds it until the page gives it back.
    public static void SetLogo(Hidpp hidpp, int led, MouseLight light)
    {
        int brightness = light.Effect == 0x00 ? 0 : Math.Max(1, Math.Min(100, light.Bright)) * 255 / 100;
        int period = light.Effect == 0x0A ? Math.Max(1000, Math.Min(20000, light.Period)) : 0;
        hidpp.Call(hidpp.FeatureIndex(0x1300), 5, (byte)led, 0x00, 0x80, (byte)(brightness >> 8), (byte)brightness,
            (byte)(period >> 8), (byte)period);
    }

    public static void TakeLeds(Hidpp hidpp) { hidpp.Call(hidpp.FeatureIndex(0x1300), 3, 0x01); }

    // Where a cluster lists an effect: Cycle is the older 0x03 or the smooth 0x15 the keyboards have; Each LED runs on Static.
    public static int RgbIndex(byte effect, byte[] ids)
    {
        if (effect == EachLed) effect = 0x01;
        int index = Array.IndexOf(ids, effect);
        return index >= 0 || effect != 0x03 ? index : Array.IndexOf(ids, (byte)0x15);
    }

    // A 0x8071 mouse: software control first, as smasty/g203-led, libg203lightsync and lghub-linux do on a G203 LIGHTSYNC (fn 5
    // `01 03 05`), then fn 1 on each cluster with the effect's index, its parameters and 01 at byte 12 (the same tools). Static's colour
    // is scaled by the brightness, which Breathe and Cycle take as their intensity (the keyboards' encoding, G515Profile and
    // G915Lighting). Each LED then sends a colour per LED on 0x8081, fn 1 `<id> R G B` and fn 7 (g203-led's "triple", ids 1 to 3 left
    // to right). The mouse doesn't keep any of it (g203-led's note), so G-Lite does and sends it again (MousePage.LiveOnly), unless
    // it's saved in the profile (State.SavesRgbLight).
    static void SetRgbLight(Hidpp hidpp, State state, MouseLight light)
    {
        if (IsFactoryEffect(light.Effect)) return;
        byte feature = hidpp.FeatureIndex(0x8071);
        hidpp.Call(feature, 5, 0x01, 0x03, 0x05);
        bool each = light.Effect == EachLed && light.Leds != null && state.Leds.Length > 0;
        int brightness = Math.Max(1, Math.Min(100, light.Bright));
        for (int cluster = 0; cluster < state.Clusters.Count; cluster++)
        {
            int index = RgbIndex(light.Effect, state.Clusters[cluster]);
            if (index < 0) continue;
            byte id = state.Clusters[cluster][index];
            var parameters = new byte[13];
            parameters[0] = (byte)cluster;
            parameters[1] = (byte)index;
            RgbParameters(id, light).CopyTo(parameters, 2);
            parameters[12] = 0x01;
            hidpp.Call(feature, 1, parameters);
        }
        if (!each) return;
        // fn 1 only, four LEDs to a message, the last repeated to fill one (the keyboards' fn 6 groups aren't known on a mouse).
        byte strip = hidpp.FeatureIndex(0x8081);
        for (int start = 0; start < state.Leds.Length; start += 4)
        {
            var entries = new List<byte>();
            for (int led = start; led < start + 4; led++)
            {
                int at = Math.Min(led, state.Leds.Length - 1);
                int color = Scale(at < light.Leds.Length ? light.Leds[at] : light.Color, brightness);
                entries.AddRange(new[] { (byte)state.Leds[at], (byte)(color >> 16), (byte)(color >> 8), (byte)color });
            }
            hidpp.Call(strip, 1, entries.ToArray());
        }
        KeyLights.ShowFrame(hidpp, strip);
    }

    // The ten parameter bytes of a 0x8071 effect, sent live (SetRgbLight) and saved in a profile record (WriteRgbLight). Each LED
    // runs on Static with the first LED's colour. G915Lighting.Encode gives the smooth cycle and wave (0x15, 0x16) a full intensity,
    // which the keyboards set with 0x8040, so they go through G515Profile.Encode with Static.
    static byte[] RgbParameters(byte id, MouseLight light)
    {
        int brightness = Math.Max(1, Math.Min(100, light.Bright));
        var lighting = new Lighting
        {
            Effect = id, Color = light.Effect == EachLed && light.Leds != null && light.Leds.Length > 0 ? light.Leds[0] : light.Color,
            Period = light.Period, Intensity = brightness
        };
        return id == 0x01 || id == 0x15 || id == 0x16 ? G515Profile.Encode(lighting, brightness)
            : id == 0x00 ? new byte[10] : G915Lighting.Encode(id, lighting);
    }

    // Format 4 or 5 on a 0x8071 mouse, or 6 to 8 (State.SavesRgbLight): the effect id and its parameters at 0xD0 for cluster 0 (0xDB for a
    // second), and the same at half intensity, or half the colour, at 0xE6 (0xF1) for power save, where OMM's layouts have them. A cluster without the
    // effect keeps its records. Each LED isn't saved: a record holds one colour per cluster. True when a record was written.
    static bool WriteRgbLight(byte[] profile, List<byte[]> clusters, MouseLight light)
    {
        if (light.Effect == EachLed) return false;
        bool written = false;
        for (int cluster = 0; cluster < Math.Min(2, clusters.Count); cluster++)
        {
            int index = RgbIndex(light.Effect, clusters[cluster]);
            if (index < 0) continue;
            byte id = clusters[cluster][index];
            var parameters = RgbParameters(id, light);
            int recordAt = LightRecordsAt + LightRecordLength * cluster, powerSaveAt = LightRecordsAt + LightRecordLength * (2 + cluster);
            profile[recordAt] = id;
            parameters.CopyTo(profile, recordAt + 1);
            profile[powerSaveAt] = id;
            G915Lighting.Dimmed(id, parameters, 50).CopyTo(profile, powerSaveAt + 1);
            written = true;
        }
        return written;
    }

    // 0x8081's LED ids, page by page (fn 0 `00 <page> 00`, a bit per id from byte 2, 112 to a page), keeping those read before a page
    // the mouse refuses; none without 0x8081. Id 0 is left out when there are others: a G705 lists 0 to 3, G HUB shows it three LEDs
    // and id 0 lit nothing on it; a G502 X PLUS lists 0 to 8 and has 8 (efaraz27), and g203-led drives a G203 LIGHTSYNC's three
    // with ids 1 to 3.
    static int[] LedIds(Hidpp hidpp)
    {
        var ids = new List<int>();
        byte feature;
        try { feature = hidpp.FeatureIndex(0x8081); }
        catch (NotSupportedException) { return new int[0]; }
        for (int page = 0; page < 3; page++)
        {
            byte[] bits;
            try { bits = hidpp.Call(feature, 0, 0, (byte)page, 0); }
            catch (HidppError) { break; }
            for (int i = 0; i < 14; i++)
                for (int bit = 0; bit < 8; bit++)
                    if ((bits[2 + i] >> bit & 1) != 0) ids.Add(page * 112 + i * 8 + bit);
        }
        return ids.Count > 1 ? ids.Where(id => id != 0).ToArray() : ids.ToArray();
    }

    static int Scale(int color, int percent)
    {
        return ((color >> 16 & 0xFF) * percent / 100) << 16 | ((color >> 8 & 0xFF) * percent / 100) << 8 | (color & 0xFF) * percent / 100;
    }

    public static void ReleaseLeds(Hidpp hidpp) { hidpp.Call(hidpp.FeatureIndex(0x1300), 3, 0x00); }
}
