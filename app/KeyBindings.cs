using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

// The G515's key bindings, as G HUB saves them in a 0x1B05 file (docs/G515.md, from a G515 LIGHTSPEED's reports): the count (big
// endian), then 11 bytes a binding, sorted by the key's index in the 0x1B10 control list: `<index> 01 00 <kind> 00 00 <modifiers>
// <binding>`, the binding as a mouse button's (0x8100): `80 01 00 01` a click, `80 03 00 E2` a media key, `80 02 00 <usage>` a key
// with the modifiers in byte 6 (a HID modifiers byte: 01 Ctrl, 02 Shift, 04 Alt, 08 Windows), kind 80; `00 <file> <offset BE16>` a
// macro in another 0x1B05 file (macro format 1), kind 00. Anything else is kept as read.
static class KeyBindings
{
    public const int RecordLength = 11, HeaderLength = 2;

    public static List<byte[]> Records(byte[] data)
    {
        var records = new List<byte[]>();
        if (data == null || data.Length < HeaderLength) return records;
        int count = data[0] << 8 | data[1];
        for (int i = 0; i < count && HeaderLength + (i + 1) * RecordLength <= data.Length; i++)
            records.Add(data.Skip(HeaderLength + i * RecordLength).Take(RecordLength).ToArray());
        return records;
    }

    public static byte[] File(IEnumerable<byte[]> records)
    {
        var sorted = records.OrderBy(record => record[0]).ToList();
        return new[] { (byte)(sorted.Count >> 8), (byte)sorted.Count }.Concat(sorted.SelectMany(record => record)).ToArray();
    }

    // A binding as the mice's: a key's modifiers go to byte 6.
    public static byte[] Record(int control, byte[] binding)
    {
        bool key = binding[0] == 0x80 && binding[1] == 0x02;
        var body = key ? new byte[] { 0x80, 0x02, 0x00, binding[3] } : binding;
        return new byte[] { (byte)control, 0x01, 0x00, (byte)(binding[0] == 0x00 ? 0x00 : 0x80), 0x00, 0x00, (byte)(key ? binding[2] : 0) }
            .Concat(body).ToArray();
    }

    // The record's binding, as the mice's; null for a layout not seen.
    public static byte[] Binding(byte[] record)
    {
        if (record[1] != 0x01 || record[2] != 0x00 || record[4] != 0x00 || record[5] != 0x00) return null;
        if (record[3] == 0x80 && record[7] == 0x80 && record[8] == 0x02 && record[9] == 0x00) return Bindings.Key(record[6], record[10]);
        if (record[3] == 0x80 && record[7] == 0x80 && record[6] == 0x00) return record.Skip(7).ToArray();
        if (record[3] == 0x00 && record[7] == 0x00 && record[6] == 0x00) return record.Skip(7).ToArray();
        return null;
    }


    // An unbound key, as the row shows it, and a record of a layout not seen (Bindings.Describe's "Other action").
    public static readonly ButtonAction DefaultAction = new ButtonAction("Default", "FF000000");
    public static readonly byte[] OtherAction = { 0xA6, 0x00, 0x00, 0x00 };
    // Disabled is the mice's 80 00 00 00 (kind 80), which left F7 doing nothing on the real G515 (2026-12-18); G HUB's own bytes for it
    // on this file haven't been seen.
    public static readonly ButtonAction[] Actions = new[] { DefaultAction }.Concat(Bindings.KeyboardActions).ToArray();

    // The bindings by slot (the control index), for count slots: Default for a key with none.
    public static byte[][] Slots(List<byte[]> records, int count)
    {
        var keys = Enumerable.Range(0, count).Select(slot => (byte[])DefaultAction.Bytes.Clone()).ToArray();
        foreach (var record in records.Where(record => record[0] < count)) keys[record[0]] = Binding(record) ?? (byte[])OtherAction.Clone();
        return keys;
    }

