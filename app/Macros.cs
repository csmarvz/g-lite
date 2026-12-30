using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Onboard macros in macro format 1 (0x8100 fn 0 byte 2): read to name them in the Bindings view, and new ones placed in free sectors
// on a mouse's save. docs/macros-plan.md has the steps, checked on a G502 HERO by PeriHub (MIT) and seen in a G815's sectors.
static class Macros
{
    // A macro longer than this reads as broken.
    const int MaxSteps = 2000;

    // A binding 00 <sector> <offset BE16> points to a macro (G815: 00 04 00 22).
    public static bool IsMacro(byte[] binding) { return binding != null && binding.Length == 4 && binding[0] == 0x00; }

    // A macro made here and not saved yet: a 4-byte header, then its body, so it's longer than a pointer whatever its body (an empty
    // macro's body is FF alone). Saving places it and puts a pointer in its place.
    public static bool IsNew(byte[] binding) { return binding != null && binding.Length > 4 && binding[0] == 0x00; }

    public static byte[] NewBinding(byte[] body) { return NewBinding(body, 0); }

    // The list's number of the macro (MacroList), 0 for none, rides in bytes 2 and 3 of a new one's header.
    public static byte[] NewBinding(byte[] body, int number)
    {
        return new byte[] { 0x00, 0x00, (byte)(number >> 8), (byte)number }.Concat(body).ToArray();
    }

    public static int NewNumber(byte[] binding) { return binding[2] << 8 | binding[3]; }

    public static byte[] NewBody(byte[] binding) { return binding.Skip(4).ToArray(); }

    // G HUB's way (docs/G815-G915.md): each key down, 50 ms, up, and 50 ms between keys; the standard delay.
    public const int Delay = 50;

