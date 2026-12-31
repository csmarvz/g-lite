using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// The keys the Game mode key turns off, through 0x4522 (disable keys by usage; docs/G815-G915.md, tried on the G815): fn 3 clears the
// list, fn 1 adds USB keyboard usages, 16 per call, ended by 00. The firmware turns off the Windows and Menu keys itself, and the list
// only applies while Game mode is on. The keyboard keeps it until it loses power, so G-Lite sends it again at each load.
static class GameModeKeys
{
    // The picture the Game view's keys are picked on, ids passed to IdPicked; the keys the keyboard turns off itself are marked fixed.
    // The G915s' Fn key has the id the right Windows key has on the G815, and stays on.
    public static KeyPicture Picture(KeyLayout keys, bool controlBitmap)
    {
        var picture = new KeyPicture(keys) { Picking = true, GameModeKey = "Game", AccessibleName = "Game mode keys" };
        var keyNames = keys.KeyNames();
        var keyIds = keys.KeyIds();
        picture.FixedIds = controlBitmap ? new HashSet<int>() : new HashSet<int>(keyIds.Where((id, key) =>
            id >= 0 && AlwaysOff.Contains(Usage(id)) && keyNames[key] != "Fn"));
        // Only the keys named as G or media keys: the G512 X 75's light bar has ids in the G keys' range.
        var ownKeys = new HashSet<int>(keyIds.Where((id, key) => OwnCode(id) && OwnKeyNames.IsMatch(keyNames[key] ?? "")));
        picture.CanPick = id => (!OwnCode(id) || ownKeys.Contains(id)) && CanPick(Code(id), controlBitmap);
        picture.Label = (id, name) => Typed(Usage(id)) ?? name;
        return picture;
    }

    public static readonly int[] AlwaysOff = { 0xE3, 0xE7, 0x65 };

    // The keys on this layout with no usage (the G and media keys) that can be turned off: the Game view lists them with a toggle,
    // since the G keys send nothing to press into its field.
    public static List<int> Untyped(KeyLayout keys, bool controlBitmap)
    {
        var keyNames = keys.KeyNames();
        return keys.KeyIds().Where((id, key) => OwnCode(id) && OwnKeyNames.IsMatch(keyNames[key] ?? "") && CanPick(Code(id), controlBitmap))
            .Select(Code).Distinct().OrderBy(code => code).ToList();
    }

    // A Game view row's name for a code: the G and media keys by name, a key by what it types on this PC's layout, else Bindings'.
    public static string Name(int code)
    {
        if (code >= 0xB4 && code <= 0xBC) return "G" + (code - 0xB3);
        switch (code)
        {
            case 0x9B: return "Play";
            case 0x9C: return "Mute";
            case 0x9D: return "Next";
            case 0x9E: return "Previous";
            case 0x39: return "Caps Lock";
            case 0x64: return "Key left of Z";
            case 0x65: return "Menu";
            case 0xE0: return "Left Ctrl";
            case 0xE1: return "Left Shift";
            case 0xE2: return "Left Alt";
            case 0xE3: return "Left Windows";
            case 0xE4: return "Right Ctrl";
            case 0xE5: return "Right Shift";
            case 0xE6: return "Right Alt";
            case 0xE7: return "Right Windows";
        }
        string typed = Typed(code);
        if (!string.IsNullOrEmpty(typed) && typed.Trim() != "") return typed.ToUpper();
        return Bindings.KeyName(code);
    }

    [DllImport("user32.dll")]
    static extern short GetKeyState(int virtualKey);

    static bool Down(int virtualKey) { return GetKeyState(virtualKey) < 0; }

    public static bool OnLayout(KeyLayout keys, int code) { return keys.KeyIds().Any(id => id >= 0 && Code(id) == code); }

