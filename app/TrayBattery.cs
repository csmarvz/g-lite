using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Battery icons in the tray: each shows one device's battery, coloured by its own thresholds. They read only what every device's
// FoundDevice holds (Battery, Charging, Asleep), so any device whose battery the scan reads can have one.

class BatteryThreshold
{
    public int Percent;
    // Null: off, its level kept.
    public int? Color;
}

// One icon: its device by short name, the colour while charging (null: the thresholds' as on battery), and its three thresholds, which
// each colour the number at or below their level.
class BatteryIcon
{
    public const int ThresholdCount = 3;
    public static readonly int[] Levels = Enumerable.Range(0, 21).Select(step => step * 5).ToArray();
    public string Device = "";
    public int? ChargingColor = 0x30D050;
    public readonly List<BatteryThreshold> Thresholds = new List<BatteryThreshold>();

    // A new icon: red at 20%, as the device list's battery turns then, orange at 40%, and the third off.
    public static BatteryIcon Default(string device)
    {
        var icon = new BatteryIcon { Device = device };
        icon.Thresholds.Add(new BatteryThreshold { Percent = 20, Color = 0xFF2020 });
        icon.Thresholds.Add(new BatteryThreshold { Percent = 40, Color = 0xFF8000 });
        icon.AddMissing();
        return icon;
    }

    // Thresholds that are off, up to the three every icon has.
    void AddMissing()
    {
        while (Thresholds.Count < ThresholdCount) Thresholds.Add(new BatteryThreshold { Percent = 20 * (Thresholds.Count + 1) });
    }

    // The lowest threshold the level is at or below; null when none is, and the number takes the taskbar's ink.
    public int? ColorFor(int percent, bool charging)
    {
        if (charging && ChargingColor != null) return ChargingColor;
        var threshold = Thresholds.Where(candidate => candidate.Color != null && percent <= candidate.Percent)
            .OrderBy(candidate => candidate.Percent).FirstOrDefault();
        return threshold == null ? null : threshold.Color;
    }

    // `<device>|<charging RRGGBB>|<percent>:<RRGGBB>,…`, a colour that's off as `off`; a device name with `|` can't be one (none has).
    public string ToText()
    {
        return Device + "|" + ColorText(ChargingColor) + "|"
            + string.Join(",", Thresholds.Select(threshold => threshold.Percent + ":" + ColorText(threshold.Color)));
    }

    static string ColorText(int? color) { return color == null ? "off" : color.Value.ToString("X6"); }

    static bool ReadColor(string text, out int? color)
    {
        int value = 0;
        bool off = text == "off", valid = off || int.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out value);
        color = off ? (int?)null : value & 0xFFFFFF;
        return valid;
    }

    public static BatteryIcon FromText(string text)
    {
        var parts = text.Split('|');
        int? charging;
        if (parts.Length != 3 || !ReadColor(parts[1], out charging)) return null;
        var icon = new BatteryIcon { Device = parts[0], ChargingColor = charging };
        foreach (var entry in parts[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Take(ThresholdCount))
        {
            var pair = entry.Split(':');
            int percent;
            int? color;
            if (pair.Length != 2 || !int.TryParse(pair[0], out percent) || !Levels.Contains(percent)
                || !ReadColor(pair[1], out color)) return null;
            icon.Thresholds.Add(new BatteryThreshold { Percent = percent, Color = color });
        }
        icon.AddMissing();
        return icon;
    }
}

// What every battery icon looks like; saved by name.
enum BatteryStyle { Number, Square, Battery }

// What settings.txt holds: the icons as tray-icon-1, tray-icon-2…, whether they're on, their style, and whether the logo stays while
// one shows.
static class BatteryIcons
{
    public static List<BatteryIcon> Load()
    {
        var icons = new List<BatteryIcon>();
        for (int number = 1; ; number++)
        {
            string text = Settings.Get("tray-icon-" + number);
            if (text == "") return icons;
            var icon = BatteryIcon.FromText(text);
            if (icon != null) icons.Add(icon);
        }
    }

    public static void Save(List<BatteryIcon> icons)
    {
        for (int number = 1; number <= icons.Count; number++) Settings.Set("tray-icon-" + number, icons[number - 1].ToText());
        for (int number = icons.Count + 1; Settings.Get("tray-icon-" + number) != ""; number++) Settings.Remove("tray-icon-" + number);
    }

    // Off until turned on in Settings; the icons set up stay saved.
    public static bool On
    {
        get { return Settings.Get("tray-battery") == "1"; }
        set { Settings.Set("tray-battery", value ? "1" : "0"); }
    }

