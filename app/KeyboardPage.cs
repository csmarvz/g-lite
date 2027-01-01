using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using Timer = System.Windows.Forms.Timer;
using System.Windows.Forms;
using Microsoft.Win32;

class KeyboardPage : DevicePage
{
    static readonly int[] IdleSecs = { 0, 15, 30, 60, 120, 300, 600 };
    static readonly string[] IdleText = { "Never", "15 s", "30 s", "1 min", "2 min", "5 min", "10 min" };
    static readonly int[] DimPcts = { 0, 10, 25, 50, 75 };
    static readonly string[] DimText = { "Dark", "10%", "25%", "50%", "75%" };
    static readonly int[] SleepSecs = { 0, 60, 120, 300, 600, 900, 1800 };
    static readonly string[] SleepText = { "Never", "1 min", "2 min", "5 min", "10 min", "15 min", "30 min" };
    static readonly int[] Directions = { 6, 1, 3, 8 }, VerticalDirections = { 6, 1, 7, 2, 3, 8, 0 },
        UpDownDirections = { 6, 1, 7, 2, 3, 8 };
    // "Center out" fits the Direction row's cells only when there are four; with Up and Down they say Out and In.
    static readonly string[] DirText = { "Left", "Right", "Center out", "Center in" },
        VerticalDirText = { "Left", "Right", "Up", "Down", "Out", "In", "All" },
        UpDownDirText = { "Left", "Right", "Up", "Down", "Out", "In" };
    // Design units: the key picture's height, the Direction row's picker (seven cells), the Screen section's zones row.
    const int PictureHeight = 168, DirectionWidth = 336, ZonesHeight = 176, ScreenHeight = ZonesHeight + 4 * Ui.RowHeight,
        NotePadding = 14;
    int[] directionValues;
    readonly Label intensityValue;
    readonly RowText effectText, colorRow, solidRow, directionRow, speedRow, intensityRow, pauseRow, batteryRow, partRow;
    readonly Slider intensity;
    readonly Toggle livePause, liveBattery, solidToggle;
    readonly SegmentedPicker liveDirections;
    const byte ScreenEffect = 0xFE;
    string Remembered { get { return "lighting." + found.SettingsKey; } }
    string Saved { get { return "screen." + found.SettingsKey; } }
    // 1 while the Screen effect runs, the lighting's text while a live effect does.
    string Active { get { return "screen.on." + found.SettingsKey; } }
    string ActiveText { get { return Sampling ? "1" : current.ToText(brightness); } }
    // The Screen effect or a live effect (LiveEffects): G-Lite draws the keys itself, through 0x8081, and nothing can be saved.
    bool Screening { get { return current.Effect == ScreenEffect || LiveEffects.Is(current.Effect); } }
    // The Screen effect itself, with its monitor, zones and Screen box.
    bool Sampling { get { return current.Effect == ScreenEffect; } }
    // A live effect every 40 ms on a cable; without one, every 100 ms, since a G515 over LIGHTSPEED answered busy and looked
    // choppy at 40 (a frame took it 30–39 ms, docs/screen.md).
    int FrameInterval { get { return Sampling ? setup.Interval : found.Link == "USB" ? 40 : 100; } }
    // About 10 messages, the size of a Screen frame the G515 showed in 30–39 ms: Aurora changes nearly every key each frame (about
    // 23 messages on a TKL), which took the G515 longer than the 100 ms between frames.
    const int WirelessKeysPerFrame = 40;
    string EffectName { get { return Sampling ? "Screen" : Info(current.Effect) != null ? Info(current.Effect).Name : "live"; } }
    static EffectInfo Info(byte id) { return G515Profile.EffectById(id) ?? LiveEffects.Info(id); }
    // The Effect dropdown's ids, in order: the keyboards' own effects, then the Screen effect and the live ones on keyboards with 0x8081.
    readonly List<byte> effectIds;
    LiveEffect animation;
    byte animationId;
    KeyField keyField;
    Stopwatch animationClock;
    double lastFrame;
    string animationProblem, runningName = "Screen";
    // The colours last sent by lighting id; only the keys that changed are sent, and all of them every 2 s.
    volatile Dictionary<int, int> sentColors;
    bool individualColors = true;
    // The period and intensity were last set for a live effect, so a keyboard effect picked next takes its own defaults.
    bool liveSettings;
    bool leftScreen;

    readonly KeyboardKinds kind;
    readonly bool live, canScreen;
    List<byte[]> clusters;
    ScreenSettings setup;
    readonly Timer screenTimer = new Timer { Interval = 100 }, snapTimer = new Timer { Interval = 1000 },
        watchTimer = new Timer { Interval = 500 };
    volatile bool sending, failing, statusDirty, layoutDirty, snapping, watching, claimed;
    // Whether the keyboard's Wave lists Up and Down (G915Lighting.Clusters): -1 until read, then 0 or 1 (ApplyWaveDirections).
    volatile int verticalWave = -1;
    // A G515 twice kept answering every per-key frame with busy until it was turned off and on, though claimed again every 6 s
    // (2026-11-22): after a busy frame, the lighting is given back to the keyboard before the next claim, until a release goes
    // through. Untried on a stuck one.
    volatile bool releaseFirst;
    volatile string problem;
    bool released, force, iso, away;
    volatile int idleLevel;
    int watchTicks;
    int battery = -1, layoutCode = -1, selectedZone = 1;
    bool charging;
    DateTime nextBattery, nextTry;
    HashSet<int> present;
    // The Screen effect's colours shown (sampler.Shown) and last sent.
    readonly ScreenSampler sampler = new ScreenSampler();
    int[] sent;
    // The Screen effect's rows in the Lighting box, and the rows under them, which move up while they're hidden, with the box and
    // the section after it. In design units: where Screen's rows start, the box's and all the rows' height with them.
    readonly List<Control> screenRows = new List<Control>();
    readonly Dictionary<Control, int> belowScreen = new Dictionary<Control, int>();
    readonly Control lightBox, lastBox;
    readonly Label lastHeading;
    readonly int screenTop, lightHeight, lastTop, contentHeight;
    int placedLift = -1, placedView = -1;
    readonly Dropdown monitorDropdown;
    readonly ScreenPreview preview;
    readonly ZoneList zoneList;
    readonly FlatButton addZone;
    readonly Slider boostSlider, rateSlider;
    readonly Label boostValue, rateValue;
    readonly Toggle smoothToggle;
    // Startup and shutdown, below the other sections: the startup effect, the demo at startup and the shutdown effect, each shown when
    // the keyboard advertises it (StartupEffect, docs/startup-effect.md). powerOn is what was read, a setting null when the keyboard
    // wouldn't say; null before.
    readonly RowLayout powerRows;
    readonly RoundedBox powerBox;
    readonly int startupRow, demoRow, shutdownRow, rampDownRow;
    readonly Toggle startupToggle, demoToggle, shutdownToggle, rampDownToggle;
    Dictionary<int, bool?> powerOn;
    int placedHeight = -1;
    readonly Action presenceChanged;
    readonly EventHandler exiting;

    Lighting current = new Lighting(), stored, bar;
    int part;
    readonly SegmentedPicker partPicker;
    readonly Toggle perZone;
    const byte Ripple = 0x17;
    bool Parts { get { return kind.Bar != null; } }
    Lighting Viewed { get { return part == 2 && bar != null ? bar : current; } }
    int brightness = 100, storedBrightness = -1;
    bool loading, dirty, unknownStored, broken;
    int previewSequence, edits;
    readonly Timer debounce = new Timer { Interval = 120 };

    // G-Lite's analog settings sent once a change is final, at most every 250 ms while keys step a slider: each send is some 30
    // calls. analogSent: what was last sent from here, so a click that changes nothing sends nothing.
    readonly Timer analogTimer = new Timer { Interval = 250 };
    string analogSent;

    internal override bool Busy { get { return debounce.Enabled || analogTimer.Enabled || sampler.Capturing || base.Busy; } }

    readonly Label lightHead, speedValue, brightValue;
    readonly SegmentedPicker directions;
    readonly Dropdown effects;
    readonly ColorRow colors;
    readonly Slider speed, bright;
    readonly Dropdown idleBox, dimBox, sleepBox;
    readonly int never;
    readonly FlatButton saveButton, backupsButton;
    readonly KeyPicture picture;
    Backups.Entry fix;
    readonly SegmentedPicker slotPicker;
    // A live keyboard with 0x8101 and two profiles or more in its directory (the G515 RAPID TKL's, picked on it with FN+F2 to F4)
    // shows them as P1, P2… in the footer, where the 0x8100 keyboards show M1-M3. Picking one runs it (0x8101 fn 9), the keyboard's
    // own switch is followed (its 0x8101 event, or the state read when the window is activated), and G-Lite's lighting is set again
    // over it. docs/G515-RAPID.md.
    readonly SegmentedPicker filePicker;
    List<OnboardEntry> profileFiles = new List<OnboardEntry>();
    int runningFile;
    volatile byte filesFeature;
    volatile bool checkingFile;
    readonly SegmentedPicker viewPick;
    // The Bindings and Game views' sections, on the same sheet as Settings', shown one view at a time (PlaceSections). The Bindings
    // view's row: the key picked on its picture (pickedSlot), whose binding the keyboard holds.
    readonly ButtonRows buttonRows;
    int pickedSlot = -1;
    // A macro Bind in Onboard macros sent here, on a KeyFiles keyboard: the next key clicked on the picture takes it (placingBody null
    // for none). Its number in the list, and its name for the hint.
    byte[] placingBody;
    int placingNumber;
    string placingName;
    // Settings, Bindings (the keys whose bindings the keyboard holds) or Game mode; views holds the ones this keyboard has, in the
    // picker's order.
    const int SettingsView = 0, KeysView = 1, GameView = 2, AnalogView = 3;
    // The Analog view (null without one, KeyboardKinds.AnalogSwitches): its values start from the running profile's; changed, they're
    // sent live (SetAnalogLive), again on connecting and after a profile run from this screen, never on FN+F5, and dropped when the
    // keyboard switches profiles; analogProfile is what the running profile holds (null until read, or on FN+F5), analogTop the deepest
    // actuation point.
    readonly AnalogSection analog;
    AnalogSettings analogProfile;
    // The keys the keyboard can set (Analog.KeyIds); replaced, never changed in place.
    HashSet<int> analogKeyIds = new HashSet<int>();
    // On a keyboard that stores none (the G512 X): what was set here, kept in settings.txt and sent on each connection; null for none.
    volatile AnalogSettings analogKept;
    string AnalogKey { get { return "analog." + found.SettingsKey; } }
    // 0x8071's index on a keyboard with 0x1B20: its event ends a switch scan, which drops the analog settings (OpenLogi).
    volatile byte scanFeature;
    int analogTop = Analog.DefaultTop;
    readonly List<int> views = new List<int> { SettingsView };
    int openView;
    // The Game view (null without one): the keys the Game mode key turns off besides Windows and Menu, as GameModeKeys codes (USB
    // usages, or a lighting id for the G and media keys). They're live, like a lighting not saved: kept in settings and presets, and sent
    // again whenever a connection opens (Opened), since the keyboard forgets them when it loses power, and when G HUB lets go of the
    // keyboard.
    readonly GameModeSection game;
    // The Bindings view's picture and box (null without one).
    readonly KeyBindingsSection keyBindings;
    // The keys' bindings by slot as edited, and as the keyboard has them (the running profile's G keys; the G515's files, a slot
    // by control index, KeyboardKinds.KeyFiles). They reach the keyboard on Save only. keyNames: each slot's name; keysNote: why a
    // KeyFiles keyboard's bindings can't be changed, null when they can; keyControls: its 0x1B10 control ids.
    // On a keyboard with G keys, each layer's in turn: the G keys, then the same with G-Shift held (G915Lighting.ReadLayers).
    byte[][] keyActions, storedKeyActions;
    string[] keyNames;
    string keysNote;
    int[] keyControls;
    // The picture's key names and lighting ids, in the same order, for the G keys' slots by name.
    List<string> layoutNames;
    List<int> layoutIds;
    // The macros the G keys point to, their bodies by binding (Macros.Read).
    Dictionary<string, byte[]> storedMacros = new Dictionary<string, byte[]>();
    // A keyboard whose G keys take macros made here (KeyboardKinds.SavesMacros, and macro format 1): the Onboard macros view, the
    // model's list of macros (settings.txt), and the profile's sector size; null without.
    readonly MacroList macroList;
    readonly MacrosView macrosView;
    readonly FlatButton macrosButton;
    bool savesMacros, unbinding;
    int sectorSize;
    // The status line's text, for the view, which covers it, to show as it opens.
    string statusText = "";
    bool statusWarn;
    // The sector keyActions were read from, so Save never writes one slot's G keys into another; and the G keys' own edit count, apart
    // from the lighting's edits.
    int gKeysSector, keyEdits;
    // The report rate kept in the profile (KeyboardKinds.SavesReportRate), as picked and as read, 0 when not read, and those the
    // keyboard takes. Edited, saved and dropped with the G keys (keyEdits, gKeysSector). The row shows once it's read.
    int reportRate, storedReportRate;
    int[] reportRates = new int[0];
    readonly RoundedBox rateBox;
    readonly int rateRow;
    readonly RowText rateText;
    readonly SegmentedPicker ratePicker;
    bool RateChanged { get { return reportRate != storedReportRate; } }
    bool ProfileEdited { get { return KeysChanged || RateChanged; } }
    string EditedText { get { return !RateChanged ? kind.SavesReportRate ? "F keys" : "G keys" : KeysChanged ? "F keys and report rate" : "Report rate"; } }
    bool KeysChanged { get { return keyActions != null && storedKeyActions != null && !Bindings.Same(keyActions, storedKeyActions); } }
    List<int> slots = new List<int>();
    int running;
    volatile byte profilesFeature, brightnessFeature;
    volatile bool checkingSlot, checkingBrightness;
    // The keyboard isn't running its onboard profiles (0x8100 fn 2 isn't 1): G HUB switches it off them while it runs (seen on the
    // G815, 2026-11-21), and then fn 4 answers 0, M1-M3 don't show and Save would be refused. Save is off until it runs them again.
    bool takenOver;
    // G HUB or LGS running it then (LeaveHostMode); null when it couldn't be switched back.
    List<LogitechSoftware> takenBy;

