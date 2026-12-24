using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

// The microphone on its stand, its light's clusters as a ring around its head, in the order of their indexes: where each one is on
// the microphone isn't known.
class MicPicture : DrawnControl
{
    int[] colors;

    public MicPicture()
    {
        Cursor = Cursors.Default;
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Microphone";
    }

    public void Display(int[] lights) { colors = lights; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = Begin(e);
        float height = Height - 16 * DpiScale, diameter = height * 0.6f, x = (Width - diameter) / 2, y = 8 * DpiScale + 7 * DpiScale;
        var head = new RectangleF(x, y, diameter, diameter);
        var lights = colors;
        int count = lights == null ? 0 : lights.Length;
        var ring = RectangleF.Inflate(head, 7 * DpiScale, 7 * DpiScale);
        for (int cluster = 0; cluster < Math.Max(1, count); cluster++)
        {
            int color = cluster < count ? lights[cluster] : 0;
            var shade = color == 0 ? Theme.KeyOff : Color.FromArgb(color >> 16 & 0xFF, color >> 8 & 0xFF, color & 0xFF);
            float span = 360f / Math.Max(1, count), gap = count > 1 ? 8 : 0;
            using (var pen = new Pen(shade, 6 * DpiScale))
                graphics.DrawArc(pen, ring, -90 + cluster * span + gap / 2, span - gap);
        }
        Ui.Fill(graphics, head, diameter / 2, Theme.KeyOff, Theme.Border);
        using (var pen = new Pen(Theme.PictureBackground, 2 * DpiScale))
            for (int line = 1; line <= 3; line++)
            {
                float lineY = head.Y + head.Height * line / 4, half = (float)Math.Sqrt(Math.Max(0, Math.Pow(diameter / 2, 2)
                    - Math.Pow(lineY - head.Y - diameter / 2, 2))) * 0.7f;
                graphics.DrawLine(pen, head.X + diameter / 2 - half, lineY, head.X + diameter / 2 + half, lineY);
            }
        float neckTop = ring.Bottom + 3 * DpiScale, baseY = 8 * DpiScale + height - 6 * DpiScale;
        using (var pen = new Pen(Theme.KeyOff, 6 * DpiScale))
            graphics.DrawLine(pen, Width / 2f, neckTop, Width / 2f, baseY);
        Ui.Fill(graphics, new RectangleF(Width / 2f - diameter * 0.55f, baseY - 3 * DpiScale, diameter * 1.1f, 9 * DpiScale),
            4 * DpiScale, Theme.KeyOff, Theme.Border);
    }
}