    public static BatteryStyle Style
    {
        get { BatteryStyle style; return Enum.TryParse(Settings.Get("tray-icon-style"), true, out style) ? style : BatteryStyle.Number; }
        set { Settings.Set("tray-icon-style", value.ToString().ToLowerInvariant()); }
    }

    public static bool LogoShown
    {
        get { return Settings.Get("tray-logo") != "0"; }
        set { Settings.Set("tray-logo", value ? "1" : "0"); }
    }

    // A device whose battery can have an icon: not one that only says good or low.
    public static bool Fits(FoundDevice device) { return device.Battery >= 0 && !device.BatteryGoodOrLowOnly; }

    public static Bitmap Draw(int size, Color ink, int percent, BatteryStyle style)
    {
        var bitmap = new Bitmap(size, size);
        bool square = style == BatteryStyle.Square;
        using (var graphics = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(ink))
        {
            if (style == BatteryStyle.Battery) { DrawBattery(graphics, brush, size, percent); return bitmap; }
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            if (square)
                using (var path = Ui.Round(new RectangleF(0, 0, size, size), size * 0.22f)) graphics.FillPath(brush, path);
            DrawNumber(graphics, percent.ToString(), square ? Theme.TextOn(ink) : ink, size, square ? size * 0.86f : size);
        }
        return bitmap;
    }

    // As large as it fits: as wide as width, or three quarters of it high for a single digit.
    static void DrawNumber(Graphics graphics, string number, Color color, int size, float width)
    {
        using (var path = new GraphicsPath())
        using (var family = new FontFamily(Ui.Regular))
        using (var brush = new SolidBrush(color))
        using (var matrix = new Matrix())
        {
            path.AddString(number, family, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
            var bounds = path.GetBounds();
            float scale = Math.Min(width / bounds.Width, width * 0.75f / bounds.Height);
            matrix.Translate((size - bounds.Width * scale) / 2, (size - bounds.Height * scale) / 2);
            matrix.Scale(scale, scale);
            matrix.Translate(-bounds.X, -bounds.Y);
            path.Transform(matrix);
            graphics.FillPath(brush, path);
        }
    }

    // In whole pixels, so its thin lines stay sharp. Not Ui.Battery, which colours a low level itself.
    static void DrawBattery(Graphics graphics, Brush brush, int size, int percent)
    {
        int line = Math.Max(1, (int)Math.Round(size / 16f)), tip = Math.Max(1, (int)Math.Round(size / 10f)), width = size - tip,
            height = (int)Math.Round(size * 0.6f), y = (size - height) / 2, inset = 2 * line, tipInset = (int)Math.Round(height * 0.3f);
        graphics.FillRectangle(brush, 0, y, width, line);
        graphics.FillRectangle(brush, 0, y + height - line, width, line);
        graphics.FillRectangle(brush, 0, y, line, height);
        graphics.FillRectangle(brush, width - line, y, line, height);
        graphics.FillRectangle(brush, width, y + tipInset, tip, height - 2 * tipInset);
        graphics.FillRectangle(brush, inset, y + inset, Math.Max(line, (int)Math.Round((width - 2 * inset) * percent / 100f)), height - 2 * inset);
    }
}

// The logo's tray icon and one more per battery icon, added and removed as the list changes. wire gives each new one its
// popup, clicks and menu. An icon is drawn again only when what it shows changes, and the handle it replaces is freed.
class TrayIcons
{
    public readonly NotifyIcon Logo;
    readonly Action<NotifyIcon> wire;
    readonly List<NotifyIcon> batteries = new List<NotifyIcon>();
    readonly Dictionary<NotifyIcon, string> shown = new Dictionary<NotifyIcon, string>();
    readonly Dictionary<NotifyIcon, FoundDevice> deviceOf = new Dictionary<NotifyIcon, FoundDevice>();
    List<BatteryIcon> icons;
    BatteryStyle style;
    // Kept from settings.txt, as Update runs on every battery read.
    bool logoKept;

    public TrayIcons(NotifyIcon logo, Action<NotifyIcon> wire)
    {
        Logo = logo;
        this.wire = wire;
        wire(logo);
        Reload();
    }

    public void Reload()
    {
        icons = BatteryIcons.On ? BatteryIcons.Load() : new List<BatteryIcon>();
        style = BatteryIcons.Style;
        logoKept = BatteryIcons.LogoShown;
    }

