using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// A key with its own values in the Analog view, by lighting id, in 0.1 mm. Replaced, never changed in place.
class OwnKey
{
    public int Id, Actuation, Distance;
    public bool RapidTrigger;
}

// The Analog view's values for the analog switches, in 0.1 mm: the running profile's (Entry, its directory entry; -1 before one is
// read) as read (Analog.Read), then as changed in the view, which sends them live (Edited: they differ from the profile's). On the
// G512 X, which stores none, those G-Lite keeps (FromText) stand in for the profile's, as entry 0. Keys: the keys with their own values
// while PerKey is on, the last one added first; every other key follows Actuation, RapidTrigger and Distance.
// Replaced, never changed in place (Keys too), since the page reads it on its queue.
class AnalogSettings
{
    public bool RapidTrigger, Edited, PerKey;
    public int Actuation = 20, Distance = 4, Entry = -1;
    public List<OwnKey> Keys = new List<OwnKey>();

    public AnalogSettings Clone() { return (AnalogSettings)MemberwiseClone(); }

    OwnKey Own(int id) { return PerKey ? Keys.FirstOrDefault(key => key.Id == id) : null; }

    // A key's actuation point; for one without its own (and any other id), every key's.
    public int PointOf(int id)
    {
        var own = Own(id);
        return own == null ? Actuation : own.Actuation;
    }

    // A key's Rapid Trigger distance, 0 with it off.
    public int TravelOf(int id)
    {
        var own = Own(id);
        return own == null ? (RapidTrigger ? Distance : 0) : own.RapidTrigger ? own.Distance : 0;
    }

    // The values from 0.1 mm, the actuation points to top, the distances to what G HUB offers.
    public AnalogSettings Within(int top)
    {
        Func<int, int> point = value => Math.Max(1, Math.Min(top, value)), travel = value => Math.Max(1, Math.Min(Analog.DistanceTop(top), value));
        var within = Clone();
        within.Actuation = point(Actuation);
        within.Distance = travel(Distance);
        within.Keys = Keys.Select(key => new OwnKey
        {
            Id = key.Id, Actuation = point(key.Actuation), RapidTrigger = key.RapidTrigger, Distance = travel(key.Distance)
        }).ToList();
        return within;
    }

    // Whether these keys (lighting ids; none known: the values for every key) do the same with both. What a key with its own values
    // shares with the others isn't kept by the keyboard, so it makes no difference.
    public bool SameAs(AnalogSettings other, IEnumerable<int> ids)
    {
        return ids.DefaultIfEmpty(-1).All(id => PointOf(id) == other.PointOf(id) && TravelOf(id) == other.TravelOf(id));
    }

    // "<actuation> <rapid trigger> <distance>", then "<lighting id>:<actuation>:<distance, 0 for off>" for each key that differs.
    public string ToText()
    {
        var own = PerKey ? Keys.Where(key => key.Actuation != Actuation || TravelOf(key.Id) != TravelOf(-1)) : new OwnKey[0];
        return string.Join(" ", new[] { Actuation + " " + (RapidTrigger ? "1" : "0") + " " + Distance }
            .Concat(own.Select(key => key.Id + ":" + key.Actuation + ":" + TravelOf(key.Id))));
    }

    // Null for none.
    public static AnalogSettings FromText(string text)
    {
        var parts = (text ?? "").Split(' ');
        int actuation, distance;
        if (parts.Length < 3 || !int.TryParse(parts[0], out actuation) || !int.TryParse(parts[2], out distance)) return null;
        var settings = new AnalogSettings { Entry = 0, Actuation = actuation, RapidTrigger = parts[1] == "1", Distance = distance };
        foreach (var part in parts.Skip(3))
        {
            var fields = part.Split(':');
            int id, point, travel;
            if (fields.Length != 3 || !int.TryParse(fields[0], out id) || !int.TryParse(fields[1], out point) || !int.TryParse(fields[2], out travel))
                return null;
            settings.Keys.Add(new OwnKey { Id = id, Actuation = point, RapidTrigger = travel > 0, Distance = travel > 0 ? travel : distance });
        }
        settings.PerKey = settings.Keys.Count > 0;
        return settings;
    }
}

