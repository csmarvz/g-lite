using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// What G-Lite keeps for the G515 RAPID TKL's analog switches (settings.txt, analog.<device>): whether its own settings run or the
// profile's, and its own, in 0.1 mm: every key's, and the keys with their own (KeyActuation, KeyDistance, by lighting id). Replaced,
// never changed in place, since the page reads it on its queue.
class AnalogSettings
{
    public bool Ours, RapidTrigger;
    public int Actuation = 20, Distance = 4;
    public Dictionary<int, int> KeyActuation = new Dictionary<int, int>(), KeyDistance = new Dictionary<int, int>();

    public AnalogSettings Clone()
    {
        var copy = (AnalogSettings)MemberwiseClone();
        copy.KeyActuation = new Dictionary<int, int>(KeyActuation);
        copy.KeyDistance = new Dictionary<int, int>(KeyDistance);
        return copy;
    }

    public bool PerKey { get { return KeyActuation.Count > 0 || KeyDistance.Count > 0; } }

    public int ActuationOf(int lightingId) { int value; return KeyActuation.TryGetValue(lightingId, out value) ? value : Actuation; }

    public int DistanceOf(int lightingId) { int value; return KeyDistance.TryGetValue(lightingId, out value) ? value : Distance; }

    // Every value from 0.1 mm to top: settings.txt takes up to 25.5 mm.
    public AnalogSettings Within(int top)
    {
        var within = Clone();
        within.Actuation = Math.Max(1, Math.Min(top, Actuation));
        within.Distance = Math.Max(1, Math.Min(top, Distance));
        within.KeyActuation = KeyActuation.ToDictionary(pair => pair.Key, pair => Math.Max(1, Math.Min(top, pair.Value)));
        within.KeyDistance = KeyDistance.ToDictionary(pair => pair.Key, pair => Math.Max(1, Math.Min(top, pair.Value)));
        return within;
    }

    // "<ours> <actuation> <rapid trigger> <distance>", then "<lighting id>:<actuation>:<distance>" for each key with its own, 0 for
    // every key's.
    public string ToText()
    {
        var text = (Ours ? "1" : "0") + " " + Actuation + " " + (RapidTrigger ? "1" : "0") + " " + Distance;
        foreach (int id in KeyActuation.Keys.Union(KeyDistance.Keys).OrderBy(id => id))
        {
            int actuation, distance;
            KeyActuation.TryGetValue(id, out actuation);
            KeyDistance.TryGetValue(id, out distance);
            text += " " + id + ":" + actuation + ":" + distance;
        }
        return text;
    }

    // Null for none or a text that isn't one.
    public static AnalogSettings FromText(string text)
    {
        if (text == null) return null;
        var parts = text.Split(' ');
        int actuation, distance;
        if (parts.Length < 4 || !int.TryParse(parts[1], out actuation) || !int.TryParse(parts[3], out distance)
            || actuation < 1 || actuation > 255 || distance < 1 || distance > 255)
            return null;
        var settings = new AnalogSettings { Ours = parts[0] == "1", Actuation = actuation, RapidTrigger = parts[2] == "1", Distance = distance };
        foreach (var part in parts.Skip(4))
        {
            var fields = part.Split(':');
            int id, keyActuation, keyDistance;
            if (fields.Length != 3 || !int.TryParse(fields[0], out id) || !int.TryParse(fields[1], out keyActuation)
                || !int.TryParse(fields[2], out keyDistance) || id < 0 || keyActuation < 0 || keyActuation > 255 || keyDistance < 0
                || keyDistance > 255)
                return null;
            if (keyActuation > 0) settings.KeyActuation[id] = keyActuation;
            if (keyDistance > 0) settings.KeyDistance[id] = keyDistance;
        }
        return settings;
    }
}

// What the running profile holds (docs/G515-RAPID.md, "Analog settings"): its actuation point (0x5B, or the most common value of the
// per-key file 0x5D names, which the keys follow), Rapid Trigger (0x5C) and its distance (the most common value of the file 0x5F
// names), and the profile itself, to tell whether a save would change it. KeyActuation and KeyDistance: the keys whose value in those
// files differs from the most common one, by lighting id.
class AnalogProfile
{
    public int Entry, Actuation, Distance;
    public bool RapidTrigger, PerKey, RapidFile;
    public byte[] Profile;
    public Dictionary<int, int> KeyActuation = new Dictionary<int, int>(), KeyDistance = new Dictionary<int, int>();
}

