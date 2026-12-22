using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A device's Onboard macros view (docs/macros-plan.md, step 3): its macros (MacroList) at the left, the one picked in the editor at the
// right. Every edit is stored in the list at once and reported through Edited, so the screen can point its buttons at the new steps;
// the device gets them at its next save. Revert brings back the macro as it was when picked.
class MacrosView : Control
{
    readonly MacroList list;
    readonly TextField search, nameField;
    readonly NumberField delayField;
    readonly MacroListBox listBox;
    readonly IconText sizeLabel;
    readonly Label emptyLabel, hint, delayUnit, standardLabel, downUpLabel, nameLabel, typeLabel, stepsTitle;
    readonly SegmentedPicker kindPicker;
    readonly Toggle standardToggle, downUpToggle;
    readonly FlatButton backButton, newButton, recordButton, delayButton, deleteButton, revertButton, bindButton;
    readonly StepList steps;
    readonly List<Control> editor = new List<Control>();
    readonly List<Control> covered = new List<Control>();
    // The screen's controls a recording turned off (its header, presets and footer), turned on again when it stops; one the screen
    // turns on meanwhile (after a read) goes off again.
    readonly List<Control> lockedOutside = new List<Control>();
    // A recording stopped: the screen works its controls out again, as one may have had to go off meanwhile.
    public event Action RecordingEnded;
    List<MacroList.Entry> entries = new List<MacroList.Entry>();

    // The macro being edited: the press steps and, for a Sequence, those run when the button is let go. With standard delays on they
    // hold no delays: Body puts one between every two steps.
    int number;
    Macros.Kind kind;
    List<byte[]> press = new List<byte[]>(), release = new List<byte[]>();
    bool standard = true;
    int standardDelay = Macros.Delay;
    // The macro as picked, for Revert.
    string pickedName;
    byte[] pickedBody, body;
    bool showing;

    // The macro's number and its body before and after an edit (the same on a rename); the screen repoints its buttons.
    public event Action<int, byte[], byte[]> Edited;
    public event Action Closed;
    // Bind's list: the mouse's buttons, each with what it does now; a row picked is only marked, and the list's Save (its label from
    // SaveText, on when CanSave) gives that button the macro and saves the profile (BindSaved). The onboard profiles with the one
    // running (none with fewer than two): picking one runs it (BindProfilePicked), and the list shows its buttons.
    public Func<byte[], bool, List<BindPanel.Row>> BindRows;
    // The device has a G-Shift layer: a toggle by the list's title shows that layer (BindRows' second argument).
    public Func<bool> BindShift;
    readonly Toggle bindShiftToggle;
    readonly Label bindShiftLabel;
    // The button's slot, the macro's number and its body.
    public event Action<int, int, byte[]> BindSaved;
    // Set on a keyboard whose keys are picked on its picture: Bind hands it the macro's number, body and name in place of the list.
    public Action<int, byte[], string> BindOnPicture;
    public Func<string> SaveText;
    public Func<bool> CanSave;
    public Func<string[]> BindProfiles;
    public Func<int> BindProfile;
    public event Action<int> BindProfilePicked;
    readonly StatusLine statusLine;
    // Bind: its list in the steps' place, and the profiles, Cancel and Save in the footer's.
    readonly BindPanel bindPanel;
    readonly FlatButton bindCancelButton, bindSaveButton;
    readonly SegmentedPicker bindProfiles;
    bool binding, settingProfiles;
    readonly FlatButton cancelDeleteButton, confirmDeleteButton;
    // A button of the running profile uses the macro: Delete is Unbind. unsavedBinding: a button's binding to it isn't on the mouse
    // yet (an edit, or a bind not saved), and Bind is Save.
    bool bound, unsavedBinding;
    // Whether a button uses the macro and the mouse doesn't have it there yet.
    public Func<MacroList.Entry, bool> Unsaved;
    public event Action SaveAsked;
    // Unbind: the buttons that use the macro go back to what they do by default, and the profile is saved.
    public event Action<MacroList.Entry> UnbindAsked;
    // A Sequence's part the steps added go to: ON RELEASE when true.
    bool toRelease;
    // A Repeats until the profile changes macro (03) being edited, shown as Repeat.
    bool forever;
    // The button picked in Bind's list, -1 none.
    int bindSlot = -1;
    // Where a macro is bound: the buttons using it, each with its profile, or "" when none.
    public Func<MacroList.Entry, string> BoundTo { set { listBox.BoundTo = value; } }
    // The longest body one sector holds, with its CRC.
    public int MaxLength = 253;
    // A body's size as the device stores it, which MaxLength counts in: the G9x family's steps are longer (G9xMacros.FromBody).
    public Func<byte[], int> StoredLength = macroBody => macroBody.Length;
    // On a mouse whose macros nobody has seen play (formats 6 to 8), said where the view opens.
    public bool Experimental
    {
        set
        {
            emptyLabel.Text = "Pick a macro, or New to make one."
                + (value ? "\n\nExperimental on this mouse: after saving a macro\nto a button, press it to check the macro plays." : "");
        }
    }

    static readonly string[] KindHints =
    {
        "Plays the steps once per press.",
        "Plays the first part on press, the second on release.",
        "Repeats the steps while holding the button.",
    };

