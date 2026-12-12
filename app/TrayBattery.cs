using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Battery icons in the tray: each shows one device's battery as a number, coloured by its own thresholds. They read only what every
// device's FoundDevice holds (Battery, Charging, Asleep), so any device whose battery the scan reads can have one.

class BatteryThreshold
{
    public int Percent, Color;
}

// One icon: its device by short name, the colour while charging, and thresholds that each colour the number at or below their level.
class BatteryIcon
{
    public static readonly int[] Levels = Enumerable.Range(1, 19).Select(step => step * 5).ToArray();
    public string Device = "";
    public int ChargingColor = 0x30D050;
    public readonly List<BatteryThreshold> Thresholds = new List<BatteryThreshold>();

    // A new icon: red at 20% and orange at 40%, as the device list's battery turns at 20%.
    public static BatteryIcon Default(string device)
    {
        var icon = new BatteryIcon { Device = device };
        icon.Thresholds.Add(new BatteryThreshold { Percent = 20, Color = 0xFF2020 });
        icon.Thresholds.Add(new BatteryThreshold { Percent = 40, Color = 0xFF8000 });
        return icon;
    }

    // The lowest threshold the level is at or below; null when none is, and the number takes the taskbar's ink.
    public int? ColorFor(int percent, bool charging)
    {
        if (charging) return ChargingColor;
        var threshold = Thresholds.Where(candidate => percent <= candidate.Percent).OrderBy(candidate => candidate.Percent).FirstOrDefault();
        return threshold == null ? (int?)null : threshold.Color;
    }

    // `<device>|<charging RRGGBB>|<percent>:<RRGGBB>,…`; a device name with `|` can't be one (none has).
    public string ToText()
    {
        return Device + "|" + ChargingColor.ToString("X6") + "|"
            + string.Join(",", Thresholds.Select(threshold => threshold.Percent + ":" + threshold.Color.ToString("X6")));
    }

    public static BatteryIcon FromText(string text)
    {
        var parts = text.Split('|');
        int charging;
        if (parts.Length != 3 || !int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out charging)) return null;
        var icon = new BatteryIcon { Device = parts[0], ChargingColor = charging & 0xFFFFFF };
        foreach (var entry in parts[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = entry.Split(':');
            int percent, color;
            if (pair.Length != 2 || !int.TryParse(pair[0], out percent) || !Levels.Contains(percent)
                || !int.TryParse(pair[1], System.Globalization.NumberStyles.HexNumber, null, out color)) return null;
            icon.Thresholds.Add(new BatteryThreshold { Percent = percent, Color = color & 0xFFFFFF });
        }
        return icon;
    }
}

// The icons in settings.txt, as tray-icon-1, tray-icon-2…, and whether the logo stays while one shows.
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

    public static bool LogoShown
    {
        get { return Settings.Get("tray-logo") != "0"; }
        set { Settings.Set("tray-logo", value ? "1" : "0"); }
    }

    // A device whose battery can show as a number: one that only says good or low can't, nor one asleep.
    public static bool Shows(FoundDevice device) { return !device.Asleep && device.Battery >= 0 && !device.BatteryGoodOrLowOnly; }

    // The number as large as the icon takes it: as wide as the icon, or three quarters of its height for a single digit.
    public static Bitmap Draw(int size, Color ink, int percent)
    {
        var bitmap = new Bitmap(size, size);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var path = new GraphicsPath())
        using (var family = new FontFamily(Ui.Regular))
        using (var brush = new SolidBrush(ink))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            path.AddString(percent.ToString(), family, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
            var bounds = path.GetBounds();
            float scale = Math.Min(size / bounds.Width, size * 0.75f / bounds.Height);
            using (var matrix = new Matrix())
            {
                matrix.Translate((size - bounds.Width * scale) / 2, (size - bounds.Height * scale) / 2);
                matrix.Scale(scale, scale);
                matrix.Translate(-bounds.X, -bounds.Y);
                path.Transform(matrix);
            }
            graphics.FillPath(brush, path);
        }
        return bitmap;
    }
}