// The G515 RAPID TKL's analog switches (docs/G515-RAPID.md, "The Analog view"), the PRO X TKL RAPID's, whose profiles hold the same
// bytes (Lghub's pull request 3, saved on a real one), and, live only, the G512 X's (docs/G512X.md); from RigDeck's notes on the PRO X TKL RAPID and
// OpenLogi's G512 X 75 adapter (docs/research/keyboards.md): live through 0x1B08 fn 2 (Rapid Trigger's switch) and 0x8101's buffer
// (tag 0 the actuation points, tag 1 Rapid Trigger's distances), saved into the running profile's bytes 0x5B to 0x60, the distances
// and per-key actuation points in 0x1B08 files they name, as G HUB does. Reported working on one (#48), the distance's save included;
// the keys' own values, whose file's keys #71 showed, not tried yet.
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

    // G HUB's longest Rapid Trigger distance: 1.5 mm on the G515 RAPID, 2.0 mm on the keyboards that go deeper
    // (docs/research/app-device-detail.md).
    public static int DistanceTop(int top) { return top <= DefaultTop ? Math.Min(top, 15) : 20; }

    // The analog keys: the indexes of the keyboard's 0x1B10 control list that hold a control (OpenLogi; the G515 RAPID's file 0F
    // lists exactly these 102).
    public static List<int> Keys(Hidpp hidpp)
    {
        var controls = GameModeKeys.Controls(hidpp);
        return Enumerable.Range(0, controls.Length).Where(index => controls[index] != 0).ToList();
    }

    // Each control index's lighting id, -1 for one that's no key of the picture (none there, media keys, JIS keys).
    static int[] Ids(Hidpp hidpp)
    {
        return GameModeKeys.Controls(hidpp).Select(control => GameModeKeys.LightingId(GameModeKeys.ControlUsage(control))).ToArray();
    }

    // The lighting ids of the keys that can have their own values.
    public static HashSet<int> KeyIds(Hidpp hidpp) { return new HashSet<int>(Ids(hidpp).Where(id => id >= 0)); }

    // A 0x1B08 file or live tag: the count (BE16), then `<key> <value>` for each key.
    public static byte[] Tag(IList<int> keys, Func<int, int> valueOf)
    {
        var data = new List<byte> { (byte)(keys.Count >> 8), (byte)keys.Count };
        foreach (int key in keys) { data.Add((byte)key); data.Add((byte)valueOf(key)); }
        return data.ToArray();
    }

    public static byte[] Tag(IList<int> keys, int value) { return Tag(keys, key => value); }

    // A 0x1B08 file's values by control index.
    static Dictionary<int, int> Values(byte[] file)
    {
        var values = new Dictionary<int, int>();
        if (file == null || file.Length < 2) return values;
        int count = Math.Min(file[0] << 8 | file[1], (file.Length - 2) / 2);
        for (int i = 0; i < count; i++) values[file[2 + 2 * i]] = file[3 + 2 * i];
        return values;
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

    // G HUB's order: Rapid Trigger's switch, then the actuation points, then the distances of the keys that have it on (empty when off).
    // A key left out of the distances has Rapid Trigger off: not tried yet; G HUB itself sent a list of one key (OpenLogi).
    // top: the deepest point the page read (Top), so a send needs no 0x1B08 fn 0.
    public static void SetLive(Hidpp hidpp, AnalogSettings settings, int top)
    {
        settings = settings.Within(top);
        var keys = Keys(hidpp);
        var ids = Ids(hidpp);
        var rapidKeys = keys.Where(key => settings.TravelOf(ids[key]) > 0).ToList();
        hidpp.Call(hidpp.FeatureIndex(0x1B08), 2, (byte)(rapidKeys.Count > 0 ? 1 : 0));
        SendTag(hidpp, 0, Tag(keys, key => settings.PointOf(ids[key])));
        SendTag(hidpp, 1, Tag(rapidKeys, key => settings.TravelOf(ids[key])));
    }

    static int Named(byte[] profile, int at) { return profile[at] << 8 | profile[at + 1]; }

    // What the running profile holds (docs/G515-RAPID.md, "Analog settings"). For every key: its actuation point (0x5B, or the most
    // common value of the per-key file 0x5D names, which the keys follow), Rapid Trigger (0x5C, off when the file 0x5F names lists
    // under half of the keys) and its distance (that file's most common value, or the factory's when it names none). Keys: those whose
    // values in the files are others.
    public static AnalogSettings Read(Hidpp hidpp, G515Profile.RunningProfile running)
    {
        var profile = running.Profile;
        int rapidFile = Named(profile, RapidFileAt);
        var read = new AnalogSettings { Entry = running.Entry.Number, Actuation = profile[ActuationAt], RapidTrigger = profile[RapidTriggerAt] != 0 };
        var points = ReadNamed(hidpp, running.Directory, Named(profile, PerKeyAt));
        int value = MostCommon(points);
        if (value > 0) read.Actuation = value;
        byte[] distances = null;
        try { distances = ReadNamed(hidpp, running.Directory, rapidFile == None ? FactoryRapidFile : rapidFile); }
        catch (HidppError)
        {
            // The factory's only says where the distance starts.
            if (rapidFile != None) throw;
        }
        value = MostCommon(distances);
        if (value > 0) read.Distance = value;

        var ids = Ids(hidpp);
        var keys = Keys(hidpp).Where(key => ids[key] >= 0).ToList();
        Dictionary<int, int> pointOf = Values(points), travelOf = Values(distances);
        bool listed = read.RapidTrigger && rapidFile != None && distances != null;
        if (listed && 2 * keys.Count(key => travelOf.ContainsKey(key) && travelOf[key] > 0) < keys.Count)
        {
            read.RapidTrigger = false;
            // The file's distances are those keys' own: the one for every key starts from the factory's.
            try { value = MostCommon(ReadNamed(hidpp, running.Directory, FactoryRapidFile)); }
            catch (HidppError) { }
            if (value > 0) read.Distance = value;
        }
        foreach (int key in keys)
        {
            int point, travel;
            if (!pointOf.TryGetValue(key, out point) || point == 0) point = read.Actuation;
            if (!listed) travel = read.TravelOf(-1);
            else travelOf.TryGetValue(key, out travel);
            if (point != read.Actuation || travel != read.TravelOf(-1))
                read.Keys.Add(new OwnKey { Id = ids[key], Actuation = point, RapidTrigger = travel > 0, Distance = travel > 0 ? travel : read.Distance });
        }
        read.PerKey = read.Keys.Count > 0;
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
        return Values(file).Values.GroupBy(value => value).OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Select(group => group.Key).FirstOrDefault();
    }

    static OnboardEntry NamedEntry(byte[] userDirectory, byte[] profile, int at)
    {
        int named = Named(profile, at);
        return named >> 8 != 0 ? null : OnboardEntry.Read(userDirectory).FirstOrDefault(entry => entry.Number == named && entry.Feature == 0x1B08);
    }

    // The user directory's 0x1B08 entries a profile names: its actuation points' and its distances'. Not the factory's.
    public static List<OnboardEntry> NamedEntries(byte[] userDirectory, byte[] profile)
    {
        return new[] { PerKeyAt, RapidFileAt }.Select(at => NamedEntry(userDirectory, profile, at)).Where(entry => entry != null)
            .GroupBy(entry => entry.Number).Select(group => group.First()).ToList();
    }

    // What a save writes: the profile and the directory. The actuation points and Rapid Trigger are each left as read when the profile
    // already holds them for the keys compared (lighting ids: those on the picture; null for every one). Points that differ from key to
    // key, and distances the file named doesn't hold, are written to a new file here: nothing names it until the profile and the
    // directory are written (G515Profile.StoreRunning). needed: the CRC32s of files to leave listed (NeededBy).
    public static byte[] Prepare(Hidpp hidpp, G515Profile.RunningProfile running, AnalogSettings settings, out byte[] directory,
        ICollection<int> shown = null, ICollection<uint> needed = null)
    {
        directory = running.Directory;
        var profile = (byte[])running.Profile.Clone();
        var keys = Keys(hidpp);
        var ids = Ids(hidpp);
        var compared = keys.Where(key => ids[key] >= 0 && (shown == null || shown.Contains(ids[key]))).ToList();
        Func<int, int> pointOf = key => settings.PointOf(ids[key]), travelOf = key => settings.TravelOf(key < ids.Length ? ids[key] : -1);
        Func<byte[], Func<int, int>, bool> holds = (file, valueOf) =>
        {
            var values = Values(file);
            return file != null && compared.All(key => (values.ContainsKey(key) ? values[key] : 0) == valueOf(key));
        };

        int pointsNamed = Named(profile, PerKeyAt);
        if (pointsNamed == None ? !compared.All(key => pointOf(key) == profile[ActuationAt])
            : !holds(ReadNamed(hidpp, running.Directory, pointsNamed), pointOf))
        {
            profile[ActuationAt] = (byte)settings.Actuation;
            if (compared.All(key => pointOf(key) == settings.Actuation)) Name(profile, PerKeyAt, None);
            else WithFile(hidpp, running, profile, ref directory, PerKeyAt, Tag(keys, pointOf));
        }

        bool rapid = settings.RapidTrigger || compared.Any(key => travelOf(key) > 0);
        if (rapid != (profile[RapidTriggerAt] != 0)) profile[RapidTriggerAt] = (byte)(rapid ? 1 : 0);
        if (rapid)
        {
            int distancesNamed = Named(profile, RapidFileAt) == None ? FactoryRapidFile : Named(profile, RapidFileAt);
            if (holds(ReadNamed(hidpp, running.Directory, distancesNamed), travelOf)) Name(profile, RapidFileAt, distancesNamed);
            else
            {
                // On the factory file's keys, those with Rapid Trigger on.
                var factory = ReadNamed(hidpp, running.Directory, FactoryRapidFile);
                if (MostCommon(factory) == 0) throw new RefusedException("The keyboard's own Rapid Trigger file didn't read, not saving the distance");
                WithFile(hidpp, running, profile, ref directory, RapidFileAt, Tag(Values(factory).Keys.Where(key => travelOf(key) > 0).ToList(), travelOf));
            }
        }
        directory = WithoutUnnamed(hidpp, running, profile, directory, needed);
        return profile;
    }

    // The same for a backup's profile: a file it names is written again when the directory no longer lists it.
    public static byte[] PrepareRestore(Hidpp hidpp, G515Profile.RunningProfile running, byte[] backup, Dictionary<string, byte[]> data,
        out byte[] directory, ICollection<uint> needed = null)
    {
        directory = running.Directory;
        var profile = (byte[])backup.Clone();
        var files = new Dictionary<int, byte[]>();
        foreach (int at in new[] { PerKeyAt, RapidFileAt })
        {
            OnboardEntry held = NamedEntry(data["0000"], backup, at), listed = NamedEntry(running.Directory, backup, at);
            if (held == null || listed != null && listed.Checksum == held.Checksum) continue;
            byte[] file;
            if (!data.TryGetValue(held.File.ToString("X4"), out file) || G515Profile.Crc32(file) != held.Checksum)
                throw new RefusedException("This backup doesn't hold its " + (at == PerKeyAt ? "per-key actuation points" : "Rapid Trigger distance")
                    + ", which the keyboard no longer has");
            files[at] = file;
        }
        // Once both are known to be there.
        foreach (var pair in files) WithFile(hidpp, running, profile, ref directory, pair.Key, pair.Value);
        directory = WithoutUnnamed(hidpp, running, profile, directory, needed);
        return profile;
    }

    // The CRC32s of the files a backup's profile names but the backup doesn't hold (one from before 0.1.34, with G HUB's per-key points):
    // it restores only while the keyboard lists them.
    public static IEnumerable<uint> NeededBy(Dictionary<string, byte[]> data, byte[] profile)
    {
        return NamedEntries(data["0000"], profile).Where(entry => !data.ContainsKey(entry.File.ToString("X4"))).Select(entry => entry.Checksum);
    }

    static void Name(byte[] profile, int at, int named)
    {
        profile[at] = (byte)(named >> 8);
        profile[at + 1] = (byte)named;
    }

    // Writes a new file to room free in both directories, the one the keyboard holds until the save ends and the one it gets, which then
    // lists it, and names it in the profile. A new number, as G HUB does; flags 00 for the actuation points, 40 for the distances (#48, #71).
    static void WithFile(Hidpp hidpp, G515Profile.RunningProfile running, byte[] profile, ref byte[] directory, int at, byte[] data)
    {
        var storage = hidpp.Call(hidpp.FeatureIndex(0x8101), 0);
        if ((storage[2] << 8 | storage[3]) != OnboardEntry.SectorLength || storage[7] != OnboardEntry.LastFile)
            throw new RefusedException("The keyboard's memory isn't laid out the way G-Lite expects, not saving the analog settings");
        var entries = OnboardEntry.Read(running.Directory).Concat(OnboardEntry.Read(directory)).ToList();
        int number = Enumerable.Range(1, 0x7F).First(candidate => entries.All(entry => entry.Number != candidate));
        int file = OnboardEntry.FreeFile(entries, OnboardEntry.FirstFile, data.Length);
        directory = OnboardEntry.Added(directory, OnboardEntry.Build(number, 0x1B08, at == PerKeyAt ? 0x00 : 0x40, file, data));
        G515Profile.SaveFile(hidpp, file, data, G515Profile.Crc32(data));
        Name(profile, at, number);
    }

    // The directory without the entries the running profile named and the new one doesn't, or each save would add one; not those another
    // profile names (P3 can name G HUB's), nor those needed. The backup before the save holds their files (KeyboardPage.BackUpRunning).
    static byte[] WithoutUnnamed(Hidpp hidpp, G515Profile.RunningProfile running, byte[] profile, byte[] directory, ICollection<uint> needed)
    {
        var kept = NamedEntries(directory, profile);
        var unnamed = NamedEntries(running.Directory, running.Profile).Where(entry =>
            kept.All(named => named.Number != entry.Number) && (needed == null || !needed.Contains(entry.Checksum))).ToList();
        if (unnamed.Count == 0) return directory;
        foreach (var other in OnboardEntry.Read(running.Directory).Where(entry => entry.IsProfile && entry.Number != running.Entry.Number))
        {
            var otherProfile = G515Profile.ReadFile(hidpp, other.File, other.Length);
            if (otherProfile == null || otherProfile.Length < RapidFileAt + 2) return directory;
            var named = NamedEntries(running.Directory, otherProfile);
            unnamed.RemoveAll(entry => named.Any(candidate => candidate.Number == entry.Number));
        }
        foreach (var entry in unnamed) directory = OnboardEntry.Removed(directory, entry);
        return directory;
    }

    public static string Millimetres(int tenths) { return (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " mm"; }
}

// A key's row in the Analog view: its name, actuation point, Rapid Trigger, distance and Remove. Built at 100% in a box of its own,
// then scaled to the page and stretched to the box it goes in, like the rows made with the page.
sealed class OwnKeyRow
{
    public const int Height = 38, PointX = 93, RapidX = 290, DistanceX = 379;
    const int SliderWidth = 130, ValueGap = 4, RemoveSize = 28;
    public readonly RoundedBox Box = new RoundedBox { Plain = true, Size = new System.Drawing.Size(Rows.Width, Height), TabStop = false };
    public readonly Label Name, PointValue, DistanceValue;
    public readonly Slider Point, Distance;
    public readonly Toggle Rapid;
    public readonly FlatButton Remove;
    // The key shown, and whether it's the one last picked, named in the accent colour.
    public int Id;
    public bool Picked;

    public OwnKeyRow()
    {
        Name = Ui.Text(Box, "", -2, (Height - 20) / 2, () => Picked ? Theme.Accent : Theme.Text);
        Name.AutoSize = false;
        Name.AutoEllipsis = true;
        Name.Size = new System.Drawing.Size(PointX - 4, 20);
        Point = AddSlider(PointX, out PointValue);
        Rapid = Ui.Add(Box, new Toggle { Tag = Ui.StaysRight }, RapidX, (Height - Rows.ToggleHeight) / 2, Rows.ToggleWidth, Rows.ToggleHeight);
        Distance = AddSlider(DistanceX, out DistanceValue);
        Remove = Ui.Add(Box, new FlatButton { Icon = "close", Style = ButtonStyle.Ghost }, Rows.Width - RemoveSize, (Height - RemoveSize) / 2,
            RemoveSize, RemoveSize);
        Ui.Stretch(Box);
    }

    Slider AddSlider(int x, out Label value)
    {
        var slider = Ui.Add(Box, new Slider { Tag = Ui.StaysRight }, x, (Height - Rows.SliderHeight) / 2, SliderWidth, Rows.SliderHeight);
        value = Ui.Text(Box, "", x + SliderWidth + ValueGap, (Height - 16) / 2, () => Theme.Dim, 9f);
        value.Tag = Ui.StaysRight;
        return slider;
    }
}

// The keyboard screen's Analog view: a picture of the keys tinted by their actuation point, the rows for every key, which start from
// the running profile's values, and Per key: on, a key clicked on the picture gets a row with its own. The page sends and saves; this
// says when they change.
sealed class AnalogSection
{
    const int HeaderHeight = 24, NoteHeight = 40;
    readonly DevicePage page;
    readonly KeyPicture picture;
    readonly Label heading, emptyNote;
    readonly RoundedBox box, header;
    readonly RowText actuationRow, rapidRow, distanceRow, perKeyRow;
    readonly Slider actuation, distance;
    readonly Label actuationValue, distanceValue;
    readonly Toggle rapid, perKey;
    readonly AddKeyButton addKey;
    // One a key with its own values, made when first needed; those past them are hidden.
    readonly List<OwnKeyRow> keyRows = new List<OwnKeyRow>();
    volatile AnalogSettings settings = new AnalogSettings();
    AnalogSettings profile;
    // The keys on the picture that the keyboard can set (lighting ids); replaced, never changed in place.
    HashSet<int> keyIds = new HashSet<int>();
    int top, pickedId = -1;
    bool customizable, showing;

    // A value changed, or a slider let go; sliding: the slider is still dragged (the page sends once it's let go).
    public event Action<bool> ValuesChanged;
    public event Action HeightChanged;
    // A key was picked: its row, to scroll into view.
    public event Action<Control> RowPicked;

    public AnalogSection(DevicePage page, Control sheet, KeyLayout layout, int pictureTop, int pictureHeight)
    {
        this.page = page;
        picture = Ui.Add(page, new KeyPicture(layout) { Picking = true, AccessibleName = "Actuation points" }, 20, pictureTop, Rows.Width,
            pictureHeight);
        picture.Visible = false;
        picture.CanPick = id => Editable && settings.PerKey && keyIds.Contains(id);
        picture.IdPicked += Pick;
        int sectionTop = 0;
        box = Rows.Section(sheet, "Analog switches", ref sectionTop, new RoundedBox(), 4 * Ui.RowHeight + HeaderHeight + NoteHeight, out heading);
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
        y += Ui.RowHeight;
        perKeyRow = Rows.Row(box, y, "Per key", "");
        perKey = Rows.Toggle(box, y, "Per key");
        perKey.Changed += () =>
        {
            pickedId = -1;
            Change(copy => copy.PerKey = perKey.Checked, false);
        };
        addKey = new AddKeyButton(page, box, "Add a key with its own settings", Rows.Width - Rows.ToggleWidth - 12 - Rows.ButtonWidth,
            y + (Ui.RowHeight - Rows.ControlHeight) / 2, usage => keyIds.Contains(GameModeKeys.LightingId(usage)));
        addKey.RecordingChanged += Show;
        addKey.Added += usage => Pick(GameModeKeys.LightingId(usage));
        y += Ui.RowHeight;
        header = Ui.Add(box, new RoundedBox { Plain = true }, 0, y, Rows.Width, HeaderHeight);
        Ui.Text(header, "Key", -2, 2, () => Theme.Dim, 9f);
        // Over the sliders' tracks, which start 7 px in.
        Ui.Text(header, "Actuation point", OwnKeyRow.PointX + 4, 2, () => Theme.Dim, 9f).Tag = Ui.StaysRight;
        Ui.Text(header, "Rapid Trigger", OwnKeyRow.RapidX - 3, 2, () => Theme.Dim, 9f).Tag = Ui.StaysRight;
        Ui.Text(header, "Distance", OwnKeyRow.DistanceX + 4, 2, () => Theme.Dim, 9f).Tag = Ui.StaysRight;
        emptyNote = Ui.Text(box, "Click a key on the picture, or Add, to give it its own settings.", -2, y + HeaderHeight, () => Theme.Dim, 9f);
        SetTop(Analog.DefaultTop);
    }

    public AnalogSettings Settings { get { return settings; } }

    public HashSet<int> KeyIds { get { return keyIds; } }

    // In design units.
    public int Height { get; private set; }

    public bool Shown { set { heading.Visible = box.Visible = picture.Visible = value; } }

    bool Editable { get { return settings.Entry >= 0 && !customizable; } }

    public void SetLayout(KeyLayout layout) { picture.SetModel(layout); }

    void SetTop(int deepest)
    {
        top = Math.Max(1, deepest);
        foreach (var slider in new[] { actuation }.Concat(keyRows.Select(row => row.Point))) SetStops(slider, top);
        foreach (var slider in new[] { distance }.Concat(keyRows.Select(row => row.Distance))) SetStops(slider, Analog.DistanceTop(top));
    }

    static void SetStops(Slider slider, int most)
    {
        slider.Max = most;
        slider.Stops = Enumerable.Range(1, most).ToArray();
    }

    // Back to the running profile's values the next time it's read (the keyboard switched profiles, which drops what was set live).
    public void Forget()
    {
        settings = new AnalogSettings();
        pickedId = -1;
    }

    // A slider let go with nothing changed still says so, and the page sends only a change.
    void Change(Action<AnalogSettings> set, bool sliding)
    {
        if (showing || settings.Entry < 0) return;
        var changed = settings.Clone();
        set(changed);
        bool same = changed.Actuation == settings.Actuation && changed.RapidTrigger == settings.RapidTrigger && changed.Distance == settings.Distance
            && changed.PerKey == settings.PerKey && changed.Keys == settings.Keys;
        if (!same)
        {
            changed.Edited = profile == null || !changed.SameAs(profile, keyIds);
            settings = changed;
            Show();
        }
        if (ValuesChanged != null && (!same || !sliding)) ValuesChanged(sliding);
    }

    // A key clicked on the picture: a new row on top, starting from the values for every key; one that has a row is only marked.
    void Pick(int id)
    {
        pickedId = id;
        if (settings.Keys.Any(key => key.Id == id)) Show();
        else
            Change(copy => copy.Keys = new[]
            {
                new OwnKey { Id = id, Actuation = copy.Actuation, RapidTrigger = copy.RapidTrigger, Distance = copy.Distance }
            }.Concat(copy.Keys).ToList(), false);
        var picked = keyRows.FirstOrDefault(row => row.Id == id);
        if (picked != null && RowPicked != null) RowPicked(picked.Box);
    }

    OwnKeyRow AddRow()
    {
        var row = new OwnKeyRow();
        SetStops(row.Point, top);
        SetStops(row.Distance, Analog.DistanceTop(top));
        Action<Func<OwnKey, OwnKey>, bool> change = (changed, sliding) =>
        {
            pickedId = row.Id;
            Change(copy => copy.Keys = copy.Keys.Select(key => key.Id == row.Id ? changed(key) : key).ToList(), sliding);
        };
        row.Point.Changed += (s, e) => change(key => new OwnKey
        {
            Id = key.Id, Actuation = row.Point.Value, RapidTrigger = key.RapidTrigger, Distance = key.Distance
        }, row.Point.Dragging);
        row.Point.Released += (s, e) => Change(copy => { }, false);
        row.Rapid.Changed += () => change(key => new OwnKey
        {
            Id = key.Id, Actuation = key.Actuation, RapidTrigger = row.Rapid.Checked, Distance = key.Distance
        }, false);
        row.Distance.Changed += (s, e) => change(key => new OwnKey
        {
            Id = key.Id, Actuation = key.Actuation, RapidTrigger = key.RapidTrigger, Distance = row.Distance.Value
        }, row.Distance.Dragging);
        row.Distance.Released += (s, e) => Change(copy => { }, false);
        row.Remove.Click += (s, e) =>
        {
            int id = row.Id;
            pickedId = -1;
            Change(copy => copy.Keys = copy.Keys.Where(key => key.Id != id).ToList(), false);
        };
        float scale = page.Scaled(1000) / 1000f;
        row.Box.Scale(new System.Drawing.SizeF(scale, scale));
        row.Box.Width = box.Width;
        row.Box.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        row.Box.TabIndex = box.Controls.Count;
        box.Controls.Add(row.Box);
        keyRows.Add(row);
        return row;
    }

    // read: the running profile's (null when not read, or on FN+F5), whose values the view takes unless it has changed ones for that
    // profile, or shows the same (rows with every key's values, and their order, stay while the screen is open); deepest: the deepest
    // point; onCustomizable: FN+F5 runs; keyboardKeys: the keys the keyboard can set. True when it took other ones than it had: a
    // value just moved back to the profile's is still to be sent.
    public bool Show(AnalogSettings read, int deepest, bool onCustomizable, HashSet<int> keyboardKeys)
    {
        profile = read;
        customizable = onCustomizable;
        keyIds = new HashSet<int>(Enumerable.Range(0, picture.Count).Select(picture.IdOf).Where(keyboardKeys.Contains));
        var before = settings;
        if (deepest != top) SetTop(deepest);
        bool taken = read != null && (read.Entry != settings.Entry || !settings.Edited && !settings.SameAs(read, keyIds));
        if (taken)
        {
            var fitting = read.Within(top);
            // The file can hold values for keys this layout doesn't have.
            fitting.Keys = fitting.Keys.Where(key => keyIds.Contains(key.Id)).ToList();
            fitting.PerKey = fitting.Keys.Count > 0;
            // One saved before the distance had its limit isn't what the view shows.
            fitting.Edited = !fitting.SameAs(read, keyIds);
            settings = fitting;
        }
        else if (read != null)
        {
            var current = settings.Within(top);
            current.Edited = !current.SameAs(read, keyIds);
            settings = current;
        }
        Show();
        return taken && (settings.Entry != before.Entry || settings.ToText() != before.ToText());
    }

    static void ShowSlider(Slider slider, Label valueLabel, int value, bool known, bool editable)
    {
        slider.Enabled = editable;
        if (!slider.Capture) slider.Value = value;
        valueLabel.Text = known ? Analog.Millimetres(value) : "";
        slider.Invalidate();
    }

    public void EndWait() { addKey.EndWait(); }

    void Show()
    {
        // FN+F5, or a profile without keys of its own: nothing to add to, and ending the wait shows the section again.
        if (addKey.Recording && !(Editable && settings.PerKey)) { addKey.EndWait(); return; }
        showing = true;
        var current = settings;
        bool known = current.Entry >= 0, editable = Editable;
        ShowSlider(actuation, actuationValue, current.Actuation, known, editable);
        ShowSlider(distance, distanceValue, current.Distance, known, editable);
        rapid.Enabled = perKey.Enabled = editable;
        rapid.Checked = known && current.RapidTrigger;
        perKey.Checked = known && current.PerKey;
        actuationRow.Enable(editable);
        rapidRow.Enable(editable);
        distanceRow.Enable(editable);
        perKeyRow.Enable(editable);
        // Distance only while Rapid Trigger is on.
        bool shownRapid = known && current.RapidTrigger;
        distanceRow.Title.Visible = distance.Visible = distanceValue.Visible = shownRapid;
        int y = (shownRapid ? 3 : 2) * Ui.RowHeight;
        perKeyRow.Title.Top = page.Scaled(y);
        perKey.Top = page.Scaled(y + (Ui.RowHeight - Rows.ToggleHeight) / 2);
        perKeyRow.Title.Text = addKey.Recording ? "Press the key" : "Per key";
        addKey.Top = page.Scaled(y + (Ui.RowHeight - Rows.ControlHeight) / 2);
        addKey.Show(known && current.PerKey, editable);
        y += Ui.RowHeight;
        var own = known && current.PerKey ? current.Keys : new List<OwnKey>();
        header.Visible = own.Count > 0;
        header.Top = page.Scaled(y);
        emptyNote.Visible = known && current.PerKey && own.Count == 0;
        emptyNote.Top = page.Scaled(y + 8);
        if (own.Count > 0) y += HeaderHeight;
        else if (emptyNote.Visible || known && current.PerKey) y += NoteHeight;
        for (int i = 0; i < Math.Max(own.Count, keyRows.Count); i++)
        {
            var row = i < keyRows.Count ? keyRows[i] : AddRow();
            row.Box.Visible = i < own.Count;
            if (i >= own.Count) { row.Id = -1; continue; }
            row.Box.Top = page.Scaled(y);
            y += OwnKeyRow.Height;
            ShowRow(row, own[i], editable);
        }
        box.Height = page.Scaled(y);
        Height = Rows.TitleGap + y + Rows.SectionGap;
        // Keys tinted by their actuation point: shallow in the accent colour, deep near the keys' own. Those with their own values are
        // outlined and show it, the last one picked in a thicker line.
        picture.Tint = known ? id => (System.Drawing.Color?)Ui.Mix(Theme.KeyOff, Theme.Accent,
            0.15 + 0.85 * (top > 1 ? 1 - (double)(current.PointOf(id) - 1) / (top - 1) : 0)) : (Func<int, System.Drawing.Color?>)null;
        var ownIds = new HashSet<int>(own.Select(key => key.Id));
        picture.Label = (id, name) => (GameModeKeys.Typed(GameModeKeys.Usage(id)) ?? name)
            + (ownIds.Contains(id) ? "\n" + Tenths(current.PointOf(id)) : "");
        picture.MarkedIds = ownIds;
        picture.PickedIds = new HashSet<int>(ownIds.Where(id => id == pickedId));
        picture.Invalidate();
        box.Invalidate(true);
        showing = false;
        if (HeightChanged != null) HeightChanged();
    }

    void ShowRow(OwnKeyRow row, OwnKey key, bool editable)
    {
        // The row goes to another key (the keyboard switched profiles): a drag was for the one it showed.
        if (row.Id != key.Id) row.Point.Capture = row.Distance.Capture = false;
        row.Id = key.Id;
        row.Picked = key.Id == pickedId;
        string name = GameModeKeys.Name(GameModeKeys.Usage(key.Id));
        row.Name.Text = name;
        row.Name.ForeColor = !editable ? Ui.Off : row.Picked ? Theme.Accent : Theme.Text;
        row.Point.AccessibleName = name + " actuation point";
        row.Rapid.AccessibleName = name + " Rapid Trigger";
        row.Distance.AccessibleName = name + " distance";
        row.Remove.AccessibleName = "Remove " + name;
        ShowSlider(row.Point, row.PointValue, key.Actuation, true, editable);
        ShowSlider(row.Distance, row.DistanceValue, key.Distance, true, editable);
        row.Rapid.Enabled = row.Remove.Enabled = editable;
        row.Rapid.Checked = key.RapidTrigger;
        row.Distance.Visible = row.DistanceValue.Visible = key.RapidTrigger;
    }

    static string Tenths(int value) { return (value / 10.0).ToString("0.0", CultureInfo.InvariantCulture); }
}