    public void Update(IEnumerable<FoundDevice> found)
    {
        int pixels = (int)Math.Round(16 * WindowHelpers.At(Point.Empty));
        bool light = Theme.TaskbarLight();
        var taskbarInk = light ? Color.FromArgb(28, 28, 28) : Color.White;
        while (batteries.Count < icons.Count)
        {
            var added = new NotifyIcon();
            wire(added);
            batteries.Add(added);
        }
        while (batteries.Count > icons.Count)
        {
            var removed = batteries[batteries.Count - 1];
            batteries.RemoveAt(batteries.Count - 1);
            removed.Visible = false;
            Replace(removed, null);
            shown.Remove(removed);
            deviceOf.Remove(removed);
            removed.Dispose();
        }
        bool anyShown = false;
        for (int i = 0; i < icons.Count; i++)
        {
            var device = found.FirstOrDefault(candidate => candidate.ShortName == icons[i].Device && !candidate.Asleep
                && BatteryIcons.Fits(candidate));
            deviceOf[batteries[i]] = device;
            if (device != null)
            {
                int? color = icons[i].ColorFor(device.Battery, device.Charging);
                var ink = color == null ? taskbarInk : Color.FromArgb(color.Value | unchecked((int)0xFF000000));
                Show(batteries[i], pixels + " " + device.Battery + " " + ink.ToArgb() + " " + style,
                    () => FromBitmap(BatteryIcons.Draw(pixels, ink, device.Battery, style)));
            }
            batteries[i].Visible = device != null;
            anyShown |= device != null;
        }
        Show(Logo, pixels + " " + light, () => global::Logo.MakeTray(pixels, light));
        Logo.Visible = logoKept || !anyShown;
    }

    // The device a battery icon shows; null for the logo.
    public FoundDevice DeviceOf(NotifyIcon tray)
    {
        FoundDevice device;
        return deviceOf.TryGetValue(tray, out device) ? device : null;
    }

    // One that's in the tray, for a balloon: a hidden icon shows none.
    public NotifyIcon InTray { get { return Logo.Visible ? Logo : batteries.FirstOrDefault(battery => battery.Visible) ?? Logo; } }

    public void Hide()
    {
        Logo.Visible = false;
        foreach (var battery in batteries) battery.Visible = false;
    }

    void Show(NotifyIcon tray, string looks, Func<Icon> draw)
    {
        string before;
        if (shown.TryGetValue(tray, out before) && before == looks) return;
        shown[tray] = looks;
        Replace(tray, draw());
    }

    static Icon FromBitmap(Bitmap bitmap)
    {
        using (bitmap) return Icon.FromHandle(bitmap.GetHicon());
    }

    // Icon.FromHandle doesn't own the handle GetHicon made, so it's destroyed here, once the shell has the new one.
    static void Replace(NotifyIcon tray, Icon icon)
    {
        var old = tray.Icon;
        tray.Icon = icon;
        if (old == null) return;
        DestroyIcon(old.Handle);
        old.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
}

// Settings' Tray section: battery icons on or off, which greys the rest; keeping the logo, their style, Add battery icon, then a table
// with a row per icon: its device, its colour while charging, its three thresholds (a colour and a level each) and a remove button.
// Rebuilt whole when an icon is added or removed; Resized then lets Settings fit its scrolling to the new height.
class TraySection : Control
{
    const int RowHeight = Ui.RowHeight, DesignWidth = Rows.Width + 40, HeaderTop = 4 * RowHeight + 8, HeaderHeight = 24, DeviceWidth = 140,
        ChargingX = 161, ChargingWidth = 60, ThresholdsX = 212, ThresholdStep = 126, LevelWidth = 78, RemoveSize = 32,
        // A swatch draws its square this far inside its bounds; the columns line up on the square.
        SwatchInset = 4, LevelOffset = ColorRow.Size - SwatchInset + 2, StyleWidth = 42, StyleGap = 4;
    public event Action Changed, Resized;
    List<BatteryIcon> icons = BatteryIcons.Load();
    readonly Func<IEnumerable<FoundDevice>> found;
    Toggle battery;
    float scale = 1;
    // What to grey while battery icons are off, filled by Build.
    readonly List<Action<bool>> enables = new List<Action<bool>>();

    // found is asked each time: devices come and wake up while Settings is open.
    public TraySection(Func<IEnumerable<FoundDevice>> found)
    {
        this.found = found;
        Ui.Style(this, () => BackColor = Theme.Background);
    }