// The logo's tray icon and one more per battery icon, added and removed as the list changes. wire gives each new one the logo's
// clicks and menu. An icon is drawn again only when what it shows changes, and the handle it replaces is freed.
class TrayIcons
{
    public readonly NotifyIcon Logo;
    readonly Action<NotifyIcon> wire;
    readonly List<NotifyIcon> batteries = new List<NotifyIcon>();
    readonly Dictionary<NotifyIcon, string> shown = new Dictionary<NotifyIcon, string>();
    List<BatteryIcon> icons;

    public TrayIcons(NotifyIcon logo, Action<NotifyIcon> wire)
    {
        Logo = logo;
        this.wire = wire;
        wire(logo);
        icons = BatteryIcons.Load();
    }

    public void Reload() { icons = BatteryIcons.Load(); }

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
            removed.Dispose();
        }
        bool anyShown = false;
        for (int i = 0; i < icons.Count; i++)
        {
            var device = found.FirstOrDefault(candidate => candidate.ShortName == icons[i].Device && BatteryIcons.Shows(candidate));
            if (device != null)
            {
                int? color = icons[i].ColorFor(device.Battery, device.Charging);
                var ink = color == null ? taskbarInk : Color.FromArgb(color.Value | unchecked((int)0xFF000000));
                Show(batteries[i], pixels + " " + device.Battery + " " + ink.ToArgb(),
                    () => FromBitmap(BatteryIcons.Draw(pixels, ink, device.Battery)));
            }
            batteries[i].Visible = device != null;
            anyShown |= device != null;
        }
        Show(Logo, pixels + " " + light, () => global::Logo.MakeTray(pixels, light));
        Logo.Visible = BatteryIcons.LogoShown || !anyShown;
    }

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

// Settings' tray sections: the logo, then one section per battery icon with its device, its colour while charging and its thresholds,
// each with its level, colour and a remove button. Rebuilt whole when an icon or threshold is added or removed; Resized then lets
// Settings fit its scrolling to the new height.
class TraySection : Control
{
    const int RowHeight = Ui.RowHeight, RemoveSize = 32, LevelWidth = 96, DesignWidth = Rows.Width + 40;
    static readonly int ColorsX = Rows.Width - RemoveSize - 12 - ColorRow.Widest;
    public event Action Changed, Resized;
    List<BatteryIcon> icons = BatteryIcons.Load();
    List<string> devices = new List<string>();

    public TraySection() { Ui.Style(this, () => BackColor = Theme.Background); }

    // The devices listed now with a battery, for the device pickers; a device picked before stays picked when it isn't here.
    public void Fill(IEnumerable<FoundDevice> found)
    {
        devices = found.Where(device => device.Battery >= 0 && !device.BatteryGoodOrLowOnly).Select(device => device.ShortName).Distinct().ToList();
        icons = BatteryIcons.Load();
        Build();
    }