// The G515 RAPID TKL's analog switches (docs/G515-RAPID.md, "The Analog view"), from RigDeck's notes on the PRO X TKL RAPID and
// OpenLogi's G512 X 75 adapter (docs/research/keyboards.md): live through 0x1B08 fn 2 (Rapid Trigger's switch) and 0x8101's buffer
// (tag 0 the actuation points, tag 1 Rapid Trigger's distances), saved into the running profile's bytes 0x5B to 0x60. Reported working on one (#48).
static class Analog
{
    public const int ActuationAt = 0x5B, RapidTriggerAt = 0x5C, PerKeyAt = 0x5D, RapidFileAt = 0x5F;
    // The state's entry (0x8101 fn 6) while the keyboard runs FN+F5's Customizable Analog Profile, listed in no directory.
    public const int Customizable = 0xFD;
    // 2.5 mm, the G515 RAPID's 0x1B08 fn 0 byte 3, for a keyboard that doesn't answer.
    public const int DefaultTop = 25;
    // Where a profile that names no file finds Rapid Trigger's distance once saved on: the factory directory's entry 04 (0.4 mm on
    // every key), as the factory profiles name it.
    const int FactoryRapidFile = 0x0104;
    const int None = 0xFFFF;

    // The deepest actuation point, in 0.1 mm.
    public static int Top(Hidpp hidpp)
    {
        try
        {
            int top = hidpp.Call(hidpp.FeatureIndex(0x1B08), 0)[3];
            return top > 0 ? top : DefaultTop;
        }
        catch (HidppError) { return DefaultTop; }
    }

    // The analog keys: the indexes of the keyboard's 0x1B10 control list that hold a control (OpenLogi; the G515 RAPID's file 0F
    // lists exactly these 102).
    public static List<int> Keys(Hidpp hidpp)
    {
        var controls = GameModeKeys.Controls(hidpp);
        return Enumerable.Range(0, controls.Length).Where(index => controls[index] != 0).ToList();
    }

    // A control's lighting id (the key picture's), -1 for one G-Lite doesn't name.
    public static int LightingIdOf(int controlId)
    {
        int usage = GameModeKeys.ControlUsage(controlId);
        return usage == 0 ? -1 : GameModeKeys.LightingIdOf(usage);
    }

    // The analog keys' lighting ids: the keys the view lets pick.
    public static HashSet<int> KeyIds(Hidpp hidpp)
    {
        var controls = GameModeKeys.Controls(hidpp);
        return new HashSet<int>(Keys(hidpp).Select(index => LightingIdOf(controls[index])).Where(id => id >= 0));
    }

    // A 0x1B08 file or live tag: the count (BE16), then `<key> <value>` for each key.
    public static byte[] Tag(IList<int> keys, Func<int, int> valueOf)
    {
        var data = new List<byte> { (byte)(keys.Count >> 8), (byte)keys.Count };
        foreach (int key in keys) { data.Add((byte)key); data.Add((byte)valueOf(key)); }
        return data.ToArray();
    }

    public static byte[] Tag(IList<int> keys, int value) { return Tag(keys, key => value); }

    // fn 9's parameters for a staged tag: `1B 08 <tag> 02 00 <length BE16> <CRC32 BE>` (OpenLogi's golden from G HUB).
    public static byte[] Commit(int tag, byte[] data)
    {
        var commit = new byte[] { 0x1B, 0x08, (byte)tag, 0x02, 0x00, (byte)(data.Length >> 8), (byte)data.Length, 0, 0, 0, 0 };
        G515Profile.Put32(commit, 7, G515Profile.Crc32(data));
        return commit;
    }

    // Never fn 7, which writes the buffer to flash.
    public static void SendTag(Hidpp hidpp, int tag, byte[] data)
    {
        G515Profile.Stage(hidpp, data);
        hidpp.Call(hidpp.FeatureIndex(0x8101), 9, Commit(tag, data));
    }

    // G HUB's order: Rapid Trigger's switch, then the actuation points, then the distances (empty when off).
    // top: the deepest point the page read (Top), so a send needs no 0x1B08 fn 0.
    public static void SetLive(Hidpp hidpp, AnalogSettings settings, int top)
    {
        settings = settings.Within(top);
        var keys = Keys(hidpp);
        var controls = GameModeKeys.Controls(hidpp);
        hidpp.Call(hidpp.FeatureIndex(0x1B08), 2, (byte)(settings.RapidTrigger ? 1 : 0));
        SendTag(hidpp, 0, Tag(keys, key => settings.ActuationOf(LightingIdOf(controls[key]))));
        SendTag(hidpp, 1, settings.RapidTrigger ? Tag(keys, key => settings.DistanceOf(LightingIdOf(controls[key]))) : new byte[2]);
    }