    // The records for the slots: a key unchanged since the read keeps its records as read (another kind of action too), and records
    // for a control past the keyboard's list are kept.
    public static List<byte[]> FromSlots(byte[][] keys, byte[][] keysWere, List<byte[]> recordsRead)
    {
        var records = recordsRead.Where(record => record[0] >= keys.Length).ToList();
        for (int slot = 0; slot < keys.Length; slot++)
        {
            var read = recordsRead.Where(record => record[0] == slot).ToList();
            if (read.Count > 0 && keysWere != null && slot < keysWere.Length && keys[slot].SequenceEqual(keysWere[slot])) records.AddRange(read);
            else if (!keys[slot].SequenceEqual(DefaultAction.Bytes) && !keys[slot].SequenceEqual(OtherAction)) records.Add(Record(slot, keys[slot]));
        }
        return records;
    }
}

// The keyboards' Bindings view: the key picture, where a click picks a key whose binding the keyboard holds (a slot: the G815's
// G1-G5, the G515's keys by control index), the bound ones outlined, and under it a box for that key's row of ButtonRows, which the
// page puts in Box and fills. The page keeps the bindings (keyActions).
sealed class KeyBindingsSection
{
    readonly KeyPicture picture;
    public readonly Label Heading;
    public readonly RoundedBox Box;
    // A key's slot from its lighting id (-1 for none), and back.
    public Func<int, int> SlotOf = id => -1;
    public Func<int, int> IdOf = slot => -1;
    public event Action<int> Picked;

    public KeyBindingsSection(DevicePage page, Control sheet, KeyLayout keyLayout, int pictureTop, int pictureHeight, string title)
    {
        picture = Ui.Add(page, new KeyPicture(keyLayout) { Picking = true, AccessibleName = "Key bindings" }, 20, pictureTop, Rows.Width,
            pictureHeight);
        picture.Visible = false;
        picture.CanPick = id => Enabled && SlotOf(id) >= 0;
        picture.IdPicked += id => { int slot = SlotOf(id); if (slot >= 0 && Picked != null) Picked(slot); };
        int top = 0;
        Box = Rows.Section(sheet, title, ref top, new RoundedBox(), Ui.RowHeight, out Heading);
        Height = top;
    }

    public int Height { get; private set; }

    public bool Enabled { get; set; }

    public bool Shown { set { Heading.Visible = Box.Visible = picture.Visible = value; } }

    public void SetLayout(KeyLayout keyLayout) { picture.SetModel(keyLayout); }

    // The key names the picture draws for its keys, from their ids (the G515's are what each key types).
    public Func<int, string, string> Label { set { picture.Label = value; } }

    public void Show(IEnumerable<int> markedSlots, int pickedSlot)
    {
        picture.MarkedIds = new HashSet<int>(markedSlots.Select(slot => IdOf(slot)).Where(id => id >= 0));
        int pickedId = pickedSlot >= 0 ? IdOf(pickedSlot) : -1;
        picture.PickedIds = pickedId >= 0 ? new HashSet<int> { pickedId } : new HashSet<int>();
        picture.Invalidate();
    }
}

// G HUB's key bindings and macros on the G515: 0x1B05 files its user directory lists, beside G515Profile's profile (docs/G515.md).
static class G515KeyFiles
{
    // The profile's bytes 93-94: `00 <number>` of the directory's 0x1B05 entry, FF FF with none (G HUB with no key bound, and the factory
    // profile; docs/G515.md).
    const int BindingsLinkAt = 93;
    // The first file id G HUB used for key bindings and macros; it takes the lowest free one from there (0x0009, 0x000A, 0x000B seen).
    const int FirstBindingFile = 0x0009;
    const int MaxFileLength = 0xFFF;

    // An entry's length (its flags kept) and CRC32 for its file's new data.
    static void SetEntry(byte[] directory, OnboardEntry entry, byte[] data)
    {
        directory[entry.At + 3] = (byte)(directory[entry.At + 3] & 0xC0 | data.Length >> 8);
        directory[entry.At + 4] = (byte)data.Length;
        G515Profile.Put32(directory, entry.At + 5, G515Profile.Crc32(data));
    }

    // A new 0x1B05 entry before the directory's FF: number one past the highest, flags 40 for the bindings, 00 for the macros.
    static byte[] WithEntry(byte[] directory, List<OnboardEntry> entries, int flags, int file, byte[] data, out int number)
    {
        number = entries.Max(entry => entry.Number) + 1;
        return OnboardEntry.Added(directory, OnboardEntry.Build(number, 0x1B05, flags, file, data));
    }

