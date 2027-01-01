using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// The headset from the side, centred: the headband, its slider and the yoke over a round cup with a ring on it. Its battery shows
// under the device's name, so the picture doesn't repeat it. On a headset with lights, the ring shows the light the rows set (Breathe
// at its brightest, Cycle at red), else it's unlit.
class HeadsetPicture : DrawnControl
{
    public bool HasLights;
    public MouseLight Light;

    public HeadsetPicture()
    {
        Cursor = Cursors.Default;
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Headset";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        float height = Height - 16 * DpiScale, top = 8 * DpiScale, middle = Width / 2f;
        float radius = height * 0.26f, cupY = top + height - radius;
        float bandW = height * 0.3f, sliderW = height * 0.36f, stemW = height * 0.05f;
        Ui.Fill(graphics, new RectangleF(middle - bandW / 2, top, bandW, height * 0.42f), bandW * 0.25f, Theme.KeyOff, Theme.Border);
        Ui.Fill(graphics, new RectangleF(middle - stemW / 2, top + height * 0.45f, stemW, height * 0.05f), 0, Theme.KeyOff, Theme.Border);
        Ui.Fill(graphics, new RectangleF(middle - sliderW / 2, top + height * 0.38f, sliderW, height * 0.09f), height * 0.02f,
            Theme.KeyOff, Theme.Border);
        float yoke = radius * 1.14f;
        using (var pen = new Pen(Theme.KeyOff, height * 0.035f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            graphics.DrawArc(pen, middle - yoke, cupY - yoke, 2 * yoke, 2 * yoke, 180, 180);
            // Down the sides, then in to the cup's pivots.
            float pivotY = cupY + radius * 0.12f;
            foreach (int side in new[] { -1, 1 })
                graphics.DrawLines(pen, new[]
                {
                    new PointF(middle + side * yoke, cupY), new PointF(middle + side * yoke, pivotY), new PointF(middle + side * radius * 0.9f, pivotY)
                });
        }
        Ui.Fill(graphics, new RectangleF(middle - radius, cupY - radius, 2 * radius, 2 * radius), radius, Theme.KeyOff, Theme.Border);
        float ring = radius * 0.5f;
        var lit = HasLights ? Shown(Light) : Theme.KeyOff;
        using (var pen = new Pen(lit == Theme.KeyOff ? Theme.Border : lit, height * 0.025f))
            graphics.DrawEllipse(pen, middle - ring, cupY - ring, 2 * ring, 2 * ring);
    }

    // At its level over an unlit cup, as ZonesPage draws a zone.
    static Color Shown(MouseLight light)
    {
        if (light == null) return Theme.KeyOff;
        var color = ZoneLighting.ColorAt(light, 0, light.Effect == 0x0A ? light.Period / 2000.0 : 0);
        int max = Math.Max(color.R, Math.Max(color.G, color.B));
        return max == 0 ? Theme.KeyOff
            : Ui.Mix(Theme.KeyOff, Color.FromArgb(color.R * 255 / max, color.G * 255 / max, color.B * 255 / max), max / 255.0);
    }
}

// The Sound section's Test sidetone row (HeadsetPage, ProX2Page, G735Page): the headset's microphone opened until Stop, or until the
// screen is left, since a headset may play its sidetone only while an app uses the microphone, as the PRO X Wireless does.
class SidetoneTest : IDisposable
{
    public readonly int Row;
    readonly RowText text;
    readonly FlatButton button;
    readonly Timer testing = new Timer { Interval = 100 };
    readonly string headsetName;
    readonly Action<string, bool> showStatus;
    readonly Action stopped;
    MicrophoneCapture microphone;

    // whenStopped: called once the test ends, to show the screen's status again.
    public SidetoneTest(RowLayout rows, RoundedBox box, string microphoneName, Action<string, bool> show, Action whenStopped)
    {
        headsetName = microphoneName;
        showStatus = show;
        stopped = whenStopped;
        Row = rows.Row(box);
        text = Rows.Row(box, Row, "Test sidetone", "");
        button = Rows.Button(box, Row, "Test", "Test sidetone");
        button.Click += (s, e) => { if (microphone == null) Start(); else Stop(); };
        testing.Tick += (s, e) => { if (microphone != null) microphone.RequeueBuffers(); };
    }