    public MacrosView(MacroList macroList)
    {
        list = macroList;
        Visible = false;
        // Its lines move with the window's size: redrawn whole on a resize, not only the part uncovered.
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        // Down to the page's bottom: its footer (bytes free, Back, Delete, Revert, Bind) takes the place of the screen's.
        Size = new Size(Ui.PageSize.Width, Ui.PageSize.Height - 72);
        Ui.Style(this, () => BackColor = Theme.Background);
        var bottom = AnchorStyles.Bottom | AnchorStyles.Left;
        var tall = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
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
        // The screen's status line, which the view covers (a save's progress and result), in place of the bytes free.
        statusLine = Ui.Add(this, new StatusLine(), 20, 611, 296, 36);
        statusLine.Anchor = bottom;

        nameLabel = Ui.Text(this, "Name", 248, 20, () => Theme.Text, 9.75f);
        nameField = Ui.Add(this, new TextField { AccessibleName = "Name" }, 296, 12, 340, 32);
        // The name and the type keep their size at the right, as the rows under them, the hint staying under the type.
        nameField.Anchor = right;
        nameField.Box.TextChanged += (s, e) => { if (showing) Store(); };
        typeLabel = Ui.Text(this, "Type", 248, 62, () => Theme.Text, 9.75f);
        kindPicker = Ui.Add(this, new SegmentedPicker { Items = Macros.KindNames.Take(3).ToArray(), AccessibleName = "Type" }, 296, 54, 340, 32);
        kindPicker.Anchor = right;
        kindPicker.Picked += index => SetKind((Macros.Kind)index);

        // The type's hint under the picker, one line.
        hint = Ui.Text(this, "", 296, 92, () => Theme.Dim, 9f);
        hint.AutoSize = false;
        hint.AutoEllipsis = true;
        hint.Size = new Size(340, 18);
        hint.Anchor = right;

        standardLabel = Ui.Text(this, "Use standard delays", 248, 124, () => Theme.Text, 9.75f);
        standardToggle = Ui.Add(this, new Toggle { AccessibleName = "Use standard delays" }, 596, 126, 40, 22);
        standardToggle.Anchor = right;
        standardToggle.Changed += () => SetStandard(standardToggle.Checked);
        delayField = Ui.Add(this, new NumberField { AccessibleName = "Standard delay in milliseconds", Maximum = 0xFFFF }, 500, 120, 56, 32);
        delayField.Anchor = right;
        delayField.Box.TextChanged += (s, e) => SetStandardDelay();
        delayUnit = Ui.Text(this, "ms", 562, 126, () => Theme.Dim, 9.75f);
        delayUnit.Anchor = right;
        downUpLabel = Ui.Text(this, "Show key down and up", 248, 162, () => Theme.Text, 9.75f);
        downUpToggle = Ui.Add(this, new Toggle { AccessibleName = "Show key down and up" }, 596, 162, 40, 22);
        downUpToggle.Anchor = right;
        downUpToggle.Changed += () => { steps.ShowDownUp = downUpToggle.Checked; ShowSteps(); };
        recordButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Danger, Text = "Record" }, 248, 216, 92, 32);
        recordButton.Click += (s, e) => { if (steps.Capturing == StepList.CaptureMode.Record) StopCapture(); else StartCapture(StepList.CaptureMode.Record); };
        delayButton = Ui.Add(this, new FlatButton { Text = "+ Delay" }, 348, 216, 80, 32);
        delayButton.Click += (s, e) => AddDelay();
        // The first part's title above the line, the steps below it, scrolled under it and the footer's.
        stepsTitle = Ui.Text(this, "STEPS", 248, 266, () => Theme.Dim, 8.25f, Ui.Semibold);
        // To the view's right edge but its recording outline: the scroll bar in the margin right of the rows.
        steps = Ui.Add(this, new StepList { AccessibleName = "Steps" }, 248, 291, 388 + StepList.BarRoom, 310);
        steps.Anchor = tall | AnchorStyles.Right;
        steps.Removed += Remove;
        steps.Moved += MoveSteps;
        steps.DelayChanged += (step, milliseconds) => { step[1] = (byte)(milliseconds >> 8); step[2] = (byte)milliseconds; Store(); ShowSteps(); };
        steps.Captured += Captured;
        steps.PartPicked += released => PickPart(released);
        steps.Replaced += ReplaceRow;
        steps.CaptureEnded += () => ShowCapture();

        // The size at the right of the steps' title line; ShowSize keeps its right edge there.
        sizeLabel = Ui.Add(this, new IconText { Icon = "memory" }, 560, 264, 76, 20);
        sizeLabel.Anchor = right;
        backButton = Ui.Add(this, new FlatButton { Text = "Back", AccessibleName = "Back to the mouse's settings" }, 328, 613, 72, 32);
        backButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        backButton.Click += (s, e) => Close();
        deleteButton = Ui.Add(this, new FlatButton { Text = "Delete" }, 408, 613, 72, 32);
        deleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        deleteButton.Click += (s, e) => AskDelete(true);
        // Delete asks: the footer's other buttons give way to Cancel and Delete, in red, at the right.
        cancelDeleteButton = Ui.Add(this, new FlatButton { Text = "Cancel", AccessibleName = "Cancel deleting" }, 488, 613, 72, 32);
        cancelDeleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        cancelDeleteButton.Visible = false;
        cancelDeleteButton.Click += (s, e) => AskDelete(false);
        confirmDeleteButton = Ui.Add(this, new FlatButton { Text = "Delete", Style = ButtonStyle.Danger, AccessibleName = "Delete the macro" },
            568, 613, 68, 32);
        confirmDeleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        confirmDeleteButton.Visible = false;
        confirmDeleteButton.Click += (s, e) =>
        {
            if (!bound) { Delete(); return; }
            // The macro as stored, which BoundTo matched the buttons against.
            var unbound = Picked();
            AskDelete(false);
            if (UnbindAsked != null) UnbindAsked(unbound);
        };
        revertButton = Ui.Add(this, new FlatButton { Text = "Revert", AccessibleName = "Revert the macro" }, 488, 613, 72, 32);
        revertButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        revertButton.Click += (s, e) => Revert();
        bindButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Primary, Text = "Bind", AccessibleName = "Bind to a button" },
            568, 613, 68, 32);
        bindButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        bindButton.Click += (s, e) =>
        {
            if (unsavedBinding) { if (SaveAsked != null) SaveAsked(); }
            else if (BindOnPicture != null) BindOnPicture(number, Body(), nameField.Box.Text.Trim());
            else ShowBind(true);
        };
        bindPanel = Ui.Add(this, new BindPanel { AccessibleName = "Bind list" }, steps.Left, steps.Top, steps.Width, steps.Height);
        bindPanel.Anchor = steps.Anchor;
        bindPanel.Visible = false;
        bindPanel.Picked += slot => { bindSlot = slot; ShowBind(false); };
        bindShiftToggle = Ui.Add(this, new Toggle { AccessibleName = "Bind in the G-Shift layer", Visible = false }, 636 - Rows.ToggleWidth, 262, Rows.ToggleWidth,
            Rows.ToggleHeight);
        bindShiftLabel = Ui.Text(this, "G-Shift", bindShiftToggle.Left - 68, 265, () => Theme.Text, 9f);
        bindShiftLabel.AutoSize = false;
        bindShiftLabel.Size = new Size(60, 18);
        bindShiftLabel.TextAlign = ContentAlignment.TopRight;
        bindShiftLabel.Visible = false;
        bindShiftToggle.Anchor = bindShiftLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        bindShiftToggle.Follow(bindShiftLabel);
        bindShiftToggle.Changed += () => { bindSlot = -1; ShowBind(false); };
        bindCancelButton = Ui.Add(this, new FlatButton { Text = "Cancel", AccessibleName = "Cancel binding" }, 488, 613, 72, 32);
        bindCancelButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        bindCancelButton.Visible = false;
        bindCancelButton.Click += (s, e) => EndBind();
        bindSaveButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Primary, Text = "Save" }, 568, 613, 68, 32);
        bindSaveButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        bindSaveButton.Visible = false;
        bindSaveButton.Click += (s, e) =>
        {
            int slot = bindSlot;
            EndBind();
            if (slot >= 0 && BindSaved != null) BindSaved(slot, number, Body());
        };
        bindProfiles = Ui.Add(this, new SegmentedPicker { AccessibleName = "Onboard profile" }, 300, 613, 144, 32);
        bindProfiles.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        bindProfiles.Visible = false;
        bindProfiles.Picked += index => { if (!settingProfiles && BindProfilePicked != null) BindProfilePicked(index); };
        emptyLabel = Ui.Text(this, "Pick a macro, or New to make one.", 248, 20, () => Theme.Dim, 9.75f);

        editor.AddRange(new Control[] { nameLabel, nameField, typeLabel, kindPicker, standardToggle, standardLabel, delayField, delayUnit,
            downUpToggle, downUpLabel, hint, recordButton, delayButton, stepsTitle, steps, sizeLabel, deleteButton, revertButton, bindButton });
        foreach (var label in new Control[] { nameLabel, typeLabel, standardLabel, delayUnit, downUpLabel, hint, stepsTitle, sizeLabel, emptyLabel })
            label.MouseDown += (s, e) => { if (steps.Capturing != StepList.CaptureMode.Record) Focus(); };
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
            if (steps.Visible || bindPanel.Visible) e.Graphics.DrawLine(pen, divider, steps.Top - 1, Width, steps.Top - 1);
        }
        // Recording: the steps' area outlined in red, on its lines, 2 px.
        if (!steps.Visible || steps.Capturing != StepList.CaptureMode.Record) return;
        using (var brush = new SolidBrush(Theme.Error))
        {
            int top = steps.Top - 2, bottom = footer + 1;
            e.Graphics.FillRectangle(brush, divider, top, Width - divider, 2);
            e.Graphics.FillRectangle(brush, divider, bottom - 1, Width - divider, 2);
            e.Graphics.FillRectangle(brush, divider, top, 2, bottom - top + 1);
            e.Graphics.FillRectangle(brush, Width - 2, top, 2, bottom - top + 1);
        }
    }

    // A click beside the steps ends a delay's edit.
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        steps.EndEdit();
        // A click on the view (or a label) takes the focus from the name or the delay box, as elsewhere in Windows; not while
        // recording, whose keys the steps take.
        if (steps.Capturing != StepList.CaptureMode.Record) Focus();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == Keys.Escape && confirmDeleteButton.Visible) { AskDelete(false); return true; }
        if (keyData == Keys.Escape && binding) { EndBind(); return true; }
        // Esc in a delay being edited (the steps hold the focus without having it) goes to its box, which cancels the edit.
        if (keyData == Keys.Escape && Visible && steps.Capturing == StepList.CaptureMode.None && !(steps.ContainsFocus && !steps.Focused))
        {
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref message, keyData);
    }

    public void ShowStatus(string text, bool warn) { statusLine.Set(text, warn, null); }

    // Bind's list again, as the mouse's state changed (a pick, a profile run, a save).
    // Also after macros found on the device joined the list.
    public void RefreshBind()
    {
        entries = list.Entries();
        ShowList();
        ShowDelete();
        if (binding) ShowBind(false);
    }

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
        AskDelete(false);
        EndBind();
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
        AskDelete(false);
        EndBind();
        StopCapture();
        showing = false;
        number = entry == null ? 0 : entry.Number;
        foreach (var control in editor) control.Visible = entry != null;
        emptyLabel.Visible = entry == null;
        // Back alone (no macro picked) at the footer's right end, else before Delete.
        int gap = revertButton.Left - deleteButton.Right;
        backButton.Left = entry != null ? deleteButton.Left - gap - backButton.Width : bindButton.Right - backButton.Width;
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
    internal void Load(string name, byte[] macroBody)
    {
        body = macroBody;
        toRelease = false;
        var parsed = Macros.Parse(macroBody) ?? new List<byte[]>();
        kind = Macros.KindOf(parsed);
        int waitAt = parsed.FindIndex(step => step[0] == 0x01);
        int repeatAt = parsed.FindIndex(step => step[0] == 0x02 || step[0] == 0x03);
        press = parsed.Take(waitAt >= 0 ? waitAt : repeatAt >= 0 ? repeatAt : parsed.Count).ToList();
        release = waitAt >= 0 ? parsed.Skip(waitAt + 1).TakeWhile(step => step[0] != 0x02 && step[0] != 0x03).ToList() : new List<byte[]>();
        // Shown as Repeat (the picker has no fourth type), kept as 03 until another type is picked.
        forever = kind == Macros.Kind.Forever;
        if (forever) kind = Macros.Kind.RepeatWhileHeld;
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

    // Step, delay, step… ending on a step, or on a delay when trailing; two steps with no delay between them aren't standard.
    static bool Standard(List<byte[]> section, bool trailing, out int delay)
    {
        delay = 0;
        if (section.Count > 0 && section.Count % 2 == (trailing ? 1 : 0)) return false;
        for (int i = 0; i < section.Count; i++)
        {
            bool isDelay = section[i][0] == 0x40;
            if (isDelay != (i % 2 == 1)) return false;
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

    internal byte[] Body()
    {
        bool repeats = kind == Macros.Kind.RepeatWhileHeld;
        var pressed = standard ? WithDelays(press, repeats) : press;
        var released = standard ? WithDelays(release, false) : release;
        if (forever && kind == Macros.Kind.RepeatWhileHeld) return Macros.Body(pressed.Concat(new[] { new byte[] { 0x03 } }).ToList());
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
        if (Edited != null) Edited(number, before, body);
    }

    internal void SetKind(Macros.Kind picked)
    {
        if (picked == kind) return;
        forever = false;
        toRelease = false;
        kind = picked;
        Store();
        ShowSteps();
    }

    internal void SetStandard(bool on)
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
        var milliseconds = delayField.Value;
        if (!showing || milliseconds == null) return;
        standardDelay = milliseconds.Value;
        if (standard) { Store(); ShowSteps(); }
    }

    void StartCapture(StepList.CaptureMode capture)
    {
        EndBind();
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
        bool recording = capture == StepList.CaptureMode.Record;
        // search is off only while recording: a row edited in place (Replace) leaves everything as it is.
        bool wasRecording = !search.Enabled;
        if (recording == wasRecording) return;
        foreach (var control in new Control[] { search, listBox, newButton, nameField, standardToggle, downUpToggle, backButton })
            control.Enabled = !recording;
        var outside = Parent == null ? new List<Control>() : Parent.Controls.Cast<Control>().Where(control => control != this).ToList();
        foreach (var control in outside)
        {
            if (recording) control.EnabledChanged += KeepLocked;
            else control.EnabledChanged -= KeepLocked;
        }
        if (recording) lockedOutside.AddRange(outside.Where(control => control.Enabled));
        foreach (var control in lockedOutside) control.Enabled = !recording;
        if (!recording) lockedOutside.Clear();
        if (recording) LockWhileRecording();
        else if (body != null) ShowSteps();
        if (!recording && RecordingEnded != null) RecordingEnded();
    }

    void KeepLocked(object sender, EventArgs e)
    {
        var control = (Control)sender;
        if (steps.Capturing != StepList.CaptureMode.Record || !control.Enabled) return;
        if (!lockedOutside.Contains(control)) lockedOutside.Add(control);
        control.Enabled = false;
    }

    // While recording only Stop and the steps take clicks: a click elsewhere would leave the recording going without the steps' focus.
    void LockWhileRecording()
    {
        if (steps.Capturing != StepList.CaptureMode.Record) return;
        foreach (var control in new Control[] { kindPicker, delayField, delayButton, deleteButton, revertButton, bindButton })
            control.Enabled = false;
    }

    void ShowHint()
    {
        hint.Text = forever ? "Plays the steps over and over until the profile changes."
            : KindHints[(int)kind];
    }

    List<byte[]> Target { get { return kind == Macros.Kind.Sequence && toRelease ? release : press; } }

    // A Sequence's part picked (a click on its title or in it): the steps added go there, its title in the accent.
    void PickPart(bool released)
    {
        if (kind != Macros.Kind.Sequence || toRelease == released) return;
        toRelease = released;
        ShowSteps();
    }

    Color PartColor(bool released) { return kind == Macros.Kind.Sequence && toRelease == released ? Theme.Accent : Theme.Dim; }

    // A key or click recorded: its down and up steps, and which happened, into the part picked. Recorded delays are the time since
    // the last key or click, the standard one before the first (-1).
    void Captured(byte[] downStep, byte[] upStep, bool down, int milliseconds)
    {
        var target = Target;
        if (down || !FoldModifiers(target, upStep))
        {
            if (!standard && target.Count > 0)
                target.Add(DelayStep(milliseconds < 0 ? standardDelay : Math.Min(milliseconds, 0xFFFF)));
            target.Add(down ? downStep : upStep);
        }
        Store();
        ShowSteps();
        steps.ShowLast(kind == Macros.Kind.Sequence && toRelease);
        if (StoredLength(body) > MaxLength) StopCapture();
    }

    // Modifiers recorded around one key's tap (Ctrl + Shift + S: Ctrl and Shift down, S down and up, then their ups in any order), on
    // each modifier's up: the tap takes that modifier, one key step with its modifiers as G HUB writes it and the key's edit makes it,
    // and the modifier's down goes, with the delay after it. Its down must be among the modifiers' downs just before the tap. False,
    // nothing changed, for anything else (two keys under Ctrl stay as recorded).
    internal static bool FoldModifiers(List<byte[]> target, byte[] modifiersUp)
    {
        if (modifiersUp[0] != 0x44 || modifiersUp[1] == 0 || modifiersUp[2] != 0) return false;
        int keyUpAt = target.Count - 1;
        int keyDownAt = keyUpAt > 0 && target[keyUpAt - 1][0] == 0x40 ? keyUpAt - 2 : keyUpAt - 1;
        if (keyDownAt < 0) return false;
        var keyDown = target[keyDownAt];
        var keyUp = target[keyUpAt];
        if (keyDown[0] != 0x43 || keyDown[2] == 0 || keyUp[0] != 0x44 || keyUp[1] != keyDown[1] || keyUp[2] != keyDown[2]
            || (keyDown[1] & modifiersUp[1]) != 0)
            return false;
        int at = keyDownAt;
        while (true)
        {
            int downAt = at > 0 && target[at - 1][0] == 0x40 ? at - 2 : at - 1;
            if (downAt < 0 || target[downAt][0] != 0x43 || target[downAt][2] != 0) return false;
            if (target[downAt][1] == modifiersUp[1])
            {
                int modifiers = keyDown[1] | modifiersUp[1];
                target[keyDownAt] = new byte[] { 0x43, (byte)modifiers, keyDown[2] };
                target[keyUpAt] = new byte[] { 0x44, (byte)modifiers, keyDown[2] };
                target.RemoveRange(downAt, at - downAt);
                return true;
            }
            at = downAt;
        }
    }
    // Bind: the buttons in the steps' place, under BIND <NAME> TO, and the profiles, Cancel and Save in the footer; opening it starts
    // with no button picked. Save and Cancel go back to the steps.
    void ShowBind(bool opening)
    {
        if (BindRows == null) return;
        if (opening)
        {
            StopCapture();
            steps.EndEdit();
            bindSlot = -1;
            bindShiftToggle.Checked = false;
        }
        bool hasShift = BindShift != null && BindShift();
        var rows = BindRows(Body(), hasShift && bindShiftToggle.Checked);
        if (rows == null || rows.Count == 0) { EndBind(); return; }
        string name = nameField.Box.Text.Trim();
        int slot = rows.Any(row => row.Slot == bindSlot) ? bindSlot : -1;
        bindPanel.Show(rows, slot);
        bindShiftToggle.Visible = bindShiftLabel.Visible = hasShift;
        // A long name ends before the toggle.
        stepsTitle.AutoEllipsis = true;
        stepsTitle.MaximumSize = hasShift ? new Size(bindShiftLabel.Left - stepsTitle.Left, stepsTitle.Height) : Size.Empty;
        stepsTitle.Text = "BIND " + (name == "" ? "THE MACRO" : name.ToUpperInvariant()) + " TO";
        // Save at the footer's right end, then Cancel and the profiles, as the screen's footer has them.
        string saveText = SaveText == null ? "Save" : SaveText();
        bindSaveButton.Text = saveText;
        bindSaveButton.AccessibleName = saveText;
        bindSaveButton.Enabled = slot >= 0 && CanSave != null && CanSave();
        int gap = (int)(8 * Ui.DpiScale);
        int saveWidth = TextRenderer.MeasureText(saveText, Ui.Get(9.75f, Ui.Semibold)).Width + (int)(28 * Ui.DpiScale);
        bindSaveButton.SetBounds(bindButton.Right - saveWidth, bindButton.Top, saveWidth, bindButton.Height);
        bindCancelButton.Left = bindSaveButton.Left - gap - bindCancelButton.Width;
        var profileNames = BindProfiles == null ? new string[0] : BindProfiles();
        settingProfiles = true;
        bindProfiles.Items = profileNames;
        bindProfiles.Index = BindProfile == null ? -1 : BindProfile();
        settingProfiles = false;
        int pickerWidth = (int)((profileNames.Length > 3 ? 36 : 48) * Math.Max(1, profileNames.Length) * Ui.DpiScale);
        bindProfiles.SetBounds(bindCancelButton.Left - gap - pickerWidth, bindButton.Top, pickerWidth, bindButton.Height);
        bindProfiles.Visible = profileNames.Length > 1;
        bindProfiles.Invalidate();
        bindSaveButton.Invalidate();
        if (!opening) return;
        binding = true;
        steps.Visible = sizeLabel.Visible = false;
        foreach (var button in new[] { backButton, deleteButton, revertButton, bindButton }) button.Visible = false;
        bindPanel.Visible = bindCancelButton.Visible = bindSaveButton.Visible = true;
        bindPanel.Focus();
        Invalidate();
    }

    void EndBind()
    {
        if (!binding) return;
        binding = false;
        bool focused = bindPanel.ContainsFocus || bindCancelButton.Focused || bindSaveButton.Focused || bindProfiles.ContainsFocus
            || bindShiftToggle.Focused;
        bindShiftToggle.Visible = bindShiftLabel.Visible = bindPanel.Visible = bindCancelButton.Visible = bindSaveButton.Visible = bindProfiles.Visible = false;
        stepsTitle.Text = "STEPS";
        bool editing = number > 0;
        steps.Visible = sizeLabel.Visible = editing;
        foreach (var button in new[] { deleteButton, revertButton, bindButton }) button.Visible = editing;
        backButton.Visible = true;
        if (focused) (bindButton.Visible ? (Control)bindButton : listBox).Focus();
        Invalidate();
    }

    // A click row's menu (its steps given, at a point in the steps), to change its button (41 and 42 with its bit, PeriHub on a G502 HERO).
    // A row replaced by what was pressed, clicked or scrolled (action: a key's down 43 with its modifiers, a click's down 41 or a wheel
    // notch 20), with modifiers held around a click or a notch: the row's steps give way to the action's, as recording makes them, with
    // the row's delay between them (the standard one if it had none, none with standard delays). A lone down or up (Show key down and
    // up) of a key or click turned into a key or click changes its other half too, so a Sequence keeps them apart; turned into anything
    // else, its other half goes.
    void ReplaceRow(List<byte[]> rowSteps, int modifiers, byte[] action)
    {
        var all = press.Concat(release).ToList();
        if (rowSteps.Count == 1 && rowSteps[0][0] >= 0x41 && rowSteps[0][0] <= 0x44)
        {
            var step = rowSteps[0];
            int down = step[0] == 0x42 || step[0] == 0x44 ? step[0] - 1 : step[0];
            int at = all.IndexOf(step);
            var other = step[0] == down
                ? all.Skip(at + 1).FirstOrDefault(later => later[0] == down + 1 && later[1] == step[1] && later[2] == step[2])
                : all.Take(at).LastOrDefault(earlier => earlier[0] == down && earlier[1] == step[1] && earlier[2] == step[2]);
            if (action[0] != 0x20 && (action[0] == 0x43 || modifiers == 0))
            {
                foreach (var half in other == null ? new[] { step } : new[] { step, other })
                {
                    half[0] = (byte)(half[0] == down ? action[0] : action[0] + 1);
                    half[1] = action[1];
                    half[2] = action[2];
                }
                Store();
                ShowSteps();
                return;
            }
            if (other != null) { press.Remove(other); release.Remove(other); }
        }
        var oldDelay = rowSteps.FirstOrDefault(step => step[0] == 0x40);
        var actions = new List<byte[]>();
        if (modifiers != 0 && action[0] != 0x43) actions.Add(new byte[] { 0x43, (byte)modifiers, 0x00 });
        actions.Add(action);
        if (action[0] != 0x20) actions.Add(new byte[] { (byte)(action[0] + 1), action[1], action[2] });
        if (modifiers != 0 && action[0] != 0x43) actions.Add(new byte[] { 0x44, (byte)modifiers, 0x00 });
        var replacement = new List<byte[]>();
        foreach (var each in actions)
        {
            if (replacement.Count > 0 && !standard)
                replacement.Add(oldDelay != null ? (byte[])oldDelay.Clone() : DelayStep(standardDelay));
            replacement.Add(each);
        }
        var part = press.Contains(rowSteps[0]) ? press : release;
        int first = part.IndexOf(rowSteps[0]);
        if (first < 0) return;
        part.RemoveAll(step => rowSteps.Contains(step));
        part.InsertRange(Math.Min(first, part.Count), replacement);
        Store();
        ShowSteps();
    }

    void AddDelay()
    {
        EndBind();
        if (standard) SetStandard(false);
        standardToggle.Checked = false;
        Target.Add(DelayStep(standardDelay));
        Store();
        ShowSteps();
    }

    // A row dragged: its steps taken out and put back before the steps of another row (null: at the end of the part).
    void MoveSteps(List<byte[]> moved, bool toReleased, byte[] before)
    {
        press = press.Where(step => !moved.Contains(step)).ToList();
        release = release.Where(step => !moved.Contains(step)).ToList();
        var part = toReleased && kind == Macros.Kind.Sequence ? release : press;
        int at = before == null ? -1 : part.IndexOf(before);
        part.InsertRange(at < 0 ? part.Count : at, moved);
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

    // The macro in the editor, as stored.
    MacroList.Entry Picked() { return new MacroList.Entry { Number = number, Name = nameField.Box.Text, Body = body }; }

    void Delete()
    {
        if (number <= 0 || bound) return;
        AskDelete(false);
        list.Delete(number);
        entries = list.Entries();
        number = 0;
        Pick(entries.FirstOrDefault());
    }

    // Delete becomes Unbind while a button uses the macro: deleted, the mouse would keep it, and the list would get it back at the
    // next read.
    void ShowDelete()
    {
        bound = body != null && listBox.BoundTo(Picked()) != "";
        deleteButton.Text = bound ? "Unbind" : "Delete";
        deleteButton.AccessibleName = bound ? "Unbind the macro from its buttons" : "Delete";
        deleteButton.Enabled = body != null && (!bound || CanSave == null || CanSave());
        deleteButton.Invalidate();
        unsavedBinding = bound && Unsaved != null && Unsaved(Picked());
        bindButton.Text = unsavedBinding ? "Save" : "Bind";
        // An empty macro does nothing on a button: Bind waits for a step.
        bindButton.Enabled = press.Count + release.Count > 0 && (!unsavedBinding || CanSave == null || CanSave());
        bindButton.AccessibleName = unsavedBinding ? "Save the macro to its buttons" : "Bind to a button";
        bindButton.Invalidate();
        if (unsavedBinding) EndBind();
        if (!deleteButton.Enabled || confirmDeleteButton.Text != deleteButton.Text) AskDelete(false);
        LockWhileRecording();
    }

    // Asking whether to delete (or unbind): Cancel and Delete (Unbind) in the footer, in place of Back, Delete, Revert and Bind.
    void AskDelete(bool asking)
    {
        if (asking && number <= 0) return;
        if (!asking && !confirmDeleteButton.Visible) return;
        if (asking) EndBind();
        foreach (var button in new[] { backButton, deleteButton, revertButton, bindButton }) button.Visible = !asking;
        bool answering = cancelDeleteButton.Focused || confirmDeleteButton.Focused;
        if (asking) StopCapture();
        confirmDeleteButton.Text = bound ? "Unbind" : "Delete";
        confirmDeleteButton.AccessibleName = bound ? "Unbind the macro" : "Delete the macro";
        cancelDeleteButton.AccessibleName = bound ? "Cancel unbinding" : "Cancel deleting";
        cancelDeleteButton.Visible = confirmDeleteButton.Visible = asking;
        // Back to Delete only from Cancel or Esc: a click on another macro keeps the focus where it went.
        if (asking) cancelDeleteButton.Focus();
        else if (answering) (deleteButton.Enabled ? (Control)deleteButton : listBox).Focus();
    }

    void Revert()
    {
        if (number <= 0) return;
        var before = body;
        list.Store(number, pickedName, pickedBody);
        entries = list.Entries();
        showing = false;
        Load(pickedName, pickedBody);
        showing = true;
        ShowList();
        if (Edited != null) Edited(number, before, pickedBody);
    }

    void ShowSteps()
    {
        delayField.Enabled = standard;
        delayButton.Enabled = true;
        steps.PressColor = PartColor(false);
        steps.ReleaseColor = PartColor(true);
        steps.Show(press, kind == Macros.Kind.Sequence ? release : null);
        ShowHint();
        ShowSize();
    }

    void ShowSize()
    {
        if (body == null) return;
        // The type is picked while the macro is empty: its steps aren't moved from one type's parts to another's.
        kindPicker.Enabled = press.Count + release.Count == 0;
        ShowDelete();
        if (!bindButton.Enabled) EndBind();
        // Revert: on once the macro differs from what it was when picked.
        revertButton.Enabled = pickedBody != null && (nameField.Box.Text.Trim() != pickedName || !body.SequenceEqual(pickedBody));
        int size = StoredLength(body);
        sizeLabel.Text = size + (size == 1 ? " byte" : " bytes") + (size > MaxLength ? ", more than the " + MaxLength + " a macro can take" : "");
        sizeLabel.ForeColor = size > MaxLength ? Theme.Error : Theme.Dim;
        sizeLabel.Left = steps.Right - (int)Math.Round(StepList.BarRoom * Ui.DpiScale) - sizeLabel.Width;
        LockWhileRecording();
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
    public Func<MacroList.Entry, string> BoundTo = macro => "";

    const int RowHeight = 38;
    int Row { get { return (int)(RowHeight * DpiScale); } }

    // The scroll bar, at the right; the rows leave it its strip while it shows.
    readonly ThinBar bar;
    int Content { get { return shown.Count * Row; } }

    // The hand only over a row (Hover): DrawnControl starts with it.
    public MacroListBox()
    {
        Cursor = Cursors.Default;
        bar = new ThinBar(this, () => scroll, () => Content, to => { scroll = Math.Max(0, Math.Min(to, Content - Height)); Invalidate(); });
    }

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
            var row = new RectangleF(0, i * Row - scroll, Width - (bar.Shown ? bar.Width : 0), Row - 2 * DpiScale);
            if (row.Bottom < 0 || row.Top > Height) continue;
            if (shown[i].Number == picked) Ui.Fill(graphics, row, 6 * DpiScale, Theme.AccentBackground, Theme.AccentBackground);
            else if (i == hovered) Ui.Fill(graphics, row, 6 * DpiScale, Theme.Button, Theme.Button);
            var steps = Macros.Parse(shown[i].Body);
            string kindName = steps == null ? "" : Macros.KindOf(steps) == Macros.Kind.Forever ? "Repeats" : Macros.KindName(steps);
            float kindWidth = TextRenderer.MeasureText(graphics, kindName, small, Size.Empty, TextFormatFlags.NoPadding).Width;
            Ui.Draw(graphics, kindName, small, new RectangleF(row.Right - kindWidth - 12 * DpiScale, row.Top, kindWidth + 4, row.Height),
                Theme.Dim, TextFormatFlags.VerticalCenter);
            // Bound: the name on top, the buttons under it, small.
            string bound = BoundTo(shown[i]);
            var nameBounds = new RectangleF(12 * DpiScale, row.Top, row.Width - kindWidth - 30 * DpiScale, row.Height);
            if (bound != "")
            {
                nameBounds.Height = row.Height / 2 + 2 * DpiScale;
                Ui.Draw(graphics, bound, Ui.Get(8.25f, Ui.Regular),
                    new RectangleF(nameBounds.X, row.Top + row.Height / 2, nameBounds.Width, row.Height / 2 - 2 * DpiScale), Theme.Dim,
                    TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
            }
            Ui.Draw(graphics, shown[i].Name == "" ? "(no name)" : shown[i].Name, font, nameBounds, Theme.Text,
                (bound != "" ? TextFormatFlags.Bottom : TextFormatFlags.VerticalCenter) | TextFormatFlags.EndEllipsis);
        }
        DrawFocusRing(graphics, 6 * DpiScale);
        bar.Paint(graphics);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (bar.MouseDown(e)) return;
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
        if (index >= shown.Count || !ClientRectangle.Contains(point) || bar.Shown && point.X >= Width - bar.Width) index = -1;
        if (index == hovered) return;
        hovered = index;
        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!bar.MouseMove(e)) Hover(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); bar.MouseUp(); }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        bar.MouseLeave();
        hovered = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
        int index = shown.FindIndex(entry => entry.Number == picked) + (e.KeyCode == Keys.Down ? 1 : -1);
        if (index >= 0 && index < shown.Count && Picked != null) Picked(shown[index]);
        e.Handled = true;
    }
}


