using System;
using System.Linq;
using System.Windows.Forms;

// The G735 through its dongle (G735Protocol over G735Dongle): sidetone, live lighting and Turn off after, each shown once the headset
// answered for it. The light isn't stored in the headset: G-Lite sends it again when the headset is back, and gives control back at quit.
class G735Page : CenturionPage<G735Settings, G735State>
{
    static readonly string[] EffectNames = { "Headset's own", "Static", "Off" };
    int[] sleepMinutes = ProX2Protocol.SleepMinutes;
    readonly RoundedBox sound, lighting, power;
    readonly RowText sideText, effectText, sleepText;
    readonly RowText[] colorTexts = new RowText[G735Light.Zones];
    readonly ColorRow[] colors = new ColorRow[G735Light.Zones];
    readonly Slider sidetone;
    readonly Label sideValue;
    readonly SidetoneTest sidetoneTest;
    readonly Dropdown effects, sleep;
    // The light the headset last took, null while it runs its own. Read and written on the device's queue; ReopensWhenFound only reads it.
    volatile G735Light shownLight;
    volatile bool connectionLost;

    public G735Page(FoundDevice found, Hidpp fake)
        : base(found, fake, "The headset's settings read in a way G-Lite doesn't know yet. A report helps.", "Reading the headset…")
    {
        Label heading;
        sound = rows.Section("Sound", out heading);
        sidetone = AddBand(sound, "Sidetone", 100, value => { current.Sidetone = value; return true; }, out sideText, out sideValue);
        sideText.Title.Text = "Sidetone";
        sidetoneTest = new SidetoneTest(rows, sound, found.ShortName, (text, warn) => ShowStatus(text, warn), ClearStatus);

        lighting = rows.Section("Lighting", out heading);
        int effectRow = rows.Row(lighting);
        effectText = Rows.Row(lighting, effectRow, "Effect", "");
        effects = Rows.Dropdown(lighting, effectRow, "Effect");
        effects.Items.AddRange(EffectNames);
        effects.Picked += index =>
        {
            if (loading || state == null) return;
            if (index == 0) current.Light = null;
            else
            {
                current.Light = current.Light == null ? new G735Light() : current.Light.Clone();
                current.Light.Off = index == 2;
            }
            Changed(true);
        };
        // Which zone is where isn't known.
        for (int i = 0; i < G735Light.Zones; i++)
        {
            int zone = i, colorRow = rows.Row(lighting);
            colorTexts[i] = Rows.Row(lighting, colorRow, "Zone " + (i + 1), "");
            colors[i] = new ColorRow(lighting, Rows.Width - Rows.Inset - ColorRow.Widest, colorRow + (Ui.RowHeight - ColorRow.Size) / 2, true,
                "zone " + (i + 1) + " color");
            colors[i].Picked += color =>
            {
                if (loading || state == null || current.Light == null) return;
                current.Light = current.Light.Clone();
                current.Light.Colors[zone] = color;
                Changed(true);
            };
        }

        power = rows.Section("Power", out heading);
        int sleepRow = rows.Row(power);
        sleepText = Rows.Row(power, sleepRow, "Turn off after", "");
        sleep = Rows.Dropdown(power, sleepRow, "Turn off after");
        sleep.Picked += index => { current.SleepMinutes = sleepMinutes[index]; Changed(true); };

        RefreshControls();
    }

    public override void Hidden() { sidetoneTest.Stop(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) sidetoneTest.Dispose();
        base.Dispose(disposing);
    }

    protected override void ClearStatus()
    {
        if (sidetoneTest != null && sidetoneTest.Running) return;
        base.ClearStatus();
    }

    protected override G735State ReadDevice(Hidpp hidpp)
    {
        var read = G735Protocol.Read(hidpp);
        read.Set.Light = shownLight == null ? null : shownLight.Clone();
        return read;
    }

    protected override G735Settings SettingsOf(G735State read) { return read.Set; }

    protected override void WriteDevice(Hidpp hidpp, G735State deviceState, G735Settings want, G735Settings last)
    {
        last = last ?? new G735Settings();
        try { G735Protocol.Write(hidpp, deviceState, want, last); }
        finally { shownLight = last.Light; }
    }