    public bool Running { get { return microphone != null; } }

    public void Enable(bool on)
    {
        text.Enable(on);
        button.Enabled = on;
    }

    void Start()
    {
        int microphoneIndex = MicrophoneCapture.Find(headsetName);
        if (microphoneIndex < 0) { showStatus("Couldn't find the headset's microphone in Windows", true); return; }
        try { microphone = new MicrophoneCapture(microphoneIndex); }
        catch (Exception ex) { showStatus(ex.Message, true); return; }
        testing.Start();
        button.Text = "Stop";
        button.Style = ButtonStyle.Primary;
        button.Invalidate();
        showStatus("Talk now. You hear yourself at the sidetone level.", false);
    }

    public void Stop()
    {
        if (microphone == null) return;
        testing.Stop();
        microphone.Dispose();
        microphone = null;
        button.Text = "Test";
        button.Style = ButtonStyle.Normal;
        button.Invalidate();
        stopped();
    }

    public void Dispose()
    {
        Stop();
        testing.Dispose();
    }
}

class HeadsetPage : DevicePage
{
    HeadsetSettings current = new HeadsetSettings(), stored, sent;
    HeadsetProtocol.State state;
    bool loading, dirty;
    int sequence;
    int[] offMinutes = HeadsetProtocol.OffMinutes;
    readonly Timer debounce = new Timer { Interval = 120 };

    internal override bool Busy { get { return debounce.Enabled; } }

    readonly HeadsetPicture picture;
    readonly Slider sidetone;
    readonly Label sideValue;
    readonly SidetoneTest sidetoneTest;
    readonly FlatButton flatButton;
    readonly Dropdown offBox, effects;
    // The G733's lights apart: which the rows set, 0 both, 1 top, 2 bottom (ZoneOf).
    readonly SegmentedPicker lightPick;
    int lightTarget;
    // PickApart went to Top, not the user.
    bool wentToTop;
    // Sound, Lighting, Power and the equalizer (experimental), in design units; rows the headset doesn't have go once it's read.
    // Lighting and the equalizer show only once read; the equalizer has a row for each band up to MaxBands, those past the headset's
    // count left out.
    readonly RowLayout rows;
    readonly RoundedBox sound, lighting, power, equalizer;
    readonly int sideRow, lightRow, colorRow, startupRow;
    readonly RowText sideText, offText, effectText, colorText, brightText, speedText;
    readonly ColorRow colors;
    readonly Slider bright, speed;
    readonly Label brightValue, speedValue;
    readonly Toggle startupToggle;
    // The effects listed are those every zone lists.
    readonly List<byte> shownEffects = new List<byte>();
    // Each zone's light last sent with persistence 1, kept over a power cycle; a slider dragged sends 0 (live only), then these once
    // let go. Device queue only.
    MouseLight[] keptLights;
    const int PictureHeight = 168, NotePadding = 14, MaxBands = 15;
    // The bands last written to the EEPROM too (persistence 1, or 2 on a StoredOnly headset); a drag writes RAM only, or nothing,
    // then these once let go. Device queue only.
    int[] keptBands;
    readonly int[] bandRows = new int[MaxBands];
    readonly RowText[] bandTexts = new RowText[MaxBands];
    readonly Slider[] bandSliders = new Slider[MaxBands];
    readonly Label[] bandValues = new Label[MaxBands];