    // The usage of a key pressed in the Game or Analog view's field, 0 for one it can't name: Bindings' keys, and the ones a keystroke binding
    // leaves out (the modifiers, told left from right, Windows, Menu, Caps Lock, the ISO key). extended: Windows' extended-key flag,
    // which tells keypad Enter from Enter, and with Num Lock off the keypad (without it) from the arrows and the keys above them.
    public static int Pressed(Keys key, bool extended)
    {
        if (extended && key == Keys.Return) return 0x58;
        if (!extended)
            switch (key)
            {
                case Keys.End: return 0x59;
                case Keys.Down: return 0x5A;
                case Keys.PageDown: return 0x5B;
                case Keys.Left: return 0x5C;
                case Keys.Clear: return 0x5D;
                case Keys.Right: return 0x5E;
                case Keys.Home: return 0x5F;
                case Keys.Up: return 0x60;
                case Keys.PageUp: return 0x61;
                case Keys.Insert: return 0x62;
                case Keys.Delete: return 0x63;
            }
        switch (key)
        {
            case Keys.LShiftKey: return 0xE1;
            case Keys.RShiftKey: return 0xE5;
            case Keys.LControlKey: return 0xE0;
            case Keys.RControlKey: return 0xE4;
            case Keys.LMenu: return 0xE2;
            case Keys.RMenu: return 0xE6;
            case Keys.ShiftKey: return Down(0xA1) ? 0xE5 : 0xE1;
            case Keys.ControlKey: return Down(0xA3) ? 0xE4 : 0xE0;
            case Keys.Menu: return Down(0xA5) ? 0xE6 : 0xE2;
            case Keys.LWin: return 0xE3;
            case Keys.RWin: return 0xE7;
            case Keys.Apps: return 0x65;
            case Keys.CapsLock: return 0x39;
            case Keys.OemBackslash: return 0x64;
            // The media keys send consumer keys, kept by their lighting id (OwnCode).
            case Keys.MediaPlayPause: return 0x9B;
            case Keys.VolumeMute: return 0x9C;
            case Keys.MediaNextTrack: return 0x9D;
            case Keys.MediaPreviousTrack: return 0x9E;
        }
        int typed = TypedBy(key);
        return typed != 0 ? typed : Bindings.Usage(key);
    }

    // Lighting ids are USB usages minus 3 (KeyLayout.Iso), except the modifiers, 0x68-0x6F for usages E0-E7.
    public static int Usage(int lightingId)
    {
        if (lightingId >= 0x01 && lightingId <= 0x64) return lightingId + 3;
        if (lightingId >= 0x68 && lightingId <= 0x6F) return 0xE0 + lightingId - 0x68;
        return -1;
    }

    public static int LightingId(int usage)
    {
        if (usage >= 0x04 && usage <= 0x67) return usage - 3;
        if (usage >= 0xE0 && usage <= 0xE7) return 0x68 + usage - 0xE0;
        return -1;
    }

    // The G keys (G1-G9 0xB4-0xBC) and media keys (Play 0x9B, Mute 0x9C, Next 0x9D, Previous 0x9E) have no keyboard usage: the Game
    // view keeps them by their lighting id, which no usage it keeps collides with. Only a 0x4523 keyboard's list can hold them.
    static readonly Regex OwnKeyNames = new Regex("^(G[1-9]|Prev|Play|Next|Mute)$");

    static bool OwnCode(int lightingId) { return (lightingId >= 0x9B && lightingId <= 0x9E) || (lightingId >= 0xB4 && lightingId <= 0xBC); }

    // What the Game view keeps for a key: its usage, or its lighting id for the keys with none (OwnCode).
    public static int Code(int lightingId) { return OwnCode(lightingId) ? lightingId : Usage(lightingId); }

    public static int LightingIdOf(int code) { return OwnCode(code) ? code : LightingId(code); }

    // controlBitmap: a 0x4523 keyboard, whose list holds any key with a control, Windows and Menu too: the G515 leaves them on in
    // Game mode (tried).
    public static bool CanPick(int code, bool controlBitmap)
    {
        if (controlBitmap) return ControlCodes.ContainsValue(code) && LightingIdOf(code) >= 0;
        return code >= 0 && LightingId(code) >= 0 && !AlwaysOff.Contains(code);
    }

    public static List<int> Clean(IEnumerable<int> codes, bool controlBitmap)
    {
        return codes.Where(code => CanPick(code, controlBitmap)).Distinct().OrderBy(code => code).ToList();
    }

    // controlBitmap: the keyboard has 0x4523 instead of 0x4522 (the G515, the G915 X).
    // Without controlBitmap the codes are all usages (CanPick).
    public static void Send(Hidpp hidpp, IList<int> codes, bool controlBitmap)
    {
        if (controlBitmap) { hidpp.Call(hidpp.FeatureIndex(0x4523), 0, Bitmap(Controls(hidpp), codes)); return; }
        byte feature = hidpp.FeatureIndex(0x4522);
        hidpp.Call(feature, 3);
        foreach (var packet in Packets(codes)) hidpp.Call(feature, 1, packet);
    }

