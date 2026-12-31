using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

class DrawnControl : Control
{
    protected bool hover, down, key;
    Timer anim;
    float from, to, now, litFrom, litTo, lit;
    DateTime start, litStart;
    int length;
    const int LitLength = 150;

    public DrawnControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected bool Pressed { get { return ((down && hover) || key) && Enabled; } }

    public void Press()
    {
        if (!Enabled || !Visible) throw new InvalidOperationException((AccessibleName ?? Text) + " can't be pressed now");
        OnClick(EventArgs.Empty);
    }
    protected virtual bool Clicks { get { return true; } }
    protected float Now { get { return now; } }
    // How hovered the control looks, 0 to 1, eased like Glide on controls whose FadesOnHover is true; on the others it jumps.
    protected float Lit { get { return lit; } }
    protected virtual bool FadesOnHover { get { return false; } }

    protected void SetValueWithoutAnimation(float value)
    {
        from = to = now = value;
        Invalidate();
    }

    protected void Glide(float value, int milliseconds)
    {
        if (!WindowHelpers.Animations || !Visible || !IsHandleCreated) { SetValueWithoutAnimation(value); return; }
        from = now;
        to = value;
        length = milliseconds;
        start = DateTime.UtcNow;
        Animate();
    }

    // Lit while hovered or pressed, so a slider dragged past its end stays lit.
    void Light()
    {
        float target = (hover || down) && Enabled ? 1 : 0;
        if (target == litTo) return;
        litTo = target;
        if (!FadesOnHover || !WindowHelpers.Animations || !Visible || !IsHandleCreated) { litFrom = lit = target; return; }
        litFrom = lit;
        litStart = DateTime.UtcNow;
        Animate();
    }

    void Animate()
    {
        if (anim == null)
        {
            anim = new Timer { Interval = 15 };
            anim.Tick += (s, e) => Step();
        }
        anim.Start();
    }

    void Step()
    {
        var time = DateTime.UtcNow;
        bool moving, fading;
        now = Ease(from, to, start, length, time, out moving);
        lit = Ease(litFrom, litTo, litStart, LitLength, time, out fading);
        if (!moving && !fading) anim.Stop();
        Invalidate();
    }

    static float Ease(float startValue, float endValue, DateTime startTime, int milliseconds, DateTime time, out bool running)
    {
        double progress = milliseconds <= 0 ? 1 : Math.Min(1, (time - startTime).TotalMilliseconds / milliseconds);
        running = progress < 1;
        return (float)(startValue + (endValue - startValue) * (1 - Math.Pow(1 - progress, 3)));
    }

    protected void DrawFocusRing(Graphics graphics, float radius, Color color)
    {
        if (!Focused || !ShowFocusCues || !Enabled) return;
        using (var pen = new Pen(color, 1.5f * DpiScale))
        using (var path = Ui.Round(new RectangleF(DpiScale, DpiScale, Width - 2 * DpiScale - 1, Height - 2 * DpiScale - 1), radius))
            graphics.DrawPath(pen, path);
    }

    protected void DrawFocusRing(Graphics graphics, float radius) { DrawFocusRing(graphics, radius, Theme.Text); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { down = true; Light(); Invalidate(); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (down) { down = false; Light(); Invalidate(); } base.OnMouseUp(e); }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (down) { down = false; Light(); Invalidate(); }
        base.OnMouseCaptureChanged(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool inside = ClientRectangle.Contains(e.Location);
        if (inside != hover) { hover = inside; Light(); Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { key = false; Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Clicks || !Enabled || (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter)) return;
        e.Handled = true;
        if (!key) { key = true; Invalidate(); }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (!key || (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter)) return;
        key = false;
        Invalidate();
        if (Enabled) OnClick(EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        if (!Clicks && (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)) return true;
        return base.IsInputKey(keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && anim != null) anim.Dispose();
        base.Dispose(disposing);
    }

    protected static float DpiScale { get { return Ui.DpiScale; } }
    protected Color Under { get { return Parent != null ? Parent.BackColor : Theme.Background; } }

    protected Graphics Begin(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Under);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        return graphics;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Light(); Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Light(); Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Light(); Invalidate(); base.OnEnabledChanged(e); }
    // Hidden under the pointer, a control may get no MouseLeave, and would show again lit.
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible && (hover || down)) { hover = down = false; Light(); }
        base.OnVisibleChanged(e);
    }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
}

// A device picture that moves: drawn again every 33 ms while it shows.
class MovingPicture : DrawnControl
{
    readonly Timer timer = new Timer { Interval = 33 };

    public MovingPicture()
    {
        // The window hidden to the tray doesn't raise VisibleChanged here; shown again, it does.
        timer.Tick += (s, e) => { if (!Visible) timer.Stop(); else if (Moves) Invalidate(); };
        VisibleChanged += (s, e) => Run();
        SizeChanged += (s, e) => Run();
    }

    protected virtual bool Moves { get { return true; } }

    // Not while Device pictures is off, which leaves the picture 0 high and still Visible.
    void Run() { timer.Enabled = Visible && Height > 0; }

    // A timer left running would keep the picture and its screen in memory. Last: closing raises VisibleChanged, which starts it.
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) timer.Dispose();
    }
}

class RoundedBox : Control
{
    public RoundedBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Ui.Style(this, () => BackColor = plain ? Theme.Background : Theme.Card);
    }

    bool plain;

    // Without fill or outline: a rows section (Rows.Section), its rows on the page.
    public bool Plain
    {
        get { return plain; }
        set { plain = value; BackColor = plain ? Theme.Background : Theme.Card; Invalidate(); }
    }

    // After the anchors have moved the controls inside: the Layout event comes before them (Rows fits the hints here).
    public event Action LaidOut;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (LaidOut != null) LaidOut();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (!plain) Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8 * Ui.DpiScale, Theme.Card, Theme.Border);
        base.OnPaint(e);
    }
}

// Danger: red, for the macro editor's Record.
enum ButtonStyle { Normal, Primary, Ghost, Solid, Danger }

class FlatButton : DrawnControl
{
    public ButtonStyle Style;
    public string Icon;
    public bool On;