    List<string> Devices() { return found().Where(BatteryIcons.Fits).Select(device => device.ShortName).Distinct().ToList(); }

    // The scale isn't read from the width, which follows the window's too.
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified);
        scale *= factor.Height;
    }

    // Built in design units, scaled, then anchored and stretched to the width the window gives.
    public void Build()
    {
        int shownWidth = Width;
        bool focused = ContainsFocus, onToggle = battery != null && battery.Focused;
        // Or the focus goes to the top of Settings as its control leaves, which scrolls there.
        if (focused) FindForm().ActiveControl = null;
        SuspendLayout();
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var control in old) control.Dispose();
        Width = (int)Math.Round(DesignWidth * scale);
        enables.Clear();
        int top = 0;
        var box = Rows.Section(this, "Tray", ref top, new RoundedBox(),
            icons.Count == 0 ? 4 * RowHeight : HeaderTop + HeaderHeight + icons.Count * RowHeight);
        Rows.Row(box, 0, "Battery icons", "");
        battery = Rows.Toggle(box, 0, "Battery icons");
        battery.Checked = BatteryIcons.On;
        battery.Changed += () =>
        {
            BatteryIcons.On = battery.Checked;
            // With none set up, turning them on would show nothing.
            var device = battery.Checked && icons.Count == 0 ? Devices().FirstOrDefault() : null;
            if (device != null) icons.Add(BatteryIcon.Default(device));
            EnableRows();
            if (device != null) Save(true);
            else if (Changed != null) Changed();
        };

        const string keepText = "Keep G-Lite's logo while using battery icons";
        enables.Add(Rows.Row(box, RowHeight, keepText, "").Enable);
        var keep = Rows.Toggle(box, RowHeight, keepText);
        keep.Checked = BatteryIcons.LogoShown;
        keep.Changed += () => { BatteryIcons.LogoShown = keep.Checked; if (Changed != null) Changed(); };
        enables.Add(on => keep.Enabled = on);

        enables.Add(Rows.Row(box, 2 * RowHeight, "Battery icon style", "").Enable);
        string[] styleNames = { "Number", "Number on a square", "Battery" };
        var tiles = new List<BatteryStyleTile>();
        for (int i = 0; i < styleNames.Length; i++)
        {
            var tile = Ui.Add(box, new BatteryStyleTile { Style = (BatteryStyle)i, AccessibleName = styleNames[i] },
                Rows.Width - StyleWidth - (styleNames.Length - 1 - i) * (StyleWidth + StyleGap), 2 * RowHeight + (RowHeight - ColorRow.Size) / 2,
                StyleWidth, ColorRow.Size);
            tile.On = tile.Style == BatteryIcons.Style;
            tile.Click += (s, e) =>
            {
                BatteryIcons.Style = tile.Style;
                foreach (var other in tiles) { other.On = other == tile; other.Invalidate(); }
                if (Changed != null) Changed();
            };
            tiles.Add(tile);
            enables.Add(on => tile.Enabled = on);
        }