    static int Named(byte[] profile, int at) { return profile[at] << 8 | profile[at + 1]; }

    public static AnalogProfile Read(Hidpp hidpp, G515Profile.RunningProfile running)
    {
        var profile = running.Profile;
        int perKey = Named(profile, PerKeyAt), rapidFile = Named(profile, RapidFileAt);
        var read = new AnalogProfile
        {
            Entry = running.Entry.Number, Profile = profile, Actuation = profile[ActuationAt], RapidTrigger = profile[RapidTriggerAt] != 0,
            PerKey = perKey != None, RapidFile = rapidFile != None, Distance = 4
        };
        var actuationFile = ReadNamed(hidpp, running.Directory, perKey);
        int value = MostCommon(actuationFile);
        if (value > 0) { read.Actuation = value; read.KeyActuation = Different(hidpp, actuationFile, value); }
        var distanceFile = ReadNamed(hidpp, running.Directory, rapidFile);
        value = MostCommon(distanceFile);
        if (value > 0) { read.Distance = value; read.KeyDistance = Different(hidpp, distanceFile, value); }
        return read;
    }

    // The keys of a 0x1B08 file whose value isn't common, by lighting id.
    static Dictionary<int, int> Different(Hidpp hidpp, byte[] file, int common)
    {
        var controls = GameModeKeys.Controls(hidpp);
        var different = new Dictionary<int, int>();
        int count = Math.Min(file[0] << 8 | file[1], (file.Length - 2) / 2);
        for (int i = 0; i < count; i++)
        {
            int index = file[2 + 2 * i], value = file[3 + 2 * i];
            int id = index < controls.Length ? LightingIdOf(controls[index]) : -1;
            if (value != common && value > 0 && id >= 0) different[id] = value;
        }
        return different;
    }

    // The 0x1B08 file a profile names: the high byte the directory (00 the user one, 01 the factory one), the low byte the entry's
    // number, looked up there (logirgb#2: the number isn't the file). Null when none or not listed.
    static byte[] ReadNamed(Hidpp hidpp, byte[] userDirectory, int named)
    {
        if (named == None || named >> 8 > 1) return null;
        bool factory = named >> 8 == 1;
        var directory = factory ? ReadFactoryDirectory(hidpp) : userDirectory;
        var entry = OnboardEntry.Read(directory).FirstOrDefault(candidate => candidate.Number == (named & 0xFF) && candidate.Feature == 0x1B08);
        if (entry == null) return null;
        return G515Profile.ReadFile(hidpp, (factory ? G515Profile.FactoryDirFile : 0) | entry.File, entry.Length);
    }

    // The factory directory at its entries' length (5 + 10 bytes an entry), without G515Profile.ReadDirectory's retry one byte longer,
    // which may go unanswered past the file's end.
    static byte[] ReadFactoryDirectory(Hidpp hidpp)
    {
        var head = G515Profile.ReadFile(hidpp, G515Profile.FactoryDirFile, 16);
        return head[4] < 2 || head[4] > 24 ? head : G515Profile.ReadFile(hidpp, G515Profile.FactoryDirFile, 5 + 10 * head[4]);
    }

    // The value most keys of a 0x1B08 file have; 0 for none.
    public static int MostCommon(byte[] file)
    {
        if (file == null || file.Length < 2) return 0;
        int count = Math.Min(file[0] << 8 | file[1], (file.Length - 2) / 2);
        if (count == 0) return 0;
        return Enumerable.Range(0, count).Select(i => file[3 + 2 * i]).GroupBy(value => value)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key;
    }

    // The profile with the actuation point at 0x5B and Rapid Trigger at 0x5C; a per-key file at 0x5D no longer named (the file and its
    // entry stay), so every key follows 0x5B; Rapid Trigger saved on with no file at 0x5F pointed at the factory one. All else as read.
    public static byte[] Build(byte[] profile, AnalogSettings settings)
    {
        var built = (byte[])profile.Clone();
        built[ActuationAt] = (byte)settings.Actuation;
        built[RapidTriggerAt] = (byte)(settings.RapidTrigger ? 1 : 0);
        if (Named(profile, PerKeyAt) != None) built[PerKeyAt] = built[PerKeyAt + 1] = 0xFF;
        if (settings.RapidTrigger && Named(profile, RapidFileAt) == None)
        {
            built[RapidFileAt] = FactoryRapidFile >> 8;
            built[RapidFileAt + 1] = FactoryRapidFile & 0xFF;
        }
        return built;
    }