    public FlatButton() { AccessibleRole = AccessibleRole.PushButton; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        Color fill, edge, fore;
        bool lit = Enabled && hover;
        if (Style == ButtonStyle.Primary || Style == ButtonStyle.Solid)
        {
            fill = edge = Pressed ? Ui.Mix(Theme.Accent, Color.Black, 0.18) : lit ? Ui.Mix(Theme.Accent, Theme.Text, 0.12) : Theme.Accent;
            fore = Theme.OnAccent;
        }
        else if (Style == ButtonStyle.Danger)
        {
            fill = edge = Pressed ? Ui.Mix(Theme.Error, Color.Black, 0.18) : lit ? Ui.Mix(Theme.Error, Theme.Text, 0.12) : Theme.Error;
            fore = Color.White;
        }
        else if (Style == ButtonStyle.Ghost)
        {
            fill = edge = Pressed ? Theme.ButtonPressed : On ? Theme.AccentBackground : lit ? Theme.Button : Under;
            fore = On || lit ? Theme.Text : Theme.Dim;
        }
        else { fill = Pressed ? Theme.ButtonPressed : lit ? Theme.ButtonHover : Theme.Button; edge = Theme.Border; fore = Theme.Text; }
        if (!Enabled) { fill = Ui.Mix(Under, fill, 0.5); edge = Ui.Mix(Under, edge, 0.5); fore = Ui.Mix(Under, fore, 0.45); }
        Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 6 * DpiScale, fill, edge);
        if (Style == ButtonStyle.Solid && On)
            using (var pen = new Pen(Theme.OnAccent, 1.5f * DpiScale))
            using (var path = Ui.Round(
                new RectangleF(2.5f * DpiScale, 2.5f * DpiScale, Width - 5 * DpiScale - 1, Height - 5 * DpiScale - 1), 4.5f * DpiScale))
                graphics.DrawPath(pen, path);
        DrawFocusRing(graphics, 6 * DpiScale);
        var font = Ui.Get(9.75f, Style == ButtonStyle.Primary || Style == ButtonStyle.Solid || Style == ButtonStyle.Danger ? Ui.Semibold : Ui.Regular);
        float icon = 16 * DpiScale;
        if (Text == "")
        {
            if (Icon != null) Icons.Draw(graphics, Icon, new RectangleF((Width - icon) / 2, (Height - icon) / 2, icon, icon), fore);
            return;
        }
        float textWidth = TextRenderer.MeasureText(graphics, Text, font, Size.Empty, TextFormatFlags.NoPadding).Width;
        float x = (Style == ButtonStyle.Ghost || Style == ButtonStyle.Solid) && Icon != null
            ? 10 * DpiScale
            : (Width - textWidth - (Icon != null ? icon + 8 * DpiScale : 0)) / 2;
        if (Icon != null)
        {
            Icons.Draw(graphics, Icon, new RectangleF(x, (Height - icon) / 2, icon, icon), fore);
            x += icon + 8 * DpiScale;
        }
        Ui.Draw(graphics, Text, font, new RectangleF(x, 0, Width - x - 4 * DpiScale, Height), fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

class SegmentedPicker : DrawnControl
{
    string[] items = new string[0];
    // Repainted when the labels change: with the same segment picked, a DPI stage's new value showed only once hovered.
    public string[] Items
    {
        get { return items; }
        set
        {
            var labels = value ?? new string[0];
            if (labels.SequenceEqual(items)) return;
            items = labels;
            Invalidate();
        }
    }
    public int[] Off = new int[0];
    public event Action<int> Picked;
    // The picked segment pressed again (or Enter or F2 on it); without a handler, Picked as for the others.
    public event Action<int> PickedAgain;
    // A right click on a segment, or the menu key for the picked one.
    public event Action<int> MenuAsked;
    // Pointing at the picked segment, where a second press does something.
    public string PickedTip;
    int index = -1, hot = -1, marked = -1;
    ToolTip tip;
    string tipText;

    // The segment with a small diamond before its label, -1 for none.
    public int Marked
    {
        get { return marked; }
        set { if (value == marked) return; marked = value; PlaceEditor(); Invalidate(); }
    }

    // The picked segment as a number box (BeginEdit). Typed has the text once it's entered or left, Stepped the up and down keys.
    public event Action<string> Typed;
    public event Action<int> Stepped;
    public event Action EditEnded;
    public bool Editing { get; private set; }
    TextBox editor;
    // The text ShowEdit set last: only another one is typed.
    string editShown;

    readonly Timer later = new Timer { Interval = 250 };

    public SegmentedPicker()
    {
        AccessibleRole = AccessibleRole.PageTabList;
        // A pick waiting on an arrow key is dropped if the picker is turned off meanwhile.
        later.Tick += (s, e) => { later.Stop(); if (Enabled && Picked != null) Picked(index); };
    }

    public int Index { get { return index; } set { if (value == index) return; index = value; SetValueWithoutAnimation(value); } }

    public void Pick(int i)
    {
        if (!Enabled || !Visible || Off.Contains(i)) throw new InvalidOperationException(AccessibleName + " can't be changed now");
        PickOrAgain(i);
    }

    // A right click on segment i, as the traces make one.
    public void AskMenu(int i)
    {
        if (!Enabled || !Visible || MenuAsked == null) throw new InvalidOperationException(AccessibleName + " has no menu now");
        MenuAsked(i);
    }

    void PickOrAgain(int i)
    {
        if (i == index && PickedAgain != null) { PickedAgain(i); return; }
        Slide(i);
        if (Picked != null) Picked(i);
    }

    public Rectangle SegmentBounds(int i) { return Rectangle.Round(Cell(i)); }

    public void BeginEdit(string text)
    {
        if (editor == null)
        {
            editor = new TextBox { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center, MaxLength = 5, Visible = false };
            editor.AccessibleName = AccessibleName;
            Ui.Style(editor, () => { editor.BackColor = Theme.Background; editor.ForeColor = Theme.Text; });
            editor.KeyPress += (s, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar);
            editor.KeyDown += (s, e) =>
            {
                int step = e.KeyCode == Keys.Up ? 1 : e.KeyCode == Keys.Down ? -1 : 0;
                if (step == 0 && e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.Handled = e.SuppressKeyPress = true;
                if (step != 0) { CommitEdit(); if (Stepped != null) Stepped(step); }
                else EndEdit(e.KeyCode == Keys.Enter);
            };
            // Tab leaves the box: the edit ends, and the focus goes on from the picker.
            editor.PreviewKeyDown += (s, e) => { if (e.KeyCode == Keys.Tab) EndEdit(true); };
            editor.LostFocus += (s, e) => { if (!Disposing && !IsDisposed) CommitEdit(); };
            // In place of the box's own menu: the segment's.
            editor.ContextMenuStrip = new ContextMenuStrip();
            editor.ContextMenuStrip.Opening += (s, e) => { e.Cancel = true; if (MenuAsked != null) MenuAsked(index); };
            Controls.Add(editor);
        }
        Editing = true;
        ShowEdit(text);
        PlaceEditor();
        ShowTip();
        editor.Visible = true;
        editor.Focus();
        editor.SelectAll();
        Invalidate();
    }

    // The value now, unless it's the one shown already: a refresh leaves what's being typed.
    public void ShowEdit(string text)
    {
        if (!Editing || text == editShown) return;
        editShown = text;
        editor.Text = text;
    }

    void CommitEdit()
    {
        if (!Editing || editor.Text == editShown) return;
        string text = editor.Text;
        editShown = null;
        if (Typed != null) Typed(text);
    }

    public void EndEdit(bool commit)
    {
        if (!Editing) return;
        if (commit) CommitEdit();
        bool focused = editor.Focused;
        Editing = false;
        editShown = null;
        if (focused) Focus();
        editor.Visible = false;
        Invalidate();
        if (EditEnded != null) EditEnded();
    }

    void PlaceEditor()
    {
        if (!Editing || index < 0) return;
        var cell = Cell(index);
        int left = (int)((marked == index ? 14 : 4) * DpiScale);
        editor.Font = Ui.Get(9.4f, Ui.Semibold);
        editor.Width = (int)(cell.Width - left - 4 * DpiScale);
        editor.Location = new Point((int)cell.X + left, (Height - editor.Height) / 2);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); PlaceEditor(); }

    void ShowTip()
    {
        string text = PickedTip != null && Enabled && !Editing && hot >= 0 && hot == index ? PickedTip : null;
        if (text == tipText) return;
        tipText = text;
        if (tip == null) tip = new ToolTip();
        tip.SetToolTip(this, text);
    }

    protected override bool Clicks { get { return false; } }

    RectangleF Cell(float i)
    {
        float pad = 2 * DpiScale, cellWidth = (Width - 2 * pad - (Items.Length - 1) * pad) / Items.Length;
        return new RectangleF(pad + i * (cellWidth + pad), pad, cellWidth, Height - 2 * pad);
    }

    void Slide(int i)
    {
        if (i == index) return;
        // The box is on the segment left: its value goes to that one.
        EndEdit(true);
        bool had = index >= 0;
        index = i;
        if (had) Glide(i, 160); else SetValueWithoutAnimation(i);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || Items.Length == 0) return;
        if (index >= 0 && PickedAgain != null && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.F2))
        {
            e.Handled = e.SuppressKeyPress = true;
            // An arrow's pick still waiting comes first.
            if (later.Enabled) { later.Stop(); if (Picked != null) Picked(index); }
            PickedAgain(index);
            return;
        }
        if (index >= 0 && MenuAsked != null && (e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Shift)))
        {
            e.Handled = e.SuppressKeyPress = true;
            MenuAsked(index);
            return;
        }
        int step = e.KeyCode == Keys.Left || e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Right || e.KeyCode == Keys.Down ? 1 : 0;
        if (step == 0) return;
        e.Handled = true;
        int to = Math.Max(0, Math.Min(Items.Length - 1, index < 0 ? 0 : index + step));
        while (Off.Contains(to) && to + step >= 0 && to + step < Items.Length) to += step;
        if (to == index || Off.Contains(to)) return;
        Slide(to);
        later.Stop();
        later.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            later.Dispose();
            if (tip != null) tip.Dispose();
            if (editor != null) editor.ContextMenuStrip.Dispose();
        }
        base.Dispose(disposing);
    }

    int Hit(Point point)
    {
        for (int i = 0; i < Items.Length; i++) if (!Off.Contains(i) && Cell(i).Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hit = Hit(e.Location);
        if (hit != hot) { hot = hit; Invalidate(); }
        ShowTip();
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; ShowTip(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int hit = Hit(e.Location);
        if (!Enabled || hit < 0) return;
        if (e.Button == MouseButtons.Right && MenuAsked != null) { MenuAsked(hit); return; }
        if (e.Button != MouseButtons.Left) return;
        // A segment an arrow moved to and not picked yet is picked, not pressed again.
        bool waiting = later.Enabled;
        later.Stop();
        if (waiting && hit == index) { if (Picked != null) Picked(index); return; }
        PickOrAgain(hit);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 6 * DpiScale, Theme.Button, Theme.Border);
        if (hot >= 0 && hot != index && Enabled) Ui.Fill(graphics, Cell(hot), 4 * DpiScale, Theme.ButtonHover, Theme.ButtonHover);
        var fill = Enabled ? Theme.Accent : Ui.Mix(Theme.Button, Theme.Accent, 0.35);
        if (index >= 0 && index < Items.Length) Ui.Fill(graphics, Cell(Now), 4 * DpiScale, Editing ? Theme.Background : fill, fill);
        DrawFocusRing(graphics, 6 * DpiScale);
        for (int i = 0; i < Items.Length; i++)
        {
            var cell = Cell(i);
            bool lit = Math.Abs(Now - i) < 0.5f && index >= 0;
            Color fore = lit ? Theme.OnAccent : Theme.Text;
            if (!Enabled || Off.Contains(i)) fore = Ui.Mix(lit ? fill : Theme.Button, fore, lit ? 0.7 : 0.45);
            bool edited = Editing && i == index;
            var font = Ui.Get(9.4f, lit ? Ui.Semibold : Ui.Regular);
            if (i == marked)
            {
                float half = 4 * DpiScale, gap = 5 * DpiScale, middle = Height / 2f;
                float textWidth = TextRenderer.MeasureText(graphics, Items[i], font, Size.Empty, TextFormatFlags.NoPadding).Width;
                float x = edited ? cell.X + 6 * DpiScale : Math.Max(cell.X + 2 * DpiScale, cell.X + (cell.Width - textWidth - gap - 2 * half) / 2);
                using (var brush = new SolidBrush(edited ? Theme.Text : fore))
                    graphics.FillPolygon(brush, new[] { new PointF(x + half, middle - half), new PointF(x + 2 * half, middle),
                        new PointF(x + half, middle + half), new PointF(x, middle) });
                cell = new RectangleF(x + 2 * half + gap, cell.Y, cell.Right - x - 2 * half - gap, cell.Height);
            }
            if (edited) continue;
            Ui.Draw(graphics, Items[i], font, cell, fore,
                (i == marked ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}

// Calls released once the left button, pressed outside the areas, is let go: closing a row on the press would move what's under the
// pointer before its click ends. A press on the window's frame sends no release here, so it counts at once.
sealed class ReleasedOutside : IMessageFilter
{
    readonly Control[] inside;
    readonly Action released;
    bool pressed;

    public ReleasedOutside(Action onRelease, params Control[] areas) { released = onRelease; inside = areas; }

    public bool PreFilterMessage(ref Message message)
    {
        if (message.Msg == 0x201)
            pressed = !inside.Any(area => area.Visible && area.RectangleToScreen(area.ClientRectangle).Contains(Control.MousePosition));
        else if (message.Msg == 0xA1 || (message.Msg == 0x202 && pressed)) { pressed = false; released(); }
        return false;
    }
}

class Swatch : DrawnControl
{
    public Color? Fill;
    public bool On;
    // An empty square with a diagonal line: the colour is off.
    public bool Off;

    // RRGGBB, or null for off.
    public void Show(int? color)
    {
        Off = color == null;
        Fill = color == null ? (Color?)null : Theme.FromHex(color.Value);
        AccessibleDescription = color == null ? "Off" : color.Value.ToString("X6");
        Invalidate();
    }

    public Swatch() { AccessibleRole = AccessibleRole.PushButton; }

    protected override bool FadesOnHover { get { return true; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        double fade = Enabled ? 1 : 0.35;
        // Hovered, a fainter copy of the picked one's ring.
        double outline = On ? fade : 0.55 * Lit;
        if (outline > 0)
            using (var path = Ui.Round(new RectangleF(DpiScale, DpiScale, Width - 2 * DpiScale, Height - 2 * DpiScale), 7 * DpiScale))
            using (var pen = new Pen(Ui.Mix(Under, Theme.Text, outline), 2 * DpiScale))
                graphics.DrawPath(pen, path);
        float inset = Pressed ? 5 * DpiScale : 4 * DpiScale;
        // At x.5, the middle of the edge pixels, as Ui.Fill expects.
        var box = new RectangleF(inset + 0.5f, inset + 0.5f, Width - 2 * inset - 1, Height - 2 * inset - 1);
        var fill = Fill ?? (Pressed ? Theme.ButtonPressed : Ui.Mix(Theme.Button, Theme.ButtonHover, Lit));
        bool ring = Focused && ShowFocusCues && Enabled;
        Ui.Fill(graphics, box, 4 * DpiScale, Ui.Mix(Under, fill, fade), ring ? Theme.Text : Ui.Mix(Under, Theme.Border, fade));
        if (Off)
            using (var pen = new Pen(Ui.Mix(Under, Theme.Dim, fade), 1.5f * DpiScale))
                graphics.DrawLine(pen, box.Left + 3 * DpiScale, box.Bottom - 3 * DpiScale, box.Right - 3 * DpiScale, box.Top + 3 * DpiScale);
        else if (Fill == null)
            Icons.Draw(graphics, "plus",
                new RectangleF(Width / 2f - 7 * DpiScale, Height / 2f - 7 * DpiScale, 14 * DpiScale, 14 * DpiScale),
                Ui.Mix(Under, Theme.Dim, fade));
    }
}

class Toggle : DrawnControl
{
    bool on;
    Control follower;
    public event Action Changed;

    public Toggle()
    {
        AccessibleRole = AccessibleRole.CheckButton;
        SetStyle(ControlStyles.StandardDoubleClick, false);
    }

    public void Follow(Control label)
    {
        follower = label;
        label.Click += (s, e) => { if (Enabled) OnClick(EventArgs.Empty); };
        label.DoubleClick += (s, e) => { if (Enabled) OnClick(EventArgs.Empty); };
    }

    public bool Checked { get { return on; } set { on = value; SetValueWithoutAnimation(value ? 1 : 0); } }

    protected override bool FadesOnHover { get { return true; } }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        on = !on;
        Glide(on ? 1 : 0, 140);
        if (Changed != null) Changed();
    }

    // The label fades with the switch. Checked at each paint too, since a theme change sets the label's colour back.
    void FadeLabel()
    {
        if (follower == null) return;
        var color = Enabled ? Theme.Text : Ui.Off;
        if (follower.ForeColor != color) follower.ForeColor = color;
    }

    protected override void OnEnabledChanged(EventArgs e) { FadeLabel(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        FadeLabel();
        var graphics = Begin(e);
        var box = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float position = Now;
        float faded = Enabled ? 0 : 0.6f;
        // Hovered, the track tints as a button does: Button to ButtonHover off, the accent toward the text on (FlatButton).
        var accent = Ui.Mix(Theme.Accent, Theme.Text, 0.12 * Lit);
        Ui.Fill(graphics, box, box.Height / 2,
            Ui.Mix(Ui.Mix(Ui.Mix(Theme.Button, Theme.ButtonHover, Lit), accent, position), Under, faded),
            Ui.Mix(Ui.Mix(Theme.Border, accent, position), Under, faded));
        DrawFocusRing(graphics, box.Height / 2);
        float knob = Height - 8 * DpiScale;
        float stretch = Pressed ? 4 * DpiScale : 0;
        using (var brush = new SolidBrush(Ui.Mix(Ui.Mix(Theme.Dim, Theme.OnAccent, position), Under, faded)))
        using (var path = Ui.Round(
            new RectangleF(4 * DpiScale + position * (Width - 8 * DpiScale - knob - stretch), 4 * DpiScale, knob + stretch, knob),
            knob / 2))
            graphics.FillPath(brush, path);
    }
}

class Dropdown : DrawnControl
{
    public readonly List<string> Items = new List<string>();
    // Items listed but greyed out.
    public int[] Off = new int[0];
    // A small tag after an item's name (Live, for the effects G-Lite draws itself), or null.
    public Func<int, string> Badge;
    public event Action<int> Picked;
    public Func<string, string> Label;
    // An item's submenu, or null: the item then opens it instead of being picked.
    public Func<int, ToolStripItem[]> SubItems;
    int index = -1;

    public Dropdown() { AccessibleRole = AccessibleRole.ComboBox; }

    public int Index
    {
        get { return index; }
        set { index = value; Text = value >= 0 && value < Items.Count ? Items[value] : ""; }
    }

    public void Pick(int i)
    {
        if (!Enabled || !Visible || Off.Contains(i)) throw new InvalidOperationException(AccessibleName + " can't be changed now");
        Index = i;
        if (Picked != null) Picked(i);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Enabled || Items.Count == 0) return;
        var menu = new ContextMenuStrip
        {
            Renderer = Ui.Menus, Font = Ui.Get(9.75f, Ui.Regular), ShowImageMargin = false, ShowCheckMargin = false
        };
        menu.BackColor = Theme.Card;
        menu.ForeColor = Theme.Text;
        for (int i = 0; i < Items.Count; i++)
        {
            int picked = i;
            var item = new DropdownItem(Label != null ? Label(Items[i]) : Items[i])
            {
                Current = i == index, Enabled = !Off.Contains(i), Badge = Badge != null ? Badge(i) : null
            };
            var subItems = SubItems != null && item.Enabled ? SubItems(i) : null;
            if (subItems != null)
            {
                var submenu = (ToolStripDropDownMenu)item.DropDown;
                submenu.Renderer = Ui.Menus;
                submenu.ShowImageMargin = false;
                submenu.BackColor = Theme.Card;
                submenu.ForeColor = Theme.Text;
                submenu.Font = menu.Font;
                item.DropDownItems.AddRange(subItems);
                // To the left when the right would leave this screen (a window full screen beside a second one).
                var owner = item;
                item.DropDownOpening += (s, args) =>
                {
                    var area = System.Windows.Forms.Screen.FromControl(menu).WorkingArea;
                    owner.DropDownDirection = menu.Bounds.Right + owner.DropDown.GetPreferredSize(Size.Empty).Width > area.Right
                        ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right;
                };
            }
            else item.Click += (s, args) => { Index = picked; if (Picked != null) Picked(picked); };
            menu.Items.Add(item);
        }
        menu.MinimumSize = new Size(Width, 0);
        // Rows as wide as the menu, so the picked row's fill and the badges reach its right end; they'd stop at the longest name.
        int rowWidth = Math.Max(Width, menu.Items.Cast<ToolStripItem>().Max(item => item.Width)) - 2;
        foreach (ToolStripItem item in menu.Items)
        {
            int rowHeight = item.Height;
            item.AutoSize = false;
            item.Size = new Size(rowWidth, rowHeight);
        }
        menu.Closed += (s, args) => BeginInvoke((Action)menu.Dispose);
        menu.Show(this, new Point(0, Height + (int)(2 * DpiScale)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        Color fore = Enabled ? Theme.Text : Ui.Mix(Theme.Button, Theme.Text, 0.45);
        Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 6 * DpiScale,
            Pressed ? Theme.ButtonPressed : Enabled && hover ? Theme.ButtonHover : Theme.Button, Theme.Border);
        DrawFocusRing(graphics, 6 * DpiScale);
        var font = Ui.Get(9.75f, Ui.Regular);
        float left = 10 * DpiScale, textWidth = Width - 38 * DpiScale;
        string badge = Badge != null && index >= 0 && index < Items.Count ? Badge(index) : null;
        if (badge != null)
        {
            // Small and dim before the chevron, as the menu's rows draw it (DropdownItem).
            var badgeFont = Ui.Get(7.5f, Ui.Regular);
            float badgeWidth = TextRenderer.MeasureText(graphics, badge, badgeFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            var badgeArea = new RectangleF(left + textWidth - badgeWidth, 0, badgeWidth, Height);
            Ui.Draw(graphics, badge, badgeFont, badgeArea, Enabled ? Theme.Dim : fore, TextFormatFlags.VerticalCenter);
            textWidth -= badgeWidth + 6 * DpiScale;
        }
        Ui.Draw(graphics, Text, font, new RectangleF(left, 0, textWidth, Height), fore, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        Icons.Draw(graphics, "chevron",
            new RectangleF(Width - 26 * DpiScale, (Height - 16 * DpiScale) / 2, 16 * DpiScale, 16 * DpiScale), Enabled ? Theme.Dim : fore);
    }
}

// A Dropdown's row: the picked one is filled with the accent instead of a check mark, and its badge (Live) is drawn small and dim
// at the row's right end (MenuRenderer).
class DropdownItem : ToolStripMenuItem
{
    public bool Current;
    public string Badge;

    public DropdownItem(string text) : base(text) { }

    public void DrawBadge(Graphics graphics)
    {
        if (Badge == null) return;
        float scale = Owner != null ? Owner.DeviceDpi / 96f : 1;
        var font = Ui.Get(7.5f, Ui.Regular);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var size = TextRenderer.MeasureText(graphics, Badge, font, Size.Empty, flags);
        var color = Current ? Ui.Mix(Theme.Accent, Theme.OnAccent, 0.7) : Theme.Dim;
        TextRenderer.DrawText(graphics, Badge, font, new Point(Width - size.Width - (int)(10 * scale), (Height - size.Height) / 2), color, flags);
    }
}

class TextField : DrawnControl
{
    public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None };
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr showFocused, string text);
    string placeholder;
    // Grey text in the empty box (EM_SETCUEBANNER), as the search box's "Search".
    public string Placeholder
    {
        get { return placeholder; }
        set
        {
            placeholder = value;
            if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, IntPtr.Zero, value);
            else Box.HandleCreated += (s, e) => SendMessage(Box.Handle, 0x1501, IntPtr.Zero, placeholder);
        }
    }

    public TextField()
    {
        Cursor = Cursors.IBeam;
        TabStop = false;
        Controls.Add(Box);
        Ui.Style(Box, () => { Box.BackColor = Theme.Button; Box.ForeColor = Theme.Text; });
        Box.GotFocus += (s, e) => Invalidate();
        Box.LostFocus += (s, e) => Invalidate();
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); Box.Focus(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Box.Font = Ui.Get(9.75f, Ui.Regular);
        Box.Width = Width - (int)(20 * DpiScale);
        Box.Location = new Point((int)(10 * DpiScale), (Height - Box.Height) / 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 6 * DpiScale,
            Theme.Button, Box.Focused ? Theme.Accent : Theme.Border);
    }
}

// A whole number from Minimum to Maximum: only 0 to 9 typed or pasted; Up and Down, and the wheel over it, add or take 1.
class NumberField : TextField
{
    public int Minimum, Maximum = int.MaxValue;

    public NumberField()
    {
        Box.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && (e.KeyChar < '0' || e.KeyChar > '9')) e.Handled = true; };
        Box.TextChanged += (s, e) =>
        {
            string digits = new string(Box.Text.Where(character => character >= '0' && character <= '9').ToArray());
            if (digits == Box.Text) return;
            int caret = Math.Min(Box.SelectionStart, digits.Length);
            Box.Text = digits;
            Box.SelectionStart = caret;
        };
        Box.KeyDown += (s, e) =>
        {
            int by = e.KeyCode == Keys.Up ? 1 : e.KeyCode == Keys.Down ? -1 : 0;
            if (by == 0) return;
            e.Handled = e.SuppressKeyPress = true;
            Step(by);
        };
        // Handled, so the wheel doesn't also scroll what the field is in.
        Box.MouseWheel += (s, e) =>
        {
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
            Step(Math.Sign(e.Delta));
        };
    }

    // The number typed, within the limits (past Maximum, Maximum); null when empty.
    public int? Value
    {
        get
        {
            if (Box.Text == "") return null;
            long typed;
            return !long.TryParse(Box.Text, out typed) ? Maximum : (int)Math.Max(Minimum, Math.Min(typed, Maximum));
        }
    }

    void Step(int by)
    {
        int now = Value ?? Minimum;
        Box.Text = Math.Max(Minimum, Math.Min(Maximum, (long)now + by)).ToString();
        Box.SelectionStart = Box.Text.Length;
    }
}

class Slider : DrawnControl
{
    public int Max = 100, Value, Step = 5;
    // The only values the slider takes, in order, unmarked (ticks under the track were dropped); null for any.
    public int[] Stops;
    // Off, drawn at 0, for a row whose setting doesn't apply and whose value is blank (Rows.Slider); a read-only slider shows its value.
    public bool ZeroWhenOff;
    public event EventHandler Changed;
    // The left button let go after a drag (or the drag cut off): a setting the device feels while it's dragged, as a mouse's DPI under
    // the hand that moves it, is sent then (Dragging says Changed came from a drag).
    public event EventHandler Released;
    public bool Dragging { get; private set; }
    int wheel, grab;

    protected override bool Clicks { get { return false; } }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData == Keys.PageUp || keyData == Keys.PageDown || keyData == Keys.Home || keyData == Keys.End
            || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled) return;
        int value;
        switch (e.KeyCode)
        {
            case Keys.Left: case Keys.Down: value = Stops != null ? Next(-1) : Value - 1; break;
            case Keys.Right: case Keys.Up: value = Stops != null ? Next(1) : Value + 1; break;
            case Keys.PageDown: value = Stops != null ? Next(-1) : Value - 10; break;
            case Keys.PageUp: value = Stops != null ? Next(1) : Value + 10; break;
            case Keys.Home: value = 0; break;
            case Keys.End: value = Max; break;
            default: return;
        }
        e.Handled = true;
        SetValue(value);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        // Only once picked (clicked or tabbed to), as Windows' own sliders: otherwise the wheel scrolls the screen it's on, and a
        // slider passing under the pointer would change, and send its value.
        if (!Enabled || !Focused) return;
        var handled = e as HandledMouseEventArgs;
        if (handled != null) handled.Handled = true;
        wheel += e.Delta;
        int notches = wheel / 120;
        if (notches == 0) return;
        wheel -= notches * 120;
        SetValue(Stops != null ? Next(Math.Sign(notches)) : Value + notches * Step);
    }

    int Next(int direction)
    {
        int at = Array.IndexOf(Stops, Nearest(Value));
        return Stops[Math.Max(0, Math.Min(Stops.Length - 1, at + direction))];
    }

    int Nearest(int value)
    {
        int best = Stops[0];
        foreach (int stop in Stops) if (Math.Abs(stop - value) < Math.Abs(best - value)) best = stop;
        return best;
    }

    public void SetValue(int value)
    {
        value = Math.Max(0, Math.Min(Max, value));
        if (Stops != null && Stops.Length > 0) value = Nearest(value);
        if (value == Value) return;
        Value = value;
        Invalidate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    protected override bool FadesOnHover { get { return true; } }

    // The thumb's centre stops 11 px from each end, so its hover halo (4 px around its 7 px radius) isn't cut off by the control.
    static float Travel { get { return 11 * DpiScale; } }

    float X(int value) { return Travel + (float)((long)value * (Width - 2 * Travel) / Max); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        var color = Enabled ? Theme.Accent : Theme.Border;
        float mid = Height / 2f;
        int shown = Enabled || !ZeroWhenOff ? Value : 0;
        using (var track = new SolidBrush(Theme.Track))
            graphics.FillRectangle(track, 7 * DpiScale, mid - 2 * DpiScale, Width - 14 * DpiScale, 4 * DpiScale);
        using (var brush = new SolidBrush(color))
        {
            graphics.FillRectangle(brush, 7 * DpiScale, mid - 2 * DpiScale, X(shown) - 7 * DpiScale, 4 * DpiScale);
            if (Lit > 0)
            {
                float halo = (7 + 4 * Lit) * DpiScale;
                using (var glow = new SolidBrush(Color.FromArgb(64, color)))
                    graphics.FillEllipse(glow, X(shown) - halo, mid - halo, 2 * halo, 2 * halo);
            }
            graphics.FillEllipse(brush, X(shown) - 7 * DpiScale, mid - 7 * DpiScale, 14 * DpiScale, 14 * DpiScale);
        }
        if (Focused && ShowFocusCues && Enabled)
            using (var pen = new Pen(Theme.Text, 2 * DpiScale))
                graphics.DrawEllipse(pen, X(Value) - 6 * DpiScale, mid - 6 * DpiScale, 12 * DpiScale, 12 * DpiScale);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        float at = X(Value);
        grab = Math.Abs(e.X - at) <= 9 * DpiScale ? (int)(e.X - at) : 0;
        Dragging = true;
        Set(e.X - grab);
    }

    // Only within a drag: once another button's release ended it, moves with the left button down would change the value outside one.
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left && Dragging) Set(e.X - grab);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Release();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        Release();
    }

    void Release()
    {
        if (!Dragging) return;
        Dragging = false;
        if (Released != null) Released(this, EventArgs.Empty);
    }

    void Set(int pixelX)
    {
        if (Max > 0) SetValue((int)Math.Round((pixelX - Travel) * Max / (Width - 2 * Travel)));
    }
}