// The editor's steps, a row each: number, six dots to drag it by, its key, click, notch or length, and × to remove it. A delay's
// length is edited in place; any other row is replaced by what recording would take next: a key, or a click or notch on the steps.
// It takes the keys while recording and for a row's edit, as ButtonRows' Keystroke… does: Windows' key events in G-Lite's window,
// no hook; Esc among them.
class StepList : DrawnControl
{
    public enum CaptureMode { None, Record, Replace }
    CaptureMode capturing;
    public CaptureMode Capturing
    {
        get { return capturing; }
        set
        {
            // A recording stopped with keys or buttons still down (Stop clicked while holding one, the window losing the focus) gets
            // their ups, so the macro doesn't leave them held.
            // Taken out first: an up that makes the macro too long stops the capture again, from inside this setter.
            if (capturing == CaptureMode.Record && value != CaptureMode.Record)
            {
                var keys = held.ToList();
                var buttons = heldButtons.ToList();
                held.Clear();
                heldButtons.Clear();
                foreach (var key in keys) Send(key, false);
                foreach (var bit in buttons) Record(new byte[] { 0x41, 0x00, (byte)bit }, new byte[] { 0x42, 0x00, (byte)bit }, false);
            }
            if (value == CaptureMode.Record && capturing != CaptureMode.Record) wheelRest = 0;
            capturing = value;
            if (value != CaptureMode.Replace) replacing = null;
            replaceModifiers = 0;
            caretOn = true;
            caretBlink.Enabled = value == CaptureMode.Replace;
            Catch(value != CaptureMode.None && Focused);
            hovered = null;
            hoveredPart = Part.None;
            Cursor = Cursors.Default;
            held.Clear();
            heldButtons.Clear();
            clock.Restart();
            lastKey = -1;
            Invalidate();
            // The view draws the red outline while recording.
            if (Parent != null) Parent.Invalidate();
        }
    }
    public bool ShowDownUp;
    // Each row: the steps it stands for (a key's down, delay and up merged unless ShowDownUp), and its part's title before it.
    class Row { public List<byte[]> Steps = new List<byte[]>(); public string Title; public bool Released; }
    // A Sequence's titles' colours, ON PRESS's and ON RELEASE's: the accent on the part steps are added to.
    public Color PressColor = Theme.Dim, ReleaseColor = Theme.Dim;
    // A click in a part (its title, its rows or the room after them), not while recording: true for ON RELEASE.
    public event Action<bool> PartPicked;
    readonly List<Row> rows = new List<Row>();
    int scroll;
    readonly NumberField delayEditor = new NumberField { Visible = false, Maximum = 0xFFFF };
    byte[] editing;
    // The row the next key pressed, or click or notch on the steps, replaces; the modifiers pressed meanwhile, and the field's caret.
    Row replacing;
    int replaceModifiers;
    readonly Timer caretBlink = new Timer { Interval = 530 };
    bool caretOn;
    // Under the pointer: a row, and which part of it (its ×, its text, which can be edited, its dots, or its part's title).
    Row hovered;
    enum Part { None, Remove, Edit, Title, Grip }
    Part hoveredPart;
    readonly HashSet<Keys> held = new HashSet<Keys>();
    readonly HashSet<int> heldButtons = new HashSet<int>();
    readonly Stopwatch clock = new Stopwatch();
    long lastKey;