    public HeadsetPage(FoundDevice found, Hidpp fake)
        : base(found, fake, found.ShortName, "headset", "profile." + found.SettingsKey + ".")
    {
        debounce.Tick += (s, e) => { debounce.Stop(); Send(); };

        // The picture stays above the rows, which scroll under it.
        picture = Ui.Add(this, new HeadsetPicture(), 20, BodyTop, Rows.Width, PictureHeight);
        var sheet = UseBody(BodyTop + PictureHeight + PictureGap).Sheet;
        rows = new RowLayout(sheet);

        Label heading;
        sound = rows.Section("Sound", out heading);
        sideRow = rows.Row(sound);
        sideText = Rows.Row(sound, sideRow, "Sidetone", "");
        sidetone = Rows.Slider(sound, sideRow, "Sidetone", out sideValue);
        sidetone.Changed += (s, e) => { current.Sidetone = sidetone.Value; Changed(false); };
        sidetoneTest = new SidetoneTest(rows, sound, found.ShortName, (text, warn) => ShowStatus(text, warn), ClearStatus);

        lighting = rows.Section("Lighting", out heading);
        lightRow = rows.Row(lighting);
        Rows.Row(lighting, lightRow, "Light", "");
        lightPick = Rows.Picker(lighting, lightRow, "Light", new[] { "Both", "Top", "Bottom" });
        lightPick.Picked += index => { lightTarget = Math.Max(0, index); wentToTop = false; RefreshControls(); };
        int effectRow = rows.Row(lighting);
        effectText = Rows.Row(lighting, effectRow, "Effect", "");
        effects = Rows.Dropdown(lighting, effectRow, "Effect");
        effects.Picked += index =>
        {
            byte id = shownEffects[index];
            var info = MouseProtocol.EffectById(id);
            EditLight(edited =>
            {
                edited.Effect = id;
                if (info.Speed && (edited.Period < info.MinPeriod || edited.Period > info.MaxPeriod)) edited.Period = info.DefaultPeriod;
            }, true);
        };
        colorRow = rows.Row(lighting);
        colorText = Rows.Row(lighting, colorRow, "Color", "");
        colors = new ColorRow(lighting, Rows.Width - Rows.Inset - ColorRow.Widest, colorRow + (Ui.RowHeight - ColorRow.Size) / 2, true);
        colors.Picked += color => EditLight(edited => edited.Color = color, true);
        int brightRow = rows.Row(lighting);
        brightText = Rows.Row(lighting, brightRow, "Brightness", "");
        bright = Rows.Slider(lighting, brightRow, "Brightness", out brightValue);
        bright.Changed += (s, e) => { int level = Math.Max(1, bright.Value); EditLight(edited => edited.Bright = level, false); };
        bright.Released += (s, e) => { if (state != null) { debounce.Stop(); Send(); } };
        int speedRow = rows.Row(lighting);
        speedText = Rows.Row(lighting, speedRow, "Speed", "");
        speed = Rows.Slider(lighting, speedRow, "Speed", out speedValue);
        speed.Changed += (s, e) =>
        {
            var shown = Displayed();
            var info = shown == null ? null : MouseProtocol.EffectById(shown.Effect);
            if (info == null || !info.Speed) return;
            int period = SpeedScale.Period(speed.Value, info.MinPeriod, info.MaxPeriod);
            EditLight(edited => edited.Period = period, false);
        };
        speed.Released += (s, e) => { if (state != null) { debounce.Stop(); Send(); } };
        startupRow = rows.Row(lighting);
        Rows.Row(lighting, startupRow, "Startup effect", "");
        startupToggle = Rows.Toggle(lighting, startupRow, "Startup effect");
        startupToggle.Changed += () => SetStartup(startupToggle.Checked);

        power = rows.Section("Power", out heading);
        int offRow = rows.Row(power);
        offText = Rows.Row(power, offRow, "Turn off after", "");
        offBox = Rows.Dropdown(power, offRow, "Turn off after");
        offBox.Picked += i => { current.AutoOffMinutes = offMinutes[i]; Changed(true); };

        equalizer = rows.Section("Equalizer", out heading);
        string note = "Experimental. The headset stores these bands, but it hasn't been heard to play them yet. "
            + "Changes are sent to the headset right away.";
        int noteRow = rows.Row(equalizer, Rows.NoteHeight(note) + 2 * NotePadding);
        Rows.Note(equalizer, noteRow + NotePadding, note);
        for (int i = 0; i < MaxBands; i++)
        {
            int band = i;
            bandRows[i] = rows.Row(equalizer);
            bandTexts[i] = Rows.Row(equalizer, bandRows[i], "", "");
            bandSliders[i] = Rows.Slider(equalizer, bandRows[i], "Band " + (i + 1), out bandValues[i]);
            bandSliders[i].Step = 1;
            bandSliders[i].Changed += (s, e) =>
            {
                if (loading || current.Bands == null || band >= current.Bands.Length) return;
                current.Bands[band] = bandSliders[band].Value - state.Range;
                Changed(false);
            };
            bandSliders[i].Released += (s, e) => { if (state != null) { debounce.Stop(); Send(); } };
        }
        int flatRow = rows.Row(equalizer);
        Rows.Row(equalizer, flatRow, "Flat", "Every band to 0 dB");
        flatButton = Rows.Button(equalizer, flatRow, "Flat", "Set every band to 0 dB");
        flatButton.Click += (s, e) =>
        {
            if (current.Bands == null) return;
            current.Bands = new int[current.Bands.Length];
            Changed(true);
        };

        RefreshControls();
    }