    public static string Millimetres(int tenths) { return (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " mm"; }
}

// The keyboard screen's Analog view (the G515 RAPID TKL): a picture of the keys tinted by their actuation point, where keys are
// picked to give them their own values, and the rows. The page sends and saves; this keeps the settings in settings.txt once a change
// is final, and says when they change.
sealed class AnalogSection
{
    const int NotePadding = 14;
    readonly DevicePage page;
    readonly string settingKey;
    readonly KeyPicture picture;
    readonly Label heading;
    readonly RoundedBox box;
    readonly RowText sourceRow, keysRow, actuationRow, rapidRow, distanceRow;
    readonly SegmentedPicker source;
    readonly FlatButton resetKeys;
    readonly Slider actuation, distance;
    readonly Label actuationValue, distanceValue;
    readonly Toggle rapid;
    readonly int rowsTop;
    // The keys picked on the picture (lighting ids), whose own values the sliders set, which show the last key picked's (lastPicked);
    // analogKeys, the keys that can be picked.
    readonly HashSet<int> picked = new HashSet<int>();
    int lastPicked = -1;
    HashSet<int> analogKeys = new HashSet<int>();
    volatile AnalogSettings settings;
    AnalogProfile profile;
    int top;
    bool customizable, showing, editable;

    // Profile's or G-Lite's picked.
    public event Action SourceChanged;
    // A value changed while G-Lite's run, or a slider let go; sliding: the slider is still dragged (the page sends once it's let go).
    public event Action<bool> ValuesChanged;
    public event Action HeightChanged;

    public AnalogSection(DevicePage page, Control sheet, KeyLayout layout, string setting, int pictureTop, int pictureHeight)
    {
        this.page = page;
        settingKey = setting;
        settings = AnalogSettings.FromText(global::Settings.Get(settingKey)) ?? new AnalogSettings();
        picture = Ui.Add(page, new KeyPicture(layout) { Picking = true, AccessibleName = "Actuation points" }, 20, pictureTop, Rows.Width,
            pictureHeight);
        picture.CanPick = id => editable && analogKeys.Contains(id);
        picture.IdPicked += id => { if (!picked.Remove(id)) { picked.Add(id); lastPicked = id; } Show(); };
        picture.Visible = false;
        const string note = "Experimental. Sent live: the keyboard keeps them until it switches profiles or powers off, and G-Lite sends"
            + " them again when it connects and after each switch (FN+F2 to F4). Click keys on the picture to give them their own values,"
            + " live only for now: Save writes every key's into the profile that runs, so they stay without G-Lite. The Customizable"
            + " Analog Profile (FN+F5) keeps its own.";
        int sectionTop = 0;
        rowsTop = Rows.NoteHeight(note) + 2 * NotePadding;
        box = Rows.Section(sheet, "Analog switches", ref sectionTop, new RoundedBox(), rowsTop + 5 * Ui.RowHeight, out heading);
        Rows.Note(box, NotePadding, note);
        int y = rowsTop;
        sourceRow = Rows.Row(box, y, "Settings from", "");
        source = Rows.Picker(box, y, "Settings from", new[] { "Profile's", "G-Lite's" });
        source.Picked += index => SetOurs(index == 1);
        y += Ui.RowHeight;
        keysRow = Rows.Row(box, y, "Keys", "");
        resetKeys = Rows.Button(box, y, "Reset", "Reset the keys' own values");
        resetKeys.Click += (s, e) => ResetKeys();
        y += Ui.RowHeight;
        actuationRow = Rows.Row(box, y, "Actuation point", "How far a key goes down before it types");
        actuation = Rows.Slider(box, y, "Actuation point", out actuationValue);
        actuation.Changed += (s, e) => Change(copy =>
        {
            if (picked.Count == 0) copy.Actuation = actuation.Value;
            else SetOwn(copy.KeyActuation, copy.Actuation, actuation.Value);
        }, actuation.Dragging);
        actuation.Released += (s, e) => Change(copy => { }, false);
        y += Ui.RowHeight;
        rapidRow = Rows.Row(box, y, "Rapid Trigger", "A key resets as soon as it rises, and fires again as soon as it goes down");
        rapid = Rows.Toggle(box, y, "Rapid Trigger");
        rapid.Changed += () => Change(copy => copy.RapidTrigger = rapid.Checked, false);
        y += Ui.RowHeight;
        distanceRow = Rows.Row(box, y, "Distance", "How far a key moves before it resets or fires again");
        distance = Rows.Slider(box, y, "Distance", out distanceValue);
        distance.Changed += (s, e) => Change(copy =>
        {
            if (picked.Count == 0) copy.Distance = distance.Value;
            else SetOwn(copy.KeyDistance, copy.Distance, distance.Value);
        }, distance.Dragging);
        distance.Released += (s, e) => Change(copy => { }, false);
        actuation.ZeroWhenOff = distance.ZeroWhenOff = false;
        SetTop(Analog.DefaultTop);
        settings = settings.Within(top);
    }