        var add = Ui.Add(box, new FlatButton { Text = "Add battery icon", AccessibleName = "Add battery icon" }, 0,
            3 * RowHeight + (RowHeight - Rows.ControlHeight) / 2, Rows.ButtonWidth, Rows.ControlHeight);
        add.Click += (s, e) =>
        {
            icons.Add(BatteryIcon.Default(Devices().FirstOrDefault(device => icons.All(icon => icon.Device != device)) ?? ""));
            Save(true);
        };
        enables.Add(on => add.Enabled = on);
        if (icons.Count > 0)
        {
            Header(box, "Device", 0);
            // Centred over their columns.
            CentredHeader(box, "Charging", ChargingX - SwatchInset + (ColorRow.Size - ChargingWidth) / 2, ChargingWidth);
            CentredHeader(box, "Thresholds", ThresholdsX,
                (BatteryIcon.ThresholdCount - 1) * ThresholdStep + LevelOffset + LevelWidth);
        }
        for (int i = 0; i < icons.Count; i++) BuildIcon(box, icons[i], i + 1, HeaderTop + HeaderHeight + i * RowHeight);
        // Again after a theme change, which sets the labels' colours back.
        Ui.Style(box, EnableRows);
        if (scale != 1)
        {
            var factor = new SizeF(scale, scale);
            foreach (Control control in Controls) control.Scale(factor);
        }
        Ui.Stretch(this);
        ResumeLayout();
        Size = new Size(shownWidth, (int)Math.Round(top * scale));
        if (Resized != null) Resized();
        if (onToggle) battery.Focus();
        else if (focused) add.Focus();
    }

    void EnableRows() { foreach (var enable in enables) enable(BatteryIcons.On); }

    Label Header(Control box, string text, int x)
    {
        var label = Ui.Text(box, text, x, HeaderTop + 4, () => Theme.Dim, 8.25f);
        enables.Add(on => label.ForeColor = on ? Theme.Dim : Ui.Off);
        return label;
    }

    void CentredHeader(Control box, string text, int x, int width)
    {
        var label = Header(box, text, x);
        label.AutoSize = false;
        label.Size = new Size(width, HeaderHeight - 4);
        label.TextAlign = ContentAlignment.TopCenter;
        label.Tag = Ui.StaysRight;
    }

    void BuildIcon(Control box, BatteryIcon icon, int number, int y)
    {
        int controlTop = y + (RowHeight - Rows.ControlHeight) / 2;
        var picker = Ui.Add(box, new Dropdown { AccessibleName = "Device of battery icon " + number }, 0, controlTop, DeviceWidth,
            Rows.ControlHeight);
        // Again when it opens. A device picked before stays listed when it isn't here.
        Action fill = () =>
        {
            var names = Devices();
            if (icon.Device != "" && !names.Contains(icon.Device)) names.Add(icon.Device);
            picker.Items.Clear();
            picker.Items.AddRange(names);
            picker.Index = names.IndexOf(icon.Device);
        };
        fill();
        picker.Click += (s, e) => fill();
        picker.Picked += i => { icon.Device = picker.Items[i]; Save(false); };
        enables.Add(on => picker.Enabled = on);

        ColorCell(box, ChargingX, y, icon.ChargingColor, "Color while charging, battery icon " + number, color => icon.ChargingColor = color);
        for (int i = 0; i < icon.Thresholds.Count; i++)
        {
            var threshold = icon.Thresholds[i];
            int x = ThresholdsX + i * ThresholdStep;
            string name = "threshold " + (i + 1) + ", battery icon " + number;
            // The colour first, for Tab to follow the row.
            Dropdown level = null;
            ColorCell(box, x, y, threshold.Color, "Color of " + name, color => { threshold.Color = color; level.Enabled = color != null; });
            level = Ui.Add(box, new Dropdown { AccessibleName = "Level of " + name, Tag = Ui.StaysRight },
                x + LevelOffset, controlTop, LevelWidth, Rows.ControlHeight);
            level.Items.AddRange(BatteryIcon.Levels.Select(percent => percent + "%"));
            level.Index = Array.IndexOf(BatteryIcon.Levels, threshold.Percent);
            level.Picked += picked => { threshold.Percent = BatteryIcon.Levels[picked]; Save(false); };
            enables.Add(on => level.Enabled = on && threshold.Color != null);
        }
        var remove = Ui.Add(box, new FlatButton { Icon = "close", Style = ButtonStyle.Ghost, AccessibleName = "Remove battery icon " + number },
            Rows.Width - RemoveSize, y + (RowHeight - RemoveSize) / 2, RemoveSize, RemoveSize);
        remove.Click += (s, e) => { icons.Remove(icon); Save(true); };
        enables.Add(on => remove.Enabled = on);
    }

    void ColorCell(Control box, int x, int y, int? color, string name, Action<int?> set)
    {
        var swatch = Ui.Add(box, new Swatch { AccessibleName = name, Tag = Ui.StaysRight }, x - SwatchInset, y + (RowHeight - ColorRow.Size) / 2,
            ColorRow.Size, ColorRow.Size);
        swatch.Show(color);
        enables.Add(on => swatch.Enabled = on);
        swatch.Click += (s, e) => ColorPopup.Open(swatch, color, picked => { color = picked; swatch.Show(picked); set(picked); Save(false); });
    }

    // rebuild: an icon came or went, so the rows change.
    void Save(bool rebuild)
    {
        BatteryIcons.Save(icons);
        if (rebuild) BeginInvoke((Action)Build);
        if (Changed != null) Changed();
    }
}

// One battery icon style to pick, drawn as a sample icon, with a swatch's ring when it's the one in use.
class BatteryStyleTile : DrawnControl
{
    public BatteryStyle Style;
    public bool On;

    public BatteryStyleTile() { AccessibleRole = AccessibleRole.PushButton; }

