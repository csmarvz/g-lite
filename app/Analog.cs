using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// The Analog view's values for the analog switches, in 0.1 mm: the running profile's (Entry, its directory entry; -1 before one is
// read) as read, then as changed in the view, which sends them live (Edited: they differ from the profile's). On the G512 X, which
// stores none, those G-Lite keeps (FromText) stand in for the profile's, as entry 0.
// Replaced, never changed in place, since the page reads it on its queue.
class AnalogSettings
{
    public bool RapidTrigger, Edited;
    public int Actuation = 20, Distance = 4, Entry = -1;

    public AnalogSettings Clone() { return (AnalogSettings)MemberwiseClone(); }

    // Both values from 0.1 mm to top.
    public AnalogSettings Within(int top)
    {
        var within = Clone();
        within.Actuation = Math.Max(1, Math.Min(top, Actuation));
        within.Distance = Math.Max(1, Math.Min(top, Distance));
        return within;
    }

    public static AnalogSettings Of(AnalogProfile profile)
    {
        return new AnalogSettings { Entry = profile.Entry, Actuation = profile.Actuation, RapidTrigger = profile.RapidTrigger, Distance = profile.Distance };
    }

    // Never a profile with per-key points: one value for every key is another setting.
    public bool SameAs(AnalogProfile profile)
    {
        return !profile.PerKey && Actuation == profile.Actuation && RapidTrigger == profile.RapidTrigger && (!RapidTrigger || Distance == profile.Distance);
    }

    public string ToText() { return Actuation + " " + (RapidTrigger ? "1" : "0") + " " + Distance; }

    // Null for none.
    public static AnalogSettings FromText(string text)
    {
        var parts = (text ?? "").Split(' ');
        int actuation, distance;
        if (parts.Length != 3 || !int.TryParse(parts[0], out actuation) || !int.TryParse(parts[2], out distance)) return null;
        return new AnalogSettings { Entry = 0, Actuation = actuation, RapidTrigger = parts[1] == "1", Distance = distance };
    }

    public AnalogProfile AsProfile()
    {
        return new AnalogProfile { Entry = 0, Actuation = Actuation, RapidTrigger = RapidTrigger, Distance = Distance };
    }
}

// What the running profile holds (docs/G515-RAPID.md, "Analog settings"): its actuation point (0x5B, or the most common value of the
// per-key file 0x5D names, which the keys follow), Rapid Trigger (0x5C) and its distance (the most common value of the file 0x5F
// names, or of the factory's when it names none).
class AnalogProfile
{
    public int Entry, Actuation, Distance;
    public bool RapidTrigger, PerKey;
}

// The G515 RAPID TKL's analog switches (docs/G515-RAPID.md, "The Analog view"), the PRO X TKL RAPID's, whose profiles hold the same
// bytes (Lghub's pull request 3, saved on a real one), and, live only, the G512 X's (docs/G512X.md); from RigDeck's notes on the PRO X TKL RAPID and
// OpenLogi's G512 X 75 adapter (docs/research/keyboards.md): live through 0x1B08 fn 2 (Rapid Trigger's switch) and 0x8101's buffer
// (tag 0 the actuation points, tag 1 Rapid Trigger's distances), saved into the running profile's bytes 0x5B to 0x60, the distance in
// a 0x1B08 file they name, as G HUB does. Reported working on one (#48), the distance's save not tried yet.
static class Analog
{
    public const int ActuationAt = 0x5B, RapidTriggerAt = 0x5C, PerKeyAt = 0x5D, RapidFileAt = 0x5F;
    // The state's entry (0x8101 fn 6) while the keyboard runs FN+F5's Customizable Analog Profile, listed in no directory.
    public const int Customizable = 0xFD;
    // 2.5 mm, the G515 RAPID's 0x1B08 fn 0 byte 3, for a keyboard that doesn't answer.
    public const int DefaultTop = 25;
    // Where a profile that names no file finds Rapid Trigger's distance once saved on: the factory directory's entry 04 (0.4 mm on
    // every key of the G515 RAPID, 0.5 mm on the PRO X TKL RAPID), as the factory profiles name it.
    const int FactoryRapidFile = 0x0104;
    const int None = 0xFFFF;