class MicPage : DevicePage
{
    MicState state;
    MicSettings settings;
    MicLight light = new MicLight();
    // The light G-Lite set or kept: until then the microphone shows its own and no effect is picked.
    bool lightChosen, ready, loading, framing, defaultMicrophone, reading;
    int sequence, gainEdits, voiceSent = -1;
    byte micFeature;
    List<int> effectIds = new List<int>();
    readonly bool hasLight, hasSettings;
    readonly Timer debounce = new Timer { Interval = 120 }, gainDebounce = new Timer { Interval = 120 },
        voiceTimer = new Timer { Interval = 50 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    MicrophoneCapture capture;
    DateTime captureRetry, voiceRefresh, reloadAt;
    string captureProblem;
    double voiceLevel, voiceClock;
    // The colours each cluster shows from G-Lite's last voice frame; null when they aren't known. Written on the device queue.
    volatile int[] shownColors;

    internal override bool Busy { get { return debounce.Enabled || gainDebounce.Enabled; } }

    readonly MicPicture picture;
    readonly RowLayout rows;
    readonly RoundedBox micBox, lightBox, savingBox;
    readonly RowText muteText, gainText, lockText, effectText, colorText, loudText, speedText, sensitivityText;
    readonly Toggle muteToggle, lockToggle;
    readonly Slider gain, speed, sensitivity;
    readonly Label gainValue, speedValue, sensitivityValue;
    readonly Dropdown effects;
    readonly ColorRow colors, loudColors;
    const int PictureHeight = 150, NotePadding = 14;

    string Remembered { get { return "lighting." + found.SettingsKey; } }

    public MicPage(FoundDevice found, Hidpp fake)
        : base(found, fake, found.ShortName, "microphone", "profile." + found.SettingsKey + ".")
    {
        hasLight = found.Has(0x8071);
        hasSettings = found.Has(0x8370);
        debounce.Tick += (s, e) => { debounce.Stop(); Send(); };
        gainDebounce.Tick += (s, e) => { gainDebounce.Stop(); SendGain(); };
        voiceTimer.Tick += (s, e) => VoiceTick();

        // The picture stays above the rows, which scroll under it.
        picture = Ui.Add(this, new MicPicture(), 20, BodyTop, Rows.Width, PictureHeight);
        var sheet = UseBody(BodyTop + PictureHeight + PictureGap).Sheet;
        rows = new RowLayout(sheet);

        Label heading;
        micBox = rows.Section("Microphone", out heading);
        int y = rows.Row(micBox);
        muteText = Rows.Row(micBox, y, "Mute", "As the mute button does");
        muteToggle = Rows.Toggle(micBox, y, "Mute");
        muteToggle.Changed += () =>
        {
            bool muted = muteToggle.Checked;
            ChangeSettings("Mute " + (muted ? "on" : "off"), hidpp => MicProtocol.SetMuted(hidpp, muted));
        };
        y = rows.Row(micBox);
        gainText = Rows.Row(micBox, y, "Gain", "The microphone's own");
        gain = Rows.Slider(micBox, y, "Gain", out gainValue);
        gain.Changed += (s, e) =>
        {
            if (loading || settings == null) return;
            settings.Gain = gain.Value;
            gainEdits++;
            gainValue.Text = gain.Value + "%";
            if (!gainDebounce.Enabled) gainDebounce.Start();
        };
        y = rows.Row(micBox);
        lockText = Rows.Row(micBox, y, "Smart Audio Lock", "Lowers the gain before loud sounds clip");
        lockToggle = Rows.Toggle(micBox, y, "Smart Audio Lock");
        lockToggle.Changed += () =>
        {
            bool on = lockToggle.Checked;
            ChangeSettings("Smart Audio Lock " + (on ? "on" : "off"), hidpp => MicProtocol.SetSmartLock(hidpp, on));
        };

        lightBox = rows.Section("Lighting", out heading);
        y = rows.Row(lightBox);
        effectText = Rows.Row(lightBox, y, "Effect", "");
        effects = Rows.Dropdown(lightBox, y, "Effect");
        effects.Badge = i => i < effectIds.Count && MicLight.VoiceEffects.Contains(effectIds[i]) ? "Stream" : null;
        effects.Picked += index => { if (index >= 0 && index < effectIds.Count) Edit(edited => edited.Effect = effectIds[index], true); };
        y = rows.Row(lightBox);
        colorText = Rows.Row(lightBox, y, "Color", "");
        colors = new ColorRow(lightBox, Rows.Width - Rows.Inset - ColorRow.Widest, y + (Ui.RowHeight - ColorRow.Size) / 2, true);
        colors.Picked += color => Edit(edited => edited.Color = color, true);
        y = rows.Row(lightBox);
        loudText = Rows.Row(lightBox, y, "Loud color", "When you're loudest");
        loudColors = new ColorRow(lightBox, Rows.Width - Rows.Inset - ColorRow.Widest, y + (Ui.RowHeight - ColorRow.Size) / 2, true,
            "loud color");
        loudColors.Picked += color => Edit(edited => edited.Loud = color, true);
        y = rows.Row(lightBox);
        speedText = Rows.Row(lightBox, y, "Speed", "");
        speed = Rows.Slider(lightBox, y, "Speed", out speedValue);
        speed.Changed += (s, e) =>
        {
            int period = SpeedScale.Period(speed.Value, MicLight.MinPeriod, MicLight.MaxPeriod);
            Edit(edited => edited.Period = period, false);
        };
        y = rows.Row(lightBox);
        sensitivityText = Rows.Row(lightBox, y, "Sensitivity", "");
        sensitivity = Rows.Slider(lightBox, y, "Sensitivity", out sensitivityValue);
        sensitivity.Changed += (s, e) => { int value = sensitivity.Value; Edit(edited => edited.Sensitivity = value, false); };

        savingBox = rows.Section("Saving", out heading);
        string savingText = "Experimental. G-Lite keeps the light and sets it again when it starts and when you open this screen; the "
            + "microphone isn't asked to store it. Voice effects listen to the microphone while G-Lite runs, so Windows shows it in "
            + "use, and stop when you quit G-Lite. The microphone shows mute itself.";
        int noteRow = rows.Row(savingBox, Rows.NoteHeight(savingText) + 2 * NotePadding);
        Rows.Note(savingBox, noteRow + NotePadding, savingText);

        RefreshControls();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            debounce.Dispose();
            gainDebounce.Dispose();
            voiceTimer.Dispose();
            StopCapture();
        }
        base.Dispose(disposing);
    }