// A view whose content can be taller than it. The content goes on Sheet, which scrolls with the mouse wheel, easing to where the
// wheel points; a thin bar at the right shows where the view is when there's more than fits (ShowBar; the device list has none),
// its thumb drags, and a click beside it jumps there. Fit says how tall the content is. Wheel turns over the content reach the
// panel through the parent chain (Windows passes an unhandled WM_MOUSEWHEEL up), except over a focused Slider, which takes them.
// Scrolling moves Sheet alone, so Windows copies what's on it in one go and paints only the strip that comes into view: moving each
// control, and repainting it, was slow with a whole page on it.
class ScrollPanel : Control
{
    int offset, content, target;
    readonly Timer glide = new Timer { Interval = 15 };
    public bool ShowBar = true;
    // Room above the sheet, in pixels, that scrolls away with it (under a device screen's header line).
    public int TopPadding;
    public readonly Control Sheet = new Control();
    readonly ThinBar bar;
    bool scaling;

    public ScrollPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        glide.Tick += (s, e) => Glide();
        Controls.Add(Sheet);
        Sheet.ControlAdded += (s, e) => WatchFocus(e.Control);
        bar = new ThinBar(this, () => offset, () => content, ScrollTo);
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        Sheet.BackColor = BackColor;
    }

    // The bar's strip at the right stays the panel's, out of the sheet: BarWidth at 100%.
    public const int BarWidth = 14;
    int SheetWidth { get { return ShowBar ? Width - (int)Math.Round(BarWidth * Ui.DpiScale) : Width; } }

    // content counts the padding; the sheet starts below it.
    void FitSheet() { Sheet.Bounds = new Rectangle(0, TopPadding - offset, SheetWidth, Math.Max(content - TopPadding, Height)); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) glide.Dispose();
        base.Dispose(disposing);
    }

    public int Offset { get { return offset; } }

    // The height Fit was given, scaled with the panel since.
    public int ContentHeight { get { return content - TopPadding; } }

    public void Fit(int height)
    {
        content = height + TopPadding;
        FitSheet();
        ScrollTo(offset);
        // The bar comes, goes or changes with the content: without this it stayed as it was until something else painted the panel.
        if (ShowBar) Invalidate();
    }

    // item is on the sheet, at any depth.
    public void Reveal(Control item)
    {
        var area = item.Bounds;
        for (var parent = item.Parent; parent != null && parent != Sheet; parent = parent.Parent) area.Offset(parent.Location);
        Reveal(area);
    }

    // area is in the sheet's coordinates; the view moves only as far as it takes.
    void Reveal(Rectangle area)
    {
        area.Offset(0, TopPadding);
        if (area.Top < offset) ScrollTo(area.Top);
        else if (area.Bottom > offset + Height) ScrollTo(area.Bottom - Height);
    }

    // Each control on the sheet, at any depth, scrolls into view when it gets focus (a click or Tab): the control itself, not the box
    // it's in, since a box taller than the view made the first click in it scroll, under a press that then dragged what it was on
    // (a zone of the Screen effect); and Tab moves between controls inside one box.
    void WatchFocus(Control control)
    {
        control.GotFocus += (s, e) => Reveal(Sheet.RectangleToClient(control.RectangleToScreen(control.ClientRectangle)));
        control.ControlAdded += (s, e) => WatchFocus(e.Control);
        foreach (Control child in control.Controls) WatchFocus(child);
    }

    void Wheel(int delta)
    {
        target = Clamp(target - delta * (int)Math.Round(50 * Ui.DpiScale) / 120);
        if (target != offset) glide.Start();
    }

    void Glide()
    {
        int gap = target - offset;
        if (gap == 0) { glide.Stop(); return; }
        int step = (int)Math.Round(gap * 0.25);
        if (step == 0) step = Math.Sign(gap);
        Shift(offset + step);
    }

    int Clamp(int to) { return Math.Max(0, Math.Min(to, content - Height)); }

    protected override void OnMouseWheel(MouseEventArgs e) { Wheel(e.Delta); base.OnMouseWheel(e); }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (scaling) return;
        FitSheet();
        ScrollTo(offset);
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        offset = (int)Math.Round(offset * factor.Height);
        target = (int)Math.Round(target * factor.Height);
        content = (int)Math.Round(content * factor.Height);
        TopPadding = (int)Math.Round(TopPadding * factor.Height);
        // The sheet is scaled after this with the panel's other children: sized here too, at the old scale's bar width, it would
        // be scaled twice.
        scaling = true;
        base.ScaleControl(factor, specified);
        scaling = false;
    }

    void ScrollTo(int to)
    {
        glide.Stop();
        target = Clamp(to);
        Shift(target);
    }

    void Shift(int to)
    {
        to = Clamp(to);
        if (to == offset) return;
        offset = to;
        Sheet.Top = TopPadding - offset;
        if (ShowBar) Invalidate();
    }

    // A press on the bar is the bar's, not the panel's MouseDown.
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (!ShowBar || !bar.MouseDown(e)) base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (ShowBar) bar.MouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bar.MouseUp();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        bar.MouseLeave();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (ShowBar) bar.Paint(e.Graphics);
    }
}

