using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

class TraceHost : Form
{
    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var createParams = base.CreateParams;
            createParams.ExStyle |= 0x08000000 | 0x80;
            return createParams;
        }
    }
}

class Script : IDisposable
{
    readonly List<string> lines = new List<string>();
    readonly object gate = new object();
    readonly TraceHost host;
    bool inStep;
    public readonly Control Page;

    public Script(Func<Control> make)
    {
        lines.Add("open");
        Hidpp.Tap = text => { lock (gate) lines.Add("  " + text); };
        host = new TraceHost
        {
            ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000),
            FormBorderStyle = FormBorderStyle.None, Opacity = 0, ClientSize = new Size(656, 730)
        };
        try
        {
            Page = make();
            Page.Bounds = new Rectangle(0, 0, 656, 730);
            host.Controls.Add(Page);
            host.Show();
            ((IPage)Page).Shown();
            Wait();
            Add("  = " + State());
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Text
    {
        get { lock (gate) return string.Join("\n", lines) + "\n"; }
    }

    void Add(string text) { lock (gate) lines.Add(text); }

    public static bool Timing;

    // A step inside another isn't written or waited for: it comes while the page still works on what the outer one started.
    public void Do(string what, Action action)
    {
        if (inStep) { action(); return; }
        Add(what);
        var started = DateTime.UtcNow;
        inStep = true;
        try { action(); }
        finally { inStep = false; }
        Wait();
        if (Timing) Console.WriteLine("  " + what + " " + (int)(DateTime.UtcNow - started).TotalMilliseconds + " ms");
        Add("  = " + State());
    }

    public void Press(string name) { Do("press " + name, () => Find<DrawnControl>(name).Press()); }

    public void Pick(string name, string item)
    {
        Do("pick " + name + " " + item, () =>
        {
            var picker = All<SegmentedPicker>().FirstOrDefault(control => control.Visible && control.AccessibleName == name);
            if (picker != null) { picker.Pick(Index(picker.Items.ToList(), item, name)); return; }
            var drop = Find<Dropdown>(name);
            drop.Pick(Index(drop.Items, item, name));
        });
    }

    // The item a picker shows picked.
    public string Picked(string name)
    {
        var picker = All<SegmentedPicker>().First(control => control.Visible && control.AccessibleName == name);
        return picker.Items[picker.Index];
    }

    // A stage's DPI slider shows once the picked stage is picked again.
    void OpenSlider(string name)
    {
        if (name == "DPI" && !All<Slider>().Any(slider => slider.Visible && slider.AccessibleName == name))
            Pick("DPI stage", Picked("DPI stage"));
    }

    public void Slide(string name, int value)
    {
        OpenSlider(name);
        Do("slide " + name + " " + value, () =>
        {
            var slider = Find<Slider>(name);
            if (!slider.Enabled) throw new InvalidOperationException(name + " can't be changed now");
            slider.SetValue(value);
        });
    }

    // A DPI typed in the picked stage's box.
    public void TypeDpi(string text)
    {
        OpenSlider("DPI");
        Do("type DPI " + text, () =>
        {
            var picker = Find<SegmentedPicker>("DPI stage");
            picker.Controls.OfType<TextBox>().First().Text = text;
            picker.EndEdit(true);
        });
    }

    // A drag with the left button: pressed where the first value is, moved to the others, then let go, each a step. A press near the
    // thumb grabs it, shifting the values by the grab, and they land on the nearest pixel: the state recorded says where.
    public void Drag(string name, params int[] values) { DragWhile(name, null, null, values); }

    // With something else happening before it's let go.
    public void DragWhile(string name, string what, Action happens, params int[] values)
    {
        OpenSlider(name);
        var slider = Find<Slider>(name);
        var mouse = new Func<string, int, Action>((handler, value) => () =>
        {
            var at = (float)typeof(Slider).GetMethod("X", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(slider, new object[] { value });
            typeof(Slider).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(slider, new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)Math.Round(at), slider.Height / 2, 0) });
        });
        for (int i = 0; i < values.Length; i++)
            Do((i == 0 ? "press " : "drag ") + name, mouse(i == 0 ? "OnMouseDown" : "OnMouseMove", values[i]));
        if (happens != null) Do(what, happens);
        Do("let go of " + name, mouse("OnMouseUp", values[values.Length - 1]));
    }

    // Whether a key of the visible picking picture can be picked, without picking it.
    public bool CanClick(string key)
    {
        return All<KeyPicture>().Single(picture => picture.Visible && picture.Picking).CanPress(key);
    }

    public void Click(string key)
    {
        Do("click " + key, () => All<KeyPicture>().Single(picture => picture.Visible && picture.Picking).PressKey(key));
    }

    public void Type(string text) { Do("type " + text, () => All<TextField>().First(field => field.Visible).Box.Text = text); }

    public void Menu(string button, string item)
    {
        Do("menu " + button + " > " + item, () => PickInMenu(button, item, () => Find<DrawnControl>(button).Press()));
    }

    // The backups menu's first one, the newest, whose text holds its time.
    public void RestoreNewest(string button)
    {
        Do("menu " + button + " > the newest backup", () => PickInMenu(button, null, () => Find<DrawnControl>(button).Press()));
    }

    // A dropdown's item that opens a menu (Macros, picked as the traces pick, without its submenu), then an item of the menu.
    public void PickInMenu(string name, string item, string menuItem)
    {
        Do("pick " + name + " " + item + " > " + menuItem, () =>
        {
            var drop = Find<Dropdown>(name);
            PickInMenu(name + " " + item, menuItem, () => drop.Pick(Index(drop.Items, item, name)));
        });
    }

    // Keys pressed and let go on a control, each down then up, as Windows sends them to the control with the focus.
    public void PressKeys(string name, string what, params Keys[] keys)
    {
        Do("keys " + what, () =>
        {
            var control = Find<Control>(name);
            foreach (var key in keys)
                foreach (var handler in new[] { "OnKeyDown", "OnKeyUp" })
                    control.GetType().GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(control, new object[] { new KeyEventArgs(key) });
        });
    }

    // Keys as a person types them, which Record hears: each key's modifiers down first, the key down and up, then the modifiers up.
    public void TypeKeys(string name, string what, params Keys[] keys)
    {
        Do("type keys " + what, () =>
        {
            var control = Find<Control>(name);
            Action<string, Keys> send = (handler, key) => control.GetType().GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { new KeyEventArgs(key) });
            foreach (var key in keys)
            {
                var modifiers = new[] { Keys.Control, Keys.Shift, Keys.Alt }.Where(modifier => (key & modifier) != 0).ToList();
                var modifierKeys = modifiers.Select(modifier => modifier == Keys.Control ? Keys.ControlKey : modifier == Keys.Shift ? Keys.ShiftKey : Keys.Menu).ToList();
                for (int i = 0; i < modifiers.Count; i++) send("OnKeyDown", modifierKeys[i] | key & Keys.Modifiers);
                send("OnKeyDown", key);
                send("OnKeyUp", key);
                for (int i = modifiers.Count - 1; i >= 0; i--) send("OnKeyUp", modifierKeys[i]);
            }
        });
    }

    // A right click on a picker's segment, then an item of its menu.
    public void RightClick(string name, string segment, string item)
    {
        Do("right-click " + name + " " + segment + " > " + item, () =>
        {
            var picker = Find<SegmentedPicker>(name);
            PickInMenu(name + " " + segment, item, () => picker.AskMenu(Index(picker.Items.ToList(), segment, name)));
        });
    }

    void PickInMenu(string button, string item, Action open)
    {
        ContextMenuStrip menu = null;
        Ui.Popped = popped => menu = popped;
        try { open(); }
        finally { Ui.Popped = null; }
        if (menu == null) throw new InvalidOperationException(button + " didn't open a menu");
        var items = menu.Items.OfType<ToolStripMenuItem>().ToList();
        Add("  menu: " + NormalizeForTrace(string.Join(" | ", items.Select(i => i.Text + (i.Enabled ? "" : " (off)")))));
        // The backups come after their heading, and the factory restore before it.
        var picked = item != null ? items.FirstOrDefault(i => i.Text == item)
            : items.SkipWhile(i => i.Text != "Restore a backup").FirstOrDefault(i => i.Enabled);
        if (picked == null) throw new InvalidOperationException(button + " has no " + (item ?? "backup"));
        if (!picked.Enabled) throw new InvalidOperationException(item + " is off");
        picked.PerformClick();
        menu.Dispose();
    }

    // Inside a step: the page works until its status line shows this.
    public void Until(string status) { Until(() => All<StatusLine>().Any(line => line.Shown == status), "the status never was " + status); }

    public void Until(Func<bool> reached, string failure)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        Slower(() =>
        {
            while (!reached())
            {
                if (DateTime.UtcNow > end) throw new TimeoutException(failure);
                Application.DoEvents();
            }
        });
    }

    // The fake device answers slower while the page is watched, or a whole read would pass between two looks.
    static void Slower(Action watch)
    {
        int latency = Latency.Ms;
        Latency.Ms = 2;
        try { watch(); }
        finally { Latency.Ms = latency; }
    }

    // Inside a step: until the page works on what was changed.
    public void UntilWorking()
    {
        Slower(() => { while (((IPage)Page).Queue.IsCompleted) Application.DoEvents(); });
    }

    // Inside a step: the button is off, and stays off until the page's work is done.
    public void StaysOff(string name)
    {
        var button = Find<DrawnControl>(name);
        Slower(() =>
        {
            bool done;
            do
            {
                done = ((IPage)Page).Queue.IsCompleted;
                Application.DoEvents();
                if (button.Enabled) throw new InvalidOperationException(button.Text + " came on");
            }
            while (!done || !((IPage)Page).Queue.IsCompleted);
        });
    }

    // Inside a step, right after a restore: the whole screen is off until the device is read back.
    public void OffUntilRead()
    {
        if (Page.Enabled) throw new InvalidOperationException("the screen is on during a restore");
        Until(() => Page.Enabled, "the screen stayed off after a restore");
        if (!((IPage)Page).Queue.IsCompleted) throw new InvalidOperationException("the screen came on before the device was read");
    }

    static int Index(List<string> items, string item, string name)
    {
        int i = items.IndexOf(item);
        if (i < 0) throw new InvalidOperationException(name + " has no " + item + " (" + string.Join(", ", items) + ")");
        return i;
    }

    IEnumerable<T> All<T>() where T : Control
    {
        var stack = new Stack<Control>();
        stack.Push(Page);
        while (stack.Count > 0)
        {
            var control = stack.Pop();
            if (control is T) yield return (T)control;
            foreach (Control child in control.Controls) stack.Push(child);
        }
    }

    T Find<T>(string name) where T : Control
    {
        var found = All<T>().Where(control => control.Visible && (control.AccessibleName == name || control.Text == name)).ToList();
        // A keyboard's key row (G1's dropdown) shows once the key is picked on the Bindings view's picture, as OpenSlider does for a
        // stage: picked here, unlogged, so the traces read as before.
        var picture = found.Count == 0 ? All<KeyPicture>().FirstOrDefault(shown => shown.Visible && shown.Picking && shown.CanPress(name)) : null;
        if (picture != null)
        {
            picture.PressKey(name);
            found = All<T>().Where(control => control.Visible && (control.AccessibleName == name || control.Text == name)).ToList();
        }
        if (found.Count == 0) throw new InvalidOperationException("no " + name + " on the screen");
        if (found.Count > 1) throw new InvalidOperationException(found.Count + " controls named " + name + " on the screen");
        return found[0];
    }

    // Until the page has nothing left to do: its queue is empty, no send or capture waits (Busy), and 30 ms brought no new line. Work a
    // page does elsewhere (a timer, another thread) must show in its Busy, or it lands in the next step.
    public void Wait()
    {
        var page = Page as DevicePage;
        var queue = ((IPage)Page).Queue;
        var end = DateTime.UtcNow.AddSeconds(20);
        int count = -1;
        var still = DateTime.UtcNow;
        while (true)
        {
            Application.DoEvents();
            Thread.Sleep(5);
            queue = ((IPage)Page).Queue;
            int lineCount;
            lock (gate) lineCount = lines.Count;
            if (lineCount != count || !queue.IsCompleted || (page != null && page.Busy)) { count = lineCount; still = DateTime.UtcNow; }
            else if ((DateTime.UtcNow - still).TotalMilliseconds > 30) return;
            if (DateTime.UtcNow > end) throw new TimeoutException("the screen didn't settle");
        }
    }

    Point Where(Control control)
    {
        var offset = Point.Empty;
        for (var ancestor = control; ancestor != null && ancestor != Page; ancestor = ancestor.Parent)
            offset.Offset(ancestor.Left, ancestor.Top);
        return offset;
    }

    string State()
    {
        var parts = new List<string>();
        var status = All<StatusLine>().FirstOrDefault(line => line.Visible);
        parts.Add("status " + (status == null ? "-" : "\"" + status.Shown + "\"" + (status.Cut ? " (cut)" : "") + (status.Error ? " (red)" : "")));
        var visibleControls = All<Control>()
            .Where(control => control.Visible)
            .OrderBy(control => Where(control).Y)
            .ThenBy(control => Where(control).X);
        foreach (var control in visibleControls)
        {
            string disabled = control.Enabled ? "" : " (off)";
            if (control is FlatButton && control.Text != "") parts.Add("[" + control.Text + disabled + "]");
            else if (control is SegmentedPicker)
            {
                var picker = (SegmentedPicker)control;
                parts.Add(control.AccessibleName + "="
                    + (picker.Index >= 0 && picker.Index < picker.Items.Length ? picker.Items[picker.Index] : "-") + disabled
                    + (picker.Marked >= 0 && picker.Marked < picker.Items.Length ? " (marked " + picker.Items[picker.Marked] + ")" : "")
                    + (picker.Off.Length == 0
                        ? ""
                        : " (no "
                            + string.Join(", ", picker.Off.Where(i => i >= 0 && i < picker.Items.Length).Select(i => picker.Items[i]))
                            + ")"));
            }
            else if (control is Dropdown)
            {
                var dropdown = (Dropdown)control;
                parts.Add(control.AccessibleName + "="
                    + (control.AccessibleName == "Monitor" ? "<monitor>" : control.Text == "" ? "-" : control.Text) + disabled
                    + (dropdown.Off.Length == 0
                        ? ""
                        : " (no " + string.Join(", ", dropdown.Off.Where(i => i >= 0 && i < dropdown.Items.Count).Select(i => dropdown.Items[i]))
                            + ")"));
            }
            else if (control is Slider) parts.Add(control.AccessibleName + "=" + ((Slider)control).Value + disabled);
            else if (control is Toggle) parts.Add(control.AccessibleName + "=" + (((Toggle)control).Checked ? "on" : "off") + disabled);
            else if (control is Swatch && ((Swatch)control).On) parts.Add("<" + control.AccessibleName + ">");
            else if (control is KeyPicture && ((KeyPicture)control).Picking)
                parts.Add(control.AccessibleName + "=" + (((KeyPicture)control).PickedText == "" ? "-" : ((KeyPicture)control).PickedText));
        }
        return NormalizeForTrace(string.Join(" ", parts));
    }

    static string NormalizeForTrace(string text)
    {
        text = Regex.Replace(text, @"\d{1,2} [A-Z][a-z]{2} \d{2}:\d{2}", "<when>");
        return Regex.Replace(text, @"\b\d{2}:\d{2}\b", "<time>");
    }

    // GLITE_SHOTS names a folder for a picture of each script's screen as it ends, tall enough for every row: to look at a layout
    // without the window (ShotName, set by Traces.Run, then a count).
    public static string ShotFolder, ShotName;
    static int shotCount;

    void SaveShot()
    {
        if (ShotFolder == null || Page == null) return;
        host.ClientSize = new Size(656, 1500);
        Page.Bounds = new Rectangle(0, 0, 656, 1500);
        Application.DoEvents();
        using (var image = new Bitmap(Page.Width, Page.Height))
        {
            Page.DrawToBitmap(image, new Rectangle(Point.Empty, Page.Size));
            image.Save(Path.Combine(ShotFolder, ShotName + "-" + ++shotCount + ".png"));
        }
    }

    public void Dispose()
    {
        try { SaveShot(); } catch (Exception ex) { Console.WriteLine("shot " + ShotName + ": " + ex.Message); }
        Hidpp.Tap = null;
        Ui.Popped = null;
        host.Close();
        if (Page != null) Page.Dispose();
        host.Dispose();
    }
}

static class Traces
{
    static readonly int[] Keyboard = { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 };

    static Script Begin(Func<Control> make)
    {
        return last = new Script(make);
    }

    static void Fresh()
    {
        last = null;
        KeyboardPage.TestDynamicLighting = 0;
        Settings.Location = Path.GetTempFileName();
        Settings.Init();
        MacroList.Location = Path.GetTempFileName();
        KeyCatcher.Off = true;
        Backups.Root = Path.Combine(Path.GetTempPath(), "glite-traces-" + Guid.NewGuid().ToString("N"));
        Log.File = Path.GetTempFileName();
        WindowHelpers.TestIdle = 0;
        Presence.Set(false, false);
        DevicePage.Manual = true;
    }

    static Script last;
    // Whether the traces' G HUB runs (LogitechSoftware.Running); its Stop ends it.
    static bool hostRunning;