    // Shown while a scan's read for a kept light runs (LoadToSendAgain), the screen doesn't read the microphone again.
    public override void Shown() { if (!reading) Load(); }

    protected override bool SendsAgain { get { return Settings.Get(Remembered) != "" || base.SendsAgain; } }

    public override void Restyle() { RefreshControls(); }

    protected override string Current() { return lightChosen ? light.ToText() : ""; }

    protected override void ApplyPreset(string text)
    {
        var next = MicLight.FromText(text);
        if (next == null || state == null) return;
        light = next;
        lightChosen = true;
        sequence++;
        Edited();
        RefreshControls();
        SyncVoice();
        Send();
    }

    protected override void Revert() { }

    protected override void Lost() { ready = false; shownColors = null; }

    // The mute button's event, and any other field the microphone reports: fn 2 with software id 0, the field at byte 5 and its value
    // at 6 (yeti-gx-linux).
    public void Heard(byte[] report)
    {
        if (settings == null || micFeature == 0 || report.Length < 7 || report[2] != micFeature || report[3] >> 4 != 2) return;
        int field = report[5], value = report[6];
        if (field == MicProtocol.MuteField) settings.Muted = value == 0;
        else if (field == MicProtocol.GainField) settings.Gain = Math.Min(100, (int)value);
        else if (field == MicProtocol.SmartLockField) settings.SmartLock = value != 0;
        else return;
        RefreshControls();
    }

    // After a failed call (Lost) the microphone is read again at the next change, which is sent once it is.
    void ReadIfLost() { if (!ready && !reading) Load(); }

    // What was read, but for a gain moved since, which isn't sent yet.
    MicSettings KeepGain(MicSettings read, int gainEditsAtStart)
    {
        if (gainDebounce.Enabled || gainEditsAtStart != gainEdits) read.Gain = settings.Gain;
        return read;
    }

    void ChangeSettings(string what, Action<Hidpp> write)
    {
        if (loading || settings == null) return;
        LogUserAction(what);
        ReadIfLost();
        int gainEditsAtStart = gainEdits;
        MicSettings read = null;
        RunOnDevice(hidpp => { write(hidpp); read = MicProtocol.ReadSettings(hidpp); },
            () =>
            {
                settings = KeepGain(read, gainEditsAtStart);
                RefreshControls();
            },
            message => { ShowError(message); RefreshControls(); });
    }

    void SendGain()
    {
        if (settings == null) return;
        int value = settings.Gain;
        ChangeSettings("Gain " + value + "%", hidpp => MicProtocol.SetGain(hidpp, value));
    }

    void Edit(Action<MicLight> change, bool now)
    {
        if (loading || state == null) return;
        change(light);
        lightChosen = true;
        sequence++;
        Edited();
        RefreshControls();
        SyncVoice();
        // While a slider moves, sent at most every 120 ms rather than once it stops.
        if (now) { debounce.Stop(); Send(); }
        else if (!debounce.Enabled) debounce.Start();
    }

    void Send()
    {
        var deviceState = state;
        if (deviceState == null || !lightChosen) return;
        var want = light.Clone();
        Settings.Set(Remembered, want.ToText());
        // The read sends the light kept, or this one when it was already running.
        if (!ready) { ReadIfLost(); return; }
        int startedAt = ++sequence;
        if (want.Voice) { shownColors = null; voiceSent = -1; ClearStatus(); return; }
        RunOnDevice(hidpp =>
        {
            if (startedAt != sequence) return;
            MicProtocol.SetEffect(hidpp, deviceState, want);
        }, () => { if (startedAt == sequence) ClearStatus(); });
    }

    void SyncVoice()
    {
        bool wanted = ready && state != null && lightChosen && light.Voice && !Manual;
        if (wanted && !voiceTimer.Enabled) voiceTimer.Start();
        if (wanted) return;
        voiceTimer.Stop();
        StopCapture();
    }