// The thin scroll bar of the views that scroll what's in them (ScrollPanel, the macros' list and steps): a thumb in a strip at the
// owner's right (Strip, at 100%), shown when the content is taller than the owner, lit under the pointer and while dragged; a press
// beside the thumb jumps there. The owner keeps its offset, passes the bar its mouse events and paints it.
class ThinBar
{
    readonly Control owner;
    readonly Func<int> offset, content;
    readonly Action<int> scrollTo;
    public int Strip = 14;
    // A drag: the pointer's height and the offset when it started, -1 when there's none.
    int grabbedAt = -1, grabbedOffset;
    bool over;

    public ThinBar(Control owner, Func<int> offset, Func<int> content, Action<int> scrollTo)
    {
        this.owner = owner;
        this.offset = offset;
        this.content = content;
        this.scrollTo = scrollTo;
    }

    public bool Shown { get { return content() > owner.Height; } }

    // The strip in pixels: wider than the thumb, so it's easy to grab.
    public int Width { get { return (int)Math.Round(Strip * Ui.DpiScale); } }

    bool On(Point point) { return Shown && point.X >= owner.Width - Width; }

    // The thumb's top and height, and how far it can move.
    void Thumb(out float top, out float height, out float travel)
    {
        int view = owner.Height, total = content();
        float margin = 6 * Ui.DpiScale, track = view - 2 * margin;
        height = Math.Max(24 * Ui.DpiScale, track * view / total);
        travel = track - height;
        top = margin + travel * offset() / (total - view);
    }