    MouseLight LightOf(int zone)
    {
        return zone < 0 || current.Lights == null || zone >= current.Lights.Length ? null : current.Lights[zone];
    }

    // The G733's zone for a pick, by its location (its report, g733-control: FF 01 the strips, FF 02 the logo; G HUB names them top and
    // bottom), or -1 for both and on other headsets.
    int ZoneOf(int target)
    {
        if (target == 0 || state == null || state.Zones == null || !found.IsG733 || state.Zones.Count != 2) return -1;
        return state.Zones.FindIndex(zone => zone[ZoneLighting.Place] == (0xFF00 | target));
    }

    // Both shows the first zone's light and gives it to the other at the next edit, so lights read or applied apart go to Top, and
    // back to Both once they're the same. Both picked by the user stays.
    void PickApart()
    {
        bool apart = ZoneOf(1) >= 0 && ZoneOf(2) >= 0 && !HeadsetSettings.SameLights(new[] { LightOf(0) }, new[] { LightOf(1) });
        if (apart && lightTarget == 0) { lightTarget = 1; wentToTop = true; }
        else if (!apart && wentToTop) { lightTarget = 0; wentToTop = false; }
    }

    // The picked zone's light, or the first zone's, which an edit gives every zone.
    MouseLight Displayed() { return LightOf(Math.Max(0, ZoneOf(lightTarget))); }

    // A zone that doesn't list the effect keeps its light.
    void EditLight(Action<MouseLight> change, bool now)
    {
        if (loading || state == null || state.Zones == null) return;
        if (current.Lights == null) current.Lights = new MouseLight[state.Zones.Count];
        var edited = (Displayed() ?? new MouseLight()).Clone();
        change(edited);
        int only = ZoneOf(lightTarget);
        for (int zone = 0; zone < state.Zones.Count; zone++)
            if ((only < 0 || zone == only) && state.Zones[zone].ContainsKey(edited.Effect)) current.Lights[zone] = edited.Clone();
        Changed(now);
    }

    // Written to the headset at once, like the zones screen's.
    void SetStartup(bool on)
    {
        var read = state;
        if (loading || read == null || read.PowerOn == null || !read.PowerOn.ContainsKey(StartupEffect.Effect)
            || StartupEffect.Shown(read.PowerOn, StartupEffect.Effect, found) == on) return;
        LogUserAction("Startup effect " + (on ? "on" : "off"));
        bool readable = read.PowerOn[StartupEffect.Effect] != null;
        RunOnDevice(hidpp => StartupEffect.Set(hidpp, found, StartupEffect.Effect, on, readable), () =>
        {
            StartupEffect.Remember(StartupEffect.Effect, found, on);
            if (read.PowerOn[StartupEffect.Effect] != null) read.PowerOn[StartupEffect.Effect] = on;
            RefreshControls();
        }, message =>
        {
            ShowStatus("The headset didn't take Startup effect: " + message, true);
            RefreshControls();
        });
    }

    static string OffText(int minutes) { return minutes == 0 ? "Never" : minutes + " min"; }