    public AnalogSettings Settings { get { return settings; } }

    // In design units.
    public int Height { get; private set; }

    public bool Shown { set { heading.Visible = box.Visible = picture.Visible = value; } }

    public void SetLayout(KeyLayout layout) { picture.SetModel(layout); }

    void SetTop(int deepest)
    {
        top = Math.Max(1, deepest);
        foreach (var slider in new[] { actuation, distance })
        {
            slider.Max = top;
            slider.Stops = Enumerable.Range(1, top).ToArray();
        }
    }

    // Into settings.txt, when they differ from what it holds.
    void Keep()
    {
        string text = settings.ToText();
        if (text != global::Settings.Get(settingKey)) global::Settings.Set(settingKey, text);
    }

    // The picked keys' own value; one equal to every key's is dropped.
    void SetOwn(Dictionary<int, int> own, int every, int value)
    {
        foreach (int id in picked)
            if (value == every) own.Remove(id);
            else own[id] = value;
    }

    // The picked keys back to every key's values, and unpicked; with none picked, every key.
    void ResetKeys()
    {
        var keys = picked.Count > 0 ? picked.ToList() : settings.KeyActuation.Keys.Union(settings.KeyDistance.Keys).ToList();
        picked.Clear();
        Change(copy => { foreach (int id in keys) { copy.KeyActuation.Remove(id); copy.KeyDistance.Remove(id); } }, false);
        Show();
    }

    // G-Lite's start from what the profile holds the first time they're picked; from 2.0 mm if it isn't read yet.
    void SetOurs(bool ours)
    {
        if (showing || ours == settings.Ours) return;
        var changed = settings.Clone();
        changed.Ours = ours;
        if (ours && global::Settings.Get(settingKey) == "" && profile != null)
        {
            changed.Actuation = profile.Actuation;
            changed.RapidTrigger = profile.RapidTrigger;
            changed.Distance = profile.Distance;
            changed.KeyActuation = new Dictionary<int, int>(profile.KeyActuation);
            changed.KeyDistance = new Dictionary<int, int>(profile.KeyDistance);
        }
        picked.Clear();
        settings = changed.Within(top);
        Keep();
        Show();
        if (SourceChanged != null) SourceChanged();
    }

    // Kept once final (not while dragged); a slider let go with nothing changed still says so, and the page sends only a change.
    void Change(Action<AnalogSettings> set, bool sliding)
    {
        if (showing) return;
        var changed = settings.Clone();
        set(changed);
        bool same = changed.ToText() == settings.ToText();
        settings = changed;
        if (!sliding) Keep();
        if (!same) Show();
        if (ValuesChanged != null && (!same || !sliding)) ValuesChanged(sliding);
    }

    // read: the running profile's (null when not read, or on FN+F5); deepest: the deepest point; onCustomizable: FN+F5 runs; keyIds:
    // the analog keys' lighting ids (null to keep those known).
    public void Show(AnalogProfile read, int deepest, bool onCustomizable, HashSet<int> keyIds)
    {
        profile = read;
        customizable = onCustomizable;
        if (keyIds != null) analogKeys = keyIds;
        if (deepest != top)
        {
            SetTop(deepest);
            settings = settings.Within(top);
        }
        Show();
    }

    static string Count(int keys) { return keys == 1 ? "1 key" : keys + " keys"; }

