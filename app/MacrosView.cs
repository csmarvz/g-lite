using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A device's Onboard macros view (docs/macros-plan.md, step 3): its macros (MacroList) at the left, the one picked in the editor at the
// right. Every edit is stored in the list at once and reported through Edited, so the screen can point its buttons at the new steps;
// the device gets them at its next save. Reset brings back the macro as it was when picked.
class MacrosView : Control
{
    readonly MacroList list;
    readonly TextField search, nameField, delayField;
    readonly MacroListBox listBox;
    readonly Label freeLabel, emptyLabel, hint, sizeLabel, delayUnit, standardLabel, downUpLabel, nameLabel, typeLabel, stepsTitle;
    readonly SegmentedPicker kindPicker;
    readonly Toggle standardToggle, downUpToggle;
    readonly FlatButton newButton, recordButton, keyButton, delayButton, deleteButton, resetButton, bindButton;
    readonly StepList steps;
    readonly List<Control> editor = new List<Control>();
    readonly List<Control> covered = new List<Control>();
    List<MacroList.Entry> entries = new List<MacroList.Entry>();

    // The macro being edited: the press steps and, for a Sequence, those run when the button is let go. With standard delays on they
    // hold no delays: Body puts one between every two steps.
    int number;
    Macros.Kind kind;
    List<byte[]> press = new List<byte[]>(), release = new List<byte[]>();
    bool standard = true;
    int standardDelay = Macros.Delay;
    // The macro as picked, for Reset.
    string pickedName;
    byte[] pickedBody, body;
    bool showing;

    // The body before and after an edit (the same on a rename); the screen repoints its buttons.
    public event Action<byte[], byte[]> Edited;
    public event Action Closed;
    // Bind: the screen's Bindings view, where a button takes the macro with Macros….
    public event Action BindAsked;
    // Whether a button of the device uses a body, which the footer says.
    public Func<byte[], bool> Used = macroBody => false;
    // The longest body one sector holds, with its CRC.
    public int MaxLength = 253;

    static readonly string[] KindHints =
    {
        "Plays the steps once per press.",
        "Plays the first steps when the button goes down, the others when it comes up: a key held as long as the button is.",
        "Plays the steps over and over while the button is held, and stops when it's let go.",
    };