    // 0x4523 fn 0 takes a bitmap of the keyboard's control list (0x1B10), bit i for control i from the first byte's low bit: tried on
    // a G515 TKL, where byte 7 turned off A, D, G, J, L, à, Enter and End, controls 0x38-0x3F. 0x1B10 fn 0 counts the controls (128),
    // fn 1 gives eight ids (big endian) from an index. Some ids are Solaar's (F1 0x00F6, F2-F8 0x00EF-0x00F5, Tab 0x010C, Home
    // 0x0118); the others are placed from where they sit in the G515's list, which follows the key matrix: a row of keys takes turns
    // between two groups of eight (` at 0x08, 1 at 0x18, 2 at 0x09, 3 at 0x19 and so on). Ids where JIS keyboards have their extra
    // keys (0x017C, 0x017E, 0x017F, 0x0180) aren't listed, so those stay on. The full-size G915 X's list (docs/reports/g915x-40b5.txt)
    // adds the numpad, 0x016B-0x017B in usage order (Num Lock to the keypad's .), placed by its matrix like the others; G1-G9,
    // 0x018F-0x0197; and the media keys, 0x00E4-0x00E7 (Solaar's Previous, Play/Pause, Next, Mute). Untried.
    static readonly Dictionary<int, int> ControlCodes = MakeControlCodes();

    static Dictionary<int, int> MakeControlCodes()
    {
        var codes = new Dictionary<int, int>();
        for (int letter = 0; letter < 26; letter++) codes[0x0122 + letter] = 0x04 + letter;
        for (int digit = 1; digit <= 9; digit++) codes[0x0142 + digit] = 0x1D + digit;
        codes[0x0142] = 0x27;
        codes[0x00F6] = 0x3A;
        for (int key = 0; key < 7; key++) codes[0x00EF + key] = 0x3B + key;
        for (int key = 0; key < 4; key++) codes[0x014D + key] = 0x42 + key;
        int[] pairs =
        {
            0x0155, 0x28, 0x014C, 0x29, 0x0156, 0x2A, 0x010C, 0x2B, 0x0161, 0x2C, 0x0158, 0x2D, 0x0153, 0x2E, 0x015A, 0x2F,
            0x015B, 0x30, 0x011E, 0x31, 0x0169, 0x32, 0x015C, 0x33, 0x015D, 0x34, 0x010B, 0x35, 0x0160, 0x36, 0x015F, 0x37,
            0x015E, 0x38, 0x010D, 0x39, 0x004C, 0x46, 0x004E, 0x47, 0x004D, 0x48, 0x0116, 0x49, 0x0118, 0x4A, 0x011A, 0x4B,
            0x0117, 0x4C, 0x0119, 0x4D, 0x011B, 0x4E, 0x00EB, 0x4F, 0x00EC, 0x50, 0x0151, 0x51, 0x0152, 0x52, 0x016A, 0x64,
            0x004F, 0x65, 0x010F, 0xE0, 0x010E, 0xE1, 0x018B, 0xE2, 0x018C, 0xE3, 0x0114, 0xE4, 0x0115, 0xE5, 0x018D, 0xE6
        };
        for (int at = 0; at < pairs.Length; at += 2) codes[pairs[at]] = pairs[at + 1];
        for (int key = 0; key < 17; key++) codes[0x016B + key] = 0x53 + key;
        for (int key = 0; key < 9; key++) codes[0x018F + key] = 0xB4 + key;
        codes[0x00E4] = 0x9E; codes[0x00E5] = 0x9B; codes[0x00E6] = 0x9D; codes[0x00E7] = 0x9C;
        return codes;
    }

    // The usage of a control id, 0 for one not in ControlCodes; also how the G515's key bindings name their key (docs/G515.md).
    public static int ControlUsage(int controlId) { int code; return ControlCodes.TryGetValue(controlId, out code) ? code : 0; }

    public static byte[] Bitmap(int[] controls, IList<int> codes)
    {
        var bitmap = new byte[16];
        for (int index = 0; index < controls.Length && index < 128; index++)
        {
            int code;
            if (ControlCodes.TryGetValue(controls[index], out code) && codes.Contains(code))
                bitmap[index / 8] |= (byte)(1 << index % 8);
        }
        return bitmap;
    }

    // Read once per connection.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, int[]> ControlLists =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, int[]>();