    public KeyboardPage(FoundDevice found, Hidpp fake, KeyboardKinds kind)
        : base(found, fake, kind.Keys.Name, "keyboard", kind.Prefix)
    {
        this.kind = kind;
        live = !kind.Saves;
        debounce.Tick += (s, e) => { debounce.Stop(); RefreshControls(); Preview(); };
        if (!live && found.WirelessId != 0) Backups.Move(found.WirelessId.ToString("X4"), BackupId);

        if (!live)
        {
            backupsButton = BackupsButton("keyboard's lighting");
            backupsButton.Click += (s, e) => ShowBackups();
        }
        else if (kind.Profile || kind.SavesRunningProfile)
        {
            backupsButton = BackupsButton("keyboard's profile");
            backupsButton.Click += (s, e) => { if (kind.Profile) ShowProfileBackups(); else ShowRunningBackups(); };
        }

        if (kind.Profile)
        {
            slotPicker = Ui.Add(this, new SegmentedPicker { AccessibleName = "Onboard profile", Visible = false }, 264, 685, 144, 32);
            // The running profile's own M key on the keyboard sends nothing and leaves 0x8071 control as it was (tried on the G815,
            // 2026-11-21), so a live effect can't follow it; picking that profile here stops the effect instead.
            slotPicker.Picked += i => { if (i >= 0 && i < slots.Count) SlotSwitched(slots[i], true, Screening && slots[i] == running); };
            FooterPicker = slotPicker;
            InFooter(slotPicker);
        }
        else if (live && found.Has(0x8101))
        {
            filePicker = Ui.Add(this, new SegmentedPicker { AccessibleName = "Onboard profile", Visible = false }, 264, 685, 144, 32);
            filePicker.Picked += i => { if (i >= 0 && i < profileFiles.Count) FileSwitched(profileFiles[i].Number, true); };
            FooterPicker = filePicker;
            InFooter(filePicker);
        }

        // The picture stays above the rows, which scroll under it.
        picture = Ui.Add(this, new KeyPicture(kind.Keys), 20, BodyTop, Rows.Width, PictureHeight);
        var sheet = UseBody(BodyTop + PictureHeight + PictureGap).Sheet;
        if (Parts)
        {
            picture.Bar = new HashSet<int>(kind.Bar);
            picture.PartPicked += onBar =>
            {
                if (Screening || !Known() || bar == null || openView != SettingsView) return;
                part = onBar ? 2 : 1;
                RefreshControls();
            };
        }

        canScreen = found.Has(0x8081);
        setup = ScreenSettings.FromText(Settings.Get(Saved));
        // Pulsar Point is the G515's own; the keyboards that save the running profile wait for a report of one holding it.
        var offered = G515Profile.Effects.Where(effect => effect.Id != G515Profile.PulsarPoint || kind.Saves).ToList();
        effectIds = offered.Select(effect => effect.Id).ToList();
        var names = offered.Select(effect => effect.Name).ToList();
        if (canScreen)
        {
            effectIds.Add(ScreenEffect);
            names.Add("Screen");
            effectIds.AddRange(LiveEffects.All.Select(effect => effect.Id));
            names.AddRange(LiveEffects.All.Select(effect => effect.Name));
        }

        // Lighting: Per zone and Part on a keyboard with a light bar; Solid color and the two pause switches (Audio's, and every live
        // effect's and Screen's) on one with live effects.
        const int rowHeight = Ui.RowHeight;
        int lightRows = 5 + (Parts ? 2 : 0) + (kind.Intensity || canScreen ? 1 : 0) + (canScreen ? 3 : 0);
        int sectionTop = 0;
        lightHeight = lightRows * rowHeight + (canScreen ? ScreenHeight : 0);
        var light = lightBox = Rows.Section(sheet, "Lighting", ref sectionTop, new RoundedBox(), lightHeight, out lightHead);
        int y = 0;
        if (Parts)
        {
            Rows.Row(light, y, "Per zone", "Keys and light bar apart");
            perZone = Rows.Toggle(light, y, "Lighting per zone");
            perZone.Changed += () => PerZone(perZone.Checked);
            y += rowHeight;
            partRow = Rows.Row(light, y, "Part", "");
            partPicker = Rows.Picker(light, y, "Part", new[] { "Keys", "Light bar" });
            partPicker.Picked += i => { part = i + 1; RefreshControls(); };
            y += rowHeight;
        }
        effectText = Rows.Row(light, y, "Effect", "");
        effects = Rows.Dropdown(light, y, "Effect");
        effects.Items.AddRange(names);
        effects.Badge = i => effectIds[i] == ScreenEffect || LiveEffects.Is(effectIds[i]) ? "Stream" : null;
        effects.Picked += i =>
        {
            byte id = effectIds[i];
            if (id == ScreenEffect || LiveEffects.Is(id))
            {
                part = 0;
                bar = null;
                bool was = Screening;
                byte before = current.Effect;
                var liveInfo = LiveEffects.Info(id);
                current.Effect = id;
                if (liveInfo != null && liveInfo.Speed && (current.Period < liveInfo.MinPeriod || current.Period > liveInfo.MaxPeriod))
                    current.Period = liveInfo.DefaultPeriod;
                // The keyboard's intensity (100) means the most of a live effect's density or height; each starts in the middle.
                if (liveInfo != null && !LiveEffects.Is(before)) current.Intensity = LiveEffects.DefaultIntensity;
                if (liveInfo != null) liveSettings = true;
                if (liveInfo == null || !liveInfo.OffersSolid) current.Solid = false;
                if (liveInfo != null && liveInfo.Direction && before != id) current.Direction = LiveEffects.DefaultDirection(id);
                if (!was) ScreenOn();
                else if (before != id) SoftwareSwitched();
                Changed(true);
                return;
            }
            // A live effect's period and intensity mean something else (Aurora's 20 s turn, Rain's density), so after one, even through
            // the Screen effect, the keyboard's effect starts at its own defaults. A keyboard without the slider always sends 100.
            bool fromLive = liveSettings;
            liveSettings = false;
            if (Screening) ScreenOff();
            var effect = G515Profile.EffectById(id);
            var target = Target();
            target.Effect = effect.Id;
            if (effect.Speed && (fromLive || target.Period < effect.MinPeriod || target.Period > effect.MaxPeriod))
                target.Period = effect.DefaultPeriod;
            if (fromLive || !(kind.Intensity && effect.Intensity)) target.Intensity = 100;
            target.Solid = false;
            if (fromLive && Array.IndexOf(directionValues, target.Direction) < 0) target.Direction = 1;
            Changed(true);
        };
        y += rowHeight;
        // The Screen effect's rows follow Effect, shown only while it runs (PlaceSections). A keyboard without the effect gets them in a
        // box that isn't shown, as the code that uses them doesn't check.
        var screen = canScreen ? light : new RoundedBox();
        int screenY = canScreen ? y : 0;
        screenTop = y;
        // The monitor takes the row's width up to the zone list, down to the bottom of Add and Reset.
        Rows.Row(screen, screenY, "Zones", "");
        preview = Ui.Add(screen, new ScreenPreview { Tag = Ui.Across }, 130, screenY + 14, Rows.Width - Rows.Inset - 140 - 12 - 130, 148);
        preview.Picked += PickZone;
        preview.Done += ScreenChanged;
        zoneList = Ui.Add(screen, new ZoneList(), Rows.Width - Rows.Inset - 140, screenY + 14, 140, 110);
        zoneList.Picked += PickZone;
        zoneList.Removed += i =>
        {
            setup.Remove(i);
            selectedZone = Math.Max(0, Math.Min(i, setup.Zones.Count - 1));
            ScreenChanged();
        };
        addZone = Ui.Add(screen, new FlatButton { Text = "Add", AccessibleName = "Add zone" }, Rows.Width - Rows.Inset - 140, screenY + 132,
            66, 30);
        addZone.Click += (s, e) =>
        {
            int i = setup.Add();
            if (i >= 0) selectedZone = i;
            ScreenChanged();
        };
        var resetZones = Ui.Add(screen, new FlatButton { Text = "Reset", AccessibleName = "Reset zones" }, Rows.Width - Rows.Inset - 66,
            screenY + 132, 66, 30);
        resetZones.Click += (s, e) =>
        {
            setup.Reset();
            selectedZone = 1;
            ScreenChanged();
        };
        screenY += ZonesHeight;
        Rows.Row(screen, screenY, "Monitor", "");
        monitorDropdown = Rows.Dropdown(screen, screenY, "Monitor");
        monitorDropdown.Picked += i =>
        {
            var all = Screen.AllScreens;
            if (i < 0 || i >= all.Length) return;
            setup.Monitor = all[i].Primary ? "" : all[i].DeviceName;
            ScreenChanged();
            Snap();
        };
        screenY += rowHeight;
        Rows.Row(screen, screenY, "Color boost", "");
        boostSlider = Rows.Slider(screen, screenY, "Color boost", out boostValue);
        boostSlider.Changed += (s, e) =>
        {
            setup.Boost = boostSlider.Value; boostValue.Text = setup.Boost + "%"; force = true;
            Edited(); if (!debounce.Enabled) debounce.Start();
        };
        screenY += rowHeight;
        Rows.Row(screen, screenY, "Update rate", "");
        rateSlider = Rows.Slider(screen, screenY, "Update rate", out rateValue);
        rateSlider.Max = 9;
        rateSlider.Step = 1;
        rateSlider.Changed += (s, e) =>
        {
            setup.Interval = 1000 - rateSlider.Value * 100;
            rateValue.Text = setup.Interval + " ms";
            screenTimer.Interval = FrameInterval;
            Edited();
            if (!debounce.Enabled) debounce.Start();
        };
        screenY += rowHeight;
        Rows.Row(screen, screenY, "Smooth changes", "");
        smoothToggle = Rows.Toggle(screen, screenY, "Smooth changes");
        smoothToggle.Changed += () => { setup.Smooth = smoothToggle.Checked; ScreenChanged(); };
        if (canScreen) y += ScreenHeight;
        colorRow = Rows.Row(light, y, "Color", "");
        colors = new ColorRow(light, Rows.Width - Rows.Inset - ColorRow.Widest, y + (rowHeight - ColorRow.Size) / 2, true);
        colors.Picked += color => { Target().Color = color; Changed(true); };
        y += rowHeight;
        if (canScreen)
        {
            solidRow = Rows.Row(light, y, "Solid color", "Audio: one color at every height");
            solidToggle = Rows.Toggle(light, y, "Solid color");
            solidToggle.Changed += () => { Target().Solid = solidToggle.Checked; Changed(true); };
            y += rowHeight;
        }

        directionRow = Rows.Row(light, y, "Direction", "");
        directionValues = kind.VerticalWave ? VerticalDirections : Directions;
        directions = Rows.Picker(light, y, "Direction", DirectionNames(), DirectionWidth);
        directions.Picked += i => { Target().Direction = directionValues[i]; Changed(true); };
        // A live effect has its own directions (Audio, Rain, Fire), in the same row.
        liveDirections = Rows.Picker(light, y, "Live direction", LiveEffects.ShortDirectionNames, DirectionWidth);
        liveDirections.Visible = false;
        liveDirections.Picked += i => { Target().Direction = LiveEffects.Directions[i]; Changed(true); };
        y += rowHeight;

        Rows.Row(light, y, "Brightness", kind.Bar != null ? "Keys and light bar together" : "");
        bright = Rows.Slider(light, y, "Brightness", out brightValue);
        bright.Stops = kind.BrightnessLevels;
        bright.Changed += (s, e) => BrightnessChanged(bright.Value);
        y += rowHeight;
        speedRow = Rows.Row(light, y, "Speed", "");
        speed = Rows.Slider(light, y, "Speed", out speedValue);
        speed.Changed += (s, e) =>
        {
            var target = Target();
            var effect = Info(target.Effect);
            target.Period = SpeedScale.Period(speed.Value, effect.MinPeriod, effect.MaxPeriod);
            Changed(false, true);
        };
        speed.MouseUp += (s, e) => RefreshControls();
        y += rowHeight;
        // Also for the live effects.
        if (kind.Intensity || canScreen)
        {
            intensityRow = Rows.Row(light, y, "Intensity", "");
            intensity = Rows.Slider(light, y, "Intensity", out intensityValue);
            intensity.Changed += (s, e) => { Target().Intensity = intensity.Value; Changed(false, true); };
            intensity.MouseUp += (s, e) => RefreshControls();
            y += rowHeight;
        }
        if (canScreen)
        {
            pauseRow = Rows.Row(light, y, "Pause stream effect when screen off or locked", "");
            livePause = Rows.Toggle(light, y, "Pause when screen off or locked");
            livePause.Changed += () => { setup.PauseWhenLocked = livePause.Checked; ScreenChanged(); };
            y += rowHeight;
            batteryRow = Rows.Row(light, y, "Pause stream effect on low battery", "");
            liveBattery = Rows.Toggle(light, y, "Pause on low battery");
            liveBattery.Changed += () => { setup.PauseOnBattery = liveBattery.Checked; ScreenChanged(); };
        }
        if (canScreen)
            foreach (Control control in light.Controls)
            {
                if (control.Top >= screenTop + ScreenHeight) belowScreen[control] = control.Top;
                else if (control.Top >= screenTop) screenRows.Add(control);
            }

        // The picture stays in the Bindings view, where what a click would change isn't shown, so clicks count in Settings only.
        picture.KeysPicked += picked =>
        {
            if (!Sampling || openView != SettingsView) return;
            foreach (int key in picked) if (picture.IdOf(key) >= 0) setup.Keys[picture.IdOf(key)] = selectedZone;
            ScreenChanged();
        };

        screenTimer.Tick += (s, e) => Tick();
        snapTimer.Tick += (s, e) => Snap();
        watchTimer.Tick += (s, e) => Watch();
        if (!Manual && !live) watchTimer.Start();
        presenceChanged = () => { if (IsHandleCreated) BeginInvoke((Action)PresenceChanged); };
        Presence.Changed += presenceChanged;
        exiting = (s, e) => Exiting();
        Application.ApplicationExit += exiting;

        // Saving (a keyboard G-Lite can't save to) or When idle, unless the keyboard has no idle times; the idle controls exist either
        // way, in a box that isn't shown.
        bool note = live && !kind.Profile && !kind.SavesRunningProfile;
        lastTop = sectionTop;
        if (note)
        {
            string noteText = "G-Lite can't save to this keyboard yet. It keeps your lighting and sets it again when G-Lite starts and when you open this screen. Picking – as the G-Lite preset gives the keyboard its own lighting back."
                + (kind.Guessed ? " The key picture is a guess for this model." : "");
            lastBox = Rows.Section(sheet, "Saving", ref sectionTop, new RoundedBox(), Rows.NoteHeight(noteText) + 2 * NotePadding,
                out lastHeading);
            Rows.Note(lastBox, NotePadding, noteText);
        }
        var idle = new RoundedBox();
        if (!note && !kind.NoIdleTimes)
        {
            Rows.Section(sheet, "When idle", ref sectionTop, idle, 3 * rowHeight, out lastHeading);
            lastBox = idle;
        }
        contentHeight = sectionTop;
        powerRows = new RowLayout(sheet);
        Label powerHeading;
        if (kind.SavesReportRate)
        {
            Label rateHeading;
            rateBox = powerRows.Section("Performance", out rateHeading);
            rateRow = powerRows.Row(rateBox);
            rateText = Rows.Row(rateBox, rateRow, "Report rate (Hz)", "Must be saved to take effect");
            ratePicker = Rows.Picker(rateBox, rateRow, "Report rate", new string[0]);
            ratePicker.Picked += i => { reportRate = reportRates[i]; KeysEdited(); };
        }
        if (kind.ProfileFormat == 5)
        {
            const string trialText = "Saving to this keyboard is experimental. If its lights stay off after a save, restore the last backup from Backups. The key picture is a guess for this model.";
            Label trialHeading;
            var trialBox = powerRows.Section("Saving", out trialHeading);
            Rows.Note(trialBox, powerRows.Row(trialBox, Rows.NoteHeight(trialText) + 2 * NotePadding) + NotePadding, trialText);
        }
        powerBox = powerRows.Section("Startup and shutdown", out powerHeading);
        startupRow = powerRows.Row(powerBox);
        Rows.Row(powerBox, startupRow, "Startup effect", "");
        startupToggle = Rows.Toggle(powerBox, startupRow, "Startup effect");
        startupToggle.Changed += () => SetPowerOn(StartupEffect.Effect, startupToggle.Checked);
        demoRow = powerRows.Row(powerBox);
        Rows.Row(powerBox, demoRow, "Demo at startup", "Plays from power-on until an effect is set; kept on the keyboard");
        demoToggle = Rows.Toggle(powerBox, demoRow, "Demo at startup");
        demoToggle.Changed += () => SetPowerOn(StartupEffect.Demo, demoToggle.Checked);
        shutdownRow = powerRows.Row(powerBox);
        Rows.Row(powerBox, shutdownRow, "Shutdown effect", "");
        shutdownToggle = Rows.Toggle(powerBox, shutdownRow, "Shutdown effect");
        shutdownToggle.Changed += () => SetPowerOn(StartupEffect.Shutdown, shutdownToggle.Checked);
        rampDownRow = powerRows.Row(powerBox);
        Rows.Row(powerBox, rampDownRow, "Ramp down to off", "");
        rampDownToggle = Rows.Toggle(powerBox, rampDownRow, "Ramp down to off");
        rampDownToggle.Changed += () => SetPowerOn(StartupEffect.RampDown, rampDownToggle.Checked);
        // The G915 TKL reads 0 as at once, not never (tried on a real keyboard), so its profile keyboards don't offer Never; nor does
        // the G915 X, whose FFFF for never (the G515's) nobody has tried.
        never = live ? 1 : 0;
        idleBox = Choice(idle, 0, "Dim after", "", IdleText.Skip(never).ToArray(),
            i => current.Idle = IdleSecs[i + never]);
        dimBox = Choice(idle, rowHeight, "Dim to", "", DimText, i => current.Dim = DimPcts[i]);
        sleepBox = Choice(idle, 2 * rowHeight, "Turn off after", "",
            SleepText.Skip(never).ToArray(), i => current.Sleep = SleepSecs[i + never]);

        // The keyboard takes the list as a bitmap of its controls (0x4523) rather than as usages (0x4522).
        bool gameBitmap = !found.Has(0x4522) && found.Has(0x4523) && found.Has(0x1B10);
        bool gameMode = (kind.GameMode == GameModeSupport.Tested || kind.GameMode == GameModeSupport.Experimental)
            && (found.Has(0x4522) || gameBitmap);
        bool keysShown = kind.GKeys != null || kind.KeyFiles && found.Has(0x1B05) && found.Has(0x1B10) && found.Has(0x8101);
        if (keysShown) views.Add(KeysView);
        if (gameMode) views.Add(GameView);
        bool analogSwitches = kind.AnalogSwitches && found.Has(0x1B08) && found.Has(0x8101);
        if (analogSwitches) views.Add(AnalogView);
        if (views.Count > 1)
        {
            // Right of the preset row, which reaches 436 while a preset is named: three views get 64 px each, so Game mode is "Game".
            var viewNames = views.Select(shown => shown == SettingsView ? "Settings" : shown == KeysView ? "Bindings"
                : shown == AnalogView ? "Analog" : "Game");
            int pickWidth = views.Count > 2 ? 192 : 196;
            viewPick = Ui.Add(this, new SegmentedPicker { Items = viewNames.ToArray(), AccessibleName = "View", Visible = false },
                636 - pickWidth, 72, pickWidth, 32);
            viewPick.Picked += index => { if (index >= 0 && index < views.Count) ShowView(views[index]); };
        }
        if (gameMode)
        {
            string gameText = "Select the keys you want to disable while gaming. "
                + (gameBitmap ? "" : "Windows and Menu keys are always disabled in Game mode. ")
                + "Changes apply immediately and can be saved in your G-Lite presets, but not in the keyboard's on-board memory.";
            if (kind.GameMode == GameModeSupport.Experimental)
                gameText = "Experimental, not tried on this keyboard yet. " + gameText;
            game = new GameModeSection(this, sheet, kind.Keys, gameBitmap, gameText, "gamemode." + found.SettingsKey, BodyTop,
                PictureHeight);
            game.Changed += list =>
            {
                LogUserAction(list.Count == 0 ? "Game mode keys cleared"
                    : "Game mode keys " + string.Join(" ", list.Select(code => code.ToString("X2"))));
                RunOnDevice(hidpp => GameModeKeys.Send(hidpp, list, gameBitmap));
                Edited();
            };
            game.HeightChanged += () => { if (openView == GameView) FitBody(game.Height); };
        }
        if (analogSwitches)
        {
            if (!kind.SavesRunningProfile) analogKept = AnalogSettings.FromText(Settings.Get(AnalogKey));
            analog = new AnalogSection(this, sheet, kind.Keys, BodyTop, PictureHeight);
            analog.HeightChanged += () => { if (openView == AnalogView) FitBody(analog.Height); };
            analog.RowPicked += row => Body.Reveal(row);
            analogSent = analog.Settings.ToText();
            analog.ValuesChanged += sliding =>
            {
                saveButton.Enabled = AnalogSavable;
                ClearStatus();
                if (!sliding && !analogTimer.Enabled) analogTimer.Start();
            };
            analogTimer.Tick += (s, e) =>
            {
                analogTimer.Stop();
                if (analog.Settings.ToText() != analogSent) SendAnalogSettings();
            };
        }
        if (keysShown)
        {
            keyBindings = new KeyBindingsSection(this, sheet, kind.Keys, BodyTop, PictureHeight, kind.GKeys == null ? "Key binding" : kind.SavesReportRate ? "F keys" : "G keys");
            // The hint (saved on Save, or the keys to press while one is recorded) at the bottom left, above the footer.
            var keysHint = Value(sheet, 20, 0, Rows.Width);
            keysHint.TextAlign = ContentAlignment.TopLeft;
            buttonRows = new ButtonRows(keyBindings.Box, KeyActionList, keysHint, kind.SavesMacros);
            buttonRows.AddShift(keyBindings.Heading, false);
            Body.SizeChanged += (s, e) => PlaceKeysHint();
            buttonRows.ShiftChanged += ShowViews;
            buttonRows.Assigned += (slot, binding) => { if (keyActions != null && !Screening) Assign(RowSlot(slot), binding); };
            keyBindings.Picked += slot =>
            {
                pickedSlot = slot;
                buttonRows.Recording = -1;
                var body = placingBody;
                placingBody = null;
                if (body != null && keyActions != null && slot < keyActions.Length && CanSaveMacros())
                    Assign(slot, MacroBinding(body, slot, placingNumber));
                else ShowViews();
            };
            SetLayoutKeys(kind.Keys);
            if (kind.GKeys != null)
            {
                keyNames = kind.GKeys;
                keyBindings.IdOf = slot => { int at = layoutNames.IndexOf(kind.GKeys[slot]); return at >= 0 ? layoutIds[at] : -1; };
                keyBindings.SlotOf = id => { int at = layoutIds.IndexOf(id); return at >= 0 ? Array.IndexOf(kind.GKeys, layoutNames[at]) : -1; };
            }
            else
            {
                keyBindings.SlotOf = id => KeySlot(GameModeKeys.Code(id));
                keyBindings.IdOf = slot => { int usage = SlotUsage(slot); return usage != 0 ? GameModeKeys.LightingIdOf(usage) : -1; };
                keyBindings.Label = (id, name) => GameModeKeys.Typed(GameModeKeys.Code(id)) ?? name;
            }
        }
        // Macros go with the key rows: a KeyFiles keyboard without 0x1B05 has neither.
        if (kind.SavesMacros && buttonRows != null)
        {
            macrosButton = MacrosButton("keyboard");
            macroList = new MacroList(found.SettingsKey, found.UnitId);
            macrosView = Ui.Add(this, new MacrosView(macroList), 0, 72, 656, Ui.PageSize.Height - 72);
            SetUpMacros();
        }

        saveButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Primary, Text = "Save to keyboard", Visible = !note },
            496, 685, 140, 32);
        saveButton.Click += (s, e) => Save();
        InFooter(saveButton);

        string active = canScreen ? Settings.Get(Active) : null;
        Lighting kept = null;
        if (active != null && active != "1")
            try { int ignored; kept = Lighting.FromText(active, out ignored); }
            catch (Exception) { }
        if (active == "1") { current.Effect = ScreenEffect; ScreenOn(); }
        else if (kept != null && LiveEffects.Is(kept.Effect)) { current = kept; liveSettings = true; ScreenOn(); }
        RefreshControls();
    }

    Lighting Target() { return part == 2 && bar != null ? bar : current; }

    void PerZone(bool on)
    {
        if (on == (bar != null) || Screening) { RefreshControls(); return; }
        if (on)
        {
            bar = current.Clone();
            if (bar.Effect == Ripple) bar.Effect = 0x01;
            part = 1;
        }
        else
        {
            bar = null;
            part = 0;
        }
        Changed(true);
    }

    string BarText(int level) { return bar == null ? "" : "#" + bar.ToText(level); }

    Lighting BarFrom(string[] pieces)
    {
        if (!Parts || pieces.Length < 2) return null;
        int ignored;
        var lighting = Lighting.FromText(pieces[1], out ignored);
        if (lighting.Effect == Ripple || lighting.Effect == ScreenEffect || G515Profile.EffectById(lighting.Effect) == null)
            lighting.Effect = 0x01;
        return lighting;
    }

    // A preset's brightness on a keyboard with fixed levels: the level below, as the keyboard itself would take it.
    int Allowed(int level)
    {
        if (kind.BrightnessLevels == null) return level;
        return kind.BrightnessLevels.Where(stop => stop <= level).DefaultIfEmpty(0).Max();
    }

    void BrightnessChanged(int value)
    {
        brightness = value;
        brightValue.Text = brightness + "%";
        if (bright.Value != value) { bright.Value = value; bright.Invalidate(); }
        edits++;
        // The brightness is the keyboard's own setting; a save writes the lighting, so one G-Lite can't read leaves nothing to save.
        if (Known())
        {
            dirty = true;
            saveButton.Enabled = !broken && !Screening && !takenOver;
        }
        Edited();
        picture.Display(Known() ? current : null, Known() ? bar : null, brightness);
        ClearStatus();
        if (!debounce.Enabled) debounce.Start();
    }

    void PickZone(int i)
    {
        selectedZone = i;
        preview.Selected = i;
        zoneList.Selected = i;
        preview.Invalidate();
        zoneList.Invalidate();
        ShowLive();
    }

    void ScreenOn()
    {
        Settings.Set(Active, ActiveText);
        Settings.Set(Saved, setup.ToText());
        dirty = true;
        force = true;
        released = false;
        sampler.Shown = null;
        sent = null;
        nextTry = DateTime.MinValue;
        runningName = EffectName;
        LogUserAction(runningName + " effect on");
        screenTimer.Interval = FrameInterval;
        if (Manual) return;
        screenTimer.Start();
        if (Sampling) { snapTimer.Start(); Snap(); }
    }

    // From the Screen effect or a live effect to another, while they run.
    void SoftwareSwitched()
    {
        StopAnimation();
        Settings.Set(Active, ActiveText);
        force = true;
        sampler.Shown = null;
        sent = null;
        runningName = EffectName;
        LogUserAction(runningName + " effect on");
        screenTimer.Interval = FrameInterval;
        if (Sampling && !Manual) { snapTimer.Start(); Snap(); } else snapTimer.Stop();
    }

    void StopAnimation()
    {
        if (animation != null) animation.Dispose();
        animation = null;
        animationProblem = null;
        sentColors = null;
    }

    void ScreenOff()
    {
        screenTimer.Stop();
        snapTimer.Stop();
        StopAnimation();
        Settings.Remove(Active);
        sampler.Shown = null;
        sent = null;
        released = false;
        LogUserAction(runningName + " effect off");
        leftScreen = true;
        if (claimed) RunOnDevice(hidpp => { ReleaseLights(hidpp); claimed = false; });
    }

    void ScreenChanged()
    {
        Settings.Set(Saved, setup.ToText());
        force = true;
        Edited();
        SyncScreen();
        ClearStatus();
    }

    string Paused()
    {
        if (setup.PauseWhenLocked && (Presence.Locked || Presence.DisplayOff)) return "Paused while the screen is off or locked.";
        if (setup.PauseOnBattery && battery >= 0 && !charging && battery < ScreenSettings.BatteryLimit)
            return "Paused: battery below " + ScreenSettings.BatteryLimit + "%.";
        return null;
    }

    int ZoneOfKey(int key) { return setup.ZoneOf(picture.IdOf(key), picture.XOf(key)); }

    void ShowLive()
    {
        if (!Sampling) return;
        var colors = new Color[picture.Count];
        var outlined = new bool[picture.Count];
        for (int key = 0; key < picture.Count; key++)
        {
            int zone = ZoneOfKey(key), color = sampler.Shown != null && zone < sampler.Shown.Length ? sampler.Shown[zone] : 0;
            colors[key] = Color.FromArgb(color >> 16 & 0xFF, color >> 8 & 0xFF, color & 0xFF);
            outlined[key] = zone == selectedZone;
        }
        picture.ShowLive(colors, outlined);
    }

    void Claim(Hidpp hidpp, bool quiet)
    {
        if (releaseFirst)
        {
            ReleaseLights(hidpp);
            releaseFirst = false;
        }
        if (!quiet) { ClaimLights(hidpp); return; }
        KeyboardCalls.ClaimAgain(hidpp, HostMode);
    }

    void ReleaseLights(Hidpp hidpp)
    {
        if (live) G915Lighting.Release(hidpp); else G515Profile.Release(hidpp);
    }

    // The 0x8101 keyboards are put in host mode (fn 6 05) to take their lighting, except the RAPID ones: G HUB takes a G515 RAPID
    // TKL's with 0x8071 fn 5 and fn 8 alone (its init, captured in wentyss/signalrgb-logitech-g515-rapid-tkl, MIT), and in onboard
    // mode its profile's actuation point and Rapid Trigger stay in force.
    bool HostMode { get { return found.Has(0x8101) && !kind.NoHostMode; } }

    void ClaimLights(Hidpp hidpp)
    {
        if (HostMode) G515Profile.Claim(hidpp);
        else G915Lighting.Claim(hidpp);
    }

    void Failed(Exception error)
    {
        var refused = error as HidppError;
        if (refused != null && refused.Code == 8) releaseFirst = true;
        claimed = false;
        sent = null;
        sentColors = null;
        failing = true;
        nextTry = DateTime.UtcNow.AddSeconds(5);
        problem = "The " + runningName + " effect couldn't reach the keyboard: " + error.Message;
    }

    // A send failed, or never ran because opening the keyboard or Opened failed. sending is cleared last, as the next send can start
    // from then on.
    void SendFailed(Exception error)
    {
        Failed(error);
        sending = false;
    }

    void Worked()
    {
        if (!failing) return;
        failing = false;
        statusDirty = true;
    }

    void Tick()
    {
        if (layoutDirty) { layoutDirty = false; ApplyLayout(); }
        var why = problem;
        if (why != null) { problem = null; ShowStatus(why, true); }
        else if (statusDirty) { statusDirty = false; ClearStatus(); }
        if (!Screening || sending || DateTime.UtcNow < nextTry) return;
        bool readBattery = found.Has(0x1004) && DateTime.UtcNow >= nextBattery;
        if (readBattery) nextBattery = DateTime.UtcNow.AddSeconds(60);
        if (Paused() != null)
        {
            if (released && !readBattery) return;
            bool release = !released;
            released = true;
            sending = true;
            SendOnDevice(hidpp =>
            {
                if (release && claimed) { ReleaseLights(hidpp); claimed = false; }
                if (readBattery) ReadBattery(hidpp);
                statusDirty = true;
                Worked();
                sending = false;
            }, SendFailed);
            return;
        }
        if (released) { released = false; force = true; ClearStatus(); }
        if (!Sampling) { Animate(readBattery); return; }
        if (sampler.Capturing) return;
        sampler.Capture(setup, sampled =>
        {
            if (sampled != null && !IsDisposed && Sampling && !sending && sampled.Length == setup.Zones.Count) Sampled(sampled, readBattery);
            else if (readBattery) nextBattery = DateTime.UtcNow;
        });
    }

    void Sampled(int[] sampled, bool readBattery)
    {
        bool refresh;
        bool changed = sampler.Mix(sampled, setup, sent, force, out refresh);
        ShowLive();
        if (!changed && !readBattery) return;
        var groups = new Dictionary<int, List<int>>();
        var done = new HashSet<int>();
        for (int key = 0; key < picture.Count; key++)
        {
            int id = picture.IdOf(key);
            if (id < 0 || !done.Add(id)) continue;
            int color = sampler.Shown[ZoneOfKey(key)];
            List<int> list;
            if (!groups.TryGetValue(color, out list)) groups[color] = list = new List<int>();
            list.Add(id);
        }
        force = false;
        sent = (int[])sampler.Shown.Clone();
        sending = true;
        bool send = changed, readLayout = layoutCode < 0 && !live && found.Has(0x4540);
        SendOnDevice(hidpp =>
        {
            if (readLayout) { layoutCode = KeyboardCalls.LayoutCode(hidpp); layoutDirty = true; }
            if (send)
            {
                if (present == null) present = KeyLights.Present(hidpp);
                if (!claimed || refresh) { Claim(hidpp, claimed); claimed = true; }
                foreach (var list in groups.Values) list.RemoveAll(id => !present.Contains(id));
                KeyLights.Send(hidpp, groups);
            }
            if (readBattery) { ReadBattery(hidpp); statusDirty = true; }
            Worked();
            sending = false;
        }, SendFailed);
    }

    // A frame of the live effect: drawn on the picture, and the keys whose colour changed sent to the keyboard (all of them every 2 s,
    // with the claim again, as the Screen effect does).
    void Animate(bool readBattery)
    {
        if (animation == null || animationId != current.Effect)
        {
            StopAnimation();
            animation = LiveEffects.Make(current.Effect);
            animationId = current.Effect;
            animationClock = Stopwatch.StartNew();
            lastFrame = 0;
            if (animation == null) return;
        }
        if (keyField == null) keyField = KeyField.From(picture);
        animation.Color = current.Color;
        animation.Period = current.Period;
        animation.Intensity = current.Intensity;
        animation.Solid = current.Solid;
        animation.Direction = current.Direction;
        double seconds = animationClock.Elapsed.TotalSeconds, elapsed = Math.Min(0.25, seconds - lastFrame);
        lastFrame = seconds;
        var frameColors = new int[keyField.Count];
        animation.Frame(keyField, seconds, elapsed, frameColors);
        if (animation.Problem != animationProblem) { animationProblem = animation.Problem; statusDirty = true; }
        ShowAnimation(frameColors);
        // Lost and Failed, on the device's thread, drop the map to force a full frame; this frame keeps the one it took.
        var lastSent = sentColors;
        bool full = force || lastSent == null || DateTime.UtcNow >= sampler.NextRefresh;
        if (full) sampler.NextRefresh = DateTime.UtcNow.AddSeconds(2);
        if (lastSent == null) sentColors = lastSent = new Dictionary<int, int>();
        var changes = new Dictionary<int, int>();
        for (int i = 0; i < keyField.Count; i++)
        {
            int id = keyField.Ids[i], color = frameColors[i], before;
            bool known = lastSent.TryGetValue(id, out before);
            if (full || !known || ScreenCapture.Distance(before, color) > 9 || (color == 0 && before != 0)) changes[id] = color;
        }
        // Without a cable a frame takes at most WirelessKeysPerFrame keys, the unsent and most changed first. One left out keeps its
        // old colour in lastSent, so it comes back further off next frame; on a full frame it's forgotten, so it goes first.
        if (found.Link != "USB" && changes.Count > WirelessKeysPerFrame)
        {
            var left = changes.OrderByDescending(pair =>
            {
                int before;
                return lastSent.TryGetValue(pair.Key, out before) ? ScreenCapture.Distance(before, pair.Value) : int.MaxValue;
            }).Skip(WirelessKeysPerFrame).Select(pair => pair.Key).ToList();
            foreach (int id in left)
            {
                changes.Remove(id);
                if (full) lastSent.Remove(id);
            }
        }
        if (changes.Count == 0 && !readBattery) return;
        force = false;
        foreach (var change in changes) lastSent[change.Key] = change.Value;
        sending = true;
        bool claimAgain = full;
        SendOnDevice(hidpp =>
        {
            if (changes.Count > 0)
            {
                if (present == null) present = KeyLights.Present(hidpp);
                if (!claimed || claimAgain) { Claim(hidpp, claimed); claimed = true; }
                var lit = changes.Where(pair => present.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
                KeyLights.SendColors(hidpp, lit, ref individualColors);
            }
            if (readBattery) { ReadBattery(hidpp); statusDirty = true; }
            Worked();
            sending = false;
        }, SendFailed);
    }

    void ShowAnimation(int[] frameColors)
    {
        var byId = new Dictionary<int, int>();
        for (int i = 0; i < keyField.Count; i++) byId[keyField.Ids[i]] = frameColors[i];
        var keyColors = new Color[picture.Count];
        for (int key = 0; key < picture.Count; key++)
        {
            int color;
            byId.TryGetValue(picture.IdOf(key), out color);
            keyColors[key] = Color.FromArgb(color >> 16 & 0xFF, color >> 8 & 0xFF, color & 0xFF);
        }
        picture.ShowLive(keyColors, new bool[picture.Count]);
    }

    void ReadBattery(Hidpp hidpp)
    {
        KeyboardCalls.Battery(hidpp, out battery, out charging);
    }

    // Up and Down in the Direction row once the keyboard's Wave says it has them. Not All (0): no capability bit lists it, and it
    // was only tried on the G815, whose kind.VerticalWave gives all of them from the start.
    void ApplyWaveDirections()
    {
        if (verticalWave != 1 || kind.VerticalWave || directionValues == UpDownDirections) return;
        directionValues = UpDownDirections;
        directions.Items = DirectionNames();
        directions.Invalidate();
    }

    string[] DirectionNames()
    {
        return directionValues == VerticalDirections ? VerticalDirText : directionValues == UpDownDirections ? UpDownDirText : DirText;
    }

    void ApplyLayout()
    {
        if (iso || !KeyLayout.IsIso(layoutCode)) return;
        var model = kind.Iso;
        if (model == null) return;
        iso = true;
        picture.SetModel(model);
        if (game != null) game.SetLayout(model);
        if (analog != null) analog.SetLayout(model);
        if (keyBindings != null) { keyBindings.SetLayout(model); SetLayoutKeys(model); }
        keyField = null;
        force = true;
        if (Sampling) SyncScreen();
    }

    void Snap()
    {
        if (!Sampling || !Visible || snapping) return;
        snapping = true;
        var monitor = ScreenCapture.Find(setup.Monitor).Bounds;
        ScreenCapture.Shoot(monitor, preview.Width, image =>
        {
            snapping = false;
            if (image == null) return;
            if (IsDisposed || ScreenCapture.Find(setup.Monitor).Bounds != monitor)
            {
                image.Dispose();
                if (!IsDisposed) Snap();
                return;
            }
            var old = preview.Image;
            preview.Monitor = monitor.Size;
            preview.Image = image;
            preview.Invalidate();
            if (old != null) old.Dispose();
        });
    }

    void SyncScreen()
    {
        var all = Screen.AllScreens;
        var chosen = ScreenCapture.Find(setup.Monitor);
        monitorDropdown.Items.Clear();
        monitorDropdown.Items.AddRange(all.Select(ScreenCapture.Label));
        monitorDropdown.Index = Array.IndexOf(all, chosen);
        selectedZone = Math.Max(0, Math.Min(selectedZone, setup.Zones.Count - 1));
        preview.Zones = setup.Zones;
        preview.Selected = selectedZone;
        preview.Monitor = chosen.Bounds.Size;
        preview.Invalidate();
        var counts = new int[setup.Zones.Count];
        var seen = new HashSet<int>();
        for (int key = 0; key < picture.Count; key++) if (picture.IdOf(key) >= 0 && seen.Add(picture.IdOf(key))) counts[ZoneOfKey(key)]++;
        zoneList.Zones = setup.Zones;
        zoneList.Selected = selectedZone;
        zoneList.Count = i => i < counts.Length ? counts[i] : 0;
        zoneList.Invalidate();
        addZone.Enabled = setup.Zones.Count < ScreenSettings.MaxZones;
        boostSlider.Value = setup.Boost;
        boostValue.Text = setup.Boost + "%";
        rateSlider.Value = (1000 - setup.Interval) / 100;
        rateValue.Text = setup.Interval + " ms";
        smoothToggle.Checked = setup.Smooth;
        foreach (var slider in new Control[] { boostSlider, rateSlider }) slider.Invalidate();
        screenTimer.Interval = FrameInterval;
        ShowLive();
    }

    internal void Exiting() { if (GiveBackLights()) Queue.Wait(2000); }

    // Whether there was an effect G-Lite draws, or a light not saved, to give back.
    bool GiveBackLights()
    {
        if (Screening)
        {
            if (!claimed) return false;
            RunOnDevice(hidpp => { ReleaseLights(hidpp); claimed = false; });
        }
        else if (live || !dirty) return false;
        else Release();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            screenTimer.Dispose();
            debounce.Dispose();
            analogTimer.Dispose();
            StopAnimation();
            watchTimer.Dispose();
            snapTimer.Dispose();
            Presence.Changed -= presenceChanged;
            Application.ApplicationExit -= exiting;
            if (preview.Image != null) preview.Image.Dispose();
        }
        base.Dispose(disposing);
    }

    static string BackupId { get { return "G515"; } }

    public override void Restyle() { RefreshControls(); }

    protected override void Lost() { claimed = false; clusters = null; present = null; sentColors = null; }

    protected override void Opened(Hidpp hidpp)
    {
        SendGameKeys(hidpp);
        SendAnalogAgain(hidpp);
    }

    protected override bool ReopensWhenFound
    {
        get { return game != null && game.KeyCodes.Count > 0 || AnalogAgain != null; }
    }

    protected override bool SendsAgain { get { return base.SendsAgain || live || analogKept != null; } }

    // What goes to the keyboard again when it lost it; null for nothing.
    AnalogSettings AnalogAgain
    {
        get
        {
            if (analog == null) return null;
            var settings = analog.Settings;
            return !kind.SavesRunningProfile ? analogKept : settings.Edited ? settings : null;
        }
    }

    // On the RAPID keyboards only to the profile the values are from, and not on FN+F5, which keeps its own.
    void SetAnalogLive(Hidpp hidpp, AnalogSettings settings, int top)
    {
        if (settings.Entry < 0 || kind.SavesRunningProfile && KeyboardCalls.RunningFile(hidpp) != settings.Entry) return;
        Analog.SetLive(hidpp, settings, top);
    }

    // Changed values, on connecting and after a profile run from this screen (fn 9: a save, the same profile picked),
    // which drops what was set live. A failure only logs: what came before it worked.
    void SendAnalogAgain(Hidpp hidpp)
    {
        var settings = AnalogAgain;
        if (settings == null) return;
        // Kept ones are sent before the first load has read the top.
        try { SetAnalogLive(hidpp, settings, kind.SavesRunningProfile ? analogTop : Analog.Top(hidpp)); }
        catch (Exception ex) { Log.Add(DeviceLabel, "error", "Analog settings: " + ex.Message); }
    }

    // Every profile run from this screen goes through these two, but a restored one's (its own values are wanted), so
    // G-Lite's analog settings follow; the keyboard then shows the profile's lighting, which the next load claims again.
    void RunProfile(Hidpp hidpp, OnboardEntry entry)
    {
        KeyboardCalls.RunFile(hidpp, entry);
        claimed = false;
        SendAnalogAgain(hidpp);
    }

    void StoreRunningProfile(Hidpp hidpp, G515Profile.RunningProfile running, byte[] profile, byte[] directory = null)
    {
        G515Profile.StoreRunning(hidpp, running, profile, directory);
        claimed = false;
        SendAnalogAgain(hidpp);
    }

    // A change made here: sent even when it's back to the profile's values, to put them back live.
    void SendAnalogSettings()
    {
        var settings = analog.Settings;
        analogSent = settings.ToText();
        LogUserAction("Analog settings " + analogSent);
        if (!kind.SavesRunningProfile)
        {
            // Back at the defaults, nothing is kept: sent again, they would replace what G HUB set.
            analogKept = settings.SameAs(new AnalogSettings(), analog.KeyIds) ? null : settings;
            if (analogKept == null) Settings.Remove(AnalogKey); else Settings.Set(AnalogKey, analogSent);
            analogProfile = settings;
            RefreshControls();
            ClearStatus();
        }
        int top = analogTop;
        RunOnDevice(hidpp => SetAnalogLive(hidpp, settings, top), null,
            message => ShowStatus("The keyboard didn't take the analog settings: " + message, true));
    }

    void SendGameKeys(Hidpp hidpp) { if (game != null) game.Send(hidpp, DeviceLabel); }

    protected override bool Damaged { get { return broken; } }

    protected override bool Unsaved
    {
        get
        {
            if (current == null) return false;
            if (live && (kind.Profile || kind.SavesRunningProfile))
                return dirty || Screening || ProfileEdited || game != null && game.KeyCodes.Count > 0;
            if (live) return Known();
            return stored != null && (dirty || Screening) || KeysChanged;
        }
    }

    string LightingText() { return current.ToText(brightness) + BarText(brightness) + (Screening ? "|" + setup.ToText() : ""); }

    protected override string Current() { return LightingText() + (game != null ? "!" + game.Text : ""); }

    // Presets hold the lighting and the Game mode keys, not the G keys: those belong to an onboard profile. A ~ and G keys after it,
    // from a preset saved while presets held them (2026-11-20), are left out. A lighting that's already the one shown isn't sent again,
    // so Revert after a Game mode key change, or a preset saved before presets held them, leaves the keyboard's lighting alone.
    protected override void ApplyPreset(string text)
    {
        string gameText;
        text = GameModeKeys.Split(text, out gameText).Split('~')[0];
        int level;
        var parts = text.Split('|');
        var pieces = parts[0].Split('#');
        var lighting = Lighting.FromText(pieces[0], out level);
        var newSetup = parts.Length > 1 ? ScreenSettings.FromText(parts[1]) : setup;
        if (gameText != null && game != null) game.SetText(gameText);
        if (text == LightingText()) { RefreshControls(); ClearStatus(); return; }
        bool software = lighting.Effect == ScreenEffect || LiveEffects.Is(lighting.Effect);
        if (software && !canScreen) { lighting.Effect = 0x01; software = false; }
        bar = software ? null : BarFrom(pieces);
        part = bar == null ? 0 : 1;
        bool was = Screening;
        byte before = current.Effect;
        setup = newSetup;
        current = lighting;
        liveSettings = LiveEffects.Is(lighting.Effect);
        brightness = Allowed(Math.Max(0, Math.Min(100, level)));
        if (was && !Screening) ScreenOff();
        if (!was && Screening) ScreenOn();
        else if (was && Screening && before != current.Effect) SoftwareSwitched();
        if (Sampling) ScreenChanged();
        Changed(true);
    }

    Dropdown Choice(Control box, int y, string label, string hint, string[] items, Action<int> set)
    {
        Rows.Row(box, y, label, hint);
        var dropdown = Rows.Dropdown(box, y, label);
        dropdown.Items.AddRange(items);
        dropdown.Picked += i => { set(i); Changed(false); };
        return dropdown;
    }

    bool Known() { return live ? !unknownStored : !(unknownStored && !dirty); }

    static int Nearest(int[] values, int value)
    {
        int best = 0;
        for (int i = 0; i < values.Length; i++) if (Math.Abs(values[i] - value) < Math.Abs(values[best] - value)) best = i;
        return best;
    }

    void RefreshControls()
    {
        loading = true;
        if (kind.GKeys != null && keyActions == null && openView == KeysView) openView = SettingsView;
        bool screening = Screening, sampling = Sampling, settings = openView == SettingsView;
        ShowPowerOn(StartupEffect.Effect, startupRow, startupToggle);
        ShowPowerOn(StartupEffect.Demo, demoRow, demoToggle);
        ShowPowerOn(StartupEffect.Shutdown, shutdownRow, shutdownToggle);
        ShowPowerOn(StartupEffect.RampDown, rampDownRow, rampDownToggle);
        if (ratePicker != null)
        {
            powerRows.ShowRow(rateBox, rateRow, storedReportRate > 0);
            ratePicker.Items = reportRates.Select(rate => rate >= 1000 ? rate / 1000 + "k" : rate.ToString()).ToArray();
            ratePicker.Index = Array.IndexOf(reportRates, reportRate);
            // Not read back from the picker: it says false while a restore has the whole screen off.
            bool rateEditable = !screening && !takenOver;
            ratePicker.Enabled = rateEditable;
            ratePicker.Invalidate();
            rateText.Enable(rateEditable);
        }
        PlaceSections();
        if (picture.Live != screening) picture.Live = screening;
        var view = Viewed;
        var effect = Info(view.Effect);
        bool known = Known();
        bool color = known && effect != null && effect.Color, hasDirection = known && effect != null && effect.Direction,
            hasSpeed = known && effect != null && effect.Speed,
            hasIntensity = known && effect != null && effect.Intensity && (kind.Intensity || LiveEffects.Is(effect.Id));
        effects.Index = known ? effectIds.IndexOf(view.Effect) : -1;
        // With nothing known, the dropdown is blank: the row says what runs instead.
        effectText.Hint.Text = screening ? ""
            : known && pulsarSavedOnly && view.Effect == G515Profile.PulsarPoint && (stored == null || stored.Effect != G515Profile.PulsarPoint)
                ? "Plays once saved to the keyboard"
            : known ? ""
            : broken ? "Half written on the keyboard"
            : live ? "The keyboard's own lighting, until you pick one"
            : "The keyboard's factory animation";
        effects.Off = part == 2 ? new[] { effectIds.IndexOf(Ripple) } : new int[0];
        effects.Invalidate();
        if (partPicker != null)
        {
            perZone.Checked = bar != null && !screening;
            perZone.Enabled = known && !screening;
            partPicker.Enabled = known && !screening && bar != null;
            partRow.Enable(partPicker.Enabled);
            partPicker.Index = bar != null && !screening ? part - 1 : -1;
            partPicker.Invalidate();
            picture.Part = screening || !known || bar == null ? 0 : part;
        }
        colorRow.Enable(color);
        colors.RefreshControls(view.Color, color);
        directionRow.Enable(hasDirection);
        directions.Enabled = hasDirection;
        directions.Index = hasDirection ? Array.IndexOf(directionValues, view.Direction) : -1;
        speedRow.Enable(hasSpeed);
        speed.Enabled = hasSpeed;
        // Not while it's dragged (the refresh at each send runs then); the slider's MouseUp refreshes once it's let go.
        if (hasSpeed && !speed.Capture) speed.Value = SpeedScale.Percent(view.Period, effect.MinPeriod, effect.MaxPeriod);
        speedValue.Text = hasSpeed ? speed.Value + "%" : "";
        speed.Invalidate();
        if (intensity != null)
        {
            intensityRow.Enable(hasIntensity);
            intensity.Enabled = hasIntensity;
            if (!intensity.Capture) intensity.Value = view.Intensity;
            intensityValue.Text = hasIntensity ? view.Intensity + "%" : "";
            intensity.Invalidate();
        }
        bright.Value = brightness;
        brightValue.Text = brightness + "%";
        bright.Invalidate();
        // Without Never, a time of 0 (a G915 X or G715 profile read with FFFF) shows no choice, and a save keeps it.
        idleBox.Index = never == 1 && current.Idle <= 0 ? -1 : Nearest(IdleSecs.Skip(never).ToArray(), current.Idle);
        dimBox.Index = Nearest(DimPcts, current.Dim);
        sleepBox.Index = never == 1 && current.Sleep <= 0 ? -1 : Nearest(SleepSecs.Skip(never).ToArray(), current.Sleep);
        // On format 5 not under an effect G-Lite can't read (the G715's factory one): a change would replace it.
        bool timesEditable = kind.ProfileFormat != 5 || known;
        idleBox.Enabled = sleepBox.Enabled = timesEditable;
        dimBox.Enabled = timesEditable && current.Idle > 0;
        // Off for the Screen and live effects, decided here once: switched on, then off further down, it flashed on each slider move.
        saveButton.Enabled = (dirty || ProfileEdited) && !broken && !takenOver && !screening;
        ShowSlots();
        ShowFiles();
        ShowViews();
        picture.Display(known ? current : null, known ? bar : null, brightness);
        bool liveEffect = screening && !sampling;
        directions.Visible = !liveEffect;
        liveDirections.Visible = liveEffect;
        liveDirections.Enabled = hasDirection;
        liveDirections.Index = liveEffect && hasDirection ? Array.IndexOf(LiveEffects.Directions, view.Direction) : -1;
        liveDirections.Invalidate();
        if (canScreen)
        {
            bool solid = liveEffect && effect != null && effect.OffersSolid;
            solidToggle.Enabled = solid;
            solidRow.Enable(solid);
            solidToggle.Checked = view.Solid;
            livePause.Enabled = screening;
            pauseRow.Enable(screening);
            livePause.Checked = setup.PauseWhenLocked;
            // Paused() reads the battery from 0x1004 only, so it's greyed out on a wired keyboard.
            liveBattery.Enabled = screening && found.Has(0x1004);
            batteryRow.Enable(liveBattery.Enabled);
            liveBattery.Checked = setup.PauseOnBattery && found.Has(0x1004);
        }
        if (screening)
        {
            effects.Index = effectIds.IndexOf(current.Effect);
            effects.Invalidate();
            saveButton.Enabled = false;
            if (sampling) SyncScreen();
        }
        if (openView == AnalogView) saveButton.Enabled = AnalogSavable;
        loading = false;
    }

    // One view's sections at a time, on the same sheet. In Settings, Screen's rows show only with its effect; while they're hidden, the
    // rows under them, the box and the section after it move up.
    void PlaceSections()
    {
        int lift = screenRows.Count > 0 && !Sampling ? ScreenHeight : 0;
        bool settings = openView == SettingsView;
        // Startup and shutdown's rows come with the keyboard's read, so they're placed each time.
        int height = powerRows.Place(Scaled, settings, contentHeight - lift);
        if (lift == placedLift && openView == placedView)
        {
            if (settings && height != placedHeight) FitBody(placedHeight = height);
            return;
        }
        placedLift = lift;
        placedView = openView;
        lightHead.Visible = lightBox.Visible = settings;
        if (lastHeading != null) lastHeading.Visible = lastBox.Visible = settings;
        if (game != null) game.Shown = openView == GameView;
        if (analog != null) analog.Shown = openView == AnalogView;
        if (keyBindings != null) keyBindings.Shown = buttonRows.Hint.Visible = openView == KeysView;
        picture.Visible = settings;
        if (!settings)
        {
            placedHeight = -1;
            FitBody(openView == KeysView ? keyBindings.Height : openView == AnalogView ? analog.Height : game.Height);
            return;
        }
        foreach (var control in screenRows) control.Visible = lift == 0;
        foreach (var pair in belowScreen) pair.Key.Top = Scaled(pair.Value - lift);
        lightBox.Height = Scaled(lightHeight - lift);
        if (lastHeading != null)
        {
            lastHeading.Top = Scaled(lastTop - lift);
            lastBox.Top = Scaled(lastTop - lift + Rows.TitleGap);
        }
        FitBody(placedHeight = height);
    }

    void ShowPowerOn(int setting, int row, Toggle toggle)
    {
        bool has = powerOn != null && powerOn.ContainsKey(setting);
        powerRows.ShowRow(powerBox, row, has);
        toggle.Checked = has && StartupEffect.Shown(powerOn, setting, found);
    }

    // Written to the keyboard at once, like G HUB's "Device startup effect"; not part of Save, presets or the lighting set again.
    void SetPowerOn(int setting, bool on)
    {
        if (loading || powerOn == null || !powerOn.ContainsKey(setting) || StartupEffect.Shown(powerOn, setting, found) == on) return;
        string name = StartupEffect.Name(setting);
        LogUserAction(name + (on ? " on" : " off"));
        bool readable = powerOn[setting] != null;
        RunOnDevice(hidpp => StartupEffect.Set(hidpp, found, setting, on, readable), () =>
        {
            StartupEffect.Remember(setting, found, on);
            // A load queued before the set may have replaced powerOn by now, without this setting or without any.
            if (powerOn != null && powerOn.ContainsKey(setting) && powerOn[setting] != null) powerOn[setting] = on;
            RefreshControls();
        }, message =>
        {
            ShowStatus("The keyboard didn't take " + name + ": " + message, true);
            RefreshControls();
        });
    }

    // Optional: a keyboard that won't say shows no Startup and shutdown rows.
    Dictionary<int, bool?> ReadPowerOn(Hidpp hidpp)
    {
        try { return StartupEffect.Read(hidpp, found); }
        catch (HidppError) { }
        catch (NotSupportedException) { }
        catch (TimeoutException) { }
        return null;
    }

    void ShowView(int shown)
    {
        bool analogStatus = shown == AnalogView || openView == AnalogView;
        openView = shown;
        if (shown != KeysView) placingBody = null;
        if (buttonRows != null) { buttonRows.Recording = -1; buttonRows.ShiftOff(); }
        RefreshControls();
        PicturesChanged();
        if (analogStatus) ClearStatus();
    }

    // What the Bindings view's row offers: the G515's (Default first) or the G keys'.
    ButtonAction[] KeyActionList { get { return kind.KeyFiles ? KeyBindings.Actions : kind.GShift ? Bindings.GKeyActions : Bindings.KeyboardActions; } }

    // After a move to a screen with another scale, the hint placed while Body was scaled is scaled again itself.
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (buttonRows != null && !Ui.Rescaling) PlaceKeysHint();
    }

    // In the gap under the row at the least, where it scrolls with it.
    void PlaceKeysHint()
    {
        buttonRows.Hint.Top = Math.Max(Scaled(keyBindings.Height), Body.Height - Body.TopPadding) - Scaled(Rows.SectionGap);
    }

    // The G keys' number of keyActions' two layers; 0 on a keyboard without the G-Shift one.
    int LayerCount { get { return kind.GKeys != null && !kind.KeyFiles && keyActions != null ? kind.GKeys.Length : 0; } }

    byte[][] ShownLayer { get { return Bindings.ShownLayer(keyActions.Take(LayerCount).ToArray(), keyActions.Skip(LayerCount).ToArray(), -1); } }

    int RowSlot(int slot) { return buttonRows.ShiftShown ? LayerCount + slot : slot; }

    // A key whose binding isn't Default: on a KeyFiles keyboard, one the keyboard holds a record for.
    bool Bound(int slot) { return !keyActions[slot].SequenceEqual(KeyBindings.DefaultAction.Bytes); }

    void ShowViews()
    {
        if (viewPick == null) return;
        viewPick.Visible = keyActions != null || views.Contains(GameView) || views.Contains(AnalogView)
            || kind.KeyFiles && views.Contains(KeysView);
        viewPick.Index = views.IndexOf(openView);
        viewPick.Off = kind.GKeys != null && keyActions == null && views.Contains(KeysView) ? new[] { views.IndexOf(KeysView) } : new int[0];
        viewPick.Invalidate();
        if (buttonRows != null)
        {
            // The Screen effect stops Save, and its rows are hidden here: the keys wait until it's off.
            bool screening = Screening;
            if (keyActions == null || pickedSlot >= keyActions.Length) pickedSlot = -1;
            keyBindings.Enabled = keyActions != null;
            // The G keys are all bound to something (G1 types F1 as it came): only a KeyFiles keyboard's bound keys are outlined.
            keyBindings.Show(keyActions == null || !kind.KeyFiles ? new int[0]
                : Enumerable.Range(0, keyActions.Length).Where(Bound), pickedSlot);
            PlaceKeysHint();
            buttonRows.OfferShift(LayerCount > 0 && kind.GShift, openView == KeysView);
            bool shift = buttonRows.ShiftShown;
            buttonRows.Show(keyNames ?? new string[0], shift ? ShownLayer : keyActions, !broken && !screening,
                keysNote != null ? keysNote
                    : screening ? "Turn off the " + EffectName + " effect to change the keys."
                    : placingBody != null ? "Click the key for " + (placingName == "" ? "the macro" : placingName) + ". Esc cancels."
                    : pickedSlot < 0 ? "Click a key to change what it does."
                    : kind.GKeysExperimental ? "Experimental: changes take effect once saved."
                    : "Changes take effect once saved to the keyboard.",
                pickedSlot >= 0 ? new[] { pickedSlot } : new int[0], MacroNames(), savesMacros, shift);
        }
        if (game != null) game.Show();
        // The profile's own values were never sent from here: only one that differs from them is.
        if (analog != null && openView == AnalogView && analog.Show(analogProfile, analogTop, runningFile == Analog.Customizable, analogKeyIds))
            analogSent = analog.Settings.ToText();
        if (macrosButton != null)
        {
            macrosButton.Visible = savesMacros && keyActions != null && !takenOver;
            if (macrosButton.Visible) macrosView.RefreshBind(); else macrosView.Close();
        }
    }

    // Here too, as Exiting isn't called when Windows shuts down. The RAPID keyboards are never sent a 0x8101 call (HostMode).
    public override void ToOnboard()
    {
        GiveBackLights();
        if (!kind.NoHostMode) base.ToOnboard();
    }

    public override void Hidden()
    {
        if (game != null) game.EndWait();
        if (analog != null) analog.EndWait();
        if (macrosView != null) macrosView.Close();
        placingBody = null;
        if (buttonRows != null) buttonRows.ShiftOff();
        base.Hidden();
    }

    protected override bool PictureNeeded { get { return openView == KeysView; } }

    // The keys' bindings aren't in presets, so Revert with a preset picked brings them back too.
    protected override bool UnsavedBesidesPreset { get { return ProfileEdited; } }

    protected override void RevertBesidesPreset() { DropKeyEdits(); RefreshControls(); ClearStatus(); }

    void DropKeyEdits()
    {
        if (buttonRows != null) buttonRows.Recording = -1;
        keyActions = Bindings.Copy(storedKeyActions);
        reportRate = storedReportRate;
        keyEdits++;
        placingBody = null;
    }

    // Esc drops a macro waiting for its key.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && placingBody != null) { placingBody = null; ShowViews(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal void RecordedKeys(Keys keys) { if (buttonRows != null) buttonRows.Recorded(keys); }

    void Assign(int slot, byte[] binding)
    {
        keyActions[slot] = binding;
        KeysEdited();
    }

    void KeysEdited()
    {
        keyEdits++;
        Edited();
        RefreshControls();
        ClearStatus();
    }

    // The Onboard macros view over the running profile's G keys, as the mouse screen's over its buttons (MousePage).
    void SetUpMacros()
    {
        macrosButton.Visible = false;
        macrosView.Anchor = Ui.Tall;
        macrosView.Closed += () => { SubtitleNote(null, ""); macrosButton.On = false; macrosButton.Invalidate(); macrosButton.Focus(); };
        macrosView.Edited += MacroEdited;
        macrosView.BindRows = BindRows;
        macrosView.BindShift = () => LayerCount > 0;
        macrosView.SaveText = () => saveButton.Text;
        macrosView.CanSave = CanSaveMacros;
        // Save in Bind's list: the G key takes the macro, then the profile is saved, with the screen's other changes.
        macrosView.BindSaved += (slot, number, body) =>
        {
            if (keyActions == null || slot >= keyActions.Length || !CanSaveMacros()) return;
            Assign(slot, MacroBinding(body, slot, number));
            Save();
        };
        macrosView.UnbindAsked += Unbind;
        // A KeyFiles keyboard has too many keys for Bind's list: its Bindings view takes the macro, the key then clicked on the picture.
        if (kind.KeyFiles)
            macrosView.BindOnPicture = (number, body, name) =>
            {
                if (!CanSaveMacros() || !views.Contains(KeysView)) return;
                macrosView.Close();
                placingBody = body;
                placingNumber = number;
                placingName = name;
                pickedSlot = -1;
                ShowView(KeysView);
            };
        macrosView.Unsaved = macro => keyActions != null && storedKeyActions != null
            && Enumerable.Range(0, Math.Min(keyActions.Length, storedKeyActions.Length))
                .Any(slot => Uses(keyActions[slot], macro) && !keyActions[slot].SequenceEqual(storedKeyActions[slot]));
        macrosView.SaveAsked += () => { if (CanSaveMacros()) Save(); };
        macrosView.BindProfiles = () => slotPicker != null && slotPicker.Visible ? slotPicker.Items : new string[0];
        macrosView.BindProfile = () => slotPicker != null ? slotPicker.Index : -1;
        macrosView.BindProfilePicked += index =>
        {
            if (index >= 0 && index < slots.Count) SlotSwitched(slots[index], true, Screening && slots[index] == running);
        };
        StatusShown += (text, warn) => { statusText = text; statusWarn = warn; macrosView.ShowStatus(text, warn); };
        macrosView.RecordingEnded += () => { RefreshControls(); ShowSets(); };
        macrosView.BoundTo = BoundTo;
        macrosButton.Click += (s, e) => { if (macrosView.Visible) macrosView.Close(); else OpenMacros(); };
        buttonRows.MacroAsked += PickMacro;
        buttonRows.MacroItems = MacroItems;
    }

    // Not while a save runs (Save off with changes left): a second one would place the new macros again.
    bool CanSaveMacros()
    {
        return savesMacros && keyActions != null && !takenOver && !broken && !Screening && !unbinding
            && !((dirty || KeysChanged) && !saveButton.Enabled);
    }

    // The Bindings view's names of the macros the G keys point to, those read and those not saved yet, by the model's list.
    Dictionary<string, string> MacroNames()
    {
        var bodies = new Dictionary<string, byte[]>(storedMacros);
        if (keyActions != null)
            foreach (var binding in keyActions.Where(Macros.IsNew)) bodies[Macros.Key(binding)] = Macros.NewBody(binding);
        return bodies.Count == 0 ? null : Macros.Names(bodies, savesMacros ? macroList : null);
    }

    // A binding's macro steps: a new one's, or those read where it points; null for any other binding.
    byte[] MacroBody(byte[] binding)
    {
        byte[] body;
        if (Macros.IsNew(binding)) return Macros.NewBody(binding);
        return Macros.IsMacro(binding) && storedMacros.TryGetValue(Macros.Key(binding), out body) ? body : null;
    }

    bool SameMacro(byte[] binding, byte[] body)
    {
        var bindingBody = MacroBody(binding);
        return bindingBody != null && bindingBody.SequenceEqual(body);
    }

    // Whether a binding is the macro (MacroList.Owner), against the list as stored unless given.
    bool Uses(byte[] binding, MacroList.Entry macro, List<MacroList.Entry> entries = null)
    {
        var owner = macroList.Owner(entries ?? macroList.Entries(), binding, MacroBody(binding));
        return owner != null && owner.Number == macro.Number;
    }

    // A G key's binding for the macro numbered: where the keyboard already holds it (the key's own pointer first), else the steps with
    // the number, placed at the save.
    byte[] MacroBinding(byte[] body, int slot, int number)
    {
        var saved = storedKeyActions;
        var entries = macroList.Entries();
        Func<byte[], bool> holds = binding => Macros.IsMacro(binding) && SameMacro(binding, body)
            && (number <= 0 || Uses(binding, new MacroList.Entry { Number = number }, entries));
        var pointer = saved == null ? null : slot < saved.Length && holds(saved[slot]) ? saved[slot] : saved.FirstOrDefault(holds);
        return pointer != null ? (byte[])pointer.Clone() : Macros.NewBinding(body, number);
    }

    // A macro edited in the view: the G keys that used it take its new steps, saved with the profile, told as on the mouse screen.
    void MacroEdited(int number, byte[] before, byte[] after)
    {
        if (keyActions == null) return;
        bool changed = false;
        var entries = macroList.Entries();
        var edited = entries.FirstOrDefault(entry => entry.Number == number);
        if (edited != null && !before.SequenceEqual(after))
        {
            edited.Body = before;
            for (int slot = 0; slot < keyActions.Length; slot++)
            {
                if (!Uses(keyActions[slot], edited, entries)) continue;
                keyActions[slot] = MacroBinding(after, slot, number);
                changed = true;
            }
        }
        if (changed) KeysEdited(); else ShowViews();
    }

    List<BindPanel.Row> BindRows(byte[] body, bool shift)
    {
        if (keyActions == null || takenOver) return null;
        var names = MacroNames();
        var actions = KeyActionList;
        // A KeyFiles keyboard lists its bound keys and the one picked, not every key.
        var bindings = shift ? ShownLayer : keyActions;
        return Enumerable.Range(0, Math.Min(bindings.Length, keyNames.Length))
            .Where(slot => !kind.KeyFiles || slot == pickedSlot || Bound(slot)).Select(slot =>
        {
            int actionIndex = Bindings.Find(actions, bindings[slot]);
            return new BindPanel.Row
            {
                Slot = shift ? LayerCount + slot : slot, Name = keyNames[slot], Off = shift && Bindings.IsGShift(bindings[slot]),
                Now = actionIndex >= 0 ? actions[actionIndex].Name : Macros.Describe(bindings[slot], names)
            };
        }).ToList();
    }

    // The list's line under a macro: the running profile's G keys that use it, as shown here, then the other slots' read
    // (ReadOtherGKeys), each with its profile (sector N is MN).
    string BoundTo(MacroList.Entry macro)
    {
        if (keyActions == null) return "";
        var entries = macroList.Entries();
        var places = new List<string>();
        string keys = SlotNames(keyActions, Enumerable.Range(0, keyActions.Length).Where(slot => Uses(keyActions[slot], macro, entries)).ToList());
        if (keys != "") places.Add(keys + (slots.Count > 1 ? " (M" + gKeysSector + ")" : ""));
        foreach (var pair in otherGKeys.OrderBy(pair => pair.Key))
        {
            string other = SlotNames(pair.Value.Keys, OtherSlots(pair.Value, macro, entries));
            if (other != "") places.Add(other + " (M" + pair.Key + ")");
        }
        return string.Join("; ", places);
    }

    string SlotNames(byte[][] keys, List<int> matching) { return Bindings.SlotNames(keys, KeyCount(keys), matching, keyNames, keyNames); }

    // The keys of keyActions or another slot's, without their G-Shift layer.
    int KeyCount(byte[][] keys) { return LayerCount > 0 ? LayerCount : keys.Length; }

    // Unbind gives the G keys using the macro their factory bindings, then saves; the other slots using it are written in place,
    // without switching to them, each after a backup, a key changed since it was read keeping its binding.
    void Unbind(MacroList.Entry macro)
    {
        if (keyActions == null || !CanSaveMacros()) return;
        var entries = macroList.Entries();
        var bound = Enumerable.Range(0, keyActions.Length).Where(slot => Uses(keyActions[slot], macro, entries)).ToList();
        // One profile, and Default unbinds: the keys go back to it, then the save.
        if (kind.KeyFiles)
        {
            if (bound.Count == 0) { macrosView.RefreshBind(); return; }
            LogUserAction("Unbind a macro");
            foreach (int slot in bound) keyActions[slot] = (byte[])KeyBindings.DefaultAction.Bytes.Clone();
            KeysEdited();
            Save();
            return;
        }
        var others = otherGKeys.Select(pair => new { Sector = pair.Key, Keys = pair.Value.Keys, Slots = OtherSlots(pair.Value, macro, entries) })
            .Where(other => other.Slots.Count > 0).ToList();
        if (bound.Count == 0 && others.Count == 0) { macrosView.RefreshBind(); return; }
        int sector = gKeysSector, count = LayerCount, size = sectorSize;
        byte[][] factory = null;
        LogUserAction("Unbind a macro");
        unbinding = true;
        macrosView.RefreshBind();
        ShowStatus(others.Count > 0 ? "Unbinding from the other profiles…" : "Reading the G keys' factory bindings…");
        Action finished = () => { unbinding = false; macrosView.RefreshBind(); };
        Action readOthers = () => { if (others.Count == 0) return; otherGKeys.Clear(); ReadOtherGKeys(); };
        RunOnDevice(hidpp =>
        {
            factory = G915Lighting.UnboundLayers(hidpp, sector, size, count);
            if (others.Count > 0 && hidpp.Call(hidpp.FeatureIndex(0x8100), 2)[0] != 1)
                throw new RefusedException("The keyboard isn't on its onboard profiles");
            // A slot picked with its M key since the read would be written without a reload: it would keep playing what it held.
            var runningNow = others.Count == 0 ? null : hidpp.Call(hidpp.FeatureIndex(0x8100), 4);
            if (runningNow != null && others.Any(other => (runningNow[0] << 8 | runningNow[1]) == other.Sector))
                throw new RefusedException("The keyboard switched profiles: nothing unbound");
            foreach (var other in others)
            {
                var profile = MouseProtocol.ReadSector(hidpp, other.Sector, size);
                if (!MouseProtocol.Valid(profile)) throw new RefusedException("M" + other.Sector + "'s profile has a bad checksum");
                var keysNow = G915Lighting.ReadLayers(profile, count);
                var otherFactory = G915Lighting.UnboundLayers(hidpp, other.Sector, size, count);
                var unbound = Bindings.Copy(keysNow);
                foreach (int slot in other.Slots.Where(slot => keysNow[slot].SequenceEqual(other.Keys[slot]))) unbound[slot] = otherFactory[slot];
                if (Enumerable.Range(0, keysNow.Length).All(slot => unbound[slot].SequenceEqual(keysNow[slot]))) continue;
                BackUpProfile(hidpp, other.Sector, profile);
                MouseProtocol.WriteSector(hidpp, other.Sector, G915Lighting.WithLayers(profile, unbound, keysNow));
            }
        }, () =>
        {
            finished();
            readOthers();
            if (bound.Count == 0)
            {
                ShowStatus("Unbound from " + string.Join(", ", others.Select(other => "M" + other.Sector)));
                return;
            }
            if (gKeysSector != sector || keyActions == null || !CanSaveMacros())
            {
                ShowStatus("The keyboard changed meanwhile: not unbound here", true);
                return;
            }
            foreach (int slot in bound.Where(slot => Uses(keyActions[slot], macro))) keyActions[slot] = factory[slot];
            KeysEdited();
            Save();
        }, message => { finished(); readOthers(); ShowStatus(message, true); });
    }

    void OpenMacros()
    {
        if (!savesMacros) return;
        macrosButton.On = true;
        macrosButton.Invalidate();
        // On a KeyFiles keyboard, G HUB's limit for one macro isn't known; the macro file holds 4095 bytes (its entry's length) for
        // them all.
        macrosView.MaxLength = kind.KeyFiles ? 0x1FE : sectorSize - 2;
        macrosView.ShowStatus(statusText, statusWarn);
        buttonRows.ShiftOff();
        macrosView.Open();
        CountFree();
        ReadOtherGKeys();
    }

    // The other slots' G keys and the macros they point to, by sector, read while the Onboard macros view is open; emptied by each
    // read of the keyboard.
    class OtherGKeys
    {
        public byte[][] Keys;
        public Dictionary<string, byte[]> Macros;
    }
    readonly Dictionary<int, OtherGKeys> otherGKeys = new Dictionary<int, OtherGKeys>();

    // The latest batch of those reads, its status while it runs, and the status before it, shown again when the batch ends.
    int readBatch;
    string readingText;
    Action statusBeforeReads;

    // Reads each other slot in its own turn on the work queue, as the mouse screen reads its other profiles; nothing switches.
    void ReadOtherGKeys()
    {
        if (!savesMacros || keyActions == null) return;
        int runningSector = gKeysSector, size = sectorSize, count = LayerCount;
        var unread = slots.Where(sector => sector != runningSector && !otherGKeys.ContainsKey(sector)).ToList();
        if (unread.Count == 0) return;
        // Shown until the latest batch's last read ends, then the status before it again (a save's), unless another took its place.
        int batch = ++readBatch;
        if (readingText == null || statusText != readingText) statusBeforeReads = KeepStatus();
        readingText = "Reading " + string.Join(", ", unread.Select(sector => "M" + sector)) + "…";
        int left = unread.Count;
        Action ended = () =>
        {
            if (--left > 0 || batch != readBatch) return;
            bool shown = statusText == readingText;
            readingText = null;
            if (shown) statusBeforeReads();
        };
        ShowStatus(readingText);
        foreach (int sector in unread)
        {
            int slotSector = sector;
            byte[][] keys = null;
            Dictionary<string, byte[]> macros = null;
            RunOnDevice(hidpp =>
            {
                var profile = MouseProtocol.ReadSector(hidpp, slotSector, size);
                if (!MouseProtocol.Valid(profile)) return;
                keys = G915Lighting.ReadLayers(profile, count);
                macros = Macros.Read(hidpp, keys, size);
            }, () =>
            {
                ended();
                if (gKeysSector != runningSector || keys == null) return;
                otherGKeys[slotSector] = new OtherGKeys { Keys = keys, Macros = macros };
                macroList.AddFound(macros, Bindings.Reached(keys, count));
                macrosView.RefreshBind();
            }, message => ended());
        }
    }

    // The G keys of another slot that are the macro.
    List<int> OtherSlots(OtherGKeys other, MacroList.Entry macro, List<MacroList.Entry> entries)
    {
        return Enumerable.Range(0, other.Keys.Length).Where(slot =>
        {
            var binding = other.Keys[slot];
            byte[] steps;
            var owner = macroList.Owner(entries, binding, Macros.IsMacro(binding) && other.Macros.TryGetValue(Macros.Key(binding), out steps) ? steps : null);
            return owner != null && owner.Number == macro.Number;
        }).ToList();
    }

    // The bytes free on the keyboard for new macros, after the subtitle while the view is open.
    void CountFree()
    {
        if (kind.KeyFiles) return;
        int free = -1, size = sectorSize;
        RunOnDevice(hidpp =>
        {
            int sector;
            var profile = G915Lighting.ReadProfile(hidpp, out sector);
            free = G915Lighting.FreeMacroSectors(hidpp, sector, profile).Count;
        }, () =>
        {
            if (free >= 0 && macrosView.Visible)
                SubtitleNote("memory", (free * (size - 2)).ToString("N0", CultureInfo.InvariantCulture) + " bytes free");
        }, message => { });
    }

    // Macros on a G key's dropdown: the model's macros, each with its type, as its submenu; with none yet, the view opens.
    ToolStripItem[] MacroItems(int row)
    {
        int slot = RowSlot(row);
        if (!savesMacros || keyActions == null) return null;
        var items = new List<ToolStripItem>();
        foreach (var entry in macroList.Entries())
        {
            var body = entry.Body;
            var steps = Macros.Parse(body);
            if (steps == null) continue;
            int number = entry.Number;
            items.Add(new ToolStripMenuItem(entry.Name == "" ? "(no name)" : entry.Name, null,
                (s, e) => { if (keyActions != null && !Screening) Assign(slot, MacroBinding(body, slot, number)); })
                { ShortcutKeyDisplayString = Macros.KindName(steps) });
        }
        return items.Count == 0 ? null : items.ToArray();
    }

    void PickMacro(int slot, Control anchor)
    {
        if (!savesMacros || keyActions == null) return;
        var items = MacroItems(slot);
        if (items == null) { OpenMacros(); return; }
        ShowMacroMenu(items, anchor);
    }

    void ShowSlots()
    {
        if (slotPicker == null) return;
        slotPicker.Items = slots.Select(sector => "M" + sector).ToArray();
        slotPicker.Visible = slots.Count > 1;
        FooterPickerShown = slotPicker.Visible;
        slotPicker.Index = slots.IndexOf(running);
        slotPicker.Invalidate();
        saveButton.Text = slotPicker.Visible && slots.Contains(running) ? "Save to M" + running : "Save to keyboard";
        saveButton.Invalidate();
    }

    void ShowFiles()
    {
        if (filePicker == null) return;
        filePicker.Items = profileFiles.Select((entry, i) => "P" + (i + 1)).ToArray();
        filePicker.Visible = profileFiles.Count > 1;
        FooterPickerShown = filePicker.Visible;
        filePicker.Index = profileFiles.FindIndex(entry => entry.Number == runningFile);
        filePicker.Invalidate();
        if (!kind.SavesRunningProfile) return;
        saveButton.Text = filePicker.Visible && filePicker.Index >= 0 ? "Save to " + FileName(runningFile) : "Save to keyboard";
        saveButton.Invalidate();
    }

    string FileName(int number) { return "P" + (profileFiles.FindIndex(entry => entry.Number == number) + 1); }

    // 0x8100 event fn 0 is a new running profile on the mice (MousePage.Heard); 0x8040 event fn 0 a new brightness, from the
    // keyboard's brightness key. The G815 sends both (2026-11-20); the window's activation checks too (MainWindow), for an event missed
    // while G-Lite was closed or a keyboard that sends none.
    public void Heard(byte feature, int fn, byte[] report = null)
    {
        // The end of a switch scan: 0x8071 event fn 3 `02 00 80` (docs/research/keyboards.md, OpenLogi's adapter).
        if (fn == 3 && scanFeature != 0 && feature == scanFeature && report != null && report[4] == 2 && report[5] == 0 && report[6] == 0x80)
            RunOnDevice(SendAnalogAgain);
        if (fn != 0) return;
        if (profilesFeature != 0 && feature == profilesFeature) CheckSlot();
        if (filesFeature != 0 && feature == filesFeature) CheckFile();
        if (brightnessFeature != 0 && feature == brightnessFeature) CheckBrightness();
    }

    // On activation. An asleep keyboard takes about 3 s per read, which would hold edits made right after.
    public void CheckKeyboard()
    {
        if (found.Asleep) return;
        CheckSlot();
        CheckFile();
        CheckBrightness();
    }

    void CheckBrightness()
    {
        if (brightnessFeature == 0 || checkingBrightness) return;
        checkingBrightness = true;
        int level = -1, startedAt = previewSequence;
        RunOnDevice(hidpp => level = G515Profile.Brightness(hidpp), () =>
        {
            checkingBrightness = false;
            if (level < 0 || level > 100 || level == brightness || startedAt != previewSequence || debounce.Enabled) return;
            Log.Add(DeviceLabel, "found", "brightness " + level + "% set on the keyboard");
            brightness = level;
            storedBrightness = level;
            if (!Screening && Settings.Get(Remembered) != null) Settings.Set(Remembered, current.ToText(level) + BarText(level));
            Edited();
            RefreshControls();
        }, message => { checkingBrightness = false; });
    }

    void CheckSlot()
    {
        if (slotPicker == null || (slots.Count < 2 && !takenOver) || checkingSlot) return;
        checkingSlot = true;
        int now = 0;
        bool host = false, switched = false;
        List<LogitechSoftware> software = null;
        RunOnDevice(hidpp =>
        {
            now = KeyboardCalls.RunningSector(hidpp, out host);
            if (!host) return;
            switched = LeaveHostMode(hidpp, out software);
            if (switched) now = KeyboardCalls.RunningSector(hidpp, out host);
        }, () =>
        {
            checkingSlot = false;
            if (host && !takenOver)
            {
                Log.Add(DeviceLabel, "found", "the keyboard left its onboard profiles"
                    + (software != null && software.Count > 0 ? ", run by " + Names(software) : ""));
                takenOver = true;
                takenBy = software != null && software.Count > 0 ? software : null;
                slots = new List<int>();
                RefreshControls();
                ClearStatus();
                return;
            }
            if (now != 0 && (takenOver || switched))
            {
                Log.Add(DeviceLabel, "found", "the keyboard runs its onboard profiles again");
                takenOver = false;
                takenBy = null;
                if (switched) Note = BackOnboard;
                RunOnDevice(SendGameKeys);
                // Back on another profile than before is an M-key switch: the live lighting and the preset go.
                if (running != 0 && now != running) SlotSwitched(now, false); else Load();
                return;
            }
            if (now == 0 || now == running) return;
            Log.Add(DeviceLabel, "found", "M" + now + " picked on the keyboard");
            SlotSwitched(now, false);
        }, message => { checkingSlot = false; });
    }

    void CheckFile()
    {
        if (filePicker == null || profileFiles.Count < 2 || checkingFile) return;
        checkingFile = true;
        int now = 0;
        RunOnDevice(hidpp => now = KeyboardCalls.RunningFile(hidpp), () =>
        {
            checkingFile = false;
            if (now == runningFile) return;
            // FN+F5's Customizable Analog Profile, which no directory lists: the Analog view is off, and its status says so.
            if (now == Analog.Customizable && analog != null)
            {
                Log.Add(DeviceLabel, "found", "FN+F5 picked on the keyboard");
                runningFile = now;
                ForgetAnalog();
                RefreshControls();
                ClearStatus();
                return;
            }
            if (!profileFiles.Any(entry => entry.Number == now)) return;
            Log.Add(DeviceLabel, "found", FileName(now) + " picked on the keyboard");
            FileSwitched(now, false);
        }, message => { checkingFile = false; });
    }

    // Another profile runs, or a restored one, which drops what was set live: the Analog view is off until the load reads it. The
    // values G-Lite keeps (the G512 X) belong to no profile, and stay.
    void ForgetAnalog()
    {
        if (analog == null || !kind.SavesRunningProfile) return;
        analogTimer.Stop();
        analog.Forget();
        analogProfile = null;
    }

    // fn 9 hands the lighting back to the keyboard, which shows the profile's own; the load claims it again for G-Lite's lighting, as
    // when the screen opens. Its actuation and Rapid Trigger settings are the profile's, as when it's picked on the keyboard.
    void FileSwitched(int number, bool picked)
    {
        var entry = profileFiles.FirstOrDefault(candidate => candidate.Number == number);
        if (entry == null || (picked && number == runningFile)) return;
        if (picked) LogUserAction("Switch to " + FileName(number));
        runningFile = number;
        ForgetAnalog();
        RefreshControls();
        if (picked) RunOnDevice(hidpp => RunProfile(hidpp, entry));
        else if (analogKept != null) RunOnDevice(SendAnalogAgain);
        Load();
    }

    // Another onboard profile runs, picked here or with an M key. The keyboard shows that profile's saved lighting, so a live lighting
    // not saved goes, as it does on the keyboard alone, and the preset goes back to – (docs/G815-plan.md, step 2). Save is off until
    // the new slot is read, or it would write the old slot's lighting into it.
    void SlotSwitched(int sector, bool picked, bool again = false)
    {
        if (sector == running && !again) return;
        if (picked) LogUserAction("Switch to M" + sector);
        running = sector;
        // A live effect or the Screen effect stops too: the keyboard shows the new profile's lighting (decided 2026-11-21).
        if (Screening)
        {
            ScreenOff();
            current = stored != null ? stored.Clone() : new Lighting();
            liveSettings = false;
        }
        DropPreset();
        Settings.Remove(Remembered);
        bar = null;
        part = 0;
        dirty = false;
        edits++;
        DropKeyEdits();
        previewSequence++;
        debounce.Stop();
        RefreshControls();
        RunOnDevice(hidpp =>
        {
            G915Lighting.Release(hidpp);
            claimed = false;
            if (picked) KeyboardCalls.RunSector(hidpp, sector);
        });
        Load();
    }

    void Changed(bool now, bool sliding = false)
    {
        if (loading) return;
        if (live) unknownStored = false;
        dirty = true;
        edits++;
        Edited();
        if (sliding) Values(); else RefreshControls();
        ClearStatus();
        // While a slider moves, sent at most every 120 ms rather than once it stops: restarting the timer on each move sent nothing
        // during a drag.
        if (now) { debounce.Stop(); Preview(); }
        else if (!debounce.Enabled) debounce.Start();
    }

    // While a slider moves, only the values beside the sliders: the whole refresh redraws the key picture, which made the slider
    // stutter. The rest follows at each send (the debounce tick).
    void Values()
    {
        if (speed.Enabled) speedValue.Text = speed.Value + "%";
        if (intensity != null && intensity.Enabled) intensityValue.Text = intensity.Value + "%";
    }

    protected override void ClearStatus()
    {
        if (broken) { ShowBroken(); return; }
        if (takenOver && takenBy != null) ShowHostMode(takenBy, "keyboard");
        else if (takenOver)
            ShowError("G HUB or another app has taken over the keyboard. Close it to save.");
        else if (openView == AnalogView && analog != null) ShowStatus(AnalogStatus());
        else
        if (DynamicLightingOn())
            ShowStatus("Windows Dynamic Lighting is on and may override this.", true,
                () => Process.Start("ms-settings:personalization-lighting"), "Open Windows settings");
        else if (Screening)
        {
            var why = Paused();
            if (why != null) ShowStatus(why, true);
            else if (!Sampling && animationProblem != null) ShowStatus(animationProblem, true);
            else if (Sampling && ScreenCapture.Missing(setup.Monitor))
                ShowStatus("The chosen monitor isn't connected. Using the main monitor.", true);
            else ShowStatus(ProfileEdited ? "Live only. " + EditedText + " not saved: turn off the " + EffectName + " effect to save." : "Live only.");
        }
        else if (live && kind.Profile)
            ShowStatus(dirty ? "Set by G-Lite, not saved to the keyboard"
                : ProfileEdited ? EditedText + " not saved to " + (slots.Contains(running) && slots.Count > 1 ? "M" + running : "the keyboard")
                : Known() ? "Matches the keyboard" : "");
        else if (live && kind.SavesRunningProfile)
            ShowStatus(dirty ? "Set by G-Lite, not saved to the keyboard" : Known() ? "Matches the keyboard" : "");
        else if (live) ShowStatus(Known() ? "Set by G-Lite, not saved to the keyboard" : "");
        else ShowStatus(dirty ? "Not saved to the keyboard" : stored == null ? "" : "Matches the keyboard");
    }

    public static int TestDynamicLighting = -1;

    public static bool DynamicLightingOn()
    {
        if (TestDynamicLighting >= 0) return TestDynamicLighting == 1;
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Lighting"))
            return key != null && Equals(key.GetValue("AmbientLightingEnabled"), 1);
    }

    void ShowBroken()
    {
        const string half = "The lighting saved on the keyboard is half written.";
        var last = fix;
        if (last != null)
            ShowStatus(half + " Last backup: " + When(last) + ".", true,
                () => Restore(last, "the backup from " + When(last), false), "Restore backup");
        else ShowStatus(half, true, FactoryReset, "Factory reset");
    }

    void ShowBackups()
    {
        BackupMenu(backupsButton, BackupId, "Factory reset", FactoryReset,
            entry => !G515Profile.FilesAreValid(entry.Files) ? "damaged, can't be restored"
                : entry.Get(G515Profile.WholeMark) == null ? "lighting only" : "",
            entry => G515Profile.FilesAreValid(entry.Files), entry => Restore(entry, "the backup from " + When(entry), false));
    }

    // Restoring a backup takes none (each restore would add one, and push older ones out); a factory reset does.
    void Restore(Backups.Entry backup, string what, bool factory)
    {
        debounce.Stop();
        previewSequence++;
        saveButton.Enabled = false;
        ShowStatus(factory ? "Resetting the keyboard…" : "Restoring " + what + "…");
        LogUserAction(factory ? "Factory reset" : "Restore " + what);
        int level = storedBrightness;
        // The power-on settings G-Lite offers go back on, as the keyboards G-Lite hadn't touched read them (docs/G515.md), each
        // with its colours as read; the demo at startup stays as it is.
        var powerSettings = factory && powerOn != null
            ? powerOn.Where(pair => pair.Key != StartupEffect.Demo).ToDictionary(pair => pair.Key, pair => pair.Value != null)
            : new Dictionary<int, bool>();
        var powerSet = new Dictionary<int, bool>();
        string powerFailed = null;
        RunRestore(hidpp =>
        {
            if (factory)
            {
                Backups.Save(BackupId, Backup(hidpp), DeviceLabel);
                G515Profile.FactoryReset(hidpp);
            }
            else G515Profile.Restore(hidpp, backup.Files, backup.Data);
            // The files are done: a power-on setting that fails is said, not taken as the reset or restore failing.
            try
            {
                if (factory)
                    foreach (var setting in powerSettings)
                    {
                        StartupEffect.Set(hidpp, found, setting.Key, true, setting.Value);
                        powerSet[setting.Key] = true;
                    }
                else foreach (var pair in StartupEffect.PutBack(hidpp, found, backup.Data)) powerSet[pair.Key] = pair.Value;
            }
            catch (HidppError ex) { powerFailed = ex.Message; }
            catch (TimeoutException ex) { powerFailed = ex.Message; }
            catch (RefusedException ex) { powerFailed = ex.Message; }
            claimed = false;
            if (level >= 0) G515Profile.SetBrightness(hidpp, level);
        }, () =>
        {
            foreach (var pair in powerSet) StartupEffect.Remember(pair.Key, found, pair.Value);
            Note = (factory ? "Reset to the factory settings" : "Restored " + what)
                + (powerFailed == null ? "" : ", but the power-on settings weren't set: " + powerFailed);
            dirty = false;
            Load();
        }, ShowFailed);
    }

    void FactoryReset() { Restore(null, null, true); }

    // One backup of all the keyboard holds that G-Lite writes: its onboard files and its power-on settings, put back whole by Restore.
    Dictionary<string, byte[]> Backup(Hidpp hidpp)
    {
        var data = G515Profile.Whole(hidpp);
        foreach (var pair in StartupEffect.Backup(hidpp, found)) data[pair.Key] = pair.Value;
        return data;
    }

    protected override void Revert()
    {
        if (kind.KeyFiles && keyActions != null) DropKeyEdits();
        if (Screening)
        {
            ScreenOff();
            dirty = true;
            current = stored != null ? stored.Clone() : new Lighting();
        }
        if (live) { Forget(); if (kind.Profile || kind.SavesRunningProfile) Load(); return; }
        if (stored == null) { RefreshControls(); ClearStatus(); return; }
        current = stored.Clone();
        brightness = storedBrightness;
        edits++;
        Release();
        RefreshControls();
        ClearStatus();
    }

    // This keyboard doesn't list Pulsar Point as a live effect.
    bool pulsarSavedOnly;

    void Preview()
    {
        if (Screening)
        {
            Settings.Set(Saved, setup.ToText());
            if (!Sampling) Settings.Set(Active, ActiveText);
            int screenLevel = brightness;
            previewSequence++;
            RunOnDevice(hidpp =>
            {
                if (screenLevel != G515Profile.Brightness(hidpp)) G515Profile.SetBrightness(hidpp, screenLevel);
            }, ClearStatus);
            return;
        }
        idleLevel = 0;
        var lighting = current.Clone();
        int level = brightness, startedAt = ++previewSequence;
        bool repaint = leftScreen;
        leftScreen = false;
        if (live) { Apply(lighting, bar == null ? null : bar.Clone(), level, startedAt); return; }
        bool known = Known(), wasUnknown = unknownStored;
        RunOnDevice(hidpp =>
        {
            if (startedAt != previewSequence) return;
            if (level != G515Profile.Brightness(hidpp)) G515Profile.SetBrightness(hidpp, level);
            if (!known || !claimed && !repaint && !wasUnknown && lighting.Same(stored)) return;
            // Without it as a live effect, the keyboard shows its saved lighting until a save.
            if (lighting.Effect == G515Profile.PulsarPoint && !G515Profile.PlaysLive(hidpp, lighting.Effect))
            {
                pulsarSavedOnly = true;
                if (claimed) { G515Profile.Release(hidpp); claimed = false; }
                return;
            }
            if (!claimed) { G515Profile.Claim(hidpp); claimed = true; }
            try { G515Profile.Preview(hidpp, lighting); }
            catch (HidppError ex) { if (ex.Code != 5) throw; G515Profile.Claim(hidpp); G515Profile.Preview(hidpp, lighting); }
        }, () =>
        {
            if (startedAt != previewSequence) return;
            if (pulsarSavedOnly) RefreshControls();
            ClearStatus();
        });
    }

    void Save()
    {
        if (openView == AnalogView && analog != null) { SaveAnalog(); return; }
        if (live && kind.SavesRunningProfile) { SaveRunning(); return; }
        if (live) { SaveProfile(); return; }
        var lighting = current.Clone();
        int level = brightness;
        bool lightingToo = dirty;
        var keys = KeysChanged ? Bindings.Copy(keyActions) : null;
        var keysWere = Bindings.Copy(storedKeyActions);
        // Each new macro's entry in the list, which remembers where the save puts it.
        var newOwners = keys != null && macroList != null ? macroList.NewOwners(keys) : new Dictionary<int, int>();
        var placedBodies = new Dictionary<int, byte[]>();
        if (keys != null) for (int i = 0; i < keys.Length; i++) if (Macros.IsNew(keys[i])) placedBodies[i] = Macros.NewBody(keys[i]);
        // The macros already on the keyboard too: a save can move their file (G515KeyFiles.StoreKeys).
        var keysAtStart = Bindings.Copy(keys);
        if (keys != null)
        {
            var entries = macroList == null ? new List<MacroList.Entry>() : macroList.Entries();
            for (int i = 0; i < keys.Length; i++)
            {
                var body = Macros.IsMacro(keys[i]) ? MacroBody(keys[i]) : null;
                if (body == null) continue;
                placedBodies[i] = body;
                var owner = macroList == null ? null : macroList.Owner(entries, keys[i], body);
                if (owner != null) newOwners[i] = owner.Number;
            }
        }
        int editsAtStart = edits, keyEditsAtStart = keyEdits;
        saveButton.Enabled = false;
        ShowStatus("Saving…");
        LogUserAction("Save to keyboard");
        RunOnDevice(hidpp =>
        {
            Backups.Save(BackupId, Backup(hidpp), DeviceLabel);
            // The keys first: the lighting's save then lists their new CRC32s with the directory it reads.
            if (keys != null)
            {
                G515KeyFiles.StoreKeys(hidpp, keys, keysWere);
                claimed = false;
            }
            if (!lightingToo) return;
            G515Profile.Store(hidpp, G515Profile.Snapshot(hidpp), lighting);
            claimed = false;
        }, () =>
        {
            if (lightingToo)
            {
                stored = lighting;
                storedBrightness = level;
                // On after a Revert meanwhile too: it went back to the lighting before this save.
                dirty = editsAtStart != edits;
                unknownStored = false;
            }
            // As SaveProfile: what was saved is what the keyboard holds at once, so Save stays off and a new macro isn't placed twice
            // before the read below.
            if (keys != null) storedKeyActions = keys;
            foreach (var pair in placedBodies) storedMacros[Macros.Key(keys[pair.Key])] = pair.Value;
            if (keys != null && macroList != null) macroList.RememberPlaced(newOwners, keys);
            if (keys != null && keyEditsAtStart == keyEdits) keyActions = Bindings.Copy(keys);
            else if (keys != null && keyActions != null) TakePlaces(keysAtStart, keys);
            RefreshControls();
            ShowStatus("Saved to the keyboard");
            if (keys != null) ReadKeyBindings(keyEditsAtStart);
        }, message =>
        {
            // The changes stay on screen, for another Save.
            ShowStatus("Not saved: " + message, true);
            RefreshControls();
        });
    }

    // Keys changed again during a save: every key with a macro just saved takes the place it got.
    void TakePlaces(byte[][] keysAtStart, byte[][] keysSaved)
    {
        for (int i = 0; i < keyActions.Length; i++)
        {
            int at = Array.FindIndex(keysAtStart, binding => binding.Length >= 4 && binding[0] == 0x00 && binding.SequenceEqual(keyActions[i]));
            if (at >= 0) keyActions[i] = (byte[])keysSaved[at].Clone();
        }
    }

    string ProfileBackups { get { return found.SettingsKey; } }

    string MacroBackups { get { return found.SettingsKey + ".macros"; } }

    // Saves into the active onboard profile, after a backup of it. The keyboard then runs the lighting itself, so nothing is
    // remembered to send again.
    void SaveProfile()
    {
        var lighting = current.Clone();
        var others = bar == null ? null : bar.Clone();
        // Only G keys changed: the lighting stays as saved, which also covers one G-Lite can't read.
        bool lightingToo = dirty;
        int newRate = RateChanged ? reportRate : 0;
        var keys = KeysChanged ? Bindings.Copy(keyActions) : null;
        byte[][] keysWere = Bindings.Copy(storedKeyActions), keysAtStart = Bindings.Copy(keys);
        int keysSector = gKeysSector, editsAtStart = edits, keyEditsAtStart = keyEdits;
        var placedBodies = new Dictionary<int, byte[]>();
        // Each new macro's entry in the list, which remembers where the save puts it.
        var newOwners = savesMacros && macroList != null ? macroList.NewOwners(keys) : new Dictionary<int, int>();
        debounce.Stop();
        previewSequence++;
        saveButton.Enabled = false;
        ShowStatus("Saving…");
        LogUserAction("Save to keyboard");
        RunOnDevice(hidpp =>
        {
            if (clusters == null) clusters = G915Lighting.Clusters(hidpp);
            int sector, buttons;
            var profile = G915Lighting.ReadProfile(hidpp, out sector, out buttons, kind.ProfileFormat);
            var built = lightingToo ? G915Lighting.Build(profile, clusters, lighting, others, !kind.NoIdleTimes, kind.ProfileFormat) : profile;
            if ((keys != null || newRate > 0) && sector != keysSector)
                throw new RefusedException("The keyboard switched profiles: read it again before saving " + (kind.SavesReportRate ? "to it" : "the G keys"));
            BackUpProfile(hidpp, sector, profile);
            if (keys != null)
            {
                // The new macros' steps by G key, to name the pointers they get.
                for (int i = 0; i < keys.Length; i++) if (Macros.IsNew(keys[i])) placedBodies[i] = Macros.NewBody(keys[i]);
                // The sectors they take are backed up apart from the profile, whose backup the Backups menu lists.
                G915Lighting.PlaceMacros(hidpp, sector, profile, keys,
                    sectors => Backups.Save(MacroBackups, sectors, DeviceLabel));
                built = kind.GShift ? G915Lighting.WithLayers(built, keys, keysWere)
                    : G915Lighting.WithButtons(built, keys.Take(keys.Length / 2).ToArray(), keysWere);
                // As written, a G-Shift slot that was unset now the G key's own.
                G915Lighting.ReadLayers(built, keys.Length / 2).CopyTo(keys, 0);
            }
            if (newRate > 0) built = G915Lighting.WithReportRate(built, newRate);
            G915Lighting.Store(hidpp, sector, built, kind.ReloadThroughHostMode, kind.ProfileFormat == 5 ? profile : null);
            claimed = false;
        }, () =>
        {
            if (lightingToo)
            {
                Settings.Remove(Remembered);
                stored = lighting;
                unknownStored = false;
                // Never turned on here: a profile picked meanwhile dropped the edits.
                if (editsAtStart == edits) dirty = false;
            }
            // Not once another profile was picked: its keys are read next.
            if (keys != null && running == keysSector) storedKeyActions = keys;
            if (newRate > 0 && running == keysSector)
            {
                storedReportRate = newRate;
                // A read that landed during the save had put the old one back.
                if (keyEditsAtStart == keyEdits) reportRate = newRate;
            }
            foreach (var pair in placedBodies) storedMacros[Macros.Key(keys[pair.Key])] = pair.Value;
            if (keys != null && macroList != null) macroList.RememberPlaced(newOwners, keys);
            if (keys != null && keyEditsAtStart == keyEdits) keyActions = Bindings.Copy(keys);
            else if (keys != null && keyActions != null) TakePlaces(keysAtStart, keys);
            if (savesMacros && macrosView.Visible) { macrosView.RefreshBind(); CountFree(); }
            RefreshControls();
            ShowStatus("Saved to the keyboard");
        }, ShowFailed);
    }

    // A save or a restore failed: what's on screen isn't saved, so Save is on again.
    void ShowFailed(string message)
    {
        ShowStatus(message, true);
        RefreshControls();
    }

    // Saves into the 0x8101 profile the keyboard runs (the RAPID keyboards, the G915 X), after a backup of it and of the directory,
    // which the save changes too. As with SaveProfile, the keyboard then runs the lighting itself.
    void SaveRunning()
    {
        var lighting = current.Clone();
        int expected = runningFile, editsAtStart = edits;
        debounce.Stop();
        previewSequence++;
        saveButton.Enabled = false;
        ShowStatus("Saving…");
        LogUserAction(saveButton.Text);
        RunOnDevice(hidpp =>
        {
            LeaveHostModeToSave(hidpp);
            var runningProfile = G515Profile.ReadRunning(hidpp, expected, kind.RunningLength);
            BackUpRunning(hidpp, runningProfile);
            var built = kind.NoIdleTimes ? G515Profile.BuildRapid(runningProfile.Profile, lighting)
                : G515Profile.BuildKeepingNever(runningProfile.Profile, lighting);
            StoreRunningProfile(hidpp, runningProfile, built);
            SetIdleTimes(hidpp, built);
        }, () =>
        {
            Settings.Remove(Remembered);
            stored = lighting;
            unknownStored = false;
            if (editsAtStart == edits) dirty = false;
            RefreshControls();
            ShowStatus("Saved to the keyboard");
        }, ShowFailed);
    }

    // The view's values differ from the running profile's: Save in the Analog view saves them, and only them.
    bool AnalogSavable
    {
        get
        {
            return analog != null && kind.SavesRunningProfile && analog.Settings.Edited && analogProfile != null && runningFile == analogProfile.Entry
                && analog.Settings.Entry == analogProfile.Entry && !takenOver;
        }
    }

    string AnalogStatus()
    {
        string name = profileFiles.Count > 1 && profileFiles.Any(entry => entry.Number == runningFile) ? FileName(runningFile) : "the keyboard";
        if (runningFile == Analog.Customizable) return "FN+F5 runs, with its own analog settings";
        if (analogProfile == null) return "";
        if (!kind.SavesRunningProfile) return analogKept == null ? "" : "Set by G-Lite, not saved to the keyboard";
        return (AnalogSavable ? "Set live, not saved to " : "Saved in ") + name;
    }

    // As SaveRunning, with only the analog bytes changed, and the keys' own points and changed distances in new files (Analog.Prepare);
    // FN+F5's profile, in no directory, is refused by ReadRunning.
    void SaveAnalog()
    {
        var settings = analog.Settings.Within(analogTop);
        if (analogProfile == null) return;
        var keyIds = analog.KeyIds;
        int expected = runningFile;
        saveButton.Enabled = false;
        ShowStatus("Saving…");
        LogUserAction(saveButton.Text + ": analog settings " + settings.ToText());
        RunOnDevice(hidpp =>
        {
            var runningProfile = G515Profile.ReadRunning(hidpp, expected, kind.RunningLength);
            BackUpRunning(hidpp, runningProfile);
            byte[] directory;
            var built = Analog.Prepare(hidpp, runningProfile, settings, out directory, keyIds, FilesBackupsNeed());
            StoreRunningProfile(hidpp, runningProfile, built, directory);
        }, () =>
        {
            Note = "Saved to " + (profileFiles.Count > 1 ? FileName(expected) : "the keyboard");
            Load();
        }, message =>
        {
            ShowStatus("Not saved: " + message, true);
            RefreshControls();
        });
    }

    // The G915 X is in host mode while G-Lite drives its lights: they go back to the keyboard first, so the save runs from onboard
    // mode, as on the RAPID keyboards, which never leave it.
    void LeaveHostModeToSave(Hidpp hidpp)
    {
        if (HostMode) G515Profile.Release(hidpp);
    }

    // The saved times set live too, on a keyboard that has them; the profile holds them either way, so a refusal (in the log) or no
    // answer doesn't make the save look failed.
    void SetIdleTimes(Hidpp hidpp, byte[] profile)
    {
        if (kind.NoIdleTimes) return;
        try { G515Profile.SetIdleTimes(hidpp, profile); }
        catch (HidppError) { }
        catch (TimeoutException) { }
    }

    // Before a save into the running profile: the directory and the profile, which the save changes both, and on the analog keyboards
    // the files the profile names (its actuation points and distances), whose entries the save can replace.
    void BackUpRunning(Hidpp hidpp, G515Profile.RunningProfile running)
    {
        var data = new Dictionary<string, byte[]>
        {
            { "0000", running.Directory }, { running.Entry.File.ToString("X4"), running.Profile }
        };
        if (analog != null)
            foreach (var named in Analog.NamedEntries(running.Directory, running.Profile))
            {
                var file = G515Profile.ReadFile(hidpp, named.File, named.Length);
                if (file != null) data[named.File.ToString("X4")] = file;
            }
        Backups.Save(ProfileBackups, data, DeviceLabel);
    }

    HashSet<uint> FilesBackupsNeed()
    {
        return new HashSet<uint>(Backups.List(ProfileBackups).SelectMany(entry =>
        {
            var held = BackupProfile(entry);
            return held == null ? new uint[0] : Analog.NeededBy(entry.Data, entry.Data[held.File.ToString("X4")]);
        }));
    }

    // The profile a backup of BackUpRunning holds: the one its directory lists, with its CRC32; null when damaged.
    OnboardEntry BackupProfile(Backups.Entry entry)
    {
        var profiles = OnboardEntry.Read(entry.Get("0000")).Where(listed => listed.IsProfile && listed.File > 0
            && entry.Get(listed.File.ToString("X4")) != null).ToList();
        if (profiles.Count != 1) return null;
        var profile = entry.Get(profiles[0].File.ToString("X4"));
        return profile.Length == kind.RunningLength && G515Profile.Crc32(profile) == profiles[0].Checksum ? profiles[0] : null;
    }

    void ShowRunningBackups()
    {
        BackupMenu(backupsButton, ProfileBackups, null, null,
            entry =>
            {
                var held = BackupProfile(entry);
                if (held == null) return "damaged, can't be restored";
                var lighting = G515Profile.Decode(entry.Data[held.File.ToString("X4")]);
                return (profileFiles.Count > 1 ? FileNameOfFile(held.File) + ", " : "")
                    + (lighting == null ? "an effect G-Lite doesn't know" : G515Profile.EffectById(lighting.Effect).Name);
            },
            entry => BackupProfile(entry) != null, RestoreRunning);
    }

    string FileNameOfFile(int file)
    {
        var entry = profileFiles.FirstOrDefault(candidate => candidate.File == file);
        return entry == null ? "file " + file.ToString("X2") : FileName(entry.Number);
    }

    // Writes a backup's profile back into the profile the keyboard runs, which must be the one it was taken from. It also mends a save
    // or a restore that stopped between the profile and the directory.
    void RestoreRunning(Backups.Entry entry)
    {
        var held = BackupProfile(entry);
        int expected = runningFile;
        var backup = entry.Data[held.File.ToString("X4")];
        string what = "the backup from " + When(entry);
        debounce.Stop();
        previewSequence++;
        saveButton.Enabled = false;
        ShowStatus("Restoring " + what + "…");
        LogUserAction("Restore " + what);
        RunRestore(hidpp =>
        {
            LeaveHostModeToSave(hidpp);
            var runningProfile = G515Profile.ReadRunning(hidpp, expected, kind.RunningLength, backup);
            if (runningProfile.Entry.File != held.File || runningProfile.Entry.Number != held.Number)
                throw new RefusedException("The keyboard runs another profile than the one in this backup");
            // Restoring a backup takes none: each restore would add one, and push older ones out.
            byte[] directory = null;
            var restored = analog == null ? backup : Analog.PrepareRestore(hidpp, runningProfile, backup, entry.Data, out directory, FilesBackupsNeed());
            G515Profile.StoreRunning(hidpp, runningProfile, restored, directory);
            claimed = false;
            SetIdleTimes(hidpp, backup);
        }, () =>
        {
            ForgetAnalog();
            Settings.Remove(Remembered);
            Note = "Restored " + what;
            dirty = false;
            Load();
        }, ShowFailed);
    }

    // The profile and, on a keyboard G-Lite saves macros to, the sectors its macros use (under Macros.BackupKey), so its restore can
    // put them back.
    void BackUpProfile(Hidpp hidpp, int sector, byte[] profile)
    {
        var data = savesMacros ? MouseProtocol.MacroBackup(hidpp, profile, profile.Length, false) : new Dictionary<string, byte[]>();
        data[sector.ToString("X4")] = profile;
        Backups.Save(ProfileBackups, data, DeviceLabel);
    }

    // A profile backup's sector: its one key besides its macros'.
    static int BackupSector(Backups.Entry entry)
    {
        var keys = entry.Data.Keys.Where(key => !Macros.IsBackupKey(key)).ToList();
        int sector;
        return keys.Count == 1
            && int.TryParse(keys[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out sector)
            && sector > 0 && sector < 0x100
            && MouseProtocol.Valid(entry.Data[keys[0]]) ? sector : -1;
    }

    void ShowProfileBackups()
    {
        BackupMenu(backupsButton, ProfileBackups, "Restore " + FactoryName,
            () => RestoreProfile(null),
            entry =>
            {
                if (BackupSector(entry) < 0) return "damaged, can't be restored";
                var lighting = G915Lighting.Decode(entry.Data[BackupSector(entry).ToString("X4")],
                    clusters == null ? kind.ProfileFormat == 5 ? 0 : 1 : G915Lighting.Keys(clusters), false, kind.ProfileFormat);
                return lighting == null ? "an effect G-Lite doesn't know" : G515Profile.EffectById(lighting.Effect).Name;
            },
            entry => BackupSector(entry) > 0, RestoreProfile);
    }

    string FactoryName
    {
        get { return kind.SavesReportRate ? "the factory lighting and F keys" : kind.GKeys != null ? "the factory profile" : "the factory lighting"; }
    }

    // A backup holds the whole profile, so it brings back its G keys with its lighting. A null backup restores the factory lighting,
    // and the factory G keys on a keyboard whose G keys G-Lite edits; the rest of the profile (M1-M3) stays.
    void RestoreProfile(Backups.Entry entry)
    {
        int sector = entry == null ? -1 : BackupSector(entry);
        var backup = entry == null ? null : entry.Data[sector.ToString("X4")];
        int keyCount = kind.GKeys == null ? 0 : kind.GKeys.Length;
        string what = entry != null ? "the backup from " + When(entry) : FactoryName;
        debounce.Stop();
        previewSequence++;
        saveButton.Enabled = false;
        ShowStatus("Restoring " + what + "…");
        LogUserAction("Restore " + what);
        RunRestore(hidpp =>
        {
            int now, buttons;
            var current = G915Lighting.ReadProfile(hidpp, out now, out buttons, kind.ProfileFormat, backup != null && kind.ProfileFormat == 5);
            if (backup != null && now != sector)
                throw new RefusedException("The keyboard runs another profile than the one in this backup");
            var profile = backup ?? G915Lighting.FactoryLighting(hidpp, now, current, kind.ProfileFormat);
            if (backup == null && keyCount > 0) profile = G915Lighting.FactoryButtons(hidpp, now, profile, keyCount);
            // Restoring a backup takes none (each restore would add one, and push older ones out); the factory profile does.
            if (backup == null) BackUpProfile(hidpp, now, current);
            // The backup's macros the keyboard no longer holds go back to free sectors first, backed up as a save's are.
            if (backup != null && savesMacros)
                profile = MouseProtocol.WithMacros(hidpp, profile, false, profile.Length,
                    number => entry.Get(Macros.BackupKey(number)),
                    kept => G915Lighting.FreeMacroSectors(hidpp, now, current, kept),
                    sectors => Backups.Save(MacroBackups, sectors, DeviceLabel));
            G915Lighting.Store(hidpp, now, profile, kind.ReloadThroughHostMode, backup == null && kind.ProfileFormat == 5 ? current : null);
            claimed = false;
        }, () =>
        {
            Settings.Remove(Remembered);
            Note = "Restored " + what;
            dirty = false;
            Load();
        }, ShowFailed);
    }

    void Apply(Lighting lighting, Lighting others, int level, int startedAt)
    {
        bool known = !unknownStored, sent = false;
        RunOnDevice(hidpp =>
        {
            if (startedAt != previewSequence) return;
            if (clusters == null) clusters = G915Lighting.Clusters(hidpp);
            if (level != G515Profile.Brightness(hidpp)) G515Profile.SetBrightness(hidpp, level);
            if (!known) return;
            ClaimLights(hidpp);
            G915Lighting.Preview(hidpp, clusters, lighting, others);
            sent = true;
        }, () =>
        {
            if (sent && startedAt == previewSequence)
                Settings.Set(Remembered, lighting.ToText(level) + (others == null ? "" : "#" + others.ToText(level)));
            if (startedAt == previewSequence) ClearStatus();
        });
    }

    void Forget()
    {
        DropKeyEdits();
        if (game != null) game.Set(new int[0]);
        Settings.Remove(Remembered);
        bar = null;
        part = 0;
        unknownStored = true;
        dirty = false;
        edits++;
        int startedAt = ++previewSequence;
        debounce.Stop();
        RefreshControls();
        ClearStatus();
        int level = -1;
        RunOnDevice(hidpp => { G915Lighting.Release(hidpp); level = G515Profile.Brightness(hidpp); },
            () => { if (startedAt == previewSequence && level >= 0) { brightness = level; RefreshControls(); } });
    }

    protected override void HostSoftwareStopped()
    {
        if (!takenOver || takenBy == null) return;
        takenBy = null;
        Load();
    }

    void LoadLive()
    {
        dirty = false;
        debounce.Stop();
        ShowStatus("Reading the keyboard…");
        int editsAtStart = edits, startedAt = previewSequence, idleAtStart = current.Idle, sleepAtStart = current.Sleep;
        int level = 100;
        string kept = Settings.Get(Remembered);
        Lighting lighting = null, barLighting = null;
        int savedLevel = -1;
        if (kept != null)
            try
            {
                var pieces = kept.Split('#');
                lighting = Lighting.FromText(pieces[0], out savedLevel);
                barLighting = BarFrom(pieces);
            }
            catch (Exception) { lighting = null; barLighting = null; }
        bool dropped = false;
        bool screening = Screening;
        Lighting saved = null, savedTimes = null;
        var slotsRead = new List<int>();
        var filesRead = new List<OnboardEntry>();
        int runningRead = 0, runningFileRead = 0, keyEditsAtStart = keyEdits;
        bool hostRead = false, switched = false;
        List<LogitechSoftware> takenByRead = null;
        byte[][] keysRead = null;
        Dictionary<string, byte[]> macrosRead = null;
        bool macrosTaken = false;
        int sectorSizeRead = 0, rateRead = 0;
        var ratesRead = new int[0];
        Dictionary<int, bool?> powerOnRead = null;
        AnalogSettings analogRead = null;
        var analogKeysRead = analogKeyIds;
        int analogTopRead = analogTop;
        RunOnDevice(hidpp =>
        {
            // Asked here, not before: the screen loads when made and again when shown, before the first read is back.
            if (layoutCode < 0 && found.Has(0x4540)) layoutCode = KeyboardCalls.LayoutCode(hidpp);
            bool vertical;
            clusters = G915Lighting.Clusters(hidpp, out vertical);
            verticalWave = vertical ? 1 : 0;
            if (slotPicker != null)
                try
                {
                    bool onboard;
                    slotsRead = G915Lighting.Slots(hidpp, out runningRead, out onboard);
                    profilesFeature = hidpp.FeatureIndex(0x8100);
                    hostRead = !onboard;
                    if (hostRead)
                    {
                        switched = LeaveHostMode(hidpp, out takenByRead);
                        if (switched) slotsRead = G915Lighting.Slots(hidpp, out runningRead, out onboard);
                        hostRead = !onboard;
                    }
                }
                catch (Exception) { slotsRead = new List<int>(); }
            if (filePicker != null)
                try
                {
                    filesRead = KeyboardCalls.ProfileFiles(hidpp, out runningFileRead);
                    filesFeature = hidpp.FeatureIndex(0x8101);
                }
                catch (Exception) { filesRead = new List<OnboardEntry>(); }
            brightnessFeature = hidpp.FeatureIndex(0x8040);
            // The saved lighting only when nothing is remembered, since a remembered lighting replaces it; the G keys always. Optional,
            // so any failure leaves the screen on live lighting as before.
            // A keyboard whose idle times are saved (the G915 X) shows the profile's, even under an effect G-Lite can't read or a
            // remembered lighting, so a save doesn't write the defaults over them.
            if (analog != null)
            {
                analogTopRead = Analog.Top(hidpp);
                try { analogKeysRead = Analog.KeyIds(hidpp); } catch (HidppError) { }
            }
            if (analog != null && found.Has(0x1B20)) scanFeature = hidpp.FeatureIndex(0x8071);
            if (kind.SavesRunningProfile && (lighting == null || !kind.NoIdleTimes || analog != null))
                try
                {
                    var runningProfile = G515Profile.ReadRunning(hidpp, runningFileRead, kind.RunningLength);
                    var profile = runningProfile.Profile;
                    // Optional too: a file it names that can't be read leaves the view without the profile's values.
                    if (analog != null) try { analogRead = Analog.Read(hidpp, runningProfile); } catch (Exception) { }
                    if (lighting == null) saved = G515Profile.Decode(profile);
                    if (saved != null && !effectIds.Contains(saved.Effect)) saved = null;
                    if (!kind.NoIdleTimes) { savedTimes = new Lighting(); G515Profile.ReadIdleTimes(profile, savedTimes); }
                }
                catch (Exception) { }
            if (kind.Profile && (lighting == null || kind.GKeys != null))
                try
                {
                    int sector, buttons;
                    var profile = G915Lighting.ReadProfile(hidpp, out sector, out buttons, kind.ProfileFormat);
                    if (lighting == null) saved = G915Lighting.Decode(profile, G915Lighting.Keys(clusters), kind.Intensity, kind.ProfileFormat);
                    // Format 5 always: a lighting remembered from before G-Lite saved to these holds default times nobody chose.
                    if (kind.ProfileFormat == 5 || lighting == null && saved == null && !kind.NoIdleTimes)
                    {
                        savedTimes = new Lighting();
                        G915Lighting.ReadIdleTimes(profile, savedTimes, kind.ProfileFormat);
                    }
                    if (kind.GKeys != null && (!kind.GKeysExperimental || buttons == kind.ButtonSlots))
                    {
                        keysRead = G915Lighting.ReadLayers(profile, kind.GKeys.Length);
                        macrosRead = Macros.Read(hidpp, keysRead, profile.Length);
                        macrosTaken = kind.SavesMacros && G915Lighting.TakesMacros(hidpp);
                        sectorSizeRead = profile.Length;
                    }
                    if (kind.SavesReportRate)
                    {
                        ratesRead = KeyboardCalls.ReportRates(hidpp);
                        if (ratesRead.Contains(G915Lighting.ReportRate(profile))) rateRead = G915Lighting.ReportRate(profile);
                    }
                }
                catch (Exception) { }
            if (lighting != null && startedAt == previewSequence && !screening)
            {
                if (savedLevel >= 0 && savedLevel <= 100 && savedLevel != G515Profile.Brightness(hidpp))
                    G515Profile.SetBrightness(hidpp, savedLevel);
                ClaimLights(hidpp);
                try { G915Lighting.Preview(hidpp, clusters, lighting, barLighting); }
                catch (RefusedException) { G915Lighting.Release(hidpp); dropped = true; }
            }
            level = G515Profile.Brightness(hidpp);
            // Last, once the keyboard is awake: a timeout here only hides the section.
            powerOnRead = ReadPowerOn(hidpp);
        }, () =>
        {
            if (dropped) { Settings.Remove(Remembered); lighting = null; }
            powerOn = powerOnRead;
            slots = slotsRead;
            running = runningRead;
            profileFiles = filesRead;
            runningFile = runningFileRead;
            analogProfile = analog == null || kind.SavesRunningProfile ? analogRead : analogKept ?? new AnalogSettings { Entry = 0 };
            analogTop = analogTopRead;
            analogKeyIds = analogKeysRead;
            takenOver = hostRead;
            takenBy = hostRead && takenByRead != null && takenByRead.Count > 0 ? takenByRead : null;
            if (switched && !hostRead) Note = BackOnboard;
            // Edits made during the read are kept, unless the keys are another slot's now.
            bool sameSlot = keysRead != null && runningRead == gKeysSector;
            storedKeyActions = keysRead;
            storedMacros = macrosRead ?? new Dictionary<string, byte[]>();
            savesMacros = macrosTaken;
            sectorSize = sectorSizeRead;
            if (savesMacros) macroList.AddFound(storedMacros, Bindings.Reached(keysRead, kind.GKeys.Length));
            if (savesMacros && macrosView.Visible) CountFree();
            if (keyEditsAtStart == keyEdits || keyActions == null || !sameSlot)
            {
                if (buttonRows != null) buttonRows.Recording = -1;
                keyActions = Bindings.Copy(keysRead);
            }
            bool keepRate = RateChanged && keyEditsAtStart != keyEdits && rateRead > 0 && runningRead == gKeysSector;
            reportRates = ratesRead;
            storedReportRate = rateRead;
            if (!keepRate) reportRate = rateRead;
            gKeysSector = runningRead;
            otherGKeys.Clear();
            if (savesMacros && macrosView.Visible) ReadOtherGKeys();
            storedBrightness = level;
            if (editsAtStart == edits)
            {
                dirty = lighting != null && (kind.Profile || kind.SavesRunningProfile);
                if (lighting == null && saved != null) lighting = saved;
                stored = lighting == null ? null : lighting.Clone();
                unknownStored = lighting == null;
                brightness = level;
                if (lighting != null && !Screening) { current = lighting; bar = barLighting; part = barLighting == null ? 0 : 1; }
            }
            // Also when only something else was changed during the read.
            if (savedTimes != null && (editsAtStart == edits
                || kind.ProfileFormat == 5 && current.Idle == idleAtStart && current.Sleep == sleepAtStart))
                foreach (var shown in new[] { current, stored }.Where(each => each != null))
                {
                    shown.Idle = savedTimes.Idle;
                    shown.Sleep = savedTimes.Sleep;
                }
            ApplyLayout();
            ApplyWaveDirections();
            RefreshControls();
            Loaded();
        });
    }

    public override void Load()
    {
        if (live) { LoadLive(); return; }
        bool editing = dirty && !Screening;
        if (!editing) { dirty = false; debounce.Stop(); }
        ShowStatus("Reading the keyboard…");
        int editsAtStart = edits;
        Lighting lighting = null;
        int level = 100;
        bool unknown = false, half = false, readLayout = layoutCode < 0 && found.Has(0x4540);
        bool readWave = verticalWave < 0 && !kind.VerticalWave && found.Has(0x8071);
        Dictionary<int, bool?> powerOnRead = null;
        RunOnDevice(hidpp =>
        {
            if (readLayout) layoutCode = KeyboardCalls.LayoutCode(hidpp);
            if (readWave)
                try { bool vertical; G915Lighting.Clusters(hidpp, out vertical); verticalWave = vertical ? 1 : 0; }
                catch (NotSupportedException) { verticalWave = 0; }
            brightnessFeature = hidpp.FeatureIndex(0x8040);
            G515Profile.Files files;
            try { files = G515Profile.Snapshot(hidpp); }
            catch (HalfWrittenException) { half = true; level = G515Profile.Brightness(hidpp); return; }
            lighting = G515Profile.Decode(files.UserProfile ?? files.FactoryProfile);
            unknown = lighting == null;
            if (lighting == null)
            {
                lighting = new Lighting();
                G515Profile.ReadIdleTimes(files.UserProfile ?? files.FactoryProfile, lighting);
            }
            level = G515Profile.Brightness(hidpp);
            powerOnRead = ReadPowerOn(hidpp);
        }, () =>
        {
            powerOn = powerOnRead;
            ApplyLayout();
            ApplyWaveDirections();
            broken = half;
            fix = half ? Backups.List(BackupId).FirstOrDefault(entry => G515Profile.FilesAreValid(entry.Files)) : null;
            storedBrightness = level;
            stored = half ? null : lighting.Clone();
            unknownStored = half || unknown;
            if (editsAtStart == edits && !editing)
            {
                brightness = level;
                if (!half && !Screening) current = lighting;
            }
            if (Screening) dirty = true;
            RefreshControls();
            Loaded();
            ReadKeyBindings(keyEdits);
        });
    }

    // A KeyFiles keyboard's bindings and the macros they point to, read after the lighting, so a refusal here doesn't stop the
    // screen. Edits made during the read are kept.
    void ReadKeyBindings(int keyEditsAtStart)
    {
        if (!kind.KeyFiles || keyBindings == null) return;
        byte[][] keysRead = null;
        Dictionary<string, byte[]> macrosRead = null;
        int[] controls = null;
        string note = null;
        RunOnDevice(hidpp =>
        {
            controls = GameModeKeys.Controls(hidpp);
            try
            {
                var file = G515KeyFiles.ReadBindings(hidpp);
                if (file == null) note = "Save to the keyboard once first: the key bindings go with its profile";
                else if (controls == null || controls.Length == 0) note = "The keyboard didn't list its keys";
                else
                {
                    keysRead = KeyBindings.Slots(KeyBindings.Records(file.Data), controls.Length);
                    macrosRead = G515KeyFiles.MacrosOf(file, keysRead);
                }
            }
            catch (RefusedException ex) { note = ex.Message; }
        }, () =>
        {
            keyControls = controls;
            keyNames = controls == null ? null : Enumerable.Range(0, controls.Length).Select(slot =>
            {
                int usage = SlotUsage(slot);
                return usage != 0 ? GameModeKeys.Name(usage) : "Key " + slot.ToString("X2");
            }).ToArray();
            keysNote = note;
            storedKeyActions = keysRead;
            storedMacros = macrosRead ?? new Dictionary<string, byte[]>();
            savesMacros = keysRead != null && kind.SavesMacros;
            if (savesMacros && macroList != null) macroList.AddFound(storedMacros);
            if (keyEditsAtStart == keyEdits || keyActions == null || keysRead == null || keyActions.Length != keysRead.Length)
            {
                buttonRows.Recording = -1;
                keyActions = Bindings.Copy(keysRead);
            }
            RefreshControls();
            ShowSets();
        });
    }

    // A KeyFiles keyboard's slot for a key's usage (the control list's index), and back; -1 and 0 for none.
    int KeySlot(int usage)
    {
        if (keyControls == null || usage == 0) return -1;
        return Array.FindIndex(keyControls, id => GameModeKeys.ControlUsage(id) == usage);
    }

    int SlotUsage(int slot) { return keyControls != null && slot < keyControls.Length ? GameModeKeys.ControlUsage(keyControls[slot]) : 0; }

    void SetLayoutKeys(KeyLayout model)
    {
        layoutNames = model.KeyNames();
        layoutIds = model.KeyIds();
    }

    void PresenceChanged()
    {
        if (Screening) { Tick(); ClearStatus(); return; }
        bool now = Presence.Locked || Presence.DisplayOff;
        if (live || now == away) return;
        away = now;
        if (!dirty) return;
        if (away) { if (idleLevel != 2) GiveBack(); }
        else Preview();
    }

    internal void Watch()
    {
        if (live || Screening || !dirty || !claimed || away) { idleLevel = 0; return; }
        Idle();
        if (++watchTicks % 6 != 0 || watching || idleLevel == 2) return;
        watching = true;
        var lighting = current.Clone();
        int level = brightness;
        SendOnDevice(hidpp =>
        {
            try
            {
                if (!claimed || KeyboardCalls.StillClaimed(hidpp) && KeyboardCalls.FullPower(hidpp)) return;
                G515Profile.Claim(hidpp);
                claimed = true;
                if (level != G515Profile.Brightness(hidpp)) G515Profile.SetBrightness(hidpp, level);
                Show(hidpp, lighting, idleLevel);
            }
            catch (HidppError) { }
            catch (TimeoutException) { }
            finally { watching = false; }
        }, error => { watching = false; });
    }

    void Idle()
    {
        int idle = WindowHelpers.IdleSeconds();
        int level = current.Sleep > 0 && idle >= current.Sleep ? 2 : current.Idle > 0 && idle >= current.Idle ? 1 : 0;
        if (level == idleLevel) return;
        idleLevel = level;
        var lighting = current.Clone();
        RunOnDevice(hidpp =>
        {
            if (!claimed) return;
            try { Show(hidpp, lighting, level); }
            catch (HidppError) { }
            catch (TimeoutException) { }
        }, null, message => { });
    }

    static void Show(Hidpp hidpp, Lighting lighting, int level)
    {
        if (level == 2) G515Profile.Preview(hidpp, new Lighting { Effect = 0 });
        else G515Profile.Preview(hidpp, lighting, level == 1 ? lighting.Dim : 100);
    }

    public void Release()
    {
        debounce.Stop();
        if (!dirty) return;
        dirty = false;
        GiveBack();
    }

    void GiveBack()
    {
        debounce.Stop();
        idleLevel = 0;
        int level = storedBrightness;
        var back = unknownStored || stored == null ? null : stored.Clone();
        bool repaint = leftScreen && back != null;
        leftScreen = false;
        previewSequence++;
        RunOnDevice(hidpp =>
        {
            if (level >= 0) G515Profile.SetBrightness(hidpp, level);
            if (!claimed && !repaint) return;
            if (!claimed) G515Profile.Claim(hidpp);
            // Given back, the keyboard plays a saved Pulsar Point itself.
            try { if (back != null && back.Effect != G515Profile.PulsarPoint) G515Profile.Preview(hidpp, back); }
            catch (HidppError ex) { if (ex.Code != 5) throw; }
            G515Profile.Release(hidpp);
            claimed = false;
        });
    }
}