    public MacrosView(MacroList macroList)
    {
        list = macroList;
        Visible = false;
        // Down to the page's bottom: its footer (size, Delete, Reset, Bind) takes the place of the screen's.
        Size = new Size(Ui.PageSize.Width, Ui.PageSize.Height - 72);
        Ui.Style(this, () => BackColor = Theme.Background);
        var bottom = AnchorStyles.Bottom | AnchorStyles.Left;
        var tall = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        var across = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var right = AnchorStyles.Top | AnchorStyles.Right;

        Ui.Text(this, "ONBOARD MACROS", 20, 15, () => Theme.Dim, 8.25f, Ui.Semibold);
        newButton = Ui.Add(this, new FlatButton { Text = "New", AccessibleName = "New macro" }, 156, 8, 60, 30);
        newButton.Click += (s, e) => New();
        search = Ui.Add(this, new TextField { AccessibleName = "Search macros", Placeholder = "Search" }, 20, 46, 196, 32);
        search.Box.TextChanged += (s, e) => ShowList();
        search.Box.AccessibleName = "Search";
        listBox = Ui.Add(this, new MacroListBox { AccessibleName = "Macros" }, 20, 86, 196, 515);
        listBox.Anchor = tall;
        listBox.Picked += entry => Pick(entry);
        freeLabel = Ui.Text(this, "", 20, 621, () => Theme.Dim, 9f);
        freeLabel.Anchor = bottom;

        nameLabel = Ui.Text(this, "Name", 248, 20, () => Theme.Dim, 9.75f);
        nameField = Ui.Add(this, new TextField { AccessibleName = "Name" }, 296, 12, 340, 32);
        nameField.Anchor = right;
        nameField.Box.TextChanged += (s, e) => { if (showing) Store(); };
        typeLabel = Ui.Text(this, "Type", 248, 62, () => Theme.Dim, 9.75f);
        kindPicker = Ui.Add(this, new SegmentedPicker { Items = Macros.KindNames.Take(3).ToArray(), AccessibleName = "Type" }, 296, 54, 340, 32);
        kindPicker.Anchor = right;
        kindPicker.Picked += index => SetKind((Macros.Kind)index);

        // Labels at the left, the switches and the delay at the right, as in the rows of the device screens.
        standardLabel = Ui.Text(this, "Use standard delays", 248, 102, () => Theme.Text, 9.75f);
        standardToggle = Ui.Add(this, new Toggle { AccessibleName = "Use standard delays" }, 596, 104, 40, 22);
        standardToggle.Anchor = right;
        standardToggle.Follow(standardLabel);
        standardToggle.Changed += () => SetStandard(standardToggle.Checked);
        delayField = Ui.Add(this, new TextField { AccessibleName = "Standard delay in milliseconds" }, 500, 98, 56, 32);
        delayField.Anchor = right;
        delayField.Box.TextChanged += (s, e) => SetStandardDelay();
        delayUnit = Ui.Text(this, "ms", 562, 104, () => Theme.Dim, 9.75f);
        delayUnit.Anchor = right;
        downUpLabel = Ui.Text(this, "Show key down and up", 248, 140, () => Theme.Text, 9.75f);
        downUpToggle = Ui.Add(this, new Toggle { AccessibleName = "Show key down and up" }, 596, 140, 40, 22);
        downUpToggle.Anchor = right;
        downUpToggle.Follow(downUpLabel);
        downUpToggle.Changed += () => { steps.ShowDownUp = downUpToggle.Checked; ShowSteps(); };
        hint = Ui.Text(this, "", 248, 172, () => Theme.Dim, 9f);
        hint.AutoSize = false;
        hint.Size = new Size(388, 34);
        hint.Anchor = across;

        recordButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Danger, Text = "Record" }, 248, 216, 92, 32);
        recordButton.Click += (s, e) => { if (steps.Capturing == StepList.CaptureMode.Record) StopCapture(); else StartCapture(StepList.CaptureMode.Record); };
        keyButton = Ui.Add(this, new FlatButton { Text = "+ Key" }, 348, 216, 72, 32);
        keyButton.Click += (s, e) => StartCapture(StepList.CaptureMode.Key);
        delayButton = Ui.Add(this, new FlatButton { Text = "+ Delay" }, 428, 216, 80, 32);
        delayButton.Click += (s, e) => AddDelay();
        // The first part's title above the line, the steps below it, scrolled under it and the footer's.
        stepsTitle = Ui.Text(this, "", 248, 266, () => Theme.Dim, 8.25f, Ui.Semibold);
        steps = Ui.Add(this, new StepList { AccessibleName = "Steps" }, 248, 291, 388, 310);
        steps.Anchor = tall | AnchorStyles.Right;
        steps.Removed += Remove;
        steps.DelayChanged += (step, milliseconds) => { step[1] = (byte)(milliseconds >> 8); step[2] = (byte)milliseconds; Store(); ShowSteps(); };
        steps.Typed += Typed;
        steps.KeyChanged += ChangeKey;
        steps.CaptureEnded += () => ShowCapture();

        sizeLabel = Ui.Text(this, "", 248, 621, () => Theme.Dim, 9f);
        sizeLabel.Anchor = bottom;
        deleteButton = Ui.Add(this, new FlatButton { Text = "Delete" }, 408, 613, 72, 32);
        deleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        deleteButton.Click += (s, e) => Delete();
        resetButton = Ui.Add(this, new FlatButton { Text = "Reset" }, 488, 613, 72, 32);
        resetButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        resetButton.Click += (s, e) => Reset();
        bindButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Primary, Text = "Bind", AccessibleName = "Bind to a button" },
            568, 613, 68, 32);
        bindButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        bindButton.Click += (s, e) => { if (BindAsked != null) BindAsked(); };
        emptyLabel = Ui.Text(this, "Pick a macro, or New to make one.", 248, 20, () => Theme.Dim, 9.75f);

        editor.AddRange(new Control[] { nameLabel, nameField, typeLabel, kindPicker, standardToggle, standardLabel, delayField, delayUnit,
            downUpToggle, downUpLabel, hint, recordButton, keyButton, delayButton, stepsTitle, steps, sizeLabel, deleteButton, resetButton, bindButton });
    }

    // Lines under the header and above the footer, across, and between the list and the editor; in the editor, one above the steps.
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int divider = (listBox.Right + nameLabel.Left) / 2, footer = steps.Bottom;
        using (var pen = new Pen(Theme.Border))
        {
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            e.Graphics.DrawLine(pen, 0, footer, Width, footer);
            e.Graphics.DrawLine(pen, divider, 0, divider, footer);
            if (steps.Visible) e.Graphics.DrawLine(pen, divider, steps.Top - 1, Width, steps.Top - 1);
        }
    }

    // A click beside the steps ends a delay's edit.
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        steps.EndEdit();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == Keys.Escape && Visible && steps.Capturing == StepList.CaptureMode.None) { Close(); return true; }
        return base.ProcessCmdKey(ref message, keyData);
    }

    public string FreeText { set { freeLabel.Text = value; } }

    // Opens on the macro with this body, or the first.
    public void Open(byte[] showBody = null)
    {
        Visible = true;
        BringToFront();
        Cover(true);
        entries = list.Entries();
        var entry = showBody == null ? null : entries.FirstOrDefault(macro => macro.Body.SequenceEqual(showBody));
        if (entry == null && number > 0) entry = entries.FirstOrDefault(macro => macro.Number == number);
        Pick(entry ?? entries.FirstOrDefault());
        listBox.Focus();
    }

    public void Close()
    {
        if (!Visible) return;
        StopCapture();
        Cover(false);
        Visible = false;
        if (Closed != null) Closed();
    }

    // The controls the view covers leave the tab order while it's open, as under the report.
    void Cover(bool on)
    {
        foreach (var control in covered) control.TabStop = true;
        covered.Clear();
        if (!on || Parent == null) return;
        covered.AddRange(Parent.Controls.Cast<Control>().Where(control => control != this && control.TabStop
            && control.Bottom > Top && control.Top < Bottom));
        foreach (var control in covered) control.TabStop = false;
    }

    // A new macro, empty, stored at once so it's in the list.
    public byte[] New()
    {
        var empty = Macros.Body(new byte[0][]);
        int made = list.Store(0, "Macro " + (entries.Select(entry => entry.Number).DefaultIfEmpty(0).Max() + 1), empty);
        entries = list.Entries();
        Pick(entries.First(entry => entry.Number == made));
        nameField.Box.Focus();
        nameField.Box.SelectAll();
        return empty;
    }

    void ShowList()
    {
        string query = search.Box.Text.Trim();
        var shown = entries.Where(entry => query == "" || entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        listBox.Show(shown, number, query != "" && shown.Count == 0 ? "No macro by that name." : entries.Count == 0 ? "No macros yet." : "");
    }

    void Pick(MacroList.Entry entry)
    {
        StopCapture();
        showing = false;
        number = entry == null ? 0 : entry.Number;
        foreach (var control in editor) control.Visible = entry != null;
        emptyLabel.Visible = entry == null;
        if (entry != null)
        {
            pickedName = entry.Name;
            pickedBody = entry.Body;
            Load(entry.Name, entry.Body);
        }
        ShowList();
        showing = true;
    }

    // Splits a body into the editor's parts: a Sequence at its 01, a repeat's 02 and what can't run after it left out, and standard
    // delays found when every gap between two steps holds one delay of the same length (a repeat's last one too) and nothing else.
    void Load(string name, byte[] macroBody)
    {
        body = macroBody;
        var parsed = Macros.Parse(macroBody) ?? new List<byte[]>();
        kind = Macros.KindOf(parsed);
        int waitAt = parsed.FindIndex(step => step[0] == 0x01);
        int repeatAt = parsed.FindIndex(step => step[0] == 0x02 || step[0] == 0x03);
        press = parsed.Take(waitAt >= 0 ? waitAt : repeatAt >= 0 ? repeatAt : parsed.Count).ToList();
        release = waitAt >= 0 ? parsed.Skip(waitAt + 1).TakeWhile(step => step[0] != 0x02 && step[0] != 0x03).ToList() : new List<byte[]>();
        if (kind == Macros.Kind.Forever) kind = Macros.Kind.RepeatWhileHeld;
        int delay;
        standard = Standard(press, kind == Macros.Kind.RepeatWhileHeld, out delay);
        int releaseDelay;
        if (standard && release.Count > 0 && (!Standard(release, false, out releaseDelay) || (releaseDelay > 0 && delay > 0 && releaseDelay != delay)))
            standard = false;
        else if (standard && delay == 0 && release.Count > 0) Standard(release, false, out delay);
        if (standard)
        {
            standardDelay = delay > 0 ? delay : Macros.Delay;
            press = press.Where(step => step[0] != 0x40).ToList();
            release = release.Where(step => step[0] != 0x40).ToList();
        }
        showing = false;
        nameField.Box.Text = name;
        kindPicker.Index = (int)kind;
        standardToggle.Checked = standard;
        delayField.Box.Text = standardDelay.ToString();
        showing = true;
        ShowSteps();
    }

    static bool Standard(List<byte[]> section, bool trailing, out int delay)
    {
        delay = 0;
        for (int i = 0; i < section.Count; i++)
        {
            bool isDelay = section[i][0] == 0x40;
            bool between = i > 0 && i < section.Count - 1 || (trailing && i == section.Count - 1 && i > 0);
            bool wanted = i % 2 == 1 && between;
            if (isDelay != wanted) return false;
            if (!isDelay) continue;
            int milliseconds = section[i][1] << 8 | section[i][2];
            if (delay != 0 && milliseconds != delay) return false;
            delay = milliseconds;
        }
        return true;
    }

    static byte[] DelayStep(int milliseconds) { return new byte[] { 0x40, (byte)(milliseconds >> 8), (byte)milliseconds }; }

    List<byte[]> WithDelays(List<byte[]> section, bool trailing)
    {
        var spaced = new List<byte[]>();
        for (int i = 0; i < section.Count; i++)
        {
            if (i > 0) spaced.Add(DelayStep(standardDelay));
            spaced.Add(section[i]);
        }
        if (trailing && section.Count > 0) spaced.Add(DelayStep(standardDelay));
        return spaced;
    }

    byte[] Body()
    {
        bool repeats = kind == Macros.Kind.RepeatWhileHeld;
        var pressed = standard ? WithDelays(press, repeats) : press;
        var released = standard ? WithDelays(release, false) : release;
        return Macros.Build(kind, pressed, released);
    }

    void Store()
    {
        if (number <= 0) return;
        var before = body;
        body = Body();
        list.Store(number, nameField.Box.Text, body);
        entries = list.Entries();
        ShowList();
        ShowSize();
        if (Edited != null) Edited(before, body);
    }

    void SetKind(Macros.Kind picked)
    {
        if (picked == kind) return;
        // A Sequence's key releases go to its second part, and come back when it's no longer one.
        if (picked == Macros.Kind.Sequence && release.Count == 0)
        {
            release = press.Where(step => step[0] == 0x44 || step[0] == 0x42 || step[0] == 0x46).ToList();
            press = press.Where(step => !release.Contains(step)).ToList();
            if (!standard) press = Untrailed(press);
        }
        else if (kind == Macros.Kind.Sequence)
        {
            press.AddRange(release);
            release.Clear();
        }
        kind = picked;
        Store();
        ShowSteps();
    }

    // Delays left at a part's start or end, or two in a row, after steps moved out of it.
    static List<byte[]> Untrailed(List<byte[]> section)
    {
        var kept = new List<byte[]>();
        foreach (var step in section)
        {
            if (step[0] == 0x40 && (kept.Count == 0 || kept[kept.Count - 1][0] == 0x40)) continue;
            kept.Add(step);
        }
        while (kept.Count > 0 && kept[kept.Count - 1][0] == 0x40) kept.RemoveAt(kept.Count - 1);
        return kept;
    }

    void SetStandard(bool on)
    {
        if (on == standard) return;
        bool repeats = kind == Macros.Kind.RepeatWhileHeld;
        if (on)
        {
            press = press.Where(step => step[0] != 0x40).ToList();
            release = release.Where(step => step[0] != 0x40).ToList();
        }
        else
        {
            press = WithDelays(press, repeats);
            release = WithDelays(release, false);
        }
        standard = on;
        Store();
        ShowSteps();
    }

    void SetStandardDelay()
    {
        int milliseconds;
        if (!showing || !int.TryParse(delayField.Box.Text, out milliseconds) || milliseconds < 0 || milliseconds > 0xFFFF) return;
        standardDelay = milliseconds;
        if (standard) { Store(); ShowSteps(); }
    }

    void StartCapture(StepList.CaptureMode capture)
    {
        steps.Capturing = capture;
        steps.Focus();
        ShowCapture();
    }

    void StopCapture()
    {
        steps.Capturing = StepList.CaptureMode.None;
        ShowCapture();
    }

    void ShowCapture()
    {
        var capture = steps.Capturing;
        recordButton.Text = capture == StepList.CaptureMode.Record ? "Stop" : "Record";
        recordButton.Invalidate();
        ShowHint();
    }

    void ShowHint()
    {
        hint.Text = steps.Capturing == StepList.CaptureMode.Record ? "Recording the keys pressed here. Stop or Esc to end."
            : steps.Capturing == StepList.CaptureMode.Key ? "Press a key, with Ctrl, Shift or Alt if wanted, or Esc to cancel."
            : steps.Capturing == StepList.CaptureMode.Replace ? "Press the new key, with Ctrl, Shift or Alt if wanted, or Esc to cancel."
            : KindHints[(int)kind];
    }

    // A key from StepList: down true or false while recording, null for + Key's tap. Recorded delays are the time since the last key,
    // the standard one before the first (-1).
    void Typed(int modifiers, int usage, bool? down, int milliseconds)
    {
        var target = down == false && kind == Macros.Kind.Sequence ? release : press;
        if (down == null)
        {
            if (!standard && press.Count > 0) press.Add(DelayStep(standardDelay));
            press.Add(new byte[] { 0x43, (byte)modifiers, (byte)usage });
            var up = new byte[] { 0x44, (byte)modifiers, (byte)usage };
            if (kind == Macros.Kind.Sequence) release.Add(up);
            else
            {
                if (!standard) press.Add(DelayStep(standardDelay));
                press.Add(up);
            }
        }
        else
        {
            if (!standard && target.Count > 0)
                target.Add(DelayStep(milliseconds < 0 ? standardDelay : Math.Min(milliseconds, 0xFFFF)));
            target.Add(new byte[] { (byte)(down == true ? 0x43 : 0x44), (byte)modifiers, (byte)usage });
        }
        Store();
        ShowSteps();
        if (body.Length > MaxLength) StopCapture();
    }

    // A key's row edited: its steps take the new key, and a lone down or up its other half too (a Sequence keeps them apart).
    void ChangeKey(List<byte[]> keySteps, int modifiers, int usage)
    {
        var changed = keySteps.Where(step => step[0] == 0x43 || step[0] == 0x44).ToList();
        if (changed.Count == 1)
        {
            var step = changed[0];
            var all = press.Concat(release).ToList();
            int at = all.IndexOf(step);
            var other = step[0] == 0x43
                ? all.Skip(at + 1).FirstOrDefault(later => later[0] == 0x44 && later[1] == step[1] && later[2] == step[2])
                : all.Take(at).LastOrDefault(earlier => earlier[0] == 0x43 && earlier[1] == step[1] && earlier[2] == step[2]);
            if (other != null) changed.Add(other);
        }
        foreach (var step in changed) { step[1] = (byte)modifiers; step[2] = (byte)usage; }
        Store();
        ShowSteps();
    }

    void AddDelay()
    {
        if (standard) SetStandard(false);
        standardToggle.Checked = false;
        press.Add(DelayStep(standardDelay));
        Store();
        ShowSteps();
    }

    void Remove(List<byte[]> removed)
    {
        press = press.Where(step => !removed.Contains(step)).ToList();
        release = release.Where(step => !removed.Contains(step)).ToList();
        Store();
        ShowSteps();
    }

    void Delete()
    {
        // A macro a button uses can go too: the mouse keeps it, and the list gets it back, named by its keys, when it's read again.
        if (number <= 0) return;
        list.Delete(number);
        entries = list.Entries();
        number = 0;
        Pick(entries.FirstOrDefault());
    }

    void Reset()
    {
        if (number <= 0) return;
        var before = body;
        list.Store(number, pickedName, pickedBody);
        entries = list.Entries();
        showing = false;
        Load(pickedName, pickedBody);
        showing = true;
        ShowList();
        if (Edited != null) Edited(before, pickedBody);
    }

    void ShowSteps()
    {
        delayField.Enabled = standard;
        delayButton.Enabled = true;
        stepsTitle.Text = kind == Macros.Kind.Sequence ? "WHEN PRESSED" : kind == Macros.Kind.RepeatWhileHeld ? "REPEAT WHILE HELD" : "STEPS";
        steps.Show(press, kind == Macros.Kind.Sequence ? release : null);
        ShowHint();
        ShowSize();
    }

    void ShowSize()
    {
        if (body == null) return;
        bool used = Used(body);
        sizeLabel.Text = body.Length + (body.Length == 1 ? " byte" : " bytes") + (body.Length > MaxLength ? ", more than the " + MaxLength + " a macro can take" : "")
            + (used ? "; used by a button" : "");
        sizeLabel.ForeColor = body.Length > MaxLength ? Theme.Error : Theme.Dim;
    }
}