    void StopCapture()
    {
        if (capture != null) { capture.Dispose(); capture = null; }
        voiceSent = -1;
        voiceLevel = 0;
        shownColors = null;
        if (captureProblem != null) { captureProblem = null; ClearStatus(); }
    }

    // Every 50 ms: the microphone's loudest 50 ms buffer since the last tick, up at once and down at 2.5 a second, in 2% steps; a frame
    // only when the step changed, and all of it every 2 s.
    void VoiceTick()
    {
        var deviceState = state;
        var want = light;
        if (IsDisposed || framing || deviceState == null || !want.Voice) return;
        // A frame that timed out drops the connection (Lost): the microphone is read again, at most every 3 s, and the effect goes on.
        if (!ready)
        {
            if (!reading && DateTime.UtcNow >= reloadAt) { reloadAt = DateTime.UtcNow.AddSeconds(3); Load(); }
            return;
        }
        if (capture == null)
        {
            if (DateTime.UtcNow < captureRetry) return;
            int index = MicrophoneCapture.Find(found.ShortName);
            try { capture = new MicrophoneCapture(index, 4, 4800); }
            catch (Exception ex)
            {
                captureRetry = DateTime.UtcNow.AddSeconds(3);
                if (captureProblem != ex.Message) { captureProblem = ex.Message; ClearStatus(); }
                return;
            }
            defaultMicrophone = index < 0;
            if (captureProblem != null) { captureProblem = null; ClearStatus(); }
            RefreshControls();
        }
        var loudest = capture.Loudest();
        double seconds = clock.Elapsed.TotalSeconds, elapsed = Math.Min(0.25, seconds - voiceClock);
        voiceClock = seconds;
        if (loudest == null) return;
        double target = MicProtocol.Level(loudest.Value, want.Sensitivity);
        voiceLevel = target > voiceLevel ? target : Math.Max(target, voiceLevel - elapsed * 2.5);
        int step = (int)Math.Round(voiceLevel * 50);
        bool refresh = DateTime.UtcNow >= voiceRefresh;
        if (step == voiceSent && !refresh) return;
        if (refresh) { voiceRefresh = DateTime.UtcNow.AddSeconds(2); shownColors = null; }
        voiceSent = step;
        var frame = MicProtocol.Frame(want, step / 50.0, deviceState.Clusters.Count);
        picture.Display(frame);
        var shown = shownColors;
        framing = true;
        RunOnDevice(hidpp =>
        {
            try { MicProtocol.SetColors(hidpp, deviceState, frame, shown); shownColors = frame; }
            finally { framing = false; }
        }, null, message => { framing = false; shownColors = null; voiceSent = -1; });
    }

    protected override void ClearStatus()
    {
        if (captureProblem != null) { ShowStatus("Voice effects can't hear the microphone: " + captureProblem, true); return; }
        if (ready && lightChosen && light.Voice)
        {
            ShowStatus(MicProtocol.EffectName(light.Effect) + ": G-Lite runs it, so it stops if you quit G-Lite");
            return;
        }
        ShowStatus(ready && lightChosen ? "Light set by G-Lite, not saved to the microphone" : "");
    }

    // What the picture shows for the microphone's own effects; a voice effect's frames show as they're sent.
    int[] PictureColors()
    {
        if (!ready || state == null || !lightChosen) return null;
        int count = state.Clusters.Count;
        if (light.Voice) return MicProtocol.Frame(light, Math.Max(voiceSent, 0) / 50.0, count);
        return Enumerable.Range(0, count).Select(cluster =>
            light.Effect == 0x01 || light.Effect == 0x0A ? light.Color
            : light.Effect == 0x03 ? LitraProtocol.Hue(cluster / (double)Math.Max(1, count)) : 0).ToArray();
    }