    static string G515()
    {
        var device = new FakeHidpp();
        var found = new FoundDevice
        {
            Key = "trace|g515", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4, Features = Keyboard
        };
        KeyboardPage page = null;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Slide("Brightness", 40);
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 30);
            script.Press("Revert changes");
            script.Pick("Effect", "Static");
            script.Press("Color 3080FF");
            script.Pick("Dim after", "1 min");
            script.Press("Save to keyboard");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Night");
            script.Press("Save");
            script.Press("Color FFD000");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Night");
            script.Press("Update");
            script.Pick("Effect", "Wave");
            script.Do("idle 70 s", () => { WindowHelpers.TestIdle = 70; page.Watch(); });
            script.Do("idle 4000 s", () => { WindowHelpers.TestIdle = 4000; page.Watch(); });
            script.Do("back", () => { WindowHelpers.TestIdle = 0; page.Watch(); });
            script.Do("lock", () => Presence.Set(true, false));
            script.Do("unlock", () => Presence.Set(false, false));
            script.Do("power cycle", () => { device.PowerCycle(); for (int i = 0; i < 6; i++) page.Watch(); });
            script.Menu("Backups", "Factory reset");
            script.Pick("Effect", "Cycle");
            // A live effect sends nothing until its timer draws a frame; Cycle after it gives the keyboard its lighting back.
            script.Pick("Effect", "Rain");
            script.Pick("Effect", "Aurora");
            script.Pick("Effect", "Audio");
            script.Press("Solid color");
            script.Pick("Effect", "Cycle");
            script.Do("Windows shuts down", () => page.ToOnboard());
            // Pulsar Point live over a saved Cycle, then on a keyboard that doesn't list it: the saved lighting until a save.
            script.Press("Save to keyboard");
            script.Pick("Effect", "Pulsar Point");
            script.Slide("Brightness", 60);
            script.Do("idle 70 s", () => { WindowHelpers.TestIdle = 70; page.Watch(); });
            script.Do("back", () => { WindowHelpers.TestIdle = 0; page.Watch(); });
            script.Pick("Effect", "Static");
            script.Pick("Effect", "Pulsar Point");
            script.Press("Save to keyboard");
            return script.Text + UnlistedPulsarPoint(found);
        }
    }

    static string UnlistedPulsarPoint(FoundDevice found)
    {
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeHidpp { AllLights = new byte[0] })))
        {
            script.Pick("Effect", "Static");
            script.Press("Save to keyboard");
            script.Pick("Effect", "Breathe");
            script.Pick("Effect", "Pulsar Point");
            script.Press("Save to keyboard");
            return "\nwithout Pulsar Point in the list\n" + script.Text;
        }
    }

    static string G915()
    {
        var found = new FoundDevice
        {
            Key = "trace|g915", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        KeyboardPage page = null;
        var keyboard = new FakeG915();
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Slide("Brightness", 50);
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Green");
            script.Press("Save");
            script.Pick("Effect", "Breathe");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Green");
            script.Pick("Dim after", "15 s");
            script.Pick("Turn off after", "10 min");
            script.Press("Save to M1");
            script.Pick("Effect", "Wave");
            script.Press("Revert");
            script.Menu("Backups", "Restore the factory profile");
            script.Pick("G-Lite preset", "Green");
            script.Pick("Onboard profile", "M2");
            script.Pick("Effect", "Wave");
            script.Do("M3 pressed on the keyboard", () => { keyboard.Running = 3; page.Heard(21, 0); });
            script.Do("the window comes to the front", () => page.CheckKeyboard());
            script.Do("the brightness key pressed", () => { keyboard.Brightness = 30; page.Heard(20, 0); });
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    // The G815's G keys: edited in the Bindings view, saved with Save to M1 (bytes 0x20-0x33 of profile 1), left out of presets.
    // Its Game mode keys: sent at once (0x4522 fn 3, then fn 1), kept in presets, cleared by –, and sent again by a new page, as after
    // the keyboard is plugged in again. Off its onboard profiles (G HUB), Save is off and the status line red, until it runs them again.
    // Its Wave also goes up (direction 7).
    static string G815()
    {
        var found = new FoundDevice
        {
            Key = "trace|g815", Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8040, 0x8071, 0x8100 }
        };
        KeyboardPage page = null;
        var keyboard = new FakeG915();
        string text;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Bindings");
            script.Pick("G1", "Mute");
            script.Pick("G2", "Keystroke…");
            script.Do("keys Ctrl + C", () => page.RecordedKeys(Keys.Control | Keys.C));
            script.Press("Save to M1");
            script.Do("check G1 and G2 in profile 1", () =>
            {
                var saved = keyboard.Sectors[1].Skip(0x20).Take(8).ToArray();
                if (!saved.SequenceEqual(new byte[] { 0x80, 0x03, 0x00, 0xE2, 0x80, 0x02, 0x01, 0x06 }))
                    throw new InvalidOperationException("profile 1 holds " + BitConverter.ToString(saved));
            });
            script.Pick("G3", "Left click");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Click");
            script.Press("Save");
            script.Press("Revert");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Click");
            script.Pick("G-Lite preset", "–");
            script.Menu("Backups", "Restore the factory profile");
            script.Pick("G1", "Disabled");
            script.Do("M2 pressed on the keyboard", () => { keyboard.Running = 2; page.Heard(21, 0); });
            script.Pick("View", "Game");
            script.Click("K");
            script.Click("W");
            script.Do("check the keyboard's Game mode list", () => CheckGameKeys(keyboard, 0x0E, 0x1A));
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Shooter");
            script.Press("Save");
            script.Click("K");
            script.Press("Revert");
            script.Pick("G-Lite preset", "–");
            script.Do("check the list is cleared", () => CheckGameKeys(keyboard));
            script.Pick("G-Lite preset", "Shooter");
            script.Press("Clear all");
            script.Click("K");
            script.Pick("View", "Settings");
            script.Do("G HUB takes the keyboard off its onboard profiles", () =>
            {
                hostRunning = true;
                keyboard.Modes.Add(2);
                page.CheckKeyboard();
            });
            script.Pick("Effect", "Breathe");
            script.Do("G HUB closes", () => { hostRunning = false; keyboard.Modes.Add(1); page.CheckKeyboard(); });
            script.Do("G HUB takes it again", () => { hostRunning = true; keyboard.Modes.Add(2); page.CheckKeyboard(); });
            script.Press("Stop G HUB");
            script.Pick("Effect", "Wave");
            script.Pick("Direction", "Up");
            script.Do("quit", () => page.Exiting());
            text = script.Text;
        }
        var pluggedAgain = new FakeG915();
        using (var script = Begin(() => (KeyboardPage)DeviceTable.For(found).Make(found, pluggedAgain)))
        {
            script.Do("check the Game mode list is sent again", () => CheckGameKeys(pluggedAgain, 0x0E));
            return text + script.Text;
        }
    }

    static void CheckGameKeys(FakeG915 keyboard, params int[] usages) { CheckGameKeys(keyboard.GameKeys, usages); }

    static void CheckBands(FakeHeadset headset, params int[] bands) { CheckWritten(headset, 1, bands); }

    static void CheckWritten(FakeHeadset headset, int persistence, params int[] bands)
    {
        if (headset.Persistence != persistence || !headset.Bands.Select(band => (int)band).SequenceEqual(bands))
            throw new InvalidOperationException("the headset holds " + string.Join(" ", headset.Bands) + ", persistence " + headset.Persistence);
    }

    static void CheckGameKeys(IEnumerable<int> listed, params int[] usages)
    {
        if (!listed.SequenceEqual(usages))
            throw new InvalidOperationException("the Game mode list holds " + string.Join(" ", listed.Select(usage => usage.ToString("X2"))));
    }

    static string G512X()
    {
        var found = new FoundDevice
        {
            Key = "trace|g512x", Name = "G512 X 75", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8071, 0x8081, 0x8040, 0x8101, 0x4540 }
        };
        KeyboardPage page = null;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, FakeG915.G512X())))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Pick("Effect", "Wave");
            script.Pick("Effect", "Ripple");
            script.Slide("Brightness", 50);
            script.Press("Lighting per zone");
            script.Pick("Part", "Light bar");
            script.Pick("Effect", "Breathe");
            script.Press("Color FF2020");
            script.Pick("Part", "Keys");
            script.Pick("Effect", "Cycle");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Split");
            script.Press("Save");
            script.Slide("Brightness", 70);
            script.Press("Revert changes");
            script.Press("Lighting per zone");
            script.Press("Revert changes");
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    // The G316 X 98 (docs/G316X.md): its keys and light bar together, then apart, through the path of the other G keyboards.
    static string G316X()
    {
        var found = new FoundDevice
        {
            Key = "trace|g316x", Name = "G316 X 98", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8071, 0x8081, 0x8040, 0x8101, 0x4540 }
        };
        KeyboardPage page = null;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, FakeG915.G316X())))
        {
            script.Pick("Effect", "Wave");
            script.Press("Lighting per zone");
            script.Pick("Part", "Light bar");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Lighting per zone");
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    // The G512 X 75's Analog view (docs/G512X.md): live only, whatever 0x8101 says runs, kept by G-Lite and sent again after the
    // keyboard's switch scan and by the next page, up to 4.0 mm.
    static string G512XAnalog()
    {
        var found = new FoundDevice
        {
            Key = "trace|g512xanalog", Name = "G512 X 75", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B08, 0x1B10, 0x1B20, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        KeyboardPage page = null;
        var keyboard = FakeG915.G512XAnalog();
        Action<int, int> live = (actuation, distance) =>
        {
            byte[] actuationTag, distanceTag;
            if (!keyboard.RapidTrigger || !keyboard.LiveTags.TryGetValue(0, out actuationTag) || !keyboard.LiveTags.TryGetValue(1, out distanceTag)
                || !actuationTag.SequenceEqual(Analog.Tag(Analog.Keys(keyboard), actuation))
                || !distanceTag.SequenceEqual(Analog.Tag(Analog.Keys(keyboard), distance)))
                throw new InvalidOperationException("the keyboard holds other analog settings");
        };
        Action forget = () => { keyboard.LiveTags.Clear(); keyboard.RapidTrigger = false; };
        string text;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Analog");
            script.Do("check nothing sent", () => { if (keyboard.LiveTags.Count > 0) throw new InvalidOperationException("a tag was sent"); });
            script.Slide("Actuation point", 35);
            script.Press("Rapid Trigger");
            script.Slide("Distance", 6);
            script.Do("check them sent", () => live(35, 6));
            script.Do("a switch scan ends", () =>
            {
                forget();
                page.Heard(6, 3, FakeHidpp.Hex("11FF0630020080"));
            });
            script.Do("check them sent again", () => live(35, 6));
            script.Do("another screen for the keyboard, not shown, reads it to send them again", () =>
            {
                forget();
                var other = (DevicePage)DeviceTable.For(found).Make(found, keyboard);
                other.LoadToSendAgain();
                for (int i = 0; i < 2; i++)
                {
                    other.Queue.Wait(5000);
                    for (int j = 0; j < 20; j++) { Application.DoEvents(); Thread.Sleep(5); }
                }
                other.Dispose();
            });
            script.Do("check the hidden screen sent them", () => live(35, 6));
            script.Do("quit", () => page.Exiting());
            text = script.Text;
        }
        forget();
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Do("check them sent on connecting", () => live(35, 6));
            script.Pick("View", "Analog");
            script.Press("Rapid Trigger");
            script.Slide("Actuation point", 20);
            script.Do("check nothing kept at the defaults", () =>
            {
                if (Settings.Get("analog." + found.SettingsKey) != "") throw new InvalidOperationException("the defaults are kept");
            });
            script.Press("Per key");
            script.Click("Caps");
            script.Slide("Caps Lock actuation point", 4);
            script.Do("quit", () => page.Exiting());
            text += script.Text;
        }
        forget();
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Do("check Caps Lock's own point sent on connecting", () =>
            {
                var ids = GameModeKeys.Controls(keyboard).Select(GameModeKeys.ControlUsage).ToArray();
                if (!keyboard.LiveTags[0].SequenceEqual(Analog.Tag(Analog.Keys(keyboard), key => ids[key] == 0x39 ? 4 : 20)))
                    throw new InvalidOperationException("the keyboard holds other points");
            });
            script.Pick("View", "Analog");
            script.Press("Remove Caps Lock");
            script.Do("quit", () => page.Exiting());
            return text + script.Text;
        }
    }

    // The G515 RAPID TKL's onboard profiles, P1 to P3 in the footer (docs/G515-RAPID.md): a lighting saved to P1 (its records only,
    // its entry's CRC32 and the directory's, the other files untouched); P2 picked here (0x8101 fn 9, the live lighting set again over
    // it), FN+F2 on the keyboard (its 0x8101 event) and a switch found when the window is activated; a save refused when the keyboard
    // runs another profile than the one shown.
    static string RapidTkl()
    {
        var found = new FoundDevice
        {
            Key = "trace|rapid", Name = "G515 RAPID TKL", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        KeyboardPage page = null;
        var keyboard = FakeG915.RapidTkl();
        var before = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Press("Save to P1");
            script.Do("check P1 and the directory", () =>
            {
                var profile = keyboard.Files[0x0008];
                var record = profile.Skip(0x29).Take(5).ToArray();
                var entries = OnboardEntry.Read(keyboard.Files[0x0000]);
                if (!record.SequenceEqual(new byte[] { 0x01, 0x30, 0xD0, 0x50, 0x02 }) || profile[0x4A] != 0
                    || !profile.Take(0x1E).SequenceEqual(before[0x0008].Take(0x1E))
                    || !profile.Skip(0x4B).SequenceEqual(before[0x0008].Skip(0x4B))
                    || !G515Profile.ValidDirectory(keyboard.Files[0x0000]) || entries[0].Checksum != G515Profile.Crc32(profile)
                    || entries.Skip(1).Any(entry => !keyboard.Files[entry.File].SequenceEqual(before[entry.File])))
                    throw new InvalidOperationException("P1 holds " + BitConverter.ToString(profile));
            });
            script.Pick("Effect", "Breathe");
            script.Pick("Onboard profile", "P2");
            script.Do("check P2 runs", () => { if (keyboard.RunningEntry != 2) throw new InvalidOperationException("entry " + keyboard.RunningEntry); });
            script.Do("FN+F2 pressed on the keyboard", () => { keyboard.RunningEntry = 1; page.Heard(9, 0); });
            script.Do("FN+F4 pressed while the window was in the tray", () => keyboard.RunningEntry = 3);
            script.Do("the window comes to the front", () => page.CheckKeyboard());
            script.Pick("Onboard profile", "P1");
            script.Pick("Effect", "Wave");
            Dictionary<int, byte[]> beforeRefused = null;
            script.Do("FN+F3 pressed, its event lost", () =>
            {
                keyboard.RunningEntry = 2;
                beforeRefused = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
            });
            script.Press("Save to P1");
            script.Do("check nothing was written", () =>
            {
                if (keyboard.Files.All(file => file.Value.SequenceEqual(beforeRefused[file.Key]))) return;
                throw new InvalidOperationException("a file was written");
            });
            script.Pick("Effect", "Aurora");
            script.Do("Windows shuts down while G-Lite draws the effect", () =>
            {
                typeof(KeyboardPage).GetField("claimed", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(page, true);
                page.ToOnboard();
            });
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    // The G515 RAPID TKL's Analog view (docs/G515-RAPID.md, "The Analog view"), on the keyboard of its 09:30 report: the view shows the
    // running profile's values and sends nothing until they change; changed, they're sent live (0x1B08 fn 2, tags 0 and 1 through
    // 0x8101's buffer and fn 9); FN+F3 drops them and shows P2's; saved into P2, then into P1 (its per-key file no longer named); an
    // unsaved change sent again after a lighting save (P2's distance in a new file); nothing sent on FN+F5, nor after FN+F2; P1's
    // backup restored, which drops an unsaved change.
    static string RapidAnalog()
    {
        var found = new FoundDevice
        {
            Key = "trace|rapidanalog", Name = "G515 RAPID TKL", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B05, 0x1B08, 0x1B10, 0x4523, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        KeyboardPage page = null;
        var keyboard = FakeG915.RapidTklReport();
        Func<int, byte[]> tagOf = value => Analog.Tag(Analog.Keys(keyboard), value);
        Action<bool, int, int> live = (rapid, actuation, distance) =>
        {
            byte[] actuationTag, distanceTag;
            if (keyboard.RapidTrigger != rapid || !keyboard.LiveTags.TryGetValue(0, out actuationTag) || !keyboard.LiveTags.TryGetValue(1, out distanceTag)
                || !actuationTag.SequenceEqual(tagOf(actuation)) || !distanceTag.SequenceEqual(rapid ? tagOf(distance) : new byte[2]))
                throw new InvalidOperationException("the keyboard holds other analog settings");
        };
        Action nothingSent = () => { if (keyboard.LiveTags.Count > 0) throw new InvalidOperationException("a tag was sent"); };
        Func<int, byte[]> analogBytes = file => keyboard.Files[file].Skip(Analog.ActuationAt).Take(6).ToArray();
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Analog");
            script.Do("check nothing sent", nothingSent);
            script.Slide("Actuation point", 13);
            script.Do("check nothing sent for a slider let go where it was", nothingSent);
            script.Slide("Actuation point", 10);
            script.Press("Rapid Trigger");
            script.Slide("Distance", 3);
            script.Do("check them sent", () => live(true, 10, 3));
            script.Do("FN+F3 pressed on the keyboard", () => { keyboard.LiveTags.Clear(); keyboard.RunningEntry = 2; page.Heard(9, 0); });
            script.Do("check nothing sent again", nothingSent);
            script.Slide("Actuation point", 8);
            script.Press("Rapid Trigger");
            script.Do("check P2's changed sent", () => live(true, 8, 4));
            script.Press("Save to P2");
            script.Do("check P2", () =>
            {
                if (!analogBytes(0x09).SequenceEqual(FakeHidpp.Hex("0801FFFF0104"))) throw new InvalidOperationException("P2 holds other bytes");
            });
            script.Slide("Distance", 3);
            script.Press("Save to P2");
            script.Do("check P2's distance in a new file", () =>
            {
                if (!analogBytes(0x09).SequenceEqual(FakeHidpp.Hex("0801FFFF0005")) || Analog.MostCommon(keyboard.Files[0x000D]) != 3)
                    throw new InvalidOperationException("P2's distance isn't saved");
            });
            script.Do("forget what was sent", () => keyboard.LiveTags.Clear());
            script.Pick("Onboard profile", "P1");
            script.Do("check nothing sent over P1", nothingSent);
            script.Slide("Actuation point", 10);
            script.Do("check it sent", () => live(false, 10, 4));
            script.Press("Save to P1");
            script.Do("check P1", () =>
            {
                if (!analogBytes(0x08).SequenceEqual(FakeHidpp.Hex("0A00FFFFFFFF")) || !keyboard.Files.ContainsKey(0x000F))
                    throw new InvalidOperationException("P1 holds other bytes");
            });
            script.Slide("Actuation point", 12);
            script.Pick("View", "Settings");
            script.Press("Color 30D050");
            script.Do("forget what was sent", () => keyboard.LiveTags.Clear());
            script.Press("Save to P1");
            script.Do("check the unsaved change sent after the lighting save", () => live(false, 12, 4));
            script.Pick("View", "Analog");
            script.Do("FN+F5 pressed on the keyboard", () => { keyboard.LiveTags.Clear(); keyboard.RunningEntry = Analog.Customizable; page.Heard(9, 0); });
            script.Do("check nothing sent", nothingSent);
            script.Do("FN+F2 pressed on the keyboard", () => { keyboard.RunningEntry = 1; page.Heard(9, 0); });
            script.Do("check nothing sent after the switch", nothingSent);
            script.Slide("Actuation point", 12);
            script.Do("check the value sent before the switch sent again", () => live(false, 12, 4));
            script.Do("forget what was sent", () => keyboard.LiveTags.Clear());
            script.RestoreNewest("Backups");
            script.Do("check P1 restored and the unsaved change dropped", () =>
            {
                nothingSent();
                if (!analogBytes(0x08).SequenceEqual(FakeHidpp.Hex("0A00FFFFFFFF"))) throw new InvalidOperationException("P1 holds other bytes");
            });
            script.Press("Per key");
            script.Do("check nothing sent with no key picked", nothingSent);
            // K: in the same place on every Windows layout.
            script.Do("press K after Add", () =>
            {
                script.Press("Add a key with its own settings");
                script.PressKeys("Add a key with its own settings", "K", Keys.K);
            });
            script.Press("Remove K");
            script.Click("Caps");
            script.Do("check nothing sent for a key with every key's values", nothingSent);
            script.Slide("Caps Lock actuation point", 4);
            script.Click("Enter");
            script.Press("Enter Rapid Trigger");
            script.Slide("Enter distance", 2);
            Action<int, int> ownKeys = (actuation, enterPoint) =>
            {
                if (!keyboard.RapidTrigger || !keyboard.LiveTags[0].SequenceEqual(Analog.Tag(Analog.Keys(keyboard),
                        key => key == 0x24 ? 4 : key == 0x3C ? enterPoint : actuation))
                    || !keyboard.LiveTags[1].SequenceEqual(FakeHidpp.Hex("00013C02")))
                    throw new InvalidOperationException("the keyboard holds other per-key settings");
            };
            script.Do("check the keys' own values sent", () => ownKeys(10, 10));
            script.Slide("Actuation point", 14);
            script.Do("check the other keys follow", () => ownKeys(14, 10));
            script.Press("Per key");
            script.Do("check every key follows", () => live(false, 14, 4));
            script.Press("Per key");
            script.Press("Save to P1");
            script.Do("check P1's keys", () =>
            {
                ownKeys(14, 10);
                keyboard.RunningEntry = 1;
                var read = Analog.Read(keyboard, G515Profile.ReadRunning(keyboard, 1, G515Profile.RapidLength));
                if (read.ToText() != "14 0 4 54:4:0 37:10:2" && read.ToText() != "14 0 4 37:10:2 54:4:0")
                    throw new InvalidOperationException("P1's keys read " + read.ToText());
            });
            script.Press("Remove Enter");
            script.Do("check Enter follows and Rapid Trigger is off", () =>
            {
                if (keyboard.RapidTrigger || !keyboard.LiveTags[0].SequenceEqual(Analog.Tag(Analog.Keys(keyboard), key => key == 0x24 ? 4 : 14)))
                    throw new InvalidOperationException("Enter still has its own settings");
            });
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    static string Generic()
    {
        var found = new FoundDevice
        {
            Key = "trace|prox60", Name = "PRO X 60", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        KeyboardPage page = null;
        using (var script = Begin(() => page = (KeyboardPage)DeviceTable.For(found).Make(found, FakeG915.G512X())))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Pick("Effect", "Wave");
            script.Slide("Brightness", 50);
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    static string G512()
    {
        var found = new FoundDevice
        {
            Key = "trace|g512", Name = "G512 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 }
        };
        var keyboard = FakeSpeaker.G512();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Rain");
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Slide("Brightness", 50);
            script.Pick("Zone", "Logo");
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 80);
            script.Pick("Zone", "All");
            script.Pick("Effect", "Cycle");
            script.Pick("Effect", "Off");
            script.Pick("View", "Game");
            script.Click("W");
            script.Do("check the keyboard's Game mode list", () => CheckGameKeys(keyboard.GameKeys, 0x1A));
            script.Pick("View", "Settings");
            return script.Text;
        }
    }

    // The G413 Silver's white backlight: 0x8070 says monochrome, so there's no colour row, every light goes out white, and Breathe's
    // white is scaled by brightness. One zone, so no zone row. Audio sends nothing here (timers don't run in traces). Game mode keys
    // through 0x4522, as on the G815: picked, cleared, and sent again by a new page.
    static string G413()
    {
        var found = new FoundDevice
        {
            Key = "trace|g413", Name = "G413 Silver Mechanical Gaming Keyboard", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8070, 0x40A2 }
        };
        var keyboard = FakeSpeaker.G413Silver();
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Static");
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 80);
            script.Pick("Effect", "Audio");
            script.Pick("Effect", "Off");
            script.Press("F1–F12 as media keys");
            script.Pick("View", "Game");
            script.Click("K");
            script.Click("W");
            script.Do("check the keyboard's Game mode list", () => CheckGameKeys(keyboard.GameKeys, 0x0E, 0x1A));
            script.Click("K");
            script.Pick("View", "Settings");
            text = script.Text;
        }
        var pluggedAgain = FakeSpeaker.G413Silver();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, pluggedAgain)))
        {
            script.Do("check the Game mode list is sent again", () => CheckGameKeys(pluggedAgain.GameKeys, 0x1A));
            script.Pick("View", "Game");
            script.Press("Clear all");
            script.Do("check the list is cleared", () => CheckGameKeys(pluggedAgain.GameKeys));
            return text + script.Text;
        }
    }

    static string G213()
    {
        var found = new FoundDevice
        {
            Key = "trace|g213", Name = "Gaming Keyboard G213", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[]
            {
                0x0001, 0x0003, 0x4522, 0x0005, 0x1E00, 0x4540, 0x1EB0, 0x8060, 0x00C2, 0x1801, 0x1802, 0x8070, 0x1821, 0x1BC0, 0x1806
            }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeSpeaker { Count = 6, G213 = true })))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Pick("Zone", "Zone 3");
            script.Press("Color 3080FF");
            script.Pick("Effect", "Off");
            script.Pick("Zone", "All");
            script.Pick("Effect", "Breathe");
            script.Pick("Effect", "Cycle");
            script.Pick("Effect", "Wave");
            script.Pick("Direction", "Center out");
            script.Slide("Speed", 50);
            script.Pick("Zone", "Zone 2");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Pick("Zone", "All");
            script.Pick("Effect", "Breathe");
            script.Pick("Zone", "Zone 4");
            script.Pick("Effect", "Off");
            script.Pick("Zone", "All");
            script.Pick("Effect", "Breathe");
            script.Pick("Zone", "Zone 2");
            script.Press("Color 3080FF");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Wave");
            script.Press("Save");
            return script.Text;
        }
    }

    static string G510()
    {
        var found = new FoundDevice
        {
            Key = "trace|g510", Name = "G510s Gaming Keyboard", Kind = "keyboard", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c22d&mi_01&col02"
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeG510())))
        {
            script.Press("Color FF2020");
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Off");
            script.Pick("Effect", "Static");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Red");
            script.Press("Save");
            script.Press("Color 3080FF");
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 50);
            script.Pick("Effect", "Cycle");
            script.Pick("Effect", "Static");
            script.Pick("G-Lite preset", "–");
            script.Pick("View", "Bindings");
            script.Pick("G5", "Volume up");
            script.Pick("M key", "M2");
            script.Pick("G1", "Play or pause");
            script.Pick("M key", "M1");
            script.Pick("View", "Game");
            script.Pick("View", "Settings");
            script.Pick("M key", "M2");
            script.Press("Color 30D050");
            script.Pick("M key", "M1");
            script.Pick("M key", "M2");
            return script.Text;
        }
    }

    // The G19 on the G510's screen: its colour in feature 07, its M keys lit in 05, 12 G keys and no Game mode switch to read.
    static string G19()
    {
        var found = new FoundDevice
        {
            Key = "trace|g19", Name = "G19 Gaming Keyboard", Kind = "keyboard", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c229&mi_01&col02"
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeG510.G19())))
        {
            script.Press("Color FF2020");
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Off");
            script.Pick("Effect", "Static");
            script.Pick("M key", "M2");
            script.Press("Color 3080FF");
            script.Pick("View", "Bindings");
            script.Pick("G12", "Volume up");
            script.Pick("G11", "Disabled");
            script.Press("Reset the G keys");
            script.Pick("G1", "Mute");
            script.Pick("View", "Game");
            script.Pick("View", "Settings");
            script.Pick("M key", "M1");
            script.Press("Revert changes");
            return script.Text;
        }
    }

    // The G710+ on the G510's screen: two light levels, its own light buttons, and what its G keys type turned off for the bound ones.
    static string G710()
    {
        var found = new FoundDevice
        {
            Key = "trace|g710", Name = "G710 Gaming Keyboard", Kind = "keyboard", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24d&mi_01&col03"
        };
        var keyboard = FakeG510.G710();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            var page = (G510Page)script.Page;
            script.Do("The keyboard's light button: other keys 50%", () =>
            {
                keyboard.Features[0x07] = new byte[] { 0x07, 0x00, 0x20, 0xDF, 0x07 };
                page.LightSetOnKeyboard();
            });
            script.Pick("M key", "M2");
            script.Pick("WASD and arrows", "50%");
            script.Pick("Other keys", "Off");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Night");
            script.Press("Save");
            script.Do("The keyboard's light button: other keys 100%", () =>
            {
                keyboard.Features[0x07] = new byte[] { 0x07, 0xDF, 0x07, 0x00, 0x20 };
                page.LightSetOnKeyboard();
            });
            script.Do("Game mode on, the light as it was", () => page.LightSetOnKeyboard());
            script.Pick("M key", "M1");
            script.Pick("View", "Bindings");
            script.Pick("G2", "Volume up");
            script.Pick("G6", "Disabled");
            script.Pick("M key", "M2");
            script.Pick("M key", "M1");
            script.Press("Reset the G keys");
            script.Pick("G1", "Mute");
            script.Pick("View", "Game");
            script.Pick("View", "Settings");
            script.Pick("G-Lite preset", "Night");
            script.Pick("M key", "M2");
            script.Press("Revert changes");
            script.Do("The keyboard is read again", () => page.Load());
            script.Pick("View", "Bindings");
            script.Pick("G3", "Mute");
            script.Do("The next write of what the G keys type fails", () => keyboard.FailsOnce = 0x09);
            script.Press("Reset the G keys");
            script.Do("G-Lite quits", () => page.ToOnboard());
            return script.Text;
        }
    }

    // The G29: its commands, its buttons and Windows' calibration, from input reports.
    static string G29()
    {
        var found = new FoundDevice
        {
            Key = "trace|g29", Name = "G29 Driving Force", Kind = "wheel", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24f&mi_00"
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeWheel())))
        {
            var page = (WheelPage)script.Page;
            Action<string> report = hex => script.Do("report " + hex, () =>
            {
                var bytes = FakeHidpp.Hex("00" + hex);
                page.Received(WheelState.Decode(bytes, bytes.Length));
                page.ShowLive();
            });
            report("08000000 0080 FFFFFF 000000".Replace(" ", ""));
            script.Slide("Rotation range", 540);
            script.Press("Centering spring");
            script.Slide("Centering spring force", 40);
            script.Slide("Centering spring force", 100);
            script.Drag("Rotation range", 540, 700, 360);
            script.Press("Centering spring");
            script.Press("Test the rev lights");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Rally");
            script.Press("Save");
            script.Slide("Rotation range", 900);
            script.Press("Revert changes");
            script.Pick("View", "Bindings");
            script.Pick("Left paddle", "Volume down");
            script.Pick("D-pad up", "Play or pause");
            script.Press("Reset the buttons");
            script.Pick("View", "Calibration");
            script.Press("Calibrate");
            // The accelerator to 0A, the brake to 21 and back to FA, the clutch left alone; the wheel turned, then held a little right.
            report("08000000 0010 0A21FF 000000".Replace(" ", ""));
            report("08000000 4080 FFFAFF 000000".Replace(" ", ""));
            script.Press("Calibrate");
            script.Slide("Brake sensitivity", 80);
            script.Drag("Clutch sensitivity", 50, 30, 20);
            // A sensitivity moved while the calibration is reset keeps the reset ends.
            script.Do("Calibration back, then Brake sensitivity 70", () => { script.Press("Calibration back"); script.Slide("Brake sensitivity", 70); });
            script.Slide("Brake sensitivity", 80);
            // Measured again, the brake keeps its sensitivity.
            script.Press("Calibrate");
            report("08000000 0080 FF05FF 000000".Replace(" ", ""));
            report("08000000 0080 FFFFFF 000000".Replace(" ", ""));
            script.Press("Calibrate");
            script.Press("Calibrate");
            script.Press("Calibration back");
            script.Press("Calibration back");
            script.Pick("View", "Settings");
            return script.Text;
        }
    }

    // A G29 with a range and a spring that was on: the range is sent at once, the spring after a wait.
    static string G29Kept()
    {
        var found = new FoundDevice
        {
            Key = "trace|g29", Name = "G29 Driving Force", Kind = "wheel", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24f&mi_00"
        };
        Settings.Set("wheel." + found.SettingsKey, "360,60,on");
        Settings.Set("profile." + found.SettingsKey + ".Loose", "540,-1");
        var wheel = new FakeWheel();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, wheel)))
        {
            script.Slide("Rotation range", 500);
            // The connection drops as the spring is switched off: off is sent once the wheel is found again.
            script.Do("the connection drops, Centering spring off", () => { wheel.FailsNext = true; script.Press("Centering spring"); });
            script.Do("the wheel is found again", () => ((WheelPage)script.Page).SetFound(found));
            script.Press("Centering spring");
            script.Pick("G-Lite preset", "Loose");
            return script.Text;
        }
    }

    // The RS50: nothing sent until something changes, a backup first, everything read back, and the range made smaller only with the
    // wheel straight ahead.
    static string Rs50()
    {
        var found = new FoundDevice
        {
            Key = "trace|rs50", Name = "RS50 Racing Wheel", Kind = "wheel", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c276&mi_00"
        };
        var wheel = new FakeRs50();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, wheel)))
        {
            var page = (DirectDrivePage)script.Page;
            Action<string> report = hex => script.Do("report " + hex, () =>
            {
                var bytes = FakeHidpp.Hex("00" + hex + new string('0', 60 - hex.Length));
                page.Received(DirectDriveInput.Layout.Decode(bytes, bytes.Length));
                page.ShowLive();
            });
            script.Slide("Rotation range", 1080);
            // Smaller: refused before the wheel has said where it is, and turned; taken straight ahead.
            script.Slide("Rotation range", 360);
            report("0800000000C0");
            script.Slide("Rotation range", 360);
            report("080000000081");
            script.Slide("Rotation range", 360);
            script.Drag("Strength", 50, 60, 30);
            script.Slide("Damping", 25);
            script.Press("Automatic filter");
            script.Press("Automatic filter");
            script.Slide("Force feedback filter", 5);
            script.Slide("TrueForce", 80);
            script.Do("the wheel refuses, Brake force 60", () => { wheel.Refused = 0x8134; script.Slide("Brake force", 60); });
            wheel.Refused = 0;
            script.Slide("Brake force", 60);
            script.Pick("Effect", "Inside out");
            script.Slide("Brightness", 40);
            script.Press("Test the rev lights");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Rally");
            script.Press("Save");
            // Changed on the wheel's own screen meanwhile: nothing is written to the other profile.
            script.Do("the wheel changes to profile 1, Strength 45", () => { wheel.Profile = 1; script.Slide("Strength", 45); });
            script.Pick("Wheel's profile", "Desktop");
            script.Press("Combined pedals");
            script.Pick("G-Lite preset", "Rally");
            script.Pick("Wheel's profile", "Profile 2");
            script.RestoreNewest("Backups of the wheel");
            script.Pick("View", "Bindings");
            script.Pick("Left paddle", "Volume down");
            script.Pick("D-pad up", "Play or pause");
            script.Press("Reset the buttons");
            script.Pick("View", "Calibration");
            script.Slide("Steering sensitivity", 40);
            script.Drag("Brake sensitivity", 50, 70, 80);
            script.Slide("Brake sensitivity", 50);
            script.Press("Set the center");
            script.Press("Keep the center");
            script.Press("Set the center");
            script.Press("Set the center");
            script.Do("the wheel moves, Set the center", () => { wheel.Motor.Drift = 300; script.Press("Set the center"); script.Press("Set the center"); });
            script.Pick("View", "Settings");
            return script.Text;
        }
    }

    // What goes wrong with an RS50: no answers at first, changes undone or unanswered on their way, a curve that isn't G-Lite's, a
    // preset refused, and a second backup once the screen was left.
    static string Rs50Trouble()
    {
        var found = new FoundDevice
        {
            Key = "trace|rs50", Name = "RS50 Racing Wheel", Kind = "wheel", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c276&mi_00"
        };
        var wheel = new FakeRs50 { Dead = true };
        wheel.Curves[0].AddRange(new[] { 0, 0, 0x4000, 0x1000, 0xFFFF, 0xFFFF });
        Settings.Set("profile." + found.SettingsKey + ".Narrow", "360,50,10,11,0,50,30");
        using (var script = Begin(() => DeviceTable.For(found).Make(found, wheel)))
        {
            var page = (DirectDrivePage)script.Page;
            // The bindings work without its settings.
            script.Pick("View", "Bindings");
            script.Pick("Left paddle", "Volume down");
            script.Press("Reset the buttons");
            script.Pick("View", "Settings");
            script.Do("the wheel answers and is found again", () => { wheel.Dead = false; page.SetFound(found); });
            script.Do("Automatic filter on, and off before it's sent", () => { script.Press("Automatic filter"); script.Press("Automatic filter"); });
            script.Do("Strength 60 is taken without an answer", () => { wheel.Silent = 0x8136; script.Slide("Strength", 60); });
            script.Slide("Strength", 50);
            var bytes = FakeHidpp.Hex("00" + "080000000080" + new string('0', 48));
            script.Do("the wheel is straight ahead", () => { page.Received(DirectDriveInput.Layout.Decode(bytes, bytes.Length)); page.ShowLive(); });
            script.Pick("G-Lite preset", "Narrow");
            script.Pick("View", "Calibration");
            // Its custom curve shows at 50, and a click there makes it a straight line.
            script.Drag("Steering sensitivity", 50);
            script.Do("the wheel hides its points, Steering sensitivity 70", () => { wheel.HidesPoints = true; script.Slide("Steering sensitivity", 70); });
            script.Pick("View", "Settings");
            script.Slide("Rotation range", 540);
            script.Do("the screen is left and shown again", () => { page.Hidden(); page.Shown(); });
            script.Slide("Damping", 30);
            return script.Text + Backups.List(found.SettingsKey).Count + " backups\n";
        }
    }

    // An RS50 opened with a preset picked before that isn't what it has now: nothing is sent.
    static string Rs50Kept()
    {
        var found = new FoundDevice
        {
            Key = "trace|rs50", Name = "RS50 Racing Wheel", Kind = "wheel", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c276&mi_00"
        };
        Settings.Set("profile." + found.SettingsKey + ".Loose", "540,80,0,1,0,100,30");
        Settings.Set("preset." + found.SettingsKey, "Loose");
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeRs50())))
        {
            script.Do("the wheel is found again", () => ((DirectDrivePage)script.Page).SetFound(found));
            return script.Text;
        }
    }

    // The POWERPLAY mat's logo on 0x8070, one zone: no zone row, no picture, no Screen effect.
    static string Powerplay()
    {
        var found = new FoundDevice
        {
            Key = "trace|powerplay", Name = "POWERPLAY", Kind = "device", Link = "LIGHTSPEED", Index = 7, WirelessId = 0x405F,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070 }
        };
        var mat = FakeSpeaker.Powerplay();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, mat)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Cycle");
            script.Slide("Speed", 80);
            return script.Text + "zone 0 " + BitConverter.ToString(mat.Live[0]).Replace("-", " ") + "\n";
        }
    }

    static string G560()
    {
        var found = new FoundDevice
        {
            Key = "trace|g560", Name = "G560 Gaming Speaker", Kind = "device", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070, 0x8010, 0x8310, 0x8320, 0x8040, 0x8305 }
        };
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeSpeaker())))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 80);
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Green");
            script.Press("Save");
            script.Pick("Zone", "Bottom right");
            script.Pick("Effect", "Static");
            script.Press("Color 3080FF");
            script.Pick("Zone", "All");
            script.Pick("Effect", "Cycle");
            script.Pick("Effect", "Off");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Green");
            script.Pick("Effect", "Screen");
            script.Press("Update");
            script.Slide("Color boost", 80);
            script.Press("Revert changes");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Green");
            script.Pick("Effect", "Static");
            script.Press("Revert changes");
            text = script.Text;
        }
        return text + Restart(found, () => new FakeSpeaker());
    }

    // G-Lite starts again on a device that lost its lighting: the preset picked last is picked and sent again,
    // first one with the Screen effect, then (after Update) one without it.
    static string Restart(FoundDevice found, Func<Hidpp> device)
    {
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device())))
        {
            script.Pick("Effect", "Static");
            script.Press("Update");
            text = "restart\n" + script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device())))
            return text + "restart\n" + script.Text;
    }

    static string Litra()
    {
        var found = new FoundDevice
        {
            Key = "trace|litra", Name = "Litra Beam LX", Kind = "light", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1990, 0x8040, 0x8071, 0x8081 }
        };
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeLight())))
        {
            script.Press("Front light on");
            script.Slide("Front brightness", 50);
            script.Slide("Color temperature", 10);
            script.Slide("Back brightness", 40);
            script.Press("Color FF2020");
            script.Pick("Zone", "3");
            script.Press("Color 3080FF");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Desk");
            script.Press("Save");
            script.Press("Back light on");
            script.Pick("Zone", "All");
            script.Press("Color FFFFFF");
            script.Press("Revert changes");
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 80);
            script.Pick("Effect", "Wave");
            script.Menu("Try the light's own effects", "Group 0: Breathe");
            script.Menu("Try the light's own effects", "Group 1: Smooth colour wave");
            script.Menu("Try the light's own effects", "Back to G-Lite's colours");
            script.Pick("Effect", "Static");
            script.Pick("Effect", "Screen");
            script.Press("Update");
            script.Slide("Color boost", 80);
            script.Press("Revert changes");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Desk");
            script.Pick("Effect", "Static");
            script.Press("Revert changes");
            text = script.Text;
        }
        text += Restart(found, () => new FakeLight());
        // Only the back light's brightness set: its colours, which can't be read, are neither kept nor sent at the next start.
        Settings.Remove("preset." + found.SettingsKey);
        Settings.Remove("lighting." + found.SettingsKey);
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeLight())))
        {
            script.Slide("Back brightness", 40);
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Dim");
            script.Press("Save");
            script.Slide("Back brightness", 60);
            script.Press("Revert changes");
            text += "brightness only\n" + script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeLight())))
            return text + "restart\n" + script.Text;
    }

    // Changes made while a save or a read runs stay, not saved, and a save or a restore the device refuses leaves Save on. A
    // profile picked meanwhile drops them, and during a restore nothing can be changed.
    static string Edits()
    {
        var mouse = new FoundDevice
        {
            Key = "trace|editsmouse", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4079, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        var device = FakeMouse.ProWireless();
        DevicePage page = null;
        string text;
        // Not through its menu, whose line would land anywhere among the messages of a save.
        Action restore = () => typeof(MousePage).GetMethod("Restore", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(page, new object[] { null, "the factory profile" });
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(mouse).Make(mouse, device)))
        {
            script.Slide("Brightness", 30);
            script.Do("press Save to P1, Color FF2020 before it's done", () => { script.Press("Save to P1"); script.Press("Color FF2020"); });
            script.Do("press Save to P1, Revert before it's done", () => { script.Press("Save to P1"); script.Press("Revert changes"); });
            script.Press("Revert changes");
            script.Pick("View", "Bindings");
            script.Pick("Left side, back", "Forward");
            script.Do("press Save to P1, Left side, front to Back before it's done", () => { script.Press("Save to P1"); script.Pick("Left side, front", "Back"); });
            script.Do("the mouse is read again, Left side, back to Middle click before it's done", () => { page.Load(); script.Pick("Left side, back", "Middle click"); });
            device.RefuseWrites = true;
            script.Press("Save to P1");
            script.Menu("Backups", "Restore the factory profile to P1");
            device.RefuseWrites = false;
            script.Press("Save to P1");
            // A new macro saved while another button changes: the next save finds it where the first one put it.
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "D", Keys.D);
            script.Press("Stop");
            script.Press("Onboard macros");
            script.PickInMenu("Left side, back", "Macros", "Macro 2");
            script.Do("press Save to P1, Left side, front to Forward before it's done", () => { script.Press("Save to P1"); script.Pick("Left side, front", "Forward"); });
            script.Press("Save to P1");
            text = "mouse\n" + script.Text + "P1's left side buttons: " + BitConverter.ToString(device.Sectors[1], 0x2C, 8) + "\n";
            script.Pick("Left side, front", "Back");
            script.Do("press Save to P1, the factory profile restored before it's done", () =>
            {
                script.Press("Save to P1");
                restore();
            });
            script.Pick("Left side, front", "Back");
            script.Do("the factory profile restored, the screen off until it's read", () => { restore(); script.OffUntilRead(); });
            script.PickInMenu("Left side, back", "Macros", "Macro 2");
            script.Do("press Save to P1, the mouse's profile event before it's done", () =>
            {
                script.Press("Save to P1");
                ((MousePage)page).Heard(device.FeatureIndex(0x8100), 0);
            });
            script.Pick("Left side, front", "Back");
            script.Do("press Save to P1, P2 picked while the mouse is read: Save stays off", () =>
            {
                script.Press("Save to P1");
                script.Until("Reading the mouse…");
                script.Pick("Onboard profile", "P2");
                script.StaysOff("Save to P1");
            });
            text = "mouse\n" + script.Text + text.Substring(text.LastIndexOf("P1's left side buttons"));
        }
        // A light the mouse forgets at the save's reload is sent again, and Revert keeps it.
        var g305 = new FoundDevice
        {
            Key = "trace|edits305", Name = "G305 Lightspeed Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4074, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1D4B, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(g305).Make(g305, FakeMouse.G305())))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FFD000");
            script.Pick("DPI stage", "400");
            script.Do("press Save to mouse, DPI stage 800 before it's done", () => { script.Press("Save to mouse"); script.Pick("DPI stage", "800"); });
            script.Press("Revert changes");
            script.Pick("View", "Bindings");
            script.Do("the mouse is read again, Wheel click to Back before it's done", () => { page.Load(); script.Pick("Wheel click", "Back"); });
            script.Press("Revert changes");
            text += "G305\n" + script.Text + "kept light " + Settings.Get("lighting." + g305.SettingsKey) + "\n";
        }
        // A light picked during the save stays live: control isn't given back to the mouse, which would show the saved one.
        var g203 = new FoundDevice
        {
            Key = "trace|edits203", Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse", Link = "USB", Index = 0xFF, Models = "USB C092",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        device = FakeMouse.G203Lightsync();
        using (var script = Begin(() => DeviceTable.For(g203).Make(g203, device)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Do("press Save to mouse, Color 3080FF before it's done", () => { script.Press("Save to mouse"); script.Press("Color 3080FF"); });
            text += "G203\n" + script.Text + "control " + device.Control + "\n";
        }
        var g515 = new FoundDevice
        {
            Key = "trace|edits515", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4, Features = Keyboard
        };
        using (var script = Begin(() => DeviceTable.For(g515).Make(g515, new FakeHidpp())))
        {
            script.Pick("Effect", "Static");
            script.Do("press Save to keyboard, Effect Cycle before it's done", () => { script.Press("Save to keyboard"); script.Pick("Effect", "Cycle"); });
            script.Do("press Save to keyboard, Revert before it's done", () => { script.Press("Save to keyboard"); script.Press("Revert changes"); });
            script.Do("the factory reset, the screen off until its lighting and key bindings are read", () => { script.Menu("Backups", "Factory reset"); script.OffUntilRead(); });
            text += "G515\n" + script.Text;
        }
        var g915 = new FoundDevice
        {
            Key = "trace|edits915", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = new FakeG915();
        using (var script = Begin(() => DeviceTable.For(g915).Make(g915, keyboard)))
        {
            script.Pick("Effect", "Static");
            keyboard.RefuseWrites = true;
            script.Press("Save to M1");
            script.Menu("Backups", "Restore the factory profile");
            keyboard.RefuseWrites = false;
            script.Do("the factory profile restored, the screen off until it's read", () => { script.Menu("Backups", "Restore the factory profile"); script.OffUntilRead(); });
            script.Pick("Effect", "Static");
            script.Do("press Save to M1, Effect Cycle before it's done", () => { script.Press("Save to M1"); script.Pick("Effect", "Cycle"); });
            script.Do("press Save to M1, M2 picked before it's done: Save stays off", () =>
            {
                script.Press("Save to M1");
                script.Pick("Onboard profile", "M2");
                script.StaysOff("Save to M2");
            });
            text += "G915 TKL\n" + script.Text;
        }
        // A new macro saved while another G key changes: the next save finds it where the first one put it.
        var g815 = new FoundDevice
        {
            Key = "trace|edits815", Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8040, 0x8071, 0x8100 }
        };
        using (var script = Begin(() => DeviceTable.For(g815).Make(g815, new FakeG915())))
        {
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "D", Keys.D);
            script.Press("Stop");
            script.Press("Onboard macros");
            script.Pick("View", "Bindings");
            script.PickInMenu("G5", "Macros", "Macro 1");
            script.Do("press Save to M1, G4 to Disabled before it's done", () => { script.Press("Save to M1"); script.Pick("G4", "Disabled"); });
            script.Press("Save to M1");
            script.Pick("G4", "Back");
            script.Do("press Save to M1, M2 picked before it's done: Save stays off", () =>
            {
                script.Press("Save to M1");
                script.Pick("Onboard profile", "M2");
                script.StaysOff("Save to M2");
            });
            text += "G815\n" + script.Text;
        }
        var litra = new FoundDevice
        {
            Key = "trace|editslitra", Name = "Litra Beam LX", Kind = "light", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1990, 0x8040, 0x8071, 0x8081 }
        };
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(litra).Make(litra, new FakeLight())))
        {
            script.Do("the light is read again, Front light off before it's done", () => { page.Load(); script.Press("Front light on"); });
            script.Slide("Front brightness", 60);
            script.Do("the light is lost and read again, a preset with brightness 45 picked before it's done", () =>
            {
                Action<string, object[]> call = (name, values) => typeof(LightPage)
                    .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(page, values);
                call("Lost", null);
                page.Load();
                call("ApplyPreset", new object[] { "front:1,200,4000" });
            });
            return text + "Litra\n" + script.Text;
        }
    }

    // A change after a failed call is sent once the device is read again (a Litra, a G512). A gain moved while the one before is written
    // is sent too (a Yeti GX).
    static string LostCalls()
    {
        DevicePage page = null;
        Action lose = () => typeof(DevicePage).GetMethod("Lost", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(page, null);
        var litra = new FoundDevice
        {
            Key = "trace|lostlitra", Name = "Litra Beam LX", Kind = "light", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1990, 0x8040, 0x8071, 0x8081 }
        };
        string text;
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(litra).Make(litra, new FakeLight())))
        {
            script.Do("a call failed, Front light off", () => { lose(); script.Press("Front light on"); });
            script.Do("a call failed, Front brightness 60", () => { lose(); script.Slide("Front brightness", 60); });
            text = "Litra\n" + script.Text;
        }
        var g512 = new FoundDevice
        {
            Key = "trace|lost512", Name = "G512 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8080, 0x8070 }
        };
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(g512).Make(g512, FakeSpeaker.G512())))
        {
            script.Pick("Effect", "Static");
            script.Do("a call failed, Color 30D050", () => { lose(); script.Press("Color 30D050"); });
            script.Do("a call failed, Color FF2020 then 3080FF", () => { lose(); script.Press("Color FF2020"); script.Press("Color 3080FF"); });
            text += "G512\n" + script.Text;
        }
        var g213 = new FoundDevice
        {
            Key = "trace|lost213", Name = "Gaming Keyboard G213", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x4522, 0x0005, 0x4540, 0x8060, 0x8070 }
        };
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(g213).Make(g213, new FakeSpeaker { Count = 6, G213 = true })))
        {
            script.Pick("Effect", "Cycle");
            script.Pick("Zone", "Zone 2");
            script.Do("a call failed, Color FF2020", () => { lose(); script.Press("Color FF2020"); });
            text += "G213\n" + script.Text;
        }
        var yeti = DemoDevices.Scan().First(device => device.Key == "demo|yetigx");
        using (var script = Begin(() => page = (DevicePage)DeviceTable.For(yeti).Make(yeti, DeviceTable.For(yeti).Fake(yeti))))
        {
            script.Do("slide Gain 60, 70 while it's written", () => { script.Slide("Gain", 60); script.UntilWorking(); script.Slide("Gain", 70); });
            script.Do("a call failed, Gain 40", () => { lose(); script.Slide("Gain", 40); });
            script.Do("a call failed, Effect Static", () => { lose(); script.Pick("Effect", "Static"); });
            script.Do("a call failed, Color FF2020 then 3080FF", () => { lose(); script.Press("Color FF2020"); script.Press("Color 3080FF"); });
            return text + "Yeti GX\n" + script.Text;
        }
    }

    // A G915 TKL and a G515 whose saved effect G-Lite doesn't know, with idle times of their own: the brightness alone leaves nothing
    // to save, and an effect picked is saved with those times.
    static string UnknownLight()
    {
        var g915 = new FoundDevice
        {
            Key = "trace|unknown915", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = new FakeG915();
        var profile = keyboard.Sectors[1];
        foreach (int at in new[] { 0xD0, 0xDB, 0xE6, 0xF1 }) profile[at] = 0x77;
        FakeHidpp.Hex("58020807").CopyTo(profile, 0x1C);
        MouseProtocol.WriteChecksum(profile);
        string text;
        using (var script = Begin(() => DeviceTable.For(g915).Make(g915, keyboard)))
        {
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Static");
            script.Press("Save to M1");
            text = script.Text + "idle times " + BitConverter.ToString(keyboard.Sectors[1], 0x1C, 4) + "\n";
        }
        var g515 = new FoundDevice
        {
            Key = "trace|unknown515", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4, Features = Keyboard
        };
        var device = new FakeHidpp();
        profile = G515Profile.BuildProfile(device.Flash[0x0101], new Lighting { Effect = 0x01, Color = 0xFFFFFF, Dim = 50, Idle = 600, Sleep = 1800 });
        foreach (int at in new[] { 30, 41, 52, 63 }) profile[at] = 0x77;
        device.Flash[0x0008] = profile;
        device.Flash[0x0000] = G515Profile.BuildDirectory(device.Flash[0x0100], profile);
        using (var script = Begin(() => DeviceTable.For(g515).Make(g515, device)))
        {
            script.Slide("Brightness", 50);
            script.Pick("Effect", "Static");
            script.Press("Save to keyboard");
            var times = new Lighting();
            G515Profile.ReadIdleTimes(device.Flash[0x0008], times);
            return text + script.Text + "idle times " + times.Idle + ", " + times.Sleep + "\n";
        }
    }

    // The voice effects' frames come from the microphone, so only what picking them sends shows here; MicProtocol.Frame is checked
    // in SelfTest.
    static string YetiOrb()
    {
        var found = new FoundDevice
        {
            Key = "trace|yetiorb", Name = "Yeti Orb", Kind = "microphone", Link = "USB", Index = 0xFF,
            Path = @"\?\hid#vid_046d&pid_0ad5&mi_02", Features = new[] { 0x0001, 0x0003, 0x0005, 0x8071, 0x0011, 0x1807 }
        };
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeMicrophone.YetiOrb())))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Pick("Effect", "Breathe");
            script.Slide("Speed", 80);
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Calm");
            script.Press("Save");
            script.Pick("Effect", "Voice color");
            script.Press("Loud color 30D050");
            script.Slide("Sensitivity", 70);
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Calm");
            script.Pick("Effect", "Off");
            text = script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeMicrophone.YetiOrb())))
            return text + "restart\n" + script.Text;
    }

    static string YetiGX()
    {
        var found = new FoundDevice
        {
            Key = "trace|yetigx", Name = "Yeti GX", Kind = "microphone", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x0011, 0x00C2, 0x1602, 0x180A, 0x1E81, 0x4610, 0x8040, 0x8071, 0x8081, 0x8370 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeMicrophone.YetiGX())))
        {
            script.Press("Mute");
            script.Slide("Gain", 40);
            script.Press("Smart Audio Lock");
            script.Pick("Effect", "Static");
            script.Press("Color 3080FF");
            script.Pick("Effect", "Voice color");
            return script.Text;
        }
    }

    static string MxMaster()
    {
        var found = new FoundDevice
        {
            Key = "trace|mxmaster", Name = "MX Master 3S", Kind = "mouse", Link = "Bolt receiver", Index = 2,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x2110, 0x2121, 0x2150, 0x2201 }
        };
        string first;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeOther())))
        {
            script.Slide("Speed", 36);
            script.Slide("Switch to free spin at", 19);
            script.Press("SmartShift");
            script.Press("Invert scrolling");
            script.Press("Invert the thumb wheel");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Work");
            script.Press("Save");
            script.Press("SmartShift");
            script.Press("Revert changes");
            script.Pick("Computer", "3: –");
            script.Pick("Computer", "2: MacBook");
            script.Press("Switch");
            first = script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeOther())))
            return first + "reopen on a device that forgot\n" + script.Text;
    }

    // What every device screen shares (DevicePage), on an MX Master: a setting the mouse refuses, a preset, a screen not shown that
    // reads the mouse to send that preset again (LoadToSendAgain), the mouse switched away and lost mid-change then found by a scan
    // (SetFound), and switched away and reported back by the receiver (Reconnected).
    static string Session()
    {
        var found = new FoundDevice
        {
            Key = "trace|session", Name = "MX Master 3S", Kind = "mouse", Link = "Bolt receiver", Index = 2,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x2110, 0x2121, 0x2150, 0x2201 }
        };
        var device = new FakeOther { RefuseDpi = true };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            var page = (DevicePage)script.Page;
            script.Slide("Speed", 36);
            script.Press("Invert scrolling");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Work");
            script.Press("Save");
            script.Do("another screen for the mouse, not shown, reads it to send its preset again", () =>
            {
                Settings.Remove("device." + found.SettingsKey);
                var other = (DevicePage)DeviceTable.For(found).Make(found, new FakeOther());
                other.LoadToSendAgain();
                // Its read, then the preset it picks again and sends, each finishing on the UI thread.
                for (int i = 0; i < 3; i++)
                {
                    other.Queue.Wait(5000);
                    for (int j = 0; j < 20; j++) { Application.DoEvents(); Thread.Sleep(5); }
                }
                other.Dispose();
            });
            script.Pick("Computer", "2: MacBook");
            script.Press("Switch");
            script.Do("the mouse is out of reach", () => device.Away = true);
            script.Press("Invert scrolling");
            script.Do("a scan finds it again", () => { device.Away = false; page.SetFound(found); });
            script.Pick("Computer", "1: Desk PC");
            script.Press("Switch");
            script.Do("the receiver says the mouse is back", () => page.Reconnected());
            return script.Text;
        }
    }

    // The Screen effect's frames on a G515, the G560 and a Litra, from made-up samples (ScreenCapture.TestSample) and each screen's
    // own Tick (its timer doesn't run in the traces): the first frame is sent, the next one moved too little to send, the last one
    // moved enough. Each zone's colour is the frame's, a little darker zone by zone.
    static string ScreenFrames()
    {
        var frames = new[] { 0x806040, 0x826242, 0x2050C0 };
        int frame = 0;
        ScreenCapture.TestSample = count => Enumerable.Range(0, count)
            .Select(zone => frames[frame] - zone * 0x080808)
            .ToArray();
        try
        {
            var keyboard = new FoundDevice
            {
                Key = "trace|screenframes515", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1,
                WirelessId = 0x40B4, Features = Keyboard
            };
            var speakers = new FoundDevice
            {
                Key = "trace|screenframes560", Name = "G560 Gaming Speaker", Kind = "device", Link = "USB", Index = 0xFF,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070, 0x8010, 0x8310, 0x8320, 0x8040, 0x8305 }
            };
            var light = new FoundDevice
            {
                Key = "trace|screenframeslitra", Name = "Litra Beam LX", Kind = "light", Link = "USB", Index = 0xFF,
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x1990, 0x8040, 0x8071, 0x8081 }
            };
            Action<int> pick = which => frame = which;
            return "G515\n" + Frames(keyboard, new FakeHidpp(), pick, false)
                + "G560\n" + Frames(speakers, new FakeSpeaker(), pick, false)
                + "Litra Beam LX\n" + Frames(light, new FakeLight(), pick, true);
        }
        finally { ScreenCapture.TestSample = null; }
    }

    static string Frames(FoundDevice found, Hidpp device, Action<int> pick, bool backLight)
    {
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            if (backLight) script.Press("Back light on");
            script.Pick("Effect", "Screen");
            var tick = script.Page.GetType().GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            string[] names = { "first", "moved too little", "moved" };
            for (int i = 0; i < names.Length; i++)
            {
                int which = i;
                script.Do("a frame, " + names[i], () => { pick(which); tick.Invoke(script.Page, null); });
            }
            return script.Text;
        }
    }

    static string MxKeys()
    {
        var found = new FoundDevice
        {
            Key = "trace|mxkeys", Name = "MX Keys S", Kind = "keyboard", Link = "Bolt receiver", Index = 3,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x40A3 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeOther())))
        {
            script.Slide("Level", 5);
            script.Press("Automatic");
            script.Press("Backlight");
            script.Press("Backlight");
            script.Press("Automatic");
            script.Pick("Fades after, hands away", "2 min");
            script.Pick("Fades after, plugged in", "1 h");
            script.Press("Revert changes");
            return script.Text;
        }
    }

    // The MX Mechanical Mini: turned off and on again, lit at the level shown though it reads 0 while off; its effects, battery saving,
    // F1–F12 and disabled keys; opened while off, lit at the middle level the slider shows; then on its first firmware, whose
    // backlight has no automatic mode, levels or fade delays (its first report), so those rows go.
    static string MxMini()
    {
        var found = new FoundDevice
        {
            Key = "trace|mxmini", Name = "MX Mechanical Mini", Kind = "keyboard", Link = "Bluetooth", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x40A3, 0x4521, 0x4540 }
        };
        string first;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeOther.For(found))))
        {
            script.Press("Backlight");
            script.Press("Backlight");
            script.Pick("Effect", "Waves");
            script.Press("Battery saving");
            script.Press("F1–F12 as media keys");
            script.Press("Disable Caps Lock");
            script.Press("Disable Windows key");
            script.Press("Disable Caps Lock");
            script.Press("Revert changes");
            first = script.Text;
        }
        Settings.Remove("device.mxmechanicalmini");
        var openedOff = FakeOther.For(found);
        openedOff.Backlight[0] = 0;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, openedOff)))
        {
            script.Press("Backlight");
            first += "opened while off\n" + script.Text;
        }
        Settings.Remove("device.mxmechanicalmini");
        var firstFirmware = FakeOther.For(found);
        firstFirmware.Backlight = (byte[])FakeOther.FirstMiniBacklight.Clone();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, firstFirmware)))
        {
            script.Press("Backlight");
            script.Press("Backlight");
            script.Press("Revert changes");
            first += "on firmware 72.00\n" + script.Text;
        }
        // Logi Options+ installed and stopped, its diversions left (docs/mx-key-bindings.md): the screen gives the keys back as it
        // opens; then Options+ diverts F5 again and Settings stops it.
        found.Features = found.Features.Concat(new[] { 0x1B04 }).ToArray();
        var diverted = FakeOther.For(found);
        OtherDevicePage.OptionsPlusStopped = () => true;
        try
        {
            using (var script = Begin(() => DeviceTable.For(found).Make(found, diverted)))
            {
                script.Do("Logi Options+ diverts F5, then Settings stops it", () =>
                {
                    diverted.Reporting[2] = 0x01;
                    ((OtherDevicePage)script.Page).ReleaseKeys();
                });
                return first + "with Logi Options+ stopped\n" + script.Text;
            }
        }
        finally { OtherDevicePage.OptionsPlusStopped = () => false; }
    }

    // The MX Mechanical on firmware 71.03 (docs/reports/mxmechanical-b366.txt): in automatic, its stored level reads 2 and goes back as
    // read with an effect; then Automatic off stores the level the slider shows, and its layout for this computer.
    static string MxMechanical()
    {
        var found = new FoundDevice
        {
            Key = "trace|mxmechanical", Name = "MX Mechanical", Kind = "keyboard", Link = "Bluetooth", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1814, 0x1815, 0x1982, 0x1B04, 0x40A3, 0x4521, 0x4531, 0x4540 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeOther.For(found))))
        {
            script.Pick("Effect", "Waves");
            script.Press("Automatic");
            script.Pick("Layout", "macOS");
            script.Press("Revert changes");
            return script.Text;
        }
    }

    // The Craft (docs/reports/craft-4066.txt): its keys and crown given back from Logi Options+ when the screen opens, its backlight
    // only on and off (0x1982 v0), the crown's ratchet, its layout for this computer; then its keys (0x1C00): one given a media key,
    // one a recorded shortcut, each stored after a backup, one given its own back, and the factory ones restored from the backups menu.
    static string Craft()
    {
        var found = new FoundDevice
        {
            Key = "trace|craft", Name = "Craft Advanced Keyboard", Kind = "keyboard", Link = "Unifying", Index = 1,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1814, 0x1815, 0x1982, 0x1B04, 0x1C00, 0x40A3, 0x4521, 0x4531, 0x4600 }
        };
        var device = FakeOther.Craft();
        device.CrownReporting = 2;
        OtherDevicePage.OptionsPlusStopped = () => true;
        try
        {
            using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
            {
                var page = (OtherDevicePage)script.Page;
                script.Pick("Crown mode", "Free spin");
                script.Pick("Layout", "macOS");
                script.Press("Backlight");
                script.Press("Revert changes");
                script.Pick("View", "Bindings");
                script.Pick("Mute", "Play or pause");
                script.Pick("Calculator", "Keystroke…");
                script.Do("keys Ctrl + Shift + C", () => page.RecordedKeys(Keys.Control | Keys.Shift | Keys.C));
                script.Pick("Mute", "Default");
                script.Menu("Backups of the keyboard's key assignments", "Restore the factory key assignments");
                return script.Text;
            }
        }
        finally { OtherDevicePage.OptionsPlusStopped = () => false; }
    }

    // The first MX Master (docs/reports/mxmaster-4069.txt): its thumb wheel and buttons given back from Logi Options+ when the screen
    // opens, its wheel mode, natural scrolling (0x6501), two buttons remapped (0x1B04 fn 3), sent again when it resets and connects
    // again, then one back to its own action.
    static string MxMasterOriginal()
    {
        var found = new FoundDevice
        {
            Key = "trace|mxmasteroriginal", Name = "Wireless Mouse MX Master", Kind = "mouse", Link = "Unifying", Index = 1,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1814, 0x1B04, 0x2100, 0x2110, 0x2121, 0x2201, 0x6501 }
        };
        var device = FakeOther.MxMaster();
        device.DivertedGestures = 0x01;
        OtherDevicePage.OptionsPlusStopped = () => true;
        try
        {
            using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
            {
                var page = (DevicePage)script.Page;
                script.Pick("Wheel mode", "Free spin");
                script.Press("Natural scrolling");
                script.Pick("View", "Bindings");
                script.Pick("Back", "Forward");
                script.Pick("Gesture button", "Middle click");
                script.Do("the mouse resets and connects again", () => { device.Remaps = new int[8]; page.Reconnected(); });
                script.Pick("Back", "Back");
                return script.Text;
            }
        }
        finally { OtherDevicePage.OptionsPlusStopped = () => false; }
    }

    // The Signature M650 (docs/reports/signaturem650-b02a.txt): Back and Forward given back from Logi Options+ when the screen opens,
    // its speed (400 to 4000 DPI in steps of 100), Back remapped to Forward and the middle button to Back.
    static string M650()
    {
        var found = new FoundDevice
        {
            Key = "trace|m650", Name = "Signature M650", Kind = "mouse", Link = "Bolt", Index = 2, WirelessId = 0xB02A,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B04, 0x1815, 0x2201 }
        };
        OtherDevicePage.OptionsPlusStopped = () => true;
        try
        {
            using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeOther.M650())))
            {
                script.Slide("Speed", 50);
                script.Pick("View", "Bindings");
                script.Pick("Back", "Forward");
                script.Pick("Middle click", "Back");
                script.Press("Revert changes");
                return script.Text;
            }
        }
        finally { OtherDevicePage.OptionsPlusStopped = () => false; }
    }

    // The Pebble Keys 2 K380s (docs/reports/pebblekeys2k380s-b377.txt), on the K380's picture: its F keys given back from Logi
    // Options+ when the screen opens, Disable Insert, F1–F12, the ChromeOS layout for this computer, and Easy-Switch, whose second
    // computer isn't paired.
    static string K380s()
    {
        var found = new FoundDevice
        {
            Key = "trace|k380s", Name = "Pebble Keys 2 K380s", Kind = "keyboard", Link = "Bluetooth", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B04, 0x1814, 0x1815, 0x40A3, 0x4521, 0x4531, 0x4540 }
        };
        OtherDevicePage.OptionsPlusStopped = () => true;
        try
        {
            using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeOther.For(found))))
            {
                script.Press("Disable Insert");
                script.Press("F1–F12 as media keys");
                script.Pick("Layout", "ChromeOS");
                script.Press("Revert changes");
                script.Pick("Computer", "2: –");
                script.Pick("Computer", "3: MacBook");
                return script.Text;
            }
        }
        finally { OtherDevicePage.OptionsPlusStopped = () => false; }
    }

    // The original K380: its F1–F12 are on 0x40A2, one state for every computer (Solaar's dump), not the K380s's 0x40A3.
    static string K380()
    {
        var found = new FoundDevice
        {
            Key = "trace|k380", Name = "K380 Multi-Device Keyboard", Kind = "keyboard", Link = "Bluetooth", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x40A2 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, FakeOther.For(found))))
        {
            script.Press("F1–F12 as media keys");
            script.Press("Revert changes");
            return script.Text;
        }
    }

    static string Keypad()
    {
        var found = new FoundDevice
        {
            Key = "trace|keypad", Name = "MX Creative Keypad", Kind = "device", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1B04, 0x8040 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeOther())))
        {
            script.Slide("Brightness", 40);
            script.Press("Revert changes");
            return script.Text;
        }
    }

    static string Mouse(string name, FakeMouse device, int[] features)
    {
        var found = new FoundDevice
        {
            Key = "trace|" + name, Name = name, Kind = "mouse",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4079, Features = features
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            // Dragged, the DPI is sent once, when the slider is let go; the stage picked again keeps it, and a save writes every stage
            // edited.
            script.Drag("DPI", 10, 30, 50);
            script.Pick("DPI stage", script.Picked("DPI stage"));
            script.Slide("DPI", 20);
            script.Pick("DPI stage", "400");
            script.Pick("Effect", "Static");
            script.Press("Color FFD000");
            script.Slide("Brightness", 60);
            script.Pick("Report rate", "500");
            script.Press("Save to mouse");
            script.Pick("Effect", "Breathe");
            script.Press("Revert changes");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Work");
            script.Press("Save");
            script.Pick("DPI stage", "3200");
            script.Press("Update");
            script.Pick("G-Lite preset", "–");
            script.Menu("Backups", "Restore the factory profile");
            script.Do("the mouse's DPI button", () =>
            {
                device.PressDpiButton();
                ((MousePage)script.Page).Heard(device.FeatureIndex(0x8100), 1);
            });
            return script.Text;
        }
    }

    // The G305's lighting is live only: Save leaves the profile's lighting record alone, and G-Lite sends it again when the mouse wakes
    // (0x1D4B event 0) and when the screen loads.
    static string LiveLightMouse()
    {
        var found = new FoundDevice
        {
            Key = "trace|g305live", Name = "G305 Lightspeed Wireless Gaming Mouse", Kind = "mouse",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4074,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1D4B, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        var device = FakeMouse.G305();
        var factoryLight = device.Sectors[MouseProtocol.RomSector]
            .Skip(MouseProtocol.LightRecordsAt).Take(MouseProtocol.LightRecordLength).ToArray();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FFD000");
            script.Pick("DPI stage", "400");
            script.Press("Save to mouse");
            script.Do("the mouse reconnects, switched off and on", () => ((MousePage)script.Page).Heard(device.FeatureIndex(0x1D4B), 0));
            script.Do("the screen loads again", () => ((MousePage)script.Page).Load());
            script.Do("the mouse's DPI button", () =>
            {
                device.PressDpiButton();
                ((MousePage)script.Page).Heard(device.FeatureIndex(0x8100), 1);
            });
            var savedLight = device.Sectors[1].Skip(MouseProtocol.LightRecordsAt).Take(MouseProtocol.LightRecordLength).ToArray();
            return script.Text
                + "lighting record after the save: " + (savedLight.SequenceEqual(factoryLight) ? "unchanged" : "changed") + "\n";
        }
    }

    static string TraceWideDpiMouse()
    {
        var found = new FoundDevice
        {
            Key = "trace|superlight2", Name = "PRO X SUPERLIGHT 2", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40A9,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8100 }
        };
        var device = FakeMouse.ProX2();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Slide("DPI", 20);
            script.Pick("DPI stage", "1600");
            script.Pick("DPI stage", "400");
            script.Slide("DPI", 20);
            script.Pick("Report rate", "2k");
            script.Pick("View", "Bindings");
            script.Pick("Button 4", "DPI cycle");
            script.Press("Save to mouse");
            var saved = BitConverter.ToString(device.Sectors[1], 0, 0x44).Replace("-", "");
            script.Menu("Backups", "Restore the factory profile");
            return script.Text + "profile after the save: " + saved + "\n"
                + "profile after the factory restore: " + BitConverter.ToString(device.Sectors[1], 0, 0x44).Replace("-", "") + "\n";
        }
    }

    // A G502 X LIGHTSPEED on profile format 10, read only: a stage picked, no DPI slider, and presets from its older firmware, which
    // bring only a DPI that is a stage and never bindings.
    static string G502XUpdated()
    {
        var found = new FoundDevice
        {
            Key = "trace|g502xupdated", Name = "G502 X LIGHTSPEED", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x409F,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8100 }
        };
        var device = FakeMouse.G502XUpdated();
        var buttons = string.Concat(Enumerable.Repeat("80010001", 11));
        using (var script = Begin(() =>
        {
            Settings.Set("profile." + found.SettingsKey + ".Stage", "800,0,FFFFFF,0,100,1000," + buttons);
            Settings.Set("profile." + found.SettingsKey + ".Other", "1000,0,FFFFFF,0,100,1000," + buttons);
            return DeviceTable.For(found).Make(found, device);
        }))
        {
            script.Pick("DPI stage", "3200");
            script.Pick("G-Lite preset", "Stage");
            script.Pick("G-Lite preset", "Other");
            script.Pick("View", "Bindings");
            return script.Text + "on the mouse: " + device.Dpi + " DPI, stage " + device.Stage + "\n";
        }
    }

    // A G305 X SUPERLIGHT (format 7, lights on 0x8071): opened on G HUB's Static, a DPI save leaves the records as they were, a light
    // set is saved in the profile's records with its power-save copy, and control goes back to the profile; P2's factory light (0x18)
    // stays through a DPI save; over Bluetooth no rate is offered or saved.
    static string G305X()
    {
        var found = new FoundDevice
        {
            Key = "trace|g305x", Name = "G305 X SUPERLIGHT", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40BB,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8071, 0x8100 }
        };
        var text = "";
        var device = FakeMouse.G305XSuperlight();
        Func<string> records = () => "records " + string.Join(", ", new[] { 0xD0, 0xDB, 0xE6, 0xF1 }
            .Select(at => BitConverter.ToString(device.Sectors[0x0001].Skip(at).Take(11).ToArray()).Replace("-", " ")))
            + ", control " + device.Control + ", profile " + (MouseProtocol.Valid(device.Sectors[0x0001]) ? "valid" : "damaged") + "\n";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            var opened = records();
            script.Pick("DPI stage", "1200");
            script.Press("Save to P1");
            var dpiSaved = records();
            script.Pick("Dim lights after", "2 min");
            script.Pick("Lights off after", "10 min");
            script.Pick("Effect", "Breathe");
            script.Press("Color FF2020");
            script.Press("Save to P1");
            text += script.Text + "opened " + opened + "after a DPI save " + dpiSaved + "after Breathe " + records()
                + "stages " + string.Join(" ", MouseProtocol.WideStagesOf(device.Sectors[0x0001])) + ", timeouts "
                + BitConverter.ToString(device.Sectors[0x0001], MouseProtocol.WideTimeoutsAt, 4).Replace("-", " ") + "\n";
        }
        // P2 holds the factory light (0x18, two colours, which G-Lite doesn't show): a DPI save leaves its records and flags.
        device = FakeMouse.G305XSuperlight();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Onboard profile", "P2");
            script.Pick("DPI stage", "1200");
            script.Press("Save to P2");
            text += script.Text + "P2 " + string.Join(", ", new[] { 0xD0, 0xE6 }.Select(at => BitConverter.ToString(device.Sectors[0x0002], at, 11)
                .Replace("-", " "))) + ", flags " + device.Sectors[0x0002][0xFC].ToString("X2") + ", profile "
                + (MouseProtocol.Valid(device.Sectors[0x0002]) ? "valid" : "damaged") + "\n";
        }
        // Over Bluetooth no rate is offered, and a save leaves both rate bytes.
        var bluetooth = new FoundDevice
        {
            Key = "trace|g305xbluetooth", Name = "G305 X SUPERLIGHT", Kind = "mouse", Link = "Bluetooth", Index = 0xFF, Models = "Bluetooth B046",
            Features = found.Features
        };
        device = FakeMouse.G305XSuperlight();
        using (var script = Begin(() => DeviceTable.For(bluetooth).Make(bluetooth, device)))
        {
            script.Pick("DPI stage", "1600");
            script.Press("Save to P1");
            text += script.Text + "rate bytes " + BitConverter.ToString(device.Sectors[0x0001], 0, 3).Replace("-", " ") + "\n";
        }
        return text;
    }

    // Game mode on a G915 TKL, experimental: W picked and sent like on the G815; Fn, where the G815 has its right Windows key, isn't
    // hatched or pickable.
    static string G915Game()
    {
        var found = new FoundDevice
        {
            Key = "trace|g915game", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x4522, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = new FakeG915();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Game");
            script.Click("W");
            script.Do("check the keyboard's Game mode list", () => CheckGameKeys(keyboard, 0x1A));
            return script.Text + "Fn pickable: " + Pickable(script, "Fn") + "\n";
        }
    }

    // The G915 TKL's F keys in the Bindings view, experimental: F1 set to Disabled and saved into slot 1 of the profile (0x20).
    // A G915 whose 0x8100 counts other than G1-G5 and M1-M3 gets no bindings.
    static string G915Keys()
    {
        var found = new FoundDevice
        {
            Key = "trace|g915keys", Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x408E,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = new FakeG915();
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Bindings");
            script.Pick("F1", "Disabled");
            script.Press("Save to M1");
            text = script.Text + "buttons after the save: "
                + BitConverter.ToString(keyboard.Sectors[1], 0x20, 0x3C).Replace("-", "") + "\n";
        }
        var full = new FoundDevice
        {
            Key = "trace|g915full", Name = "G915 LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x407C,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        };
        using (var script = Begin(() => DeviceTable.For(full).Make(full, new FakeG915 { ButtonSlots = 15 })))
            return text + "a G915 counting 15 slots:\n" + script.Text;
    }

    // A PRO X TKL (#74): the report rate, then its lighting and F12 saved in its format 5 profile, a save cut halfway put back with the
    // changes kept on screen, Revert, and a damaged profile the factory restore refuses and the last backup mends. Then a lighting
    // remembered from before G-Lite saved to it: a save keeps the keyboard's idle times, not that one's defaults.
    static string ProXTkl()
    {
        var found = new FoundDevice
        {
            Key = "trace|proxtkl", Name = "PRO X TKL LIGHTSPEED", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B0,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = FakeG915.ProXTkl();
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Report rate", "500");
            script.Press("Save to keyboard");
            script.Pick("Effect", "Static");
            script.Pick("View", "Bindings");
            script.Click("F12");
            script.Pick("F12", "Disabled");
            script.Press("Save to keyboard");
            script.Pick("View", "Settings");
            script.Pick("Report rate", "250");
            script.Do("the next write stops halfway", () => keyboard.StopWriteAt = 0x40);
            script.Press("Save to keyboard");
            script.Press("Revert");
            script.Do("Report rate 125 saved while the screen loads", () =>
            {
                script.Pick("Report rate", "125");
                ((KeyboardPage)script.Page).Load();
                script.Press("Save to keyboard");
            });
            script.Do("Turn off after 10 min, and the factory lighting and F keys restored before it's sent", () =>
            {
                script.Pick("Turn off after", "10 min");
                script.Menu("Backups", "Restore the factory lighting and F keys");
            });
            script.Pick("Effect", "Wave");
            script.Do("the profile damaged", () => keyboard.Sectors[1][0x30] ^= 0xFF);
            script.Press("Revert");
            script.Pick("Effect", "Static");
            script.Menu("Backups", "Restore the factory lighting and F keys");
            script.RestoreNewest("Backups");
            text = script.Text + "rate and F12: " + keyboard.Sectors[1][0].ToString("X2") + " "
                + BitConverter.ToString(keyboard.Sectors[1], 0x4C, 4).Replace("-", "") + "\n";
        }
        Settings.Set("lighting." + found.SettingsKey, new Lighting { Color = 0xFF0000 }.ToText(50));
        keyboard = FakeG915.ProXTkl();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Press("Save to keyboard");
            return text + script.Text + "idle times: " + BitConverter.ToString(keyboard.Sectors[1], 0x1C, 4).Replace("-", "") + "\n";
        }
    }

    // A G715: its saved lighting read, another saved with the report rate, then an F key with G-Shift alone, and the factory lighting
    // and F keys restored, whose effect G-Lite can't show.
    static string G715()
    {
        var found = new FoundDevice
        {
            Key = "trace|g715", Name = "G715 Wireless Gaming Keyboard", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40A2,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4522, 0x4540, 0x8040, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        var keyboard = FakeG915.G715();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Wave");
            script.Pick("Report rate", "500");
            script.Press("Save to keyboard");
            script.Pick("View", "Bindings");
            script.Click("F12");
            script.Pick("F12", "G-Shift");
            script.Press("Save to keyboard");
            script.Pick("View", "Settings");
            script.Pick("Report rate", "250");
            script.Press("Revert");
            script.Menu("Backups", "Restore the factory lighting and F keys");
            return script.Text + "lighting: " + BitConverter.ToString(keyboard.Sectors[1], 0xD0, 45).Replace("-", "") + "\n";
        }
    }

    // The G515's Game mode keys go out as a bitmap of its control list (0x1B10, read once), through 0x4523: A and Enter are bits 0x38
    // and 0x3E, byte 7. Kept in presets, cleared by Clear, back with Revert, and sent again by a new page.
    static string G515Game()
    {
        var found = new FoundDevice
        {
            Key = "trace|g515game", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4,
            Features = Keyboard.Concat(new[] { 0x1B10, 0x4523 }).ToArray()
        };
        var keyboard = new FakeHidpp();
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Game");
            script.Click("A");
            script.Click("Enter");
            script.Do("check the bitmap", () => CheckBitmap(keyboard.GameBitmap, 7, 0x41));
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Shooter");
            script.Press("Save");
            script.Press("Clear all");
            script.Do("check the bitmap is empty", () => CheckBitmap(keyboard.GameBitmap, 7, 0));
            script.Press("Revert");
            script.Do("check the preset's keys are back", () => CheckBitmap(keyboard.GameBitmap, 7, 0x41));
            script.Do("quit", () => ((KeyboardPage)script.Page).Exiting());
            text = script.Text;
        }
        var pluggedAgain = new FakeHidpp();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, pluggedAgain)))
        {
            script.Do("check the bitmap is sent again", () => CheckBitmap(pluggedAgain.GameBitmap, 7, 0x41));
            return text + script.Text;
        }
    }

    static void CheckBitmap(byte[] bitmap, int at, byte value)
    {
        if (bitmap.Where((bits, index) => index != at).Any(bits => bits != 0) || bitmap[at] != value)
            throw new InvalidOperationException("the Game mode bitmap is " + BitConverter.ToString(bitmap));
    }

    // The G915 X has 0x4523 like the G515, experimental. With the full size's control list W is control 0x27 (byte 4, bit 7); Num
    // Lock 0x1B (byte 3, bit 3), G5 0x70 and Mute 0x76 (byte 14, bits 0 and 6).
    static string G915XGame()
    {
        var found = new FoundDevice
        {
            Key = "trace|g915xgame", Name = "G915 X LIGHTSPEED", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B5,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B10, 0x4523, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        var keyboard = FakeG915.G512X();
        keyboard.ControlList = FakeHidpp.G915XControlList;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("View", "Game");
            script.Click("W");
            script.Do("check the bitmap", () => CheckBitmap(keyboard.GameBitmap, 4, 0x80));
            script.Click("G5");
            script.Click("Num");
            script.Click("Mute");
            script.Do("check the bitmap", () =>
            {
                var expected = new byte[16];
                expected[3] = 0x08; expected[4] = 0x80; expected[14] = 0x41;
                if (!keyboard.GameBitmap.SequenceEqual(expected))
                    throw new InvalidOperationException("the Game mode bitmap is " + BitConverter.ToString(keyboard.GameBitmap));
            });
            return script.Text;
        }
    }

    // The G915 X's save (docs/G915X.md), the RAPID's into its report's profiles, P1's idle times set to 10 and 30 min first: the
    // screen shows them under G HUB's effect, which it can't read. Live lighting goes through host mode, then Save to P1 gives the
    // lights back, writes P1's records and its idle times (Dim after changed, Turn off after as read), its entry's CRC32 and the
    // directory's, runs P1 and sets the idle times live (0x8071 fn 7); P2, P3 and the factory files stay as read. Then the shutdown
    // effect turned off.
    static string G915XSave()
    {
        var found = new FoundDevice
        {
            Key = "trace|g915xsave", Name = "G915 X LIGHTSPEED", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B5,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
        };
        var keyboard = FakeG915.G915X();
        var running = G515Profile.ReadRunning(keyboard, 1, G515Profile.G515Length);
        var longer = (byte[])running.Profile.Clone();
        FakeHidpp.Hex("02580708").CopyTo(longer, 2);
        G515Profile.StoreRunning(keyboard, running, longer);
        var before = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color 30D050");
            script.Pick("Dim after", "2 min");
            script.Press("Save to P1");
            script.Do("check P1, the directory and the idle times", () =>
            {
                var profile = keyboard.Files[0x0008];
                var entries = OnboardEntry.Read(keyboard.Files[0x0000]);
                if (!profile.Skip(0x29).Take(5).SequenceEqual(new byte[] { 0x01, 0x30, 0xD0, 0x50, 0x02 }) || profile[0x4A] != 0
                    || !profile.Skip(2).Take(4).SequenceEqual(FakeHidpp.Hex("00780708"))
                    || !profile.Take(2).SequenceEqual(before[0x0008].Take(2))
                    || !profile.Skip(0x4B).SequenceEqual(before[0x0008].Skip(0x4B))
                    || !G515Profile.ValidDirectory(keyboard.Files[0x0000]) || entries[0].Checksum != G515Profile.Crc32(profile)
                    || keyboard.Files.Any(file => file.Key != 0x0000 && file.Key != 0x0008 && !file.Value.SequenceEqual(before[file.Key]))
                    || !keyboard.IdleTimes.SequenceEqual(FakeHidpp.Hex("00780708")) || keyboard.RunningEntry != 1)
                    throw new InvalidOperationException("P1 holds " + BitConverter.ToString(profile));
            });
            // Its report advertises the startup and shutdown effects, ramp down to off (and the demo, 0x0002, which isn't offered): the
            // shutdown effect turned off keeps its colours, and ramp down its parameter.
            script.Press("Shutdown effect");
            script.Do("check the shutdown effect", () =>
            {
                if (!keyboard.NvSettings[StartupEffect.Shutdown].SequenceEqual(FakeHidpp.Hex("02FF008180AAFF"))
                    || keyboard.NvSettings[StartupEffect.Effect][0] != 1)
                    throw new InvalidOperationException("shutdown effect " + BitConverter.ToString(keyboard.NvSettings[StartupEffect.Shutdown]));
            });
            script.Press("Ramp down to off");
            script.Do("check ramp down to off keeps its parameter", () =>
            {
                if (!keyboard.NvSettings[StartupEffect.RampDown].SequenceEqual(FakeHidpp.Hex("021E0000000000")))
                    throw new InvalidOperationException("ramp down " + BitConverter.ToString(keyboard.NvSettings[StartupEffect.RampDown]));
            });
            return script.Text;
        }
    }

    // The G515's key bindings (docs/G515.md), on a keyboard whose G HUB file holds F2 to A and F6 to Win + R: F2 changed to Ctrl + C and
    // F7 bound to Alt + Tab on the picture, F6 back to Default, then one Save writes the file over with its entry's length and CRC32.
    static string G515Bindings()
    {
        var found = new FoundDevice
        {
            Key = "trace|g515bindings", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4,
            Features = Keyboard.Concat(new[] { 0x1B05, 0x1B10, 0x4523 }).ToArray()
        };
        var keyboard = FakeHidpp.WithKeyBindings();
        var profile = keyboard.Flash[0x0008];
        var before = keyboard.Flash[0x0009];
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            var page = (KeyboardPage)script.Page;
            script.Pick("View", "Bindings");
            script.Click("F2");
            script.Pick("F2", "Keystroke…");
            script.Do("keys Ctrl + C", () => page.RecordedKeys(Keys.Control | Keys.C));
            script.Click("F7");
            script.Pick("F7", "Keystroke…");
            script.Do("keys Alt + Tab", () => page.RecordedKeys(Keys.Alt | Keys.Tab));
            script.Click("F6");
            script.Pick("F6", "Default");
            script.Do("check nothing is written before Save", () =>
            {
                if (!keyboard.Flash[0x0009].SequenceEqual(before)) throw new InvalidOperationException("written before Save");
            });
            script.Press("Save to keyboard");
            script.Do("check the file, its entry and the profile", () =>
            {
                var expected = KeyBindings.File(new[] { KeyBindings.Record(0x01, Bindings.Key(0x01, 0x06)), KeyBindings.Record(0x13, Bindings.Key(0x04, 0x2B)) });
                var entries = OnboardEntry.Read(keyboard.Flash[0x0000]);
                // In 0x000A, the lowest file the directory didn't list; the entry keeps its number, so the profile is as it was.
                if (!keyboard.Flash[0x000A].SequenceEqual(expected) || entries.Count != 2 || entries[1].File != 0x0A
                    || entries[1].Length != expected.Length || entries[1].Checksum != G515Profile.Crc32(expected)
                    || !G515Profile.ValidDirectory(keyboard.Flash[0x0000]) || !keyboard.Flash[0x0008].SequenceEqual(profile))
                    throw new InvalidOperationException("bindings " + BitConverter.ToString(keyboard.Flash[0x000A]));
            });
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    // On the G515, Bind in Onboard macros opens the Bindings view (too many keys for Bind's list): the key clicked on the picture takes
    // the new macro, and Save writes the macro file, then the bindings pointing to it.
    static string G515BindMacro()
    {
        var found = new FoundDevice
        {
            Key = "trace|g515bindmacro", Name = "G515 LIGHTSPEED TKL", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4,
            Features = Keyboard.Concat(new[] { 0x1B05, 0x1B10, 0x4523 }).ToArray()
        };
        var keyboard = FakeHidpp.WithKeyBindings();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            var page = (KeyboardPage)script.Page;
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "A, B", Keys.A, Keys.B);
            script.Press("Stop");
            script.Press("Bind to a button");
            script.Click("F9");
            script.Press("Save to keyboard");
            script.Do("check F9 points to the macro in the macro file", () =>
            {
                var directory = keyboard.Flash[0x0000];
                var entries = OnboardEntry.Read(directory).Where(entry => entry.Feature == 0x1B05).ToList();
                var macroEntry = entries.FirstOrDefault(entry => (directory[entry.At + 3] & 0xF0) == 0);
                var bindingsEntry = entries.FirstOrDefault(entry => (directory[entry.At + 3] & 0xF0) == 0x40);
                if (macroEntry == null || bindingsEntry == null) throw new InvalidOperationException("no macro or bindings entry");
                var pointers = KeyBindings.Records(keyboard.Flash[bindingsEntry.File]).Select(KeyBindings.Binding)
                    .Where(binding => binding != null && binding[0] == 0x00 && binding[1] == macroEntry.File).ToList();
                if (pointers.Count != 1) throw new InvalidOperationException(pointers.Count + " keys point to the macro file");
            });
            script.Do("quit", () => page.Exiting());
            return script.Text;
        }
    }

    static bool Pickable(Script script, string key) { return script.CanClick(key); }

    // Format 4, the original PRO X SUPERLIGHT: no lighting (its 0x8070 is hidden), no Power section (its factory profile sets no
    // timeouts, and it ignores them), and a save writes format 3's fields and keeps the LED records.
    static string Superlight()
    {
        var found = new FoundDevice
        {
            Key = "trace|superlight", Name = "PRO X SUPERLIGHT", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4093,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        var device = FakeMouse.Superlight();
        // A preset with a light, as one saved on a mouse that has lighting: nothing to send here, so the status doesn't mention it.
        Settings.Set("profile." + found.SettingsKey + ".Lit", "800,1,FF0000,5000,100,1000");
        var lightRecords = device.Sectors[1].Skip(MouseProtocol.LightRecordsAt).Take(0xFD - MouseProtocol.LightRecordsAt).ToArray();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "800");
            script.Slide("DPI", 20);
            script.Pick("Report rate", "500");
            script.Pick("View", "Bindings");
            script.Pick("Button 4", "DPI cycle");
            script.Press("Save to P1");
            script.Pick("G-Lite preset", "Lit");
            var savedRecords = device.Sectors[1].Skip(MouseProtocol.LightRecordsAt).Take(0xFD - MouseProtocol.LightRecordsAt).ToArray();
            return script.Text + "profile after the save: " + BitConverter.ToString(device.Sectors[1], 0, 0x34).Replace("-", "") + "\n"
                + "LED records after the save: " + (savedRecords.SequenceEqual(lightRecords) ? "unchanged" : "changed") + "\n";
        }
    }

    // Format 5 (docs/reports/g502xplus-4099-20261205-1415.txt), whose factory profile sets the timeouts (60 and 300, as the G502 X
    // LIGHTSPEED's): the Power section, its times written in seconds, little-endian, at 0x1C and 0x1E; the G502 X's button names;
    // the light saved in the profile's 0x8071 records with the flags at 0xFC set to 0, and lighting control given back; its factory
    // effects saved: Pulsar Point as the factory light, Neutron Null in all four records (the power-save ones at half intensity).
    static string G502XPlus()
    {
        var found = new FoundDevice
        {
            Key = "trace|g502xplus", Name = "G502 X PLUS", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4099,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2121, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        var device = FakeMouse.G502XPlus();
        Func<string> records = () => "records " + string.Join(", ", new[] { 0xD0, 0xDB, 0xE6, 0xF1 }
            .Select(at => BitConverter.ToString(device.Sectors[0x0001], at, 11).Replace("-", " ")))
            + ", flags " + device.Sectors[0x0001][0xFC].ToString("X2") + ", control " + device.Control
            + ", profile " + (MouseProtocol.Valid(device.Sectors[0x0001]) ? "valid" : "damaged") + "\n";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            var opened = records();
            script.Pick("Dim lights after", "2 min");
            script.Pick("Lights off after", "1 h");
            script.Press("Save to P1");
            var timeouts = "timeouts after the save: "
                + BitConverter.ToString(device.Sectors[1], MouseProtocol.TimeoutsAt, 4).Replace("-", " ") + ", " + records();
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Save to P1");
            var afterStatic = records();
            script.Pick("Effect", "Pulsar Point");
            script.Press("Save to P1");
            var afterPulsar = records();
            script.Pick("Effect", "Neutron Null");
            script.Press("Save to P1");
            script.Pick("View", "Bindings");
            return script.Text + "opened " + opened + timeouts + "after Static " + afterStatic + "after Pulsar Point " + afterPulsar
                + "after Neutron Null " + records();
        }
    }

    // Each LED saved on a G502 X PLUS on its cable (EffectStore): asked to press again first, uploaded to an empty slot and read back, then the profile
    // plays it; kept in a preset, which a new page finds unchanged; an upload the mouse stops leaves the profile and brings the live colours back; over the receiver it stays live.
    static string EachLedStored()
    {
        var output = "";
        foreach (bool wired in new[] { true, false })
        {
            var found = new FoundDevice
            {
                Key = wired ? "trace|eachled" : "trace|eachledradio", Name = "G502 X PLUS", Kind = "mouse", Link = wired ? "USB" : "LIGHTSPEED", Index = (byte)(wired ? 0xFF : 1),
                WirelessId = wired ? 0 : 0x4099, Models = wired ? "USB C095" : "",
                Features = new[] { 0x0001, 0x0003, 0x0005, 0x00D0, 0x1004, 0x2121, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 }
            };
            var device = FakeMouse.G502XPlus(wired);
            using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
            {
                script.Pick("Effect", "Each LED");
                script.Press("Color FF2020");
                if (wired)
                {
                    script.Menu("More preset actions", "Save as new preset…");
                    script.Type("Strip");
                    script.Press("Save");
                    script.Press("Save to P1");
                    script.Press("Save to P1");
                }
                output += (wired ? "on its cable\n" : "through its receiver\n") + script.Text;
            }
            if (!wired) continue;
            using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
            {
                script.Pick("LED", "2");
                script.Press("Color 30D050");
                device.FailsAtPacket = 5;
                script.Press("Save to P1");
                script.Press("Save to P1");
                device.FailsAtPacket = -1;
                script.Press("Save to P1");
                script.Pick("Effect", "Static");
                script.Press("Save to P1");
                output += "a new page\n" + script.Text;
            }
        }
        return output;
    }

    // The G705 (docs/reports/g705-409d-20261207-1222.txt), format 5 like the G502 X PLUS but one profile: it opens on its factory
    // light (0x18 and 0x19) picked as Immerse; the G305's button names, the shutdown effect turned off though its read is refused,
    // the Power rows named for its lights, Immerse saved back from the factory profile, Static then the smooth Cycle (0x15) saved in
    // the 0x8071 records of slots 0 and 1 (the one it lights from) with the flags at 0xFC set to 0, and lighting control given back.
    static string G705()
    {
        var found = new FoundDevice
        {
            Key = "trace|g705", Name = "G705 Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x409D,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        var device = FakeMouse.G705();
        Func<string> records = () => "records " + string.Join(", ", new[] { 0xD0, 0xDB, 0xE6, 0xF1 }
            .Select(at => BitConverter.ToString(device.Sectors[0x0001], at, 11).Replace("-", " ")))
            + ", flags " + device.Sectors[0x0001][0xFC].ToString("X2") + ", control " + device.Control
            + ", profile " + (MouseProtocol.Valid(device.Sectors[0x0001]) ? "valid" : "damaged") + "\n";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            var opened = records();
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Save to mouse");
            var afterStatic = records();
            script.Pick("Effect", "Cycle");
            script.Press("Save to mouse");
            script.Pick("View", "Bindings");
            script.Pick("View", "Settings");
            script.Press("Shutdown effect");
            var afterCycle = records();
            script.Pick("Effect", "Immerse");
            script.Press("Save to mouse");
            return script.Text + "opened " + opened + "after Static " + afterStatic + "after Cycle " + afterCycle
                + "after Immerse " + records() + "shutdown effect " + device.ShutdownState + "\n";
        }
    }

    // Format 3 with 16 slots, the G604's (docs/reports/g604-4085.txt): G HUB's keypad keys named, the rows wheel first and G4 to G9
    // last (a pick and a keystroke land in their own slots), profiles 1 and 2 on and 3 to 5 off in the footer, and a save that
    // rewrites only what changed, keeping the hidden 16th slot (90 00) and the LED records as read.
    static string G604()
    {
        var found = new FoundDevice
        {
            Key = "trace|g604", Name = "G604 Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4085,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x1300, 0x1814, 0x1815, 0x1D4B, 0x2121, 0x2201, 0x8060, 0x8070, 0x8100, 0x8110 }
        };
        var device = FakeMouse.G604();
        var read = (byte[])device.Sectors[1].Clone();
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "3000");
            script.Pick("View", "Bindings");
            script.Pick("Wheel up", "Scroll right");
            script.Pick("G4", "Keystroke…");
            script.Do("press Ctrl+Keypad 1", () => page.Recorded(Keys.Control | Keys.NumPad1));
            script.Press("Save to P1");
            var changed = Enumerable.Range(0, 253).Where(offset => device.Sectors[1][offset] != read[offset])
                .Select(offset => offset.ToString("X2"));
            return script.Text + "bytes changed by the save: " + string.Join(" ", changed) + "\n";
        }
    }

    // A G Pro Wireless (format 3): two stages edited, each keeping its edit when the other is picked and sent when picked; a preset
    // keeps both and the picked stage, and brings them back after another change; a save writes both, and the DPI Shift stage
    // assigned by a right click.
    static string Stages()
    {
        var found = new FoundDevice
        {
            Key = "trace|stages", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4079,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        var device = new FakeMouse();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.RightClick("DPI stage", "800", "Assign DPI Shift");
            script.Pick("DPI stage", "800");
            script.Slide("DPI", 20);
            script.Pick("DPI stage", "3200");
            script.Slide("DPI", 50);
            script.Pick("DPI stage", "1100");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Stages");
            script.Press("Save");
            script.Pick("G-Lite preset", "–");
            script.Slide("DPI", 30);
            script.Pick("DPI stage", "400");
            script.Pick("G-Lite preset", "Stages");
            script.Press("Save to mouse");
            return script.Text + "stages after the save: " + string.Join(" ", MouseProtocol.StagesOf(device.Sectors[1]))
                + ", DPI Shift: stage " + device.Sectors[1][MouseProtocol.ShiftStageAt] + "\n";
        }
    }

    // Format 7: the buttons read from 0x30. Its DPI list here is in steps of 1 (made up: no report has one with more than 1000
    // values), so a typed 2111 is saved as typed, by a preset too, while the slider goes in steps of 50.
    static string Dex()
    {
        var found = new FoundDevice
        {
            Key = "trace|dex", Name = "PRO X 2 DEX", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B8,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2202, 0x8061, 0x8100 }
        };
        var device = FakeMouse.Dex();
        device.WideDpiPages = new[] { "0064E001ABE00000" };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Lift-off distance", "High");
            script.Press("Revert changes");
            script.TypeDpi("2111");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Exact");
            script.Press("Save");
            script.Pick("G-Lite preset", "–");
            script.Slide("DPI", 50);
            script.Pick("G-Lite preset", "Exact");
            // Not in a preset: Revert undoes it with one picked.
            script.Pick("Sleep after", "10 min");
            script.Press("Revert changes");
            script.Pick("Lift-off distance", "Low");
            script.Pick("Bunny hopping", "200 ms");
            script.Pick("Sleep after", "5 min");
            script.Press("Save to mouse");
            var saved = BitConverter.ToString(device.Sectors[1], 0, 0x30).Replace("-", "");
            script.Pick("View", "Bindings");
            return script.Text + "profile after the save: " + saved + "\n";
        }
    }

    // A PRO X2 SUPERSTRIKE (format 8): its clicks set live on both buttons or one (0x1B0C fn 1), saved at 0x26 in the profile and sent
    // again after the reload; the factory restore brings back the factory profile's.
    static string Superstrike()
    {
        var found = new FoundDevice
        {
            Key = "trace|superstrike", Name = "PRO X2 SUPERSTRIKE", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40BD,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x1B0C, 0x2202, 0x8061, 0x8100 }
        };
        var text = "";
        var device = FakeMouse.Superstrike();
        Func<string> clicks = () => "profile "
            + BitConverter.ToString(device.Sectors[1], MouseProtocol.AnalogButtonsAt, 6).Replace("-", " ")
            + (MouseProtocol.Valid(device.Sectors[1]) ? "" : ", damaged") + ", live "
            + string.Join(" / ", device.AnalogButtons.Select(record => BitConverter.ToString(record).Replace("-", " "))) + "\n";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Click haptics", "5");
            script.Pick("Button", "Left");
            script.Pick("Actuation point", "7");
            script.Pick("Rapid trigger", "Off");
            var live = clicks();
            script.Press("Save to P1");
            var saved = clicks();
            // P2 is off in the directory: turned on when picked; it runs with its own clicks, and P1 keeps its own.
            script.Pick("Onboard profile", "P2");
            script.Pick("Click haptics", "1");
            script.Press("Save to P2");
            var second = "P2 " + BitConverter.ToString(device.Sectors[2], MouseProtocol.AnalogButtonsAt, 6).Replace("-", " ")
                + ", directory " + BitConverter.ToString(device.Sectors[0], 0, 8).Replace("-", " ") + "\n";
            script.Pick("Onboard profile", "P1");
            var backOnP1 = clicks();
            script.Menu("Backups", "Restore the factory profile to P1");
            text = script.Text + "before the save: " + live + "after the save: " + saved + "after P2's save: " + second
                + "back on P1: " + backOnP1 + "after the factory restore: " + clicks();
        }
        // Clicks set live and not saved (haptics 5 on the left, as G HUB could leave them) show as a change to save; a left record read
        // with bit 1 set is refused when sent, and the screen goes back to what the mouse has.
        device = FakeMouse.Superstrike();
        device.AnalogButtons[0] = FakeHidpp.Hex("0C0916");
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Button", "Left");
            script.Pick("Actuation point", "4");
            return text + script.Text + "live " + string.Join(" / ",
                device.AnalogButtons.Select(record => BitConverter.ToString(record).Replace("-", " "))) + "\n";
        }
    }

    // Nothing live: the stage, rate and colour wait for Save to mouse, which writes profile 1's report in one go and reads it back.
    static string G300()
    {
        var device = new FakeG300();
        var found = new FoundDevice
        {
            Key = "trace|g300", Name = "G300 Gaming Mouse", Kind = "mouse", Models = "USB C246", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c246&mi_01&col03"
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "1500");
            script.Pick("Report rate", "500");
            script.Press("Color FFD000");
            script.Pick("View", "Bindings");
            script.Pick("View", "Settings");
            script.Press("Save to mouse");
            script.Do("check profile 1 as saved: yellow, 500 Hz, the 1500 DPI level the default, the buttons as they were", () =>
            {
                var want = FakeHidpp.Hex("F303030204860A40" + "010000020000030000" + "0A00000B00000C0000" + "040000050000" + "0D0000");
                if (!device.Profiles[0].SequenceEqual(want))
                    throw new InvalidOperationException("profile 1 holds " + BitConverter.ToString(device.Profiles[0]));
            });
            return script.Text;
        }
    }

    // The original G502, wired: profile format 1 in 256-byte sectors, three profiles in the footer (P1 to P3), each saved and restored
    // from its own factory copy, and the mouse's own profile switch (0x8100 event fn 0).
    static string ProteusCore()
    {
        var device = FakeMouse.ProteusCore();
        var found = new FoundDevice
        {
            Key = "trace|g502core", Name = "Tunable FPS Gaming Mouse G502", Kind = "mouse", Models = "USB C07D",
            Link = "USB", Index = 0xFF, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1300, 0x2201, 0x8060, 0x8100, 0x8110 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Effect", "Breathe");
            script.Slide("Brightness", 40);
            script.Slide("Speed", 80);
            script.Pick("Effect", "Static");
            script.Pick("Effect", "Off");
            script.Pick("DPI stage", "3200");
            script.Slide("DPI", 40);
            script.Press("Angle snapping");
            script.Pick("DPI lights", "Always on");
            script.Pick("Report rate", "500");
            script.Press("Save to P1");
            script.Pick("Onboard profile", "P3");
            script.Pick("DPI stage", "8800");
            script.Slide("DPI", 50);
            script.Pick("Onboard profile", "P2");
            script.Pick("Onboard profile", "P3");
            script.Pick("DPI stage", "10250");
            script.Slide("DPI", 30);
            script.Press("Save to P3");
            script.Menu("Backups", "Restore the factory profile to P3");
            script.Do("the mouse's profile button", () =>
            {
                device.Call(device.FeatureIndex(0x8100), 3, 0x00, 0x02);
                ((MousePage)script.Page).Heard(device.FeatureIndex(0x8100), 0);
            });
            // Not in a preset: Revert puts it back on the mouse all the same.
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Snap");
            script.Press("Save");
            script.Press("Angle snapping");
            script.Press("Revert changes");
            script.Do("the screen left", () => ((MousePage)script.Page).Hidden());
            return script.Text;
        }
    }

    // A G Pro Wireless as G HUB left it, five profiles with only P1 on: all five in the footer, P2 picked, which turns it on in the
    // directory before it runs, then saved.
    static string ProWirelessSlots()
    {
        var device = FakeMouse.ProWireless();
        var found = new FoundDevice
        {
            Key = "trace|gproslots", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4079, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Onboard profile", "P2");
            script.Do("check the directory: P1 and P2 on, P3 to P5 off, a valid CRC", () =>
            {
                var directory = device.Sectors[0x0000];
                if (!MouseProtocol.Valid(directory) || !directory.Take(20).SequenceEqual(FakeHidpp.Hex("000101FF000201FF000300FF000400FF000500FF")))
                    throw new InvalidOperationException("the directory holds " + BitConverter.ToString(directory.Take(20).ToArray()));
            });
            script.Pick("DPI stage", "3200");
            script.Press("Save to P2");
            script.Pick("Onboard profile", "P1");
            script.Pick("Onboard profile", "P2");
            // Changes not saved, and those made while the profile the mouse's button switched to is read, were for the one shown: dropped,
            // not sent to it nor mixed into it.
            var saved = (byte[])device.Sectors[1].Clone();
            Action<int> run = sector =>
            {
                device.Call(device.FeatureIndex(0x8100), 3, 0x00, (byte)sector);
                page.Load();
            };
            script.Slide("Brightness", 40);
            script.Do("the mouse's button runs P1, a light not saved", () => run(1));
            script.Do("the mouse's button runs P2, the brightness changed before it's read", () => { run(2); script.Slide("Brightness", 70); });
            script.Do("the mouse's button runs P1, a stage picked before it's read", () => { run(1); script.Pick("DPI stage", "400"); });
            script.Do("a preset with a rate this mouse doesn't have", () => typeof(MousePage)
                .GetMethod("ApplyPreset", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(page, new object[] { "1600,1,30D050,5000,100,4000" }));
            script.Do("check the screen matches a preset with that rate", () =>
            {
                Func<string, object[], object> call = (name, values) => typeof(MousePage)
                    .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(page, values);
                var fields = ((string)call("Current", null)).Split(',');
                fields[5] = "4000";
                if (!(bool)call("Matches", new object[] { string.Join(",", fields) })) throw new InvalidOperationException("it doesn't");
            });
            script.Press("Save to P1");
            var changed = Enumerable.Range(0, 253).Where(offset => device.Sectors[1][offset] != saved[offset])
                .Select(offset => offset.ToString("X2"));
            return script.Text + "bytes changed by the save: " + string.Join(" ", changed) + "\n";
        }
    }

    // A macro made on a G Pro Wireless whose wheel click holds G HUB's (a tap of A in sector 6): in Onboard macros, New and three keys
    // recorded (Shift + S folded into one key step), then picked with Macros on both left side buttons, saved once to sector 7, the first free one, before the profile
    // that points to it.
    static string ProWirelessMacro()
    {
        var device = FakeMouse.ProWireless();
        var found = new FoundDevice
        {
            Key = "trace|gpromacro", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4079, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "A, Shift+S, D", Keys.A, Keys.Shift | Keys.S, Keys.D);
            script.Press("Stop");
            script.Press("Onboard macros");
            script.Pick("View", "Bindings");
            foreach (var button in new[] { "Left side, back", "Left side, front" }) script.PickInMenu(button, "Macros", "Macro 2");
            script.Press("Save to P1");
            script.Do("check both buttons point to one macro in sector 7", () =>
            {
                if (!device.Sectors[1].Skip(0x2C).Take(8).SequenceEqual(FakeHidpp.Hex("0007000000070000")))
                    throw new InvalidOperationException("the buttons hold " + BitConverter.ToString(device.Sectors[1].Skip(0x2C).Take(8).ToArray()));
            });
            return script.Text;
        }
    }

    // A macro on the G815: in Onboard macros, New and two keys recorded, then picked with Macros on G5 in M2 and saved to the first
    // free sector before M2. From M1 the view reads M2 in the background, and Unbind writes M2 in place, not run (no fn 3), G5 back
    // to its factory key.
    static string G815Macro()
    {
        return KeyboardMacro(new FoundDevice
        {
            Key = "trace|g815macro", Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8040, 0x8071, 0x8100 }
        }, new FakeG915());
    }

    // The same on a full-size G915 (experimental), which has the G815's G1 to G5 and M1 to M3: 8 button slots.
    static string G915Macro()
    {
        return KeyboardMacro(new FoundDevice
        {
            Key = "trace|g915macro", Name = "G915 LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard", Link = "LIGHTSPEED",
            Index = 1, WirelessId = 0x407C, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x8040, 0x8071, 0x8081, 0x8100 }
        }, new FakeG915 { ButtonSlots = 8 });
    }

    static string KeyboardMacro(FoundDevice found, FakeG915 keyboard)
    {
        using (var script = Begin(() => DeviceTable.For(found).Make(found, keyboard)))
        {
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "A, B", Keys.A, Keys.B);
            script.Press("Stop");
            script.Press("Onboard macros");
            script.Pick("Onboard profile", "M2");
            script.Pick("View", "Bindings");
            script.PickInMenu("G5", "Macros", "Macro 1");
            script.Press("Save to M2");
            byte[] pointer = null;
            script.Do("check G5 in M2 points to the macro, in a free sector", () =>
            {
                pointer = keyboard.Sectors[2].Skip(0x30).Take(4).ToArray();
                byte[] sector;
                if (pointer[0] != 0 || pointer[1] < 4 || !keyboard.Sectors.TryGetValue(pointer[1], out sector) || !MouseProtocol.Valid(sector))
                    throw new InvalidOperationException("G5 in M2 holds " + BitConverter.ToString(pointer));
            });
            script.Pick("Onboard profile", "M1");
            script.Press("Onboard macros");
            script.Press("Unbind the macro from its buttons");
            script.Press("Unbind the macro");
            script.Do("check G5 in M2 is its factory key again, M1 still running", () =>
            {
                var unbound = keyboard.Sectors[2].Skip(0x30).Take(4).ToArray();
                if (!unbound.SequenceEqual(keyboard.Sectors[0x102].Skip(0x30).Take(4)) || !MouseProtocol.Valid(keyboard.Sectors[2]) || keyboard.Running != 1)
                    throw new InvalidOperationException("G5 in M2 holds " + BitConverter.ToString(unbound) + ", profile " + keyboard.Running + " runs");
            });
            return script.Text;
        }
    }

    // A G Pro Wireless G HUB left in host mode: while G HUB runs, the screen says so and its Stop G HUB stops it, then the mouse is
    // switched back to its onboard profiles; G HUB taking it again before a save leaves the profile unwritten and the edit kept,
    // saved once Settings stopped G HUB; once G HUB is gone, opening the screen switches it back.
    static string ProWirelessHost()
    {
        var found = new FoundDevice
        {
            Key = "trace|gprohost", Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4079, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        var device = FakeMouse.ProWireless();
        device.Mode = 2;
        hostRunning = true;
        string first;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Press("Stop G HUB");
            script.Pick("DPI stage", "3200");
            script.Do("G HUB starts and takes the mouse", () => { hostRunning = true; device.Mode = 2; });
            script.Press("Save to P1");
            script.Do("Settings stops G HUB", () => { hostRunning = false; LogitechSoftware.ReportStopped("ghub"); });
            script.Press("Save to P1");
            script.Do("check the picked stage is saved as P1's default", () =>
            {
                if (device.Sectors[1][MouseProtocol.DefaultStageAt] != 3)
                    throw new InvalidOperationException("P1's default stage is " + device.Sectors[1][MouseProtocol.DefaultStageAt]);
            });
            first = script.Text;
        }
        hostRunning = false;
        var again = FakeMouse.ProWireless();
        again.Mode = 2;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, again))) return first + "with G HUB stopped\n" + script.Text;
    }

    // Everything waits for Save, which writes the profile, waits out the reads it refuses, and picks the stage.
    static string G602()
    {
        var device = new FakeG602();
        var original = (byte[])device.Profile.Clone();
        var found = DemoDevices.Scan().First(candidate => candidate.Key == "demo|g602");
        string text;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "2000");
            script.Pick("Report rate", "125");
            script.Press("Revert changes");
            script.Pick("DPI stage", "1000");
            script.Slide("DPI", 4);
            script.Pick("Report rate", "250");
            script.Press("Save to mouse");
            script.Do("check stage 2 at 1250 DPI, picked, and 250 Hz, the rest as it was", () =>
            {
                var want = (byte[])original.Clone();
                want[1] = 2;
                want[2] = 1;
                want[5] = 5;
                if (!device.Profile.SequenceEqual(want) || device.Stage != 1)
                    throw new InvalidOperationException("stage " + device.Stage + ", profile " + BitConverter.ToString(device.Profile));
            });
            var page = (MousePage)script.Page;
            script.Do("the mouse's DPI up", () => { device.Stage = 2; page.G602Pressed(0x200); });
            script.Slide("DPI Shift", 0);
            script.Pick("View", "Bindings");
            script.Pick("G4", "DPI Shift");
            script.Pick("G9", "Back");
            script.Do("the mouse's DPI down with unsaved changes", () => { device.Stage = 1; page.G602Pressed(0x400); });
            script.Press("Save to mouse");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Work");
            script.Press("Save");
            script.Pick("G-Lite preset", "–");
            script.Pick("G-Lite preset", "Work");
            text = script.Text;
        }
        // Turned off and on, it's on its third stage: the preset, on the second, still matches.
        device.Stage = 2;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
            return text + script.Text;
    }

    // Nothing live, as on the G300: the stage, rate, light and DPI shift wait for Save to mouse, which writes mode 1's report in one
    // go and reads it back; then mode 3 picked on the mouse, and its 20 buttons in the Bindings view.
    static string G600()
    {
        var device = new FakeG600();
        var found = new FoundDevice
        {
            Key = "trace|g600", Name = "G600 Gaming Mouse", Kind = "mouse", Models = "USB C24A", Link = "USB", Index = 0xFF,
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24a&mi_01&col03"
        };
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            var before = (byte[])device.Modes[0].Clone();
            script.Pick("DPI stage", "2000");
            script.Pick("Report rate", "500");
            script.Pick("Effect", "Static");
            script.Press("Color FFD000");
            script.Press("Save to mouse");
            script.Do("check mode 1 as saved: yellow, 500 Hz, the 2000 DPI level the default, the rest as it was", () =>
            {
                var want = (byte[])before.Clone();
                want[1] = 0xFF; want[2] = 0xD0; want[3] = 0x00; want[4] = 0x00;
                want[11] = 1;
                want[13] = 3;
                if (!device.Modes[0].SequenceEqual(want))
                    throw new InvalidOperationException("mode 1 holds " + BitConverter.ToString(device.Modes[0]));
            });
            script.Do("mode 3 picked on the mouse, then the screen loads again", () => { device.Mode = 2; device.Level = 3; page.Load(); });
            script.Pick("View", "Bindings");
            return script.Text;
        }
    }

    // The startup effect, kept on the mouse: a G203 LIGHTSYNC (C092) with its lights on 0x8071 (lghub-linux), then a mouse on 0x8070.
    static string Startup()
    {
        var text = "";
        var rgb = new FakeMouse { Rgb = true };
        var lightsync = new FoundDevice
        {
            Key = "trace|g203", Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8071, 0x8100 }
        };
        var colors = (byte[])rgb.StartupColors.Clone();
        using (var script = Begin(() => DeviceTable.For(lightsync).Make(lightsync, rgb)))
        {
            script.Press("Startup effect");
            script.Press("Demo at startup");
            text += script.Text + "startup effect " + rgb.StartupState + ", demo " + rgb.DemoState + ", colours "
                + (rgb.StartupColors.SequenceEqual(colors) ? "kept" : "changed") + "\n";
        }
        var led = new FakeMouse { LedStartup = true };
        var g502 = new FoundDevice
        {
            Key = "trace|g502hero", Name = "G502 HERO Gaming Mouse", Kind = "mouse", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        using (var script = Begin(() => DeviceTable.For(g502).Make(g502, led)))
        {
            script.Press("Startup effect");
            script.Press("Startup effect");
            script.Press("Demo at startup");
            text += script.Text + "startup effect " + led.StartupState + ", demo " + led.DemoState + "\n";
        }
        var g413 = FakeSpeaker.G413Silver();
        var keyboard = new FoundDevice
        {
            Key = "trace|g413startup", Name = "G413 Silver Mechanical Gaming Keyboard", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8070 }
        };
        using (var script = Begin(() => DeviceTable.For(keyboard).Make(keyboard, g413)))
        {
            script.Press("Startup effect");
            text += script.Text + "state " + g413.StartupState + "\n";
        }
        return text;
    }

    // The original G903 from its report (docs/reports/g903-4067.txt): format 3 with 256-byte sectors and two 0x8070 zones. A save
    // of a stage and a Static rewrites only those bytes, both LED records and the CRC at 0xFE.
    static string G903()
    {
        var found = new FoundDevice
        {
            Key = "trace|g903original", Name = "Logitech G903 Wired/Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4067, Models = "USB C086",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x1300, 0x2201, 0x8060, 0x8070, 0x8100, 0x8110 }
        };
        var device = FakeMouse.G903();
        string text;
        var read = (byte[])device.Sectors[1].Clone();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "1600");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Save to P1");
            var changed = Enumerable.Range(0, 256).Where(offset => device.Sectors[1][offset] != read[offset])
                .Select(offset => offset.ToString("X2"));
            text = script.Text + "bytes changed by the save: " + string.Join(" ", changed) + ", profile "
                + (MouseProtocol.Valid(device.Sectors[1]) ? "valid" : "damaged") + "\n";
        }
        // The second zone with a light of its own: the first's, shown, picked again goes to both.
        FakeHidpp.Hex("012020FF").CopyTo(device.Sectors[1], 0xDB);
        MouseProtocol.WriteChecksum(device.Sectors[1]);
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Press("Color FF2020");
            script.Press("Save to P1");
            return text + script.Text + "zones " + BitConverter.ToString(device.Sectors[1], 0xD0, 4) + ", " + BitConverter.ToString(device.Sectors[1], 0xDB, 4) + "\n";
        }
    }

    // The G703 from Solaar's dump: a stage, a light on both zones and angle snapping, saved on format 3.
    static string G703()
    {
        var found = new FoundDevice
        {
            Key = "trace|g703", Name = "G703 Wired/Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4070,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x2230, 0x8060, 0x8070, 0x8100, 0x8110 }
        };
        var device = FakeMouse.G703();
        var read = (byte[])device.Sectors[1].Clone();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("DPI stage", "800");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Angle snapping");
            script.Press("Save to mouse");
            script.Pick("View", "Bindings");
            return script.Text + "bytes changed by the save: " + string.Join(" ", Enumerable.Range(0, read.Length)
                .Where(offset => device.Sectors[1][offset] != read[offset]).Select(offset => offset.ToString("X2")))
                + ", profile " + (MouseProtocol.Valid(device.Sectors[1]) ? "valid" : "damaged") + "\n";
        }
    }

    // The G903 HERO from Solaar's dump: format 4 with 12 buttons and two 0x8071 clusters, both lit live and both saved in the
    // profile's records, with their half-intensity copies.
    static string G903Hero()
    {
        var found = new FoundDevice
        {
            Key = "trace|g903", Name = "G903 LIGHTSPEED Wireless Gaming Mouse w/ HERO", Kind = "mouse", Link = "LIGHTSPEED", Index = 1,
            WirelessId = 0x4087, Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x1D4B, 0x2121, 0x2201, 0x8060, 0x8071, 0x8100, 0x8110 }
        };
        var device = FakeMouse.G903Hero();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Press("Save to mouse");
            return script.Text + "records " + string.Join(", ", new[] { 0xD0, 0xDB, 0xE6, 0xF1 }
                .Select(at => BitConverter.ToString(device.Sectors[0x0001].Skip(at).Take(11).ToArray()).Replace("-", " ")))
                + ", profile " + (MouseProtocol.Valid(device.Sectors[0x0001]) ? "valid" : "damaged") + "\n";
        }
    }

    // A G203 LIGHTSYNC (format 4) and its lights on 0x8071: set live, saved in the profile's records with their power-save copies,
    // control given back after the save and on open; its four LEDs on 0x8081 (Each LED), live and never saved.
    static string Lightsync()
    {
        var found = new FoundDevice
        {
            Key = "trace|lightsync", Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse", Link = "USB", Index = 0xFF, Models = "USB C092",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100 }
        };
        var text = "";
        var device = FakeMouse.G203Lightsync();
        Func<string> records = () => "records " + string.Join(", ", new[] { 0xD0, 0xDB, 0xE6, 0xF1 }
            .Select(at => BitConverter.ToString(device.Sectors[0x0001].Skip(at).Take(11).ToArray()).Replace("-", " ")))
            + ", control " + device.Control + ", profile " + (MouseProtocol.Valid(device.Sectors[0x0001]) ? "valid" : "damaged") + "\n";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Slide("Brightness", 50);
            script.Press("Save to mouse");
            var savedStatic = records();
            script.Pick("Effect", "Each LED");
            script.Pick("LED", "Middle");
            script.Press("Color 3080FF");
            text += script.Text + "after Static " + savedStatic + "after Each LED: LEDs " + string.Join(" ", device.LedColors
                .OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value.ToString("X6"))) + ", frames " + device.Frames
                + ", " + records();
        }
        // Opened again, it shows the saved Static and gives control back, dropping Each LED.
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            var opened = records();
            script.Slide("DPI", 50);
            script.Press("Save to mouse");
            var dpiSaved = records();
            script.Pick("Effect", "Breathe");
            script.Press("Save to mouse");
            script.Pick("Effect", "Cycle");
            script.Press("Save to mouse");
            script.Press("Startup effect");
            text += script.Text + "opened " + opened + "after a DPI save " + dpiSaved + "cluster " + BitConverter.ToString(device.Cluster).Replace("-", " ")
                + ", startup effect " + device.StartupState + ", " + records();
        }
        // The startup effect it won't read shows as G-Lite last set it. A save that doesn't change the light leaves the profile's
        // records as they were, the report's power-save record at 0xE6 (00 then FF) too.
        device = FakeMouse.G203Lightsync();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Slide("DPI", 50);
            script.Press("Save to mouse");
            text += script.Text + records();
        }
        return text;
    }

    static string Wheel()
    {
        var device = new FakeMouse { Wheel = true };
        var found = new FoundDevice
        {
            Key = "trace|wheel", Name = "G502 LIGHTSPEED Wireless Gaming Mouse", Kind = "mouse",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x407F,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2121, 0x2201, 0x8060, 0x8070, 0x8100 }
        };
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Do("watch, off", () => page.Watch());
            script.Press("Invert scrolling");
            script.Do("watch, on", () => page.Watch());
            script.Do("power cycle, then watch", () => { device.WheelMode = 0; page.Watch(); });
            script.Press("Invert scrolling");
            script.Do("watch, off", () => page.Watch());
            return script.Text;
        }
    }

    static string Buttons()
    {
        var device = FakeMouse.G502();
        var found = new FoundDevice
        {
            Key = "trace|buttons", Name = "G502 LIGHTSPEED Wireless Gaming Mouse", Kind = "mouse",
            Link = "LIGHTSPEED", Index = 1, WirelessId = 0x407F,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2121, 0x2201, 0x8060, 0x8070, 0x8100, 0x8110 }
        };
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("View", "Bindings");
            script.Do("G7 pressed on the mouse", () => page.Pressed(0x0040));
            script.Pick("G7", "Next profile");
            script.Pick("Thumb, front", "Keystroke…");
            script.Do("keys Ctrl + Shift + M", () => page.Recorded(Keys.Control | Keys.Shift | Keys.M));
            script.Press("Save to mouse");
            script.Pick("G8", "Disabled");
            script.Press("Revert changes");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Keys");
            script.Press("Save");
            script.Pick("G9", "Mute");
            script.Pick("View", "Settings");
            script.Pick("Report rate", "250");
            script.Press("Revert changes");
            script.Pick("G-Lite preset", "–");
            script.Pick("Report rate", "500");
            script.Press("Save to mouse");
            script.Pick("G-Lite preset", "Keys");
            script.Pick("View", "Bindings");
            script.Pick("Left button", "Back");
            script.Pick("Thumb, back", "Left click");
            script.Press("Save to mouse");
            return script.Text;
        }
    }

    // The G-Shift layer (docs/g-shift.md) on a G502 X PLUS: P2, whose Sniper is G-Shift as it came, its wheel's rows too, then P3, whose
    // layer was never written, saved once G9 is G-Shift; a preset with the layer; a macro picked for a row of it in Bind.
    static string GShift()
    {
        var device = FakeMouse.G502XPlus();
        var found = new FoundDevice
        {
            Key = "trace|gshift", Name = "G502 X PLUS", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4099,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x1004, 0x2121, 0x2201, 0x8060, 0x8071, 0x8081, 0x8100, 0x8110 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Pick("Onboard profile", "P2");
            script.Pick("View", "Bindings");
            script.Press("G-Shift layer");
            script.Pick("G-Shift + Wheel up", "Next track");
            script.Press("Save to P2");
            script.Pick("Onboard profile", "P3");
            script.Press("G-Shift layer");
            script.Pick("G9", "G-Shift");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Shift");
            script.Press("Save");
            script.Press("Save to P3");
            // Clears "Saved to the mouse", which would go by itself 8 s later, partway through the macro.
            script.Pick("G8", "Mute");
            script.Press("Revert changes");
            script.Press("Onboard macros");
            script.Press("New macro");
            script.Press("Record");
            script.TypeKeys("Steps", "A", Keys.A);
            script.Press("Stop");
            script.Press("Bind");
            script.Press("Bind in the G-Shift layer");
            script.PressKeys("Bind list", "Down, Enter", Keys.Down, Keys.Enter);
            script.Press("Onboard macros");
            return script.Text;
        }
    }

    static string G815GShift()
    {
        var found = new FoundDevice
        {
            Key = "trace|g815gshift", Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Link = "USB", Index = 0xFF,
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x4522, 0x4540, 0x8040, 0x8071, 0x8100 }
        };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeG915())))
        {
            script.Pick("View", "Bindings");
            script.Click("G2");
            script.Press("G-Shift layer");
            script.Press("G-Shift layer");
            script.Pick("G1", "G-Shift");
            script.Press("G-Shift layer");
            script.Click("G3");
            script.Pick("G-Shift + G3", "Mute");
            script.Click("G1");
            script.Press("Save to M1");
            script.Menu("Backups", "Restore the factory profile");
            return script.Text;
        }
    }

    static string G9x()
    {
        var found = new FoundDevice
        {
            Key = "trace|g9x", Name = "G9x Laser Mouse", Kind = "mouse",
            Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c066&mi_01&col04"
        };
        var device = new FakeG9x();
        MousePage page = null;
        using (var script = Begin(() => page = (MousePage)DeviceTable.For(found).Make(found, device)))
        {
            script.Slide("DPI", 30);
            script.Pick("Effect", "Static");
            script.Press("Color 3080FF");
            script.Pick("Report rate", "500");
            script.Press("Save to P1");
            script.Pick("Effect", "Off");
            script.Press("Revert changes");
            // The buttons: one to a special, one to a keystroke, and the cycling DPI up that LGS doesn't offer.
            script.Pick("View", "Bindings");
            var read = (byte[])device.Pages[2].Clone();
            script.Pick("Thumb, back", "Cycle profile");
            script.Pick("Wheel tilt left", "Keystroke…");
            script.Do("press Ctrl+Shift+F5", () => page.Recorded(Keys.Control | Keys.Shift | Keys.F5));
            script.Pick("DPI down", "DPI cycle");
            script.Press("Save to P1");
            var changed = Enumerable.Range(0, 0x4E).Where(offset => device.Pages[2][offset] != read[offset])
                .Select(offset => offset.ToString("X2"));
            script.Do("bytes changed by the save: " + string.Join(" ", changed), () => { });
            // P3's thumb buttons hold macros, shown as such and kept by a save.
            script.Pick("Onboard profile", "P3");
            script.Pick("DPI up", "Middle click");
            script.Press("Save to P3");
            // A rate picked keeps the changes not saved yet, and is saved with them.
            script.Pick("Thumb, back", "Middle click");
            script.Pick("View", "Settings");
            script.Pick("Report rate", "250");
            script.Press("Save to P3");
            script.Do("check P3 holds 250 Hz", () =>
            {
                if (device.Pages[4][G9xRegisters.ReportIntervalAt] != 4) throw new InvalidOperationException("every " + device.Pages[4][G9xRegisters.ReportIntervalAt] + " ms");
            });
            script.Pick("Report rate", "125");
            script.Press("Revert changes");
            return script.Text;
        }
    }

    // The G9 (docs/G9x.md, "A real G9"): DPI through short 0x63, saved as a one-byte mode code in its 56-byte profile, a button
    // changed, then the third profile run and saved.
    static string G9()
    {
        var found = new FoundDevice
        {
            Key = "trace|g9", Name = "G9 Laser Mouse", Kind = "mouse",
            Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c048&mi_01&col04"
        };
        var device = FakeG9x.G9();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Slide("DPI", 10);
            script.Pick("Effect", "Static");
            script.Press("Color 3080FF");
            script.Pick("Report rate", "500");
            script.Press("Save to P2");
            var read = (byte[])device.Pages[3].Clone();
            script.Pick("View", "Bindings");
            script.Pick("DPI down", "DPI cycle");
            script.Press("Save to P2");
            var changed = Enumerable.Range(0, 56).Where(offset => device.Pages[3][offset] != read[offset])
                .Select(offset => offset.ToString("X2"));
            script.Do("bytes changed by the save: " + string.Join(" ", changed), () => { });
            script.Pick("Onboard profile", "P3");
            script.Pick("DPI up", "Middle click");
            script.Press("Save to P3");
            return script.Text;
        }
    }

    // The G700 on its cable: the G700 layout's modes (an X and a Y byte in units of 400/17 DPI), the default mode at 20, the interval
    // at 24 and a button from 35 saved, then another profile run.
    static string G700()
    {
        var found = new FoundDevice
        {
            Key = "trace|g700", Name = "G700 Wireless Gaming Mouse", Kind = "mouse",
            Link = "USB", Index = 0, Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c06b&mi_01&col04"
        };
        var device = FakeG9x.G700();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, device)))
        {
            script.Slide("DPI", 30);
            script.Pick("Report rate", "1k");
            var read = (byte[])device.Pages[2].Clone();
            script.Pick("View", "Bindings");
            script.Pick("Button 6", "DPI cycle");
            script.Press("Save to P1");
            var changed = Enumerable.Range(0, 74).Where(offset => device.Pages[2][offset] != read[offset])
                .Select(offset => offset.ToString("X2"));
            script.Do("bytes changed by the save: " + string.Join(" ", changed), () => { });
            script.Pick("Onboard profile", "P2");
            return script.Text;
        }
    }

    static string Headset()
    {
        var found = new FoundDevice
        {
            Key = "trace|headset", Name = "PRO X Wireless Gaming Headset", Kind = "headset",
            Link = "LIGHTSPEED", Index = 0xFF, Path = @"\\?\hid#vid_046d&pid_0aba&mi_03&col01",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8310, 0x8300, 0x1F20 }
        };
        var headset = new FakeHeadset();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Slide("Sidetone", 40);
            // The equalizer (experimental): 4 kHz at +4 dB, written with persistence 1, then every band flat.
            script.Slide("4 kHz", 16);
            script.Do("check the headset's bands", () => CheckBands(headset, 0, 0, 0, 0, 0, 1, 3, 4, 6, 6));
            script.Press("Flat");
            script.Do("check the bands are flat", () => CheckBands(headset, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
            script.Pick("Turn off after", "30 min");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Calls");
            script.Press("Save");
            script.Slide("Sidetone", 10);
            script.Press("Revert changes");
            script.Pick("G-Lite preset", "–");
            script.Do("the headset turns off and the screen is read again", () => { headset.Off = true; ((DevicePage)script.Page).Load(); });
            script.Do("the headset turns on", () => { headset.Off = false; found.Battery = 71; ((DevicePage)script.Page).SetFound(found); });
            script.Pick("G-Lite preset", "Calls");
            return script.Text + HeadsetOffAtStart(found);
        }
    }

    // The preset picked last goes to the headset once it's on.
    static string HeadsetOffAtStart(FoundDevice found)
    {
        var headset = new FakeHeadset { Off = true };
        found.Battery = -1;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Do("the headset turns on", () => { headset.Off = false; found.Battery = 71; ((DevicePage)script.Page).SetFound(found); });
            return "\noff when G-Lite starts\n" + script.Text;
        }
    }

    // The G733 (#31): its idle turn-off, an equalizer that takes persistence 2 only, written once a band is let go, and its lights:
    // every zone, a brightness dragged (persistence 0, then 1 once let go), the startup effect and a preset.
    static string G733()
    {
        var found = new FoundDevice
        {
            Key = "trace|g733", Name = "G733 Gaming Headset", Kind = "headset",
            Link = "LIGHTSPEED", Index = 0xFF, Path = @"\\?\hid#vid_046d&pid_0ab5&mi_03&col01",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8070, 0x8010, 0x8310, 0x8300, 0x1F20 }
        };
        var headset = new FakeHeadset { StoredOnly = true, Lights = true };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Pick("Turn off after", "60 min");
            script.Drag("4 kHz", 12, 14, 16);
            script.Do("check the headset's bands", () => CheckWritten(headset, 2, 0, 0, 0, 0, 0, 1, 3, 4, 6, 6));
            script.Press("Flat");
            script.Do("check the bands are flat", () => CheckWritten(headset, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Pick("Effect", "Breathe");
            script.Press("Color 3080FF");
            script.Drag("Brightness", 80, 60, 40);
            script.Do("check the light is kept", () =>
            {
                if (headset.Slots[0] != 2 || headset.Slots[1] != 2 || headset.LightPersistence != 1 || headset.Parameters[1][6] != 40)
                    throw new InvalidOperationException("the headset runs slots " + headset.Slots[0] + " and " + headset.Slots[1]
                        + ", brightness " + headset.Parameters[0][6] + ", persistence " + headset.LightPersistence);
            });
            script.Press("Startup effect");
            script.Do("check the startup effect is off", () => { if (headset.Startup) throw new InvalidOperationException("still on"); });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Blue");
            script.Press("Save");
            script.Pick("Effect", "Off");
            script.Press("Revert changes");
            script.Do("check the preset lit the strips again", () =>
            {
                if (headset.Slots[1] != 2 || headset.Parameters[1][0] != 0x30 || headset.Parameters[1][1] != 0x80)
                    throw new InvalidOperationException("the strips run slot " + headset.Slots[1]);
            });
            // Top is zone 1 (location FF 01), Bottom zone 0 (its red at 40%); read again apart, the rows go to Top.
            script.Pick("Light", "Bottom");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Pick("Light", "Top");
            script.Drag("Brightness", 60, 80);
            script.Do("check the lights are apart", () =>
            {
                if (headset.Slots[0] != 1 || headset.Parameters[0][0] != 0x66 || headset.Slots[1] != 2 || headset.Parameters[1][0] != 0x30)
                    throw new InvalidOperationException("the zones run slots " + headset.Slots[0] + " and " + headset.Slots[1]);
            });
            script.Pick("Light", "Both");
            script.Do("the screen is read again", () => ((DevicePage)script.Page).Load());
            // The preset's lights are the same again, so the rows are back on Both.
            script.Press("Revert changes");
            script.Pick("Effect", "Cycle");
            return script.Text;
        }
    }

    // A G935 with a preset from before its auto-off was offered (-1): it matches and leaves the time read; then one that doesn't answer
    // the auto-off read, whose other rows still show.
    static string G935()
    {
        var found = new FoundDevice
        {
            Key = "trace|g935", Name = "G935 Gaming Headset", Kind = "headset",
            Link = "LIGHTSPEED", Index = 0xFF, Path = @"\\?\hid#vid_046d&pid_0a87&mi_03&col01",
            Features = new[] { 0x0001, 0x0003, 0x0005, 0x8300, 0x1F20 }
        };
        var text = "";
        using (var script = Begin(() =>
        {
            Settings.Set("profile." + found.SettingsKey + ".Old", "50,-1,0 0 0 0 0 1 3 5 6 6");
            Settings.Set("preset." + found.SettingsKey, "Old");
            return DeviceTable.For(found).Make(found, new FakeHeadset());
        }))
        {
            script.Pick("Turn off after", "60 min");
            text = script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeHeadset { SilentAutoOff = true })))
        {
            script.Slide("Sidetone", 40);
            return text + script.Text;
        }
    }

    // The A50 X (#40) through its base station's Centurion frames: the volume and sidetone dragged, the noise gate, the light, tones
    // and turn-off time, the equalizers (a preset, a band dragged and sent once let go), a preset saved and loaded again after changes,
    // then the base station's events: the wheel and the mix buttons shown, the sidetone sent again when the headset leaves the dock, a
    // battery event.
    static string A50X()
    {
        var found = new FoundDevice
        {
            Key = "trace|a50x", Name = "A50 X", Kind = "headset", Link = "USB", Index = 0xFF, Models = "USB 0B0B",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b0b&mi_08"
        };
        var headset = new FakeA50X();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Drag("Volume", 12, 10, 8);
            script.Drag("Game and voice", 8, 10);
            script.Drag("Sidetone", 4, 5);
            script.Pick("Headset tones", "Minimal");
            script.Pick("Noise gate", "Tournament");
            script.Drag("Light", 60, 30, 0);
            script.Pick("Turn off after", "Never");
            script.Pick("Headphones preset", "Media");
            script.Drag("Headphones 1 kHz", 14, 18, 20);
            script.Pick("Microphone preset", "Broadcast");
            script.Slide("Headphones 20 kHz", 10);
            script.Do("check the equalizers", () =>
            {
                // Media's 1 kHz is +1 dB; dragged to +4.
                if (headset.Bands[1][5] != 200 || headset.Bands[1][0] != 200 || headset.Bands[0][0] != 200 || headset.Qs[0][0] != 0x16)
                    throw new InvalidOperationException("headphones " + string.Join(" ", headset.Bands[1]) + ", microphone "
                        + string.Join(" ", headset.Bands[0]));
            });
            script.Do("check the base station's settings", () =>
            {
                if (headset.Volume != 8 || headset.Mix != 10 || headset.Sidetone != 5 || headset.Tones != 2 || headset.NoiseGate != 4
                    || headset.Light != 0 || headset.SleepMinutes != 0)
                    throw new InvalidOperationException(string.Format("volume {0}, mix {1}, sidetone {2}, tones {3}, gate {4}, light {5}, sleep {6}",
                        headset.Volume, headset.Mix, headset.Sidetone, headset.Tones, headset.NoiseGate, headset.Light, headset.SleepMinutes));
            });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Quiet");
            script.Press("Save");
            script.Pick("Noise gate", "Off");
            script.Drag("Sidetone", 2, 1);
            script.Press("Revert changes");
            script.Do("check the preset was sent again", () =>
            {
                if (headset.NoiseGate != 4 || headset.Sidetone != 5 || headset.Volume != 8)
                    throw new InvalidOperationException("gate " + headset.NoiseGate + ", sidetone " + headset.Sidetone + ", volume " + headset.Volume);
            });
            var page = (A50XPage)script.Page;
            script.Do("the wheel turns the volume to 18", () => { headset.Volume = 18; page.Heard(FakeA50X.Event(0x0200, 0x1A, 0x00, 18)); });
            script.Do("the mix buttons move to voice", () => { headset.Mix = 2; page.Heard(FakeA50X.Event(0x0609, 2)); });
            script.Do("the headset comes off the dock", () => page.Heard(FakeA50X.Event(0x020E, 0x00)));
            script.Do("a battery event", () =>
            {
                if (page.Heard(FakeA50X.Event(0x0104, 80, 80)) != 80) throw new InvalidOperationException("the battery event wasn't read");
            });
            return script.Text;
        }
    }

    // Sidetone Boost: on, then off, which puts back what it replaced; turned off by the sidetone, by a microphone band, and not by a
    // headphones one; kept by a screen opened again, whose off still puts back what was there; then set by hand, with nothing to put back.
    // An off the headset refuses, in part or whole, keeps what to put back; a boost G HUB ended forgets it.
    static string A50XBoost()
    {
        var found = new FoundDevice
        {
            Key = "trace|a50xboost", Name = "A50 X", Kind = "headset", Link = "USB", Index = 0xFF, Models = "USB 0B0B",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b0b&mi_08"
        };
        var headset = new FakeA50X();
        string first;
        Action<Script, string, int, int> check = (script, what, sidetone, gain) => script.Do("check " + what, () =>
        {
            if (headset.Sidetone != sidetone || headset.Bands[0][9] != gain)
                throw new InvalidOperationException("sidetone " + headset.Sidetone + ", microphone " + string.Join(" ", headset.Bands[0]));
        });
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Pick("Microphone preset", "Broadcast");
            int broadcast = headset.Bands[0][9];
            script.Press("Sidetone Boost");
            check(script, "the boost", 6, 240);
            script.Press("Sidetone Boost");
            check(script, "what it replaced is back", 3, broadcast);
            script.Press("Sidetone Boost");
            script.Do("off, the equalizer refused", () => { headset.RefusedFeatures.Add(0x020D); script.Press("Sidetone Boost"); });
            check(script, "only the sidetone is back", 3, 240);
            script.Do("on again", () => { headset.RefusedFeatures.Clear(); script.Press("Sidetone Boost"); });
            script.Do("off, refused", () => { headset.RefusedFeatures.UnionWith(new[] { 0x0604, 0x020D }); script.Press("Sidetone Boost"); });
            check(script, "still the boost", 6, 240);
            script.Do("off, taken", () => { headset.RefusedFeatures.Clear(); script.Press("Sidetone Boost"); });
            check(script, "what it replaced is back after the refusals", 3, broadcast);
            script.Press("Sidetone Boost");
            script.Slide("Headphones 1 kHz", 14);
            script.Slide("Sidetone", 5);
            script.Press("Sidetone Boost");
            script.Press("Sidetone Boost");
            check(script, "what the first boost replaced is back", 3, broadcast);
            script.Press("Sidetone Boost");
            script.Drag("Microphone 80 Hz", 20, 18);
            script.Pick("Microphone preset", "Flat");
            script.Press("Sidetone Boost");
            first = script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Press("Sidetone Boost");
            check(script, "what it replaced is back after a restart", 6, 120);
            Action<int> loadGain = gain =>
            {
                headset.Bands[0] = Enumerable.Repeat(gain, 10).ToArray();
                ((DevicePage)script.Page).Load();
            };
            script.Pick("Microphone preset", "Broadcast");
            script.Press("Sidetone Boost");
            script.Do("G HUB sets it flat", () => loadGain(120));
            script.Do("G HUB sets the loudest", () => loadGain(240));
            script.Press("Sidetone Boost");
            check(script, "it's flat", 6, 120);
            return first + "opened again\n" + script.Text;
        }
    }

    // The A30, never heard before: nothing can be changed until it connects and says what it holds. Then each setting, a preset, the
    // wheel turned, its own equalizer, and the screen opened again on what was heard last.
    static string A30()
    {
        var found = new FoundDevice
        {
            Key = "trace|a30", Name = "ASTRO A30", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 004F",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_9886&pid_004f&mi_00&col04"
        };
        Func<string, byte[]> message = text => FakeHidpp.Hex(text.Replace(" ", ""));
        string first;
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
        {
            var page = (A30Page)script.Page;
            script.Do("the sidetone alone is heard", () => page.Heard(message(FakeA30.Connecting[1])));
            script.Do("the headset connects", () => { foreach (var text in FakeA30.Connecting) page.Heard(message(text)); });
            script.Drag("Volume", 20, 12);
            script.Drag("Game and voice", 15);
            script.Drag("Boom sidetone", 60, 100);
            script.Slide("Internal sidetone", 0);
            script.Pick("Boom noise gate", "Tournament");
            script.Pick("Internal noise gate", "Night");
            script.Drag("125 Hz", 14, 20);
            script.Pick("Equalizer preset", "Footstep");
            script.Pick("Equalizer preset", "Custom");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Loud");
            script.Press("Save");
            script.Slide("Boom sidetone", 30);
            script.Press("Revert changes");
            script.Do("the wheel turns the volume to 25", () => page.Heard(message("07001900")));
            script.Do("the headset confirms the sidetone and the noise gate", () => { page.Heard(message("080002000001 64")); page.Heard(message("090002000101 03")); });
            script.Do("the phone app sets another equalizer", () => page.Heard(message("0E00820000000000")));
            // Between the read and its result shown: the read's older volume doesn't come back.
            script.Do("the wheel turns the volume to 9 while the screen is read again", () =>
            {
                page.Load();
                page.Queue.Wait();
                page.Heard(message("07000900"));
            });
            script.Do("the headset turns off", () => page.Heard(message("07001F01")));
            first = script.Text;
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
            first += "opened again\n" + script.Text;
        // Under another name, so with nothing remembered.
        found.Name = "ASTRO A30 second";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
        {
            var page = (A30Page)script.Page;
            script.Do("the headset turns off while the screen is read again, its volume never heard", () =>
            {
                page.Load();
                page.Queue.Wait();
                page.Heard(message("07001F01"));
            });
            script.Do("it connects with its sidetone alone", () => page.Heard(message(FakeA30.Connecting[1])));
            script.Slide("Volume", 12);
            script.Slide("Boom sidetone", 60);
            script.Press("Revert");
            script.Do("the wheel turns the volume to 13", () => page.Heard(message("07000D00")));
            script.Do("the noise gate and the mix are heard, not the equalizer", () => { page.Heard(message("09000200020100")); page.Heard(message("0A0007")); });
            script.Slide("Game and voice", 10);
            script.Pick("Equalizer preset", "Custom");
            script.Slide("63 Hz", 15);
            script.Press("Revert");
            first += "another, its volume and equalizer not known\n" + script.Text;
        }
        // A preset saved before the equalizer was known: Revert leaves the equalizer, and an event after it doesn't mark the preset changed.
        found.Name = "ASTRO A30 third";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
        {
            var page = (A30Page)script.Page;
            script.Do("all but the equalizer is heard", () => { for (int i = 0; i < 4; i++) page.Heard(message(FakeA30.Connecting[i])); });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Quiet");
            script.Press("Save");
            script.Pick("Equalizer preset", "Footstep");
            script.Press("Revert changes");
            script.Do("the wheel turns the volume to 14", () => page.Heard(message("07000E00")));
            first += "a preset without an equalizer\n" + script.Text;
        }
        // One that answers: Turn off after shows once it said where it is and what it is.
        found.Name = "ASTRO A30 fourth";
        var headset = new FakeA30();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            var page = (A30Page)script.Page;
            script.Do("the headset connects", () => { foreach (var text in FakeA30.Connecting) page.Heard(message(text)); });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Untimed");
            script.Press("Save");
            script.Do("another feature is at the timer's index", () => page.Heard(message("000E0C")));
            script.Do("it says where the timer is", () => page.Heard(message("000C0C")));
            // As in a30-004f-20261230-1546.txt.
            script.Do("it answers the reads", () =>
            {
                foreach (var text in new[] { "020E403C00", "070E1F00", "080E0200280128", "090E0200000100", "0A0E0A", "000A0E" }) page.Heard(message(text));
            });
            script.Do("and the equalizer's", () => page.Heard(message("0E0E800000000000")));
            script.Pick("Equalizer preset", "Custom");
            script.Do("it took it", () => page.Heard(message("0E1E")));
            script.Do("and says it", () => page.Heard(message("0E0E040000000000")));
            script.Do("it says the timer", () => page.Heard(message("0C0E1E1E")));
            script.Pick("Turn off after", "60 min");
            script.Do("it took it", () => page.Heard(message("0C1E3C3C")));
            script.Do("the phone app sets 15 minutes", () => page.Heard(message("0C000F0F")));
            script.Pick("Turn off after", "60 min");
            script.Do("the headset turns off", () => page.Heard(message("07001F01")));
            script.Do("the wheel, the headset on again", () => page.Heard(message("07001000")));
            script.Do("it says where the timer is, and what it is", () => { page.Heard(message("000C0C")); page.Heard(message("0C0E3C3C")); });
            script.Pick("Turn off after", "Never");
            script.Do("it refuses it", () => page.Heard(message("FF0C1E05")));
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("An hour");
            script.Press("Save");
            script.Pick("Turn off after", "15 min");
            script.Pick("G-Lite preset", "Untimed");
            // With its unsaved 15 minutes, which Revert takes back.
            script.Pick("G-Lite preset", "An hour");
            script.Press("Revert changes");
            first += "one that answers\n" + script.Text;
        }
        // Remembered, but not said again yet: not written, by hand or by the preset. Then a firmware update moved it.
        headset = new FakeA30();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            var page = (A30Page)script.Page;
            script.Pick("G-Lite preset", "Untimed");
            script.Pick("G-Lite preset", "An hour");
            script.Do("it says where the timer is, and that it's 30 minutes", () => { page.Heard(message("000C0C")); page.Heard(message("0C0E1E1E")); });
            script.Pick("Turn off after", "15 min");
            script.Do("the timer is elsewhere", () => page.Heard(message("000C0D")));
            script.Do("the write is refused late", () => page.Heard(message("FF0C1E05")));
            script.Do("an answer of the feature now there", () => page.Heard(message("0C0E0505")));
            // Lookups aren't in a trace: one when the screen opened.
            first += "that one opened again\n" + script.Text + "asked where the timer is: " + headset.Asked.Count(frame => frame[16] == 0 && frame[17] == A30Dongle.SleepLookupId) + " times\n";
        }
        // A preset saved before the equalizer was known still matches once it is, and isn't sent at the next start.
        found.Name = "ASTRO A30 fifth";
        headset = new FakeA30();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            var page = (A30Page)script.Page;
            script.Do("the microphone mute is heard, not a setting", () => page.Heard(message("050000")));
            script.Do("all but the equalizer is heard", () => { for (int i = 0; i < 4; i++) page.Heard(message(FakeA30.Connecting[i])); });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Quiet");
            script.Press("Save");
            script.Do("the equalizer is said", () => { page.Heard(message("000A0E")); page.Heard(message("0E0E800000000000")); });
            script.Drag("Game and voice", 15);
            script.Do("a mix read before that comes after it", () => page.Heard(message("0A0E0A")));
            script.Do("it took the mix, and says it", () => { page.Heard(message("0A1E")); page.Heard(message("0A0E0F")); });
            script.Do("two wheel steps while the screen is read again", () =>
            {
                page.Load();
                page.Heard(message("07001100"));
                page.Heard(message("07001200"));
            });
            first += "a preset without an equalizer, answered\n" + script.Text + "asked where the timer is: "
                + headset.Asked.Count(frame => frame[16] == 0 && frame[17] == A30Dongle.SleepLookupId) + " times\n";
        }
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
        {
            var page = (A30Page)script.Page;
            script.Do("the equalizer is elsewhere", () => { page.Heard(message("000C0C")); page.Heard(message("000A0F")); });
            script.Do("the known list again", () => { page.Heard(message("000C0C")); page.Heard(message("000A0E")); page.Heard(message("0E0E800000000000")); });
            first += "that one opened again\n" + script.Text;
        }
        // Without a preset: a change made before the answers, then Revert, brings back nothing older than them.
        found.Name = "ASTRO A30 sixth";
        using (var script = Begin(() => DeviceTable.For(found).Make(found, new FakeA30())))
        {
            var page = (A30Page)script.Page;
            script.Do("the headset connects", () => { foreach (var text in FakeA30.Connecting) page.Heard(message(text)); });
            script.Slide("Volume", 20);
            script.Do("it says another sidetone", () => page.Heard(message("080E0200320132")));
            script.Press("Revert");
            return first + "a change before the answers\n" + script.Text;
        }
    }

    // The PRO X 2 LIGHTSPEED through its dongle's bridge (docs/research/prox2.md): sidetone dragged and set, Turn off after, an equalizer
    // preset and a band dragged and sent once let go (into slot 0, then 80), a preset saved and loaded again after changes, then the
    // headset turned off and the screen read again.
    static string ProX2()
    {
        var found = new FoundDevice
        {
            Key = "trace|prox2", Name = "PRO X 2 LIGHTSPEED", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 0AF7",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0af7&mi_03&col03"
        };
        var headset = new FakeProX2();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Drag("Sidetone", 55, 40);
            script.Slide("Sidetone", 30);
            script.Pick("Turn off after", "30 min");
            script.Pick("Equalizer preset", "Shooter");
            script.Drag("750 Hz", 16, 18, 20);
            script.Do("check the headset's settings", () =>
            {
                // Shooter's 750 Hz is +4 dB; dragged to +8.
                if (headset.Sidetone != 30 || headset.SleepMinutes != 30 || !headset.Gains.SequenceEqual(new[] { -1, -1, 8, 3, 2 })
                    || !headset.SavedGains.SequenceEqual(headset.Gains))
                    throw new InvalidOperationException(string.Format("sidetone {0}, sleep {1}, gains {2}, saved {3}", headset.Sidetone,
                        headset.SleepMinutes, string.Join(" ", headset.Gains), string.Join(" ", headset.SavedGains)));
            });
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Quiet");
            script.Press("Save");
            script.Pick("Equalizer preset", "Flat");
            script.Drag("Sidetone", 30, 10);
            script.Press("Revert changes");
            script.Do("check the preset was sent again", () =>
            {
                if (headset.Sidetone != 30 || headset.Gains[2] != 8)
                    throw new InvalidOperationException("sidetone " + headset.Sidetone + ", gains " + string.Join(" ", headset.Gains));
            });
            script.Do("the headset turns off and the screen is read again", () => { headset.Off = true; ((DevicePage)script.Page).Load(); });
            script.Do("the headset turns on", () => { headset.Off = false; found.Battery = 97; ((DevicePage)script.Page).SetFound(found); });
            return script.Text;
        }
    }

    // The G522 on the same screen (docs/research/g522.md): ten sidetone levels, the sleep timer written with its light timers, an
    // equalizer preset, which moves the frequencies, and a band of it dragged, each light effect with its rows, a preset saved and loaded
    // again, a light the headset can't be set to, a read while a slider is held, a setting refused among others, then the headset turned off.
    static string G522()
    {
        var found = new FoundDevice
        {
            Key = "trace|g522", Name = "G522 LIGHTSPEED", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 0B18",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b18&mi_03&col03"
        };
        var headset = new FakeG522();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            script.Drag("Sidetone", 6, 9);
            script.Pick("Turn off after", "15 min");
            script.Pick("Equalizer preset", "Gaming FPS");
            script.Drag("1.25 kHz", 18, 16, 14);
            script.Press("Second color 30D050");
            script.Pick("Effect", "Breathe");
            script.Drag("Brightness", 80, 40);
            script.Slide("Speed", 70);
            script.Pick("Effect", "Cycle");
            script.Pick("Effect", "Wave");
            script.Pick("Direction", "Reverse vertical");
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Loud");
            script.Press("Save");
            script.Pick("Effect", "Static");
            script.Press("Color FF2020");
            script.Pick("Effect", "Off");
            script.Pick("Equalizer preset", "Flat");
            script.Slide("Sidetone", 0);
            script.Pick("Turn off after", "Never");
            script.Press("Revert changes");
            script.Do("check the headset's settings", () =>
            {
                if (headset.Sidetone != 9 || !headset.SleepTimers.SequenceEqual(new byte[] { 15, 0x01, 0x10 }))
                    throw new InvalidOperationException("sidetone " + headset.Sidetone + ", timers " + string.Join(" ", headset.SleepTimers));
                // The 1250 Hz band dragged to +1 dB, its Q 2 kept, and the preset's Wave at 40%.
                if (!headset.BandBytes.Skip(25).Take(5).SequenceEqual(new byte[] { 0x04, 0xE2, 0x40, 0x00, 0x8C })
                    || headset.Light[2] != 2 || headset.Light[3] != 40 || headset.Light[7] != 3)
                    throw new InvalidOperationException("bands " + BitConverter.ToString(headset.BandBytes) + ", light "
                        + BitConverter.ToString(headset.Light));
            });
            script.Do("the headset runs a custom effect and is read again", () =>
            {
                headset.Light = new byte[] { 0, 0, 5, 0, 0, 0, 0, 0, 0, 0 };
                ((DevicePage)script.Page).Load();
            });
            script.Pick("Effect", "Static");
            script.Press("Revert changes");
            // A read that lands while a slider is held keeps the drag, sent once let go.
            script.DragWhile("Brightness", "the screen is read again", () => ((DevicePage)script.Page).Load(), 60, 20);
            script.Do("check the drag was sent", () =>
            {
                if (headset.Light[3] != 20) throw new InvalidOperationException("brightness " + headset.Light[3]);
            });
            // Without light timers the headset refuses Turn off after: the preset's other settings are still taken.
            script.Slide("Sidetone", 2);
            script.Pick("Turn off after", "30 min");
            script.Do("the light timers are turned off", () => headset.SleepTimers = new byte[] { 30, 0, 0 });
            script.Press("Revert changes");
            script.Do("check what was taken", () =>
            {
                if (headset.Sidetone != 9 || headset.SleepTimers[0] != 30 || headset.Light[3] != 40)
                    throw new InvalidOperationException(string.Format("sidetone {0}, sleep {1}, brightness {2}", headset.Sidetone,
                        headset.SleepTimers[0], headset.Light[3]));
            });
            script.Do("the headset turns off and the screen is read again", () => { headset.Off = true; ((DevicePage)script.Page).Load(); });
            return script.Text;
        }
    }

    // The G735 (docs/research/g735.md): the sidetone sent once let go, Turn off after with its light timers, colours for both zones, Off,
    // a preset saved and loaded again, the headset turned off and on, which sends the light again, its own lighting given back by hand
    // and at quit, a refused light, then the headset turned off.
    static string G735()
    {
        var found = new FoundDevice
        {
            Key = "trace|g735", Name = "G735 Gaming Headset", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 0AD8",
            PlainHid = true, HasVendorCollection = true, Battery = 41, Path = @"\\?\hid#vid_046d&pid_0ad8&mi_00&col04"
        };
        var headset = new FakeG735();
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            Action<string, bool> check = (what, right) =>
            {
                if (!right) throw new InvalidOperationException(what + ": sidetone " + headset.Sidetone + ", timers " + string.Join(" ", headset.SleepTimers)
                    + ", light " + (headset.Shown == null ? "its own" : string.Join(" ", headset.Shown.Select(color => color.ToString("X6")))));
            };
            Func<bool> ownLight = () => headset.Shown == null && !headset.HostMode && !headset.Controlled;
            Action<int> battery = level => { found.Battery = level; ((DevicePage)script.Page).SetFound(found); };
            script.Drag("Sidetone", 6, 9);
            script.Pick("Turn off after", "15 min");
            script.Pick("Effect", "Static");
            script.Press("Zone 1 color FF2020");
            script.Press("Zone 2 color 3080FF");
            script.Do("check the headset's settings", () => check("set", headset.Sidetone == 9
                && headset.SleepTimers.SequenceEqual(new byte[] { 15, 0x01, 0x10 }) && headset.Shown.SequenceEqual(new[] { 0xFF2020, 0x3080FF })));
            script.Menu("More preset actions", "Save as new preset…");
            script.Type("Red and blue");
            script.Press("Save");
            script.Pick("Effect", "Off");
            script.Do("check the lights are off", () => check("off", headset.Shown.All(color => color == 0)));
            script.Press("Revert changes");
            script.Do("the headset turns off", () => { headset.Off = true; battery(-1); });
            script.Do("the headset turns on", () => { headset.Off = false; battery(40); });
            script.Do("check the light was sent again", () => check("back", headset.Shown != null && headset.Shown[0] == 0xFF2020));
            script.Do("the screen is read again", () => ((DevicePage)script.Page).Load());
            script.Pick("Effect", "Headset's own");
            script.Do("check the light was given back", () => check("own", ownLight()));
            script.Pick("Effect", "Static");
            script.Do("G-Lite quits", () => ((DevicePage)script.Page).ToOnboard());
            script.Do("check the light was given back", () => check("quit", ownLight()));
            script.Do("the screen is read again", () => ((DevicePage)script.Page).Load());
            script.Do("the headset refuses the lights", () => headset.Refusing = 0x0635);
            script.Pick("Effect", "Static");
            script.Do("check the light was given back", () => check("refused", ownLight()));
            script.Do("the headset turns off and the screen is read again", () => { headset.Off = true; ((DevicePage)script.Page).Load(); });
            return script.Text;
        }
    }

    // The G735 off when G-Lite starts, then on, which reads it; a colour picked while it's off, its dongle refusing calls, which keeps the
    // light before and sends it again once it's on; then on again refusing the light, which shows its own.
    static string G735Off()
    {
        var found = new FoundDevice
        {
            Key = "trace|g735off", Name = "G735 Gaming Headset", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF, Models = "USB 0AD8",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0ad8&mi_00&col04"
        };
        var headset = new FakeG735 { Off = true };
        using (var script = Begin(() => DeviceTable.For(found).Make(found, headset)))
        {
            Action<bool> turn = on =>
            {
                headset.Off = !on;
                found.Battery = on ? 41 : -1;
                ((DevicePage)script.Page).SetFound(found);
            };
            script.Do("the headset turns on", () => turn(true));
            script.Pick("Effect", "Static");
            script.Press("Zone 1 color FF2020");
            script.Do("the headset turns off, its dongle refusing calls", () => { headset.RefusesWhenOff = true; turn(false); });
            script.Press("Zone 1 color 30D050");
            script.Do("the headset turns on", () => turn(true));
            script.Do("check the light before was sent again", () =>
            {
                if (headset.Shown == null || headset.Shown[0] != 0xFF2020) throw new InvalidOperationException("light " + (headset.Shown == null ? "its own" : headset.Shown[0].ToString("X6")));
            });
            script.Do("the headset turns off", () => turn(false));
            script.Do("the headset turns on and refuses the light", () => { headset.Refusing = 0x0635; turn(true); });
            script.Do("check the headset runs its own light", () => { if (headset.HostMode || headset.Controlled) throw new InvalidOperationException("still held"); });
            script.Do("the headset turns off and the screen is read again", () => { turn(false); ((DevicePage)script.Page).Load(); });
            script.Do("the headset turns on", () => turn(true));
            return script.Text;
        }
    }

    static IEnumerable<KeyValuePair<string, Func<string>>> All()
    {
        yield return new KeyValuePair<string, Func<string>>("g515", G515);
        yield return new KeyValuePair<string, Func<string>>("g515game", G515Game);
        yield return new KeyValuePair<string, Func<string>>("g515bindings", G515Bindings);
        yield return new KeyValuePair<string, Func<string>>("g515bindmacro", G515BindMacro);
        yield return new KeyValuePair<string, Func<string>>("unknownlight", UnknownLight);
        yield return new KeyValuePair<string, Func<string>>("g915", G915);
        yield return new KeyValuePair<string, Func<string>>("g815", G815);
        yield return new KeyValuePair<string, Func<string>>("g815macro", G815Macro);
        yield return new KeyValuePair<string, Func<string>>("g915macro", G915Macro);
        yield return new KeyValuePair<string, Func<string>>("g915game", G915Game);
        yield return new KeyValuePair<string, Func<string>>("g915keys", G915Keys);
        yield return new KeyValuePair<string, Func<string>>("proxtkl", ProXTkl);
        yield return new KeyValuePair<string, Func<string>>("g715", G715);
        yield return new KeyValuePair<string, Func<string>>("g915xgame", G915XGame);
        yield return new KeyValuePair<string, Func<string>>("g915xsave", G915XSave);
        yield return new KeyValuePair<string, Func<string>>("g512x", G512X);
        yield return new KeyValuePair<string, Func<string>>("g316x", G316X);
        yield return new KeyValuePair<string, Func<string>>("g560", G560);
        yield return new KeyValuePair<string, Func<string>>("powerplay", Powerplay);
        yield return new KeyValuePair<string, Func<string>>("g512", G512);
        yield return new KeyValuePair<string, Func<string>>("g213", G213);
        yield return new KeyValuePair<string, Func<string>>("g413", G413);
        yield return new KeyValuePair<string, Func<string>>("g510", G510);
        yield return new KeyValuePair<string, Func<string>>("g19", G19);
        yield return new KeyValuePair<string, Func<string>>("g710", G710);
        yield return new KeyValuePair<string, Func<string>>("g29", G29);
        yield return new KeyValuePair<string, Func<string>>("g29kept", G29Kept);
        yield return new KeyValuePair<string, Func<string>>("rs50", Rs50);
        yield return new KeyValuePair<string, Func<string>>("rs50kept", Rs50Kept);
        yield return new KeyValuePair<string, Func<string>>("rs50trouble", Rs50Trouble);
        yield return new KeyValuePair<string, Func<string>>("prox60", Generic);
        yield return new KeyValuePair<string, Func<string>>("rapid", RapidTkl);
        yield return new KeyValuePair<string, Func<string>>("rapidanalog", RapidAnalog);
        yield return new KeyValuePair<string, Func<string>>("g512xanalog", G512XAnalog);
        yield return new KeyValuePair<string, Func<string>>("edits", Edits);
        yield return new KeyValuePair<string, Func<string>>("lost", LostCalls);
        yield return new KeyValuePair<string, Func<string>>("litra", Litra);
        yield return new KeyValuePair<string, Func<string>>("superlight", Superlight);
        yield return new KeyValuePair<string, Func<string>>("g502xplus", G502XPlus);
        yield return new KeyValuePair<string, Func<string>>("eachled", EachLedStored);
        yield return new KeyValuePair<string, Func<string>>("g705", G705);
        yield return new KeyValuePair<string, Func<string>>("g604", G604);
        yield return new KeyValuePair<string, Func<string>>("superlight2", TraceWideDpiMouse);
        yield return new KeyValuePair<string, Func<string>>("g502xupdated", G502XUpdated);
        yield return new KeyValuePair<string, Func<string>>("g305x", G305X);
        yield return new KeyValuePair<string, Func<string>>("g903", G903Hero);
        yield return new KeyValuePair<string, Func<string>>("g903original", G903);
        yield return new KeyValuePair<string, Func<string>>("g703", G703);
        yield return new KeyValuePair<string, Func<string>>("dex", Dex);
        yield return new KeyValuePair<string, Func<string>>("stages", Stages);
        yield return new KeyValuePair<string, Func<string>>("superstrike", Superstrike);
        yield return new KeyValuePair<string, Func<string>>("g502core", ProteusCore);
        yield return new KeyValuePair<string, Func<string>>("gproslots", ProWirelessSlots);
        yield return new KeyValuePair<string, Func<string>>("gpromacro", ProWirelessMacro);
        yield return new KeyValuePair<string, Func<string>>("gprohost", ProWirelessHost);
        yield return new KeyValuePair<string, Func<string>>("g600", G600);
        yield return new KeyValuePair<string, Func<string>>("g602", G602);
        yield return new KeyValuePair<string, Func<string>>("g300", G300);
        yield return new KeyValuePair<string, Func<string>>("gpro", () => Mouse("G Pro Wireless Gaming Mouse", new FakeMouse(),
            new[] { 0x0001, 0x0003, 0x0005, 0x1001, 0x2201, 0x8060, 0x8070, 0x8100 }));
        yield return new KeyValuePair<string, Func<string>>("g305", () => Mouse("G305 Lightspeed Wireless Gaming Mouse", FakeMouse.G305(),
            new[] { 0x0001, 0x0003, 0x0005, 0x1000, 0x2201, 0x8060, 0x8070, 0x8100 }));
        yield return new KeyValuePair<string, Func<string>>("g305live", LiveLightMouse);
        yield return new KeyValuePair<string, Func<string>>("wheel", Wheel);
        yield return new KeyValuePair<string, Func<string>>("startup", Startup);
        yield return new KeyValuePair<string, Func<string>>("lightsync", Lightsync);
        yield return new KeyValuePair<string, Func<string>>("buttons", Buttons);
        yield return new KeyValuePair<string, Func<string>>("gshift", GShift);
        yield return new KeyValuePair<string, Func<string>>("g815gshift", G815GShift);
        yield return new KeyValuePair<string, Func<string>>("g9x", G9x);
        yield return new KeyValuePair<string, Func<string>>("g9", G9);
        yield return new KeyValuePair<string, Func<string>>("g700", G700);
        yield return new KeyValuePair<string, Func<string>>("headset", Headset);
        yield return new KeyValuePair<string, Func<string>>("g733", G733);
        yield return new KeyValuePair<string, Func<string>>("g935", G935);
        yield return new KeyValuePair<string, Func<string>>("a50x", A50X);
        yield return new KeyValuePair<string, Func<string>>("a50xboost", A50XBoost);
        yield return new KeyValuePair<string, Func<string>>("a30", A30);
        yield return new KeyValuePair<string, Func<string>>("prox2", ProX2);
        yield return new KeyValuePair<string, Func<string>>("g522", G522);
        yield return new KeyValuePair<string, Func<string>>("g735", G735);
        yield return new KeyValuePair<string, Func<string>>("g735off", G735Off);
        yield return new KeyValuePair<string, Func<string>>("yetiorb", YetiOrb);
        yield return new KeyValuePair<string, Func<string>>("yetigx", YetiGX);
        yield return new KeyValuePair<string, Func<string>>("mxmaster", MxMaster);
        yield return new KeyValuePair<string, Func<string>>("session", Session);
        yield return new KeyValuePair<string, Func<string>>("screenframes", ScreenFrames);
        yield return new KeyValuePair<string, Func<string>>("mxkeys", MxKeys);
        yield return new KeyValuePair<string, Func<string>>("craft", Craft);
        yield return new KeyValuePair<string, Func<string>>("mxmasteroriginal", MxMasterOriginal);
        yield return new KeyValuePair<string, Func<string>>("mxmini", MxMini);
        yield return new KeyValuePair<string, Func<string>>("mxmechanical", MxMechanical);
        yield return new KeyValuePair<string, Func<string>>("m650", M650);
        yield return new KeyValuePair<string, Func<string>>("k380s", K380s);
        yield return new KeyValuePair<string, Func<string>>("k380", K380);
        yield return new KeyValuePair<string, Func<string>>("keypad", Keypad);
    }

    static void DeleteTestFiles()
    {
        try { File.Delete(Settings.Location); } catch (Exception) { }
        try { File.Delete(MacroList.Location); } catch (Exception) { }
        try { File.Delete(Log.File); } catch (Exception) { }
        try { if (Directory.Exists(Backups.Root)) Directory.Delete(Backups.Root, true); } catch (Exception) { }
    }

    // only: the traces to run by name (app/tests/<name>.txt), null for all of them.
    public static List<string> Run(string folder, bool record, string[] only)
    {
        var traces = All().ToList();
        if (only != null)
        {
            var unknown = only.Where(name => traces.All(trace => trace.Key != name)).ToList();
            if (only.Length == 0 || unknown.Count > 0)
                return new List<string>
                {
                    "no trace named " + string.Join(", ", unknown) + ". The traces: " + string.Join(", ", traces.Select(trace => trace.Key))
                };
            traces = traces.Where(trace => only.Contains(trace.Key)).ToList();
        }
        Script.Timing = Environment.GetEnvironmentVariable("GLITE_TIMING") == "1";
        Script.ShotFolder = Environment.GetEnvironmentVariable("GLITE_SHOTS");
        if (Script.ShotFolder != null) Directory.CreateDirectory(Script.ShotFolder);
        var failures = new List<string>();
        Directory.CreateDirectory(folder);
        // Not this PC's Logi Options+: the trace that wants it stopped says so.
        OtherDevicePage.OptionsPlusStopped = () => false;
        LogitechSoftware.Running = () => hostRunning ? LogitechSoftware.ByIds(new[] { "ghub" }) : new List<LogitechSoftware>();
        LogitechSoftware.StopHosts = software => { hostRunning = false; return null; };
        foreach (var trace in traces)
        {
            Fresh();
            hostRunning = false;
            Script.ShotName = trace.Key;
            var began = DateTime.UtcNow;
            string text;
            try { text = trace.Value(); }
            catch (Exception ex)
            {
                failures.Add(trace.Key + ": " + ex.GetType().Name + ": " + ex.Message);
                if (last != null) File.WriteAllText(Path.Combine(folder, trace.Key + ".fail.txt"), last.Text);
                continue;
            }
            finally { DeleteTestFiles(); }
            if (Script.Timing) Console.WriteLine(trace.Key + " " + (int)(DateTime.UtcNow - began).TotalMilliseconds + " ms");
            var file = Path.Combine(folder, trace.Key + ".txt");
            var recorded = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n") : null;
            // Written with CRLF, and only when changed: git checks the traces out with CRLF, so one written again with LF showed as
            // changed.
            if (record) { if (recorded != text) File.WriteAllText(file, text.Replace("\n", "\r\n")); continue; }
            if (recorded == null) { failures.Add(trace.Key + ": nothing recorded yet, run build\\selftest.exe --record"); continue; }
            var want = recorded.Split('\n');
            var have = text.Split('\n');
            for (int i = 0; i < Math.Max(want.Length, have.Length); i++)
            {
                var was = i < want.Length ? want[i] : "(end)";
                var now = i < have.Length ? have[i] : "(end)";
                if (was == now) continue;
                failures.Add(trace.Key + " differs at line " + (i + 1) + "\n  was: " + was + "\n  now: " + now);
                break;
            }
        }
        return failures;
    }
}
