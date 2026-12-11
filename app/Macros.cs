using System;
using System.Collections.Generic;
using System.Linq;

// Onboard macros in macro format 1 (0x8100 fn 0 byte 2): read to name them in the Bindings view, and new ones placed in free sectors
// on a mouse's save. docs/macros-plan.md has the steps, checked on a G502 HERO by PeriHub (MIT) and seen in a G815's sectors.
static class Macros
{
    // A macro longer than this, or a jump loop, reads as broken.
    const int MaxSteps = 2000;

    // A binding 00 <sector> <offset BE16> points to a macro (G815: 00 04 00 22).
    public static bool IsMacro(byte[] binding) { return binding != null && binding.Length == 4 && binding[0] == 0x00; }

    // A macro made here and not saved yet: 00, then its steps up to FF. Saving places it and puts a 4-byte pointer in its place.
    public static bool IsNew(byte[] binding) { return binding != null && binding.Length > 4 && binding[0] == 0x00; }

    // G HUB's way (docs/G815-G915.md): each key down, 50 ms, up, and 50 ms between keys. 12 bytes a key.
    public const int TapLength = 12, Delay = 50;

    // A macro of taps, each a modifiers byte and a key usage, as a binding IsNew takes.
    public static byte[] Taps(IList<byte[]> keys)
    {
        var bytes = new List<byte> { 0x00 };
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0) bytes.AddRange(new byte[] { 0x40, Delay >> 8, Delay & 0xFF });
            bytes.AddRange(new byte[] { 0x43, keys[i][0], keys[i][1], 0x40, Delay >> 8, Delay & 0xFF, 0x44, keys[i][0], keys[i][1] });
        }
        bytes.Add(0xFF);
        return bytes.ToArray();
    }

    public static string Key(byte[] binding) { return BitConverter.ToString(binding).Replace("-", ""); }

    // Each macro the bindings point to, named, by Key. One that can't be read or parsed is left out and shows as Macro.
    public static Dictionary<string, string> Read(Hidpp hidpp, byte[][] bindings, int sectorSize)
    {
        var names = new Dictionary<string, string>();
        if (bindings == null) return names;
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
            if (names.ContainsKey(key)) continue;
            try
            {
                var steps = Steps(readSector, binding[1], binding[2] << 8 | binding[3]);
                if (steps != null) names[key] = "Macro: " + Describe(steps);
            }
            catch (HidppError) { }
            catch (TimeoutException) { break; }
        }
        return names;
    }

    // The steps from sector and offset to FF, jumps followed and left out; null when broken.
    public static List<byte[]> Steps(Func<int, byte[]> readSector, int sector, int offset)
    {
        var steps = new List<byte[]>();
        var data = readSector(sector);
        while (steps.Count < MaxSteps)
        {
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
                data = readSector(sector);
                continue;
            }
            steps.Add(step);
            offset += length;
        }
        return null;
    }

    static readonly string[] MouseButtons = { "Left click", "Right click", "Middle click", "Back", "Forward" };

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
        string text = pressed.Count > 0 ? string.Join(", ", pressed) : "nothing";
        if (waits) text += released.Count > 0 ? "; on release: " + string.Join(", ", released) : ", held until released";
        return text + repeat;
    }

    // The Bindings view's text for a binding: a macro read by Read named, the rest as Bindings.Describe says.
    public static string Describe(byte[] binding, Dictionary<string, string> macros)
    {
        string name;
        if (IsNew(binding))
        {
            var steps = Steps(sector => binding.Skip(1).Concat(new byte[] { 0xFF, 0xFF }).ToArray(), 0, 0);
            return steps == null ? "Macro" : "Macro: " + Describe(steps);
        }
        if (macros != null && IsMacro(binding) && macros.TryGetValue(Key(binding), out name)) return name;
        return Bindings.Describe(binding);
    }

    // Every sector a macro uses, from where a binding points through its jumps; read even when the macro is broken.
    public static HashSet<int> SectorsUsed(Func<int, byte[]> readSector, byte[] binding)
    {
        var used = new HashSet<int>();
        Steps(sector => { used.Add(sector); return readSector(sector); }, binding[1], binding[2] << 8 | binding[3]);
        return used;
    }

    // Places each new macro in bindings (IsNew) in the free sectors, in order, each at an even offset, whole in one sector before its
    // CRC: a macro used twice is written once. Returns the sectors to write, each all FF but for its macros, CRC not set; the bindings
    // given come back with pointers in place of the new macros. Refuses when they don't fit.
    public static Dictionary<int, byte[]> Place(byte[][] bindings, IList<int> freeSectors, int sectorSize)
    {
        var sectors = new Dictionary<int, byte[]>();
        var placed = new Dictionary<string, byte[]>();
        int free = 0, offset = 0;
        for (int i = 0; i < bindings.Length; i++)
        {
            if (!IsNew(bindings[i])) continue;
            var steps = bindings[i].Skip(1).ToArray();
            string key = Key(steps);
            byte[] pointer;
            if (!placed.TryGetValue(key, out pointer))
            {
                if (steps.Length > sectorSize - 2) throw new RefusedException("A macro is too long for the mouse's memory");
                if (offset + steps.Length > sectorSize - 2) { free++; offset = 0; }
                if (free >= freeSectors.Count) throw new RefusedException("Not enough free memory on the mouse for the macros");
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