    protected override bool ReopensWhenFound { get { return shownLight != null && found.Battery >= 0; } }

    protected override void Lost() { connectionLost = true; }

    // The headset lost its light with the connection, or by turning off. Refused, the screen is read again to show the headset's own.
    protected override void Opened(Hidpp hidpp)
    {
        connectionLost = false;
        if (shownLight == null) return;
        try { G735Protocol.SetLight(hidpp, shownLight); }
        catch (HidppError)
        {
            shownLight = null;
            if (IsHandleCreated) BeginInvoke((Action)Load);
        }
    }

    public override void SetFound(FoundDevice device)
    {
        // Lost, the connection is opened again by base.SetFound, which sends the light; not read yet, the screen is read there too.
        bool turnedOn = wasOff && device.Battery >= 0, opensAgain = connectionLost && shownLight != null;
        base.SetFound(device);
        if (turnedOn && IsHandleCreated && state != null && !opensAgain) Reconnected();
    }

    public override void ToOnboard()
    {
        RunIfOpen(hidpp =>
        {
            if (shownLight == null) return;
            G735Protocol.HandBack(hidpp);
            shownLight = null;
        });
    }

    protected override void KeepHeld(G735Settings want) { if (sidetone.Dragging) want.Sidetone = sent.Sidetone; }

    protected override bool Unanswered { get { return current.Sidetone < 0 && current.SleepMinutes < 0 && !state.HasLight; } }

    // A preset sets only what the headset answered for.
    protected override void ApplyPreset(string text)
    {
        var preset = G735Settings.FromText(text);
        if (preset == null || state == null) return;
        var next = current.Clone();
        if (next.Sidetone >= 0 && preset.Sidetone >= 0) next.Sidetone = Math.Min(state.Layout.SidetoneLevels - 1, preset.Sidetone);
        if (next.SleepMinutes >= 0 && preset.SleepMinutes >= 0) next.SleepMinutes = Math.Min(255, preset.SleepMinutes);
        if (state.HasLight) next.Light = preset.Light;
        current = next;
        Changed(true);
    }

    protected override void RefreshControls()
    {
        loading = true;
        bool ready = state != null;
        bool hasSide = ready && current.Sidetone >= 0, hasSleep = ready && current.SleepMinutes >= 0, hasLight = ready && state.HasLight;
        var light = current.Light;
        bool hasColor = hasLight && light != null && !light.Off;
        rows.ShowSection(sound, !ready || hasSide);
        rows.ShowSection(lighting, hasLight);
        rows.ShowSection(power, !ready || hasSleep);
        FitBody(rows.Place(Scaled, true));

        int most = ready ? state.Layout.SidetoneLevels - 1 : 100;
        sideText.Enable(hasSide);
        sidetone.Enabled = hasSide;
        sidetone.Max = most;
        if (hasSide && !sidetone.Dragging) sidetone.Value = current.Sidetone;
        sideValue.Text = !hasSide ? "" : current.Sidetone == 0 ? "Off" : (current.Sidetone * 100 / most) + "%";
        sidetone.Invalidate();
        sidetoneTest.Enable(hasSide);

        effects.Index = light == null ? 0 : light.Off ? 2 : 1;
        effects.Invalidate();
        effectText.Hint.Text = light == null ? "" : "Until G-Lite quits";
        for (int i = 0; i < colors.Length; i++)
        {
            colorTexts[i].Enable(hasColor);
            colors[i].RefreshControls(light == null ? 0xFFFFFF : light.Colors[i], hasColor);
        }

        sleepMinutes = FillSleep(sleep, ProX2Protocol.SleepMinutes, current.SleepMinutes, hasSleep);
        sleepText.Enable(hasSleep);
        picture.HasLights = hasLight;
        picture.Light = light == null ? null : new MouseLight { Effect = (byte)(light.Off ? 0x00 : 0x01), Color = light.Colors[0], Bright = 100 };
        picture.Invalidate();
        loading = false;
    }
}