    public event Action<List<byte[]>> Removed;
    // A row dragged to another place: its steps, the part (true for ON RELEASE) and the first step of the row it goes before (null
    // for the part's end).
    public event Action<List<byte[]>, bool, byte[]> Moved;
    // The row held down (a drag once it moves a few pixels), and where it would go: its part and the row it goes before.
    Row pressedRow, dropBefore;
    Point pressedAt;
    bool dragging, dropReleased;
    public event Action<byte[], int> DelayChanged;
    // A key's or click's down and up steps; down true or false while recording, null for a tap; the milliseconds since the last.
    public event Action<byte[], byte[], bool, int> Captured;
    // A row replaced (Capturing Replace): its steps, the modifiers held around a click or a notch, and what was pressed: a key's down
    // (43 with its modifiers), a click's down (41) or a wheel notch (20).
    public event Action<List<byte[]>, int, byte[]> Replaced;
    public event Action CaptureEnded;

    // A row's box, the space below it, a part's title above its first row, and the room above the first and below the last.
    const int RowHeight = 34, RowGap = 2, TitleHeight = 28, EndRoom = 8;

    public StepList()
    {
        Cursor = Cursors.Default;
        Controls.Add(delayEditor);
        delayEditor.Box.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { EndDelayEdit(true); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Escape) { EndDelayEdit(false); e.SuppressKeyPress = true; }
        };
        delayEditor.Box.LostFocus += (s, e) => EndDelayEdit(true);
        caretBlink.Tick += (s, e) => { caretOn = !caretOn; Invalidate(); };
        bar = new ThinBar(this, () => scroll, () => ContentHeight, ScrollTo) { Strip = BarRoom };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { caretBlink.Dispose(); Catch(false); }
        base.Dispose(disposing);
    }

    void Replace(int modifiers, byte[] action)
    {
        var row = replacing;
        Capturing = CaptureMode.None;
        if (row != null && Replaced != null) Replaced(row.Steps, modifiers, action);
        if (CaptureEnded != null) CaptureEnded();
    }

    // Ctrl, Shift, Alt and Win held now, as a step's modifier bits.
    int HeldModifiers()
    {
        var keys = ModifierKeys;
        return replaceModifiers | ((keys & Keys.Control) != 0 ? 1 : 0) | ((keys & Keys.Shift) != 0 ? 2 : 0) | ((keys & Keys.Alt) != 0 ? 4 : 0);
    }

    // A Sequence's parts each under their title; one part without a title for the other types.
    public void Show(List<byte[]> press, List<byte[]> release)
    {
        rows.Clear();
        hovered = null;
        AddRows(press, release != null ? "ON PRESS" : null, false);
        if (release != null) AddRows(release, "ON RELEASE", true);
        scroll = Math.Max(0, Math.Min(scroll, ContentHeight - Height));
        Invalidate();
    }

    // While recording: the part's last row scrolled into view, with the room below it, as steps come in.
    public void ShowLast(bool released)
    {
        var last = Placed().LastOrDefault(pair => pair.Key.Released == released);
        if (last.Key == null) return;
        float below = last.Value.Bottom + EndRoom * DpiScale - Height;
        if (below > 0) scroll += (int)Math.Ceiling(below);
        else if (last.Value.Top < 0) scroll += (int)Math.Floor(last.Value.Top);
        scroll = Math.Max(0, Math.Min(scroll, ContentHeight - Height));
        Invalidate();
    }

    void AddRows(List<byte[]> section, string title, bool released)
    {
        int first = rows.Count;
        for (int i = 0; i < section.Count; i++)
        {
            var row = new Row();
            row.Steps.Add(section[i]);
            int end = ShowDownUp ? -1 : CombinationEnd(section, i);
            if (end >= 0)
            {
                for (int j = i + 1; j <= end; j++) row.Steps.Add(section[j]);
                i = end;
                rows.Add(row);
                continue;
            }
            // A key's or click's down, an optional delay and its up, as one Key or Click row.
            if (!ShowDownUp && (section[i][0] == 0x43 || section[i][0] == 0x41))
            {
                int upAt = i + 1 < section.Count && section[i + 1][0] == 0x40 ? i + 2 : i + 1;
                if (upAt < section.Count && section[upAt][0] == section[i][0] + 1 && section[upAt][1] == section[i][1]
                    && section[upAt][2] == section[i][2])
                {
                    for (int j = i + 1; j <= upAt; j++) row.Steps.Add(section[j]);
                    i = upAt;
                }
            }
            rows.Add(row);
        }
        if (rows.Count == first) rows.Add(new Row());
        rows[first].Title = title;
        for (int i = first; i < rows.Count; i++) rows[i].Released = released;
    }

    static int SkipDelay(List<byte[]> section, int at) { return at < section.Count && section[at][0] == 0x40 ? at + 1 : at; }

    // Modifiers held around one click or wheel notch (Ctrl held while a click is recorded): their down, the click's down and up or the
    // notch, their up, delays between, as one row. The index of their up, or -1.
    static int CombinationEnd(List<byte[]> section, int start)
    {
        var down = section[start];
        if (down[0] != 0x43 || down[1] == 0 || down[2] != 0) return -1;
        int at = SkipDelay(section, start + 1);
        if (at >= section.Count) return -1;
        if (section[at][0] == 0x20) at++;
        else if (section[at][0] == 0x41)
        {
            var click = section[at];
            at = SkipDelay(section, at + 1);
            if (at >= section.Count || section[at][0] != 0x42 || section[at][1] != click[1] || section[at][2] != click[2]) return -1;
            at++;
        }
        else return -1;
        at = SkipDelay(section, at);
        return at < section.Count && section[at][0] == 0x44 && section[at][1] == down[1] && section[at][2] == 0 ? at : -1;
    }

    static bool IsCombination(Row row)
    {
        return row.Steps.Count > 2 && row.Steps[0][0] == 0x43 && row.Steps[0][2] == 0
            && row.Steps.Any(step => step[0] == 0x41 || step[0] == 0x20);
    }

    // Each row's text as it's drawn, for the self-test: drawing a row the view can't name stops it.
    public string RowsText()
    {
        return string.Join("; ", rows.Where(row => row.Steps.Count > 0).Select(row => Describe(row)));
    }

    int ContentHeight
    {
        get { return (int)((2 * EndRoom + rows.Sum(row => (row.Title != null ? TitleHeight : 0) + RowHeight + RowGap)) * DpiScale); }
    }

    static string KeyText(byte[] step) { return Bindings.Describe(Bindings.Key(step[1], step[2])); }

    // A key, a click or a wheel notch, alone or with modifiers held around it: what a click on its text replaces.
    static bool IsAction(Row row) { return row.Steps.Count > 0 && new byte[] { 0x20, 0x41, 0x42, 0x43, 0x44 }.Contains(row.Steps[0][0]); }

    static bool IsDelay(Row row) { return row.Steps.Count == 1 && row.Steps[0][0] == 0x40; }

    // A row's text: its key, click, notch or delay; a lone down or up (Show key down and up) says which.
    string Describe(Row row)
    {
        var step = row.Steps[0];
        string text = Macros.Describe(new List<byte[]> { step });
        // A wheel step (20, 21) has one byte after its code.
        string clickText = step.Length < 3 ? "" : Macros.Describe(new List<byte[]> { new byte[] { 0x41, step[1], step[2] } });
        if (IsCombination(row))
            text = KeyText(step) + " + " + Macros.Describe(new List<byte[]> { row.Steps.First(action => action[0] == 0x41 || action[0] == 0x20) });
        else if (row.Steps.Count > 1) text = step[0] == 0x41 ? clickText : KeyText(step);
        else if (step[0] == 0x41 || step[0] == 0x42) text = clickText + (step[0] == 0x41 ? " down" : " up");
        else if (step[0] == 0x43 || step[0] == 0x44) text = KeyText(step) + (step[0] == 0x43 ? " down" : " up");
        else if (step[0] == 0x40) text = (step[1] << 8 | step[2]) + " ms";
        return text;
    }

    // Where each row is, scrolled; a title row's step box starts under its title.
    IEnumerable<KeyValuePair<Row, RectangleF>> Placed()
    {
        float y = EndRoom * DpiScale - scroll;
        foreach (var row in rows)
        {
            if (row.Title != null) y += TitleHeight * DpiScale;
            yield return new KeyValuePair<Row, RectangleF>(row, new RectangleF(0, y, RowsWidth, RowHeight * DpiScale));
            y += (RowHeight + RowGap) * DpiScale;
        }
    }

    // The six dots a row is dragged by, between its number and its text.
    RectangleF GripBox(RectangleF box)
    {
        return new RectangleF(30 * DpiScale, box.Top + 5 * DpiScale, 18 * DpiScale, box.Height - 10 * DpiScale);
    }

    void DrawGrip(Graphics graphics, RectangleF grip, bool lit)
    {
        if (lit) Ui.Fill(graphics, grip, 4 * DpiScale, Theme.ButtonHover, Theme.ButtonHover);
        float dot = 3 * DpiScale, gap = 5 * DpiScale;
        float left = grip.Left + (grip.Width - gap - dot) / 2, top = grip.Top + (grip.Height - 2 * gap - dot) / 2;
        using (var brush = new SolidBrush(lit ? Theme.Text : Theme.Dim))
            for (int column = 0; column < 2; column++)
                for (int line = 0; line < 3; line++)
                    graphics.FillEllipse(brush, left + column * gap, top + line * gap, dot, dot);
    }

    RectangleF RemoveBox(RectangleF box)
    {
        return new RectangleF(box.Right - 34 * DpiScale, box.Top + 5 * DpiScale, 26 * DpiScale, box.Height - 10 * DpiScale);
    }

    // A row's text with room around it, where a click edits it; a field as wide as Keystroke…'s while it waits for what replaces it.
    RectangleF EditBox(Row row, RectangleF box, Graphics graphics)
    {
        float width = row == replacing ? 200 * DpiScale
            : TextRenderer.MeasureText(graphics, Describe(row), Ui.Get(9.75f, Ui.Regular), Size.Empty, TextFormatFlags.NoPadding).Width + 16 * DpiScale;
        return new RectangleF(52 * DpiScale, box.Top + 5 * DpiScale, Math.Max(width, 48 * DpiScale), box.Height - 10 * DpiScale);
    }

    protected override bool Clicks { get { return false; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Every scroll repaints: the delay's field follows its row there.
        PlaceDelayEditor();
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
                var titleBox = TitleBox(row, box, graphics);
                if (row == hovered && hoveredPart == Part.Title) Ui.Fill(graphics, titleBox, 4 * DpiScale, Theme.Button, Theme.Button);
                Ui.Draw(graphics, row.Title, titleFont, new RectangleF(titleBox.X + 6 * DpiScale, titleBox.Top, Width, titleBox.Height),
                    row.Released ? ReleaseColor : PressColor, TextFormatFlags.VerticalCenter);
            }
            if (box.Bottom < 0 || box.Top > Height) { if (row.Steps.Count > 0) number++; continue; }
            Ui.Fill(graphics, new RectangleF(0.5f, box.Top + 0.5f, box.Width - 1, box.Height - 1), 4 * DpiScale, Theme.Card, Theme.Border);
            if (row.Steps.Count == 0)
            {
                Ui.Draw(graphics, "Nothing yet", small, new RectangleF(12 * DpiScale, box.Top, Width, box.Height), Theme.Dim,
                    TextFormatFlags.VerticalCenter);
                continue;
            }
            number++;
            Ui.Draw(graphics, number.ToString(), small, new RectangleF(10 * DpiScale, box.Top, 24 * DpiScale, box.Height), Theme.Dim,
                TextFormatFlags.VerticalCenter);
            if (capturing != CaptureMode.Record) DrawGrip(graphics, GripBox(box), row == hovered && hoveredPart == Part.Grip);
            if (row == replacing) { DrawField(graphics, EditBox(row, box, graphics), font); continue; }
            // A delay being edited: its field is in the value's place.
            if (editing != null && row.Steps[0] == editing) continue;
            if ((IsAction(row) || IsDelay(row)) && row == hovered && hoveredPart == Part.Edit)
                Ui.Fill(graphics, EditBox(row, box, graphics), 4 * DpiScale, Theme.ButtonHover, Theme.ButtonHover);
            Ui.Draw(graphics, Describe(row), font, new RectangleF(60 * DpiScale, box.Top, box.Width - 104 * DpiScale, box.Height),
                IsDelay(row) ? Theme.Dim : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (capturing == CaptureMode.Record) continue;
            var remove = RemoveBox(box);
            bool removeLit = row == hovered && hoveredPart == Part.Remove;
            if (removeLit) Ui.Fill(graphics, remove, 4 * DpiScale, Theme.ButtonHover, Theme.ButtonHover);
            Ui.Draw(graphics, "×", font, remove, removeLit ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
        if (dragging) DrawDrop(graphics);
        bar.Paint(graphics);
    }

    // The scroll bar, in the margin right of the rows (BarRoom at 100%, short of the view's recording outline).
    public const int BarRoom = 18;
    readonly ThinBar bar;

    float RowsWidth { get { return Width - bar.Width; } }

    void ScrollTo(int to)
    {
        scroll = Math.Max(0, Math.Min(to, ContentHeight - Height));
        Invalidate();
    }

    // The row waiting for what replaces it, drawn as Keystroke…'s field: the modifiers held so far, and a blinking caret.
    void DrawField(Graphics graphics, RectangleF field, Font font)
    {
        Ui.Fill(graphics, field, 4 * DpiScale, Theme.Button, Theme.Accent);
        int held = replaceModifiers;
        string text = held == 0 ? "" : Bindings.Describe(Bindings.Key(held, 0)) + " + ";
        var textBox = new RectangleF(field.Left + 8 * DpiScale, field.Top, field.Width - 16 * DpiScale, field.Height);
        Ui.Draw(graphics, text, font, textBox, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (!caretOn) return;
        float x = textBox.Left + (text == "" ? 0 : TextRenderer.MeasureText(graphics, text, font, Size.Empty, TextFormatFlags.NoPadding).Width);
        using (var pen = new Pen(Theme.Text, DpiScale))
            graphics.DrawLine(pen, x, field.Top + 7 * DpiScale, x, field.Bottom - 7 * DpiScale);
    }

    // A line in the accent where the dragged row would go.
    void DrawDrop(Graphics graphics)
    {
        var part = Placed().Where(pair => pair.Key.Released == dropReleased).ToList();
        if (part.Count == 0) return;
        float y;
        var before = part.FirstOrDefault(pair => pair.Key == dropBefore);
        if (dropBefore != null && before.Key != null) y = before.Value.Top - RowGap * DpiScale / 2;
        else if (part[part.Count - 1].Key.Steps.Count == 0) y = part[0].Value.Top - RowGap * DpiScale / 2;
        else y = part[part.Count - 1].Value.Bottom + RowGap * DpiScale / 2;
        using (var pen = new Pen(Theme.Accent, 2 * DpiScale)) graphics.DrawLine(pen, 2 * DpiScale, y, RowsWidth - 2 * DpiScale, y);
    }

    // A part's title, clickable: its text with room around it, above its first row.
    RectangleF TitleBox(Row row, RectangleF box, Graphics graphics)
    {
        float width = TextRenderer.MeasureText(graphics, row.Title, Ui.Get(8.25f, Ui.Semibold), Size.Empty, TextFormatFlags.NoPadding).Width;
        return new RectangleF(0, box.Top - (TitleHeight - 3) * DpiScale, width + 12 * DpiScale, (TitleHeight - 6) * DpiScale);
    }

    // The row and part at a point.
    Part Hit(Point point, out Row row)
    {
        row = null;
        // While recording a click on the steps is recorded: nothing in them is lit or clicked.
        if (capturing == CaptureMode.Record) return Part.None;
        using (var graphics = CreateGraphics())
            foreach (var pair in Placed())
            {
                if (pair.Key.Title != null && PartPicked != null && TitleBox(pair.Key, pair.Value, graphics).Contains(point))
                {
                    row = pair.Key;
                    return Part.Title;
                }
                if (!pair.Value.Contains(point) || pair.Key.Steps.Count == 0) continue;
                row = pair.Key;
                if (RemoveBox(pair.Value).Contains(point)) return Part.Remove;
                if (GripBox(pair.Value).Contains(point)) return Part.Grip;
                if ((IsAction(row) || IsDelay(row)) && EditBox(row, pair.Value, graphics).Contains(point)) return Part.Edit;
                return Part.None;
            }
        return Part.None;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (bar.MouseMove(e)) return;
        if (pressedRow != null && e.Button == MouseButtons.Left)
        {
            if (!dragging && Math.Abs(e.Y - pressedAt.Y) < 4 * DpiScale) return;
            dragging = true;
            Cursor = Cursors.SizeAll;
            FindDrop(e.Y);
            Invalidate();
            return;
        }
        Row row;
        var part = Hit(e.Location, out row);
        if (row == hovered && part == hoveredPart) return;
        hovered = row;
        hoveredPart = part;
        Cursor = part == Part.Grip ? Cursors.SizeAll : part == Part.None ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = null;
        hoveredPart = Part.None;
        bar.MouseLeave();
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (bar.MouseDown(e)) return;
        if (capturing == CaptureMode.Record) { Focus(); RecordClick(e.Button, true); return; }
        if (capturing == CaptureMode.Replace && ButtonBit(e.Button) != 0)
        {
            Replace(HeldModifiers(), new byte[] { 0x41, 0x00, (byte)ButtonBit(e.Button) });
            return;
        }
        EndEdit();
        Focus();
        if (PartPicked != null && e.Button == MouseButtons.Left)
        {
            bool released = false;
            foreach (var pair in Placed())
                if (pair.Value.Top - (pair.Key.Title != null ? TitleHeight * DpiScale : 0) <= e.Y) released = pair.Key.Released;
            PartPicked(released);
        }
        Row row;
        var part = Hit(e.Location, out row);
        if (row == null) return;
        if (part == Part.Remove) { if (Removed != null) Removed(row.Steps); return; }
        if (part == Part.Grip && e.Button == MouseButtons.Left) { pressedRow = row; pressedAt = e.Location; return; }
        if (part != Part.Edit) return;
        if (IsAction(row))
        {
            Capturing = CaptureMode.Replace;
            replacing = row;
            if (CaptureEnded != null) CaptureEnded();
            Invalidate();
            return;
        }
        editing = row.Steps[0];
        PlaceDelayEditor();
        delayEditor.Box.Text = (editing[1] << 8 | editing[2]).ToString();
        delayEditor.Visible = true;
        delayEditor.Box.Focus();
        delayEditor.Box.SelectAll();
    }

    // The delay's field in its value's place, as wide as a key's (EditBox while replacing); again whenever the steps scroll.
    void PlaceDelayEditor()
    {
        if (editing == null) return;
        foreach (var pair in Placed().Where(placed => placed.Key.Steps.Count > 0 && placed.Key.Steps[0] == editing))
        {
            int height = (int)((RowHeight - 6) * DpiScale);
            var bounds = new Rectangle((int)(52 * DpiScale), (int)(pair.Value.Top + (pair.Value.Height - height) / 2), (int)(200 * DpiScale), height);
            if (delayEditor.Bounds != bounds) delayEditor.Bounds = bounds;
        }
    }

    // A drag cut off (Alt+Tab, a popup) drops nothing.
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;
        pressedRow = null;
        dragging = false;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (bar.MouseUp()) return;
        if (capturing == CaptureMode.Record) RecordClick(e.Button, false);
        var moved = dragging ? pressedRow : null;
        pressedRow = null;
        dragging = false;
        Invalidate();
        if (moved == null || dropBefore == moved || Moved == null) return;
        Moved(moved.Steps, dropReleased, dropBefore == null ? null : dropBefore.Steps[0]);
    }

    // Where a row dragged to y goes: the part y is in (ON RELEASE from its title down), before the first row of it whose middle is
    // below y, or at its end.
    void FindDrop(int y)
    {
        var placed = Placed().ToList();
        var firstReleased = placed.FirstOrDefault(pair => pair.Key.Released);
        dropReleased = firstReleased.Key != null && y >= firstReleased.Value.Top - TitleHeight * DpiScale;
        dropBefore = placed.Where(pair => pair.Key.Released == dropReleased && pair.Key.Steps.Count > 0)
            .Select(pair => pair.Key == pressedRow || pair.Value.Top + pair.Value.Height / 2 <= y ? null : pair.Key)
            .FirstOrDefault(row => row != null);
    }

    // The bit of a mouse button in steps 41 and 42: left, right, middle, back, forward.
    static int ButtonBit(MouseButtons button)
    {
        switch (button)
        {
            case MouseButtons.Left: return 0x01;
            case MouseButtons.Right: return 0x02;
            case MouseButtons.Middle: return 0x04;
            case MouseButtons.XButton1: return 0x08;
            case MouseButtons.XButton2: return 0x10;
        }
        return 0;
    }

    void RecordClick(MouseButtons button, bool down)
    {
        int bit = ButtonBit(button);
        if (bit == 0 || (down ? !heldButtons.Add(bit) : !heldButtons.Remove(bit))) return;
        Record(new byte[] { 0x41, 0x00, (byte)bit }, new byte[] { 0x42, 0x00, (byte)bit }, down);
    }

    // Ends a delay's edit, keeping what was typed, and a key's edit, as a click elsewhere does.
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
        delayEditor.Visible = false;
        Invalidate();
        // More than a step holds is its most, 65,535 ms (the field's Maximum).
        var milliseconds = delayEditor.Value;
        if (keep && milliseconds != null && DelayChanged != null) DelayChanged(step, milliseconds.Value);
    }

    // The part of a notch a precise wheel turned, not recorded yet.
    int wheelRest;

    // While recording the wheel is a step, 20 and its notches (positive up), as macro format 1 has it (docs/macros-plan.md).
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (capturing == CaptureMode.Record)
        {
            wheelRest += e.Delta;
            int notches = Math.Max(-127, Math.Min(127, wheelRest / 120));
            if (notches == 0) return;
            wheelRest -= notches * 120;
            var step = new byte[] { 0x20, (byte)(sbyte)notches };
            Record(step, step, true);
            return;
        }
        if (capturing == CaptureMode.Replace)
        {
            int notches = Math.Max(-127, Math.Min(127, e.Delta / 120));
            if (notches == 0) notches = Math.Sign(e.Delta);
            if (notches != 0) Replace(HeldModifiers(), new byte[] { 0x20, (byte)(sbyte)notches });
            return;
        }
        scroll = Math.Max(0, Math.Min(scroll - e.Delta / 120 * (int)((RowHeight + RowGap) * DpiScale), ContentHeight - Height));
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) { return capturing != CaptureMode.None || base.IsInputKey(keyData); }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        // Tab, the arrows, Esc and Alt's keys go to the recording, not to moving the focus, closing the view or the window's menu.
        return capturing == CaptureMode.None && base.ProcessCmdKey(ref message, keyData);
    }

    internal static int ModifierBit(Keys key)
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

    // Window's key events, when the hook couldn't be set (the catcher takes them all otherwise).
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (capturing == CaptureMode.None) { base.OnKeyDown(e); return; }
        e.Handled = e.SuppressKeyPress = true;
        CaughtDown(e.KeyCode);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (capturing == CaptureMode.None) { base.OnKeyUp(e); return; }
        e.Handled = true;
        CaughtUp(e.KeyCode);
    }

    void CaughtDown(Keys key)
    {
        if (capturing == CaptureMode.Replace)
        {
            int bit = ModifierBit(key);
            if (bit != 0) { replaceModifiers |= bit; Invalidate(); return; }
            int usage = Bindings.Usage(key);
            if (usage != 0) Replace(0, new byte[] { 0x43, (byte)HeldModifiers(), (byte)usage });
            return;
        }
        if (capturing != CaptureMode.Record || !held.Add(key)) return;
        Send(key, true);
    }

    void CaughtUp(Keys key)
    {
        // A modifier let go with no key pressed: the modifiers alone, as a key.
        if (capturing == CaptureMode.Replace && (replaceModifiers & ModifierBit(key)) != 0)
        {
            Replace(0, new byte[] { 0x43, (byte)HeldModifiers(), 0x00 });
            return;
        }
        if (capturing == CaptureMode.Record && held.Remove(key)) Send(key, false);
    }

    // While capturing, every key goes to the steps through a low-level hook, Windows' own shortcuts too (Win + R, Win alone, Alt + Tab),
    // which Windows would act on before the window saw them; Ctrl + Alt + Del never reaches one. The hook is posted to, and let go once
    // the keys held at the end are up, so Windows doesn't get their ups alone. Off while the steps don't have the focus (another app,
    // the tray, another field), so keys typed elsewhere are never taken; a capture ended (Stop, a replace done, Back, the screen
    // hidden or disposed) lets it go too.
    KeyCatcher catcher;

    void Catch(bool on)
    {
        if (on && catcher == null && IsHandleCreated)
            catcher = new KeyCatcher((key, extended) => Post(() => CaughtDown(key)), key => Post(() => CaughtUp(key)));
        else if (!on && catcher != null) { catcher.Finish(); catcher = null; }
    }

    void Post(Action action) { if (IsHandleCreated && !IsDisposed) BeginInvoke(action); }

    void Send(Keys key, bool down)
    {
        int bit = ModifierBit(key), usage = bit == 0 ? Bindings.Usage(key) : 0;
        if (bit == 0 && usage == 0) return;
        Record(new byte[] { 0x43, (byte)bit, (byte)usage }, new byte[] { 0x44, (byte)bit, (byte)usage }, down);
    }

    void Record(byte[] downStep, byte[] upStep, bool down)
    {
        long now = clock.ElapsedMilliseconds;
        int since = lastKey < 0 ? -1 : (int)(now - lastKey);
        lastKey = now;
        if (Captured != null) Captured(downStep, upStep, down, since);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (capturing == CaptureMode.Record) Catch(true);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        // Recording goes on (Stop takes the focus as it's pressed), without the hook until the steps have the focus again.
        if (capturing == CaptureMode.Record) Catch(false);
        if (capturing == CaptureMode.Replace && !delayEditor.Box.Focused)
        {
            Capturing = CaptureMode.None;
            if (CaptureEnded != null) CaptureEnded();
        }
    }
}