    // A macro of taps, each a modifiers byte and a key usage, as a binding IsNew takes.
    public static byte[] Taps(IList<byte[]> keys)
    {
        var bytes = new List<byte>();
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0) bytes.AddRange(new byte[] { 0x40, Delay >> 8, Delay & 0xFF });
            bytes.AddRange(new byte[] { 0x43, keys[i][0], keys[i][1], 0x40, Delay >> 8, Delay & 0xFF, 0x44, keys[i][0], keys[i][1] });
        }
        bytes.Add(0xFF);
        return NewBinding(bytes.ToArray());
    }

    public static string Key(byte[] binding) { return BitConverter.ToString(binding).Replace("-", ""); }

    // Each macro the bindings point to, by Key: its steps to FF, jumps left out (Body). One that can't be read or parsed is left out
    // and shows as Macro.
    public static Dictionary<string, byte[]> Read(Hidpp hidpp, byte[][] bindings, int sectorSize)
    {
        var bodies = new Dictionary<string, byte[]>();
        if (bindings == null) return bodies;
        var sectors = new Dictionary<int, byte[]>();
        Func<int, byte[]> readSector = sector =>
        {
            byte[] data;
            if (!sectors.TryGetValue(sector, out data)) sectors[sector] = data = MouseProtocol.ReadSector(hidpp, sector, sectorSize);
            return data;
        };
        foreach (var binding in bindings.Where(IsMacro))
        {
            string key = Key(binding);
            if (bodies.ContainsKey(key)) continue;
            try
            {
                var steps = Steps(readSector, binding[1], binding[2] << 8 | binding[3]);
                if (steps != null) bodies[key] = Body(steps);
            }
            catch (HidppError) { }
            catch (TimeoutException) { break; }
        }
        return bodies;
    }

    // A macro's steps one after the other, then FF: what a new macro's binding holds after its 00, and what MacroList keeps.
    public static byte[] Body(IEnumerable<byte[]> steps) { return steps.SelectMany(step => step).Concat(new byte[] { 0xFF }).ToArray(); }

    // A body's steps; null when broken.
    public static List<byte[]> Parse(byte[] body) { return Steps(sector => body.Concat(new byte[] { 0xFF, 0xFF }).ToArray(), 0, 0); }

    // The Bindings view's names of the macros read, by Key: Macro: and the name list gives it, else what it presses.
    public static Dictionary<string, string> Names(Dictionary<string, byte[]> bodies, MacroList list)
    {
        var names = new Dictionary<string, string>();
        if (bodies == null) return names;
        var listed = list == null ? new List<MacroList.Entry>() : list.Entries();
        foreach (var pair in bodies)
        {
            var entry = list == null ? null : list.Owner(listed, Backups.Bytes(pair.Key), pair.Value);
            var steps = Parse(pair.Value);
            if (entry != null) names[pair.Key] = "Macro: " + entry.Name;
            else if (steps != null) names[pair.Key] = "Macro: " + Describe(steps);
        }
        return names;
    }

    // What the firmware runs: Once; Sequence, the steps after 01 when the button is let go; Repeat while held (02); Forever (03), which
    // only a profile change stops (PeriHub), read but not made here.
    public enum Kind { Once, Sequence, RepeatWhileHeld, Forever }

    public static readonly string[] KindNames = { "Once", "Sequence", "Repeat", "Repeats until the profile changes" };

    public static string KindName(List<byte[]> steps) { return KindNames[(int)KindOf(steps)]; }

    public static Kind KindOf(List<byte[]> steps)
    {
        if (steps.Any(step => step[0] == 0x01)) return Kind.Sequence;
        if (steps.Any(step => step[0] == 0x02)) return Kind.RepeatWhileHeld;
        if (steps.Any(step => step[0] == 0x03)) return Kind.Forever;
        return Kind.Once;
    }

    // A body of the kind given: press, then for a Sequence 01 and release, for Repeat while held 02 (steps after it never run).
    public static byte[] Build(Kind kind, IEnumerable<byte[]> press, IEnumerable<byte[]> release)
    {
        var steps = press.ToList();
        if (kind == Kind.Sequence) { steps.Add(new byte[] { 0x01 }); steps.AddRange(release); }
        if (kind == Kind.RepeatWhileHeld) steps.Add(new byte[] { 0x02 });
        return Body(steps);
    }

    // The steps from sector and offset to FF, jumps followed and left out; null when broken, or when readSector gives null (a sector
    // a backup doesn't hold).
    public static List<byte[]> Steps(Func<int, byte[]> readSector, int sector, int offset)
    {
        var steps = new List<byte[]>();
        // The start and each jump's target: one reached again is a loop. Jumps add no step, so MaxSteps wouldn't end one of jumps alone.
        var targets = new HashSet<int> { sector << 16 | offset };
        var data = readSector(sector);
        while (steps.Count < MaxSteps)
        {
            if (data == null) return null;
            // The last two bytes are the sector's CRC.
            if (offset >= data.Length - 2) return null;
            byte code = data[offset];
            if (code == 0xFF) return steps;
            int length = code < 0x20 ? 1 : code < 0x40 ? 2 : code < 0x60 ? 3 : code < 0x80 ? 5 : 0;
            if (length == 0 || offset + length > data.Length - 2) return null;
            var step = data.Skip(offset).Take(length).ToArray();
            if (code == 0x60)
            {
                if (step[1] != 0x00) return null;
                sector = step[2];
                offset = step[3] << 8 | step[4];
                // Read before the check: G515KeyFiles.Movable tells a jump by its read.
                data = readSector(sector);
                if (!targets.Add(sector << 16 | offset)) return null;
                continue;
            }
            steps.Add(step);
            offset += length;
        }
        return null;
    }

    public static readonly string[] MouseButtons = { "Left click", "Right click", "Middle click", "Back", "Forward" };

    // What the macro presses, in order: releases and delays left out, the parts after a wait for release and a repeat said.
    public static string Describe(List<byte[]> steps)
    {
        var pressed = new List<string>();
        var released = new List<string>();
        var names = pressed;
        bool waits = false;
        string repeat = "";
        foreach (var step in steps)
        {
            switch (step[0])
            {
                case 0x01: waits = true; names = released; break;
                case 0x02: repeat = " (repeats while held)"; break;
                case 0x03: repeat = " (repeats until the profile changes)"; break;
                case 0x20:
                case 0x21:
                {
                    int notches = (sbyte)step[1];
                    string way = step[0] == 0x20 ? (notches > 0 ? "Scroll up" : "Scroll down") : (notches > 0 ? "Scroll right" : "Scroll left");
                    names.Add(way + (Math.Abs(notches) > 1 ? " ×" + Math.Abs(notches) : ""));
                    break;
                }
                case 0x41:
                {
                    int bits = step[1] << 8 | step[2];
                    for (int bit = 0; bit < 16; bit++)
                        if ((bits >> bit & 1) != 0) names.Add(bit < MouseButtons.Length ? MouseButtons[bit] : "Button " + (bit + 1));
                    break;
                }
                case 0x43: names.Add(Bindings.Describe(Bindings.Key(step[1], step[2]))); break;
                case 0x45: names.Add(Bindings.Describe(new byte[] { 0x80, 0x03, step[1], step[2] })); break;
                case 0x61: names.Add("Move pointer"); break;
            }
        }
        string text = pressed.Count > 0 ? string.Join(", ", pressed) : "Custom";
        if (waits) text += released.Count > 0 ? "; on release: " + string.Join(", ", released) : ", held until released";
        return text + repeat;
    }

    // The Bindings view's text for a binding: a macro named by Names (a new one too, by its Key), the rest as Bindings.Describe says.
    public static string Describe(byte[] binding, Dictionary<string, string> macros)
    {
        string name;
        if (macros != null && (IsMacro(binding) || IsNew(binding)) && macros.TryGetValue(Key(binding), out name)) return name;
        if (IsNew(binding))
        {
            var steps = Parse(NewBody(binding));
            return steps == null ? "Macro" : "Macro: " + Describe(steps);
        }
        return Bindings.Describe(binding);
    }

    // Every sector a macro uses, from where a binding points through its jumps; read even when the macro is broken. A sector the
    // device refuses to read holds nothing to keep (a pointer to sector FF, 2026-12-13): the sectors before it are still used.
    public static HashSet<int> SectorsUsed(Func<int, byte[]> readSector, byte[] binding)
    {
        var used = new HashSet<int>();
        try { Steps(sector => { used.Add(sector); return readSector(sector); }, binding[1], binding[2] << 8 | binding[3]); }
        catch (HidppError) { }
        return used;
    }

    // A backup keeps the sectors (or pages) its profile's macros use under M and three hex digits, apart from the sectors it holds
    // under four (the profile, and those a save was about to write).
    public static string BackupKey(int sector) { return "M" + sector.ToString("X3"); }

    public static bool IsBackupKey(string key) { return key.StartsWith("M"); }

    // The macro format 1 body a binding points to; null when broken or not held.
    public static byte[] BodyAt(Func<int, byte[]> readSector, byte[] binding)
    {
        var steps = Steps(readSector, binding[1], binding[2] << 8 | binding[3]);
        return steps == null ? null : Body(steps);
    }

    // A backup's bindings, for a restore: a macro the backup holds (bodyOf through backupSector) that the device no longer holds at
    // the same place is made new (IsNew), so placing it puts it back; the rest as they are. A macro the backup doesn't hold (one taken
    // before backups kept them) keeps its pointer.
    public static byte[][] Revive(byte[][] bindings, Func<int, byte[]> backupSector, Func<int, byte[]> deviceSector,
        Func<Func<int, byte[]>, byte[], byte[]> bodyOf)
    {
        return bindings.Select(binding =>
        {
            if (!IsMacro(binding)) return binding;
            var saved = bodyOf(backupSector, binding);
            if (saved == null) return binding;
            byte[] held;
            try { held = bodyOf(deviceSector, binding); }
            catch (HidppError) { held = null; }
            return held != null && held.SequenceEqual(saved) ? binding : NewBinding(saved);
        }).ToArray();
    }

    // Places each new macro in bindings (IsNew) in the free sectors, in order, each at an even offset, whole in one sector before its
    // CRC: a macro used twice is written once, but two of the list with the same steps (NewNumber) each get their own place, which
    // MacroList remembers apart. Returns the sectors to write, each all FF but for its macros, CRC not set; the bindings
    // given come back with pointers in place of the new macros. Refuses when they don't fit.
    public static Dictionary<int, byte[]> Place(byte[][] bindings, IList<int> freeSectors, int sectorSize)
    {
        var sectors = new Dictionary<int, byte[]>();
        var placed = new Dictionary<string, byte[]>();
        int free = 0, offset = 0;
        for (int i = 0; i < bindings.Length; i++)
        {
            if (!IsNew(bindings[i])) continue;
            var steps = NewBody(bindings[i]);
            string key = NewNumber(bindings[i]) + ":" + Key(steps);
            byte[] pointer;
            if (!placed.TryGetValue(key, out pointer))
            {
                if (steps.Length > sectorSize - 2) throw new RefusedException("A macro is too long for the onboard memory");
                if (offset + steps.Length > sectorSize - 2) { free++; offset = 0; }
                if (free >= freeSectors.Count) throw new RefusedException("Not enough free onboard memory for the macros");
                int sector = freeSectors[free];
                if (!sectors.ContainsKey(sector)) sectors[sector] = Enumerable.Repeat((byte)0xFF, sectorSize).ToArray();
                steps.CopyTo(sectors[sector], offset);
                pointer = new byte[] { 0x00, (byte)sector, (byte)(offset >> 8), (byte)offset };
                placed[key] = pointer;
                offset = (offset + steps.Length + 1) & ~1;
            }
            bindings[i] = (byte[])pointer.Clone();
        }
        return sectors;
    }
}