    internal static int[] Controls(Hidpp hidpp)
    {
        return ControlLists.GetValue(hidpp, connection =>
        {
            byte feature = connection.FeatureIndex(0x1B10);
            int count = Math.Min((int)connection.Call(feature, 0)[0], 128);
            var controls = new int[count];
            for (int at = 0; at < count; at += 8)
            {
                var reply = connection.Call(feature, 1, (byte)at);
                for (int i = 0; i < 8 && at + i < count; i++) controls[at + i] = reply[i * 2] << 8 | reply[i * 2 + 1];
            }
            return controls;
        });
    }

    // A full packet has no 00 at its end: the keyboard takes 16 usages as the whole packet (OpenLogi).
    public static List<byte[]> Packets(IList<int> usages)
    {
        var packets = new List<byte[]>();
        for (int at = 0; at < usages.Count; at += 16)
        {
            var packet = new byte[16];
            for (int i = 0; i < 16 && at + i < usages.Count; i++) packet[i] = (byte)usages[at + i];
            packets.Add(packet);
        }
        return packets;
    }

    public static string ToText(IEnumerable<int> codes) { return string.Concat(codes.Select(code => code.ToString("X2"))); }

    public static List<int> FromText(string text, bool controlBitmap)
    {
        var codes = new List<int>();
        if (text == null) return codes;
        for (int at = 0; at + 1 < text.Length; at += 2)
        {
            int code;
            if (int.TryParse(text.Substring(at, 2), System.Globalization.NumberStyles.HexNumber, null, out code)) codes.Add(code);
        }
        return Clean(codes, controlBitmap);
    }

    // A preset ends in "!" and the codes in hex when it holds Game mode keys ("!" alone for none); one saved before has no "!" and
    // leaves the keys as they are (null). The last "!" counts, since a Screen zone's name may hold one.
    public static string Split(string preset, out string keys)
    {
        keys = null;
        int bang = preset.LastIndexOf('!');
        if (bang < 0) return preset;
        var tail = preset.Substring(bang + 1);
        if (tail.Length % 2 != 0 || !tail.All(Uri.IsHexDigit)) return preset;
        keys = tail;
        return preset.Substring(0, bang);
    }

    // What the key types with the Windows keyboard layout in use, for the keys whose legend depends on it (letters, digits and
    // punctuation); null for the others, which keep the picture's name. Scan codes are the PC set 1 codes of those usages.
    static readonly Dictionary<int, uint> ScanCodes = new Dictionary<int, uint>
    {
        { 0x04, 0x1E }, { 0x05, 0x30 }, { 0x06, 0x2E }, { 0x07, 0x20 }, { 0x08, 0x12 }, { 0x09, 0x21 }, { 0x0A, 0x22 }, { 0x0B, 0x23 },
        { 0x0C, 0x17 }, { 0x0D, 0x24 }, { 0x0E, 0x25 }, { 0x0F, 0x26 }, { 0x10, 0x32 }, { 0x11, 0x31 }, { 0x12, 0x18 }, { 0x13, 0x19 },
        { 0x14, 0x10 }, { 0x15, 0x13 }, { 0x16, 0x1F }, { 0x17, 0x14 }, { 0x18, 0x16 }, { 0x19, 0x2F }, { 0x1A, 0x11 }, { 0x1B, 0x2D },
        { 0x1C, 0x15 }, { 0x1D, 0x2C }, { 0x1E, 0x02 }, { 0x1F, 0x03 }, { 0x20, 0x04 }, { 0x21, 0x05 }, { 0x22, 0x06 }, { 0x23, 0x07 },
        { 0x24, 0x08 }, { 0x25, 0x09 }, { 0x26, 0x0A }, { 0x27, 0x0B }, { 0x2D, 0x0C }, { 0x2E, 0x0D }, { 0x2F, 0x1A }, { 0x30, 0x1B },
        { 0x31, 0x2B }, { 0x32, 0x2B }, { 0x33, 0x27 }, { 0x34, 0x28 }, { 0x35, 0x29 }, { 0x36, 0x33 }, { 0x37, 0x34 }, { 0x38, 0x35 },
        { 0x64, 0x56 }
    };

    [DllImport("user32.dll")]
    static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

    [DllImport("user32.dll")]
    static extern IntPtr GetKeyboardLayout(uint thread);

