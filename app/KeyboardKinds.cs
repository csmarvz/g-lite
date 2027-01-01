using System.Linq;

class KeyboardKinds
{
    public KeyLayout Keys;
    KeyLayout iso;
    bool isoBuilt;
    public KeyLayout Iso { get { if (!isoBuilt) { iso = Keys.Iso(); isoBuilt = true; } return iso; } }
    public string Prefix;
    public bool Saves, Profile, Guessed;
    // The G815 is wired: its profiles hold 0 for both idle times, and G HUB writes the power-save records as copies of the others.
    public bool NoIdleTimes;
    // Live lighting, saved into the 0x8101 profile the keyboard runs (G515Profile.ReadRunning), whose profiles are RunningLength
    // bytes: the G515 RAPID TKL, the G515's layout with its analog settings after it (docs/G515-RAPID.md), wired, with no idle times;
    // the PRO X TKL RAPID, whose profiles have the same length and analog bytes (its light records unseen, no report yet); and the
    // G915 X, the G515's layout itself, with its idle times (docs/G915X.md).
    public bool SavesRunningProfile;
    public int RunningLength;
    // The lighting taken with 0x8071 alone, never 0x8101 host mode: the RAPID keyboards (KeyboardPage.HostMode).
    public bool NoHostMode;
    // The Analog view, with 0x1B08 and 0x8101: the actuation point and Rapid Trigger (Analog), live and saved into the running profile
    // on the RAPID keyboards (docs/G515-RAPID.md), live only and kept by G-Lite on the G512 X (docs/G512X.md).
    public bool AnalogSwitches;
    // The G815 runs a profile written again only after leaving onboard mode and coming back (G915Lighting.Store).
    public bool ReloadThroughHostMode;
    // The brightness levels 0x8040 keeps; any other value drops to the one below (the G815, tried on a real keyboard; the PRO X TKL
    // and G715, by other projects). Null for any.
    public int[] BrightnessLevels;
    // The names of the keys whose bindings the profile holds first (G1-G5); null when G-Lite doesn't edit them.
    public string[] GKeys;
    // The G keys come from a layout seen in one report (the G915 TKL's F1-F12), inferred (the G915's G1-G5, as the G815's) or from
    // other projects' notes (the PRO X TKL's and G715's F1-F12), so they're shown only when 0x8100 counts exactly ButtonSlots, and the view
    // says it's experimental.
    public bool GKeysExperimental;
    // The 0x8100 profile's format: 4, or 5 on the PRO X TKL (#74) and the G715, which have no M keys. Format 5's layout comes from
    // other projects (docs/research/keyboards.md), so its save is experimental.
    public int ProfileFormat = 4;
    public int ButtonSlots { get { return GKeys.Length + (ProfileFormat == 4 ? 3 : 0); } }
    // Off on the PRO X TKL, where nobody has shown a G-Shift layer saved.
    public bool GShift = true;
    // The report rate, in the profile's first byte: the keyboard refuses it live (0x8060) while it runs its profile.
    public bool SavesReportRate { get { return Profile && ProfileFormat == 5; } }
    // The G keys take macros made in G-Lite (docs/macros-plan.md, step 5): the G815, whose macros G HUB placed as a mouse's, tried on a
    // real one (2026-12-15); the G915, its profiles laid out the same, experimental (said in the README and on the site). Not yet the
    // G915 TKL: its entries 2 bytes apart need a report first.
    public bool SavesMacros;
    // The key bindings and macros are 0x8101 files, a key a slot by its 0x1B10 control index, as G HUB writes them on the G515
    // (G515KeyFiles.StoreKeys, docs/G515.md). Shown when the keyboard has 0x1B05, 0x1B10 and 0x8101.
    public bool KeyFiles;
    // Whether the Game view can set the Game mode key's list of keys: through 0x4522, tried on the G815, and experimental on the G915s,
    // which have 0x4522 but where OpenGHub saw it change nothing; through 0x4523 (GameModeKeys.Bitmap), tried on the G515, and
    // experimental on the G915 X and the G512 X 75, whose reports list the same 0x4523 and 0x1B10 versions.
    public GameModeSupport GameMode;
    // Wave 0x04 also goes up (direction 7) and down (2) on the G815, and 0 cycles through every direction; 4, 5, 9 and 10 change
    // nothing (tried on a real keyboard). The G915s wait for a try on a real one.
    public bool VerticalWave;
    // An Intensity slider for the effects that have one (0x8071's intensity byte; 0 shows as 100 on the G815). It doesn't make finer
    // brightness steps: tried as the level above with the intensity lowered, 60% looked darker than 50% (on a real G815).
    public bool Intensity;
    public int[] Bar;
    // The G316 X 98's light bar, left to right (OnlyTegra/G316X, from purrk0t's SignalRGB plugin, tried on a real one). The G316 X 75's
    // is taken to be the same: a guess (docs/G316X.md).
    public static readonly int[] G316XBar = Enumerable.Range(0xA0, 20).Concat(Enumerable.Range(0xD4, 10)).ToArray();