// A device model's macros, kept whether a button uses them or not (docs/macros-plan.md), in macros.txt beside settings.txt: each as
// <model>.<number>=<body in hex>,<name>, numbered in the order they were made, and where devices were seen holding it as
// <model>.<number>.spots=<unit>:<pointer> ... apart by spaces, the unit a device's 0x0003 unit id (FoundDevice.UnitId, "" without
// one). Two devices of one model share the macros, each with its own spots, which tell apart two macros with the same steps.
class MacroList
{
    public class Entry
    {
        public int Number;
        public string Name;
        public byte[] Body;
        // Where devices hold it: <unit>:<pointer as Macros.Key>.
        public List<string> Spots = new List<string>();
    }

    // The self-test and traces point it at a file of their own.
    public static string Location = Path.Combine(Path.GetDirectoryName(Settings.Location), "macros.txt");

    // Every model's lines, read once from Location (G-Lite alone writes it); null until a read worked, and nothing is written before,
    // which would drop the lines not read.
    static Dictionary<string, string> lines;
    static string linesAt;

    readonly string prefix, unit;

    public MacroList(string model, string deviceUnit) { prefix = model + "."; unit = deviceUnit ?? ""; }

    static Dictionary<string, string> Lines()
    {
        if (lines != null && linesAt == Location) return lines;
        try
        {
            var read = new Dictionary<string, string>();
            Settings.Recover(Location);
            if (File.Exists(Location))
                foreach (var line in File.ReadAllLines(Location))
                {
                    int equalsAt = line.IndexOf('=');
                    if (equalsAt > 0) read[line.Substring(0, equalsAt)] = line.Substring(equalsAt + 1);
                }
            lines = read;
            linesAt = Location;
            return lines;
        }
        catch (IOException) { return new Dictionary<string, string>(); }
        catch (UnauthorizedAccessException) { return new Dictionary<string, string>(); }
    }