    // Entry is null when the directory lists no key bindings: Data is then an empty file. Macros: the other 0x1B05 files (the macros,
    // flag 00 where the bindings' is 40), by file, those whose CRC32 checks. Listed: the directory the keyboard still holds, when
    // Directory has a macro file added or moved.
    public class BindingFile
    {
        public byte[] Directory, Profile, Data, Listed;
        public OnboardEntry Entry;
        public Dictionary<int, byte[]> Macros = new Dictionary<int, byte[]>();
    }

    static bool IsBindings(byte[] directory, OnboardEntry entry) { return (directory[entry.At + 3] & 0xC0) == 0x40; }

    // The directory, the profile and the directory's one 0x1B05 entry and its file, each checked against the CRC32 its entry lists, and
    // the profile's link to the entry; null when there is no user directory (nothing saved yet). A link to no entry, or FF FF beside a
    // bindings entry, is a save that stopped between the profile and the directory (once the profile's CRC32 is mended by a restore):
    // read, and the next save sets it.
    public static BindingFile ReadBindings(Hidpp hidpp)
    {
        var directory = G515Profile.ReadDirectory(hidpp);
        if (directory == null) return null;
        var profileEntry = G515Profile.ProfileEntry(directory);
        if (profileEntry == null)
            throw new RefusedException("The keyboard's list of files isn't laid out the way G-Lite expects, not touching it");
        var profile = G515Profile.ReadFile(hidpp, G515Profile.UserProfileFile, G515Profile.ProfileLength);
        if (profile == null || !G515Profile.ValidProfile(profile) || G515Profile.Crc32(profile) != profileEntry.Checksum)
            throw new RefusedException("The keyboard's profile doesn't match its list of files, not touching its key bindings");
        var all = OnboardEntry.Read(directory).Where(entry => entry.Feature == 0x1B05).ToList();
        var entries = all.Where(entry => IsBindings(directory, entry)).ToList();
        int link = profile[BindingsLinkAt] << 8 | profile[BindingsLinkAt + 1];
        var found = new BindingFile { Directory = directory, Profile = profile, Data = KeyBindings.File(new byte[0][]) };
        foreach (var macro in all.Where(entry => !IsBindings(directory, entry)))
        {
            var macroData = G515Profile.ReadFile(hidpp, macro.File, macro.Length);
            if (macroData != null && G515Profile.Crc32(macroData) == macro.Checksum) found.Macros[macro.File] = macroData;
        }
        bool linkStale = link == 0xFFFF || OnboardEntry.Read(directory).All(entry => entry.Number != link);
        if (entries.Count == 0)
        {
            if (!linkStale) throw new RefusedException("The keyboard's profile points to key bindings it doesn't list, not touching them");
            return found;
        }
        var listed = entries[0];
        if (entries.Count > 1 || listed.File < FirstBindingFile || listed.Length < 2 || link != listed.Number && !linkStale)
            throw new RefusedException("The keyboard's key bindings aren't laid out the way G-Lite expects, not touching them");
        var data = G515Profile.ReadFile(hidpp, listed.File, listed.Length);
        if (data == null || G515Profile.Crc32(data) != listed.Checksum)
            throw new RefusedException("The keyboard's key bindings don't match its list of files, not touching them");
        found.Entry = listed;
        found.Data = data;
        return found;
    }