    public static string File(string name)
    {
        name = name.ToUpper();
        bool small = name.Contains("TKL");
        return name.Contains("G915 X") ? (small ? "g915-x-tkl.json" : "g915-x.json")
            : name.Contains("G316 X 75") ? "g316-x-75.json"
            : name.Contains("G316 X 98") ? "g316-x-98.json"
            : name.Contains(" 60") ? "g-60.json"
            : name.Contains(" 75") ? "g512-x-75.json"
            : name.Contains(" 98") ? "g-full.json"
            : "g515-tkl.json";
    }

    public static KeyboardKinds For(FoundDevice found)
    {
        string file = File(found.Name);
        var keys = LoadLayout(file, found.ShortName);
        // The G515's top strip and the G512 X 75's knobs are theirs: a keyboard that borrows the picture shows neither.
        if (file == "g515-tkl.json")
        {
            keys.Rows = keys.Rows.Skip(2).ToArray();
            keys.Ids = keys.Ids.Skip(2).ToArray();
        }
        if (file == "g512-x-75.json")
        {
            keys.Rows = keys.Rows.Take(7).ToArray();
            keys.Ids = keys.Ids.Take(7).ToArray();
            keys.Rows[0] = keys.Rows[0].Substring(0, keys.Rows[0].IndexOf("|_.4|Knob"));
            keys.Ids[0] = keys.Ids[0].Replace(" -- --", "");
        }
        if (file == "g515-tkl.json" || file == "g512-x-75.json") keys.Shaped = null;
        // The G915 X's pictures come from projects that lit every id on the keyboard (docs/G915X.md), so they aren't a guess, and the
        // G515 RAPID TKL's keys are the G515's (wentyss/signalrgb-logitech-g515-rapid-tkl maps its 87 keys to the same ids).
        bool known = file.StartsWith("g915-x");
        string upper = found.Name.ToUpper();
        // Not the PRO X2 RAPID, which has 0x8102 instead.
        bool rapid = upper.Contains("RAPID") && found.Has(0x8101);
        // The G915 X's save is the RAPID's with the G515's profile length: untried on a real one.
        bool g915x = known && found.Has(0x8101);
        // The PRO X TKL LIGHTSPEED, one 0x8100 profile; the RAPID has 0x8101 instead.
        bool proTkl = upper.Contains("PRO X TKL") && found.Has(0x8100) && !found.Has(0x8101);
        bool g715 = upper.Contains("G715") && found.Has(0x8100) && !found.Has(0x8101), format5 = proTkl || g715;
        return new KeyboardKinds
        {
            Keys = keys, Prefix = "profile." + found.SettingsKey + ".", Guessed = !known && !rapid && file != "g316-x-98.json",
            Bar = file.StartsWith("g316-x") ? G316XBar : null,
            SavesRunningProfile = rapid || g915x, NoIdleTimes = rapid, NoHostMode = rapid,
            AnalogSwitches = rapid || upper.Contains("G512 X"),
            RunningLength = rapid ? G515Profile.RapidLength : G515Profile.G515Length,
            Profile = format5, ProfileFormat = format5 ? 5 : 4, GShift = !proTkl, GKeys = format5 ? G915Tkl.GKeys : null, GKeysExperimental = format5,
            BrightnessLevels = format5 ? G815.BrightnessLevels : null,
            GameMode = known ? GameModeSupport.Experimental : GameModeSupport.None
        };
    }

    static KeyLayout LoadLayout(string file, string name)
    {
        var model = KeyLayout.Load(file);
        model.Name = name;
        return model;
    }

    public static readonly KeyboardKinds
        G515 = new KeyboardKinds
        {
            Keys = KeyLayout.Load("g515-tkl.json"), Prefix = "profile.g515.", Saves = true, GameMode = GameModeSupport.Tested,
            KeyFiles = true, SavesMacros = true
        },
        G915Tkl = new KeyboardKinds
        {
            Keys = KeyLayout.Load("g915-tkl.json"), Prefix = "profile.g915.", Profile = true, GameMode = GameModeSupport.Experimental,
            GKeys = new[] { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" }, GKeysExperimental = true
        },
        G915 = new KeyboardKinds
        {
            Keys = KeyLayout.Load("g915.json"), Prefix = "profile.g915.", Profile = true, GameMode = GameModeSupport.Experimental,
            GKeys = new[] { "G1", "G2", "G3", "G4", "G5" }, GKeysExperimental = true, SavesMacros = true
        },
        G815 = new KeyboardKinds { Keys = KeyLayout.Load("g815.json"), Prefix = "profile.g815.", Profile = true, NoIdleTimes = true,
            ReloadThroughHostMode = true, BrightnessLevels = new[] { 0, 12, 25, 50, 100 },
            GKeys = new[] { "G1", "G2", "G3", "G4", "G5" }, GameMode = GameModeSupport.Tested, VerticalWave = true,
            Intensity = true, SavesMacros = true },
        G512X = new KeyboardKinds
        {
            Keys = KeyLayout.Load("g512-x-75.json"), Prefix = "profile.g512x.", Bar = Enumerable.Range(0xA0, 33).ToArray(),
            GameMode = GameModeSupport.Experimental, AnalogSwitches = true
        };
}

enum GameModeSupport { None, Tested, Experimental }