    internal static string FrequencyText(int hertz)
    {
        return hertz >= 1000 ? (hertz / 1000.0).ToString("0.##", CultureInfo.InvariantCulture) + " kHz" : hertz + " Hz";
    }

    internal static string RangeText(int hertz)
    {
        return hertz < 50 ? "Deep bass" : hertz < 200 ? "Bass" : hertz < 400 ? "Low mids" : hertz < 1500 ? "Mids"
            : hertz < 3000 ? "Upper mids" : hertz < 6000 ? "Presence" : hertz < 12000 ? "Treble" : "Air";
    }

    public override void Hidden() { sidetoneTest.Stop(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) sidetoneTest.Dispose();
        base.Dispose(disposing);
    }

    public override void Restyle() { RefreshControls(); }

    protected override bool Unsaved { get { return dirty; } }

    protected override string Current() { return current.ToText(); }

    // A preset saved without lights matches whatever they run, and one with lights matches what reads back as their bytes: a dimmed
    // Static reads back with its colour rounded (FF2020 at 40% as FF1E1E).
    protected override bool Matches(string text)
    {
        var shown = current.Clone();
        var preset = HeadsetSettings.FromText(text);
        if (preset.Lights == null || HeadsetSettings.SameLights(preset.Lights, shown.Lights)) shown.Lights = preset.Lights;
        // Saved before G-Lite offered this headset's auto-off.
        if (preset.AutoOffMinutes < 0) shown.AutoOffMinutes = preset.AutoOffMinutes;
        return shown.ToText() == text;
    }

    // A preset's bands count only on a headset with as many; otherwise the bands stay as they are.
    protected override void ApplyPreset(string text)
    {
        var settings = HeadsetSettings.FromText(text);
        settings.Sidetone = Math.Max(0, Math.Min(100, settings.Sidetone));
        if (settings.AutoOffMinutes < 0) settings.AutoOffMinutes = current.AutoOffMinutes;
        int range = state != null ? state.Range : 0;
        if (settings.Bands == null || current.Bands == null || settings.Bands.Length != current.Bands.Length)
            settings.Bands = current.Bands == null ? null : (int[])current.Bands.Clone();
        else settings.Bands = settings.Bands.Select(band => Math.Max(-range, Math.Min(range, band))).ToArray();
        // Lights count the same way, each zone's only with an effect it lists.
        if (settings.Lights == null || current.Lights == null || settings.Lights.Length != current.Lights.Length)
            settings.Lights = current.Clone().Lights;
        else
            for (int zone = 0; zone < settings.Lights.Length; zone++)
                if (settings.Lights[zone] == null || !state.Zones[zone].ContainsKey(settings.Lights[zone].Effect))
                    settings.Lights[zone] = current.Lights[zone] == null ? null : current.Lights[zone].Clone();
        current = settings;
        PickApart();
        Changed(true);
    }

    protected override void Revert()
    {
        if (stored == null) return;
        var edited = current;
        current = stored.Clone();
        // A zone the headset didn't say it ran can't go back: it shows what was last sent.
        if (current.Lights != null && edited.Lights != null && edited.Lights.Length == current.Lights.Length)
            for (int zone = 0; zone < current.Lights.Length; zone++)
                if (current.Lights[zone] == null) current.Lights[zone] = edited.Lights[zone];
        PickApart();
        Changed(true);
        dirty = false;
        ClearStatus();
    }