    // The usage of the key where Windows' keyboard layout has this virtual key: Z is where US has Y on a German one. 0 for one that
    // isn't among ScanCodes; mapped back, since the volume and keypad / keys share a scan code with a letter or /.
    static int TypedBy(Keys key)
    {
        try
        {
            var layout = GetKeyboardLayout(0);
            uint scanCode = MapVirtualKeyEx((uint)key, 0, layout);
            return scanCode == 0 || MapVirtualKeyEx(scanCode, 1, layout) != (uint)key ? 0
                : ScanCodes.FirstOrDefault(pair => pair.Value == scanCode).Key;
        }
        catch (Exception) { return 0; }
    }

    public static string Typed(int usage)
    {
        uint scanCode;
        if (!ScanCodes.TryGetValue(usage, out scanCode)) return null;
        try
        {
            var layout = GetKeyboardLayout(0);
            uint virtualKey = MapVirtualKeyEx(scanCode, 1, layout);
            uint typed = MapVirtualKeyEx(virtualKey, 2, layout) & 0xFFFF;
            return virtualKey == 0 || typed == 0 ? null : char.ToUpperInvariant((char)typed).ToString();
        }
        catch (Exception) { return null; }
    }
}

// While the Game or Analog view waits for a key: a low-level keyboard hook takes every key before Windows acts on it, so the Windows key, Menu
// and Print Screen are added instead of opening Start, the menu or the snipping tool (and Print Screen's key down, which a key event
// never shows, is seen). Every key down and up is swallowed while it's on; it ends (Finish) once the keys held are released, so
// Windows never sees a key come up it didn't see go down. AltGr's made-up Left Ctrl (scan code 0x21D) is left out.
sealed class KeyCatcher : IDisposable
{
    delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    struct KeyInfo { public int VirtualKey, ScanCode, Flags, Time; public IntPtr Extra; }

    [DllImport("user32.dll")]
    static extern IntPtr SetWindowsHookEx(int hookId, HookProc callback, IntPtr module, int thread);

    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("kernel32.dll")]
    static extern IntPtr GetModuleHandle(string name);

    const int KeyboardLowLevel = 13, KeyDownMessage = 0x100, SystemKeyDownMessage = 0x104;

    // Kept in a field: the hook calls it after the constructor returns, and a collected delegate would crash.
    readonly HookProc callback;
    // Every catcher whose hook is on: after Finish its page lets it go while a key is still held, and the collector took it with the
    // hook still calling it (G-Lite ended, 0xC000041D).
    static readonly HashSet<KeyCatcher> Hooked = new HashSet<KeyCatcher>();
    readonly Action<Keys, bool> pressed;
    readonly Action<Keys> released;
    readonly HashSet<int> held = new HashSet<int>();
    IntPtr hook;
    bool finishing;

    // Off in the self-test: the traces type their own keys, and a hook would take the keys typed on the real keyboard meanwhile.
    public static bool Off;

    // pressed (each key down once, and whether it's extended) and released (its up, optional) run inside the hook, which must return
    // quickly: callers post their work.
    public KeyCatcher(Action<Keys, bool> keyPressed, Action<Keys> keyReleased = null)
    {
        pressed = keyPressed;
        released = keyReleased;
        callback = OnKey;
        hook = Off ? IntPtr.Zero : SetWindowsHookEx(KeyboardLowLevel, callback, GetModuleHandle(null), 0);
        if (hook != IntPtr.Zero) Hooked.Add(this);
    }

    // An exception thrown out of a hook ends the process: none leaves it.
    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        try { return Handle(code, message, data); }
        catch (Exception ex)
        {
            Log.Add("", "error", "Catching keys: " + ex.Message);
            Dispose();
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }
    }

    IntPtr Handle(int code, IntPtr message, IntPtr data)
    {
        if (code < 0 || hook == IntPtr.Zero) return CallNextHookEx(IntPtr.Zero, code, message, data);
        var info = (KeyInfo)Marshal.PtrToStructure(data, typeof(KeyInfo));
        int kind = (int)message;
        if (kind == KeyDownMessage || kind == SystemKeyDownMessage)
        {
            bool repeat = !held.Add(info.VirtualKey);
            bool altGrControl = info.VirtualKey == 0xA2 && info.ScanCode == 0x21D;
            if (!repeat && !altGrControl && !finishing) pressed((Keys)info.VirtualKey, (info.Flags & 1) != 0);
        }
        else
        {
            if (held.Remove(info.VirtualKey) && released != null && !finishing) released((Keys)info.VirtualKey);
            if (finishing && held.Count == 0) Dispose();
        }
        return (IntPtr)1;
    }

    // Ends once no key is held, or after a second at most: an up the hook never sees (Ctrl + Alt + Del's, taken by the secure desktop)
    // would leave it swallowing every key.
    public void Finish()
    {
        finishing = true;
        if (held.Count == 0) { Dispose(); return; }
        var limit = new Timer { Interval = 1000 };
        limit.Tick += (s, e) => { limit.Dispose(); Dispose(); };
        limit.Start();
    }

    public void Dispose()
    {
        if (hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
        Hooked.Remove(this);
    }
}

