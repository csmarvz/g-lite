using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// What G-Lite keeps for the G515 RAPID TKL's analog switches (settings.txt, analog.<device>): whether its own settings run or the
// profile's, and its own, in 0.1 mm. Replaced, never changed in place, since the page reads it on its queue.
class AnalogSettings
{
    public bool Ours, RapidTrigger;
    public int Actuation = 20, Distance = 4;

    public AnalogSettings Clone() { return (AnalogSettings)MemberwiseClone(); }

    public string ToText()
    {
        return (Ours ? "1" : "0") + " " + Actuation + " " + (RapidTrigger ? "1" : "0") + " " + Distance;
    }

    // Null for none or a text that isn't one.
    public static AnalogSettings FromText(string text)
    {
        if (text == null) return null;
        var parts = text.Split(' ');
        int actuation, distance;
        if (parts.Length != 4 || !int.TryParse(parts[1], out actuation) || !int.TryParse(parts[3], out distance)
            || actuation < 1 || actuation > 255 || distance < 1 || distance > 255)
            return null;
        return new AnalogSettings { Ours = parts[0] == "1", Actuation = actuation, RapidTrigger = parts[2] == "1", Distance = distance };
    }
}

// What the running profile holds (docs/G515-RAPID.md, "Analog settings"): its actuation point (0x5B, or the most common value of the
// per-key file 0x5D names, which the keys follow), Rapid Trigger (0x5C) and its distance (the most common value of the file 0x5F
// names), and the profile itself, to tell whether a save would change it.
class AnalogProfile
{
    public int Entry, Actuation, Distance;
    public bool RapidTrigger, PerKey, RapidFile;
    public byte[] Profile;
}

