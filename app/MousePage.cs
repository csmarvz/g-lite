using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class MousePicture : MovingPicture
{
    const float TextGap = 70, TextWidth = 220;
    readonly Stopwatch clock = Stopwatch.StartNew();
    MouseLight light;
    int dpi;
    string stage = "", rate = "";
    // The mouse's own shape (MouseShape.For), drawn with its light.
    public MouseShape Shape = new PlainShape();

    // The glow last painted: the picture is drawn again by itself only when it changed.
    Color painted;

    protected override bool Moves { get { return Glow(clock.Elapsed.TotalSeconds) != painted; } }

    public MousePicture()
    {
        Cursor = Cursors.Default;
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Mouse";
    }

    public void Display(MouseLight newLight, int newDpi, string newStage, string newRate)
    {
        light = newLight;
        dpi = newDpi;
        stage = newStage;
        rate = newRate;
        Invalidate();
    }

    Color Glow(double seconds)
    {
        if (light == null) return KeyboardView.Hsv(seconds / 8, 1, 1);
        var color = Color.FromArgb(light.Color >> 16 & 0xFF, light.Color >> 8 & 0xFF, light.Color & 0xFF);
        double brightness = light.Bright / 100.0, period = Math.Max(1, light.Period / 1000.0);
        switch (light.Effect)
        {
            case 0x01: return KeyboardView.Scale(color, brightness);
            case 0x0A: return KeyboardView.Scale(color, brightness * (0.5 - 0.5 * Math.Cos(2 * Math.PI * seconds / period)));
            case 0x03: return KeyboardView.Scale(KeyboardView.Hsv(seconds / period, 1, 1), brightness);
            // The factory effects: Immerse as seen on a G705, breathing while the colour changes; Pulsar Point and Neutron Null in
            // the colours OMM's library gives them, cyan and pink, pulsing.
            case 0x18:
                return KeyboardView.Scale(KeyboardView.Hsv(seconds / 12, 0.7, 1), 0.6 - 0.4 * Math.Cos(2 * Math.PI * seconds / 4));
            case 0x0F: return KeyboardView.Scale(Color.FromArgb(0, 230, 255), 0.6 - 0.4 * Math.Cos(2 * Math.PI * seconds / 2));
            case 0x10: return KeyboardView.Scale(Color.FromArgb(255, 60, 200), 0.6 - 0.4 * Math.Cos(2 * Math.PI * seconds / 5));
            // One colour stands for them all: the first LED's.
            case MouseProtocol.EachLed:
                int first = light.Leds != null && light.Leds.Length > 0 ? light.Leds[0] : light.Color;
                return KeyboardView.Scale(Color.FromArgb(first >> 16 & 0xFF, first >> 8 & 0xFF, first & 0xFF), brightness);
            default: return Color.Black;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        // The mouse and its text centred together, the text counted at a fixed width so the picture doesn't move as the DPI does.
        float height = Height - 16 * DpiScale, width = height * Shape.Aspect, y = 8 * DpiScale;
        float x = Math.Max(8 * DpiScale, (Width - width - TextGap * DpiScale - TextWidth * DpiScale) / 2);
        var body = new RectangleF(x, y, width, height);
        Shape.Draw(graphics, body);

        var color = painted = Glow(clock.Elapsed.TotalSeconds);
        int max = Math.Max(color.R, Math.Max(color.G, color.B));
        float radius = width * Shape.LightRadius, centerX = x + width * Shape.LightAt.X, centerY = y + height * Shape.LightAt.Y;
        var fill = Shape.Unlit;
        if (max > 0)
        {
            var full = Color.FromArgb(color.R * 255 / max, color.G * 255 / max, color.B * 255 / max);
            fill = Ui.Mix(Theme.PictureBackground, full, max / 255.0);
            using (var glowPath = new GraphicsPath())
            {
                float reach = radius * Shape.GlowReach;
                glowPath.AddEllipse(centerX - reach, centerY - reach, 2 * reach, 2 * reach);
                using (var glowBrush = new PathGradientBrush(glowPath)
                {
                    CenterColor = Color.FromArgb((int)(110 * max / 255.0), full),
                    SurroundColors = new[] { Color.FromArgb(0, full) }
                })
                {
                    using (var clip = Shape.Outline(body)) graphics.SetClip(clip);
                    graphics.FillPath(glowBrush, glowPath);
                    graphics.ResetClip();
                }
            }
        }
        Shape.DrawLight(graphics, body, new RectangleF(centerX - radius, centerY - radius, 2 * radius, 2 * radius), fill);

        float textX = x + width + TextGap * DpiScale, top = Height / 2f - 46 * DpiScale;
        var bigFont = Ui.Get(27f, Ui.Semibold);
        var text = dpi > 0 ? dpi.ToString() : "–";
        Ui.Draw(graphics, text, bigFont, new RectangleF(textX, top, Width - textX, 48 * DpiScale),
            Theme.Text, TextFormatFlags.Left | TextFormatFlags.Bottom);
        float dpiWidth = TextRenderer.MeasureText(graphics, text, bigFont, Size.Empty, TextFormatFlags.NoPadding).Width;
        Ui.Draw(graphics, "DPI", Ui.Get(11f, Ui.Semibold),
            new RectangleF(textX + dpiWidth + 8 * DpiScale, top, 80 * DpiScale, 44 * DpiScale),
            Theme.Dim, TextFormatFlags.Left | TextFormatFlags.Bottom);
        var small = Ui.Get(9.75f, Ui.Regular);
        Ui.Draw(graphics, stage, small, new RectangleF(textX, top + 58 * DpiScale, Width - textX, 20 * DpiScale),
            Theme.Dim, TextFormatFlags.Left);
        Ui.Draw(graphics, rate, small, new RectangleF(textX, top + 80 * DpiScale, Width - textX, 20 * DpiScale),
            Theme.Dim, TextFormatFlags.Left);
    }
}

class MousePage : DevicePage
{
    MouseSettings current = new MouseSettings(), stored, sent;
    MouseProtocol.State state;
    bool loading, dirty, lightSet;
    // The DPI slider moved in a drag not yet let go (dpi.Released).
    bool dpiDragged;
    // The DPI shift slider (the G300's, G600's and G602's) moved in a drag not yet let go.
    bool shiftDragged;
    int sequence;
    // The profile the mouse runs, as the work queue last saw it: a change made for another one isn't sent.
    int runningSector = -1;
    // Counts the changes of buttons, which aren't sent live: in sequence they'd stop a send that waits.
    int buttonEdits;
    // From a save until the mouse is read after it: what changed since these, taken as it began, isn't saved. A profile switch or a
    // restore meanwhile drops the changes, so it ends it.
    bool saving;
    int savedSequence, savedButtonEdits;
    MouseSettings savedSettings;
    readonly Timer debounce = new Timer { Interval = 120 }, watch = new Timer { Interval = 5000 },
        ledRelease = new Timer { Interval = 1000 }, follow = new Timer { Interval = 1000 };
    readonly Toggle snapping, invert, startupToggle, demoToggle, shutdownToggle, rampDownToggle;
    // The power-on settings the mouse has, as read (StartupEffect), a setting null when the mouse wouldn't say; null before. Kept on
    // the mouse, apart from Save to mouse.
    Dictionary<int, bool?> powerOn;
    readonly SegmentedPicker viewPick, dpiLights, liftOffs;
    // Settings' sections and the rows a mouse may not have, in design units; the Bindings view's buttons, one row each.
    readonly RowLayout layout;
    readonly RoundedBox sensitivity, clicks, lighting, power, buttonsBox;
    readonly int stageRow, stageSliderRow, dpiRow, shiftDpiRow, rateRow, snappingRow, liftOffRow, bunnyHopRow, invertRow, noteRow, effectRowY, ledRow, colorRow, brightRow, speedRow, dpiLightsRow, startupRow, demoRow, shutdownRow, rampDownRow;
    readonly RowText stageText, shiftDpiText, rateText, effectText, colorText, brightText, speedText, sleepText, powerOffText;
    // The SUPERSTRIKE's left and right click (State.AnalogButtons): which the rows set, 0 both, 1 left, 2 right, and a row per setting.
    int clickTarget;
    readonly SegmentedPicker clickButtons, actuations, rapidTriggers, haptics;
    readonly Label buttonsHeading;
    // While a stage is edited: a click elsewhere ends it.
    ReleasedOutside editClicks;
    const int StageSliderHeight = 28, DpiLabelWidth = 44;
    const int PictureHeight = 168, PickerWidth = 336, NotePadding = 14;
    const string UnsupportedLight = "G-Lite can't set this mouse's lighting yet.";
    readonly ButtonRows buttonRows;
    // The model's macros (settings.txt), shown and edited in the Onboard macros view.
    readonly MacroList macroList;
    readonly MacrosView macrosView;
    readonly FlatButton macrosButton;
    readonly Timer pressedTimer = new Timer { Interval = 1500 };
    bool showingButtons, spying;
    ButtonSpy spy;

    internal override bool Busy { get { return debounce.Enabled || base.Busy; } }

    // G HUB or LGS running the mouse in host mode (LeaveHostMode), else null.
    List<LogitechSoftware> hostSoftware;
    // The profile whose edits a save found the mouse taken for (TakenSinceRead), else -1.
    int editsSector = -1;

    readonly Label speedValue, brightValue, dpiValue, shiftDpiValue, lowestDpi, highestDpi;
    readonly SegmentedPicker stages, rates, profilePicker, ledPicker;
    // Each LED: the LED the colour row edits, by its place in the state's Leds.
    int pickedLed;
    readonly Dropdown effects, sleeps, powerOffs, bunnyHops;
    // Units of 10 ms, 0 off: G HUB's and OMM's 100 to 1000 ms, and the profile's own when it's another.
    int[] bunnyHopChoices = new int[0];
    // What the sleep and turn-off lists offer now, in seconds: the times below and any other the profile holds.
    int[] sleepChoices = new int[0], powerOffChoices = new int[0];
    static readonly int[] SleepTimes = { MouseProtocol.DefaultTimeout, 30, 60, 120, 300, 600, 900, 1800 },
        PowerOffTimes = { MouseProtocol.DefaultTimeout, 300, 600, 1800, 3600, 7200, 14400 };
    readonly ColorRow colors;
    readonly Slider speed, bright, dpi, stageSlider, shiftDpi;
    readonly MousePicture picture;
    readonly FlatButton saveButton, backupsButton;
    Backups.Entry fix;
    readonly IMouse mouse;

    public MousePage(FoundDevice found, Hidpp fake, IMouse mouse)
        : base(found, fake, found.ShortName, "mouse", "profile." + found.SettingsKey + ".")
    {
        this.mouse = mouse;
        debounce.Tick += (s, e) => { debounce.Stop(); Send(); };
        ledRelease.Tick += (s, e) => { ledRelease.Stop(); ReleaseLogo(); };
        backupsButton = BackupsButton("mouse's profile");
        backupsButton.Click += (s, e) => ShowBackups();
        macrosButton = MacrosButton("mouse");
        macrosButton.Visible = false;

        // The picture stays above the rows, which scroll under it.
        picture = Ui.Add(this, new MousePicture(), 20, BodyTop, Rows.Width, PictureHeight);
        picture.Shape = MouseShape.For(found.Name);
        var sheet = UseBody(BodyTop + PictureHeight + PictureGap).Sheet;
        layout = new RowLayout(sheet);

        // Sensitivity first: DPI is what's changed most, and some mice have no lighting. Rows a mouse doesn't have go once it's read.
        Label heading;
        sensitivity = layout.Section("Sensitivity", out heading);
        stageRow = layout.Row(sensitivity);
        stageText = Rows.Row(sensitivity, stageRow, "DPI", "");
        stages = Rows.Picker(sensitivity, stageRow, "DPI stage", new string[0], PickerWidth);
        // A stage keeps its edit when another is picked (MouseSettings.StageDpis), until it's saved or reverted.
        stages.Picked += index =>
        {
            current.Stage = index;
            current.Dpi = current.StageDpi(index, state.Stages[index]);
            Changed(true);
        };
        // The picked stage pressed again: its DPI in a box, and the slider in a row below it.
        stages.PickedAgain += index => EditStage();
        stages.Typed += text =>
        {
            int typed;
            if (state != null && int.TryParse(text, out typed)) SetDpi(NearestDpi(typed), true);
            stages.ShowEdit(current.Dpi.ToString());
        };
        stages.Stepped += step =>
        {
            if (state == null) return;
            var past = state.Dpis.Where(value => step > 0 ? value > current.Dpi : value < current.Dpi).ToArray();
            if (past.Length > 0) SetDpi(step > 0 ? past.First() : past.Last(), false);
        };
        stages.EditEnded += () =>
        {
            StopEditClicks();
            if (!loading) RefreshControls();
        };
        stages.MenuAsked += ShowStageMenu;
        stageSliderRow = layout.Row(sensitivity, StageSliderHeight);
        int sliderLeft = Rows.Width - PickerWidth;
        lowestDpi = DpiLabel(sliderLeft, ContentAlignment.MiddleLeft);
        highestDpi = DpiLabel(Rows.Width - DpiLabelWidth, ContentAlignment.MiddleRight);
        stageSlider = Ui.Add(sensitivity, new Slider { AccessibleName = "DPI" }, sliderLeft + DpiLabelWidth, stageSliderRow,
            PickerWidth - 2 * DpiLabelWidth, Rows.SliderHeight);
        WatchDpi(stageSlider);
        // A mouse without stages G-Lite can edit has its DPI in a row of its own.
        dpiRow = layout.Row(sensitivity);
        Rows.Row(sensitivity, dpiRow, "DPI", "");
        dpi = Rows.Slider(sensitivity, dpiRow, "DPI", out dpiValue);
        WatchDpi(dpi);
        // DPI shift: a stage on HID++ mice, marked in the stages (ShowStageMenu); a DPI on the G300 and G600 (State.ShiftDpi), its
        // lowest position Off, and on the G602, which has no Off. Not live: the mouse runs it from its profile.
        shiftDpiRow = layout.Row(sensitivity);
        shiftDpiText = Rows.Row(sensitivity, shiftDpiRow, "DPI Shift", "");
        shiftDpi = Rows.Slider(sensitivity, shiftDpiRow, "DPI Shift", out shiftDpiValue);
        shiftDpi.Step = 1;
        shiftDpi.ZeroWhenOff = false;
        shiftDpi.Changed += (s, e) =>
        {
            if (loading || state == null || state.ShiftDpi < 0) return;
            int picked = shiftDpi.Value - (state.ShiftAlwaysOn ? 0 : 1);
            current.ShiftDpi = picked < 0 ? 0 : state.ShiftDpis[Math.Min(picked, state.ShiftDpis.Length - 1)];
            if (!shiftDpi.Dragging) { Changed(true); return; }
            // A read landing mid-drag (the G300's 5 s watch) is dropped, as for the DPI slider.
            if (!shiftDragged) sequence++;
            shiftDragged = true;
            shiftDpiValue.Text = ShiftDpiText(current.ShiftDpi);
        };
        // A click on the thumb is a drag that moved nothing: only a drag that changed the value counts.
        shiftDpi.Released += (s, e) =>
        {
            if (!shiftDragged) return;
            shiftDragged = false;
            Changed(true);
        };
        rateRow = layout.Row(sensitivity);
        rateText = Rows.Row(sensitivity, rateRow, "Report rate (Hz)", "");
        rates = Rows.Picker(sensitivity, rateRow, "Report rate", new string[0], PickerWidth);
        rates.Picked += index =>
        {
            // A G9x takes it live and keeps it at the save, as its DPI.
            if (!state.Onboard && !(state.Flash && state.Savable)) { current.Rate = state.Rates[index]; Edited(); SendRate(state.Rates[index]); return; }
            current.Rate = state.Rates[index];
            Changed(true);
        };
        snappingRow = layout.Row(sensitivity);
        Rows.Row(sensitivity, snappingRow, "Angle snapping", "Straightens the pointer's path");
        snapping = Rows.Toggle(sensitivity, snappingRow, "Angle snapping");
        snapping.Changed += () => { current.AngleSnapping = snapping.Checked; Changed(true); };
        liftOffRow = layout.Row(sensitivity);
        Rows.Row(sensitivity, liftOffRow, "Lift-off distance", "Must be saved to take effect");
        liftOffs = Rows.Picker(sensitivity, liftOffRow, "Lift-off distance", new[] { "–" }, PickerWidth);
        liftOffs.Picked += index =>
        {
            // An arrow key's pick comes late (SegmentedPicker): a refresh meanwhile can leave none picked.
            if (index < 0 || index >= state.LiftOffs.Length) return;
            current.LiftOff = state.LiftOffs[index];
            Changed(true);
        };
        bunnyHopRow = layout.Row(sensitivity);
        Rows.Row(sensitivity, bunnyHopRow, "Bunny hopping", "Must be saved to take effect");
        bunnyHops = Rows.Dropdown(sensitivity, bunnyHopRow, "Bunny hopping");
        bunnyHops.Picked += index => { current.BunnyHop = bunnyHopChoices[index]; Changed(true); };
        invertRow = layout.Row(sensitivity);
        Rows.Row(sensitivity, invertRow, "Invert scrolling", "");
        invert = Rows.Toggle(sensitivity, invertRow, "Invert scrolling");
        invert.Changed += () => SetInvert(invert.Checked);

        clicks = layout.Section("Clicks", out heading);
        int clickRow = layout.Row(clicks);
        Rows.Row(clicks, clickRow, "Button", "");
        clickButtons = Rows.Picker(clicks, clickRow, "Button", new[] { "Both", "Left", "Right" }, PickerWidth);
        clickButtons.Picked += index => { clickTarget = Math.Max(0, index); RefreshControls(); };
        int actuationRow = layout.Row(clicks);
        Rows.Row(clicks, actuationRow, "Actuation point", "1 is the shortest press");
        actuations = Rows.Picker(clicks, actuationRow, "Actuation point", new[] { "–" }, PickerWidth);
        actuations.Picked += index => SetClick(0, index + 1);
        int rapidRow = layout.Row(clicks);
        Rows.Row(clicks, rapidRow, "Rapid trigger", "1 is the most sensitive");
        rapidTriggers = Rows.Picker(clicks, rapidRow, "Rapid trigger", new[] { "–" }, PickerWidth);
        rapidTriggers.Picked += index => SetClick(1, index);
        int hapticsRow = layout.Row(clicks);
        Rows.Row(clicks, hapticsRow, "Click haptics", "");
        haptics = Rows.Picker(clicks, hapticsRow, "Click haptics", new[] { "–" }, PickerWidth);
        haptics.Picked += index => SetClick(2, index);

        lighting = layout.Section("Lighting", out heading);
        noteRow = layout.Row(lighting, Rows.NoteHeight(UnsupportedLight) + 2 * NotePadding);
        Rows.Note(lighting, noteRow + NotePadding, UnsupportedLight);
        int effectRow = layout.Row(lighting);
        effectText = Rows.Row(lighting, effectRow, "Effect", "");
        effects = Rows.Dropdown(lighting, effectRow, "Effect");
        effects.Items.AddRange(mouse.Effects.Select(effect => effect.Name));
        effects.Badge = index => index >= Effects.Length ? null : Effects[index].Id == MouseProtocol.EachLed ? (state != null && state.SavesEachLed ? "Experimental" : "Live")
            : MouseProtocol.IsFactoryEffect(Effects[index].Id) ? "Factory" : null;
        effects.Picked += index =>
        {
            var effect = Effects[index];
            var edited = Light();
            edited.Effect = effect.Id;
            if (effect.Id == MouseProtocol.EachLed && state != null && (edited.Leds == null || edited.Leds.Length != state.Leds.Length))
                edited.Leds = Enumerable.Repeat(edited.Color, state.Leds.Length).ToArray();
            if (effect.Speed && (edited.Period < effect.MinPeriod || edited.Period > effect.MaxPeriod))
                edited.Period = effect.DefaultPeriod;
            Changed(true);
        };
        ledRow = layout.Row(lighting);
        Rows.Row(lighting, ledRow, "LED", "");
        ledPicker = Rows.Picker(lighting, ledRow, "LED", new[] { "–" });
        ledPicker.Picked += index => { pickedLed = Math.Max(0, index); RefreshControls(); };
        colorRow = layout.Row(lighting);
        colorText = Rows.Row(lighting, colorRow, "Color", "");
        colors = new ColorRow(lighting, Rows.Width - Rows.Inset - ColorRow.Widest, colorRow + (Ui.RowHeight - ColorRow.Size) / 2, true);
        colors.Picked += color =>
        {
            var edited = Light();
            if (EachLed(edited)) edited.Leds[pickedLed] = color; else edited.Color = color;
            Changed(true);
        };
        brightRow = layout.Row(lighting);
        brightText = Rows.Row(lighting, brightRow, "Brightness", "");
        bright = Rows.Slider(lighting, brightRow, "Brightness", out brightValue);
        bright.Changed += (s, e) => { Light().Bright = Math.Max(1, bright.Value); Changed(false); };
        speedRow = layout.Row(lighting);
        speedText = Rows.Row(lighting, speedRow, "Speed", "");
        speed = Rows.Slider(lighting, speedRow, "Speed", out speedValue);
        speed.Changed += (s, e) =>
        {
            var edited = Light();
            var effect = Effects.FirstOrDefault(info => info.Id == edited.Effect);
            if (effect == null || !effect.Speed) return;
            edited.Period = SpeedScale.Period(speed.Value, effect.MinPeriod, effect.MaxPeriod);
            Changed(false);
        };
        dpiLightsRow = layout.Row(lighting);
        Rows.Row(lighting, dpiLightsRow, "DPI lights", "");
        dpiLights = Rows.Picker(lighting, dpiLightsRow, "DPI lights", new[] { "–" }, PickerWidth);
        dpiLights.Picked += index => SetDpiLights(state.DpiLightModes[index]);
        startupRow = layout.Row(lighting);
        Rows.Row(lighting, startupRow, "Startup effect", "");
        startupToggle = Rows.Toggle(lighting, startupRow, "Startup effect");
        startupToggle.Changed += () => SetPowerOn(StartupEffect.Effect, startupToggle.Checked);
        demoRow = layout.Row(lighting);
        Rows.Row(lighting, demoRow, "Demo at startup", "Plays from power-on until an effect is set; kept on the mouse");
        demoToggle = Rows.Toggle(lighting, demoRow, "Demo at startup");
        demoToggle.Changed += () => SetPowerOn(StartupEffect.Demo, demoToggle.Checked);
        shutdownRow = layout.Row(lighting);
        Rows.Row(lighting, shutdownRow, "Shutdown effect", "");
        shutdownToggle = Rows.Toggle(lighting, shutdownRow, "Shutdown effect");
        shutdownToggle.Changed += () => SetPowerOn(StartupEffect.Shutdown, shutdownToggle.Checked);
        rampDownRow = layout.Row(lighting);
        Rows.Row(lighting, rampDownRow, "Ramp down to off", "");
        rampDownToggle = Rows.Toggle(lighting, rampDownRow, "Ramp down to off");
        rampDownToggle.Changed += () => SetPowerOn(StartupEffect.RampDown, rampDownToggle.Checked);
        effectRowY = effectRow;

        // Last: it shows only once the mouse is read, and moves no row above.
        power = layout.Section("Power", out heading);
        int sleepRow = layout.Row(power);
        sleepText = Rows.Row(power, sleepRow, "Sleep after", "Must be saved to take effect");
        sleeps = Rows.Dropdown(power, sleepRow, "Sleep after");
        sleeps.Picked += index => { current.Sleep = sleepChoices[index]; Changed(true); };
        int powerOffRow = layout.Row(power);
        powerOffText = Rows.Row(power, powerOffRow, "Turn off after", "Must be saved to take effect");
        powerOffs = Rows.Dropdown(power, powerOffRow, "Turn off after");
        powerOffs.Picked += index => { current.PowerOff = powerOffChoices[index]; Changed(true); };
        watch.Tick += (s, e) => Watch();
        follow.Tick += (s, e) => Follow();
        if (!Manual) watch.Start();

        viewPick = Ui.Add(this, new SegmentedPicker { Items = new[] { "Settings", "Bindings" }, AccessibleName = "View", Visible = false },
            440, 72, 196, 32);
        viewPick.Picked += index => ShowView(index == 1);
        int buttonsTop = 0;
        buttonsBox = Rows.Section(sheet, "Buttons", ref buttonsTop, new RoundedBox(), 0, out buttonsHeading);
        // The hint (how to cancel a keystroke's recording) on the title's line, at its right.
        buttonRows = new ButtonRows(buttonsBox, mouse.Actions, Value(sheet, 220, 0, Rows.Width - 200), true);
        buttonRows.AddShift(buttonsHeading, true);
        buttonRows.ShiftChanged += RefreshControls;
        macroList = new MacroList(found.SettingsKey, found.UnitId);
        macrosView = Ui.Add(this, new MacrosView(macroList), 0, 72, 656, Ui.PageSize.Height - 72);
        macrosView.Anchor = Ui.Tall;
        macrosView.Closed += () => { SubtitleNote(null, ""); macrosButton.On = false; macrosButton.Invalidate(); macrosButton.Focus(); };
        macrosView.Edited += MacroEdited;
        macrosView.BindRows = BindRows;
        macrosView.BindShift = () => state != null && state.ShiftButtons != null;
        macrosView.SaveText = () => saveButton.Text;
        // Not while a save runs (the screen's Save off with changes left): a second one would place the new macros again.
        macrosView.CanSave = () => state != null && state.Savable && !unbinding && !saving && !(dirty && !saveButton.Enabled);
        // Save in Bind's list: the button takes the macro, then the profile is saved, with the screen's other changes.
        macrosView.BindSaved += (slot, number, body) =>
        {
            if (state == null || current.Buttons == null || slot >= current.AllButtons.Length || !macrosView.CanSave()) return;
            Assign(slot, MacroBinding(body, slot, number));
            Save();
        };
        macrosView.UnbindAsked += macro =>
        {
            if (state == null || current.Buttons == null || !macrosView.CanSave()) return;
            int count = ButtonCount;
            var entries = macroList.Entries();
            var all = current.AllButtons;
            var slots = Enumerable.Range(0, all.Length).Where(slot => Uses(all[slot], macro, entries)).ToList();
            // The other profiles using it are written in place, without running them (the buttons as read, then as unbound); not on the
            // G9x family, whose other pages aren't written (G9xMouse.SaveProfileButtons).
            var others = otherProfiles.Where(pair => !state.PageMacros).Select(pair => new { Sector = pair.Key, Buttons = pair.Value.Buttons, Slots = OtherSlots(pair.Value, macro, entries) })
                .Where(other => other.Slots.Count > 0).ToList();
            // No button uses it any more (the buttons changed since the view showed Unbind): the view shows Delete again.
            if (slots.Count == 0 && others.Count == 0)
            {
                if (otherProfiles.Values.Any(profile => OtherSlots(profile, macro, entries).Count > 0))
                    ShowStatus("Bound in another profile: pick it to unbind it there", true);
                macrosView.RefreshBind();
                return;
            }
            var deviceState = state;
            byte[][] factory = null;
            bool taken = false;
            LogUserAction("Unbind a macro");
            // No other save (Unbind again, Bind's Save) while the factory bindings are read.
            unbinding = true;
            macrosView.RefreshBind();
            ShowStatus(others.Count > 0 ? "Unbinding from the other profiles…" : "Reading the buttons' factory bindings…");
            Action finished = () => { unbinding = false; macrosView.RefreshBind(); };
            // Without a save after (whose read does it), the other profiles are read again.
            Action readOthers = () => { if (others.Count == 0) return; otherProfiles.Clear(); ReadOtherProfiles(); };
            RunOnDevice(hidpp =>
            {
                factory = mouse.FactoryButtons(hidpp, deviceState, count, deviceState.Sector);
                if (others.Count == 0) return;
                taken = TakenSinceRead(hidpp, deviceState);
                if (taken) return;
                foreach (var other in others)
                {
                    var unbound = Bindings.Copy(other.Buttons);
                    var otherFactory = mouse.FactoryButtons(hidpp, deviceState, count, other.Sector);
                    foreach (int slot in other.Slots) unbound[slot] = Unbound(otherFactory, slot, count);
                    mouse.SaveProfileButtons(hidpp, deviceState, other.Sector, other.Buttons, unbound, data => Backups.Save(BackupId, data, DeviceLabel));
                }
            }, () =>
            {
                finished();
                if (taken) { Note = NotWritten; Load(); return; }
                if (slots.Count == 0)
                {
                    readOthers();
                    ShowStatus("Unbound from " + string.Join(", ", others.Select(other => deviceState.ProfileName(other.Sector))));
                    return;
                }
                if (state != deviceState || !macrosView.CanSave()) { readOthers(); ShowStatus("The mouse changed meanwhile: not unbound here", true); return; }
                // A slot changed meanwhile keeps its new binding.
                foreach (int slot in slots.Where(slot => Uses(current.AllButtons[slot], macro)))
                    current.SetButton(slot, Unbound(factory, slot, count));
                ButtonsEdited();
                Save();
                // It only asked (uploadAsked).
                if (!saving) readOthers();
            }, message => { finished(); readOthers(); ShowStatus(message, true); });
        };
        macrosView.Unsaved = macro =>
        {
            if (state == null || state.Buttons == null) return false;
            byte[][] shown = current.AllButtons, saved = state.AllButtons;
            return Enumerable.Range(0, Math.Min(shown.Length, saved.Length))
                .Any(slot => Uses(shown[slot], macro) && !shown[slot].SequenceEqual(saved[slot]));
        };
        macrosView.SaveAsked += () => { if (macrosView.CanSave()) Save(); };
        macrosView.BindProfiles = () => profilePicker.Visible ? profilePicker.Items : new string[0];
        macrosView.BindProfile = () => profilePicker.Index;
        macrosView.BindProfilePicked += index =>
        {
            if (!loading && state != null && index >= 0 && index < state.Profiles.Length) SwitchProfile(state.Profiles[index]);
        };
        StatusShown += (text, warn) => { statusText = text; statusWarn = warn; macrosView.ShowStatus(text, warn); };
        macrosView.RecordingEnded += () => { RefreshControls(); ShowSets(); };
        macrosView.BoundTo = BoundTo;
        macrosButton.Click += (s, e) => { if (macrosView.Visible) macrosView.Close(); else OpenMacros(); };
        buttonRows.MacroAsked += PickMacro;
        buttonRows.MacroItems = MacroItems;
        buttonRows.Assigned += (slot, binding) => { if (!loading && state != null && current.Buttons != null) Assign(RowSlot(slot), binding); };
        pressedTimer.Tick += (s, e) => { pressedTimer.Stop(); buttonRows.Pressed = -1; SyncButtons(); };

        saveButton = Ui.Add(this, new FlatButton { Style = ButtonStyle.Primary, Text = "Save to mouse" }, 496, 685, 140, 32);
        saveButton.Click += (s, e) => Save();
        InFooter(saveButton);
        // The onboard profiles, like a keyboard's M1 to M3: the one picked runs on the mouse and is the one saved to.
        profilePicker = Ui.Add(this, new SegmentedPicker { AccessibleName = "Onboard profile", Visible = false }, 264, 685, 144, 32);
        profilePicker.Picked += index =>
        {
            if (!loading && state != null && index >= 0 && index < state.Profiles.Length) SwitchProfile(state.Profiles[index]);
        };
        FooterPicker = profilePicker;
        InFooter(profilePicker);

        RefreshControls();
    }

    EffectInfo[] Effects { get { return state != null ? state.Effects : mouse.Effects; } }

    // The light gives each LED its own colour, and pickedLed is one of them.
    bool EachLed(MouseLight light)
    {
        return light != null && light.Effect == MouseProtocol.EachLed && light.Leds != null && pickedLed < light.Leds.Length;
    }

    // Three LEDs read left to right (g203-led's G203 LIGHTSYNC, whose report lists four); other counts by number.
    static string[] LedNames(int count)
    {
        return count == 3 ? new[] { "Left", "Middle", "Right" } : Enumerable.Range(1, count).Select(number => number.ToString()).ToArray();
    }

    MouseLight Light()
    {
        if (current.Light == null) current.Light = new MouseLight();
        current.LightPicked = true;
        return current.Light;
    }

    public override void Restyle() { RefreshControls(); }

    protected override bool Unsaved { get { return dirty; } }

    protected override bool Damaged { get { return state != null && !state.ProfileOk; } }

    protected override string Current() { return current.ToText(MacroBody, state != null ? state.Buttons : null); }

    // Stands for a macro compared by its steps, in both texts.
    static readonly byte[] MacroMark = { 0x00, 0x00, 0x00, 0x00 };

    // A preset saved before stages or the DPI shift were kept, or with an empty buttons field, matches without them.
    protected override bool Matches(string text)
    {
        var shown = current.Clone();
        var preset = MouseSettings.FromText(text);
        if (preset.StageDpis == null) { shown.StageDpis = null; shown.Stage = -1; }
        // The G602's stage is the one its DPI buttons went to, or its third when just turned on: no change of a preset's.
        if (found.IsG602 && state != null && preset.Stage >= 0 && preset.Stage < state.Stages.Length)
        {
            shown.Stage = preset.Stage;
            shown.Dpi = current.StageDpi(preset.Stage, state.Stages[preset.Stage]);
        }
        // A G604's preset from when its light was offered holds one.
        if (state != null && !state.HasLight) shown.Light = preset.Light;
        // Each LED read back from the mouse has another single colour and period, which it doesn't use.
        if (preset.Light != null && preset.Light.Effect == MouseProtocol.EachLed && preset.Light.Same(shown.Light)) shown.Light = preset.Light;
        if (preset.ShiftStage < 0) shown.ShiftStage = -1;
        if (preset.ShiftDpi < 0) shown.ShiftDpi = -1;
        // A rate this mouse doesn't offer wasn't applied (ApplyPreset).
        if (state != null && !state.Rates.Contains(preset.Rate)) shown.Rate = preset.Rate;
        // A preset's macro matches a button with the same steps, wherever the mouse holds them.
        if (preset.MacroSteps != null && preset.Buttons != null)
            foreach (var macro in preset.MacroSteps)
            {
                if (shown.Buttons == null || macro.Key >= shown.Buttons.Length || macro.Key >= preset.Buttons.Length
                    || !SameMacro(shown.Buttons[macro.Key], macro.Value)) return false;
                shown.Buttons[macro.Key] = preset.Buttons[macro.Key];
            }
        if (preset.ShiftButtons == null) shown.ShiftButtons = null;
        else if (preset.ShiftMacroSteps != null)
        {
            if (current.Buttons == null || current.ShiftButtons == null) return false;
            // A slot never set does what the button does, its macro too.
            var layer = ShownLayer;
            foreach (var macro in preset.ShiftMacroSteps)
            {
                if (macro.Key >= layer.Length || macro.Key >= preset.ShiftButtons.Length) return false;
                if (!SameMacro(layer[macro.Key], macro.Value)) return false;
                shown.ShiftButtons[macro.Key] = MacroMark;
                preset.ShiftButtons[macro.Key] = MacroMark;
            }
        }
        // The macros' steps (fields 12 and 14) were compared above, and their pointers in the layer are where each save put them.
        var parts = text.Split(',').Select((part, field) => field == 12 || field == 14 ? "" : part).ToList();
        if (preset.ShiftButtons != null) parts[13] = string.Concat(preset.ShiftButtons.Select(Macros.Key));
        return shown.ToText().TrimEnd(',') == string.Join(",", parts).TrimEnd(',');
    }

    protected override void ApplyPreset(string text)
    {
        var settings = MouseSettings.FromText(text);
        // A mouse G-Lite doesn't save to keeps its bindings: the preset's could never get there.
        if (state != null && !state.Writable)
        {
            settings.Buttons = settings.ShiftButtons = null;
            settings.MacroSteps = settings.ShiftMacroSteps = null;
        }
        var saved = stored != null && stored.Buttons != null ? stored.Buttons : current.Buttons;
        if (current.Buttons == null) settings.Buttons = null;
        else if (settings.Buttons == null) settings.Buttons = Bindings.Copy(saved);
        else settings.Buttons = Enumerable.Range(0, current.Buttons.Length)
            .Select(i => i < settings.Buttons.Length ? settings.Buttons[i] : (byte[])saved[i].Clone())
            .ToArray();
        // Each macro the preset holds goes back where the mouse holds it, else as new steps, written at the save; a mouse that
        // can't save macros keeps the button as shown.
        if (settings.Buttons != null && settings.MacroSteps != null && state != null)
            foreach (var macro in settings.MacroSteps.Where(macro => macro.Key < settings.Buttons.Length))
            {
                var binding = MacroBinding(macro.Value, macro.Key, 0);
                settings.Buttons[macro.Key] = Macros.IsNew(binding) && !state.SavesMacros ? (byte[])current.Buttons[macro.Key].Clone() : binding;
            }
        // The G-Shift layer the same way; a preset without one leaves it as saved, and so does a slot the preset has as the rows show the
        // saved one (a preset holds what's shown, so a slot never set would read as a change).
        var savedLayer = stored != null && stored.ShiftButtons != null ? stored.ShiftButtons : current.ShiftButtons;
        var presetLayer = settings.ShiftButtons;
        settings.ShiftWheelAt = current.ShiftWheelAt;
        settings.ShiftButtons = null;
        if (current.ShiftButtons != null && settings.Buttons != null)
        {
            var savedShown = Bindings.ShownLayer(settings.Buttons, savedLayer, settings.ShiftWheelAt);
            settings.ShiftButtons = savedLayer.Select((binding, i) => (byte[])(presetLayer != null && i < presetLayer.Length
                && !presetLayer[i].SequenceEqual(savedShown[i]) ? presetLayer[i] : binding).Clone()).ToArray();
        }
        if (settings.ShiftButtons != null && settings.ShiftMacroSteps != null && state != null)
            foreach (var macro in settings.ShiftMacroSteps.Where(macro => macro.Key < settings.ShiftButtons.Length))
            {
                var binding = MacroBinding(macro.Value, settings.Buttons.Length + macro.Key, 0);
                settings.ShiftButtons[macro.Key] = Macros.IsNew(binding) && !state.SavesMacros ? (byte[])current.ShiftButtons[macro.Key].Clone() : binding;
            }
        if (settings.Buttons != null && !Bindings.HasLeft(settings.Buttons, ButtonCount))
            settings.Buttons[0] = (byte[])Bindings.MouseActions[0].Bytes.Clone();
        Func<int, int> snap = value => state != null && state.Dpis.Length > 0 ? NearestDpi(value) : value;
        int[] stageDpis = current.StageDpis;
        if (settings.StageDpis != null && stageDpis != null && state.Writable)
        {
            // Each stage the preset has gets its DPI back, and its picked stage is picked; a stage the preset lacks stays as shown.
            var kept = settings.StageDpis;
            stageDpis = stageDpis.Select((shown, stage) => stage < kept.Length ? snap(kept[stage]) : shown).ToArray();
            settings.Stage = settings.Stage >= 0 && settings.Stage < stageDpis.Length ? settings.Stage : current.Stage;
            settings.Dpi = settings.Stage >= 0 ? stageDpis[settings.Stage] : snap(settings.Dpi);
        }
        else
        {
            // A preset from before stages were kept: its DPI on the stage that has it, or on the picked one.
            settings.Dpi = snap(settings.Dpi);
            if (state != null && state.RefusesLiveDpi && Array.IndexOf(state.Stages, settings.Dpi) < 0) settings.Dpi = current.Dpi;
            settings.Stage = state != null && Array.IndexOf(state.Stages, settings.Dpi) >= 0
                ? Array.IndexOf(state.Stages, settings.Dpi)
                : current.Stage;
            if (stageDpis != null)
            {
                stageDpis = (int[])stageDpis.Clone();
                if (settings.Stage >= 0 && settings.Stage < stageDpis.Length && state.Writable) stageDpis[settings.Stage] = settings.Dpi;
            }
        }
        settings.StageDpis = stageDpis == null ? null : (int[])stageDpis.Clone();
        // A preset from another mouse or link (0 from before presets had one): the rate stays where this one doesn't offer it.
        if (state != null && !state.Rates.Contains(settings.Rate)) settings.Rate = current.Rate;
        settings.AngleSnapping = current.AngleSnapping;
        settings.LiftOff = current.LiftOff;
        settings.BunnyHop = current.BunnyHop;
        settings.Sleep = current.Sleep;
        settings.PowerOff = current.PowerOff;
        // A preset's DPI shift on a mouse that has one where it can go and be saved; else the one shown stays.
        bool stageFits = current.ShiftStage >= 0 && state.Savable && settings.ShiftStage >= 0 && settings.ShiftStage < state.Stages.Length;
        settings.ShiftStage = stageFits ? settings.ShiftStage : current.ShiftStage;
        bool dpiFits = current.ShiftDpi >= 0 && state.Savable
            && (settings.ShiftDpi == 0 || state.ShiftDpis.Contains(settings.ShiftDpi));
        settings.ShiftDpi = dpiFits ? settings.ShiftDpi : current.ShiftDpi;
        settings.AnalogButtons = Bindings.Copy(current.AnalogButtons);
        current = settings;
        Changed(true);
    }

    protected override void Revert()
    {
        if (stored == null) return;
        buttonRows.Recording = -1;
        current = stored.Clone();
        Changed(true);
        dirty = lightSet && stored.Light == null;
        RefreshControls();
        ClearStatus();
    }

    // A preset holds the G-Shift layer only while a button is G-Shift, and never angle snapping, lift-off, bunny
    // hopping or the sleep times.
    protected override bool UnsavedBesidesPreset
    {
        get
        {
            return stored != null && (current.AngleSnapping != stored.AngleSnapping
                || current.LiftOff != stored.LiftOff || current.BunnyHop != stored.BunnyHop
                || current.Sleep != stored.Sleep || current.PowerOff != stored.PowerOff
                || !Bindings.HasGShift(current.Buttons) && !Bindings.Same(current.ShiftButtons, stored.ShiftButtons));
        }
    }

    protected override void RevertBesidesPreset()
    {
        if (!Bindings.HasGShift(current.Buttons)) current.ShiftButtons = Bindings.Copy(stored.ShiftButtons);
        buttonEdits++;
        current.LiftOff = stored.LiftOff;
        current.BunnyHop = stored.BunnyHop;
        current.Sleep = stored.Sleep;
        current.PowerOff = stored.PowerOff;
        if (current.AngleSnapping != stored.AngleSnapping)
        {
            current.AngleSnapping = stored.AngleSnapping;
            Send();
        }
        if (SavedButLight && (current.Light == null || stored.Light != null && current.Light.Same(stored.Light))) dirty = false;
        RefreshControls();
        ClearStatus();
    }

    int NearestDpi(int value)
    {
        return state.AllDpis[Nearest(state.AllDpis, value)];
    }

    static int Nearest(int[] values, int value)
    {
        int best = 0;
        for (int i = 0; i < values.Length; i++) if (Math.Abs(values[i] - value) < Math.Abs(values[best] - value)) best = i;
        return best;
    }

    void RefreshControls()
    {
        loading = true;
        bool ready = state != null;
        var light = current.Light;
        var effect = light == null ? null : Effects.FirstOrDefault(info => info.Id == light.Effect);
        bool lit = ready && state.HasLight, known = lit && effect != null;
        // The G300 and G600 (SaveOnly) have no brightness: the G300's colours are each on or off, the G600's is the colour as it shows.
        bool color = known && effect.Color, hasSpeed = known && effect.Speed,
            hasBrightness = known && light.Effect != 0x00 && !MouseProtocol.IsFactoryEffect(light.Effect) && !state.SaveOnly;
        bool hasStages = ready && state.Stages.Length > 0;
        // Before the mouse is read every row it may have shows, but Angle snapping, Lift-off distance, Bunny hopping, Invert scrolling and DPI
        // lights, which few have.
        bool unsupported = ready && !lit && found.Has(0x8071), lightRows = !ready || lit;
        int stage = !hasStages ? -1
            : !state.Writable ? Array.IndexOf(state.Stages, current.Dpi)
            : current.Stage >= 0 && current.Stage < state.Stages.Length ? current.Stage
            : -1;
        bool editsStage = ready && CanEditStage;
        if (stages.Editing && (!editsStage || stages.Index != stage)) stages.EndEdit(false);
        layout.ShowRow(sensitivity, stageRow, !ready || hasStages);
        layout.ShowRow(sensitivity, stageSliderRow, stages.Editing);
        layout.ShowRow(sensitivity, dpiRow, ready && !editsStage && !(hasStages && state.RefusesLiveDpi));
        layout.ShowRow(sensitivity, shiftDpiRow, ready && state.ShiftDpi >= 0 && current.ShiftDpi >= 0);
        layout.ShowRow(sensitivity, rateRow, !ready || state.Rates.Length > 0);
        layout.ShowRow(sensitivity, snappingRow, ready && state.AngleSnapping != null);
        bool hasLiftOff = ready && state.Savable && state.LiftOffs.Length > 0, hasBunnyHop = ready && state.Savable && state.BunnyHop >= 0;
        layout.ShowRow(sensitivity, liftOffRow, hasLiftOff);
        if (hasLiftOff)
        {
            liftOffs.Items = state.LiftOffs.Select(height => height == 1 ? "Low" : height == 2 ? "Medium" : "High").ToArray();
            liftOffs.Index = Array.IndexOf(state.LiftOffs, current.LiftOff);
            liftOffs.Invalidate();
        }
        layout.ShowRow(sensitivity, bunnyHopRow, hasBunnyHop);
        if (hasBunnyHop)
        {
            bunnyHopChoices = Enumerable.Range(0, 11).Select(step => step * 10).Concat(new[] { state.BunnyHop }).Distinct()
                .OrderBy(units => units).ToArray();
            bunnyHops.Items.Clear();
            bunnyHops.Items.AddRange(bunnyHopChoices.Select(units => units == 0 ? "Off" : units * 10 + " ms"));
            bunnyHops.Index = Array.IndexOf(bunnyHopChoices, current.BunnyHop);
            bunnyHops.Invalidate();
        }
        layout.ShowRow(sensitivity, invertRow, ready && state.CanInvert);
        bool hasClicks = ready && state.AnalogButtons != null && current.AnalogButtons != null;
        layout.ShowSection(clicks, hasClicks);
        if (hasClicks) ShowClicks(ready);
        layout.ShowSection(lighting, lightRows || unsupported || state.DpiLed >= 0 || (powerOn != null && powerOn.Count > 0));
        layout.ShowRow(lighting, noteRow, unsupported);
        foreach (int row in new[] { effectRowY, speedRow }) layout.ShowRow(lighting, row, lightRows);
        layout.ShowRow(lighting, ledRow, ready && state.Leds.Length > 0 && light != null && light.Effect == MouseProtocol.EachLed);
        layout.ShowRow(lighting, colorRow, lightRows && (!ready || Effects.Any(info => info.Color)));
        // The G300 and G600 (SaveOnly) have no brightness at all.
        layout.ShowRow(lighting, brightRow, lightRows && !(ready && state.SaveOnly));
        layout.ShowRow(lighting, dpiLightsRow, ready && state.DpiLed >= 0);
        if (ready && state.DpiLed >= 0)
        {
            dpiLights.Items = state.DpiLightModes.Select(mode => mode == MouseProtocol.DpiLightsOn ? "Always on"
                : mode == MouseProtocol.DpiLightsOff ? "Off" : "After a change").ToArray();
            dpiLights.Index = Array.IndexOf(state.DpiLightModes, state.DpiLightMode);
            dpiLights.Invalidate();
        }
        ShowPowerOn(StartupEffect.Effect, startupRow, startupToggle);
        ShowPowerOn(StartupEffect.Demo, demoRow, demoToggle);
        ShowPowerOn(StartupEffect.Shutdown, shutdownRow, shutdownToggle);
        ShowPowerOn(StartupEffect.RampDown, rampDownRow, rampDownToggle);
        bool timed = ready && state.Sleep >= 0 && HasBattery, timesOn = timed && state.Savable;
        layout.ShowSection(power, timed);
        if (timed)
        {
            // On a mouse with lighting the two times dim its lights and turn them off: G HUB shows a G705's 60 and 300 s as its
            // Inactivity lighting's Start after and All lights off after (docs/newer-mice.md, format 5).
            bool lights = state.Clusters.Count > 0;
            Retitle(sleepText, sleeps, lights ? "Dim lights after" : "Sleep after");
            Retitle(powerOffText, powerOffs, lights ? "Lights off after" : "Turn off after");
            sleepChoices = ShowTimes(sleeps, sleepText, SleepTimes, current.Sleep, stored == null ? -1 : stored.Sleep, timesOn);
            powerOffChoices = ShowTimes(powerOffs, powerOffText, PowerOffTimes, current.PowerOff,
                stored == null ? -1 : stored.PowerOff, timesOn);
        }
        bool canBind = ready && state.ButtonCount > 0 && state.Buttons != null;
        if (!canBind && showingButtons) ShowView(false);
        PlaceView();
        // The light as saved on the mouse when there's no record of it shows no effect, so the row says why, naming an effect only a
        // profile holds (State.SavedEffect).
        effectText.Hint.Text = LiveOnly ? "Live only: not saved to the mouse"
            : lit && light != null && MouseProtocol.IsFactoryEffect(light.Effect) ? "Must be saved to take effect"
            : lit && light != null && light.Effect == MouseProtocol.EachLed && state.SavesEachLed ? "Experimental to save: keep the cable in"
            : lit && light == null && state.SavedEffect != null ? state.SavedEffect + ", as saved on the mouse"
            : lit && light == null ? "As saved on the mouse"
            : "";
        var effectNames = Effects.Select(info => info.Name).ToList();
        if (!effectNames.SequenceEqual(effects.Items)) { effects.Items.Clear(); effects.Items.AddRange(effectNames); }
        effects.Enabled = lit && ready;
        effects.Index = known ? Array.FindIndex(Effects, info => info.Id == light.Effect) : -1;
        effects.Invalidate();
        colorText.Enable(color);
        colors.RefreshControls(light == null ? 0xFFFFFF : EachLed(light) ? light.Leds[pickedLed] : light.Color, color, ready);
        if (ready && state.Leds.Length > 0)
        {
            var names = LedNames(state.Leds.Length);
            if (!names.SequenceEqual(ledPicker.Items)) ledPicker.Items = names;
            if (pickedLed >= names.Length) pickedLed = 0;
            ledPicker.Index = pickedLed;
            ledPicker.Enabled = ready;
            ledPicker.Invalidate();
        }
        brightText.Enable(hasBrightness);
        bright.Enabled = hasBrightness && ready;
        // At 0 only when it doesn't apply, its value blank then; a read-only mouse's shows its value.
        bright.ZeroWhenOff = !hasBrightness;
        bright.Value = light == null ? 100 : light.Bright;
        brightValue.Text = hasBrightness ? light.Bright + "%" : "";
        bright.Invalidate();
        speedText.Enable(hasSpeed);
        speed.Enabled = hasSpeed && ready;
        speed.ZeroWhenOff = !hasSpeed;
        if (hasSpeed) speed.Value = SpeedScale.Percent(light.Period, effect.MinPeriod, effect.MaxPeriod);
        speedValue.Text = hasSpeed ? speed.Value + "%" : "";
        speed.Invalidate();

        var view = hasStages ? (int[])state.Stages.Clone() : new int[0];
        if (hasStages && state.Writable) view = view.Select((saved, index) => current.StageDpi(index, saved)).ToArray();
        if (stage >= 0 && state.Writable) view[stage] = current.Dpi;
        stages.Items = hasStages ? view.Select(stageDpi => stageDpi.ToString()).ToArray() : new[] { "–" };
        stages.Enabled = hasStages && ready;
        stages.Index = stage;
        stageText.Enable(hasStages);
        stages.PickedTip = editsStage ? "Click to edit" : null;
        stages.ShowEdit(current.Dpi.ToString());
        foreach (var slider in new[] { dpi, stageSlider })
        {
            slider.Enabled = ready && state.Dpis.Length > 0 && !state.RefusesLiveDpi;
            slider.Max = Math.Max(1, ready ? state.Dpis.Length - 1 : 1);
            slider.Value = ready && state.Dpis.Length > 0 ? Nearest(state.Dpis, current.Dpi) : 0;
            slider.Invalidate();
        }
        lowestDpi.Text = ready && state.Dpis.Length > 0 ? state.Dpis.First().ToString() : "";
        highestDpi.Text = ready && state.Dpis.Length > 0 ? state.Dpis.Last().ToString() : "";
        dpiValue.Text = ready ? current.Dpi.ToString() : "";
        ShowShift(ready, view);
        bool rateOn = ready && state.Rates.Length > 0 && (!state.Onboard || state.Savable);
        int rate = ready ? (current.Rate > 0 ? current.Rate : state.Rate) : 0;
        rates.Items = ready && state.Rates.Length > 0
            ? state.Rates.Select(hz => hz >= 1000 ? hz / 1000 + "k" : hz.ToString()).ToArray()
            : new[] { "–" };
        rates.Index = ready ? Array.IndexOf(state.Rates, rate) : -1;
        rates.Enabled = rateOn;
        rates.Invalidate();
        rateText.Enable(rateOn);
        rateText.Hint.Text = ready && state.Onboard && state.Savable ? "Must be saved to take effect"
            : ready && state.Onboard ? "From the profile"
            : "";
        snapping.Checked = ready && current.AngleSnapping == true;
        invert.Checked = ready && state.Inverted;
        viewPick.Visible = canBind;
        viewPick.Index = showingButtons ? 1 : 0;
        SyncButtons();
        saveButton.Enabled = ready && state.Savable && dirty && Keepable && !saving;
        saveButton.Visible = ready ? state.Writable : mouse.HasFactory;
        bool picking = ready && state.Writable && state.Profiles.Length > 1;
        var profileNames = picking ? state.Profiles.Select(state.ProfileName).ToArray() : new string[0];
        if (!profileNames.SequenceEqual(profilePicker.Items))
        {
            profilePicker.Items = profileNames;
            // Five at 48 left the status line too little room ("Applied to the mouse, not saved on it yet" was cut).
            profilePicker.Width = (int)Math.Round((profileNames.Length > 3 ? 36 : 48) * Math.Max(1, profileNames.Length) * Ui.DpiScale);
            PerformLayout();
        }
        profilePicker.Index = picking ? Array.IndexOf(state.Profiles, state.Sector) : -1;
        profilePicker.Visible = picking;
        FooterPickerShown = picking;
        profilePicker.Invalidate();
        saveButton.Text = picking && profilePicker.Index >= 0 ? "Save to " + state.ProfileName(state.Sector) : "Save to mouse";
        backupsButton.Visible = mouse.HasFactory || (ready && state.Writable);
        macrosButton.Visible = ready && state.SavesMacros;
        if (macrosButton.Visible) macrosView.Experimental = state.MacrosExperimental;
        macrosView.RefreshBind();
        if (!macrosButton.Visible) macrosView.Close();

        picture.Display(lit ? light : new MouseLight { Effect = 0 }, ready ? current.Dpi : 0,
            !ready ? ""
                : stage >= 0 ? "Stage " + (stage + 1) + " of " + state.Stages.Length
                    + (current.Dpi != state.Stages[stage] ? ", was " + state.Stages[stage] : "")
                : "",
            rate > 0 ? rate + " Hz report rate" + (ready && rate != state.Rate ? " after saving" : "") : "");
        loading = false;
    }

    // The picked stage, where an edit is kept on it: a mouse G-Lite saves to.
    bool CanEditStage
    {
        get
        {
            return state != null && state.Writable && state.Dpis.Length > 0
                && current.Stage >= 0 && current.Stage < state.Stages.Length;
        }
    }

    void EditStage()
    {
        if (loading || stages.Editing || !CanEditStage) return;
        stages.BeginEdit(current.Dpi.ToString());
        editClicks = new ReleasedOutside(() => BeginInvoke((Action)(() => stages.EndEdit(true))), stages, stageSlider);
        Application.AddMessageFilter(editClicks);
        RefreshControls();
    }

    void StopEditClicks()
    {
        if (editClicks != null) Application.RemoveMessageFilter(editClicks);
        editClicks = null;
    }

    void SetDpi(int value, bool now)
    {
        TakeDpi(value);
        Changed(now);
    }

    // The DPI shown now, and the picked stage's.
    void TakeDpi(int value)
    {
        current.Dpi = value;
        if (current.StageDpis != null && current.Stage >= 0 && current.Stage < current.StageDpis.Length && state.Writable)
            current.StageDpis[current.Stage] = value;
    }

    Label DpiLabel(int left, ContentAlignment align)
    {
        var label = Ui.Text(sensitivity, "", left, stageSliderRow, () => Theme.Dim, 9f);
        label.AutoSize = false;
        label.Size = new Size(DpiLabelWidth, Rows.SliderHeight);
        label.TextAlign = align;
        return label;
    }

    void WatchDpi(Slider slider)
    {
        slider.Step = 1;
        // DPI always applies: off only on a read-only mouse or one that refuses it (State.RefusesLiveDpi), which shows its value.
        slider.ZeroWhenOff = false;
        // Sent when the slider is let go, not while it's dragged: the pointer's speed would change under the hand moving it. Only the
        // value beside it follows the drag; the rest of the screen, which made the drag stutter when redrawn on each move, then.
        slider.Changed += (s, e) =>
        {
            if (loading || state == null || state.Dpis.Length == 0) return;
            TakeDpi(state.Dpis[slider.Value]);
            if (!slider.Dragging) { Changed(false); return; }
            // A read landing mid-drag (after a save, the mouse's own DPI button) is dropped, as Changed does.
            if (!dpiDragged) sequence++;
            dpiDragged = true;
            debounce.Stop();
            dpiValue.Text = current.Dpi.ToString();
            stages.ShowEdit(current.Dpi.ToString());
        };
        slider.Released += (s, e) =>
        {
            if (!dpiDragged) return;
            dpiDragged = false;
            Changed(true);
        };
    }

    bool CanShift
    {
        get { return state != null && state.Savable && state.ShiftStage >= 0 && current.ShiftStage >= 0; }
    }

    void ShowStageMenu(int index)
    {
        if (loading || !CanShift || index >= state.Stages.Length) return;
        var menu = new ContextMenuStrip { Renderer = Ui.Menus, Font = Ui.Get(9.75f, Ui.Regular), ShowImageMargin = false };
        menu.BackColor = Theme.Card;
        menu.ForeColor = Theme.Text;
        menu.Items.Add(new ToolStripMenuItem("Assign DPI Shift", null, (s, e) =>
        {
            if (!CanShift || index >= state.Stages.Length) return;
            current.ShiftStage = index;
            Changed(true);
        }) { Enabled = index != current.ShiftStage });
        menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
        if (Ui.Popped != null) { Ui.Popped(menu); return; }
        var segment = stages.SegmentBounds(index);
        menu.Show(stages, new Point(segment.Left, stages.Height + (int)(2 * Ui.DpiScale)));
    }

    // Only saved: changed only where Save to mouse can write it; the status line then says it waits for the save.
    void ShowShift(bool ready, int[] stageDpis)
    {
        bool hasStage = ready && state.ShiftStage >= 0 && current.ShiftStage >= 0 && current.ShiftStage < stageDpis.Length;
        bool hasDpi = ready && state.ShiftDpi >= 0 && current.ShiftDpi >= 0;
        bool editable = ready && state.Savable;
        string hint = editable ? "Must be saved to take effect" : "";
        stages.Marked = hasStage ? current.ShiftStage : -1;
        stages.AccessibleDescription = hasStage ? "DPI Shift: " + stageDpis[current.ShiftStage] : "";
        stageText.Hint.Text = ready && CanShift && stageDpis.Length > 0 ? "Right-click to assign DPI Shift" : "";
        if (!hasDpi) return;
        int first = state.ShiftAlwaysOn ? 0 : 1;
        shiftDpi.Max = state.ShiftDpis.Length - 1 + first;
        shiftDpi.Value = current.ShiftDpi == 0 ? 0 : Nearest(state.ShiftDpis, current.ShiftDpi) + first;
        shiftDpi.Enabled = editable;
        shiftDpi.Invalidate();
        shiftDpiValue.Text = ShiftDpiText(current.ShiftDpi);
        shiftDpiText.Hint.Text = hint;
    }

    static string ShiftDpiText(int shiftDpi) { return shiftDpi == 0 ? "Off" : shiftDpi.ToString(); }

    // A setting's level on a click: actuation (0) from 1, rapid trigger (1) 0 when off, haptics (2) 0 when off.
    static int ClickLevel(byte[] record, int setting)
    {
        if (setting == 1 && (record[1] & 0x01) == 0) return 0;
        return record[setting] >> 2;
    }

    int[] ClickTargets { get { return clickTarget == 0 ? new[] { 0, 1 } : new[] { clickTarget - 1 }; } }

    void ShowClicks(bool live)
    {
        var limits = state.AnalogLimits;
        var targets = ClickTargets;
        clickButtons.Index = clickTarget;
        clickButtons.Enabled = live;
        clickButtons.Invalidate();
        var pickers = new[] { actuations, rapidTriggers, haptics };
        for (int setting = 0; setting < 3; setting++)
        {
            // Actuation starts at 1; rapid trigger and haptics start with Off.
            int first = setting == 0 ? 1 : 0;
            var names = Enumerable.Range(first, Math.Max(0, limits[setting] - first + 1))
                .Select(level => level == 0 ? "Off" : level.ToString()).ToArray();
            var picker = pickers[setting];
            if (!names.SequenceEqual(picker.Items)) picker.Items = names;
            var levels = targets.Select(button => ClickLevel(current.AnalogButtons[button], setting)).Distinct().ToArray();
            // Both buttons set apart show no level.
            picker.Index = levels.Length == 1 && levels[0] >= first && levels[0] - first < names.Length ? levels[0] - first : -1;
            picker.Enabled = live;
            picker.Invalidate();
        }
    }

    // Changes one setting on the buttons the rows set, the record's other bits as read; rapid trigger off keeps its level.
    void SetClick(int setting, int level)
    {
        if (loading || state == null || current.AnalogButtons == null) return;
        foreach (int button in ClickTargets)
        {
            var record = current.AnalogButtons[button];
            if (setting == 1 && level == 0) record[1] &= 0xFE;
            else if (setting == 1) record[1] = (byte)(level << 2 | record[1] & 0x02 | 0x01);
            else record[setting] = (byte)(level << 2 | record[setting] & 0x03);
        }
        Changed(true);
    }

    // A mouse with a battery: one only on a cable (the original G502) has nothing to sleep for.
    bool HasBattery { get { return found.Has(0x1000) || found.Has(0x1001) || found.Has(0x1004); } }

    static int[] ShowTimes(Dropdown dropdown, RowText text, int[] offered, int value, int saved, bool on)
    {
        var choices = offered.Concat(new[] { value, saved }.Where(seconds => seconds >= 0)).Distinct()
            .OrderBy(seconds => seconds == MouseProtocol.DefaultTimeout ? -1 : seconds).ToArray();
        var names = choices.Select(TimeText).ToList();
        if (!names.SequenceEqual(dropdown.Items)) { dropdown.Items.Clear(); dropdown.Items.AddRange(names); }
        dropdown.Index = Array.IndexOf(choices, value);
        dropdown.Enabled = on;
        dropdown.Invalidate();
        text.Enable(on);
        return choices;
    }

    static string TimeText(int seconds)
    {
        if (seconds == MouseProtocol.DefaultTimeout) return "Mouse's default";
        if (seconds < 60) return seconds + " s";
        if (seconds < 3600 || seconds % 60 > 0) return seconds / 60 + " min" + (seconds % 60 > 0 ? " " + seconds % 60 + " s" : "");
        return seconds / 3600 + " h" + (seconds % 3600 >= 60 ? " " + seconds % 3600 / 60 + " min" : "");
    }

    void Changed(bool now)
    {
        if (loading || state == null) return;
        // A live-only light changed alone would turn Save on and the status to not saved until it's kept: they flickered while a
        // slider moved. Each LED on a mouse that saves its other lights has nothing to save either.
        if (EachLedUnsaved(current.Light)) dirty = !SavedButLight;
        else if (!LiveOnly || !SavedButLight) dirty = true;
        sequence++;
        uploadAsked = false;
        Edited();
        RefreshControls();
        ClearStatus();
        // While a slider moves, sent at most every 120 ms rather than once it stops: restarting the timer on each move sent nothing
        // during a drag.
        if (now) { debounce.Stop(); Send(); }
        else if (!debounce.Enabled) debounce.Start();
    }

    protected override void ClearStatus()
    {
        if (state == null) { ShowStatus(""); return; }
        if (hostSoftware != null) { ShowHostMode(hostSoftware, "mouse"); return; }
        if (state.Host) { ShowStatus(StillHost, true); return; }
        if (!state.ProfileOk) { ShowBroken(); return; }
        if (!Keepable) { ShowStatus("No button is set to Left click. Set one to save.", true); return; }
        if (uploadAsked) { ShowStatus("Uses the mouse's update feature: press Save again", true); return; }
        bool buttons = stored != null && !Bindings.Same(current.AllButtons, stored.AllButtons);
        bool rate = stored != null && state.Onboard && current.Rate > 0 && current.Rate != stored.Rate;
        // A format 6 to 8 mouse only takes its stages' DPI, so an edited stage waits for the save (HidppMouse.SendDpi). On a mouse
        // with nothing live (the G300, G600 and G602, SaveOnly) everything does, the picked stage and the lighting too.
        // On any mouse, a stage edited other than the picked one waits for the save too.
        bool otherStages = state.Savable
            && state.Stages.Where((saved, index) => index != current.Stage && current.StageDpi(index, saved) != saved).Any();
        bool dpiWaits = otherStages
            || (MouseProtocol.State.WideFormat(state.Format) || state.SaveOnly) && state.Savable && current.Stage >= 0
            && current.Stage < state.Stages.Length
            && (current.Dpi != state.Stages[current.Stage] || (state.SaveOnly && stored != null && current.Stage != stored.Stage));
        // A factory effect (Immerse, Pulsar Point) is never sent live either.
        bool lightingWaits = (state.SaveOnly || (current.Light != null && MouseProtocol.IsFactoryEffect(current.Light.Effect)))
            && state.HasLight && stored != null && current.Light != null && !current.Light.Same(stored.Light);
        bool timing = stored != null && (current.Sleep != stored.Sleep || current.PowerOff != stored.PowerOff);
        bool shift = stored != null && (current.ShiftStage != stored.ShiftStage || current.ShiftDpi != stored.ShiftDpi);
        var waiting = new List<string>();
        if (dpiWaits) waiting.Add("DPI");
        if (shift) waiting.Add("DPI Shift");
        if (lightingWaits) waiting.Add("lighting");
        if (stored != null && current.LiftOff != stored.LiftOff) waiting.Add("lift-off distance");
        if (stored != null && current.BunnyHop != stored.BunnyHop) waiting.Add("bunny hopping");
        if (timing) waiting.Add("sleep timing");
        if (buttons) waiting.Add("buttons");
        if (rate) waiting.Add("report rate");
        if (dirty && waiting.Count > 0)
        {
            var text = waiting.Count == 1 ? waiting[0] : string.Join(", ", waiting.Take(waiting.Count - 1)) + " and " + waiting.Last();
            ShowStatus(char.ToUpper(text[0]) + text.Substring(1) + (waiting.Count == 1 && !buttons ? " changes" : " change")
                + " when saved to the mouse");
            // Beside five profiles in the footer, a list of three was cut.
            if (StatusCut) ShowStatus("Changes take effect when saved");
            return;
        }
        // Only formats 2 and 3 (and the G9x pages) get their LED records written, and format 4 on a 0x8071 mouse and 6 to 8 but for
        // Each LED; on formats 1, 4 and 5 otherwise a light set stays live.
        bool eachLed = EachLedUnsaved(current.Light);
        bool liveLight = state.Savable && !state.Flash && !state.SaveOnly && state.HasLight
            && (eachLed || (!MouseProtocol.State.KnownFormat(state.Format) && !state.SavesRgbLight))
            && stored != null && current.Light != null && !current.Light.Same(stored.Light);
        ShowStatus(liveLight && eachLed && !dirty ? (state.SavesEachLedOnCable ? "Applied. To save it, connect the cable" : "Each LED applied to the mouse")
            : !dirty || state.SaveOnly ? "Matches the mouse"
            : liveLight && !eachLed ? "Lighting applied to the mouse; Save to mouse doesn't keep it on this mouse"
            : state.Savable ? "Applied to the mouse, not saved on it yet"
            : "Applied to the mouse, not saved on it");
    }

    string BackupId { get { return found.SettingsKey; } }

    byte[] Usable(Backups.Entry entry)
    {
        var data = state == null ? null : entry.Get(state.Key);
        return data != null && state.Writable && data.Length == state.SectorSize && Intact(state, data) ? data : null;
    }

    // A profile G-Lite may write over: a sector whose CRC checks, or on a mouse with nothing live (the G300's or G600's report, no CRC) one of
    // the right size.
    static bool Intact(MouseProtocol.State profileState, byte[] data)
    {
        return profileState.SaveOnly ? data != null && data.Length == profileState.SectorSize : MouseProtocol.Valid(data);
    }

    void ShowBroken()
    {
        const string bad = "The profile saved on the mouse is damaged.";
        if (fix != null)
            ShowStatus(bad + " Last good backup: " + When(fix) + ".", true,
                () => Restore(fix, "the backup from " + When(fix)), "Restore backup");
        else if (state.Writable && mouse.HasFactory)
            ShowStatus(bad, true, () => Restore(null, "the factory profile"), "Restore factory profile");
        else ShowStatus(bad + " G-Lite can't repair it on this mouse.", true);
    }

    // With the profiles in the footer, the menu names the one it restores and each backup's: a backup restores only the profile it
    // was taken from, running.
    void ShowBackups()
    {
        bool canRestore = state != null && state.Writable && !state.Fresh && mouse.HasFactory;
        bool named = state != null && state.Profiles.Length > 1;
        string factory = "the factory profile" + (named ? " to " + state.ProfileName(state.Sector) : "");
        BackupMenu(backupsButton, BackupId, canRestore ? "Restore " + factory : null, () => Restore(null, factory),
            entry =>
            {
                var data = entry.Get(state == null ? "" : state.Key);
                if (data != null) return (named ? state.ProfileName(state.Sector) + ", " : "") + mouse.Describe(data);
                int sector = named ? state.Profiles.FirstOrDefault(profile => entry.Get(profile.ToString("X4")) != null) : 0;
                return sector > 0 ? state.ProfileName(sector) + ", " + mouse.Describe(entry.Get(sector.ToString("X4"))) : "another profile";
            },
            entry => Usable(entry) != null, entry => Restore(entry, "the backup from " + When(entry)));
    }

    // The first save on each screen takes a second press: the colours go through the mouse's firmware update feature, untried in G-Lite.
    bool uploadWarned;
    // The warning is up, until the next edit or read: a colour still being sent then doesn't replace it.
    bool uploadAsked;

    void Save()
    {
        if (state.SavesEachLed && !uploadWarned && current.Light != null && current.Light.Effect == MouseProtocol.EachLed && !current.Light.Same(state.Light))
        {
            uploadWarned = uploadAsked = true;
            ClearStatus();
            return;
        }
        uploadAsked = false;
        var want = current.Clone();
        // As saved, over the receiver, it isn't left out of anything.
        bool eachLed = EachLedUnsaved(want.Light) && !want.Light.Same(state.Light);
        if (LiveOnly || eachLed) want.Light = null;
        var deviceState = state;
        // Only the stages edited here are written (0 is as saved); the others keep what the mouse has, even changed since the read.
        if (want.StageDpis != null)
            want.StageDpis = want.StageDpis
                .Select((shown, index) => index < deviceState.Stages.Length && shown == deviceState.Stages[index] ? 0 : shown)
                .ToArray();
        if (want.LiftOff == stored.LiftOff) want.LiftOff = 0;
        if (want.BunnyHop == stored.BunnyHop) want.BunnyHop = -1;
        debounce.Stop();
        saving = true;
        savedSequence = sequence;
        savedButtonEdits = buttonEdits;
        savedSettings = current.Clone();
        saveButton.Enabled = false;
        ShowStatus("Saving to the mouse…");
        LogUserAction("Save to mouse");
        bool taken = false;
        // A save that changes no button leaves the G-Shift layer as it is, not completed (Bindings.CompleteLayer).
        if (Bindings.Same(want.AllButtons, deviceState.AllButtons)) want.ShiftButtons = null;
        var wanted = want.AllButtons;
        // Each new macro's entry in the list, which remembers where the save puts it.
        var newOwners = macroList.NewOwners(wanted);
        RunOnDevice(hidpp =>
        {
            taken = TakenSinceRead(hidpp, deviceState);
            if (taken) return;
            if (deviceState.Fresh) { mouse.Setup(hidpp, deviceState, want); lightSet = false; return; }
            var now = mouse.ReadProfile(hidpp, deviceState);
            if (!Intact(deviceState, now)) throw new RefusedException("The profile on the mouse is damaged, not touching it");
            // New macros go to their sectors before the profile that points to them.
            bool backedUp = false;
            var backup = Backup(hidpp, deviceState, now);
            if (wanted != null)
            {
                mouse.PlaceMacros(hidpp, deviceState, now, wanted, sectors => { backup(sectors); backedUp = true; });
                for (int slot = 0; slot < wanted.Length; slot++) want.SetButton(slot, wanted[slot]);
            }
            if (!backedUp) backup(new Dictionary<string, byte[]>());
            mouse.Save(hidpp, deviceState, now, want);
            // Each LED stays on the mouse, unsaved, and on the screen. Here, before a light picked meanwhile is sent.
            if (!eachLed) lightSet = false;
        }, () =>
        {
            if (taken) { editsSector = deviceState.Sector; Note = NotWritten; Load(); return; }
            macroList.RememberPlaced(newOwners, wanted);
            Note = eachLed ? "Saved to the mouse, but for Each LED" : "Saved to the mouse";
            Load();
        }, message =>
        {
            saving = false;
            // Its colours may not be on the mouse any more: picked again, they're sent.
            if (want.Light != null && want.Light.Effect == MouseProtocol.EachLed && sent != null) sent.Light = null;
            ShowFailed(message);
        });
    }

    // A save or a restore failed: what's on screen isn't saved, so Save is on again.
    void ShowFailed(string message)
    {
        ShowStatus(message, true);
        RefreshControls();
    }

    const string NotWritten = "Nothing changed on the mouse: it left its onboard profiles since it was read.";

    // G HUB takes the mouse off its onboard profiles when it starts, which this screen only sees when it reads the mouse. Written
    // then, the profile would race G HUB's own writes, and the mouse refuses to load it (fn 3 error 02, a G Pro Wireless, 2026-11-29).
    bool TakenSinceRead(Hidpp hidpp, MouseProtocol.State deviceState)
    {
        if (deviceState.ProfilesFeature == 0 || hidpp.Call(deviceState.ProfilesFeature, 2)[0] == 1) return false;
        Log.Add(DeviceLabel, "found", "the mouse left its onboard profiles: nothing changed on it");
        return true;
    }

    // Unsaved changes are dropped, as on a keyboard's M keys: the screen shows the picked profile as saved.
    void SwitchProfile(int sector)
    {
        if (state == null || sector == state.Sector) return;
        LogUserAction("Switch to " + state.ProfileName(sector));
        debounce.Stop();
        saving = false;
        sequence++;
        DropPreset();
        lightSet = false;
        dirty = false;
        buttonRows.Recording = -1;
        saveButton.Enabled = false;
        var deviceState = state;
        ShowStatus("Switching to " + state.ProfileName(sector) + "…");
        bool taken = false;
        RunOnDevice(hidpp =>
        {
            // Turning a profile on writes the directory.
            taken = TakenSinceRead(hidpp, deviceState);
            if (taken) return;
            if (deviceState.Flash) G9xRegisters.Run(hidpp, deviceState, sector);
            else MouseProtocol.RunProfile(hidpp, deviceState, sector);
            runningSector = sector;
        }, () =>
        {
            if (taken) Note = NotWritten;
            Load();
        }, message =>
        {
            ShowStatus(message, true);
            Load();
        });
    }

    // One backup before a write: the profile as read, the sectors its macros use, and those placed macros are about to take.
    Action<Dictionary<string, byte[]>> Backup(Hidpp hidpp, MouseProtocol.State deviceState, byte[] now)
    {
        var data = mouse.MacroBackup(hidpp, deviceState, now);
        data[deviceState.Key] = now;
        return sectors =>
        {
            foreach (var pair in sectors) data[pair.Key] = pair.Value;
            Backups.Save(BackupId, data, DeviceLabel);
        };
    }

    // entry: the backup to restore, its macros put back where the mouse no longer holds them; null for the factory profile.
    void Restore(Backups.Entry entry, string what)
    {
        var deviceState = state;
        var data = entry == null ? null : Usable(entry);
        if (deviceState == null || !deviceState.Writable || deviceState.Fresh || (entry != null && data == null)) return;
        debounce.Stop();
        saving = false;
        sequence++;
        saveButton.Enabled = false;
        ShowStatus("Restoring " + what + "…");
        LogUserAction("Restore " + what);
        bool taken = false;
        RunRestore(hidpp =>
        {
            taken = TakenSinceRead(hidpp, deviceState);
            if (taken) return;
            var now = mouse.ReadProfile(hidpp, deviceState);
            // Restoring a backup takes none (each restore would add one, and push older ones out); the factory profile does. The free
            // sectors a restore puts macros in may still hold something, so they're kept apart, where the Backups menu doesn't list them.
            if (entry == null) Backup(hidpp, deviceState, now)(new Dictionary<string, byte[]>());
            var restored = entry == null ? null : mouse.WithMacros(hidpp, deviceState, now, data,
                sector => entry.Get(Macros.BackupKey(sector)), sectors => Backups.Save(BackupId + ".macros", sectors, DeviceLabel));
            mouse.Restore(hidpp, deviceState, now, restored);
        }, () =>
        {
            lightSet = false;
            Note = taken ? NotWritten : "Restored " + what;
            Load();
        }, ShowFailed);
    }

    // again: the kept light sent when the screen loads, which leaves the status as Load put it (Saved to the mouse, after a save).
    void Send(bool again = false)
    {
        var want = current.Clone();
        var deviceState = state;
        int startedAt = ++sequence;
        string refused = null;
        RunOnDevice(hidpp =>
        {
            if (startedAt != sequence || deviceState.Sector != runningSector) return;
            mouse.SendDpi(hidpp, deviceState, want, sent);
            if (!deviceState.Onboard && want.Rate > 0 && want.Rate != (sent != null && sent.Rate > 0 ? sent.Rate : deviceState.Rate)
                && deviceState.Rates.Contains(want.Rate))
                mouse.SetRate(hidpp, want.Rate);
            bool bothZones = want.LightPicked && deviceState.Zones.Count > 1;
            if (want.Light != null && deviceState.HasLight
                && (sent == null || !want.Light.Same(sent.Light) || bothZones && !sent.LightPicked))
            {
                mouse.SetLight(hidpp, deviceState, want.Light);
                lightSet = !LiveOnly && (bothZones || !want.Light.Same(deviceState.Light));
            }
            if (want.AnalogButtons != null && deviceState.AnalogButtons != null)
                for (int button = 0; button < want.AnalogButtons.Length; button++)
                {
                    var before = sent != null && sent.AnalogButtons != null
                        ? sent.AnalogButtons[button]
                        : deviceState.AnalogButtons[button];
                    if (want.AnalogButtons[button].SequenceEqual(before)) continue;
                    // A refused setting goes back to what the mouse has, so a save can't write it.
                    try { MouseProtocol.SetAnalogButton(hidpp, button, want.AnalogButtons[button]); }
                    catch (HidppError ex) { want.AnalogButtons[button] = (byte[])before.Clone(); refused = "that click setting (" + ex.Message; }
                }
            bool? snappingBefore = sent != null ? sent.AngleSnapping : deviceState.AngleSnapping;
            if (want.AngleSnapping != null && want.AngleSnapping != snappingBefore)
                try { MouseProtocol.SetAngleSnapping(hidpp, want.AngleSnapping == true); }
                catch (HidppError ex) { want.AngleSnapping = snappingBefore; refused = "angle snapping (" + ex.Message; }
            sent = want;
        }, () =>
        {
            ReleaseSoon(deviceState);
            if (startedAt != sequence) return;
            if (refused != null)
            {
                current.AnalogButtons = Bindings.Copy(want.AnalogButtons);
                current.AngleSnapping = want.AngleSnapping;
                RefreshControls();
                ShowStatus("The mouse refused " + refused + ")", true);
                return;
            }
            if (LiveOnly && want.Light != null) Keep(want.Light);
            if (!again) ClearStatus();
        }, message =>
        {
            ReleaseSoon(deviceState);
            ShowStatus(message, true);
        });
    }

    void ShowView(bool buttons)
    {
        showingButtons = buttons;
        buttonRows.Recording = -1;
        buttonRows.ShiftOff();
        if (buttons) StartSpy(); else StopSpy();
        viewPick.Index = buttons ? 1 : 0;
        SyncButtons();
        PlaceView();
    }

    // Settings' sections with the rows this mouse has, or the Bindings view's buttons, a row each.
    void PlaceView()
    {
        buttonsHeading.Visible = buttonsBox.Visible = buttonRows.Hint.Visible = showingButtons;
        int height = layout.Place(Scaled, !showingButtons);
        if (showingButtons)
        {
            int rows = SlotOrder(buttonRows.ShiftShown).Length;
            buttonsBox.Height = Scaled(rows * Ui.RowHeight);
            height = Rows.TitleGap + rows * Ui.RowHeight + Rows.SectionGap;
        }
        FitBody(height);
    }

    void SyncButtons()
    {
        int count = state == null || state.Buttons == null || current.Buttons == null
            ? 0
            : Math.Min(state.ButtonCount, current.Buttons.Length);
        buttonRows.OfferShift(count > 0 && state.ShiftButtons != null && current.ShiftButtons != null, showingButtons);
        bool shift = buttonRows.ShiftShown;
        buttonRows.Show(shift ? Bindings.LayerNames(found, count) : Bindings.Names(found, count), shift ? ShownLayer : current.Buttons,
            state != null && state.Savable,
            "", SlotOrder(shift), MacroNames(), state != null && state.SavesMacros, shift);
    }

    byte[][] ShownLayer { get { return Bindings.ShownLayer(current.Buttons, current.ShiftButtons, current.ShiftWheelAt); } }

    int[] SlotOrder(bool shift) { return shift ? Bindings.LayerOrder(found, ButtonCount) : Bindings.Order(found, ButtonCount); }

    // A row's slot among MouseSettings.AllButtons.
    int RowSlot(int slot) { return buttonRows.ShiftShown ? ButtonCount + slot : slot; }

    string SlotNames(byte[][] all, List<int> slots)
    {
        return Bindings.SlotNames(all, ButtonCount, slots, Bindings.Names(found, ButtonCount), Bindings.LayerNames(found, ButtonCount));
    }

    protected override bool Keepable
    {
        get
        {
            return current.Buttons == null || Bindings.HasLeft(current.Buttons, ButtonCount)
                || stored == null || !Bindings.HasLeft(stored.Buttons, ButtonCount);
        }
    }

    int ButtonCount { get { return state == null || current.Buttons == null ? 0 : Math.Min(state.ButtonCount, current.Buttons.Length); } }

    void Assign(int slot, byte[] binding)
    {
        current.SetButton(slot, binding);
        ButtonsEdited();
    }

    internal void Recorded(Keys keys) { buttonRows.Recorded(keys); }

    // The Bindings view's names of the macros the buttons point to, those read and those not saved yet, by the model's list.
    Dictionary<string, string> MacroNames()
    {
        if (state == null) return null;
        var bodies = new Dictionary<string, byte[]>(state.Macros);
        if (current.Buttons != null)
            foreach (var binding in current.AllButtons.Where(Macros.IsNew)) bodies[Macros.Key(binding)] = Macros.NewBody(binding);
        return bodies.Count == 0 ? null : Macros.Names(bodies, state.SavesMacros ? macroList : null);
    }

    // A binding's macro steps: a new one's, or those read where it points; null for any other binding.
    byte[] MacroBody(byte[] binding)
    {
        byte[] body;
        if (Macros.IsNew(binding)) return Macros.NewBody(binding);
        return Macros.IsMacro(binding) && state != null && state.Macros.TryGetValue(Macros.Key(binding), out body) ? body : null;
    }

    // Unbind reading the factory bindings: the macros view saves nothing meanwhile.
    bool unbinding;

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

    // A slot's binding for the macro numbered (0: any with these steps, as a preset's): where the mouse already holds it (the slot's own
    // pointer first), else the steps with the number, placed at the save.
    byte[] MacroBinding(byte[] body, int slot, int number)
    {
        var saved = state.AllButtons;
        var entries = macroList.Entries();
        Func<byte[], bool> holds = binding => Macros.IsMacro(binding) && SameMacro(binding, body)
            && (number <= 0 || Uses(binding, new MacroList.Entry { Number = number }, entries));
        var pointer = saved == null ? null : slot < saved.Length && holds(saved[slot]) ? saved[slot] : saved.FirstOrDefault(holds);
        return pointer != null ? (byte[])pointer.Clone() : Macros.NewBinding(body, number);
    }

    // A macro edited in the Onboard macros view: the buttons that used it take its new steps, saved with the profile. They're told by
    // the list as it was (the macro's steps before the edit): a new macro typed key by key passes through an existing one's steps (Macro
    // 2 through A, the trace gpromacro), whose buttons stay its.
    void MacroEdited(int number, byte[] before, byte[] after)
    {
        if (state == null || current.Buttons == null) return;
        bool changed = false;
        var entries = macroList.Entries();
        var edited = entries.FirstOrDefault(entry => entry.Number == number);
        if (edited != null && !before.SequenceEqual(after))
        {
            edited.Body = before;
            var all = current.AllButtons;
            for (int slot = 0; slot < all.Length; slot++)
            {
                if (!Uses(all[slot], edited, entries)) continue;
                current.SetButton(slot, MacroBinding(after, slot, number));
                changed = true;
            }
        }
        if (changed) ButtonsEdited(); else SyncButtons();
    }

    // Bind in the Onboard macros view: the buttons as the Bindings view shows them. The left button is off while it's the only Left
    // click, which a save refuses to lose; in the G-Shift layer, the G-Shift button's own row is.
    List<BindPanel.Row> BindRows(byte[] body, bool shift)
    {
        int count = ButtonCount;
        if (count == 0 || !state.Savable) return null;
        var names = shift ? Bindings.LayerNames(found, count) : Bindings.Names(found, count);
        var bindings = shift ? ShownLayer : current.Buttons;
        var macroNames = MacroNames();
        var leftClicks = current.Buttons.Take(count).Count(binding => binding != null && binding.SequenceEqual(Bindings.MouseActions[0].Bytes));
        return SlotOrder(shift).Select(slot =>
        {
            var binding = bindings[slot];
            int actionIndex = Bindings.Find(mouse.Actions, binding);
            bool onlyLeft = !shift && leftClicks == 1 && binding != null && binding.SequenceEqual(Bindings.MouseActions[0].Bytes);
            return new BindPanel.Row
            {
                Slot = shift ? count + slot : slot, Name = names[slot], Off = onlyLeft || shift && Bindings.IsGShift(binding),
                Now = actionIndex >= 0 ? mouse.Actions[actionIndex].Name : Macros.Describe(binding, macroNames)
            };
        }).ToList();
    }

    // The Onboard macros list's line under a macro: the buttons of the running profile that use it, as shown here (not saved yet too),
    // then those of the other profiles read (ReadOtherProfiles), each with its profile.
    string BoundTo(MacroList.Entry macro)
    {
        int count = ButtonCount;
        if (count == 0) return "";
        var entries = macroList.Entries();
        var places = new List<string>();
        var all = current.AllButtons;
        string buttons = SlotNames(all, Enumerable.Range(0, all.Length).Where(slot => Uses(all[slot], macro, entries)).ToList());
        if (buttons != "") places.Add(buttons + (state.Profiles.Length > 1 ? " (" + state.ProfileName(state.Sector) + ")" : ""));
        foreach (var pair in otherProfiles.OrderBy(pair => pair.Key))
        {
            string slots = SlotNames(pair.Value.Buttons, OtherSlots(pair.Value, macro, entries));
            if (slots != "") places.Add(slots + " (" + state.ProfileName(pair.Key) + ")");
        }
        return string.Join("; ", places);
    }

    void OpenMacros(byte[] showBody = null)
    {
        if (state == null || !state.SavesMacros) return;
        macrosButton.On = true;
        macrosButton.Invalidate();
        macrosView.MaxLength = state.SectorSize - 2;
        // A step the G9x family has no like for (the horizontal wheel) leaves the size as macro format 1's: the save refuses it.
        bool pageMacros = state.PageMacros;
        macrosView.StoredLength = macroBody =>
        {
            var stored = pageMacros ? G9xMacros.FromBody(macroBody) : null;
            return stored != null ? stored.Length : macroBody.Length;
        };
        macrosView.ShowStatus(statusText, statusWarn);
        buttonRows.ShiftOff();
        macrosView.Open(showBody);
        CountFree();
        ReadOtherProfiles();
    }

    // The other profiles' buttons and the macros they point to, by sector, read while the Onboard macros view is open; emptied by each
    // read of the mouse.
    class OtherProfile
    {
        public byte[][] Buttons;
        public Dictionary<string, byte[]> Macros;
    }
    readonly Dictionary<int, OtherProfile> otherProfiles = new Dictionary<int, OtherProfile>();
    // The latest batch of those reads, its status while it runs, and the status before it, shown again when the batch ends.
    int readBatch;
    string readingText;
    Action statusBeforeReads;

    // Reads each other profile in its own turn on the work queue, so a change made meanwhile isn't held up; nothing runs or changes on
    // the mouse. Their macros join the list as the running one's do.
    void ReadOtherProfiles()
    {
        if (state == null || !state.SavesMacros) return;
        var deviceState = state;
        var unread = state.Profiles.Where(sector => sector != state.Sector && !otherProfiles.ContainsKey(sector)).ToList();
        if (unread.Count == 0) return;
        // Shown until the latest batch's last read ends, then the status before it again (a save's), unless another took its place.
        int batch = ++readBatch;
        if (readingText == null || statusText != readingText) statusBeforeReads = KeepStatus();
        readingText = "Reading " + string.Join(", ", unread.Select(state.ProfileName)) + "…";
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
            int profileSector = sector;
            byte[][] buttons = null;
            Dictionary<string, byte[]> macros = null;
            RunOnDevice(hidpp => buttons = mouse.ProfileButtons(hidpp, deviceState, profileSector, out macros), () =>
            {
                ended();
                if (state != deviceState || buttons == null) return;
                otherProfiles[profileSector] = new OtherProfile { Buttons = buttons, Macros = macros };
                macroList.AddFound(macros, Bindings.Reached(buttons, deviceState.ButtonCount));
                macrosView.RefreshBind();
            }, message => ended());
        }
    }

    // The slots of another profile whose buttons are the macro.
    List<int> OtherSlots(OtherProfile profile, MacroList.Entry macro, List<MacroList.Entry> entries)
    {
        return Enumerable.Range(0, profile.Buttons.Length).Where(slot =>
        {
            var binding = profile.Buttons[slot];
            byte[] steps;
            var owner = macroList.Owner(entries, binding, Macros.IsMacro(binding) && profile.Macros.TryGetValue(Macros.Key(binding), out steps) ? steps : null);
            return owner != null && owner.Number == macro.Number;
        }).ToList();
    }

    // A button Unbind clears: past count, in the G-Shift layer, unset, so it does what the button does (Bindings.CompleteLayer); else its
    // factory binding, or disabled for a mouse with no default to go back to (no factory profile, nor one its software makes) and a
    // factory binding that isn't a button's (80) or a special function's (90).
    static byte[] Unbound(byte[][] factory, int slot, int count)
    {
        if (slot >= count) return (byte[])Bindings.Unset.Clone();
        return factory != null && slot < factory.Length && (factory[slot][0] == 0x80 || factory[slot][0] == 0x90)
            ? factory[slot] : new byte[] { 0x80, 0x00, 0x00, 0x00 };
    }

    // The bytes free on the mouse for new macros, after the subtitle while the view is open.
    void CountFree()
    {
        var deviceState = state;
        int free = -1;
        RunOnDevice(hidpp => free = mouse.FreeMacroSpace(hidpp, deviceState, mouse.ReadProfile(hidpp, deviceState)).Count, () =>
        {
            if (free >= 0 && macrosView.Visible)
                SubtitleNote("memory", (free * (deviceState.SectorSize - 2)).ToString("N0", CultureInfo.InvariantCulture) + " bytes free");
        }, message => { });
    }

    // The status line's text, for the view, which covers it, to show as it opens.
    string statusText = "";
    bool statusWarn;

    // Macros on a button's dropdown: the model's macros, each with its type, as its submenu (or this menu when picked another way, as
    // the traces do); with none yet, the Onboard macros view opens to make one.
    ToolStripItem[] MacroItems(int row)
    {
        int slot = RowSlot(row);
        if (state == null || !state.SavesMacros || current.Buttons == null) return null;
        var items = new List<ToolStripItem>();
        foreach (var entry in macroList.Entries())
        {
            var body = entry.Body;
            var steps = Macros.Parse(body);
            if (steps == null) continue;
            int number = entry.Number;
            items.Add(new ToolStripMenuItem(entry.Name == "" ? "(no name)" : entry.Name, null, (s, e) => Assign(slot, MacroBinding(body, slot, number)))
                { ShortcutKeyDisplayString = Macros.KindName(steps) });
        }
        return items.Count == 0 ? null : items.ToArray();
    }

    void PickMacro(int slot, Control anchor)
    {
        if (state == null || !state.SavesMacros || current.Buttons == null) return;
        var items = MacroItems(slot);
        if (items == null) { OpenMacros(); return; }
        ShowMacroMenu(items, anchor);
    }

    void ButtonsEdited()
    {
        if (state == null) return;
        buttonEdits++;
        dirty = true;
        Edited();
        RefreshControls();
        ClearStatus();
    }

    void StartSpy()
    {
        if (spying || found.Path == null || !found.Has(0x8110)) return;
        spying = true;
        byte feature = 0;
        RunOnDevice(hidpp => feature = MouseProtocol.StartButtonSpy(hidpp), () =>
        {
            if (!spying || spy != null) return;
            try
            {
                spy = new ButtonSpy(found.Path, found.Index, feature, bits =>
                {
                    if (IsHandleCreated) BeginInvoke((Action)(() => Pressed(bits)));
                });
            }
            catch (IOException) { }
        });
    }

    void StopSpy()
    {
        if (!spying) return;
        spying = false;
        if (spy != null) { spy.Dispose(); spy = null; }
        RunOnDevice(hidpp => { try { MouseProtocol.StopButtonSpy(hidpp); } catch (HidppError) { } });
    }

    internal void Pressed(int bits)
    {
        if (bits == 0) return;
        buttonRows.Pressed = Enumerable.Range(0, 16).First(i => (bits >> i & 1) != 0);
        pressedTimer.Stop();
        pressedTimer.Start();
        SyncButtons();
    }

    public override void Shown()
    {
        // A mouse with nothing live (the G300, G600 and G602) has its unsaved changes only here, so coming back to it keeps them.
        if (state != null && state.SaveOnly && dirty) ClearStatus();
        else base.Shown();
        if (showingButtons) StartSpy();
        var g9xMouse = mouse as G9xMouse;
        if (!Manual && g9xMouse != null && g9xMouse.Pages) follow.Start();
        if (!Manual && found.IsG602 && found.Path != null && g602Buttons == null)
        {
            StartG602Buttons();
            // Unsaved changes aren't read over, but the stage may have changed meanwhile.
            if (dirty) G602Pressed(0);
        }
    }

    // The logo's control goes back to the mouse a second after the light was set last (HidppMouse.SetLight), or when the screen
    // is left or closed. Queued after any send, so it comes after the light; ReleaseLight does nothing when control isn't held.
    void ReleaseSoon(MouseProtocol.State deviceState)
    {
        if (deviceState.LedLogo < 0) return;
        ledRelease.Stop();
        ledRelease.Start();
    }

    void ReleaseLogo()
    {
        if (state == null || state.LedLogo < 0) return;
        RunOnDevice(hidpp => mouse.ReleaseLight(hidpp), null, message => { });
    }

    public override void Hidden()
    {
        stages.EndEdit(true);
        follow.Stop();
        StopG602Buttons();
        ledRelease.Stop();
        ReleaseLogo();
        StopSpy();
        macrosView.Close();
        buttonRows.ShiftOff();
        base.Hidden();
    }

    string InvertKey { get { return "wheel.invert." + found.SettingsKey; } }

    static void Retitle(RowText text, Dropdown dropdown, string title)
    {
        text.Title.Text = title;
        dropdown.AccessibleName = title;
    }

    void ShowPowerOn(int setting, int row, Toggle toggle)
    {
        bool has = state != null && powerOn != null && powerOn.ContainsKey(setting);
        layout.ShowRow(lighting, row, has);
        toggle.Checked = has && StartupEffect.Shown(powerOn, setting, found);
    }

    // Written to the mouse at once: it isn't part of a profile, so Save to mouse has nothing to do with it.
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
        }, message => Refused(name, message));
    }

    // Kept by the mouse at once, like the power-on settings: Save to mouse has nothing to do with it.
    void SetDpiLights(int mode)
    {
        if (loading || state == null) return;
        int led = state.DpiLed;
        LogUserAction("DPI lights " + dpiLights.Items[dpiLights.Index]);
        RunOnDevice(hidpp => MouseProtocol.SetDpiLights(hidpp, led, mode), () => { state.DpiLightMode = mode; RefreshControls(); },
            message => Refused("DPI lights", message));
    }

    void Refused(string name, string message)
    {
        ShowStatus("The mouse didn't take " + name + ": " + message, true);
        RefreshControls();
    }

    void SetInvert(bool on)
    {
        if (state == null) return;
        Settings.Set(InvertKey, on ? "1" : "0");
        LogUserAction(on ? "Invert scrolling" : "Normal scrolling");
        RunOnDevice(hidpp => mouse.SetInvert(hidpp, on), () => { state.Inverted = on; RefreshControls(); });
    }

    internal void Watch()
    {
        if (Settings.Get(InvertKey) != "1") return;
        RunOnDevice(hidpp =>
        {
            try { mouse.SetInvert(hidpp, true); }
            catch (NotSupportedException) { }
            catch (HidppError) { }
            catch (TimeoutException) { }
            catch (RefusedException) { }
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            debounce.Dispose();
            watch.Dispose();
            follow.Dispose();
            StopEditClicks();
            ledRelease.Stop();
            ledRelease.Dispose();
            ReleaseLogo();
            pressedTimer.Dispose();
            if (spy != null) spy.Dispose();
            StopG602Buttons();
        }
        base.Dispose(disposing);
    }

    // The mouse's own buttons: 0x8100 event fn 0 is a new active profile, fn 1 a new DPI stage (MyHUB, docs/research/more-references.md).
    public void Heard(byte feature, int fn)
    {
        if (state == null) return;
        if (LiveOnly && fn == 0 && feature != state.ProfilesFeature) { Reconnected(feature); return; }
        if (state.ProfilesFeature == 0 || feature != state.ProfilesFeature) return;
        if (fn == 0) { Load(); return; }
        if (fn != 1) return;
        int dpi = 0, stage = -1, startedAt = sequence;
        RunOnDevice(hidpp => MouseProtocol.ReadDpiAndStage(hidpp, state, out dpi, out stage), () =>
        {
            if (startedAt != sequence) return;
            Followed(dpi, stage);
        }, message => { });
    }

    // The mouse's DPI buttons moved it to dpi (stage, or -1).
    void Followed(int dpi, int stage)
    {
        if (dpi == 0 || dpiDragged) return;
        foreach (var set in new[] { sent, stored })
            if (set != null) { set.Dpi = dpi; set.Stage = stage; }
        // The mouse runs the stage as saved; one edited here gets its edit sent.
        bool edited = stage >= 0 && stage < state.Stages.Length && current.StageDpi(stage, state.Stages[stage]) != state.Stages[stage];
        current.Stage = stage;
        current.Dpi = edited ? current.StageDpi(stage, dpi) : dpi;
        RefreshControls();
        if (current.Dpi != dpi) Send();
    }

    // A HID++ 1.0 mouse with profile pages (the G9x, G9, G500, G500s, and the G700 and G700s on their cable) sends no event when its buttons change the DPI
    // or the profile: while the screen shows, 0x63 and 0x0F are read every second and followed as an 0x8100 mouse's events are, a
    // profile switched dropping unsaved edits as there. One read at a time, and none after a failed one until the screen shows again.
    void Follow()
    {
        var g9xMouse = mouse as G9xMouse;
        if (g9xMouse == null || state == null || sent == null || dpiDragged || Busy || following) return;
        int dpi = 0, profile = -1, startedAt = sequence;
        following = true;
        RunOnDevice(hidpp => g9xMouse.ReadRunning(hidpp, out dpi, out profile), () =>
        {
            following = false;
            if (startedAt != sequence || state == null) return;
            if (state.Current != null && profile >= 0 && profile != state.Current[0]) { Load(); return; }
            if (dpi != sent.Dpi) Followed(dpi, Array.IndexOf(state.Stages, dpi));
        }, message => { following = false; follow.Stop(); });
    }

    bool following;

    // Listens while the screen shows.
    G602Buttons g602Buttons;

    void StartG602Buttons()
    {
        g602Buttons = new G602Buttons(found.Path, bits => { if (IsHandleCreated) BeginInvoke((Action)(() => G602Pressed(bits))); });
    }

    // A receiver unplugged and back before a scan saw it gone keeps this screen, whose listener has ended.
    public override void SetFound(FoundDevice device)
    {
        base.SetFound(device);
        if (g602Buttons == null || !g602Buttons.Ended || device.Path == null) return;
        StopG602Buttons();
        StartG602Buttons();
    }

    void StopG602Buttons()
    {
        if (g602Buttons != null) g602Buttons.Dispose();
        g602Buttons = null;
    }

    // A G button went down or up: its row lights, and the stage is read, which a DPI button may have changed.
    public void G602Pressed(int bits)
    {
        if (state == null) return;
        if (showingButtons) Pressed(bits);
        var deviceState = state;
        int stage = -1;
        RunOnDevice(hidpp => stage = G602Mouse.LiveStage(hidpp), () =>
        {
            if (state != deviceState || stage == state.Stage || stage >= state.Stages.Length || dpiDragged) return;
            // A stage picked here and not saved yet stays.
            bool pickedHere = current.Stage != stored.Stage;
            state.Stage = stage;
            if (!pickedHere) { Followed(state.Stages[stage], stage); return; }
            stored.Stage = stage;
            stored.Dpi = state.Stages[stage];
        }, message => { });
    }

    // A wireless device sends 0x1D4B (wireless device status) event 0 when it reconnects, after a sleep, and wants its software
    // settings again; Solaar re-applies its settings on it. The index is looked up only then, so the mouse's read sends nothing more.
    void Reconnected(byte feature)
    {
        var kept = KeptLight();
        var deviceState = state;
        RunOnDevice(hidpp =>
        {
            try { if (hidpp.FeatureIndex(0x1D4B) != feature) return; }
            catch (NotSupportedException) { return; }
            Log.Add(DeviceLabel, "found", "woke up (wireless status event)");
            if (kept != null && deviceState.HasLight) mouse.SetLight(hidpp, deviceState, kept);
        }, null, message => { });
    }

    string LightKey { get { return "lighting." + found.SettingsKey; } }

    // A G305 loses its live light when switched off, and a scan remakes its screen: the new one reads the mouse to send it again.
    protected override bool SendsAgain { get { return base.SendsAgain || (LiveOnly && KeptLight() != null); } }

    // A light G-Lite keeps and sends again, the mouse keeping none in its profile: the G305's (0x8070) and a 0x1300 logo's, like the
    // original G502's, which is known before the mouse is read.
    // And a mouse whose lights are 0x8071 (MouseProtocol.SetRgbLight): known from its features before it's read; once read, not one
    // that saves its light in the profile (State.SavesRgbLight).
    bool LiveOnly
    {
        get
        {
            bool saves = state != null && state.SavesRgbLight;
            return found.LightIsLiveOnly || found.IsOriginalG502 || (found.Has(0x8071) && !found.Has(0x8070) && !saves)
                || (state != null && (state.LedLogo >= 0 || (state.Clusters.Count > 0 && !saves)));
        }
    }

    // Formats 6 to 8 keep a rate for the receiver (byte 0) and one for the cable (byte 1), and Bluetooth reads as the cable
    // (State.Wired is Hidpp.Direct): over Bluetooth, which the G305 X SUPERLIGHT has, a rate shown or saved would be the cable's, so
    // none is offered and a save leaves both bytes.
    void NoRateOverBluetooth(MouseProtocol.State read)
    {
        if (found.Link != "Bluetooth" || !MouseProtocol.State.WideFormat(read.Format)) return;
        read.Rates = new int[0];
        read.Rate = 0;
    }

    // Each LED on a mouse that saves its other lights: a profile record has one colour, so it's never saved, but on a G502 X PLUS on its
    // cable (State.SavesEachLed).
    bool EachLedUnsaved(MouseLight light)
    {
        return state != null && state.SavesRgbLight && !state.SavesEachLed && light != null && light.Effect == MouseProtocol.EachLed;
    }

    MouseLight KeptLight()
    {
        var text = Settings.Get(LightKey);
        if (text == "") return null;
        try { return MouseLight.FromText(text); }
        catch (FormatException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
    }

    // A mouse that ignores the profile's lighting: G-Lite keeps it, and it's no change to save.
    void Keep(MouseLight light)
    {
        if (!light.Same(KeptLight())) Settings.Set(LightKey, light.ToText());
        if (stored == null) return;
        stored.Light = light.Clone();
        if (SavedButLight) dirty = false;
        RefreshControls();
    }

    // Everything but the light is as saved: on a mouse whose light is live only, there's nothing to save.
    bool SavedButLight
    {
        get
        {
            return stored != null && current.Dpi == stored.Dpi && current.Stage == stored.Stage && current.Rate == stored.Rate
                && (current.StageDpis == null
                    ? stored.StageDpis == null
                    : stored.StageDpis != null && current.StageDpis.SequenceEqual(stored.StageDpis))
                && current.Sleep == stored.Sleep && current.PowerOff == stored.PowerOff
                && current.LiftOff == stored.LiftOff && current.BunnyHop == stored.BunnyHop
                && current.ShiftStage == stored.ShiftStage && current.ShiftDpi == stored.ShiftDpi && Bindings.Same(current.AllButtons, stored.AllButtons)
                && Bindings.Same(current.AnalogButtons, stored.AnalogButtons) && current.AngleSnapping == stored.AngleSnapping;
        }
    }

    void SendRate(int hz)
    {
        RunOnDevice(hidpp => mouse.SetRate(hidpp, hz), () => Load());
    }

    protected override void HostSoftwareStopped()
    {
        if (hostSoftware == null && (state == null || !state.Host)) return;
        hostSoftware = null;
        Load();
    }

    public override void Load()
    {
        bool afterSave = saving;
        int startedAt = afterSave ? savedSequence : sequence, buttonEditsAtStart = afterSave ? savedButtonEdits : buttonEdits;
        if (startedAt == sequence) debounce.Stop();
        uploadAsked = false;
        ShowStatus("Reading the mouse…");
        MouseProtocol.State read = null;
        List<LogitechSoftware> software = null;
        bool switched = false;
        Dictionary<int, bool?> powerOnRead = null;
        RunOnDevice(hidpp =>
        {
            read = mouse.Read(hidpp);
            NoRateOverBluetooth(read);
            // The G604 lists one for the zone HidppMouse.NoLight leaves out.
            try { if (!found.IsG604) powerOnRead = StartupEffect.Read(hidpp, found); }
            catch (HidppError) { }
            catch (NotSupportedException) { }
            catch (TimeoutException) { }
            if (read.Host)
            {
                switched = LeaveHostMode(hidpp, out software);
                if (switched)
                {
                    read = mouse.Read(hidpp);
                    NoRateOverBluetooth(read);
                }
            }
            runningSector = read.Sector;
            // A light set live and not saved goes with its profile.
            if (state != null && state.Sector != read.Sector) lightSet = false;
            // A mouse that saves its light runs the profile's, which the screen shows: control goes back to it (fn 5 `01 00 00`, as on
            // the keyboards) unless the screen set a light it hasn't saved, read here since sends run on this queue in order. A light
            // G-Lite, or G HUB before the switch back, set before is dropped.
            if (read.SavesRgbLight && !lightSet)
                try { G915Lighting.Release(hidpp); }
                catch (HidppError) { }
        }, () =>
        {
            // Read before a save that has begun since: the read after it follows.
            if (saving && !afterSave) return;
            // Not once a profile switch, a restore or an earlier read ended it.
            bool stillSaving = saving;
            saving = false;
            // Edits a save left unwritten stay while the mouse is off its profiles, and once back on the profile they were for.
            bool keepEdits = editsSector >= 0 && (read.Host || read.Sector == editsSector);
            // Changed while another profile was read: that change was for the one shown, so it's dropped (Send too), and read again.
            // A first save's new profile is the one shown.
            bool sameProfile = state == null || state.Fresh || state.Sector == read.Sector;
            bool changed = startedAt != sequence || buttonEditsAtStart != buttonEdits;
            if (!keepEdits && changed && !sameProfile) { Load(); return; }
            var previous = state;
            state = read;
            if (read.SavesMacros && read.Buttons != null) macroList.AddFound(read.Macros, Bindings.Reached(read.AllButtons, read.ButtonCount));
            // A read after a save, a profile run or a restore: the room left, and the other profiles' buttons, may have changed.
            otherProfiles.Clear();
            if (read.SavesMacros && macrosView.Visible) { CountFree(); ReadOtherProfiles(); }
            powerOn = powerOnRead;
            hostSoftware = software != null && software.Count > 0 ? software : null;
            if (hostSoftware != null) Log.Add(DeviceLabel, "found", "in host mode, run by " + Names(hostSoftware));
            if (switched && !read.Host && Note == null) Note = BackOnboard;
            if (!read.Host) editsSector = -1;
            fix = read.ProfileOk ? null : Backups.List(BackupId).FirstOrDefault(entry => Usable(entry) != null);
            int start = read.Stage >= 0 ? read.Stage
                : read.Profile != null && read.Stages.Length > 0 ? Math.Min(mouse.DefaultStage(read.Profile), read.Stages.Length - 1)
                : -1;
            stored = new MouseSettings
            {
                Dpi = read.Dpi, Rate = read.Rate, Light = read.Light, Stage = start, Sleep = read.Sleep, PowerOff = read.PowerOff,
                ShiftStage = read.ShiftStage, ShiftDpi = read.ShiftDpi, LiftOff = read.LiftOff, BunnyHop = read.BunnyHop,
                StageDpis = read.Stages.Length > 0 ? (int[])read.Stages.Clone() : null,
                Buttons = Bindings.Copy(read.Buttons), ShiftButtons = Bindings.Copy(read.ShiftButtons),
                ShiftWheelAt = read.ShiftButtons != null && Bindings.WheelAt(found) == read.ButtonCount && read.ShiftButtons.Length >= read.ButtonCount + 2
                    ? read.ButtonCount : -1,
                AnalogButtons = MouseProtocol.SavedAnalogButtons(read), AngleSnapping = read.SavedAngleSnapping ?? read.AngleSnapping
            };
            // Stage edits made during the read were for the stages it had.
            if (!keepEdits && previous != null && previous.Stages.Length != read.Stages.Length)
            {
                current.StageDpis = stored.StageDpis == null ? null : (int[])stored.StageDpis.Clone();
                current.ShiftStage = stored.ShiftStage;
                current.ShiftDpi = stored.ShiftDpi;
            }
            var kept = LiveOnly && read.HasLight ? KeptLight() : null;
            if (kept != null) stored.Light = kept.Clone();
            if (stillSaving && changed && !keepEdits)
            {
                // The stage read is the one picked since, already sent.
                stored.Dpi = savedSettings.Dpi;
                stored.Stage = savedSettings.Stage;
                // The buttons not changed since are as read: a new macro is where the save put it.
                var buttonsAtStart = savedSettings.AllButtons;
                var shown = current.AllButtons;
                var saved = stored.AllButtons;
                if (shown != null && saved != null && shown.Length == saved.Length && shown.Length == buttonsAtStart.Length)
                    for (int slot = 0; slot < shown.Length; slot++)
                        if (shown[slot].SequenceEqual(buttonsAtStart[slot])) current.SetButton(slot, (byte[])saved[slot].Clone());
                dirty = !SavedButLight || !(LiveOnly || EachLedUnsaved(current.Light));
                // The save's reload put the profile's light back.
                if (kept != null && sent != null) { sent.Light = read.Light; Send(true); }
            }
            if (!changed && !keepEdits)
            {
                current.Dpi = read.Dpi;
                current.Rate = read.Rate;
                current.Stage = start;
                current.StageDpis = read.Stages.Length > 0 ? (int[])read.Stages.Clone() : null;
                current.Sleep = read.Sleep;
                current.PowerOff = read.PowerOff;
                current.LiftOff = read.LiftOff;
                current.BunnyHop = read.BunnyHop;
                current.ShiftStage = read.ShiftStage;
                current.ShiftDpi = read.ShiftDpi;
                current.Buttons = Bindings.Copy(read.Buttons);
                current.ShiftButtons = Bindings.Copy(read.ShiftButtons);
                current.ShiftWheelAt = stored.ShiftWheelAt;
                current.AnalogButtons = Bindings.Copy(read.AnalogButtons);
                current.AngleSnapping = read.AngleSnapping;
                buttonRows.Recording = -1;
                if (!lightSet || current.Light == null)
                {
                    // Each LED just saved keeps its single colour and period, for the preset or Undo comparing the text.
                    if (read.Light == null || read.Light.Effect != MouseProtocol.EachLed || !read.Light.Same(current.Light))
                        current.Light = read.Light == null ? null : read.Light.Clone();
                    current.LightPicked = false;
                }
                if (!lightSet) dirty = false;
                // Clicks and angle snapping set live but not saved (by G-Lite before a reconnect, or by G HUB) show as a change to save.
                if (!Bindings.Same(current.AnalogButtons, stored.AnalogButtons) || current.AngleSnapping != stored.AngleSnapping) dirty = true;
                if (kept != null) current.Light = kept;
                // G-Lite kept this mouse's light itself (a format 4 one until 0.1.3, a format 6 to 8 one until 0.1.8); now the profile
                // keeps it, so the kept one comes back once, unsaved. Not while the profile can't be saved: the key would go with
                // nothing left to keep the light.
                var unsaved = read.SavesRgbLight && read.Savable ? KeptLight() : null;
                if (unsaved != null)
                {
                    Settings.Remove(LightKey);
                    current.Light = unsaved;
                    dirty = true;
                }
                if (EachLedUnsaved(current.Light)) dirty = !SavedButLight;
                sent = new MouseSettings
                {
                    Dpi = read.Dpi, Stage = start,
                    Light = lightSet && current.Light != null ? current.Light.Clone() : read.Light, LightPicked = current.LightPicked,
                    AnalogButtons = Bindings.Copy(read.AnalogButtons), AngleSnapping = read.AngleSnapping
                };
                if (kept != null || unsaved != null) Send(unsaved == null);
            }
            RefreshControls();
            Loaded();
        }, message =>
        {
            if (afterSave) saving = false;
            ShowFailed(message);
        });
    }
}