    void Show()
    {
        showing = true;
        var current = settings;
        bool ours = current.Ours;
        editable = ours && !customizable;
        if (!editable) picked.Clear();
        bool known = ours || profile != null;
        // Every key's values and the keys' own, G-Lite's or the profile's; the sliders show the last picked key's.
        int everyActuation = ours ? current.Actuation : profile != null ? profile.Actuation : 0;
        int everyDistance = ours ? current.Distance : profile != null ? profile.Distance : 0;
        bool shownRapid = ours ? current.RapidTrigger : profile != null && profile.RapidTrigger;
        var ownActuation = ours ? current.KeyActuation : profile != null ? profile.KeyActuation : new Dictionary<int, int>();
        var ownDistance = ours ? current.KeyDistance : profile != null ? profile.KeyDistance : new Dictionary<int, int>();
        int first = picked.Contains(lastPicked) ? lastPicked : picked.Count > 0 ? picked.Min() : -1;
        int shownActuation = ownActuation.ContainsKey(first) ? ownActuation[first] : everyActuation;
        int shownDistance = ownDistance.ContainsKey(first) ? ownDistance[first] : everyDistance;
        var own = new HashSet<int>(ownActuation.Keys.Union(ownDistance.Keys));
        source.Index = ours ? 1 : 0;
        source.Invalidate();
        sourceRow.Hint.Text = customizable ? "FN+F5 runs its own: G-Lite's don't apply there"
            : ours ? "Sent by G-Lite" : profile != null ? "What the running profile holds" : "";
        keysRow.Hint.Text = picked.Count > 0 ? Count(picked.Count) + " picked: the rows below set their own values"
            : editable ? "Click keys on the picture to give them their own values"
            : own.Count > 0 ? Count(own.Count) + " with their own values, outlined" : "";
        resetKeys.Text = picked.Count > 0 ? "Every key's" : "Reset all";
        resetKeys.Visible = editable && (picked.Count > 0 ? picked.Any(own.Contains) : own.Count > 0);
        actuation.Enabled = distance.Enabled = rapid.Enabled = editable;
        if (!actuation.Capture) actuation.Value = Math.Max(1, Math.Min(top, shownActuation));
        if (!distance.Capture) distance.Value = Math.Max(1, Math.Min(top, shownDistance));
        actuationValue.Text = known && shownActuation > 0 ? Analog.Millimetres(shownActuation) : "";
        distanceValue.Text = known && shownDistance > 0 ? Analog.Millimetres(shownDistance) : "";
        actuationRow.Hint.Text = picked.Count > 0 ? "The picked keys' own point"
            : !ours && profile != null && profile.PerKey ? "Most keys: the profile sets each key's (from G HUB)"
            : own.Count > 0 ? "Every other key: how far it goes down before it types" : "How far a key goes down before it types";
        // A save points the profile at a file G-Lite doesn't write yet: its own, else the factory's 0.4 mm.
        distanceRow.Hint.Text = picked.Count > 0 ? "The picked keys' own distance"
            : ours && profile != null ? "Live; a save keeps " + Analog.Millimetres(profile.RapidFile ? profile.Distance : 4) + " for now"
            : "How far a key moves before it resets or fires again";
        rapid.Checked = shownRapid;
        keysRow.Enable(known);
        actuationRow.Enable(editable);
        rapidRow.Enable(editable);
        distanceRow.Enable(editable);
        actuation.Invalidate();
        distance.Invalidate();
        // Distance only while Rapid Trigger is on.
        distanceRow.Title.Visible = distance.Visible = distanceValue.Visible = shownRapid;
        int boxHeight = rowsTop + (shownRapid ? 5 : 4) * Ui.RowHeight;
        box.Height = page.Scaled(boxHeight);
        Height = Rows.TitleGap + boxHeight + Rows.SectionGap;
        // Keys tinted by their actuation point: shallow in the accent colour, deep near the keys' own; a key with its own value shows it.
        Func<int, int> pointOf = id => ownActuation.ContainsKey(id) ? ownActuation[id] : everyActuation;
        picture.Tint = known && everyActuation > 0 ? id => (System.Drawing.Color?)Tint(pointOf(id)) : (Func<int, System.Drawing.Color?>)null;
        picture.Label = (id, name) => ownActuation.ContainsKey(id) ? (ownActuation[id] / 10.0).ToString("0.0", CultureInfo.InvariantCulture) : name;
        picture.MarkedIds = own;
        picture.PickedIds = new HashSet<int>(picked);
        picture.Invalidate();
        box.Invalidate(true);
        showing = false;
        if (HeightChanged != null) HeightChanged();
    }

    System.Drawing.Color Tint(int point)
    {
        double shallow = top > 1 ? 1 - (double)(point - 1) / (top - 1) : 0;
        return Ui.Mix(Theme.KeyOff, Theme.Accent, 0.15 + 0.85 * shallow);
    }
}