    // As G HUB leaves them (docs/G515.md): the bindings where no listed file is (the lowest room from 0x0009), so the files the keyboard
    // lists stay whole until the directory moves to the new one; the first ones with a new entry, the profile pointing to it; none,
    // no entry and the profile's link FF FF. An entry keeps its number, so the profile changes only with the first and the last
    // binding. Then the profile's CRC32 and the directory's, and the profile runs so the keyboard reads them again.
    public static void StoreBindings(Hidpp hidpp, BindingFile read, byte[] data)
    {
        if (data.Length < 2 || data.Length > MaxFileLength) throw new RefusedException("Too many key bindings");
        bool none = KeyBindings.Records(data).Count == 0;
        var directory = (byte[])read.Directory.Clone();
        var profile = (byte[])read.Profile.Clone();
        var entries = OnboardEntry.Read(directory);
        int file = -1, number = -1;
        if (none)
        {
            if (read.Entry != null)
            {
                directory = directory.Take(read.Entry.At).Concat(directory.Skip(read.Entry.At + 10)).ToArray();
                directory[4]--;
            }
        }
        else
        {
            file = OnboardEntry.FreeFile(entries.Concat(OnboardEntry.Read(read.Listed)).ToList(), FirstBindingFile, data.Length);
            if (read.Entry == null) directory = WithEntry(directory, entries, 0x40, file, data, out number);
            else
            {
                number = read.Entry.Number;
                directory[read.Entry.At + 9] = (byte)file;
                SetEntry(directory, read.Entry, data);
            }
        }
        profile[BindingsLinkAt] = (byte)(none ? 0xFF : 0x00);
        profile[BindingsLinkAt + 1] = (byte)(none ? 0xFF : number);
        if (none && read.Entry == null && profile.SequenceEqual(read.Profile)) return;
        G515Profile.FixChecksum(directory);
        directory = G515Profile.WithChecksum(directory, G515Profile.ProfileEntry(directory) ?? Unexpected(), profile);
        if (file >= 0) G515Profile.SaveFile(hidpp, file, data, G515Profile.Crc32(data));
        if (!profile.SequenceEqual(read.Profile)) G515Profile.SaveFile(hidpp, G515Profile.UserProfileFile, profile, G515Profile.Crc32(profile));
        G515Profile.SaveDirectory(hidpp, directory);
        G515Profile.Select(hidpp, G515Profile.ProfileEntry(directory).Number, G515Profile.ProfileLength, G515Profile.Crc32(profile));
    }

    static OnboardEntry Unexpected() { throw new RefusedException("The key bindings' new list of files didn't check, not writing it"); }