// The G515 RAPID TKL's analog switches (docs/G515-RAPID.md, "The Analog view"), from RigDeck's notes on the PRO X TKL RAPID and
// OpenLogi's G512 X 75 adapter (docs/research/keyboards.md): live through 0x1B08 fn 2 (Rapid Trigger's switch) and 0x8101's buffer
// (tag 0 the actuation points, tag 1 Rapid Trigger's distances), saved into the running profile's bytes 0x5B to 0x60. Untried on one.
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

    // A 0x1B08 file or live tag: the count (BE16), then `<key> <value>` for each key.
    public static byte[] Tag(IList<int> keys, int value)
    {
        var data = new List<byte> { (byte)(keys.Count >> 8), (byte)keys.Count };
        foreach (int key in keys) { data.Add((byte)key); data.Add((byte)value); }
        return data.ToArray();
    }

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
    public static void SetLive(Hidpp hidpp, AnalogSettings settings)
    {
        var keys = Keys(hidpp);
        hidpp.Call(hidpp.FeatureIndex(0x1B08), 2, (byte)(settings.RapidTrigger ? 1 : 0));
        SendTag(hidpp, 0, Tag(keys, settings.Actuation));
        SendTag(hidpp, 1, settings.RapidTrigger ? Tag(keys, settings.Distance) : new byte[2]);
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
        int value = MostCommon(ReadNamed(hidpp, running.Directory, perKey));
        if (value > 0) read.Actuation = value;
        value = MostCommon(ReadNamed(hidpp, running.Directory, rapidFile));
        if (value > 0) read.Distance = value;
        return read;
    }

    // The 0x1B08 file a profile names: the high byte the directory (00 the user one, 01 the factory one), the low byte the entry's
    // number, looked up there (logirgb#2: the number isn't the file). Null when none or not listed.
    static byte[] ReadNamed(Hidpp hidpp, byte[] userDirectory, int named)
    {
        if (named == None || named >> 8 > 1) return null;
        bool factory = named >> 8 == 1;
        var directory = factory ? G515Profile.ReadDirectory(hidpp, G515Profile.FactoryDirFile) : userDirectory;
        var entry = OnboardEntry.Read(directory).FirstOrDefault(candidate => candidate.Number == (named & 0xFF) && candidate.Feature == 0x1B08);
        if (entry == null) return null;
        return G515Profile.ReadFile(hidpp, (factory ? G515Profile.FactoryDirFile : 0) | entry.File, entry.Length);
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

    // Into the profile that runs, through the lighting save's path (ReadRunning, a backup, StoreRunning: the profile, its entry's
    // CRC32 and the directory's, then fn 9). Not on FN+F5, whose profile no directory lists. Returns the profile written.
    public static byte[] Save(Hidpp hidpp, int expected, AnalogSettings settings, Action<G515Profile.RunningProfile> backup)
    {
        if (KeyboardCalls.RunningFile(hidpp) == Customizable)
            throw new RefusedException("The keyboard runs FN+F5's Customizable Analog Profile, which G-Lite doesn't save to");
        var running = G515Profile.ReadRunning(hidpp, expected, G515Profile.RapidLength);
        backup(running);
        var built = Build(running.Profile, settings);
        G515Profile.StoreRunning(hidpp, running, built);
        return built;
    }

    public static string Millimetres(int tenths) { return (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " mm"; }
}

// The keyboard screen's Analog view (the G515 RAPID TKL): a picture of the keys tinted by their actuation point, and the rows. The
// page sends and saves; this keeps the settings in settings.txt and says when they change.
sealed class AnalogSection
{
    const int NotePadding = 14;
    readonly DevicePage page;
    readonly string settingKey;
    readonly KeyPicture picture;
    readonly Label heading;
    readonly RoundedBox box;
    readonly RowText sourceRow, actuationRow, rapidRow, distanceRow;
    readonly SegmentedPicker source;
    readonly Slider actuation, distance;
    readonly Label actuationValue, distanceValue;
    readonly Toggle rapid;
    // A question before a save (Ask), under the rows, with its two buttons; asked: what Save anyway does, null when none.
    readonly Label question;
    readonly FlatButton confirm, cancel;
    Action asked;
    readonly int rowsTop;
    volatile AnalogSettings settings;
    AnalogProfile profile;
    int top = Analog.DefaultTop;
    bool customizable, showing;

    // Profile's or G-Lite's picked.
    public event Action SourceChanged;
    // A value changed while G-Lite's run; sliding: the slider is dragged (the page sends once it's let go).
    public event Action<bool> ValuesChanged;
    public event Action HeightChanged;

    public AnalogSection(DevicePage page, Control sheet, KeyLayout layout, string setting, int pictureTop, int pictureHeight)
    {
        this.page = page;
        settingKey = setting;
        settings = AnalogSettings.FromText(global::Settings.Get(settingKey)) ?? new AnalogSettings();
        picture = Ui.Add(page, new KeyPicture(layout) { Picking = true, AccessibleName = "Actuation points" }, 20, pictureTop, Rows.Width,
            pictureHeight);
        picture.Visible = false;
        const string note = "Experimental, not tried on this keyboard yet. Set live while G-Lite runs, and sent again when the keyboard"
            + " connects and after each profile switch (FN+F2 to F4). Save writes them into the profile that runs, so they work without"
            + " G-Lite. The Customizable Analog Profile (FN+F5) keeps its own.";
        int sectionTop = 0, noteHeight = Rows.NoteHeight(note) + 2 * NotePadding;
        rowsTop = noteHeight;
        box = Rows.Section(sheet, "Analog switches", ref sectionTop, new RoundedBox(), noteHeight + 4 * Ui.RowHeight, out heading);
        Rows.Note(box, NotePadding, note);
        int y = rowsTop;
        sourceRow = Rows.Row(box, y, "Settings from", "");
        source = Rows.Picker(box, y, "Settings from", new[] { "Profile's", "G-Lite's" });
        source.Picked += index => SetOurs(index == 1);
        y += Ui.RowHeight;
        actuationRow = Rows.Row(box, y, "Actuation point", "How far a key goes down before it types");
        actuation = Rows.Slider(box, y, "Actuation point", out actuationValue);
        actuation.ZeroWhenOff = false;
        actuation.Changed += (s, e) => { if (!showing) Change(copy => copy.Actuation = actuation.Value, actuation.Dragging); };
        actuation.Released += (s, e) => { if (!showing && ValuesChanged != null) ValuesChanged(false); };
        y += Ui.RowHeight;
        rapidRow = Rows.Row(box, y, "Rapid Trigger", "A key resets as soon as it rises, and fires again as soon as it goes down");
        rapid = Rows.Toggle(box, y, "Rapid Trigger");
        rapid.Changed += () => { if (!showing) Change(copy => copy.RapidTrigger = rapid.Checked, false); };
        y += Ui.RowHeight;
        distanceRow = Rows.Row(box, y, "Distance", "How far a key moves before it resets or fires again");
        distance = Rows.Slider(box, y, "Distance", out distanceValue);
        distance.ZeroWhenOff = false;
        distance.Changed += (s, e) => { if (!showing) Change(copy => copy.Distance = distance.Value, distance.Dragging); };
        distance.Released += (s, e) => { if (!showing && ValuesChanged != null) ValuesChanged(false); };
        question = Rows.Note(box, 0, "");
        question.ForeColor = Theme.Text;
        Ui.Style(question, () => question.ForeColor = Theme.Text);
        confirm = Rows.Button(box, 0, "Save anyway", "Save anyway");
        cancel = Ui.Add(box, new FlatButton { Text = "Cancel", AccessibleName = "Cancel the save" },
            Rows.Width - Rows.Inset - 2 * Rows.ButtonWidth - 8, 0, Rows.ButtonWidth, Rows.ControlHeight);
        confirm.Style = ButtonStyle.Primary;
        confirm.Click += (s, e) => { var action = asked; Ask(null, null); if (action != null) action(); };
        cancel.Click += (s, e) => Ask(null, null);
        question.Visible = confirm.Visible = cancel.Visible = false;
    }

    // Shows text and Save anyway, which runs yes; null for neither.
    public void Ask(string text, Action yes)
    {
        asked = yes;
        question.Text = text ?? "";
        Show();
        // Focused, the button scrolls into view (ScrollPanel).
        if (yes != null) confirm.Focus();
    }

    public AnalogSettings Settings { get { return settings; } }

    // In design units.
    public int Height { get; private set; }

    public bool Shown { set { heading.Visible = box.Visible = picture.Visible = value; } }

    public void SetLayout(KeyLayout layout) { picture.SetModel(layout); }

    void Keep(AnalogSettings changed)
    {
        settings = changed;
        global::Settings.Set(settingKey, changed.ToText());
    }

    // G-Lite's start from what the profile holds the first time they're picked.
    void SetOurs(bool ours)
    {
        if (showing || ours == settings.Ours) return;
        asked = null;
        var changed = settings.Clone();
        changed.Ours = ours;
        if (ours && global::Settings.Get(settingKey) == "" && profile != null)
        {
            changed.Actuation = Math.Min(top, profile.Actuation);
            changed.RapidTrigger = profile.RapidTrigger;
            changed.Distance = Math.Min(top, profile.Distance);
        }
        Keep(changed);
        Show();
        if (SourceChanged != null) SourceChanged();
    }

    void Change(Action<AnalogSettings> set, bool sliding)
    {
        asked = null;
        var changed = settings.Clone();
        set(changed);
        Keep(changed);
        Show();
        if (ValuesChanged != null) ValuesChanged(sliding);
    }

    // read: the running profile's (null when not read, or on FN+F5); top: the deepest point; onCustomizable: FN+F5 runs.
    public void Show(AnalogProfile read, int deepest, bool onCustomizable)
    {
        // A question about another profile, or none, goes.
        if (read != profile && (read == null || profile == null || read.Entry != profile.Entry)) asked = null;
        profile = read;
        top = deepest;
        customizable = onCustomizable;
        Show();
    }

    void Show()
    {
        showing = true;
        var current = settings;
        bool ours = current.Ours, editable = ours && !customizable;
        bool known = ours || profile != null;
        int shownActuation = ours ? current.Actuation : profile != null ? profile.Actuation : 0;
        bool shownRapid = ours ? current.RapidTrigger : profile != null && profile.RapidTrigger;
        int shownDistance = ours ? current.Distance : profile != null ? profile.Distance : 0;
        source.Index = ours ? 1 : 0;
        source.Invalidate();
        sourceRow.Hint.Text = customizable ? "FN+F5 runs its own: G-Lite's don't apply there"
            : ours ? "Sent by G-Lite" : profile != null ? "What the running profile holds" : "";
        foreach (var slider in new[] { actuation, distance })
        {
            slider.Max = Math.Max(1, top);
            slider.Stops = Enumerable.Range(1, Math.Max(1, top)).ToArray();
            slider.Enabled = editable;
        }
        if (!actuation.Capture) actuation.Value = Math.Max(1, Math.Min(top, shownActuation));
        if (!distance.Capture) distance.Value = Math.Max(1, Math.Min(top, shownDistance));
        actuationValue.Text = known && shownActuation > 0 ? Analog.Millimetres(shownActuation) : "";
        distanceValue.Text = known && shownDistance > 0 ? Analog.Millimetres(shownDistance) : "";
        actuationRow.Hint.Text = !ours && profile != null && profile.PerKey ? "Most keys: the profile sets each key's (from G HUB)"
            : "How far a key goes down before it types";
        // A save points the profile at a file G-Lite doesn't write yet: its own, else the factory's 0.4 mm.
        distanceRow.Hint.Text = ours && profile != null
            ? "Live; a save keeps " + Analog.Millimetres(profile.RapidFile ? profile.Distance : 4) + " for now"
            : "How far a key moves before it resets or fires again";
        rapid.Checked = shownRapid;
        rapid.Enabled = editable;
        actuationRow.Enable(editable);
        rapidRow.Enable(editable);
        distanceRow.Enable(editable);
        actuation.Invalidate();
        distance.Invalidate();
        // Distance only while Rapid Trigger is on.
        bool distanceShown = shownRapid;
        distanceRow.Title.Visible = distance.Visible = distanceValue.Visible = distanceShown;
        int boxHeight = rowsTop + (distanceShown ? 4 : 3) * Ui.RowHeight;
        bool asking = asked != null;
        question.Visible = confirm.Visible = cancel.Visible = asking;
        if (asking)
        {
            int questionHeight = Rows.NoteHeight(question.Text);
            question.Top = page.Scaled(boxHeight + NotePadding);
            question.Height = page.Scaled(questionHeight);
            boxHeight += NotePadding + questionHeight;
            confirm.Top = cancel.Top = page.Scaled(boxHeight + (Ui.RowHeight - Rows.ControlHeight) / 2);
            boxHeight += Ui.RowHeight;
        }
        box.Height = page.Scaled(boxHeight);
        Height = Rows.TitleGap + boxHeight + Rows.SectionGap;
        // Keys tinted by their actuation point: shallow in the accent colour, deep near the keys' own.
        double shallow = top > 1 && shownActuation > 0 ? 1 - (double)(shownActuation - 1) / (top - 1) : 0;
        picture.Tint = known && shownActuation > 0 ? Ui.Mix(Theme.KeyOff, Theme.Accent, 0.15 + 0.85 * shallow) : (System.Drawing.Color?)null;
        picture.Invalidate();
        box.Invalidate(true);
        showing = false;
        if (HeightChanged != null) HeightChanged();
    }
}