// While the Game or Analog view waits for a key: a click anywhere but its field cancels (every key is taken, Esc too). Most of the window takes
// no focus (labels, the picture, blank space), so the field wouldn't lose it.
sealed class ClickOutside : IMessageFilter
{
    readonly Control[] fields;
    readonly Action clicked;

    public ClickOutside(Action onClick, params Control[] watchedFields) { fields = watchedFields; clicked = onClick; }

    public bool PreFilterMessage(ref Message message)
    {
        // Left, right and middle button down, in a window's client area or its frame.
        bool press = message.Msg == 0x201 || message.Msg == 0x204 || message.Msg == 0x207 || message.Msg == 0xA1 || message.Msg == 0xA4;
        if (!press || fields.Any(field => field.IsDisposed)) return false;
        for (var control = Control.FromHandle(message.HWnd); control != null; control = control.Parent)
            if (fields.Contains(control)) return false;
        clicked();
        return false;
    }
}

// An Add button that turns into a field waiting for a key (the Game and Analog views), until one it accepts is pressed, a click
// elsewhere, or the window or the view is left.
sealed class AddKeyButton
{
    readonly Control page;
    readonly FlatButton add;
    readonly TextField keyField;
    // Whether a USB usage has a place in the list; any other key is ignored, and the wait goes on.
    readonly Func<int, bool> accepts;
    KeyCatcher catcher;
    ClickOutside clicks;
    Form watchedForm;

    public bool Recording { get; private set; }

    // The wait began or ended: the section shows itself again.
    public event Action RecordingChanged;
    // The usage of the key pressed.
    public event Action<int> Added;

    public AddKeyButton(Control page, Control box, string accessibleName, int left, int top, Func<int, bool> accepts)
    {
        this.page = page;
        this.accepts = accepts;
        add = Ui.Add(box, new FlatButton { Text = "Add", AccessibleName = accessibleName }, left, top, Rows.ButtonWidth, Rows.ControlHeight);
        add.Click += (s, e) => Record(true);
        keyField = Ui.Add(box, new TextField { Visible = false }, left, top, Rows.ButtonWidth, Rows.ControlHeight);
        keyField.Box.AccessibleName = accessibleName;
        // Hidden after a wait, the field can keep the focus: Tab then has to leave it.
        keyField.Box.PreviewKeyDown += (s, e) => { if (Recording) e.IsInputKey = true; };
        // Only if the hook didn't start, which takes every key first.
        keyField.Box.KeyDown += (s, e) =>
        {
            if (!Recording) return;
            e.Handled = e.SuppressKeyPress = true;
            KeyPressed(e.KeyCode, true);
        };
        keyField.Box.LostFocus += (s, e) => EndWait();
        // Another view: the wait ends. Hiding the page or the window raises nothing here, so the page calls EndWait from Hidden.
        box.VisibleChanged += (s, e) => { if (!box.Visible) EndWait(); };
        box.Disposed += (s, e) => EndCatch();
    }

    // top in the page's pixels.
    public int Top { set { add.Top = keyField.Top = value; } }

    public void Show(bool visible, bool enabled)
    {
        add.Visible = visible && !Recording;
        add.Enabled = enabled;
        keyField.Visible = visible && Recording;
    }

    void Record(bool on)
    {
        Recording = on;
        EndCatch();
        RecordingChanged();
        if (!on) return;
        keyField.Box.Text = "";
        keyField.Box.Focus();
        catcher = new KeyCatcher((key, extended) => page.BeginInvoke((Action)(() => KeyPressed(key, extended))));
        clicks = new ClickOutside(() => page.BeginInvoke((Action)EndWait), keyField.Box);
        Application.AddMessageFilter(clicks);
        watchedForm = page.FindForm();
        if (watchedForm != null) watchedForm.Deactivate += WindowLeft;
    }