    static void Change(Action<Dictionary<string, string>> change)
    {
        var all = Lines();
        if (all != lines) return;
        change(all);
        if (!Settings.WriteLines(Location, all.Select(pair => pair.Key + "=" + pair.Value).ToArray()))
            Log.Add("macros", "error", "macros.txt not written");
    }

    public List<Entry> Entries()
    {
        var all = Lines();
        var entries = new List<Entry>();
        foreach (var pair in all)
        {
            int number, commaAt = pair.Value.IndexOf(',');
            if (!pair.Key.StartsWith(prefix) || !int.TryParse(pair.Key.Substring(prefix.Length), out number) || commaAt <= 0) continue;
            string hex = pair.Value.Substring(0, commaAt);
            if (hex.Length % 2 != 0 || !hex.All(Uri.IsHexDigit)) continue;
            string spots;
            entries.Add(new Entry
            {
                Number = number, Name = pair.Value.Substring(commaAt + 1), Body = Backups.Bytes(hex),
                Spots = all.TryGetValue(pair.Key + ".spots", out spots)
                    ? spots.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList() : new List<string>()
            });
        }
        return entries.OrderBy(entry => entry.Number).ToList();
    }

    // A new macro gets the next number; the number it was stored under is returned. Its spots stay.
    public int Store(int number, string name, byte[] body)
    {
        if (number <= 0) number = Entries().Select(entry => entry.Number).DefaultIfEmpty(0).Max() + 1;
        Change(all => all[prefix + number] = Macros.Key(body) + "," + name.Trim());
        return number;
    }