    void RefreshControls()
    {
        loading = true;
        bool ready = state != null, hasSide = ready && state.HasSidetone, hasOff = ready && state.HasOff,
            hasBands = ready && state.Frequencies != null && current.Bands != null;
        int bandCount = hasBands ? Math.Min(MaxBands, state.Frequencies.Length) : 0;
        // Before the headset is read every row shows but the equalizer's, whose bands it says.
        rows.ShowRow(sound, sideRow, !ready || hasSide);
        rows.ShowRow(sound, sidetoneTest.Row, !ready || hasSide);
        bool hasLights = ready && state.Zones != null;
        rows.ShowSection(lighting, hasLights);
        bool hasStartup = hasLights && state.PowerOn != null && state.PowerOn.ContainsKey(StartupEffect.Effect);
        rows.ShowRow(lighting, startupRow, hasStartup);
        rows.ShowRow(lighting, lightRow, hasLights && ZoneOf(1) >= 0 && ZoneOf(2) >= 0);
        lightPick.Index = lightTarget;
        lightPick.Invalidate();
        rows.ShowSection(power, !ready || hasOff);
        rows.ShowSection(equalizer, hasBands);
        for (int i = 0; i < MaxBands; i++) rows.ShowRow(equalizer, bandRows[i], i < bandCount);
        FitBody(rows.Place(Scaled, true));

        sideText.Enable(hasSide);
        sidetone.Enabled = hasSide;
        sidetone.Value = current.Sidetone;
        sideValue.Text = hasSide ? current.Sidetone + "%" : "";
        sidetone.Invalidate();
        sidetoneTest.Enable(hasSide);
        offMinutes = current.AutoOffMinutes >= 0 && !HeadsetProtocol.OffMinutes.Contains(current.AutoOffMinutes)
            ? HeadsetProtocol.OffMinutes.Concat(new[] { current.AutoOffMinutes }).OrderBy(minutes => minutes).ToArray()
            : HeadsetProtocol.OffMinutes;
        offBox.Items.Clear();
        offBox.Items.AddRange(offMinutes.Select(OffText));
        offBox.Index = hasOff ? Array.IndexOf(offMinutes, current.AutoOffMinutes) : -1;
        offBox.Enabled = hasOff;
        offBox.Invalidate();
        offText.Enable(hasOff);
        for (int i = 0; i < bandCount; i++)
        {
            int hertz = state.Frequencies[i], band = current.Bands[i];
            bandTexts[i].Title.Text = FrequencyText(hertz);
            bandTexts[i].Hint.Text = RangeText(hertz);
            bandSliders[i].AccessibleName = FrequencyText(hertz);
            bandSliders[i].Max = 2 * state.Range;
            if (!bandSliders[i].Dragging) bandSliders[i].Value = band + state.Range;
            bandValues[i].Text = (band > 0 ? "+" : "") + band + " dB";
            bandSliders[i].Invalidate();
        }
        flatButton.Enabled = hasBands && current.Bands.Any(band => band != 0);
        if (hasLights) RefreshLights(hasStartup);
        picture.HasLights = hasLights;
        picture.Light = Displayed();
        picture.Invalidate();
        loading = false;
    }

    void RefreshLights(bool hasStartup)
    {
        var offered = state.Zones;
        shownEffects.Clear();
        shownEffects.AddRange(MouseProtocol.Effects.Select(info => info.Id).Where(id => offered.All(zone => zone.ContainsKey(id))));
        var displayed = Displayed();
        var effect = displayed == null ? null : MouseProtocol.EffectById(displayed.Effect);
        effects.Items.Clear();
        effects.Items.AddRange(shownEffects.Select(id => MouseProtocol.EffectById(id).Name));
        effects.Index = displayed == null ? -1 : shownEffects.IndexOf(displayed.Effect);
        effects.Invalidate();
        effectText.Hint.Text = effects.Index < 0 ? "The headset's own lighting, until you pick one" : "";
        bool known = effect != null, hasColor = known && effect.Color, hasSpeed = known && effect.Speed,
            hasBrightness = known && displayed.Effect != 0x00;
        colorText.Enable(hasColor);
        colors.RefreshControls(known ? displayed.Color : 0xFFFFFF, hasColor);
        brightText.Enable(hasBrightness);
        bright.Enabled = hasBrightness;
        if (!bright.Dragging) bright.Value = known ? displayed.Bright : 100;
        brightValue.Text = hasBrightness ? Math.Max(1, bright.Value) + "%" : "";
        bright.Invalidate();
        speedText.Enable(hasSpeed);
        speed.Enabled = hasSpeed;
        if (hasSpeed && !speed.Dragging) speed.Value = SpeedScale.Percent(displayed.Period, effect.MinPeriod, effect.MaxPeriod);
        speedValue.Text = hasSpeed ? speed.Value + "%" : "";
        speed.Invalidate();
        startupToggle.Checked = hasStartup && StartupEffect.Shown(state.PowerOn, StartupEffect.Effect, found);
        startupToggle.Invalidate();
    }