    void Build()
    {
        float factor = Width / (float)DesignWidth;
        SuspendLayout();
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var control in old) control.Dispose();
        int top = 0;
        var general = Rows.Section(this, "Tray", ref top, new RoundedBox(), 2 * RowHeight);
        Rows.Row(general, 0, "G-Lite's logo", "Off: hidden while a battery icon shows");
        var logo = Rows.Toggle(general, 0, "G-Lite's logo");
        logo.Checked = BatteryIcons.LogoShown;
        logo.Changed += () => { BatteryIcons.LogoShown = logo.Checked; if (Changed != null) Changed(); };
        Rows.Row(general, RowHeight, "Battery icons", "A device's battery as a number");
        Rows.Button(general, RowHeight, "Add icon", "Add a battery icon").Click += (s, e) =>
        {
            icons.Add(BatteryIcon.Default(devices.FirstOrDefault(device => icons.All(icon => icon.Device != device)) ?? ""));
            Save(true);
        };
        for (int i = 0; i < icons.Count; i++) BuildIcon(icons[i], i + 1, ref top);
        if (factor != 1) foreach (Control control in Controls) control.Scale(new SizeF(factor, factor));
        ResumeLayout();
        Height = (int)Math.Round(top * factor);
        if (Resized != null) Resized();
    }

    void BuildIcon(BatteryIcon icon, int number, ref int top)
    {
        var box = Rows.Section(this, "Battery icon " + number, ref top, new RoundedBox(), (3 + icon.Thresholds.Count) * RowHeight);
        Rows.Row(box, 0, "Device", "");
        var picker = Rows.Dropdown(box, 0, "Device of battery icon " + number);
        var names = new List<string>(devices);
        if (icon.Device != "" && !names.Contains(icon.Device)) names.Add(icon.Device);
        picker.Items.AddRange(names);
        picker.Index = names.IndexOf(icon.Device);
        picker.Picked += i => { icon.Device = names[i]; Save(false); };

        int y = RowHeight;
        Rows.Row(box, y, "While charging", "");
        Colors(box, y, icon.ChargingColor, "charging color " + number, color => icon.ChargingColor = color);
        foreach (var threshold in icon.Thresholds)
        {
            y += RowHeight;
            var current = threshold;
            Rows.Row(box, y, "At or below", "");
            var level = Ui.Add(box, new Dropdown { AccessibleName = "Threshold level" }, ColorsX - 12 - LevelWidth, y + (RowHeight - Rows.ControlHeight) / 2,
                LevelWidth, Rows.ControlHeight);
            level.Items.AddRange(BatteryIcon.Levels.Select(percent => percent + "%"));
            level.Index = Array.IndexOf(BatteryIcon.Levels, current.Percent);
            level.Picked += i => { current.Percent = BatteryIcon.Levels[i]; Save(false); };
            Colors(box, y, current.Color, "threshold color", color => current.Color = color);
            var remove = Ui.Add(box, new FlatButton { Icon = "close", AccessibleName = "Remove threshold" }, Rows.Width - RemoveSize,
                y + (RowHeight - RemoveSize) / 2, RemoveSize, RemoveSize);
            remove.Click += (s, e) => { icon.Thresholds.Remove(current); Save(true); };
        }
        y += RowHeight;
        var removeIcon = Ui.Add(box, new FlatButton { Text = "Remove icon" }, Rows.Width - Rows.ButtonWidth, y + (RowHeight - Rows.ControlHeight) / 2,
            Rows.ButtonWidth, Rows.ControlHeight);
        removeIcon.Click += (s, e) => { icons.Remove(icon); Save(true); };
        var addThreshold = Ui.Add(box, new FlatButton { Text = "Add threshold" }, removeIcon.Left - 8 - 140, removeIcon.Top, 140, Rows.ControlHeight);
        addThreshold.Click += (s, e) =>
        {
            int highest = icon.Thresholds.Count == 0 ? 0 : icon.Thresholds.Max(threshold => threshold.Percent);
            icon.Thresholds.Add(new BatteryThreshold { Percent = Math.Min(95, highest + 20), Color = 0xFFD000 });
            Save(true);
        };
    }

    void Colors(Control box, int y, int color, string noun, Action<int> set)
    {
        var colors = new ColorRow(box, ColorsX, y + (RowHeight - ColorRow.Size) / 2, true, noun);
        colors.RefreshControls(color, true);
        colors.Picked += picked => { set(picked); colors.RefreshControls(picked, true); Save(false); };
    }

    // rebuild: an icon or a threshold came or went, so the rows change.
    void Save(bool rebuild)
    {
        BatteryIcons.Save(icons);
        if (rebuild) BeginInvoke((Action)Build);
        if (Changed != null) Changed();
    }
}