    void EndCatch()
    {
        if (catcher != null) { catcher.Finish(); catcher = null; }
        if (clicks != null) { Application.RemoveMessageFilter(clicks); clicks = null; }
        if (watchedForm != null) { watchedForm.Deactivate -= WindowLeft; watchedForm = null; }
    }

    void WindowLeft(object sender, EventArgs e) { EndWait(); }

    public void EndWait() { if (Recording) Record(false); }

    void KeyPressed(Keys key, bool extended)
    {
        if (!Recording) return;
        int usage = GameModeKeys.Pressed(key, extended);
        // One scan code: \ on an ANSI keyboard, the key left of Enter on an ISO one.
        if (usage == 0x31 && !accepts(usage)) usage = 0x32;
        if (usage == 0 || !accepts(usage)) return;
        bool focused = keyField.Box.Focused;
        Record(false);
        if (focused && add.CanFocus) add.Focus();
        Added(usage);
    }
}

// The Game view of the keyboard screens (KeyboardPage, ZonesPage): the picture to pick keys on, in the sticky picture's place, and the
// Game mode section: the note, Keys turned off with Add and Clear all, a row per key with Remove, and a toggle per key with no usage.
// The list is kept as gamemode.<device> in settings.txt; the page sends it (Changed), keeps it in presets and shows the view (Shown).
sealed class GameModeSection
{
    // The rows are made with the page, which is built at 100% and scaled once.
    const int RowsMax = 30, NotePadding = 14;
    readonly DevicePage page;
    readonly bool controlBitmap;
    readonly string settingKey;
    readonly KeyPicture picture;
    readonly Label heading;
    readonly RoundedBox box;
    readonly RowText keysTitle;
    readonly FlatButton clear;
    readonly AddKeyButton add;
    readonly RowText[] keyNames = new RowText[RowsMax];
    readonly FlatButton[] removes = new FlatButton[RowsMax];
    // The G and media keys, a toggle each (GameModeKeys.Untyped); the rows list the other keys (typed).
    readonly List<int> untyped;
    readonly List<RowText> untypedNames = new List<RowText>();
    readonly List<Toggle> toggles = new List<Toggle>();
    readonly int rowsTop;
    KeyLayout layout;
    List<int> typed = new List<int>();
    // Replaced, never changed in place, since the page reads it on its queue.
    volatile List<int> keys;

    // After a change, from the section or a preset: the page sends the list and marks its preset edited.
    public event Action<List<int>> Changed;
    // Height changed: the page fits Body to it while the Game view shows.
    public event Action HeightChanged;

    public GameModeSection(DevicePage page, Control sheet, KeyLayout keyLayout, bool bitmap, string note, string setting, int pictureTop,
        int pictureHeight)
    {
        this.page = page;
        layout = keyLayout;
        controlBitmap = bitmap;
        settingKey = setting;
        keys = GameModeKeys.FromText(Settings.Get(settingKey), controlBitmap);
        picture = Ui.Add(page, GameModeKeys.Picture(layout, controlBitmap), 20, pictureTop, Rows.Width, pictureHeight);
        picture.Visible = false;
        picture.IdPicked += id =>
        {
            var list = keys.ToList();
            int code = GameModeKeys.Code(id);
            if (!list.Remove(code)) list.Add(code);
            Set(list);
        };
        const int rowHeight = Ui.RowHeight;
        int top = 0, noteHeight = Rows.NoteHeight(note) + 2 * NotePadding;
        box = Rows.Section(sheet, "Game mode", ref top, new RoundedBox(), noteHeight + rowHeight, out heading);
        Height = top;
        Rows.Note(box, NotePadding, note);
        keysTitle = Rows.Row(box, noteHeight, "Keys turned off", "");
        clear = Rows.Button(box, noteHeight, "Clear all", "Clear the Game mode keys");
        clear.Click += (s, e) => Set(new int[0]);
        rowsTop = noteHeight + rowHeight;
        for (int i = 0; i < RowsMax; i++)
        {
            int row = i, rowTop = rowsTop + i * rowHeight;
            keyNames[i] = Rows.Row(box, rowTop, "", "");
            removes[i] = Rows.Button(box, rowTop, "Remove", "Remove the key");
            keyNames[i].Title.Visible = removes[i].Visible = false;
            removes[i].Click += (s, e) =>
            {
                if (row < typed.Count) { int code = typed[row]; Set(keys.Where(listed => listed != code)); }
            };
        }
        untyped = GameModeKeys.Untyped(layout, controlBitmap);
        foreach (int untypedCode in untyped)
        {
            int code = untypedCode;
            untypedNames.Add(Rows.Row(box, rowsTop, GameModeKeys.Name(code), ""));
            var toggle = Rows.Toggle(box, rowsTop, GameModeKeys.Name(code));
            toggle.Changed += () =>
            {
                if (toggle.Checked) Set(keys.Concat(new[] { code }));
                else Set(keys.Where(listed => listed != code));
            };
            toggles.Add(toggle);
        }
        // Add on the first row, left of Clear all, so it's there however many keys are listed; the field takes its place.
        int addLeft = Rows.Width - Rows.Inset - 2 * Rows.ButtonWidth - 8, addTop = noteHeight + (rowHeight - Rows.ControlHeight) / 2;
        // A key of another keyboard, or one this layout lacks, has no place in its list.
        add = new AddKeyButton(page, box, "Add a key to turn off", addLeft, addTop,
            usage => GameModeKeys.CanPick(usage, controlBitmap) && GameModeKeys.OnLayout(layout, usage));
        add.RecordingChanged += Show;
        add.Added += usage => Set(keys.Concat(new[] { usage }));
    }