    void Changed(bool now)
    {
        if (loading || state == null) return;
        dirty = true;
        sequence++;
        Edited();
        RefreshControls();
        ClearStatus();
        // While a slider moves, sent at most every 120 ms rather than once it stops: restarting the timer on each move sent nothing
        // during a drag.
        if (now) { debounce.Stop(); Send(); }
        else if (!debounce.Enabled) debounce.Start();
    }

    bool Unanswered { get { return !state.HasSidetone && !state.HasOff && state.Millivolts == 0; } }

    protected override void ClearStatus()
    {
        if (sidetoneTest != null && sidetoneTest.Running) return;
        if (state != null && Unanswered)
        {
            ShowStatus("The headset didn't answer. Is it on?", true, Load, "Try again");
            return;
        }
        ShowStatus(state == null ? "" : dirty ? "Applied to the headset" : "Matches the headset");
    }

    void Send()
    {
        var want = current.Clone();
        var deviceState = state;
        bool held = bandSliders.Any(slider => slider.Dragging), lightHeld = bright.Dragging || speed.Dragging;
        int startedAt = ++sequence;
        RunOnDevice(hidpp =>
        {
            if (startedAt != sequence) return;
            if (deviceState.HasSidetone && (sent == null || want.Sidetone != sent.Sidetone))
                HeadsetProtocol.SetSidetone(hidpp, want.Sidetone);
            if (deviceState.HasOff && want.AutoOffMinutes >= 0 && (sent == null || want.AutoOffMinutes != sent.AutoOffMinutes))
                HeadsetProtocol.SetOff(hidpp, want.AutoOffMinutes);
            if (deviceState.Frequencies != null && want.Bands != null
                && (sent == null || !want.SameBands(sent) || !held && (keptBands == null || !want.Bands.SequenceEqual(keptBands))))
            {
                HeadsetProtocol.SetEqualizer(hidpp, deviceState, want.Bands, !held);
                if (!held) keptBands = (int[])want.Bands.Clone();
            }
            if (deviceState.Zones != null && want.Lights != null)
                for (int zone = 0; zone < want.Lights.Length && zone < deviceState.Zones.Count; zone++)
                {
                    var light = want.Lights[zone];
                    if (light == null) continue;
                    bool changed = sent == null || sent.Lights == null || !light.Same(sent.Lights[zone]);
                    bool unkept = !lightHeld && (keptLights == null || !light.Same(keptLights[zone]));
                    if (!changed && !unkept) continue;
                    HeadsetProtocol.SetLight(hidpp, deviceState, zone, light, !lightHeld);
                    if (!lightHeld && keptLights != null) keptLights[zone] = light.Clone();
                }
            sent = want;
        }, () => { if (startedAt == sequence) ClearStatus(); });
    }

    public override void Load()
    {
        debounce.Stop();
        ShowStatus("Reading the headset…");
        awaitingAnswer = true;
        HeadsetProtocol.State read = null;
        int startedAt = sequence;
        bool autoOff = Demo || found.HasAutoOff;
        var previous = state;
        RunOnDevice(hidpp =>
        {
            read = HeadsetProtocol.Read(hidpp, found, autoOff);
            // What the equalizer refused stays known after a reload, sparing a refused write each time.
            if (previous != null) { read.StoredOnly = previous.StoredOnly; read.RefusedDrag = previous.RefusedDrag; }
            keptBands = read.Set.Bands == null ? null : (int[])read.Set.Bands.Clone();
            keptLights = read.Set.Lights == null ? null : read.Set.Clone().Lights;
        }, () =>
        {
            state = read;
            awaitingAnswer = Unanswered;
            stored = read.Set.Clone();
            if (startedAt == sequence)
            {
                current = read.Set.Clone();
                sent = read.Set.Clone();
                dirty = false;
                PickApart();
            }
            RefreshControls();
            Loaded();
        });
    }
}