    // The keys by slot, the control index (KeyBindings.Slots): a new macro (Macros.IsNew) goes at the end of the macro file, the
    // directory's 0x1B05 entry of flags 00, made when there is none, and its key then points to it (`00 <file> <offset BE16>`, as G
    // HUB places them back to back, docs/G515.md); keys is changed so. The file is written over in place, as G HUB does: its listed
    // bytes stay as they were, so a save that stops before the directory leaves the list, read at its length, as it was. One that
    // would run into the next file moves to free room instead, and every key's pointer to it follows, in keys too. Then the bindings
    // (StoreBindings), a key unchanged since the read (keysWere) keeping its record. The caller backs up first (Whole).
    public static void StoreKeys(Hidpp hidpp, byte[][] keys, byte[][] keysWere)
    {
        var read = ReadBindings(hidpp);
        if (read == null) throw new RefusedException("Save to the keyboard once first: the key bindings go with its profile");
        var recordsRead = KeyBindings.Records(read.Data);
        // A key given a macro whose file has moved since the screen read it (a save that failed after the directory).
        if (Enumerable.Range(0, keys.Length).Any(slot => Macros.IsMacro(keys[slot]) && !read.Macros.ContainsKey(keys[slot][1])
            && (keysWere == null || slot >= keysWere.Length || !keys[slot].SequenceEqual(keysWere[slot]))))
            throw new RefusedException("The keyboard's macros moved since they were read: open its screen again, then bind them");
        var newSlots = Enumerable.Range(0, keys.Length).Where(slot => Macros.IsNew(keys[slot])).ToList();
        if (newSlots.Count > 0)
        {
            var directory = (byte[])read.Directory.Clone();
            var entries = OnboardEntry.Read(directory);
            var macroEntries = entries.Where(entry => entry.Feature == 0x1B05 && !IsBindings(directory, entry)).ToList();
            if (macroEntries.Count > 1) throw new RefusedException("The keyboard lists more than one macro file, not adding to them");
            var macroEntry = macroEntries.FirstOrDefault();
            if (macroEntry != null && (!read.Macros.ContainsKey(macroEntry.File) || macroEntry.File < FirstBindingFile
                || read.Entry != null && macroEntry.File == read.Entry.File))
                throw new RefusedException("The keyboard's macros don't match its list of files, not adding to them");
            var data = macroEntry == null ? new List<byte>() : read.Macros[macroEntry.File].ToList();
            var placed = new Dictionary<string, int>();
            var offsets = new Dictionary<int, int>();
            foreach (int slot in newSlots)
            {
                var body = Macros.NewBody(keys[slot]);
                // As Macros.Place: two of the list with the same steps each get their own place, which MacroList tells apart.
                string bodyKey = Macros.NewNumber(keys[slot]) + ":" + Macros.Key(body);
                int offset;
                if (!placed.TryGetValue(bodyKey, out offset)) { offset = data.Count; data.AddRange(body); placed[bodyKey] = offset; }
                offsets[slot] = offset;
            }
            if (data.Count > MaxFileLength) throw new RefusedException("Not enough room on the keyboard for these macros");
            bool stays = macroEntry != null && OnboardEntry.Fits(entries.Where(entry => entry != macroEntry), macroEntry.File, data.Count);
            int file = stays ? macroEntry.File : OnboardEntry.FreeFile(entries, FirstBindingFile, data.Count);
            if (macroEntry != null && !stays)
            {
                if (!Movable(recordsRead, macroEntry.File, read.Macros[macroEntry.File]))
                    throw new RefusedException("Not enough room after the keyboard's macros, and G-Lite can't move them");
                keysWere = Bindings.Copy(keysWere);
                foreach (var binding in keys.Concat(keysWere).Where(binding => Macros.IsMacro(binding) && binding[1] == macroEntry.File))
                    binding[1] = (byte)file;
                // A macro's record: its pointer from byte 7.
                foreach (var record in recordsRead)
                {
                    var binding = KeyBindings.Binding(record);
                    if (binding != null && Macros.IsMacro(binding) && binding[1] == macroEntry.File) record[8] = (byte)file;
                }
            }
            foreach (var pair in offsets) keys[pair.Key] = new byte[] { 0x00, (byte)file, (byte)(pair.Value >> 8), (byte)pair.Value };
            var macroData = data.ToArray();
            if (macroEntry != null)
            {
                SetEntry(directory, macroEntry, macroData);
                directory[macroEntry.At + 9] = (byte)file;
            }
            else
            {
                int number;
                directory = WithEntry(directory, entries, 0x00, file, macroData, out number);
            }
            G515Profile.FixChecksum(directory);
            G515Profile.SaveFile(hidpp, file, macroData, G515Profile.Crc32(macroData));
            var macros = new Dictionary<int, byte[]>(read.Macros);
            if (macroEntry != null) macros.Remove(macroEntry.File);
            macros[file] = macroData;
            read = new BindingFile
            {
                Directory = directory, Profile = read.Profile, Data = read.Data, Macros = macros, Listed = read.Directory,
                Entry = OnboardEntry.Read(directory).FirstOrDefault(entry => entry.Feature == 0x1B05 && IsBindings(directory, entry))
            };
        }
        StoreBindings(hidpp, read, KeyBindings.File(KeyBindings.FromSlots(keys, keysWere, recordsRead)));
    }

    // Whether every pointer to the macro file is one a move can change: no macro record of a layout not seen, and no jump (60) inside a
    // macro, which would name the old file.
    static bool Movable(List<byte[]> records, int macroFile, byte[] macroData)
    {
        var sector = macroData.Concat(new byte[] { 0xFF, 0xFF }).ToArray();
        foreach (var record in records.Where(record => record[3] == 0x00))
        {
            var binding = KeyBindings.Binding(record);
            if (binding == null) return false;
            if (binding[1] != macroFile) continue;
            int reads = 0;
            Macros.Steps(file => { reads++; return sector; }, macroFile, binding[2] << 8 | binding[3]);
            if (reads > 1) return false;
        }
        return true;
    }

    // The macros the keys point to, by Macros.Key: their steps from the macro files read.
    public static Dictionary<string, byte[]> MacrosOf(BindingFile read, byte[][] keys)
    {
        var bodies = new Dictionary<string, byte[]>();
        foreach (var binding in keys.Where(Macros.IsMacro))
        {
            byte[] data;
            if (!read.Macros.TryGetValue(binding[1], out data)) continue;
            // Macros.Steps reads a sector, whose last two bytes are its CRC.
            var steps = Macros.Steps(file => file == binding[1] ? data.Concat(new byte[] { 0xFF, 0xFF }).ToArray() : null, binding[1],
                binding[2] << 8 | binding[3]);
            if (steps != null) bodies[Macros.Key(binding)] = Macros.Body(steps);
        }
        return bodies;
    }
}
