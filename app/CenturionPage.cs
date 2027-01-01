using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

// What the Centurion headsets' screens share (A50XPage, A30Page, ProX2Page, G735Page): every change is sent at once and the device keeps it, a slider at
// most every 120 ms and an equalizer band once let go; what was refused shows as it was last sent.
abstract class CenturionPage<TSettings, TState> : DevicePage
    where TSettings : class, ICenturionSettings<TSettings>, new()
    where TState : class
{
    protected TSettings current = new TSettings(), stored, sent;
    protected TState state;
    protected bool loading;
    protected readonly RowLayout rows;
    protected readonly HeadsetPicture picture;
    // moving: a band dragged and not sent yet (Moved), which a read landing meanwhile must keep.
    bool dirty, moving;
    int sequence;
    readonly Timer debounce = new Timer { Interval = 120 };
    readonly string unanswered, reading;
    const int PictureHeight = 168;

    // unansweredText: the status when nothing was read; readingText: while it's read.
    protected CenturionPage(FoundDevice found, Hidpp fake, string unansweredText, string readingText)
        : base(found, fake, found.ShortName, "headset", "profile." + found.SettingsKey + ".")
    {
        unanswered = unansweredText;
        reading = readingText;
        debounce.Tick += (s, e) => { debounce.Stop(); Send(); };
        picture = Ui.Add(this, new HeadsetPicture(), 20, BodyTop, Rows.Width, PictureHeight);
        rows = new RowLayout(UseBody(BodyTop + PictureHeight + PictureGap).Sheet);
    }

    protected abstract TState ReadDevice(Hidpp hidpp);

    protected abstract TSettings SettingsOf(TState read);

    // Writes what differs from last (null: everything known), noting there what was taken when it can tell.
    protected abstract void WriteDevice(Hidpp hidpp, TState deviceState, TSettings want, TSettings last);

    // Puts back, in want, the bands of a slider still held, from what was sent: they're sent once let go.
    protected abstract void KeepHeld(TSettings want);

    // Whether the device answered for nothing it was read for.
    protected abstract bool Unanswered { get; }

    protected abstract void RefreshControls();

    // The device was read, or took the last change: sent is what it holds.
    protected virtual void Settled() { }

    internal override bool Busy { get { return debounce.Enabled; } }

    protected override bool SendsAgain { get { return true; } }

    protected override void Dispose(bool disposing)
    {
        if (disposing) debounce.Dispose();
        base.Dispose(disposing);
    }

    public override void Restyle() { RefreshControls(); }

    protected override bool Unsaved { get { return dirty; } }

    protected override string Current() { return current.ToText(); }

    protected override void Revert()
    {
        if (stored == null) return;
        current = stored.Clone();
        Changed(true);
        dirty = false;
        ClearStatus();
    }

    protected static string SleepText(int minutes) { return minutes == 0 ? "Never" : minutes + " min"; }

    // The Turn off after menu: the offered times, and the device's own when it isn't one of them. Returns the times listed.
    protected static int[] FillSleep(Dropdown sleep, int[] offered, int minutes, bool hasSleep)
    {
        var listed = hasSleep && !offered.Contains(minutes)
            ? offered.Concat(new[] { minutes }).OrderBy(each => each).ToArray()
            : offered;
        sleep.Items.Clear();
        sleep.Items.AddRange(listed.Select(SleepText).ToArray());
        sleep.Index = hasSleep ? Array.IndexOf(listed, minutes) : -1;
        sleep.Enabled = hasSleep;
        sleep.Invalidate();
        return listed;
    }

    // An equalizer's preset menu, with Custom when the gains are none of them.
    protected static void FillPresets(Dropdown presets, IEnumerable<string> names, IList<int[]> presetGains, int[] gains)
    {
        int picked = -1;
        for (int i = 0; i < presetGains.Count && picked < 0; i++) if (presetGains[i].SequenceEqual(gains)) picked = i;
        presets.Items.Clear();
        presets.Items.AddRange(names.ToArray());
        if (picked < 0) presets.Items.Add("Custom");
        presets.Index = picked < 0 ? presets.Items.Count - 1 : picked;
        presets.Invalidate();
    }

    // An equalizer band's row. A drag is shown at once and sent once let go, since each write goes into the device's memory; the keys
    // send at once. setGain takes the slider's value and returns false when there are no gains to set.
    protected Slider AddBand(RoundedBox box, string accessibleName, int most, Func<int, bool> setGain, out RowText text, out Label value)
    {
        int row = rows.Row(box);
        text = Rows.Row(box, row, "", "");
        var slider = Rows.Slider(box, row, accessibleName, out value);
        slider.Max = most;
        slider.Step = 1;
        slider.Changed += (s, e) =>
        {
            if (loading || state == null || !setGain(slider.Value)) return;
            if (slider.Dragging) Moved(); else Changed(false);
        };
        slider.Released += (s, e) =>
        {
            moving = false;
            if (state == null) return;
            debounce.Stop();
            // A slider let go below its least value goes to it.
            RefreshControls();
            Send();
        };
        return slider;
    }

    // A band dragged: shown, sent once let go. The sequence stays, so a send already queued still goes.
    void Moved()
    {
        dirty = moving = true;
        Edited();
        RefreshControls();
        ClearStatus();
    }

    protected void Changed(bool now)
    {
        if (loading || state == null) return;
        dirty = true;
        sequence++;
        Edited();
        RefreshControls();
        ClearStatus();
        // While a slider moves, sent at most every 120 ms.
        if (now) { debounce.Stop(); Send(); }
        else if (!debounce.Enabled) debounce.Start();
    }

    protected override void ClearStatus()
    {
        if (state != null && Unanswered)
        {
            ShowStatus(unanswered, true, Load, "Try again");
            return;
        }
        ShowStatus(state == null ? "" : dirty ? "Applied to the headset" : "Matches the headset");
    }

    void Send()
    {
        var want = current.Clone();
        var deviceState = state;
        if (sent != null) KeepHeld(want);
        int startedAt = ++sequence;
        RunOnDevice(hidpp =>
        {
            if (startedAt != sequence) return;
            var last = sent == null ? null : sent.Clone();
            try { WriteDevice(hidpp, deviceState, want, last); }
            catch (Exception)
            {
                // What was taken before the refusal.
                if (sent != null) sent = last;
                throw;
            }
            sent = want;
        }, () => { if (startedAt == sequence) { ClearStatus(); Settled(); } }, message =>
        {
            ShowError(message);
            if (sent != null && startedAt == sequence) { current = sent.Clone(); Edited(); RefreshControls(); }
        });
    }

    public override void Load()
    {
        debounce.Stop();
        ShowStatus(reading);
        awaitingAnswer = true;
        TState read = null;
        int startedAt = sequence;
        RunOnDevice(hidpp => read = ReadDevice(hidpp), () =>
        {
            awaitingAnswer = false;
            state = read;
            stored = SettingsOf(read).Clone();
            if (startedAt == sequence && !moving)
            {
                current = SettingsOf(read).Clone();
                sent = SettingsOf(read).Clone();
                dirty = false;
            }
            RefreshControls();
            Loaded();
            Settled();
        }, message => ShowStatus(message, true, Load, "Try again"));
    }
}