    void RefreshControls()
    {
        loading = true;
        rows.ShowSection(micBox, hasSettings);
        rows.ShowSection(lightBox, hasLight);
        rows.ShowSection(savingBox, hasLight);
        FitBody(rows.Place(Scaled, true));

        bool micReady = settings != null;
        muteToggle.Enabled = gain.Enabled = lockToggle.Enabled = micReady;
        muteText.Enable(micReady);
        gainText.Enable(micReady);
        lockText.Enable(micReady);
        if (settings != null)
        {
            muteToggle.Checked = settings.Muted;
            if (!gain.Capture) gain.Value = settings.Gain;
            lockToggle.Checked = settings.SmartLock;
        }
        gainValue.Text = micReady ? settings.Gain + "%" : "";
        gain.Invalidate();

        bool lit = state != null && state.Clusters.Count > 0;
        effects.Items.Clear();
        effects.Items.AddRange(effectIds.Select(MicProtocol.EffectName));
        effects.Index = lit && lightChosen ? effectIds.IndexOf(light.Effect) : -1;
        effects.Enabled = lit;
        effects.Invalidate();
        effectText.Enable(lit);
        bool picked = lit && lightChosen;
        bool takesColor = picked && (light.Effect == 0x01 || light.Effect == 0x0A || light.Voice);
        colorText.Enable(takesColor);
        colorText.Hint.Text = picked && light.TwoColors ? "When you're quiet" : "";
        colors.RefreshControls(light.Color, takesColor);
        bool twoColors = picked && light.TwoColors;
        loudText.Enable(twoColors);
        loudColors.RefreshControls(light.Loud, twoColors);
        bool moving = picked && (light.Effect == 0x0A || light.Effect == 0x03);
        speedText.Enable(moving);
        speed.Enabled = moving;
        speed.Value = SpeedScale.Percent(light.Period, MicLight.MinPeriod, MicLight.MaxPeriod);
        speedValue.Text = moving ? speed.Value + "%" : "";
        speed.Invalidate();
        bool voice = picked && light.Voice;
        sensitivityText.Enable(voice);
        sensitivityText.Hint.Text = voice && defaultMicrophone && capture != null
            ? "Listening to Windows' default microphone" : "For voice effects";
        sensitivity.Enabled = voice;
        sensitivity.Value = light.Sensitivity;
        sensitivityValue.Text = voice ? light.Sensitivity + "%" : "";
        sensitivity.Invalidate();
        picture.Display(PictureColors());
        loading = false;
    }

    // The microphone's own effects, those of every cluster in the order the first lists them, then the voice effects, which need
    // Static (and two clusters for the meter).
    static List<int> EffectsOf(List<byte[]> clusters)
    {
        var ids = new List<int>();
        foreach (var cluster in clusters)
            foreach (var id in cluster)
                if (!ids.Contains(id) && (id == 0x00 || id == 0x01 || id == 0x03 || id == 0x0A)) ids.Add(id);
        if (clusters.Any(cluster => cluster.Contains((byte)0x01)))
        {
            ids.Add(MicLight.VoiceBrightness);
            ids.Add(MicLight.VoiceColor);
            if (clusters.Count > 1) ids.Add(MicLight.VoiceMeter);
        }
        return ids;
    }

    public override void Load()
    {
        debounce.Stop();
        ShowStatus("Reading the microphone…");
        reading = true;
        int startedAt = sequence, gainEditsAtStart = gainEdits;
        MicState read = null;
        byte readFeature = 0;
        var remembered = MicLight.FromText(Settings.Get(Remembered));
        bool lighting = hasLight, micSettings = hasSettings;
        RunOnDevice(hidpp =>
        {
            read = new MicState { Clusters = lighting ? MicProtocol.Clusters(hidpp) : new List<byte[]>() };
            if (micSettings)
            {
                readFeature = hidpp.FeatureIndex(0x8370);
                read.Settings = MicProtocol.ReadSettings(hidpp);
            }
            if (remembered != null && !remembered.Voice && read.Clusters.Count > 0) MicProtocol.SetEffect(hidpp, read, remembered);
        }, () =>
        {
            reading = false;
            framing = false;
            state = read;
            micFeature = readFeature;
            settings = KeepGain(read.Settings, gainEditsAtStart);
            effectIds = EffectsOf(read.Clusters);
            bool unsent = startedAt != sequence;
            if (!unsent && remembered != null && effectIds.Contains(remembered.Effect)) { light = remembered; lightChosen = true; }
            shownColors = null;
            voiceSent = -1;
            ready = true;
            RefreshControls();
            SyncVoice();
            if (unsent) Send();
            Loaded();
        }, message => { reading = false; ShowError(message); });
    }
}
