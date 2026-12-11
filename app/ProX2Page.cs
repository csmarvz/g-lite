using System;
using System.Linq;
using System.Windows.Forms;

// The PRO X 2 LIGHTSPEED, through its dongle (ProX2Protocol over ProX2Dongle): sidetone, Turn off after and the equalizer, in the
// PRO X Wireless's order (HeadsetPage).
class ProX2Page : CenturionPage<ProX2Settings, ProX2State>
{
    int[] sleepMinutes = ProX2Protocol.SleepMinutes;
    readonly RoundedBox sound, power, equalizer;
    readonly RowText sideText, sleepText;
    readonly Slider sidetone;
    readonly Label sideValue;
    readonly SidetoneTest sidetoneTest;
    readonly Dropdown sleep, equalizerPreset;
    readonly RowText[] bandTexts = new RowText[ProX2Protocol.BandCount];
    readonly Slider[] bandSliders = new Slider[ProX2Protocol.BandCount];
    readonly Label[] bandValues = new Label[ProX2Protocol.BandCount];

    public ProX2Page(FoundDevice found, Hidpp fake)
        : base(found, fake, "The headset didn't answer. Is it on?", "Reading the headset…")
    {
        Label heading;
        sound = rows.Section("Sound", out heading);
        int sideRow = rows.Row(sound);
        sideText = Rows.Row(sound, sideRow, "Sidetone", "");
        sidetone = Rows.Slider(sound, sideRow, "Sidetone", out sideValue);
        sidetone.Step = 1;
        sidetone.Changed += (s, e) => { current.Sidetone = sidetone.Value; Changed(false); };
        sidetoneTest = new SidetoneTest(rows, sound, found.ShortName, (text, warn) => ShowStatus(text, warn), ClearStatus);

        power = rows.Section("Power", out heading);
        int sleepRow = rows.Row(power);
        sleepText = Rows.Row(power, sleepRow, "Turn off after", "");
        sleep = Rows.Dropdown(power, sleepRow, "Turn off after");
        sleep.Picked += index => { current.SleepMinutes = sleepMinutes[index]; Changed(true); };

        equalizer = rows.Section("Equalizer", out heading);
        int presetRow = rows.Row(equalizer);
        Rows.Row(equalizer, presetRow, "Preset", "");
        equalizerPreset = Rows.Dropdown(equalizer, presetRow, "Equalizer preset");
        equalizerPreset.Picked += index =>
        {
            if (index < 0 || index >= ProX2Protocol.Presets.Length || current.Gains == null) return;
            current.Gains = (int[])ProX2Protocol.Presets[index].Clone();
            Changed(true);
        };
        for (int i = 0; i < ProX2Protocol.BandCount; i++)
        {
            int band = i;
            bandSliders[i] = AddBand(equalizer, "Band " + (i + 1), 2 * ProX2Protocol.MostGain, value =>
            {
                if (current.Gains == null) return false;
                current.Gains[band] = value - ProX2Protocol.MostGain;
                return true;
            }, out bandTexts[i], out bandValues[i]);
        }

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

    protected override ProX2State ReadDevice(Hidpp hidpp) { return ProX2Protocol.Read(hidpp); }

    protected override ProX2Settings SettingsOf(ProX2State read) { return read.Set; }

    protected override void WriteDevice(Hidpp hidpp, ProX2State deviceState, ProX2Settings want, ProX2Settings last)
    {
        ProX2Protocol.Write(hidpp, deviceState, want, last);
    }

    protected override void KeepHeld(ProX2Settings want)
    {
        if (bandSliders.Any(slider => slider.Dragging)) want.Gains = sent.Gains == null ? null : (int[])sent.Gains.Clone();
    }

    protected override bool Unanswered { get { return current.Sidetone < 0 && current.SleepMinutes < 0 && current.Gains == null; } }

    static string GainText(int gain) { return (gain > 0 ? "+" : "") + gain + " dB"; }

    // A preset sets only what the headset answered for.
    protected override void ApplyPreset(string text)
    {
        var preset = ProX2Settings.FromText(text);
        if (preset == null || state == null) return;
        var next = current.Clone();
        if (next.Sidetone >= 0 && preset.Sidetone >= 0) next.Sidetone = Math.Min(state.SidetoneLevels - 1, preset.Sidetone);
        if (next.SleepMinutes >= 0 && preset.SleepMinutes >= 0) next.SleepMinutes = Math.Min(255, preset.SleepMinutes);
        if (next.Gains != null && preset.Gains != null) next.Gains = (int[])preset.Gains.Clone();
        current = next;
        Changed(true);
    }

    protected override void RefreshControls()
    {
        loading = true;
        bool ready = state != null;
        bool hasSide = ready && current.Sidetone >= 0, hasSleep = ready && current.SleepMinutes >= 0,
            hasEqualizer = ready && state.Frequencies != null && current.Gains != null;
        // Before the headset is read every row shows but the equalizer's; then only those it answered for.
        rows.ShowSection(sound, !ready || hasSide);
        rows.ShowSection(power, !ready || hasSleep);
        rows.ShowSection(equalizer, hasEqualizer);
        FitBody(rows.Place(Scaled, true));

        sideText.Enable(hasSide);
        sidetone.Enabled = hasSide;
        int most = ready ? state.SidetoneLevels - 1 : 100;
        sidetone.Max = most;
        if (hasSide && !sidetone.Dragging) sidetone.Value = current.Sidetone;
        sideValue.Text = !hasSide ? "" : current.Sidetone == 0 ? "Off" : (current.Sidetone * 100 / most) + "%";
        sidetone.Invalidate();
        sidetoneTest.Enable(hasSide);

        if (hasEqualizer)
        {
            FillPresets(equalizerPreset, ProX2Protocol.PresetNames, ProX2Protocol.Presets, current.Gains);
            for (int i = 0; i < ProX2Protocol.BandCount; i++)
            {
                var frequency = HeadsetPage.FrequencyText(state.Frequencies[i]);
                bandTexts[i].Title.Text = frequency;
                bandTexts[i].Hint.Text = HeadsetPage.RangeText(state.Frequencies[i]);
                bandSliders[i].AccessibleName = frequency;
                if (!bandSliders[i].Dragging) bandSliders[i].Value = current.Gains[i] + ProX2Protocol.MostGain;
                bandValues[i].Text = GainText(current.Gains[i]);
                bandSliders[i].Invalidate();
            }
        }

        sleepMinutes = FillSleep(sleep, ProX2Protocol.SleepMinutes, current.SleepMinutes, hasSleep);
        sleepText.Enable(hasSleep);
        loading = false;
    }
}
