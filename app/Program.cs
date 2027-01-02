using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyVersion("0.1.34")]
[assembly: System.Reflection.AssemblyFileVersion("0.1.34")]
[assembly: System.Reflection.AssemblyInformationalVersion("0.1.34-beta")]
[assembly: System.Reflection.AssemblyTitle("G-Lite")]
[assembly: System.Reflection.AssemblyProduct("G-Lite")]
[assembly: System.Reflection.AssemblyCompany("g-lite.org")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 G-Lite contributors. MIT License.")]

class MainWindow : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    // ButtonsGap: between the device list and the sidebar's buttons at the bottom (the update's row first when it shows).
    const int ButtonsGap = 10, SettingsHeader = 52, WindowWidth = 868, WindowHeight = 730, SidebarWidth = 212, SidebarInnerWidth = SidebarWidth - 20, ListTop = 32;

    public TrayIcons TrayIcons;
    public ContextMenuStrip TrayMenu;
    readonly FakeHidpp fake;
    readonly Dictionary<string, Control> pages = new Dictionary<string, Control>();
    readonly Dictionary<string, DeviceListItem> items = new Dictionary<string, DeviceListItem>();
    readonly Dictionary<string, Hidpp> demoDevs = new Dictionary<string, Hidpp>();
    List<FoundDevice> found = new List<FoundDevice>();
    string selected, note;
    Control shown;
    bool scanning, reading;
    DeviceWatcher watch;
    string watched = "";
    DateTime batteriesRead;
    readonly EmptyPage empty;
    readonly Label noneText, readyText;
    readonly DeviceList deviceList;
    int navTop;
    bool rowShown, labelShown;
    string ready;
    readonly Control side, settingsPage, topLine, corner;
    readonly FlatButton settingsButton, scanButton;
    readonly LogsPage logsPage;
    readonly System.Windows.Forms.Timer rescanSoon = new System.Windows.Forms.Timer { Interval = 1500 },
        sleepers = new System.Windows.Forms.Timer { Interval = 15000 },
        batteries = new System.Windows.Forms.Timer { Interval = 60000 };
    readonly FlatButton updateButton;
    readonly UpdatePage updatePage;
    readonly Label checkText, accentHint;
    readonly SegmentedPicker themePicker, accentPicker;
    readonly Toggle runToggle, checkToggle, autoToggle, logToggle;
    KeyboardView view;
    readonly bool demo;
    string available;
    bool wantView, moved;
    Rectangle movingFrom;
    int bigSize;
    float scale = 1;
    FormWindowState shownState = FormWindowState.Normal;
    bool built, rescaling;


    public MainWindow(FakeHidpp fake)
    {
        this.fake = fake;
        demo = fake != null;
        WindowHelpers.Round(this);
        HandleCreated += (s, e) => { StyleFrame(); Presence.Watch(Handle); };
        Text = "G-Lite";
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(WindowWidth, WindowHeight);
        Ui.Style(this, () => BackColor = Theme.Background);
        Ui.Font(this, 9.75f, Ui.Regular);
        FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; ToTray(); } };
        // Windows ends a program that takes more than 5 s to close.
        FormClosed += (s, e) => { if (e.CloseReason == CloseReason.WindowsShutDown) HandBack(3000); };

        side = Ui.Add(this, new Control(), 0, 0, SidebarWidth, WindowHeight);
        Ui.Style(side, () => side.BackColor = Theme.Sidebar);
        Ui.Add(side, new TitleLogo(), 10, 0, SidebarInnerWidth, 24).MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && e.X < 60 * Ui.DpiScale) ToggleView();
        };
        deviceList = Ui.Add(side, new DeviceList(), 0, ListTop, SidebarWidth - 1, 400);
        noneText = Ui.Text(deviceList.Sheet, "Scanning devices…", 18, 4, () => Theme.Dim, 9f);

        int bottom = WindowHeight - 14 - 36;
        var quit = Ui.Add(side, new FlatButton { Style = ButtonStyle.Ghost, Icon = "power", Text = "Quit" },
            10, bottom, SidebarInnerWidth, 36);
        quit.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        quit.Click += (s, e) => Quit();
        quit.TabIndex = 103;
        bottom -= 40;
        settingsButton = Ui.Add(side, new FlatButton { Style = ButtonStyle.Ghost, Icon = "gear", Text = "Settings" },
            10, bottom, SidebarInnerWidth, 36);
        settingsButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        settingsButton.Click += (s, e) => ShowSettings();
        settingsButton.TabIndex = 102;
        bottom -= 40;
        scanButton = Ui.Add(side, new FlatButton { Style = ButtonStyle.Ghost, Icon = "refresh", Text = "Scan devices" },
            10, bottom, SidebarInnerWidth, 36);
        scanButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        scanButton.Click += (s, e) => Rescan();
        scanButton.TabIndex = 100;
        if (demo)
        {
            bottom -= 40;
            view = new KeyboardView(fake, KeyLayout.Load("g515-tkl.json"));
            var show = Ui.Add(side, new FlatButton { Style = ButtonStyle.Ghost, Icon = "keyboard", Text = "Show keyboard" },
                10, bottom, SidebarInnerWidth, 36);
            show.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            show.Click += (s, e) => { if (view.Visible) view.Hide(); else ShowView(); };
            view.VisibleChanged += (s, e) => { show.Text = view.Visible ? "Hide keyboard" : "Show keyboard"; wantView = view.Visible; };
        }
        updateButton = Ui.Add(side,
            new FlatButton { Style = ButtonStyle.Solid, Icon = "download", Text = "Update available", Visible = false },
            10, bottom - 40, SidebarInnerWidth, 36);
        updateButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        updateButton.Click += (s, e) => { if (ready != null) Restart(); else ShowUpdatePage(false); };
        updateButton.TabIndex = 99;
        navTop = bottom;
        // A line along the sidebar's right edge, from below the pages' rounded corner, whose arc carries it on.
        side.Paint += (s, e) =>
        {
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, side.Width - 1, corner.Height, side.Width - 1, side.Height);
        };
        side.Resize += (s, e) => side.Invalidate();
        readyText = Ui.Text(side, "", 18, bottom - 40 - 20, () => Theme.Dim, 8.25f);
        readyText.AutoSize = false;
        readyText.AutoEllipsis = true;
        readyText.Size = new Size(SidebarInnerWidth - 8, 16);
        readyText.Cursor = Cursors.Hand;
        readyText.Visible = false;
        readyText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        readyText.Click += (s, e) => ShowUpdatePage(false);
        FitList();

        empty = Ui.Add(this, new EmptyPage(Rescan), SidebarWidth, 0, WindowWidth - SidebarWidth, WindowHeight);
        // Waits for a scan that runs, which may have passed over what was just plugged in.
        rescanSoon.Tick += (s, e) => { if (scanning) return; rescanSoon.Stop(); Rescan(); };
        sleepers.Tick += (s, e) => { if (Visible) Rescan(); };
        batteries.Tick += (s, e) => ReadBatteries();
        if (!demo) batteries.Start();

        settingsPage = Ui.Add(this, new Control { Visible = false }, SidebarWidth, 0, WindowWidth - SidebarWidth, WindowHeight);
        Ui.Style(settingsPage, () => settingsPage.BackColor = Theme.Background);
        settingsPage.Paint += (s, e) =>
        {
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, S(SettingsHeader) - 1, settingsPage.Width, S(SettingsHeader) - 1);
        };
        // The title stays while the rest scrolls.
        var settings = Ui.Add(settingsPage, new ScrollPanel(), 0, SettingsHeader, WindowWidth - SidebarWidth, WindowHeight - SettingsHeader);
        settings.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        Ui.Style(settings, () => settings.BackColor = Theme.Background);
        logsPage = Ui.Add(this, new LogsPage(), SidebarWidth, 0, WindowWidth - SidebarWidth, WindowHeight);
        updatePage = Ui.Add(this, new UpdatePage(), SidebarWidth, 0, WindowWidth - SidebarWidth, WindowHeight);
        if (demo) updatePage.Fetch = DemoChangelog;
        updatePage.BackClicked = ShowSettings;
        logsPage.BackClicked = ShowSettings;
        updatePage.CheckClicked = () => CheckUpdates(true);
        updatePage.InstallClicked = Install;
        updatePage.RestartClicked = Restart;
        updatePage.SkipClicked = () =>
        {
            if (!demo) Updater.Skipped = available;
            Log.Add("", "you", "Skip version " + available);
            checkText.Text = "Version " + available + " skipped";
            ShowUpdate(null);
            if (updatePage.FromSettings) ShowSettings(); else Pick(selected);
        };
        Ui.Text(settingsPage, "Settings", 20, 14, () => Theme.Text, 13.5f, Ui.Semibold);

        const int rowHeight = Ui.RowHeight;
        int sectionTop = 12;
        var look = Rows.Section(settings.Sheet, "Appearance", ref sectionTop, new RoundedBox(), 3 * rowHeight);
        Rows.Row(look, 0, "Theme", "");
        themePicker = Ui.Add(look, new SegmentedPicker { Items = new[] { "System", "Dark", "Light" }, AccessibleName = "Theme" },
            Rows.Width - Rows.Inset - 240, (rowHeight - 32) / 2, 240, 32);
        themePicker.Picked += i => { Theme.Mode = Theme.Modes[i]; ShowThemeHint(); };
        accentHint = Rows.Row(look, rowHeight, "Accent color", "").Hint;
        accentPicker = Ui.Add(look, new SegmentedPicker { Items = new[] { "G-Lite", "Windows", "Custom" }, AccessibleName = "Accent color" },
            Rows.Width - Rows.Inset - 240, rowHeight + (rowHeight - 32) / 2, 240, 32);
        // Custom opens the colour dialog, again when it's already picked.
        accentPicker.Picked += i => { if (i == 2) ChooseAccent(); else Theme.AccentMode = Theme.Accents[i]; ShowThemeHint(); };
        Rows.Row(look, 2 * rowHeight, "Device pictures", "");
        var picturesToggle = Ui.Add(look, new Toggle { Checked = DevicePage.PicturesShown, AccessibleName = "Device pictures" },
            Rows.Width - Rows.Inset - 40, 2 * rowHeight + (rowHeight - 22) / 2, 40, 22);
        picturesToggle.Changed += () =>
        {
            DevicePage.PicturesShown = picturesToggle.Checked;
            foreach (var page in pages.Values.OfType<DevicePage>()) page.PicturesChanged();
        };

        var updatesBox = Rows.Section(settings.Sheet, "Updates", ref sectionTop, new RoundedBox(), 3 * rowHeight);
        Rows.Row(updatesBox, 0, "Check for updates automatically", "");
        checkToggle = Ui.Add(updatesBox, new Toggle { Checked = Updater.CheckForUpdates, AccessibleName = "Check for updates automatically" },
            Rows.Width - Rows.Inset - 40, (rowHeight - 22) / 2, 40, 22);
        checkToggle.Changed += () => Updater.CheckForUpdates = checkToggle.Checked;
        Rows.Row(updatesBox, rowHeight, "Install updates automatically", "");
        autoToggle = Ui.Add(updatesBox, new Toggle { Checked = Updater.Auto, AccessibleName = "Install updates automatically" },
            Rows.Width - Rows.Inset - 40, rowHeight + (rowHeight - 22) / 2, 40, 22);
        autoToggle.Changed += () => Updater.Auto = autoToggle.Checked;
        checkText = Rows.Row(updatesBox, 2 * rowHeight, "Version " + Application.ProductVersion, "").Hint;
        var checkNow = Ui.Add(updatesBox, new FlatButton { Text = "Check for updates" }, Rows.Width - Rows.Inset - 180, 2 * rowHeight + (rowHeight - 32) / 2, 180, 32);
        checkNow.Click += (s, e) => { ShowUpdatePage(true); CheckUpdates(true); };

        var start = Rows.Section(settings.Sheet, "Startup", ref sectionTop, new RoundedBox(), 2 * rowHeight);
        Rows.Row(start, 0, "Run on startup", "");
        runToggle = Ui.Add(start, new Toggle { AccessibleName = "Run on startup" }, Rows.Width - Rows.Inset - 40, (rowHeight - 22) / 2, 40, 22);
        runToggle.Changed += () => SetStartup(runToggle.Checked);
        Rows.Row(start, rowHeight, "Start minimized in tray", "");
        var minimizedToggle = Rows.Toggle(start, rowHeight, "Start minimized in tray");
        minimizedToggle.Checked = StartMinimized;
        minimizedToggle.Changed += () => StartMinimized = minimizedToggle.Checked;

        var services = new ServicesBox(demo);
        // Keys Logi Options+ diverted are dead once it's gone (docs/mx-key-bindings.md).
        LogitechSoftware.Stopped += id => { if (id == "optionsplus") foreach (var page in pages.Values.OfType<OtherDevicePage>()) page.ReleaseKeys(); };
        Rows.Section(settings.Sheet, "Services", ref sectionTop, services, ServicesBox.DesignHeight);

        var logsBox = Rows.Section(settings.Sheet, "Logs", ref sectionTop, new RoundedBox(), 2 * rowHeight);
        Rows.Row(logsBox, 0, "Enable logging", "");
        logToggle = Rows.Toggle(logsBox, 0, "Enable logging");
        logToggle.Changed += () => Log.On = logToggle.Checked;
        Rows.Row(logsBox, rowHeight, "Logs", "");
        var showLogs = Rows.Place(logsBox, rowHeight, new FlatButton { Icon = "lines", Text = "Show logs" }, 180, 32);
        showLogs.Click += (s, e) => ShowLogs();
        // Last, since its height changes as battery icons are added and removed.
        var traySection = Ui.Add(settings.Sheet, new TraySection(() => found), 0, sectionTop, Rows.Width + 40, 0);
        traySection.Changed += () => { if (TrayIcons != null) TrayIcons.Reload(); RefreshTray(); };
        traySection.Resized += () => settings.Fit(traySection.Bottom);
        traySection.Build();

        foreach (var page in new Control[] { empty, settingsPage, logsPage, updatePage }) { Ui.Stretch(page); Watch(page); }
        // The pages' top left corner is rounded into the sidebar and the title bar, which share a colour, its arc in the border's
        // colour, from the sidebar's line to the one along the top of the pages (topLine). One pixel into the sidebar, so the arc
        // starts on its line. Both are kept on top of the pages and placed by PlaceTop.
        corner = Ui.Add(this, new Control(), SidebarWidth - 1, 0, 8, 8);
        corner.Paint += (s, e) =>
        {
            e.Graphics.Clear(Theme.Sidebar);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(Theme.Background)) e.Graphics.FillEllipse(brush, 0, 0, 2 * corner.Width, 2 * corner.Height);
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawArc(pen, 0, 0, 2 * corner.Width, 2 * corner.Height, 180, 90);
        };
        topLine = Ui.Add(this, new Control(), SidebarWidth + 7, 0, WindowWidth - SidebarWidth - 7, 1);
        Ui.Style(topLine, () => topLine.BackColor = Theme.Border);
        topLine.BringToFront();
        Theme.Changed += Restyle;
        ShowThemeHint();
        ShowUpdate(null);
        built = true;
        Rescale(WindowHelpers.At(Point.Empty));
    }


    void Restyle()
    {
        Ui.Restyle();
        foreach (var page in pages.Values.OfType<DevicePage>()) page.Restyle();
        StyleFrame();
        ShowThemeHint();
        Invalidate(true);
        if (TrayMenu != null) TrayMenu.BackColor = Theme.Card;
    }

    void ShowThemeHint()
    {
        var mode = Theme.Mode;
        themePicker.Index = Array.IndexOf(Theme.Modes, mode);
        var accent = Theme.AccentMode;
        accentPicker.Index = Array.IndexOf(Theme.Accents, accent);
        accentHint.Text = accent == "custom" ? "In both themes" : "";
    }

    // Cancelled, the accent stays as it was.
    void ChooseAccent()
    {
        using (var dialog = new ColorDialog { FullOpen = true, Color = Theme.Accent })
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                Theme.CustomAccent = dialog.Color.ToArgb() & 0xFFFFFF;
                Theme.AccentMode = "custom";
            }
        Activate();
        ShowThemeHint();
    }

    Control Current
    {
        get { Control page; return selected != null && pages.TryGetValue(selected, out page) ? page : null; }
    }

    void Pick(string key)
    {
        if (key == null || !pages.ContainsKey(key)) key = found.Count > 0 ? found[0].Key : null;
        bool changed = key != selected;
        selected = key;
        settingsPage.Visible = false;
        settingsButton.On = false;
        settingsButton.Invalidate();
        logsPage.Close();
        HideUpdatePage();
        foreach (var pair in pages) pair.Value.Visible = pair.Key == key;
        empty.Visible = key == null;
        foreach (var i in items) { i.Value.On = i.Key == key; i.Value.Invalidate(); }
        DeviceListItem picked;
        if (changed && key != null && items.TryGetValue(key, out picked)) deviceList.Reveal(picked);
        if (Visible) ShowPage(Current);
    }

    void ShowPage(Control page)
    {
        if (shown == page) return;
        if (shown is IPage && !shown.IsDisposed) ((IPage)shown).Hidden();
        shown = page;
        if (shown is IPage) ((IPage)shown).Shown();
    }

    void ShowSettings()
    {
        runToggle.Checked = StartupOn();
        checkToggle.Checked = Updater.CheckForUpdates;
        autoToggle.Checked = Updater.Auto;
        logToggle.Checked = Log.On;
        ShowThemeHint();
        foreach (var page in pages.Values) page.Visible = false;
        empty.Visible = false;
        logsPage.Close();
        HideUpdatePage();
        settingsPage.Visible = true;
        foreach (var i in items.Values) { i.On = false; i.Invalidate(); }
        settingsButton.On = true;
        settingsButton.Invalidate();
    }

    void ShowLogs()
    {
        if (logsPage.Visible) return;
        foreach (var page in pages.Values) page.Visible = false;
        empty.Visible = false;
        settingsPage.Visible = false;
        HideUpdatePage();
        foreach (var i in items.Values) { i.On = false; i.Invalidate(); }
        logsPage.Open();
        // Logs opens from Settings, which stays lit.
        settingsButton.On = true;
        settingsButton.Invalidate();
    }

    void ShowUpdatePage(bool fromSettings)
    {
        foreach (var page in pages.Values) page.Visible = false;
        empty.Visible = false;
        settingsPage.Visible = false;
        settingsButton.On = false;
        settingsButton.Invalidate();
        logsPage.Close();
        foreach (var i in items.Values) { i.On = false; i.Invalidate(); }
        if (!fromSettings && available != null && ready == null && !updatePage.Busy && updatePage.State != "failed")
            updatePage.Available(available);
        updatePage.FromSettings = fromSettings;
        updatePage.Visible = true;
        updateButton.On = !fromSettings;
        updateButton.Invalidate();
    }

    void HideUpdatePage()
    {
        updatePage.Visible = false;
        updateButton.On = false;
        updateButton.Invalidate();
    }

    static string DeviceLabel(FoundDevice found) { return found.ShortName == "" ? found.Name : found.ShortName; }

    T Place<T>(Control parent, T control, int x, int y, int width, int height) where T : Control
    {
        Ui.Add(parent, control, x, y, width, height);
        if (scale != 1) control.Scale(new SizeF(scale, scale));
        return control;
    }

    public void Rescan()
    {
        if (scanning || !IsHandleCreated) return;
        scanning = true;
        scanButton.Text = "Scanning…";
        scanButton.Enabled = false;
        Task.Run(() =>
        {
            List<FoundDevice> list;
            try { list = demo ? DemoDevices.Scan() : Devices.Scan(); }
            catch (Exception) { list = new List<FoundDevice>(); }
            BeginInvoke((Action)(() => Apply(list)));
        });
    }

    public void ReadBatteries()
    {
        if (demo || (DateTime.UtcNow - batteriesRead).TotalSeconds < 5) return;
        var due = found
            .Where(device => !device.Asleep && device.Path != null && !device.Hidpp10
                && (!device.PlainHid && device.BatteryFeature != 0 || device.IsA50X && device.Battery >= 0 || device.IsBridgedHeadset || device.IsG735
                    || device.IsG321))
            .ToList();
        if (scanning || reading || due.Count == 0) return;
        reading = true;
        batteriesRead = DateTime.UtcNow;
        Task.Run(() =>
        {
            var read = due.Select(device => new { device, now = Devices.ReadBattery(device) }).ToList();
            BeginInvoke((Action)(() =>
            {
                reading = false;
                foreach (var entry in read) if (entry.now != null) ShowBattery(entry.device, entry.now);
                if (read.Any(entry => entry.now == null)) RescanSoon();
            }));
        });
    }

    void RescanSoon()
    {
        rescanSoon.Stop();
        rescanSoon.Start();
    }

    void ShowBattery(FoundDevice device, FoundDevice reading)
    {
        if (!found.Contains(device)) return;
        LogHeadset(device, device.Battery, reading.Battery);
        // A 0x1000 device may not give its level while it charges: the last one stays.
        if (reading.Battery >= 0 || !reading.Charging) device.Battery = reading.Battery;
        device.Charging = reading.Charging;
        device.Millivolts = reading.Millivolts;
        device.BatteryFromVoltage = reading.BatteryFromVoltage;
        // 0x1004 says with each reading whether it's only a level; 0x1000's count is read once, by the scan.
        if (device.BatteryId == 0x1004) device.BatteryLevels = reading.BatteryLevels;
        DeviceListItem item;
        if (items.TryGetValue(device.Key, out item)) { item.Level = device.Level; item.Value = device.BatteryText; item.Invalidate(); }
        Control page;
        if (pages.TryGetValue(device.Key, out page))
        {
            if (page is DevicePage) ((DevicePage)page).SetFound(device);
            else ((InfoPage)page).SetFound(device);
        }
        RefreshTray();
    }

    // In the log for every device behind a receiver, with its time: a wireless device drops its link when it sleeps or turns off,
    // so this is how a sleep timeout shows.
    void LogLink(string path, byte index, bool up)
    {
        var device = found.FirstOrDefault(candidate => candidate.Path == path && candidate.Index == index);
        Log.Add(device != null ? DeviceLabel(device) : "Device " + index, up ? "found" : "lost", up ? "link up" : "link lost");
    }

    // A dongle answers the same for a headset that's off and one it hasn't linked to yet: the times tell them apart.
    static void LogHeadset(FoundDevice device, int before, int now)
    {
        if (!device.IsBehindDongle || before < 0 == now < 0) return;
        Log.Add(DeviceLabel(device), now < 0 ? "lost" : "found", now < 0 ? "headset not answering" : "headset answering, battery " + now + "%");
    }

    void Reconnected(string path, byte index)
    {
        var device = found.FirstOrDefault(candidate => candidate.Path == path && candidate.Index == index);
        Control page;
        if (device != null && pages.TryGetValue(device.Key, out page) && page is DevicePage) ((DevicePage)page).Reconnected();
    }

    void Heard(string path, byte[] report)
    {
        // The A50 X's base station: its events have software id 0 too (A50XPage.Heard).
        if (report.Length == A50XBaseStation.ReportLength && report[0] == 0x02 && report[1] == 0x0C)
        {
            if ((report[5] & 0x0F) != 0) return;
            BeginInvoke((Action)(() =>
            {
                var device = found.FirstOrDefault(candidate => candidate.Path == path && candidate.IsA50X);
                Control page;
                if (device == null || !pages.TryGetValue(device.Key, out page) || !(page is A50XPage)) return;
                // LibreHub saw only the percentage in a battery event: charging stays as last read.
                int battery = ((A50XPage)page).Heard(report);
                if (battery >= 0) ShowBattery(device, new FoundDevice { Battery = battery, Charging = device.Charging });
            }));
            return;
        }
        if (report[0] == A30Dongle.ReportId || report[0] == A30Dongle.LongReportId)
        {
            var message = A30Dongle.Message(report);
            if (message == null) { A30Protocol.KeepUnread(report); return; }
            BeginInvoke((Action)(() =>
            {
                var device = found.FirstOrDefault(candidate => candidate.Path == path && candidate.IsA30);
                if (device == null) return;
                A30Protocol.Keep(message);
                var battery = A30Protocol.BatteryHeard(message);
                if (battery != null) ShowBattery(device, battery);
                Control page;
                if (pages.TryGetValue(device.Key, out page) && page is A30Page) ((A30Page)page).Heard(message);
            }));
            return;
        }
        if (report[0] == 0x10 && report[2] == 0x41)
        {
            // A device that connects again may have been off too briefly for the scan to see it gone (a G515 turned off and on), so
            // its page sends again what it forgot.
            bool up = Devices.LinkUp(report);
            BeginInvoke((Action)(() =>
            {
                LogLink(path, report[1], up);
                if (up) Reconnected(path, report[1]);
            }));
            BeginInvoke((Action)RescanSoon);
            return;
        }
        // Events have software id 0; replies to G-Lite's own calls don't.
        if (report[0] != 0x11 || (report[3] & 0x0F) != 0) return;
        BeginInvoke((Action)(() =>
        {
            var device = found.FirstOrDefault(candidate => candidate.Path == path && candidate.Index == report[1] && !candidate.Asleep
                && candidate.BatteryFeature != 0 && candidate.BatteryFeature == report[2]);
            if (device == null || report[3] != 0x00)
            {
                var sender = found.FirstOrDefault(candidate => candidate.Path == path && candidate.Index == report[1] && !candidate.Asleep);
                Control page;
                if (sender != null && pages.TryGetValue(sender.Key, out page) && page is MousePage)
                    ((MousePage)page).Heard(report[2], report[3] >> 4);
                if (sender != null && pages.TryGetValue(sender.Key, out page) && page is KeyboardPage)
                    ((KeyboardPage)page).Heard(report[2], report[3] >> 4, report);
                if (sender != null && pages.TryGetValue(sender.Key, out page) && page is MicPage) ((MicPage)page).Heard(report);
                return;
            }
            var now = new FoundDevice { Name = device.Name, Path = device.Path, BatteryId = device.BatteryId };
            Devices.Decode(now, report.Skip(4).ToArray());
            // A headset just switched on may not answer yet: the scan shows its battery, and its screen is read then (DevicePage.SetFound).
            if (now.BatteryId == 0x1F20 && device.Battery < 0 && now.Battery >= 0) { RescanSoon(); return; }
            if (now.BatteryFromVoltage) Devices.Remember(now, DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute);
            ShowBattery(device, now);
        }));
    }

    void Listen(List<FoundDevice> list)
    {
        // A HID++ 1.0 device on its cable (index 0) isn't watched; one behind a receiver (the G700) is,
        // for the receiver's 0x41 connect events.
        var paths = list
            .Where(device => device.Path != null && !device.PlainHid && !(device.Hidpp10 && device.Index == 0))
            .Select(device => device.Path)
            .Distinct()
            .OrderBy(path => path)
            .ToList();
        var widePaths = list.Where(device => device.IsA50X || device.IsA30).Select(device => device.Path).Distinct().OrderBy(path => path).ToList();
        var key = string.Join("|", paths.Concat(widePaths));
        if (key == watched && (watch == null || !watch.Ended)) return;
        watched = key;
        if (watch != null) watch.Dispose();
        watch = paths.Count + widePaths.Count == 0 ? null : new DeviceWatcher(paths, widePaths, Heard);
    }

    void Apply(List<FoundDevice> list)
    {
        scanning = false;
        scanButton.Text = "Scan devices";
        scanButton.Enabled = true;
        empty.Searching(false);
        var keys = new HashSet<string>(list.Select(device => device.Key));
        var before = new HashSet<string>(found.Select(device => device.Key));
        foreach (var device in list.Where(device => !before.Contains(device.Key)))
            Log.Add(DeviceLabel(device), "found",
                device.Link + device.Slot + (device.WirelessId != 0 ? ", ID " + device.WirelessId.ToString("X4") : "")
                    + (device.Asleep ? ", asleep" : "") + (device.IsBehindDongle && device.Battery < 0 ? ", headset not answering" : ""));
        foreach (var device in found.Where(device => !keys.Contains(device.Key))) Log.Add(DeviceLabel(device), "lost", device.Link);
        foreach (var device in list)
            foreach (var known in found.Where(known => known.Key == device.Key)) LogHeadset(device, known.Battery, device.Battery);
        // As in ShowBattery.
        foreach (var device in list.Where(device => device.Battery < 0 && device.Charging))
            device.Battery = found.Where(known => known.Key == device.Key).Select(known => known.Battery).DefaultIfEmpty(-1).First();
        found = list;
        // Heard since the scan began.
        foreach (var device in list.Where(device => device.IsA30 && !demo))
        {
            device.Battery = A30Protocol.LastBattery.Battery;
            device.Charging = A30Protocol.LastBattery.Charging;
        }
        foreach (var stale in pages.Keys.Where(stale => !keys.Contains(stale)).ToList()) Remove(stale);
        int y = 0;
        var made = new List<DevicePage>();
        foreach (var device in list)
        {
            var type = PageFor(device);
            Control page;
            if (pages.TryGetValue(device.Key, out page) && page.GetType() != type) { Remove(device.Key); page = null; }
            if (page == null)
            {
                page = MakePage(device, type);
                Ui.Stretch(page);
                Place(this, page, SidebarWidth, 0, WindowWidth - SidebarWidth, WindowHeight);
                Watch(page);
                page.Visible = false;
                pages[device.Key] = page;
                if (page is KeyboardPage && note != null) { ((KeyboardPage)page).Note = note; note = null; }
                if (page is DevicePage) made.Add((DevicePage)page);
            }
            else if (page is DevicePage) ((DevicePage)page).SetFound(device);
            else ((InfoPage)page).SetFound(device);
            DeviceListItem item;
            if (!items.TryGetValue(device.Key, out item))
            {
                var key = device.Key;
                item = Place(deviceList.Sheet, new DeviceListItem(), 10, y, SidebarInnerWidth, 46);
                item.Click += (s, e) => Pick(key);
                items[key] = item;
            }
            item.TabIndex = list.IndexOf(device);
            item.Title = device.ShortName;
            item.Subtitle = device.Subtitle;
            item.Level = device.Level;
            item.Value = device.BatteryText;
            item.Icon = device.IsG560 ? "speaker"
                : device.Kind == "light" || device.Kind == "keyboard" || device.Kind == "mouse" || device.Kind == "headset"
                    || device.Kind == "microphone" || device.Kind == "wheel" ? device.Kind
                : "device";
            item.AccessibleName = device.ShortName;
            item.Location = new Point(S(10), S(y));
            item.Invalidate();
            y += 50;
        }
        deviceList.Fit(S(Math.Max(0, y - 4)));
        noneText.Text = "No device found";
        noneText.Visible = list.Count == 0;
        corner.BringToFront();
        topLine.BringToFront();
        sleepers.Enabled = list.Any(device => device.Asleep && !Devices.Shorts.ContainsKey(device.Path ?? ""));
        if (!demo) Listen(list);
        if (!settingsPage.Visible && !logsPage.Visible && !updatePage.Visible) Pick(selected);
        foreach (var page in made) if (page != shown) page.LoadToSendAgain();
        RefreshTray();
    }

    static Type PageFor(FoundDevice found)
    {
        var support = DeviceTable.For(found);
        return support == null ? typeof(InfoPage) : support.Screen;
    }

    Control MakePage(FoundDevice found, Type type)
    {
        var support = DeviceTable.For(found);
        if (support == null || support.Screen != type) return new InfoPage(found, Rescan);
        Hidpp demoDevice = null;
        if (demo && !demoDevs.TryGetValue(found.Key, out demoDevice))
            demoDevs[found.Key] = demoDevice = support.Fake != null ? support.Fake(found) : fake;
        var page = support.Make(found, demoDevice);
        // The demo listens to no device.
        if (demoDevice is FakeA30)
            ((FakeA30)demoDevice).Answer = message => { if (page.IsHandleCreated) page.BeginInvoke((Action)(() => ((A30Page)page).Heard(message))); };
        return page;
    }

    void Remove(string key)
    {
        var page = pages[key];
        if (shown == page) { if (page is IPage) ((IPage)page).Hidden(); shown = null; }
        pages.Remove(key);
        page.Dispose();
        Ui.Forget();
        DeviceListItem item;
        if (items.TryGetValue(key, out item)) { items.Remove(key); item.Dispose(); }
    }

    void WaitAll(int milliseconds) { Task.WaitAll(pages.Values.OfType<IPage>().Select(page => page.Queue).ToArray(), milliseconds); }

    int S(float value) { return (int)Math.Round(value * scale); }

    bool Rescale(float newScale)
    {
        if (newScale == scale) return false;
        float ratio = newScale / scale;
        var client = ClientSize;
        SuspendLayout();
        // The form grows first while Scale runs: sized then, the sidebar moved its bottom-anchored buttons down by the growth before
        // they were scaled too, out of the window at 150%.
        rescaling = Ui.Rescaling = true;
        try { Scale(new SizeF(ratio, ratio)); }
        finally { rescaling = Ui.Rescaling = false; }
        scale = newScale;
        Ui.DpiScale = newScale;
        Ui.Refont();
        ResumeLayout();
        if (built && WindowState != FormWindowState.Minimized) FitWindow();
        // Each page lays out once, now that it's at the new scale (DevicePage.OnLayout waits while Ui.Rescaling).
        foreach (var page in pages.Values.Concat(new Control[] { empty, settingsPage, logsPage, updatePage })) page.PerformLayout();
        // WinForms sizes the frame at the system's DPI, so the client size is set from the frame the window has.
        if (WindowState == FormWindowState.Normal)
            Size += new Size((int)Math.Round(client.Width * ratio) - ClientSize.Width,
                (int)Math.Round(client.Height * ratio) - ClientSize.Height);
        Invalidate(true);
        RefreshIcons();
        return true;
    }

    public void RefreshIcons()
    {
        int bigPixels = S(32);
        RefreshTray();
        if (bigPixels != bigSize) { bigSize = bigPixels; Icon = Logo.MakeIcon(bigPixels); }
    }

    void RefreshTray()
    {
        if (TrayIcons != null) TrayIcons.Update(found);
    }

    // The corner and the top line follow the sidebar's width and the window's.
    void PlaceTop()
    {
        corner.Location = new Point(side.Width - 1, 0);
        // 1 pixel, not scaled with the window (2 at 150%).
        topLine.Bounds = new Rectangle(corner.Right, 0, Math.Max(0, ClientSize.Width - corner.Right), 1);
    }

    // A page takes the window right of the sidebar; its controls follow its width (Ui.Stretch).
    Rectangle PageBounds { get { return new Rectangle(side.Width, 0, ClientSize.Width - side.Width, ClientSize.Height); } }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!built || rescaling || WindowState == FormWindowState.Minimized) return;
        shownState = WindowState;
        FitWindow();
    }

    // The sidebar, the top line and the shown page to the window's size.
    void FitWindow()
    {
        side.Height = ClientSize.Height;
        PlaceTop();
        FitList();
        foreach (var page in pages.Values.Concat(new Control[] { empty, settingsPage, logsPage, updatePage }))
            if (page.Visible) page.Bounds = PageBounds;
    }

    // Only the shown page follows the window's size; a hidden one is sized when it's shown.
    void Watch(Control page)
    {
        page.VisibleChanged += (s, e) => { if (page.Visible) page.Bounds = PageBounds; };
        page.Bounds = PageBounds;
    }

    // The title bar takes the sidebar's colour (Windows 11) or Windows' dark or light one (Windows 10).
    void StyleFrame()
    {
        WindowHelpers.Border(this, Theme.Border);
        WindowHelpers.TitleBar(this, Theme.Sidebar, Theme.Text, !Theme.Light);
    }

    protected override void WndProc(ref Message message)
    {
        // Moved or resized by hand (between WM_ENTERSIZEMOVE and WM_EXITSIZEMOVE, which a click on the title bar sends too), so ShowPanel
        // leaves the window where it is from then on.
        if (message.Msg == 0x0231) movingFrom = Bounds;
        if (message.Msg == 0x0232 && Bounds != movingFrom) moved = true;
        if (message.Msg == 0x0024)
        {
            base.WndProc(ref message);
            // The smallest window holds the layout at its scale, with the frame it has now. Minimized, the window has no client area
            // to measure the frame from, so Windows' own limit stays.
            if (ClientSize.Width > 0)
            {
                Marshal.WriteInt32(message.LParam, 24, side.Width + S(WindowWidth - SidebarWidth) + Width - ClientSize.Width);
                Marshal.WriteInt32(message.LParam, 28, S(WindowHeight) + Height - ClientSize.Height);
            }
            return;
        }
        // Windows' suggested bounds keep the client size scaled, with the frame at the new DPI.
        if (message.Msg == WindowHelpers.DpiChanged && Rescale(WindowHelpers.FromMessage(message)) && WindowState == FormWindowState.Normal)
            Bounds = Rectangle.FromLTRB(Marshal.ReadInt32(message.LParam, 0), Marshal.ReadInt32(message.LParam, 4),
                Marshal.ReadInt32(message.LParam, 8), Marshal.ReadInt32(message.LParam, 12));
        Presence.Power(message);
        if (message.Msg == 0x0219 && !demo) RescanSoon();
        base.WndProc(ref message);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (shown is KeyboardPage) ((KeyboardPage)shown).CheckKeyboard();
    }

    // For a start by hand: Windows' own (--tray) always stays in the tray, and one after an update (--restart) shows the window.
    static bool StartMinimized
    {
        get { return Settings.Get("start-minimized") == "1"; }
        set { Settings.Set("start-minimized", value ? "1" : "0"); }
    }

    void SetStartup(bool on)
    {
        if (demo) return;
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) key.SetValue("GLite", "\"" + Application.ExecutablePath + "\" --tray");
            else key.DeleteValue("GLite", false);
        using (var key = Registry.CurrentUser.CreateSubKey(ApprovedKey))
            if (on) key.SetValue("GLite", new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
            else key.DeleteValue("GLite", false);
    }

    static bool StartupOn()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            if (key == null || key.GetValue("GLite") == null) return false;
        using (var key = Registry.CurrentUser.OpenSubKey(ApprovedKey))
        {
            var value = key == null ? null : key.GetValue("GLite") as byte[];
            return value == null || value.Length == 0 || (value[0] & 1) == 0;
        }
    }

    void ToggleView()
    {
        if (view == null)
        {
            view = new KeyboardView(new FakeHidpp(), KeyLayout.Load("g515-tkl.json"));
            view.VisibleChanged += (s, e) => wantView = view.Visible;
        }
        if (view.Visible) view.Hide(); else ShowView();
    }

    void ShowView()
    {
        var workArea = Screen.FromControl(this).WorkingArea;
        view.StartPosition = FormStartPosition.Manual;
        view.Rescale(scale);
        view.Location = new Point(Math.Max(workArea.Left, Left - view.Width - S(8)), Math.Max(workArea.Top, Top));
        view.Show();
    }

    void ShowUpdate(string version)
    {
        if (updatePage.Busy || ready != null) return;
        available = version;
        ShowRow(version != null ? "Update available" : null, "download", null);
        if (version != null) updatePage.Available(version);
    }

    public string Available { get { return available ?? (ready != null ? ready + " installed" : null); } }


    public void CheckUpdates(bool manual)
    {
        if (manual) { checkText.Text = "Checking for updates…"; updatePage.Checking(); }
        Task.Run(() =>
        {
            string version = null, error = null;
            if (demo) { Thread.Sleep(800); version = DemoVersion(); }
            else try { version = Updater.Latest(); } catch (Exception ex) { error = ex.Message; }
            BeginInvoke((Action)(() => GotVersion(version, error, manual)));
        });
    }

    void GotVersion(string version, string error, bool manual)
    {
        if (error != null) Log.Add("", "update", "Couldn't check for updates: " + error);
        else if (version != null)
            Log.Add("", "update", !Updater.IsNewerVersion(version, Application.ProductVersion)
                ? "Checked for updates: " + version + " is the latest"
                : "Version " + version + " is available" + (!manual && !demo && version == Updater.Skipped ? ", skipped" : ""));
        if (ready != null)
        {
            if (manual) { checkText.Text = "Version " + ready + " installed. Restart G-Lite to use it."; updatePage.Ready(ready); }
            return;
        }
        if (error != null)
        {
            if (manual) { checkText.Text = "Couldn't check for updates: " + error; updatePage.CheckFailed(error); }
            return;
        }
        if (version == null || !Updater.IsNewerVersion(version, Application.ProductVersion))
        {
            if (manual) { checkText.Text = "G-Lite is up to date"; updatePage.Current(); }
            return;
        }
        if (!manual && !demo && version == Updater.Skipped) return;
        if (!manual && Updater.Auto) { Install(version); return; }
        if (manual) checkText.Text = "Version " + version + " is available";
        ShowUpdate(version);
    }

    void ShowRow(string text, string icon, string label)
    {
        rowShown = text != null;
        updateButton.Visible = rowShown;
        if (rowShown) { updateButton.Text = text; updateButton.Icon = icon; updateButton.Invalidate(); }
        labelShown = label != null;
        readyText.Text = label ?? "";
        readyText.Visible = labelShown;
        FitList();
    }

    void FitList()
    {
        // The list ends above the line over the buttons at the bottom.
        int bottom = (labelShown ? navTop - 40 - 20 : rowShown ? navTop - 40 : navTop) - ButtonsGap - 4;
        deviceList.Height = side.Height - S(WindowHeight - bottom + ListTop);
        side.Invalidate();
    }

    void Ready(string version)
    {
        ready = version;
        available = null;
        ShowRow("Restart G-Lite", "refresh", "Version " + version + " installed");
        updatePage.Ready(version);
    }

    void Restart()
    {
        if (demo) { updatePage.Note("Demo: G-Lite would restart now", false); return; }
        Log.Add("", "you", "Restart G-Lite to use " + ready);
        try { Updater.Restart(); }
        catch (Exception ex)
        {
            Log.Add("", "error", "Couldn't restart: " + ex.Message);
            updatePage.Note("Couldn't restart: " + ex.Message + ". Quit G-Lite and open it again.", true);
            ShowUpdatePage(false);
            return;
        }
        HandBack(5000);
        if (TrayIcons != null) TrayIcons.Hide();
        Application.Exit();
    }

    // The daily check can find a version while one downloads.
    void Install(string version)
    {
        if (updatePage.Busy) return;
        available = version;
        Log.Add("", "update", "Downloading " + version + (demo ? " (demo, nothing is downloaded)" : ""));
        ShowRow("Downloading…", "download", null);
        updatePage.Progress(version, -1);
        if (demo) { DemoInstall(version); return; }
        Task.Run(() =>
        {
            try
            {
                Updater.Install(version, percent => BeginInvoke((Action)(() =>
                {
                    ShowRow(percent < 0 ? "Downloading…" : "Downloading " + percent + "%", "download", null);
                    updatePage.Progress(version, percent);
                })));
                BeginInvoke((Action)(() => Ready(version)));
            }
            catch (Exception ex)
            {
                Log.Add("", "error", "Update to " + version + " failed: " + ex.Message);
                BeginInvoke((Action)(() => { ShowRow("Update failed", "download", null); updatePage.Failed(version, ex.Message); }));
            }
        });
    }

    static string DemoVersion()
    {
        var current = Application.ProductVersion;
        int dash = current.IndexOf('-');
        var core = new Version(dash < 0 ? current : current.Substring(0, dash));
        return new Version(core.Major, core.Minor, core.Build + 1) + (dash < 0 ? "" : current.Substring(dash));
    }

    static string DemoChangelog(string version)
    {
        string real = "";
        try
        {
            real = Updater.Changelog(Application.ProductVersion);
            int start = real.IndexOf("\n## ");
            real = start < 0 ? "" : real.Substring(start + 1);
        }
        catch (Exception) { }
        return "## [" + version + "] - " + DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            + "\n\n### Added\n\n- A pretend version, so the update screen can be tried in the demo. Nothing is downloaded or installed.\n\n### Fixed\n\n- The first try fails on purpose, to show what a failed update looks like. Try again works.\n\n"
            + real;
    }

    int demoTries;

    void DemoInstall(string version)
    {
        bool fail = demoTries++ == 0;
        int percent = 0;
        var timer = new System.Windows.Forms.Timer { Interval = 50 };
        timer.Tick += (s, e) =>
        {
            percent += 2;
            if (fail && percent >= 60)
            {
                timer.Dispose();
                Log.Add("", "error", "Update to " + version + " failed: the download doesn't match its checksum (demo)");
                ShowRow("Update failed", "download", null);
                updatePage.Failed(version, "the download doesn't match its checksum, so nothing was changed (demo)");
                return;
            }
            if (percent >= 100)
            {
                timer.Dispose();
                Log.Add("", "update", "Installed " + version + " (demo, nothing changed)");
                Ready(version);
                return;
            }
            ShowRow("Downloading " + percent + "%", "download", null);
            updatePage.Progress(version, percent);
        };
        timer.Start();
    }

    public void SetNote(string text) { note = text; }

    public List<FoundDevice> Listed { get { return found; } }

    public void Open(string key)
    {
        selected = key;
        ShowPanel();
    }

    // Whether the window is open on a device's screen.
    public bool Showing(string key)
    {
        Control page;
        return Visible && WindowState != FormWindowState.Minimized && pages.TryGetValue(key, out page) && page.Visible;
    }

    public void OpenSettings()
    {
        ShowPanel();
        ShowSettings();
    }

    public void ShowPanel()
    {
        if (WindowState == FormWindowState.Minimized) { Show(); WindowState = shownState; }
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Rescale(WindowHelpers.At(moved ? Location : Cursor.Position));
        if (!moved && WindowState == FormWindowState.Normal)
            Location = new Point(Math.Max(workArea.Left, workArea.Right - Width - S(12)),
                Math.Max(workArea.Top, workArea.Bottom - Height - S(12)));
        WindowHelpers.ShowPainted(this);
        if (view != null && wantView) ShowView();
        Activate();
        Pick(selected);
        Rescan();
    }

    void ToTray()
    {
        HidePanel();
        if (TrayIcons == null || Settings.Get("tray-tip-shown") == "1") return;
        TrayIcons.InTray.ShowBalloonTip(3000, "G-Lite", "G-Lite is still running in the tray.", ToolTipIcon.None);
        Settings.Set("tray-tip-shown", "1");
    }

    // The screen shown is left first and every device's queue finished, so what it hands back on leaving (a mouse's light control,
    // a keyboard's lighting) reaches the device: the tray's Quit didn't wait.
    void HandBack(int milliseconds)
    {
        HidePanel();
        foreach (var page in pages.Values.OfType<DevicePage>()) page.ToOnboard();
        WaitAll(EffectStore.Saving ? Math.Max(milliseconds, 15000) : milliseconds);
    }

    public void Quit()
    {
        HandBack(5000);
        Application.Exit();
    }

    public void HidePanel()
    {
        Hide();
        if (shown is IPage) ((IPage)shown).Hidden();
        shown = null;
        BeginInvoke((Action)WindowHelpers.Trim);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--swap") { Environment.ExitCode = Updater.Swap(args[1]); return; }
        if (args.Length >= 3 && args[0] == "--services") { Environment.ExitCode = LogitechSoftware.RunElevated(args); return; }
        WindowHelpers.EnableDpiAwareness();
        bool fresh, demo = args.Contains("--demo");
        DemoDevices.Few = args.Contains("--few");
        // The demo's devices are made up: this PC's Logi Options+ didn't divert their keys.
        if (demo)
        {
            OtherDevicePage.OptionsPlusStopped = () => false;
            LogitechSoftware.Running = () => new List<LogitechSoftware>();
            LogitechSoftware.StopHosts = software => null;
        }
        using (var mutex = new Mutex(true, demo ? "GLiteDemo" : "GLite", out fresh))
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, (demo ? "GLiteDemo" : "GLite") + " show"))
        {
            if (!fresh && args.Contains("--restart"))
                try { fresh = mutex.WaitOne(15000); } catch (AbandonedMutexException) { fresh = true; }
            // Started again while it runs in the tray: that one shows its window, which only the program just started can let it bring to
            // the front.
            if (!fresh)
            {
                if (args.Contains("--tray")) return;
                WindowHelpers.LetOthersActivate();
                show.Set();
                return;
            }
            // The demo's files are its own. Before anything reads a setting.
            if (demo)
            {
                Func<string, string> own = name => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GLite demo " + name);
                Settings.Location = own("settings.txt");
                MacroList.Location = own("macros.txt");
                Backups.Root = own("backups");
                Log.File = own("log.txt");
            }
            Settings.Init();
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Add("", "error", "G-Lite stopped: " + e.ExceptionObject);
            Application.ThreadException += (s, e) =>
            {
                Log.Add("", "error", e.Exception.ToString());
                using (var dialog = new ThreadExceptionDialog(e.Exception)) if (dialog.ShowDialog() == DialogResult.Abort) Application.Exit();
            };
            Theme.Apply();
            Application.EnableVisualStyles();
            Log.Add("", "start", "G-Lite " + Application.ProductVersion + (demo ? " demo" : "") + ", " + Report.Windows());
            if (!demo) Updater.Cleanup();
            var fake = demo ? FakeHidpp.WithKeyBindings() : null;
            var panel = new MainWindow(fake);
            var tray = new NotifyIcon { Visible = true };
            TrayIcons icons = null;
            var menu = new ContextMenuStrip { Renderer = Ui.Menus, ShowImageMargin = false, BackColor = Theme.Card };
            menu.Tag = "round";
            menu.Opened += (s, e) => { WindowHelpers.Corners(menu.Handle, Theme.Border); MenuScroll.ToEnd(menu); };
            MenuScroll.Wheel(menu);
            var self = System.Diagnostics.Process.GetCurrentProcess();
            var lastCpu = TimeSpan.Zero;
            var lastAt = self.StartTime.ToUniversalTime();
            Func<double> measure = () =>
            {
                self.Refresh();
                var cpu = self.TotalProcessorTime;
                var now = DateTime.UtcNow;
                double percent = (cpu - lastCpu).TotalMilliseconds / Math.Max(1, (now - lastAt).TotalMilliseconds)
                    / Environment.ProcessorCount * 100;
                lastCpu = cpu;
                lastAt = now;
                return percent;
            };
            Func<FoundDevice, string> state = device => device.Asleep ? "" : device.Battery >= 0 ? device.BatteryText : "";
            var tip = new TrayTip { Tray = tray };
            tip.Rows = () =>
            {
                var rows = new List<string[]>();
                Func<FoundDevice, string[]> deviceRow = device =>
                    new[] { device.ShortName, state(device), device.Level != -1 ? device.Level.ToString() : "" };
                var pointedDevice = icons.DeviceOf(tip.Tray);
                if (pointedDevice != null) { rows.Add(deviceRow(pointedDevice)); return rows; }
                if (demo) rows.Add(new[] { "G-Lite", "demo" });
                rows.Add(new[] { "CPU", measure().ToString("0.0") + "%" });
                rows.Add(new[] { "RAM", (WindowHelpers.PrivateMemory() >> 20) + " MB" });
                rows.AddRange(panel.Listed.Select(deviceRow));
                if (panel.Available != null) rows.Add(new[] { "Update", panel.Available });
                return rows;
            };
            Action fill = () =>
            {
                menu.Items.Clear();
                foreach (var device in panel.Listed)
                {
                    var key = device.Key;
                    var row = new MenuRow(device.ShortName) { Level = device.Level, Value = state(device) };
                    row.Click += (s, e) => panel.Open(key);
                    menu.Items.Add(row);
                }
                if (panel.Listed.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Scan devices", null, (s, e) => panel.Rescan());
                menu.Items.Add("Settings", null, (s, e) => panel.OpenSettings());
                menu.Items.Add("Quit G-Lite", null, (s, e) => { icons.Hide(); panel.Quit(); });
                float scale = WindowHelpers.At(Cursor.Position);
                menu.Padding = new Padding((int)(4 * scale), (int)(6 * scale), (int)(4 * scale), (int)(6 * scale));
                menu.Items.Insert(0, new ToolStripLabel { AutoSize = false, Height = (int)(5 * scale), Enabled = false });
                foreach (ToolStripItem item in menu.Items)
                    if (item is ToolStripMenuItem)
                        item.Padding = new Padding((int)(6 * scale), (int)(3 * scale), (int)(6 * scale), (int)(3 * scale));
            };
            fill();
            // A battery icon does what the logo does, at that icon, but for its own device: the popup has only that one, and a click
            // opens its screen.
            icons = new TrayIcons(tray, pointed =>
            {
                pointed.MouseMove += (s, e) =>
                {
                    if (menu.Visible) return;
                    // From one icon to the next, it opens again over that one.
                    if (tip.Tray != pointed) { tip.Dismiss(); tip.Tray = pointed; }
                    tip.PointerMoved();
                    panel.ReadBatteries();
                };
                pointed.MouseDown += (s, e) => tip.Dismiss();
                pointed.MouseUp += (s, e) =>
                {
                    if (e.Button != MouseButtons.Right) return;
                    // Refilled while showing, it would keep its old corners and scroll: open it again instead.
                    if (menu.Visible) menu.Close();
                    tip.Dismiss();
                    fill();
                    TrayMenuPlacement.Show(menu, pointed);
                };
                pointed.MouseClick += (s, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    var device = icons.DeviceOf(pointed);
                    if (device != null ? panel.Showing(device.Key) : panel.Visible && panel.WindowState != FormWindowState.Minimized) panel.HidePanel();
                    else if (device != null) panel.Open(device.Key);
                    else panel.ShowPanel();
                };
            });
            panel.CreateControl();
            panel.Handle.ToString();
            panel.TrayIcons = icons;
            panel.TrayMenu = menu;
            panel.RefreshIcons();
            panel.Rescan();
            SystemEvents.DisplaySettingsChanged += (s, e) => panel.RefreshIcons();
            SystemEvents.UserPreferenceChanged += (s, e) => { panel.RefreshIcons(); Theme.Apply(); };
            if (args.Contains("--restart")) panel.SetNote("Successfully updated to v" + Application.ProductVersion);
            if (!demo) using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                var run = key == null ? null : key.GetValue("GLite") as string;
                if (run != null && !run.Contains("--tray")) key.SetValue("GLite", run + " --tray");
            }
            if (!args.Contains("--tray") && (args.Contains("--restart") || !StartMinimized)) panel.ShowPanel();
            else
            {
                var settle = new System.Windows.Forms.Timer { Interval = 15000 };
                settle.Tick += (s, e) => { settle.Dispose(); if (!panel.Visible) WindowHelpers.Trim(); };
                settle.Start();
            }
            Action check = () => { if (Updater.CheckForUpdates) panel.CheckUpdates(false); };
            check();
            var daily = new System.Windows.Forms.Timer { Interval = 24 * 60 * 60 * 1000 };
            daily.Tick += (s, e) => check();
            daily.Start();
            ThreadPool.RegisterWaitForSingleObject(show, (ignored, timedOut) =>
            {
                try { panel.BeginInvoke((Action)panel.ShowPanel); }
                catch (InvalidOperationException) { }
            }, null, -1, false);
            Application.Run();
            icons.Hide();
        }
    }
}