    // True when the press is the bar's.
    public bool MouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !On(e.Location)) return false;
        float top, height, travel;
        Thumb(out top, out height, out travel);
        if ((e.Y < top || e.Y > top + height) && travel > 0)
            scrollTo((int)Math.Round((e.Y - 6 * Ui.DpiScale - height / 2) * (content() - owner.Height) / travel));
        grabbedAt = e.Y;
        grabbedOffset = offset();
        owner.Invalidate();
        return true;
    }

    // True while the thumb is dragged: the move is the bar's.
    public bool MouseMove(MouseEventArgs e)
    {
        if (grabbedAt >= 0)
        {
            float top, height, travel;
            Thumb(out top, out height, out travel);
            if (travel > 0) scrollTo(grabbedOffset + (int)Math.Round((e.Y - grabbedAt) * (content() - owner.Height) / travel));
            // Moves keep coming while dragging, and Windows paints only when none is waiting: what scrolls into view would stay blank
            // until the drag stops.
            WindowHelpers.PaintPending(owner);
            return true;
        }
        bool nowOver = On(e.Location);
        if (nowOver != over) { over = nowOver; owner.Invalidate(); }
        return false;
    }

    // True when it ends a drag.
    public bool MouseUp()
    {
        if (grabbedAt < 0) return false;
        grabbedAt = -1;
        owner.Invalidate();
        return true;
    }

    public void MouseLeave()
    {
        if (!over) return;
        over = false;
        owner.Invalidate();
    }

    public void Paint(Graphics graphics)
    {
        if (!Shown) return;
        float scale = Ui.DpiScale, top, height, travel;
        Thumb(out top, out height, out travel);
        var color = over || grabbedAt >= 0 ? Theme.Dim : Theme.Track;
        var smoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Ui.Fill(graphics, new RectangleF(owner.Width - (Width + 4 * scale) / 2, top, 4 * scale, height), 2 * scale, color, color);
        graphics.SmoothingMode = smoothing;
    }
}