    public List<int> KeyCodes { get { return keys; } }

    public string Text { get { return GameModeKeys.ToText(keys); } }

    // In design units.
    public int Height { get; private set; }

    public bool Shown { set { heading.Visible = box.Visible = picture.Visible = value; } }

    public void SetText(string text) { Set(GameModeKeys.FromText(text, controlBitmap)); }

    public void Set(IEnumerable<int> newKeys)
    {
        var list = GameModeKeys.Clean(newKeys, controlBitmap);
        if (list.SequenceEqual(keys)) return;
        keys = list;
        var text = GameModeKeys.ToText(list);
        if (text == "") Settings.Remove(settingKey); else Settings.Set(settingKey, text);
        if (Changed != null) Changed(list);
        Show();
    }

    // The ISO model, once the keyboard says it has that layout.
    public void SetLayout(KeyLayout keyLayout)
    {
        layout = keyLayout;
        picture.SetModel(keyLayout);
    }

    // The keyboard forgets its list when it loses power: the page sends it again whenever a connection opens.
    public void Send(Hidpp hidpp, string deviceLabel)
    {
        var list = keys;
        if (list.Count == 0) return;
        try { GameModeKeys.Send(hidpp, list, controlBitmap); }
        catch (HidppError ex) { Log.Add(deviceLabel, "error", "Game mode keys: " + ex.Message); }
    }

    public void Show()
    {
        picture.PickedIds = new HashSet<int>(keys.Select(GameModeKeys.LightingIdOf));
        picture.Invalidate();
        clear.Enabled = keys.Count > 0;
        typed = keys.Where(code => !untyped.Contains(code)).ToList();
        int shown = Math.Min(RowsMax, typed.Count);
        for (int i = 0; i < RowsMax; i++)
        {
            bool on = i < shown;
            keyNames[i].Title.Visible = removes[i].Visible = on;
            if (!on) continue;
            keyNames[i].Title.Text = GameModeKeys.Name(typed[i]);
            removes[i].AccessibleName = "Remove " + keyNames[i].Title.Text;
        }
        keysTitle.Title.Text = add.Recording ? "Press the key" : "Keys turned off";
        add.Show(true, shown < RowsMax);
        for (int i = 0; i < toggles.Count; i++)
        {
            int rowTop = rowsTop + (shown + i) * Ui.RowHeight;
            untypedNames[i].Title.Top = page.Scaled(rowTop);
            toggles[i].Top = page.Scaled(rowTop + (Ui.RowHeight - Rows.ToggleHeight) / 2);
            toggles[i].Checked = keys.Contains(untyped[i]);
        }
        int boxHeight = rowsTop + (shown + toggles.Count) * Ui.RowHeight;
        box.Height = page.Scaled(boxHeight);
        Height = Rows.TitleGap + boxHeight + Rows.SectionGap;
        box.Invalidate(true);
        if (HeightChanged != null) HeightChanged();
    }

    public void EndWait() { add.EndWait(); }
}