    public void Delete(int number)
    {
        Change(all => { all.Remove(prefix + number); all.Remove(prefix + number + ".spots"); });
    }

    string Spot(byte[] pointer) { return unit + ":" + Macros.Key(pointer); }

    // The entry a binding's macro is, steps the steps it holds (null: none): a new one's by the number in its header
    // (Macros.NewNumber); a pointer's by the spot this device was seen holding it at, while the steps there are the entry's; else the
    // first entry with those steps. Null when none.
    public Entry Owner(List<Entry> entries, byte[] binding, byte[] steps)
    {
        if (steps == null || binding == null) return null;
        Entry owner = null;
        if (Macros.IsNew(binding))
        {
            int number = Macros.NewNumber(binding);
            owner = entries.FirstOrDefault(entry => number > 0 && entry.Number == number);
        }
        else if (Macros.IsMacro(binding))
        {
            string spot = Spot(binding);
            owner = entries.FirstOrDefault(entry => entry.Spots.Contains(spot) && entry.Body.SequenceEqual(steps));
        }
        return owner ?? entries.FirstOrDefault(entry => entry.Body.SequenceEqual(steps));
    }

    // The entry numbered is this device's macro at pointer, and no other entry is.
    public void Remember(int number, byte[] pointer)
    {
        string spot = Spot(pointer);
        var entries = Entries();
        if (entries.All(entry => entry.Spots.Contains(spot) == (entry.Number == number))) return;
        Change(all =>
        {
            foreach (var entry in entries)
            {
                var spots = entry.Spots.Where(held => held != spot).ToList();
                if (entry.Number == number) spots.Add(spot);
                if (spots.Count == 0) all.Remove(prefix + entry.Number + ".spots");
                else all[prefix + entry.Number + ".spots"] = string.Join(" ", spots);
            }
        });
    }

    // The macros read (Macros.Read) that bindings point to.
    public void AddFound(Dictionary<string, byte[]> held, byte[][] bindings)
    {
        var keys = new HashSet<string>(bindings.Where(Macros.IsMacro).Select(Macros.Key));
        AddFound(held.Where(pair => keys.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value));
    }

    // Each macro read from the device, by pointer (Macros.Key): its entry (Owner) remembers the spot; one the list doesn't have is
    // added, named by what it presses, as G HUB's are.
    public void AddFound(Dictionary<string, byte[]> held)
    {
        foreach (var pair in held)
        {
            var steps = Macros.Parse(pair.Value);
            if (steps == null) continue;
            var pointer = Backups.Bytes(pair.Key);
            var owner = Owner(Entries(), pointer, pair.Value);
            Remember(owner != null ? owner.Number : Store(0, Macros.Describe(steps), pair.Value), pointer);
        }
    }

    // The entry of each new macro in bindings, by slot, before a save places them (RememberPlaced).
    public Dictionary<int, int> NewOwners(byte[][] bindings)
    {
        var owners = new Dictionary<int, int>();
        if (bindings == null) return owners;
        var entries = Entries();
        for (int slot = 0; slot < bindings.Length; slot++)
        {
            if (!Macros.IsNew(bindings[slot])) continue;
            var owner = Owner(entries, bindings[slot], Macros.NewBody(bindings[slot]));
            if (owner != null) owners[slot] = owner.Number;
        }
        return owners;
    }

    // After a save: each new macro's entry remembers the pointer it got.
    public void RememberPlaced(Dictionary<int, int> owners, byte[][] placed)
    {
        foreach (var pair in owners)
            if (placed != null && pair.Key < placed.Length && Macros.IsMacro(placed[pair.Key])) Remember(pair.Value, placed[pair.Key]);
    }
}
