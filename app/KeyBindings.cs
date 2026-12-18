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

    public static byte[] Record(int control, int modifiers, int usage) { return Record(control, Bindings.Key(modifiers, usage)); }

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

    public static bool IsKey(byte[] record) { var binding = Binding(record); return binding != null && binding[1] == 0x02; }

    public static string Describe(byte[] record)
    {
        var binding = Binding(record);
        return binding != null ? Bindings.Describe(binding) : "Another action, set in G HUB";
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
// page puts in Box and fills. The page keeps the bindings (gKeys).
sealed class KeyBindingsSection
{
    readonly KeyPicture picture;
    readonly Label heading;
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
        Box = Rows.Section(sheet, title, ref top, new RoundedBox(), Ui.RowHeight, out heading);
        Height = top;
    }

    public int Height { get; private set; }

    public bool Enabled { get; set; }

    public bool Shown { set { heading.Visible = Box.Visible = picture.Visible = value; } }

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