    protected override bool FadesOnHover { get { return true; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        double fade = Enabled ? 1 : 0.35, outline = On ? fade : 0.55 * Lit;
        Ui.Fill(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 7 * DpiScale,
            Ui.Mix(Under, Pressed ? Theme.ButtonPressed : Ui.Mix(Theme.Button, Theme.ButtonHover, Lit), fade), Ui.Mix(Under, Theme.Border, fade));
        if (outline > 0)
            using (var path = Ui.Round(new RectangleF(DpiScale, DpiScale, Width - 2 * DpiScale, Height - 2 * DpiScale), 7 * DpiScale))
            using (var pen = new Pen(Ui.Mix(Under, Theme.Text, outline), 2 * DpiScale))
                graphics.DrawPath(pen, path);
        // Inside the ring of the one in use, which it would look like.
        if (Focused && ShowFocusCues && Enabled)
            using (var path = Ui.Round(new RectangleF(4 * DpiScale, 4 * DpiScale, Width - 8 * DpiScale, Height - 8 * DpiScale), 4 * DpiScale))
            using (var pen = new Pen(Theme.Text, DpiScale))
                graphics.DrawPath(pen, path);
        int size = (int)Math.Round(20 * DpiScale);
        using (var sample = BatteryIcons.Draw(size, Theme.Text, 70, Style))
        using (var attributes = new ImageAttributes())
        {
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = (float)fade });
            graphics.DrawImage(sample, new Rectangle((Width - size) / 2, (Height - size) / 2, size, size), 0, 0, size, size, GraphicsUnit.Pixel, attributes);
        }
    }
}

// The colours a swatch opens below it: off, ColorRow's, the one in use when it's another, and + for any colour. The keys a popup
// takes come to it while the focus stays on the swatch, so the arrows and Tab move the ring and Enter or Space picks.
class ColorPopup : ToolStripDropDown
{
    const int Step = 36, Inset = 5;
    readonly List<Swatch> swatches = new List<Swatch>();
    readonly Control panel = new Control { BackColor = Theme.Card };

    ColorPopup()
    {
        Renderer = Ui.Menus;
        BackColor = Theme.Card;
        Padding = new Padding(1);
        Tag = "round";
        Opened += (s, e) => WindowHelpers.Corners(Handle, Theme.Border);
    }

    public static void Open(Swatch anchor, int? current, Action<int?> pick)
    {
        var popup = new ColorPopup();
        var choices = new List<int?> { null };
        choices.AddRange(ColorRow.Swatches.Select(color => (int?)color));
        if (!choices.Contains(current)) choices.Add(current);
        foreach (var choice in choices)
        {
            var color = choice;
            var swatch = popup.Place(color == null ? "Off" : "Color " + color.Value.ToString("X6"), () => pick(color));
            swatch.On = color == current;
            swatch.Show(color);
        }
        popup.Place("Pick a color", () => ColorRow.Ask(anchor.FindForm(), current ?? 0xFFFFFF, color => pick(color)));
        popup.panel.Size = new Size(popup.swatches.Last().Right + Scaled(Inset), popup.swatches.Last().Bottom + Scaled(Inset));
        popup.Items.Add(new ToolStripControlHost(popup.panel)
        {
            AutoSize = false, Size = popup.panel.Size, Margin = Padding.Empty, Padding = Padding.Empty
        });
        popup.Closed += (s, e) => { if (anchor.IsHandleCreated) anchor.BeginInvoke((Action)popup.Dispose); };
        popup.Show(anchor, new Point(0, anchor.Height + Scaled(2)));
    }

    static int Scaled(int value) { return (int)Math.Round(value * Ui.DpiScale); }

    Swatch Place(string name, Action picked)
    {
        var swatch = Ui.Add(panel, new Swatch { AccessibleName = name }, Scaled(Inset) + swatches.Count * Scaled(Step), Scaled(Inset),
            Scaled(ColorRow.Size), Scaled(ColorRow.Size));
        swatch.Click += (s, e) => { Close(); picked(); };
        swatches.Add(swatch);
        return swatch;
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        int at = swatches.FindIndex(swatch => swatch.On), move = keys == Keys.Right || keys == Keys.Tab ? 1
            : keys == Keys.Left || keys == (Keys.Tab | Keys.Shift) ? -1 : 0;
        if (keys == Keys.Enter || keys == Keys.Space) { swatches[at].Press(); return true; }
        if (move == 0) return base.ProcessCmdKey(ref message, keys);
        swatches[at].On = false;
        swatches[(at + move + swatches.Count) % swatches.Count].On = true;
        panel.Invalidate(true);
        return true;
    }
}