// A Speed slider's percent and an effect's period, 100% the shortest. Both ways round, so a period read back gives the percent it
// came from: truncating both left the slider a step off (Ripple's 2–200 ms stuck at 50% with the arrow keys).
static class SpeedScale
{
    public static int Period(int percent, int minPeriod, int maxPeriod)
    {
        return maxPeriod - (int)Math.Round((maxPeriod - minPeriod) * percent / 100.0);
    }

    public static int Percent(int period, int minPeriod, int maxPeriod)
    {
        return (int)Math.Round((maxPeriod - period) * 100.0 / (maxPeriod - minPeriod));
    }
}

class StatusLine : DrawnControl
{
    string text = "";
    bool warn, error;
    Action click;
    readonly ToolTip whole = new ToolTip();
    const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        | TextFormatFlags.NoPadding;

    public StatusLine() { Cursor = Cursors.Default; TabStop = false; }

    public string Shown { get { return text; } }

    // A red dot instead of the warning's orange, for what stops the screen from working until something outside G-Lite changes.
    public bool Error
    {
        get { return error; }
        set { error = value; Invalidate(); }
    }

    // True when the text needs more than the two lines there is room for, and ends in an ellipsis. The traces mark it.
    public bool Cut
    {
        get
        {
            if (text == "") return false;
            int width = Math.Max(1, Width - (int)(16 * DpiScale));
            return TextRenderer.MeasureText(text, Ui.Get(9f, Ui.Regular), new Size(width, int.MaxValue), Flags).Height > Height;
        }
    }

    void ShowWhole() { whole.SetToolTip(this, Cut ? text : null); }

    protected override void OnResize(EventArgs e) { base.OnResize(e); ShowWhole(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) whole.Dispose();
        base.Dispose(disposing);
    }

    public void Set(string message, bool isWarning, Action action)
    {
        text = message ?? "";
        warn = isWarning;
        error = false;
        click = action;
        Cursor = action != null ? Cursors.Hand : Cursors.Default;
        AccessibleName = text;
        ShowWhole();
        Invalidate();
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); if (click != null) click(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        if (text == "") return;
        using (var brush = new SolidBrush(error ? Theme.Error : warn ? Theme.Warn : Theme.Accent))
            graphics.FillEllipse(brush, 0, Height / 2f - 4 * DpiScale, 8 * DpiScale, 8 * DpiScale);
        var font = Ui.Get(9f, Ui.Regular);
        int width = Width - (int)(16 * DpiScale),
            height = Math.Min(Height, TextRenderer.MeasureText(graphics, text, font, new Size(width, Height), Flags).Height);
        TextRenderer.DrawText(graphics, text, font, new Rectangle((int)(16 * DpiScale), (Height - height) / 2, width, height),
            warn ? Theme.Text : Theme.Dim, Flags);
    }
}