// The Onboard macros view's list: each macro's name, and its type at the right.
class MacroListBox : DrawnControl
{
    List<MacroList.Entry> shown = new List<MacroList.Entry>();
    // hovered: the row under the pointer, -1 for none.
    int picked, scroll, hovered = -1;
    string empty = "";
    public event Action<MacroList.Entry> Picked;

    const int RowHeight = 38;
    int Row { get { return (int)(RowHeight * DpiScale); } }

    public void Show(List<MacroList.Entry> entries, int pickedNumber, string emptyText)
    {
        shown = entries;
        bool moved = pickedNumber != picked;
        picked = pickedNumber;
        empty = emptyText;
        scroll = Math.Max(0, Math.Min(scroll, shown.Count * Row - Height));
        // A macro newly picked (the arrows, New) is scrolled into view.
        int index = shown.FindIndex(entry => entry.Number == picked);
        if (moved && index >= 0 && index * Row < scroll) scroll = index * Row;
        else if (moved && index >= 0 && (index + 1) * Row > scroll + Height) scroll = (index + 1) * Row - Height;
        Invalidate();
    }

    protected override bool Clicks { get { return false; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        var font = Ui.Get(9.75f, Ui.Semibold);
        var small = Ui.Get(9f, Ui.Regular);
        if (shown.Count == 0) Ui.Draw(graphics, empty, Ui.Get(9.75f, Ui.Regular), new RectangleF(12 * DpiScale, 0, Width, Row), Theme.Dim,
            TextFormatFlags.VerticalCenter);
        for (int i = 0; i < shown.Count; i++)
        {
            var row = new RectangleF(0, i * Row - scroll, Width, Row - 2 * DpiScale);
            if (row.Bottom < 0 || row.Top > Height) continue;
            if (shown[i].Number == picked) Ui.Fill(graphics, row, 6 * DpiScale, Theme.AccentBackground, Theme.AccentBackground);
            else if (i == hovered) Ui.Fill(graphics, row, 6 * DpiScale, Theme.Button, Theme.Button);
            var steps = Macros.Parse(shown[i].Body);
            string kindName = steps == null ? "" : Macros.KindOf(steps) == Macros.Kind.Forever ? "Repeats" : Macros.KindName(steps);
            float kindWidth = TextRenderer.MeasureText(graphics, kindName, small, Size.Empty, TextFormatFlags.NoPadding).Width;
            Ui.Draw(graphics, kindName, small, new RectangleF(row.Right - kindWidth - 12 * DpiScale, row.Top, kindWidth + 4, row.Height),
                Theme.Dim, TextFormatFlags.VerticalCenter);
            Ui.Draw(graphics, shown[i].Name == "" ? "(no name)" : shown[i].Name, font,
                new RectangleF(12 * DpiScale, row.Top, row.Width - kindWidth - 30 * DpiScale, row.Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        DrawFocusRing(graphics, 6 * DpiScale);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int index = (e.Y + scroll) / Row;
        if (index >= 0 && index < shown.Count && Picked != null) Picked(shown[index]);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        scroll = Math.Max(0, Math.Min(scroll - e.Delta / 120 * Row, shown.Count * Row - Height));
        Hover(e.Location);
        Invalidate();
    }

    void Hover(Point point)
    {
        int index = (point.Y + scroll) / Row;
        if (index >= shown.Count || !ClientRectangle.Contains(point)) index = -1;
        if (index == hovered) return;
        hovered = index;
        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Hover(e.Location); }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = -1; Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
        int index = shown.FindIndex(entry => entry.Number == picked) + (e.KeyCode == Keys.Down ? 1 : -1);
        if (index >= 0 && index < shown.Count && Picked != null) Picked(shown[index]);
        e.Handled = true;
    }
}


// The editor's steps, a row each: number, what it is, its key or length, and × to remove it. A delay's length is edited in place, and a
// key is replaced by the next one pressed. It takes the keys while recording, for + Key and for a key's edit, as ButtonRows'
// Keystroke… does: Windows' key events in G-Lite's window, no hook.
class StepList : DrawnControl
{
    public enum CaptureMode { None, Record, Key, Replace }
    CaptureMode capturing;
    public CaptureMode Capturing
    {
        get { return capturing; }
        set
        {
            capturing = value;
            if (value != CaptureMode.Replace) replacing = null;
            held.Clear();
            clock.Restart();
            lastKey = -1;
            Invalidate();
        }
    }
    public bool ShowDownUp;
    // Each row: the steps it stands for (a key's down, delay and up merged unless ShowDownUp), and its part's title before it.
    class Row { public List<byte[]> Steps = new List<byte[]>(); public string Title; }
    readonly List<Row> rows = new List<Row>();
    int scroll;
    readonly TextBox delayBox = new TextBox { BorderStyle = BorderStyle.None, Visible = false };
    byte[] editing;
    // The row whose key the next key pressed replaces.
    Row replacing;
    // Under the pointer: a row, and whether its × or its text, which can be edited.
    Row hovered;
    enum Part { None, Remove, Edit }
    Part hoveredPart;
    readonly HashSet<Keys> held = new HashSet<Keys>();
    readonly Stopwatch clock = new Stopwatch();
    long lastKey;

    public event Action<List<byte[]>> Removed;
    public event Action<byte[], int> DelayChanged;
    public event Action<int, int, bool?, int> Typed;
    public event Action<List<byte[]>, int, int> KeyChanged;
    public event Action CaptureEnded;

    // A row's box, the space below it, a part's title above its first row, and the room above the first and below the last.
    const int RowHeight = 34, RowGap = 2, TitleHeight = 28, EndRoom = 8;

    public StepList()
    {
        Cursor = Cursors.Default;
        Controls.Add(delayBox);
        Ui.Style(delayBox, () => { delayBox.BackColor = Theme.Button; delayBox.ForeColor = Theme.Text; });
        delayBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { EndDelayEdit(true); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Escape) { EndDelayEdit(false); e.SuppressKeyPress = true; }
        };
        delayBox.LostFocus += (s, e) => EndDelayEdit(true);
    }

    // The first part's title is the view's, above the list.
    public void Show(List<byte[]> press, List<byte[]> release)
    {
        rows.Clear();
        hovered = null;
        AddRows(press, null);
        if (release != null) AddRows(release, "WHEN RELEASED");
        scroll = Math.Max(0, Math.Min(scroll, ContentHeight - Height));
        Invalidate();
    }

    void AddRows(List<byte[]> section, string title)
    {
        int first = rows.Count;
        for (int i = 0; i < section.Count; i++)
        {
            var row = new Row();
            row.Steps.Add(section[i]);
            // A key's down, an optional delay and its up, as one Key row.
            if (!ShowDownUp && section[i][0] == 0x43)
            {
                int upAt = i + 1 < section.Count && section[i + 1][0] == 0x40 ? i + 2 : i + 1;
                if (upAt < section.Count && section[upAt][0] == 0x44 && section[upAt][1] == section[i][1] && section[upAt][2] == section[i][2])
                {
                    for (int j = i + 1; j <= upAt; j++) row.Steps.Add(section[j]);
                    i = upAt;
                }
            }
            rows.Add(row);
        }
        if (rows.Count == first) rows.Add(new Row());
        rows[first].Title = title;
    }

    int ContentHeight
    {
        get { return (int)((2 * EndRoom + rows.Sum(row => (row.Title != null ? TitleHeight : 0) + RowHeight + RowGap)) * DpiScale); }
    }

    static string KeyText(byte[] step) { return Bindings.Describe(Bindings.Key(step[1], step[2])); }

    static bool IsKey(Row row) { return row.Steps.Count > 0 && (row.Steps[0][0] == 0x43 || row.Steps[0][0] == 0x44); }

    static bool IsDelay(Row row) { return row.Steps.Count == 1 && row.Steps[0][0] == 0x40; }

    void Describe(Row row, out string chip, out string text)
    {
        var step = row.Steps[0];
        chip = "Step";
        text = Macros.Describe(new List<byte[]> { step });
        if (row.Steps.Count > 1) { chip = "Key"; text = KeyText(step); }
        else if (step[0] == 0x43) { chip = "Key down"; text = KeyText(step); }
        else if (step[0] == 0x44) { chip = "Key up"; text = KeyText(step); }
        else if (step[0] == 0x40) { chip = "Delay"; text = (step[1] << 8 | step[2]) + " ms"; }
        if (row == replacing) text = "Press a key…";
    }

    // Where each row is, scrolled; a title row's step box starts under its title.
    IEnumerable<KeyValuePair<Row, RectangleF>> Placed()
    {
        float y = EndRoom * DpiScale - scroll;
        foreach (var row in rows)
        {
            if (row.Title != null) y += TitleHeight * DpiScale;
            yield return new KeyValuePair<Row, RectangleF>(row, new RectangleF(0, y, Width, RowHeight * DpiScale));
            y += (RowHeight + RowGap) * DpiScale;
        }
    }

    RectangleF RemoveBox(RectangleF box)
    {
        return new RectangleF(Width - 34 * DpiScale, box.Top + 5 * DpiScale, 26 * DpiScale, box.Height - 10 * DpiScale);
    }

    // A key's or delay's text with room around it, where a click edits it.
    RectangleF EditBox(Row row, RectangleF box, Graphics graphics)
    {
        string chip, text;
        Describe(row, out chip, out text);
        float width = TextRenderer.MeasureText(graphics, text, Ui.Get(9.75f, Ui.Regular), Size.Empty, TextFormatFlags.NoPadding).Width;
        return new RectangleF(118 * DpiScale, box.Top + 5 * DpiScale, Math.Max(width + 16 * DpiScale, 48 * DpiScale), box.Height - 10 * DpiScale);
    }

    protected override bool Clicks { get { return false; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        var titleFont = Ui.Get(8.25f, Ui.Semibold);
        var font = Ui.Get(9.75f, Ui.Regular);
        var small = Ui.Get(9f, Ui.Regular);
        int number = 0;
        foreach (var pair in Placed())
        {
            var row = pair.Key;
            var box = pair.Value;
            if (row.Title != null)
            {
                number = 0;
                Ui.Draw(graphics, row.Title, titleFont, new RectangleF(2 * DpiScale, box.Top - TitleHeight * DpiScale, Width, TitleHeight * DpiScale),
                    Theme.Dim, TextFormatFlags.VerticalCenter);
            }
            if (box.Bottom < 0 || box.Top > Height) { if (row.Steps.Count > 0) number++; continue; }
            Ui.Fill(graphics, new RectangleF(0.5f, box.Top + 0.5f, Width - 1, box.Height - 1), 4 * DpiScale, Theme.Card, Theme.Border);
            if (row.Steps.Count == 0)
            {
                Ui.Draw(graphics, "Nothing yet", small, new RectangleF(12 * DpiScale, box.Top, Width, box.Height), Theme.Dim,
                    TextFormatFlags.VerticalCenter);
                continue;
            }
            number++;
            string chip, text;
            Describe(row, out chip, out text);
            Ui.Draw(graphics, number.ToString(), small, new RectangleF(10 * DpiScale, box.Top, 24 * DpiScale, box.Height), Theme.Dim,
                TextFormatFlags.VerticalCenter);
            var chipBox = new RectangleF(38 * DpiScale, box.Top + 7 * DpiScale, 76 * DpiScale, box.Height - 14 * DpiScale);
            Ui.Fill(graphics, chipBox, 4 * DpiScale, chip == "Delay" ? Theme.Card : Theme.Button, Theme.Border);
            Ui.Draw(graphics, chip, small, chipBox, chip == "Delay" ? Theme.Dim : Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            bool editable = IsKey(row) || IsDelay(row);
            if (editable && (row == hovered && hoveredPart == Part.Edit || row == replacing))
                Ui.Fill(graphics, EditBox(row, box, graphics), 4 * DpiScale, Theme.ButtonHover,
                    row == replacing ? Theme.Accent : Theme.ButtonHover);
            Ui.Draw(graphics, text, font, new RectangleF(126 * DpiScale, box.Top, Width - 170 * DpiScale, box.Height),
                row == replacing ? Theme.Dim : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            var remove = RemoveBox(box);
            bool removeLit = row == hovered && hoveredPart == Part.Remove;
            if (removeLit) Ui.Fill(graphics, remove, 4 * DpiScale, Theme.ButtonHover, Theme.ButtonHover);
            Ui.Draw(graphics, "×", font, remove, removeLit ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
        if (capturing == CaptureMode.Record || capturing == CaptureMode.Key)
            using (var pen = new Pen(Theme.Error, 1.5f * DpiScale))
                graphics.DrawRectangle(pen, 0.75f * DpiScale, 0.75f * DpiScale, Width - 1.5f * DpiScale - 1, Height - 1.5f * DpiScale - 1);
    }

    // The row and part at a point.
    Part Hit(Point point, out Row row)
    {
        row = null;
        using (var graphics = CreateGraphics())
            foreach (var pair in Placed())
            {
                if (!pair.Value.Contains(point) || pair.Key.Steps.Count == 0) continue;
                row = pair.Key;
                if (RemoveBox(pair.Value).Contains(point)) return Part.Remove;
                if ((IsKey(row) || IsDelay(row)) && EditBox(row, pair.Value, graphics).Contains(point)) return Part.Edit;
                return Part.None;
            }
        return Part.None;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Row row;
        var part = Hit(e.Location, out row);
        if (row == hovered && part == hoveredPart) return;
        hovered = row;
        hoveredPart = part;
        Cursor = part == Part.None ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = null;
        hoveredPart = Part.None;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        EndEdit();
        Focus();
        Row row;
        var part = Hit(e.Location, out row);
        if (row == null) return;
        if (part == Part.Remove) { if (Removed != null) Removed(row.Steps); return; }
        if (part != Part.Edit) return;
        if (IsKey(row))
        {
            Capturing = CaptureMode.Replace;
            replacing = row;
            if (CaptureEnded != null) CaptureEnded();
            Invalidate();
            return;
        }
        foreach (var pair in Placed().Where(placed => placed.Key == row))
        {
            editing = row.Steps[0];
            delayBox.Font = Ui.Get(9.75f, Ui.Regular);
            delayBox.Bounds = new Rectangle((int)(126 * DpiScale), (int)(pair.Value.Top + (pair.Value.Height - delayBox.Height) / 2),
                (int)(80 * DpiScale), delayBox.Height);
            delayBox.Text = (editing[1] << 8 | editing[2]).ToString();
            delayBox.Visible = true;
            delayBox.Focus();
            delayBox.SelectAll();
        }
    }

    // Ends a delay's edit, keeping what was typed, and a key's edit.
    public void EndEdit()
    {
        EndDelayEdit(true);
        if (capturing == CaptureMode.Replace) { Capturing = CaptureMode.None; if (CaptureEnded != null) CaptureEnded(); }
    }

    void EndDelayEdit(bool keep)
    {
        if (editing == null) return;
        var step = editing;
        editing = null;
        delayBox.Visible = false;
        int milliseconds;
        if (keep && int.TryParse(delayBox.Text, out milliseconds) && milliseconds >= 0 && milliseconds <= 0xFFFF && DelayChanged != null)
            DelayChanged(step, milliseconds);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        scroll = Math.Max(0, Math.Min(scroll - e.Delta / 120 * (int)((RowHeight + RowGap) * DpiScale), ContentHeight - Height));
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) { return capturing != CaptureMode.None || base.IsInputKey(keyData); }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        // Tab, the arrows and Alt's keys go to the recording, not to moving the focus or the window's menu.
        if (capturing == CaptureMode.None) return base.ProcessCmdKey(ref message, keyData);
        if ((keyData & Keys.KeyCode) == Keys.Escape) { Capturing = CaptureMode.None; if (CaptureEnded != null) CaptureEnded(); return true; }
        return false;
    }

    static int ModifierBit(Keys key)
    {
        switch (key)
        {
            case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return 0x01;
            case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return 0x02;
            case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return 0x04;
            case Keys.LWin: case Keys.RWin: return 0x08;
        }
        return 0;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (capturing == CaptureMode.None) { base.OnKeyDown(e); return; }
        e.Handled = e.SuppressKeyPress = true;
        var key = e.KeyCode;
        if (capturing == CaptureMode.Key || capturing == CaptureMode.Replace)
        {
            int usage = Bindings.Usage(key);
            if (usage == 0) return;
            int modifiers = (e.Control ? 1 : 0) | (e.Shift ? 2 : 0) | (e.Alt ? 4 : 0);
            var row = replacing;
            var mode = capturing;
            Capturing = CaptureMode.None;
            if (mode == CaptureMode.Key && Typed != null) Typed(modifiers, usage, null, 0);
            if (mode == CaptureMode.Replace && row != null && KeyChanged != null) KeyChanged(row.Steps, modifiers, usage);
            if (CaptureEnded != null) CaptureEnded();
            return;
        }
        if (!held.Add(key)) return;
        Send(key, true);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (capturing != CaptureMode.Record) { base.OnKeyUp(e); return; }
        e.Handled = true;
        if (held.Remove(e.KeyCode)) Send(e.KeyCode, false);
    }

    void Send(Keys key, bool down)
    {
        int bit = ModifierBit(key), usage = bit == 0 ? Bindings.Usage(key) : 0;
        if (bit == 0 && usage == 0) return;
        long now = clock.ElapsedMilliseconds;
        int since = lastKey < 0 ? -1 : (int)(now - lastKey);
        lastKey = now;
        if (Typed != null) Typed(bit, usage, down, since);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        if (capturing == CaptureMode.Replace && !delayBox.Focused) { Capturing = CaptureMode.None; if (CaptureEnded != null) CaptureEnded(); }
    }
}