// Dim text after an icon, as wide as it needs: the bytes free and a macro's size, after the memory icon.
class IconText : Control
{
    public string Icon;

    public IconText()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
    }

    static Font TextFont { get { return Ui.Get(9f, Ui.Regular); } }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Width = Text == "" ? 0 : (int)(20 * Ui.DpiScale) + TextRenderer.MeasureText(Text, TextFont, Size.Empty, TextFormatFlags.NoPadding).Width + 2;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
        if (Text == "") return;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float icon = 14 * Ui.DpiScale;
        Icons.Draw(graphics, Icon, new RectangleF(0, (Height - icon) / 2, icon, icon), ForeColor);
        Ui.Draw(graphics, Text, TextFont, new RectangleF(icon + 6 * Ui.DpiScale, 0, Width, Height), ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

// Bind's list, in the steps' place: a row per button with what it does now, one picked at a time, marked until saved; rows as the
// steps' are, with the same scroll bar in the same margin.
class BindPanel : DrawnControl
{
    public class Row { public int Slot; public string Name, Now; public bool Off; }
    List<Row> rows = new List<Row>();
    int picked = -1, hovered = -1, focusedRow = -1, scroll;
    readonly ThinBar bar;
    public event Action<int> Picked;

    // As StepList's rows.
    const int RowHeight = 34, RowGap = 2, EndRoom = 8;

    public BindPanel()
    {
        Cursor = Cursors.Default;
        bar = new ThinBar(this, () => scroll, () => Content, ScrollTo) { Strip = StepList.BarRoom };
    }

    int Content { get { return (int)((2 * EndRoom + rows.Count * (RowHeight + RowGap)) * DpiScale); } }

    void ScrollTo(int to)
    {
        scroll = Math.Max(0, Math.Min(to, Content - Height));
        Invalidate();
    }

    protected override bool Clicks { get { return false; } }

    public void Show(List<Row> newRows, int pickedSlot)
    {
        rows = newRows;
        picked = pickedSlot;
        if (focusedRow >= rows.Count) focusedRow = -1;
        ScrollTo(scroll);
    }

    RectangleF RowBounds(int index)
    {
        return new RectangleF(0, (EndRoom + index * (RowHeight + RowGap)) * DpiScale - scroll, Width - StepList.BarRoom * DpiScale,
            RowHeight * DpiScale);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        var font = Ui.Get(9.75f, Ui.Regular);
        var small = Ui.Get(9f, Ui.Regular);
        float inset = 12 * DpiScale;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = RowBounds(i);
            if (row.Bottom < 0 || row.Top > Height) continue;
            bool on = rows[i].Slot == picked;
            bool lit = (i == hovered || (i == focusedRow && Focused)) && !rows[i].Off;
            Ui.Fill(graphics, new RectangleF(row.X + 0.5f, row.Y + 0.5f, row.Width - 1, row.Height - 1), 4 * DpiScale,
                on ? Theme.AccentBackground : lit ? Theme.Button : Theme.Card, on ? Theme.Accent : Theme.Border);
            float nowWidth = Math.Min(row.Width / 2, TextRenderer.MeasureText(graphics, rows[i].Now, small, Size.Empty, TextFormatFlags.NoPadding).Width + 4);
            Ui.Draw(graphics, rows[i].Now, small, new RectangleF(row.Right - inset - nowWidth, row.Top, nowWidth, row.Height), Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            Ui.Draw(graphics, rows[i].Name, font, new RectangleF(inset, row.Top, row.Width - nowWidth - 3 * inset, row.Height),
                rows[i].Off ? Theme.Dim : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        bar.Paint(graphics);
    }

    int RowAt(Point point)
    {
        for (int i = 0; i < rows.Count; i++) if (RowBounds(i).Contains(point)) return i;
        return -1;
    }

    void Pick(int index)
    {
        if (index < 0 || index >= rows.Count || rows[index].Off) return;
        if (Picked != null) Picked(rows[index].Slot == picked ? -1 : rows[index].Slot);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (bar.MouseDown(e)) return;
        if (e.Button == MouseButtons.Left) Pick(RowAt(e.Location));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (bar.MouseMove(e)) return;
        Hover(e.Location);
    }

    void Hover(Point point)
    {
        int index = RowAt(point);
        Cursor = index >= 0 && !rows[index].Off ? Cursors.Hand : Cursors.Default;
        if (index != hovered) { hovered = index; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); bar.MouseUp(); }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); bar.MouseLeave(); hovered = -1; Invalidate(); }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollTo(scroll - e.Delta / 120 * (int)((RowHeight + RowGap) * DpiScale));
        Hover(e.Location);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
        {
            int step = e.KeyCode == Keys.Down ? 1 : -1, index = focusedRow;
            do index += step; while (index >= 0 && index < rows.Count && rows[index].Off);
            if (index >= 0 && index < rows.Count)
            {
                focusedRow = index;
                // The row reached scrolled into view.
                var row = RowBounds(index);
                if (row.Top < 0) ScrollTo(scroll + (int)Math.Floor(row.Top));
                else if (row.Bottom > Height) ScrollTo(scroll + (int)Math.Ceiling(row.Bottom - Height));
            }
            Invalidate();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { Pick(focusedRow); e.Handled = true; }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}