    // The deepest actuation point, in 0.1 mm.
    public static int Top(Hidpp hidpp)
    {
        try
        {
            // One byte on the RAPID keyboards (version 0), two on the G512 X 75 (version 1, OpenLogi).
            var reply = hidpp.Call(hidpp.FeatureIndex(0x1B08), 0);
            int top = reply[3] != 0 ? reply[3] : reply[4];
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
    // top: the deepest point the page read (Top), so a send needs no 0x1B08 fn 0.
    public static void SetLive(Hidpp hidpp, AnalogSettings settings, int top)
    {
        settings = settings.Within(top);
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
            Entry = running.Entry.Number, Actuation = profile[ActuationAt], RapidTrigger = profile[RapidTriggerAt] != 0,
            PerKey = perKey != None, Distance = 4
        };
        int value = MostCommon(ReadNamed(hidpp, running.Directory, perKey));
        if (value > 0) read.Actuation = value;
        value = 0;
        try { value = MostCommon(ReadNamed(hidpp, running.Directory, rapidFile == None ? FactoryRapidFile : rapidFile)); }
        catch (HidppError)
        {
            // The factory's only says where the distance starts.
            if (rapidFile != None) throw;
        }
        if (value > 0) read.Distance = value;
        return read;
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

    // The user directory's 0x1B08 entry a profile names for its distance; null with none, or the factory's.
    public static OnboardEntry RapidEntry(byte[] userDirectory, byte[] profile) { return NamedEntry(userDirectory, profile, RapidFileAt); }

    static OnboardEntry NamedEntry(byte[] userDirectory, byte[] profile, int at)
    {
        int named = Named(profile, at);
        return named >> 8 != 0 ? null : OnboardEntry.Read(userDirectory).FirstOrDefault(entry => entry.Number == named && entry.Feature == 0x1B08);
    }

    // What a save writes: the profile (Build) and the directory. A distance the profile's file doesn't hold is written to a new file
    // here, on the factory file's keys: nothing names it until the profile and the directory are written (G515Profile.StoreRunning).
    public static byte[] Prepare(Hidpp hidpp, G515Profile.RunningProfile running, AnalogSettings settings, out byte[] directory)
    {
        directory = running.Directory;
        var profile = Build(running.Profile, settings);
        if (!settings.RapidTrigger
            || settings.Distance == MostCommon(ReadNamed(hidpp, running.Directory, Named(profile, RapidFileAt)))) return profile;
        var factory = ReadNamed(hidpp, running.Directory, FactoryRapidFile);
        if (MostCommon(factory) == 0) throw new RefusedException("The keyboard's own Rapid Trigger file didn't read, not saving the distance");
        var keys = Enumerable.Range(0, (factory.Length - 2) / 2).Select(i => (int)factory[2 + 2 * i]).ToList();
        return WithRapidFile(hidpp, running, profile, Tag(keys, settings.Distance), out directory);
    }

    // The same for a backup's profile: the distance file it names is written again when the directory no longer lists it.
    public static byte[] PrepareRestore(Hidpp hidpp, G515Profile.RunningProfile running, byte[] backup, Dictionary<string, byte[]> data,
        out byte[] directory)
    {
        directory = running.Directory;
        // Its per-key points stay listed by every save here, so only G HUB takes them away, and another file can then have their number.
        var perKeyHeld = NamedEntry(data["0000"], backup, PerKeyAt);
        var perKeyListed = NamedEntry(running.Directory, backup, PerKeyAt);
        if (perKeyHeld != null && (perKeyListed == null || perKeyListed.Checksum != perKeyHeld.Checksum))
            throw new RefusedException("The keyboard no longer has this backup's per-key actuation points");
        var held = RapidEntry(data["0000"], backup);
        if (held == null) return backup;
        var listed = RapidEntry(running.Directory, backup);
        if (listed != null && listed.Checksum == held.Checksum) return backup;
        byte[] file;
        if (!data.TryGetValue(held.File.ToString("X4"), out file) || G515Profile.Crc32(file) != held.Checksum)
            throw new RefusedException("This backup doesn't hold its Rapid Trigger distance, which the keyboard no longer has");
        return WithRapidFile(hidpp, running, backup, file, out directory);
    }

    // The profile naming a new file of distances, written to free room, and the directory listing it: in place of the entry the running
    // profile names, unless another profile names that one too (P3 can name G HUB's), else added. A new number, as G HUB does.
    static byte[] WithRapidFile(Hidpp hidpp, G515Profile.RunningProfile running, byte[] profile, byte[] data, out byte[] directory)
    {
        var storage = hidpp.Call(hidpp.FeatureIndex(0x8101), 0);
        if ((storage[2] << 8 | storage[3]) != OnboardEntry.SectorLength || storage[7] != OnboardEntry.LastFile)
            throw new RefusedException("The keyboard's memory isn't laid out the way G-Lite expects, not saving the distance");
        var entries = OnboardEntry.Read(running.Directory);
        var replaced = RapidEntry(running.Directory, running.Profile);
        if (replaced != null && entries.Where(entry => entry.IsProfile && entry.Number != running.Entry.Number).Any(entry =>
        {
            var other = G515Profile.ReadFile(hidpp, entry.File, entry.Length);
            return other == null || other.Length < RapidFileAt + 2 || Named(other, RapidFileAt) == replaced.Number;
        })) replaced = null;
        int number = Enumerable.Range(1, 0x7F).First(candidate => entries.All(entry => entry.Number != candidate));
        int file = OnboardEntry.FreeFile(entries, OnboardEntry.FirstFile, data.Length);
        var added = OnboardEntry.Build(number, 0x1B08, 0x40, file, data);
        if (replaced == null) directory = OnboardEntry.Added(running.Directory, added);
        else
        {
            directory = (byte[])running.Directory.Clone();
            added.CopyTo(directory, replaced.At);
        }
        G515Profile.SaveFile(hidpp, file, data, G515Profile.Crc32(data));
        var linked = (byte[])profile.Clone();
        linked[RapidFileAt] = 0x00;
        linked[RapidFileAt + 1] = (byte)number;
        return linked;
    }

    public static string Millimetres(int tenths) { return (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " mm"; }
}

// The keyboard screen's Analog view: a picture of the keys tinted by their actuation point, and the rows, which
// start from the running profile's values. The page sends and saves; this says when they change.
sealed class AnalogSection
{
    readonly DevicePage page;
    readonly KeyPicture picture;
    readonly Label heading;
    readonly RoundedBox box;
    readonly RowText actuationRow, rapidRow, distanceRow;
    readonly Slider actuation, distance;
    readonly Label actuationValue, distanceValue;
    readonly Toggle rapid;
    volatile AnalogSettings settings = new AnalogSettings();
    AnalogProfile profile;
    int top;
    bool customizable, showing;

    // A value changed, or a slider let go; sliding: the slider is still dragged (the page sends once it's let go).
    public event Action<bool> ValuesChanged;
    public event Action HeightChanged;

    public AnalogSection(DevicePage page, Control sheet, KeyLayout layout, int pictureTop, int pictureHeight)
    {
        this.page = page;
        // Picking for its labelled keys; no CanPick, so no key takes a click or a hover.
        picture = Ui.Add(page, new KeyPicture(layout) { Picking = true, AccessibleName = "Actuation points" }, 20, pictureTop, Rows.Width,
            pictureHeight);
        picture.Visible = false;
        int sectionTop = 0;
        box = Rows.Section(sheet, "Analog switches", ref sectionTop, new RoundedBox(), 3 * Ui.RowHeight, out heading);
        int y = 0;
        actuationRow = Rows.Row(box, y, "Actuation point", "");
        actuation = Rows.Slider(box, y, "Actuation point", out actuationValue);
        actuation.Changed += (s, e) => Change(copy => copy.Actuation = actuation.Value, actuation.Dragging);
        actuation.Released += (s, e) => Change(copy => { }, false);
        y += Ui.RowHeight;
        rapidRow = Rows.Row(box, y, "Rapid Trigger", "");
        rapid = Rows.Toggle(box, y, "Rapid Trigger");
        rapid.Changed += () => Change(copy => copy.RapidTrigger = rapid.Checked, false);
        y += Ui.RowHeight;
        distanceRow = Rows.Row(box, y, "Distance", "");
        distance = Rows.Slider(box, y, "Distance", out distanceValue);
        distance.Changed += (s, e) => Change(copy => copy.Distance = distance.Value, distance.Dragging);
        distance.Released += (s, e) => Change(copy => { }, false);
        actuation.ZeroWhenOff = distance.ZeroWhenOff = false;
        SetTop(Analog.DefaultTop);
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

    // Back to the running profile's values the next time it's read (the keyboard switched profiles, which drops what was set live).
    public void Forget() { settings = new AnalogSettings(); }

    // A slider let go with nothing changed still says so, and the page sends only a change.
    void Change(Action<AnalogSettings> set, bool sliding)
    {
        if (showing || settings.Entry < 0) return;
        var changed = settings.Clone();
        set(changed);
        bool same = changed.ToText() == settings.ToText();
        if (!same)
        {
            changed.Edited = profile == null || !changed.SameAs(profile);
            settings = changed;
            Show();
        }
        if (ValuesChanged != null && (!same || !sliding)) ValuesChanged(sliding);
    }

    // read: the running profile's (null when not read, or on FN+F5), whose values the view takes unless it has changed ones for that
    // profile; deepest: the deepest point; onCustomizable: FN+F5 runs. True when it took other ones than it had: a value just moved
    // back to the profile's is still to be sent.
    public bool Show(AnalogProfile read, int deepest, bool onCustomizable)
    {
        profile = read;
        customizable = onCustomizable;
        var before = settings;
        if (deepest != top) SetTop(deepest);
        bool taken = read != null && (read.Entry != settings.Entry || !settings.Edited);
        if (taken) settings = AnalogSettings.Of(read).Within(top);
        else if (read != null)
        {
            var current = settings.Within(top);
            current.Edited = !current.SameAs(read);
            settings = current;
        }
        Show();
        return taken && (settings.Entry != before.Entry || settings.ToText() != before.ToText());
    }

    void Show()
    {
        showing = true;
        var current = settings;
        bool known = current.Entry >= 0, editable = known && !customizable;
        actuation.Enabled = distance.Enabled = rapid.Enabled = editable;
        if (!actuation.Capture) actuation.Value = current.Actuation;
        if (!distance.Capture) distance.Value = current.Distance;
        actuationValue.Text = known ? Analog.Millimetres(current.Actuation) : "";
        distanceValue.Text = known ? Analog.Millimetres(current.Distance) : "";
        rapid.Checked = known && current.RapidTrigger;
        actuationRow.Enable(editable);
        rapidRow.Enable(editable);
        distanceRow.Enable(editable);
        actuation.Invalidate();
        distance.Invalidate();
        // Distance only while Rapid Trigger is on.
        bool shownRapid = known && current.RapidTrigger;
        distanceRow.Title.Visible = distance.Visible = distanceValue.Visible = shownRapid;
        int boxHeight = (shownRapid ? 3 : 2) * Ui.RowHeight;
        box.Height = page.Scaled(boxHeight);
        Height = Rows.TitleGap + boxHeight + Rows.SectionGap;
        // Keys tinted by their actuation point: shallow in the accent colour, deep near the keys' own.
        double shallow = top > 1 ? 1 - (double)(current.Actuation - 1) / (top - 1) : 0;
        picture.Tint = known ? Ui.Mix(Theme.KeyOff, Theme.Accent, 0.15 + 0.85 * shallow) : (System.Drawing.Color?)null;
        picture.Invalidate();
        box.Invalidate(true);
        showing = false;
        if (HeightChanged != null) HeightChanged();
    }
}
