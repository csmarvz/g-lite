using System;
using System.Linq;
using System.Collections.Generic;

static class SelfTest
{
    static readonly string[] LayoutFiles =
        { "g515-tkl.json", "g915-tkl.json", "g915.json", "g915-x.json", "g915-x-tkl.json", "g815.json", "g512-x-75.json", "g316-x-98.json", "g316-x-75.json", "g-full.json", "g-60.json", "g213.json", "g413.json", "g510.json", "g-pro.json", "g19.json", "g710.json", "g410.json", "g810.json", "g910.json", "mx-mechanical-mini.json", "mx-mechanical.json", "mx-keys-s.json", "craft.json", "k380.json" };

    static void CheckG710()
    {
        var found = new FoundDevice
        {
            Name = "G710 Gaming Keyboard", Kind = "keyboard", Link = "USB",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c24d&mi_01&col03"
        };
        var keyboard = FakeG510.G710();
        var model = G510Model.G710;
        bool pluggedExact, exact, betweenExact;
        var plugged = G710Lighting.Read(keyboard, out pluggedExact);
        bool unlit = G510Keys.LitBank(keyboard, model, -1) == -1 && !G510Keys.GameMode(keyboard, model);
        G510Keys.LightBank(keyboard, model, 1);
        var levels = new G510Settings { GamingLevel = 2, OtherLevel = 0 };
        G710Lighting.Set(keyboard, levels);
        var between = FakeG510.G710();
        between.Features[0x07] = new byte[] { 0x07, 0x00, 0x10, 0x00, 0x10 };
        var nearest = G710Lighting.Read(between, out betweenExact);
        Check(pluggedExact && !betweenExact && nearest.GamingLevel == 3 && found.IsG710 && !found.IsG19 && found.ShortName == "G710" && DeviceTable.For(found).Screen == typeof(G510Page)
            && G510Model.For(found) == model && unlit && keyboard.Features[0x06].SequenceEqual(new byte[] { 0x06, 0x20 })
            && G510Keys.LitBank(keyboard, model, -1) == 1 && plugged.GamingLevel == 4 && plugged.OtherLevel == 3
            && keyboard.Features[0x07].SequenceEqual(new byte[] { 0x07, 0xDF, 0x07, 0x00, 0x00 }) && G710Lighting.Read(keyboard, out exact).Same(levels) && exact
            && levels.ToText() == "levels,2,0" && G510Settings.FromText("levels,2,0").Same(levels)
            && G510Settings.FromText("levels,5,0") == null && !levels.Same(new G510Settings())
            && KeyLayout.Load("g710.json").KeyIds().Count(id => id == 0) == 6 + 96
            && KeyLayout.Load("g710.json").KeyIds().Count(id => id == 1) == 8,
            "the G710+ gets the G510's screen with two light levels: set in feature 08, 0 the brightest, read in 07; M2 lights as 20 in 06; "
                + "in its picture WASD and the arrows are their own zone");
        int keys, banks;
        var bindings = G510Keys.FromText("80000000 800300E9 90000000", 6);
        Check(model.Decode(new byte[] { 0x03, 0x21, 0x40, 0x00, 0, 0, 0, 0 }, 8, out keys, out banks) && keys == 0x21 && banks == 4
            && !model.Decode(new byte[] { 0x04, 0x00, 0x04, 0x01, 0, 0, 0, 0 }, 8, out keys, out banks)
            && G710Lighting.Changed(new byte[] { 0x04, 0x00, 0x04, 0x01, 0, 0, 0, 0 }, 8)
            && !G710Lighting.Changed(new byte[] { 0x03, 0x00, 0x04, 0x01, 0, 0, 0, 0 }, 8)
            && G710Keys.Table(null).SequenceEqual(Hex("091E1F20212223000000000000"))
            && G710Keys.Table(bindings).SequenceEqual(Hex("091E0000212223000000000000")),
            "the G710+'s reports: 03 with G1, G6 and M3 down, 04 when its light is set by its own buttons; the G keys G-Lite acts on, Disabled "
                + "too, type nothing in 09, the others 1 to 6");
    }

    static bool LightsM3(FakeG510 keyboard)
    {
        G510Keys.LightBank(keyboard, G510Model.G510, 2);
        return keyboard.Features[0x04][1] == 0x20 && G510Keys.LitBank(keyboard, G510Model.G510, 0) == 2;
    }

    static byte[] Hex(string hex)
    {
        return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
    }

    // Whether a screen that never showed gets its read's answer.
    static bool ReadsHidden(FoundDevice device)
    {
        var support = DeviceTable.For(device);
        using (var page = (DevicePage)support.Make(device, support.Fake != null ? support.Fake(device) : FakeHidpp.WithKeyBindings()))
        {
            string shown = "";
            page.StatusShown += (text, warn) => shown = text;
            page.LoadToSendAgain();
            bool reading = shown.StartsWith("Reading");
            page.Queue.Wait(5000);
            System.Windows.Forms.Application.DoEvents();
            return reading && !shown.StartsWith("Reading");
        }
    }

    // The screen and its controls, by name. Its own method, so no local still holds them when they're looked for.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static List<KeyValuePair<string, WeakReference>> ClosedScreen(FoundDevice device)
    {
        var support = DeviceTable.For(device);
        var page = support.Make(device, support.Fake != null ? support.Fake(device) : FakeHidpp.WithKeyBindings());
        page.CreateControl();
        var controls = new List<System.Windows.Forms.Control> { page };
        for (int i = 0; i < controls.Count; i++) controls.AddRange(controls[i].Controls.Cast<System.Windows.Forms.Control>());
        var held = controls.Select(control => new KeyValuePair<string, WeakReference>(page.GetType().Name + " " + control.GetType().Name,
            new WeakReference(control))).ToList();
        page.Dispose();
        ((IPage)page).Queue.Wait(5000);
        return held;
    }

    static void Check(bool ok, string what) { if (!ok) { Console.WriteLine("FAIL " + what); Environment.Exit(1); } }

    static bool Refused(Action action)
    {
        try { action(); return false; }
        catch (RefusedException) { return true; }
    }

    // The G29 (docs/research/g29.md): its commands' bytes, its input report, its modes, its bindings and the calibration measured.
    static void CheckWheel()
    {
        var wheel = new FakeWheel();
        Func<string> written = () =>
        {
            var text = string.Join(" ", wheel.Written.Select(report => BitConverter.ToString(report).Replace("-", "")));
            wheel.Written.Clear();
            return text;
        };
        WheelProtocol.SetRange(wheel, 900);
        WheelProtocol.SetRange(wheel, 924);
        WheelProtocol.SetRange(wheel, 0);
        Check(written() == "00F8818403000000 00F8818403000000 00F8812800000000", "the G29's range is never outside 40 to 900 degrees");
        WheelProtocol.SetLights(wheel, 0xFF);
        WheelProtocol.SetSpring(wheel, 0);
        WheelProtocol.SetSpring(wheel, 50);
        WheelProtocol.SetSpring(wheel, 100);
        Check(written() == "00F8121F00000000 00F5000000000000 00FE0D04045F0000 0014000000000000 00FE0D0707FF0000 0014000000000000",
            "the G29's rev lights, and its spring as Linux sends it");
        WheelProtocol.SwitchToPcMode(wheel, true);
        WheelProtocol.SwitchToPcMode(wheel, false);
        Check(written() == "30F80A0000000000 30F8090501010000 00F80A0000000000 00F8090501010000", "the G29's switch to PC mode");

        var state = WheelState.Decode(Hex("0011018010347F0AFF05000000"), 13);
        Check(state.Down == (1 << 0 | 1 << 4 | 1 << 19 | 1 << 24 | 1 << 25 | 1 << 26) && state.Values.SequenceEqual(new[] { 0x7F34, 0x0A, 0xFF, 0x05 })
            && WheelState.Decode(Hex("0008000000"), 5) == null && WheelState.Decode(Hex("00080000000080FFFFFF"), 10).Down == 0
            && WheelState.Order.OrderBy(button => button).SequenceEqual(Enumerable.Range(0, WheelState.Names.Length)),
            "the G29's report: Cross, the right paddle, +, PS, and up-right on the D-pad as two directions");

        Func<string, int, FoundDevice> found = (id, version) => new FoundDevice
            { Name = "G29 Driving Force", PlainHid = true, HasVendorCollection = true, Version = version, Path = @"\\?\hid#vid_046d&pid_" + id };
        Check(DeviceTable.For(found("c24f", 0)).Screen == typeof(WheelPage) && DeviceTable.For(found("c260", 0)) == null
            && found("c260", 0).IsG29InOtherMode && found("c294", 0x1350).IsG29InOtherMode && found("c294", 0x8900).IsG29InOtherMode
            && !found("c294", 0x1106).IsG29InOtherMode && !found("c24f", 0).IsG29InOtherMode,
            "the G29 gets its screen in PC mode, and the switch to it in its other modes; an old Driving Force gets neither");

        Func<int, int, WindowsCalibration.Axis> windowsAxis = (usage, id) => new WindowsCalibration.Axis { Id = id, UsagePage = 1, Usage = usage };
        var direct = new[] { windowsAxis(0x30, 1), windowsAxis(0x32, 2), windowsAxis(0x35, 3) }.ToList();
        Check(WindowsCalibration.Ids(direct.Concat(new[] { windowsAxis(0x31, 4) }).ToList()).SequenceEqual(new[] { 1, 2, 3, 4 })
            && WindowsCalibration.Ids(direct.Concat(new[] { windowsAxis(0x36, 5) }).ToList()).SequenceEqual(new[] { 1, 2, 3, 5 })
            && WindowsCalibration.Ids(direct).SequenceEqual(new[] { 1, 2, 3, 0 }),
            "the G29's clutch is Windows' Y axis, or a slider with Logitech's driver");
        CheckRacingGear(found);
        var seen = new WheelSeen(WheelLayout.G29);
        Check(seen.Report() == "nothing received\r\n", "nothing received from the wheel yet");
        seen.Add(WheelState.Decode(Hex("00180000000080FFFFFF000000"), 13));
        seen.Add(WheelState.Decode(Hex("000800000000100A21FF010203"), 13));
        Check(seen.Report().StartsWith("last=00 08 00 00 00 00 10 0A 21 FF 01 02 03\r\nSteering=4096..32768\r\nAccelerator=10..255\r\nBrake=33..255\r\n"
            + "Clutch=255..255\r\npressed, in order: Cross\r\nnot pressed yet: D-pad up, "), "the wheel's report has what was received");

        var shownButtons = new ShownButtons(WheelState.Names.Length);
        shownButtons.Update(1 << 21, 1000);
        shownButtons.Update(0, 1004);
        Check(shownButtons.At(1033) == 1 << 21 && shownButtons.At(1149) == 1 << 21 && shownButtons.At(1150) == 0,
            "a click of the wheel's dial shows for a moment, however short");
        shownButtons.Update(1, 2000);
        Check(shownButtons.At(9000) == 1, "a button held shows until it's let go");

        var sent = new List<string>();
        var buttons = new WheelButtons(WheelState.Names.Length, "", (binding, down) => sent.Add((down ? "+" : "-") + BitConverter.ToString(binding)));
        Check(buttons.ToText() == "" && !buttons.Any, "wheel buttons start unbound");
        buttons.Bound[12] = Hex("80020005");
        buttons.Bound[5] = Hex("800300EA");
        buttons.Update(1 << 12);
        buttons.Update(1 << 12 | 1 << 5);
        buttons.Bound[5] = Hex("800300E9");
        buttons.Update(0);
        buttons.Update(1 << 12);
        buttons.ReleaseAll();
        Check(string.Join(" ", sent) == "+80-03-00-EA -80-03-00-EA +80-02-00-05 -80-02-00-05"
            && new WheelButtons(WheelState.Names.Length, buttons.ToText(), null).Bound[12].SequenceEqual(Hex("80020005")),
            "a gear in at the start isn't a press; a release matches its press after a new binding, and when the wheel goes away");

        var calibration = new WheelCalibration();
        Action<int, int, int, int> add = (steering, accelerator, brake, clutch) =>
        {
            var next = new WheelState();
            next.Values[0] = steering; next.Values[1] = accelerator; next.Values[2] = brake; next.Values[3] = clutch;
            calibration.Add(next);
        };
        Check(calibration.Result(0) == null, "nothing measured, no calibration");
        add(0x8000, 255, 255, 255);
        add(0x1000, 0, 33, 240);
        Check(calibration.Result(0) == null && calibration.Result(1) == null, "a calibration waits for the pedals up and the wheel straight");
        add(0x8100, 255, 250, 255);
        var brakeRange = calibration.Result(2);
        Check(calibration.Result(0).Center == 0x8100 && calibration.Result(0).Max == 0xFFFF && calibration.Result(1).Min == 3
            && calibration.Result(1).Max == 252 && brakeRange.Min == 36 && brakeRange.Max == 247 && brakeRange.Center == 142
            && calibration.Result(3) == null && brakeRange.Pressed(33) == 1 && brakeRange.Pressed(250) == 0
            && calibration.Result(0).Turned(0x8100) == 0 && calibration.Result(0).Turned(0) == -1,
            "a calibration takes each pedal's own ends and the wheel's center, and leaves a pedal that wasn't pressed");
        var sooner = AxisRange.Pedal(3, 252, 80);
        Check(AxisRange.Pedal(3, 252).Center == 128 && AxisRange.Pedal(0, 255).Center == 128 && sooner.Center == 187
            && Enumerable.Range(0, 21).All(step => AxisRange.Pedal(3, 252, step * 5).Sensitivity == step * 5
                && AxisRange.Pedal(40, 104, step * 5).Sensitivity == step * 5)
            && sooner.Pressed(187) == 0.5 && sooner.Pressed(252) == 0 && sooner.Pressed(3) == 1
            && new AxisRange(3, 252, 252).Sensitivity == AxisRange.Linear && new AxisRange(0, 0, 0).Sensitivity == AxisRange.Linear
            && AxisRange.Pedal(3, 252, 100).Center < 252 && AxisRange.Pedal(3, 252, 0).Center > 3,
            "a pedal's sensitivity is where the middle of its calibration is, and is read back from it");
        Check(new WheelSettings(540, 20, true).ToText() == "540,20,on" && WheelSettings.FromText("540,20,on").SpringOn
            && WheelSettings.FromText("2000,300,on").Range == 900 && WheelSettings.FromText("2000,300,on").Force == 100
            && !WheelSettings.FromText("").Any && new WheelSettings(0, -1, false).ToText() == "", "the wheel's settings as text, within its limits");
        Check(!WheelSettings.FromText("540,20").SpringOn && WheelSettings.FromText("540,20").Force == 20
            && WheelSettings.FromText("540,0").Force == WheelSettings.DefaultForce && WheelSettings.FromText("540,-1").ToText() == "540,-1",
            "the wheel's settings from before the spring's switch: the spring off, its force kept");
    }

    // The RS50 (docs/research/rs50.md): its settings' bytes and limits, its input report, its center and what its backup holds.
    static void CheckRs50()
    {
        Func<string, string, FoundDevice> found = (id, name) => new FoundDevice
            { Name = name, PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_" + id };
        Check(DeviceTable.For(found("c276", "RS50 Racing Wheel")).Screen == typeof(DirectDrivePage)
            && DeviceTable.For(found("c272", "RS50 Racing Wheel")).Screen == typeof(DirectDrivePage)
            && DeviceTable.For(found("c272", "G PRO Racing Wheel")) == null && DeviceTable.For(found("c275", "RS50 Racing Wheel")) == null,
            "the RS50 gets its screen, also as a G PRO; a real G PRO and an RS50 in console mode don't");

        Func<int, int, string> encoded = (setting, value) =>
            BitConverter.ToString(DirectDriveSetting.Encode(setting, value, Hex("03000B"))).Replace("-", "");
        Check(encoded(DirectDriveSetting.Range, 900) == "0384" && encoded(DirectDriveSetting.Range, 40) == "005A" && encoded(DirectDriveSetting.Range, 9000) == "0A8C"
            && encoded(DirectDriveSetting.Strength, 80) == "FFFF" && encoded(DirectDriveSetting.Strength, 200) == "FFFF"
            && encoded(DirectDriveSetting.Strength, 0) == "1FFF" && encoded(DirectDriveSetting.Strength, 50) == "9FFF"
            && encoded(DirectDriveSetting.Damping, 100) == "FFFF" && encoded(DirectDriveSetting.Damping, 10) == "199A"
            && encoded(DirectDriveSetting.Filter, 99) == "03000F" && encoded(DirectDriveSetting.AutomaticFilter, 1) == "07000B"
            && encoded(DirectDriveSetting.Brightness, 100) == "0064" && encoded(DirectDriveSetting.LightEffect, 0) == "01",
            "the RS50's settings are never outside its limits, and the filter's other flags stay");
        Check(Enumerable.Range(10, 71).All(tenths => DirectDriveSetting.Decode(DirectDriveSetting.Strength,
                DirectDriveSetting.Encode(DirectDriveSetting.Strength, tenths, null)) == tenths)
            && Enumerable.Range(0, 101).All(percent => DirectDriveSetting.Decode(DirectDriveSetting.TrueForce,
                DirectDriveSetting.Encode(DirectDriveSetting.TrueForce, percent, null)) == percent),
            "the RS50's strength and percentages come back as set");

        var layout = DirectDriveInput.Layout;
        var state = layout.Decode(Hex("0011018081347FFFFF000001800200000000000000020000000000000000").Concat(new byte[1]).ToArray(), 31);
        Check(state.Down == (1L << 0 | 1L << 4 | 1L << 19 | 1L << 26 | 1L << 28 | 1L << 29 | 1L << 30)
            && state.Values.SequenceEqual(new[] { 0x7F34, 0xFFFF, 0, 0x8001, 2 })
            && layout.Decode(new byte[10], 10) == null && layout.Labels.Length == layout.Names.Length
            && layout.Order.OrderBy(button => button).SequenceEqual(Enumerable.Range(0, layout.Names.Length)),
            "the RS50's report: A, the right paddle, reverse, the logo, GR, and up-right on the D-pad; its axes");

        var wheel = new FakeRs50();
        var read = DirectDriveProtocol.Read(wheel);
        Check(read.Profile == 2 && read.Profiles == 5 && read.LeastRange == 90 && read.MostRange == 2700
            && string.Join(" ", read.Values) == "900 50 10 11 0 50 30 4 100 0 50 50 50 50", "the RS50's settings are read");
        for (int axis = 0; axis < DirectDriveSetting.SensitivityAxes; axis++)
            for (int sensitivity = 0; sensitivity <= 100; sensitivity += AxisRange.SensitivityStep)
            {
                DirectDriveProtocol.Write(wheel, read, DirectDriveSetting.Sensitivity + axis, sensitivity);
                var inputs = wheel.Curves[axis].Where((value, place) => place % 2 == 0).ToList();
                Check(read.Values[DirectDriveSetting.Sensitivity + axis] == sensitivity && inputs.SequenceEqual(inputs.OrderBy(value => value))
                    && inputs.Distinct().Count() == inputs.Count && (sensitivity == 50) == (inputs.Count == 0),
                    "a sensitivity on the RS50 is a rising curve, read back as set (axis " + axis + ", " + sensitivity + ")");
            }
        wheel.Curves[0].AddRange(new[] { 0, 0, 0x4000, 0x1000, 0xFFFF, 0xFFFF });
        Check(DirectDriveProtocol.Read(wheel).Values[DirectDriveSetting.Sensitivity] == DirectDriveState.Custom,
            "a curve that isn't G-Lite's is said to be custom");

        wheel.Motor.Drift = 201;
        Check(Refused(() => DirectDriveProtocol.SetCenter(wheel.Behind(5), () => { })) && wheel.Motor.Center == 0x8000,
            "the RS50's center isn't set while the wheel moves");
        wheel.Motor.Drift = 0;
        wheel.Motor.Position = 0x8123;
        Check(DirectDriveProtocol.SetCenter(wheel.Behind(5), () => { }) == 0x8000 && wheel.Motor.Center == 0x8123, "the RS50's center is where it's held");

        var backup = new Backups.Entry { Data = read.Backup() };
        Check(DirectDriveState.BackupProfile(backup) == 2
            && string.Join(" ", DirectDriveState.FromBackup(backup)) == "900 50 10 11 0 50 30 4 100 -1 -1 -1 -1 -1"
            && backup.Data.Keys.All(key => key.Length == 4), "the RS50's backup holds what its profile keeps");
    }

    static void CheckRacingGear(Func<string, int, FoundDevice> found)
    {
        Check(RacingGear.Names.Keys.All(pid => found(pid, 0).IsRacingGear) && !RacingGear.Names.Keys.Intersect(RacingGear.FirmwareIds.Split('|')).Any()
            && RacingGear.Names.Keys.Where(pid => pid != "C24F" && pid != "C276").All(pid => DeviceTable.For(found(pid, 0)) == null)
            && RacingGear.Name("C272", new[] { "", "RS50 Base for PlayStation/PC" }) == "RS50 Racing Wheel"
            && RacingGear.Name("C272", new[] { "PRO Racing Wheel" }) == "G PRO Racing Wheel",
            "every wheel, pedal and shifter is listed, none gets another's screen, and the product name tells an RS50 from a G PRO");
        Check(found("C267", 0).IsInConsoleMode && found("C275", 0).IsInConsoleMode && !found("C276", 0).IsInConsoleMode
            && !found("C29B", 0).IsInConsoleMode, "a wheel in a console's mode is told to choose PC mode");

        CheckRs50();

        var answer = new byte[64];
        Hex("12FF0B12010A0A").CopyTo(answer, 0);
        answer[40] = 0x7F;
        Check(RacingHidpp.Answer(answer, 0xFF, 0x0B, 0x12).Length == 37 && RacingHidpp.Answer(answer, 0xFF, 0x0B, 0x13) == null
            && RacingHidpp.Answer(answer, 0x05, 0x0B, 0x12) == null
            && RacingHidpp.Answer(Hex("12FF0B12").Concat(new byte[60]).ToArray(), 0xFF, 0x0B, 0x12).Length == 16,
            "a direct drive wheel's 64-byte answer, without the zeros past 16 bytes");
        int code = 0;
        try { RacingHidpp.Answer(Hex("12FFFF0B1205").Concat(new byte[58]).ToArray(), 0xFF, 0x0B, 0x12); }
        catch (HidppError ex) { code = ex.Code; }
        Check(code == 5, "a direct drive wheel's 64-byte error");

        var spy = new Recorder(new FakeDirectDrive());
        var report = Report.Build(spy, new FoundDevice { Name = "RS50 Racing Wheel", Kind = "wheel" }, "none");
        Check(spy.Calls.All(call => Report.IsRead(call.Item1, call.Item2, call.Item3))
            && !spy.Calls.Any(call => call.Item1 == 0x8123 || call.Item1 == 0x00C3 || call.Item1 == 0x8133 && call.Item2 != 0)
            && !Report.Reads[0x8139].Contains(1) && !Report.Reads[0x807A].Contains(4) && !Report.Reads[0x812C].Any(fn => fn > 2)
            && report.Contains("8138 rotation range") && report.Contains("pattern 1=") && report.Contains(" AB\r\n"),
            "a wheel's report only reads, never its force feedback, and has its long answers whole");

        var record = new InputRecord();
        Check(record.Report() == "nothing received\r\n", "nothing received from a joystick yet");
        record.Add(Hex("000880"), new int[0]);
        record.Add(Hex("00FF10"), new[] { 3 });
        record.Add(Hex("000820"), new[] { 1, 3 });
        Check(record.Report() == "last=00 08 20\r\nlowest=00 08 10\r\nhighest=00 FF 80\r\nbuttons, in the order pressed: 3 1\r\n",
            "a joystick's messages: each byte's ends and the buttons pressed");
    }

    class UnreachableKeyboard : FakeHidpp
    {
        public bool Unreachable;

        protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
        {
            if (Unreachable) throw new TimeoutException("a keyboard the test can't reach");
            return base.Send(featureIndex, fn, parameters);
        }
    }

    // Opening times out in Opened (the Game mode keys), so a send's work never runs: the flag set for it is cleared all the same, on a
    // page without a window handle (in the tray) too, and a later frame reaches the keyboard.
    static void CheckKeyboardOpenFailure()
    {
        var device = DemoDevices.Scan().First(found => found.Key == "demo|keyboard");
        Settings.Set("gamemode." + device.SettingsKey, GameModeKeys.ToText(new[] { 0x2B }));
        var instance = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        Func<string, System.Reflection.FieldInfo> field = name => typeof(KeyboardPage).GetField(name, instance);
        Func<KeyboardPage, string, object[], bool> queues = (page, name, arguments) =>
        {
            var before = page.Queue;
            typeof(KeyboardPage).GetMethod(name, instance).Invoke(page, arguments);
            bool queued = page.Queue != before;
            page.Queue.Wait(5000);
            return queued;
        };

        var keyboard = new UnreachableKeyboard { Unreachable = true };
        using (var page = (KeyboardPage)DeviceTable.For(device).Make(device, keyboard))
        {
            ((Lighting)field("current").GetValue(page)).Effect = 0xE5;
            Check(queues(page, "Animate", new object[] { false }) && !(bool)field("sending").GetValue(page) && !page.IsHandleCreated,
                "a frame that couldn't open the keyboard doesn't stay marked as being sent");
            Check(!queues(page, "Tick", new object[0]) && (DateTime)field("nextTry").GetValue(page) > DateTime.UtcNow.AddSeconds(3),
                "the next try after that waits 5 s");
            keyboard.Unreachable = false;
            ((ScreenSettings)field("setup").GetValue(page)).PauseWhenLocked = false;
            field("nextTry").SetValue(page, DateTime.MinValue);
            Check(queues(page, "Tick", new object[0]) && keyboard.Frames > 0 && !(bool)field("sending").GetValue(page),
                "after that wait, the timer's next frame reaches the keyboard once it answers again");
            // As many as KeyLights tries, so the frame fails and the next one goes through.
            keyboard.BusyFrames = 20;
            field("sentColors").SetValue(page, null);
            int framesBefore = keyboard.Frames;
            Check(queues(page, "Animate", new object[] { false }) && keyboard.BusyFrames == 0 && keyboard.Frames == framesBefore
                && !(bool)field("sending").GetValue(page) && !(bool)field("claimed").GetValue(page) && field("sentColors").GetValue(page) == null
                && (DateTime)field("nextTry").GetValue(page) > DateTime.UtcNow.AddSeconds(3),
                "a frame the keyboard refuses isn't left marked as being sent, and everything is sent again after the wait");
            field("nextTry").SetValue(page, DateTime.MinValue);
            Check(queues(page, "Tick", new object[0]) && keyboard.Frames > framesBefore, "the frame after a refused one reaches the keyboard");
        }
        using (var page = (KeyboardPage)DeviceTable.For(device).Make(device, new UnreachableKeyboard { Unreachable = true }))
        {
            var lighting = (Lighting)field("current").GetValue(page);
            lighting.Effect = 0x01;
            lighting.Idle = lighting.Sleep = 0;
            field("dirty").SetValue(page, true);
            field("claimed").SetValue(page, true);
            field("watchTicks").SetValue(page, 5);
            Check(queues(page, "Watch", new object[0]) && !(bool)field("watching").GetValue(page),
                "a check of the lighting that couldn't open the keyboard doesn't stay marked as running");
        }
        Settings.Remove("gamemode." + device.SettingsKey);
    }

    // The G515 RAPID TKL's save refuses what it can't check (docs/G515-RAPID.md), reads a directory with or without the G515's ending
    // FF, and a backup mends a save that stopped between the profile and the directory.
    static void CheckRapidSaves()
    {
        const int rapidLength = G515Profile.RapidLength;
        var keyboard = FakeG915.RapidTkl();
        var lighting = new Lighting { Effect = 0x01, Color = 0x30D050, Dim = 50 };
        var running = G515Profile.ReadRunning(keyboard, 1, rapidLength);
        Check(running.Entry.File == 0x08 && running.Directory.Length == 46 && running.Profile.Length == 0x6D
            && G515Profile.ReadRunning(FakeG915.RapidTkl(false), 1, rapidLength).Directory.Length == 45,
            "the Rapid's directory is read whole, with its ending FF or without");

        Check(Refused(() => G515Profile.ReadRunning(keyboard, 2, rapidLength)), "a save refuses when the keyboard switched profiles");
        keyboard.RunningEntry = 0;
        Check(Refused(() => G515Profile.ReadRunning(keyboard, 0, rapidLength)),
            "a save refuses when the keyboard names no profile among several");
        keyboard.RunningEntry = 1;

        var broken = FakeG915.RapidTkl();
        broken.Files[0x0000][20] ^= 1;
        Check(Refused(() => G515Profile.ReadRunning(broken, 1, rapidLength)), "a save refuses a directory whose CRC32 doesn't check");

        var halfway = FakeG915.RapidTkl();
        var backup = (byte[])halfway.Files[0x0008].Clone();
        halfway.Files[0x0008] = G515Profile.BuildRapid(backup, lighting);
        Check(Refused(() => G515Profile.ReadRunning(halfway, 1, rapidLength)), "a save refuses a profile that doesn't match its entry");
        var mending = G515Profile.ReadRunning(halfway, 1, rapidLength, backup);
        G515Profile.StoreRunning(halfway, mending, backup);
        Check(halfway.Files[0x0008].SequenceEqual(backup) && G515Profile.ReadRunning(halfway, 1, rapidLength).Profile.SequenceEqual(backup),
            "a backup mends a save that stopped before the directory");
        // A restore stopped there: the directory lists a profile no backup holds.
        var older = G515Profile.BuildRapid(backup, new Lighting { Effect = 0x01, Color = 0x123456 });
        halfway.Files[0x0008] = (byte[])older.Clone();
        G515Profile.StoreRunning(halfway, G515Profile.ReadRunning(halfway, 1, rapidLength, older), older);
        Check(G515Profile.ReadRunning(halfway, 1, rapidLength).Profile.SequenceEqual(older),
            "a restore that stopped before the directory is mended by the same restore again");
        halfway.Files.Remove(0x0008);
        Check(Refused(() => G515Profile.ReadRunning(halfway, 1, rapidLength)), "a save refuses a profile that doesn't read");
        G515Profile.StoreRunning(halfway, G515Profile.ReadRunning(halfway, 1, rapidLength, older), older);
        Check(G515Profile.ReadRunning(halfway, 1, rapidLength).Profile.SequenceEqual(older), "a backup mends a profile that doesn't read");
        var elsewhere = (byte[])backup.Clone();
        elsewhere[G515Profile.RecordsAt] = 0xFF;
        Check(Refused(() => G515Profile.BuildRapid(elsewhere, lighting)), "a lighting save refuses a profile with no light records where they go");

        var saved = G515Profile.BuildRapid(running.Profile, lighting);
        G515Profile.StoreRunning(keyboard, running, saved);
        Check(keyboard.Files[0x0008].SequenceEqual(saved) && G515Profile.ValidDirectory(keyboard.Files[0x0000])
            && saved.Skip(2).Take(4).SequenceEqual(running.Profile.Skip(2).Take(4)) && keyboard.RunningEntry == 1,
            "a save writes the profile, the directory with its CRC32s, keeps the idle times and runs the profile");
        Check(Refused(() => G515Profile.ReadRunning(FakeG915.G915X(), 1, rapidLength)), "the Rapid's save refuses a G915 X's profile");
    }

    // The G515 RAPID TKL's analog switches (docs/G515-RAPID.md, "The Analog view"), on a fake built from its 09:30 report: the live
    // tags' bytes and OpenLogi's golden commit, what each profile shows, what a save writes into P1, P2 and P3, and FN+F5 refused.
    static void CheckRapidAnalog()
    {
        var golden = FakeHidpp.Hex("005b00140114021403140414051406140714081409140a140b140c140d140e140f14101411141214131414141514161417141814190c"
            + "1a141b141c141d141e141f1420142114221423142414251426142714281429142a142b142c142d142e142f1430143114321433143414351436143714381439"
            + "143a143b143c143d143e143f1440144114421443144414451446144714481449144a144b144c144d144e144f145014511454145614571466146714681469"
            + "146e146f14");
        Check(golden.Length == 184 && G515Profile.Crc32(golden) == 0xBF332F86
            && Analog.Commit(0, golden).SequenceEqual(FakeHidpp.Hex("1B0800020000B8BF332F86")),
            "an analog tag is committed as G HUB does (OpenLogi's golden: 1B 08 00 02 00 00 B8 BF 33 2F 86)");

        var keyboard = FakeG915.RapidTklReport();
        var keys = Analog.Keys(keyboard);
        var perKeyFile = keyboard.Files[0x000F];
        var tag = Analog.Tag(keys, 0x0D);
        Check(keys.Count == 102 && tag.Length == 206 && tag[0] == 0x00 && tag[1] == 0x66 && tag[2] == 0x00 && tag[3] == 0x0D
            && Enumerable.Range(0, 102).All(i => tag[2 + 2 * i] == perKeyFile[2 + 2 * i]) && Analog.Top(keyboard) == 25,
            "the analog keys are the 102 non-empty 0x1B10 indexes, the ids of the report's file 0F, and 0x1B08 fn 0 gives 2.5 mm");

        var settings = new AnalogSettings { Actuation = 12, RapidTrigger = true, Distance = 3 };
        Analog.SetLive(keyboard, settings, Analog.Top(keyboard));
        Check(keyboard.RapidTrigger && keyboard.LiveTags[0].SequenceEqual(Analog.Tag(keys, 12)) && keyboard.LiveTags[1].SequenceEqual(Analog.Tag(keys, 3)),
            "set live: Rapid Trigger switched on, tag 0 every key at the actuation point, tag 1 at the distance");
        Analog.SetLive(keyboard, new AnalogSettings { Actuation = 12 }, Analog.Top(keyboard));
        Check(!keyboard.RapidTrigger && keyboard.LiveTags[1].SequenceEqual(new byte[2]), "Rapid Trigger off: switched off and an empty tag 1");
        Analog.SetLive(keyboard, new AnalogSettings { Actuation = 200 }, Analog.Top(keyboard));
        Check(keyboard.LiveTags[0].SequenceEqual(Analog.Tag(keys, 25)), "an actuation point past 0x1B08 fn 0's top is sent at the top");

        Func<int, AnalogSettings> shown = entry =>
        {
            keyboard.RunningEntry = entry;
            return Analog.Read(keyboard, G515Profile.ReadRunning(keyboard, entry, G515Profile.RapidLength));
        };
        var first = shown(1);
        var second = shown(2);
        var third = shown(3);
        Check(first.Actuation == 0x0D && first.PerKey && !first.RapidTrigger
            && second.Actuation == 0x0A && !second.PerKey && !second.RapidTrigger
            && third.Actuation == 0x0F && third.RapidTrigger && third.Distance == 4,
            "each profile shows its per-key file's most common value or 0x5B, Rapid Trigger and the distance from the file 0x5F names");

        Func<int, AnalogSettings, byte[]> save = (entry, saving) =>
        {
            keyboard.RunningEntry = entry;
            var before = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
            int profileFile = OnboardEntry.Read(keyboard.Files[0x0000]).First(candidate => candidate.Number == entry).File;
            var running = G515Profile.ReadRunning(keyboard, entry, G515Profile.RapidLength);
            byte[] directory;
            var saved = Analog.Prepare(keyboard, running, saving, out directory);
            G515Profile.StoreRunning(keyboard, running, saved, directory);
            var entries = OnboardEntry.Read(keyboard.Files[0x0000]);
            bool rest = saved.Take(0x5B).SequenceEqual(before[profileFile].Take(0x5B)) && saved.Skip(0x61).SequenceEqual(before[profileFile].Skip(0x61))
                && keyboard.Files[profileFile].SequenceEqual(saved) && G515Profile.ValidDirectory(keyboard.Files[0x0000])
                && entries.First(candidate => candidate.File == profileFile).Checksum == G515Profile.Crc32(saved)
                && OnboardEntry.Read(before[0x0000]).Where(listed => listed.File != profileFile)
                    .All(listed => keyboard.Files[listed.File].SequenceEqual(before[listed.File]))
                && entries.All(listed => OnboardEntry.Fits(entries.Where(candidate => candidate != listed), listed.File, listed.Length)
                    && listed.Checksum == G515Profile.Crc32(keyboard.Files[listed.File]))
                && Analog.Read(keyboard, G515Profile.ReadRunning(keyboard, entry, G515Profile.RapidLength)).Distance
                    == (saving.RapidTrigger ? saving.Distance : 4) && keyboard.RunningEntry == entry;
            return rest ? saved : null;
        };
        var savedFirst = save(1, new AnalogSettings { Actuation = 15, RapidTrigger = true, Distance = 2 });
        var savedSecond = save(2, new AnalogSettings { Actuation = 7 });
        var thirdBackup = new Dictionary<string, byte[]>
        {
            { "0000", keyboard.Files[0x0000] }, { "000A", keyboard.Files[0x000A] }, { "000B", keyboard.Files[0x000B] }
        };
        var savedThird = save(3, new AnalogSettings { Actuation = 18, RapidTrigger = true, Distance = 6 });
        Check(savedFirst != null && savedFirst.Skip(0x5B).Take(6).SequenceEqual(FakeHidpp.Hex("0F01FFFF0005"))
            && savedSecond != null && savedSecond.Skip(0x5B).Take(6).SequenceEqual(FakeHidpp.Hex("0700FFFFFFFF"))
            && savedThird != null && savedThird.Skip(0x5B).Take(6).SequenceEqual(FakeHidpp.Hex("1201FFFF0006")),
            "an analog save writes 0x5B and 0x5C, clears 0x5D, names a new distance file at 0x5F, keeps every other byte and file, and"
                + " writes the entries' CRC32s and the directory's");
        // The report's files take 08 to 0C and 0F to 10: P1's distances go to 0D, and its save takes away entry 06, its per-key points;
        // P3's then take 0F and the number 06, and its entry 04 goes.
        var listedAfter = OnboardEntry.Read(keyboard.Files[0x0000]);
        Check(listedAfter.Select(entry => entry.Number).SequenceEqual(new[] { 1, 2, 3, 5, 6 })
            && listedAfter.First(entry => entry.Number == 5).File == 0x0D && listedAfter.First(entry => entry.Number == 6).File == 0x0F
            && keyboard.Files[0x0000].Skip(listedAfter[4].At).Take(5).SequenceEqual(FakeHidpp.Hex("061B0840BE"))
            && keyboard.Files[0x000F].SequenceEqual(Analog.Tag(Enumerable.Range(0, 0x57).Concat(Enumerable.Range(0x64, 7)).ToList(), 6)),
            "the distances go to free sectors, on the factory file's keys, and the entries only the saved profile named are gone");

        // Restoring P3's backup writes its distances again, as the directory no longer lists them; without them it's refused.
        var restoring = G515Profile.ReadRunning(keyboard, 3, G515Profile.RapidLength);
        byte[] restoredDirectory;
        var incomplete = thirdBackup.Where(pair => pair.Key != "000B").ToDictionary(pair => pair.Key, pair => pair.Value);
        Check(Refused(() => Analog.PrepareRestore(keyboard, restoring, thirdBackup["000A"], incomplete, out restoredDirectory)),
            "a backup without the distances the keyboard no longer has is refused");
        var restored = Analog.PrepareRestore(keyboard, restoring, thirdBackup["000A"], thirdBackup, out restoredDirectory);
        G515Profile.StoreRunning(keyboard, restoring, restored, restoredDirectory);
        var restoredRead = shown(3);
        Check(restoredRead.Actuation == 0x0F && restoredRead.RapidTrigger && restoredRead.Distance == 4
            && OnboardEntry.Read(keyboard.Files[0x0000]).Count == 5, "a restored profile has its distance back");

        // A link to an entry not listed, saved at the 0.4 mm it shows as: a file is written for it.
        var dangling = FakeG915.RapidTklReport();
        dangling.RunningEntry = 2;
        var unlinked = G515Profile.ReadRunning(dangling, 2, G515Profile.RapidLength);
        var unlinkedProfile = (byte[])unlinked.Profile.Clone();
        FakeHidpp.Hex("01FFFF0033").CopyTo(unlinkedProfile, 0x5C);
        G515Profile.StoreRunning(dangling, unlinked, unlinkedProfile);
        unlinked = G515Profile.ReadRunning(dangling, 2, G515Profile.RapidLength);
        byte[] danglingDirectory;
        var relinked = Analog.Prepare(dangling, unlinked, new AnalogSettings { Actuation = 9, RapidTrigger = true, Distance = 4 }, out danglingDirectory);
        Check(Analog.Read(dangling, unlinked).Distance == 4 && relinked.Skip(0x5B).Take(6).SequenceEqual(FakeHidpp.Hex("0901FFFF0005"))
            && OnboardEntry.Read(danglingDirectory).Count == 6, "a distance file the keyboard doesn't list is written again");

        // A PRO X TKL RAPID, 4.0 mm the top, its factory distance 0.5 mm: Rapid Trigger turned on names the factory file only at 0.5 mm.
        var proRapid = FakeG915.RapidTklReport();
        proRapid.AnalogInfo = FakeHidpp.Hex("01058028");
        var factoryDistances = proRapid.Files[0x0104];
        for (int i = 3; i < factoryDistances.Length; i += 2) factoryDistances[i] = 5;
        proRapid.RunningEntry = 2;
        var proRunning = G515Profile.ReadRunning(proRapid, 2, G515Profile.RapidLength);
        byte[] proDirectory;
        Func<int, string> proLink = distance => BitConverter.ToString(Analog.Prepare(proRapid, proRunning,
            new AnalogSettings { Actuation = 40, RapidTrigger = true, Distance = distance }, out proDirectory), 0x5B, 6);
        Check(Analog.Top(proRapid) == 40 && Analog.Top(FakeG915.G512XAnalog()) == 40 && Analog.Read(proRapid, proRunning).Distance == 5
            && proLink(5) == "28-01-FF-FF-01-04" && proLink(4) == "28-01-FF-FF-00-05" && Analog.MostCommon(proRapid.Files[0x000D]) == 4,
            "the top is read from version 0 and 1 of 0x1B08, and a distance is saved apart when the factory file holds another");
        var kept = AnalogSettings.FromText("35 1 6");
        Check(kept.ToText() == "35 1 6" && kept.Entry == 0 && AnalogSettings.FromText(null) == null && AnalogSettings.FromText("35 1") == null,
            "the analog settings G-Lite keeps read back as they were");

        // P1's backup names the per-key points of entry 06: with another file under that number, it's refused.
        var perKeyBackup = new Dictionary<string, byte[]> { { "0000", dangling.Files[0x0000] }, { "0008", dangling.Files[0x0008] } };
        dangling.RunningEntry = 1;
        var perKeyRunning = G515Profile.ReadRunning(dangling, 1, G515Profile.RapidLength);
        perKeyRunning.Directory = (byte[])perKeyRunning.Directory.Clone();
        perKeyRunning.Directory[OnboardEntry.Read(perKeyRunning.Directory).First(entry => entry.Number == 6).At + 5] ^= 1;
        byte[] perKeyDirectory;
        Check(Refused(() => Analog.PrepareRestore(dangling, perKeyRunning, dangling.Files[0x0008], perKeyBackup, out perKeyDirectory)),
            "a backup whose per-key points the keyboard no longer has is refused");

        // Two profiles naming one file: a save for one leaves it to the other.
        var shared = FakeG915.RapidTklReport();
        shared.RunningEntry = 2;
        var sharing = G515Profile.ReadRunning(shared, 2, G515Profile.RapidLength);
        var sharingProfile = (byte[])sharing.Profile.Clone();
        FakeHidpp.Hex("01FFFF0004").CopyTo(sharingProfile, 0x5C);
        G515Profile.StoreRunning(shared, sharing, sharingProfile);
        sharing = G515Profile.ReadRunning(shared, 2, G515Profile.RapidLength);
        byte[] sharedDirectory;
        var unshared = Analog.Prepare(shared, sharing, new AnalogSettings { Actuation = 10, RapidTrigger = true, Distance = 2 }, out sharedDirectory);
        G515Profile.StoreRunning(shared, sharing, unshared, sharedDirectory);
        shared.RunningEntry = 3;
        Check(OnboardEntry.Read(shared.Files[0x0000]).Count == 6
            && Analog.Read(shared, G515Profile.ReadRunning(shared, 3, G515Profile.RapidLength)).Distance == 4,
            "a distance file another profile names stays listed");

        keyboard.RunningEntry = Analog.Customizable;
        var beforeRefused = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
        Check(Refused(() => G515Profile.ReadRunning(keyboard, 1, G515Profile.RapidLength))
            && Refused(() => G515Profile.ReadRunning(keyboard, 0, G515Profile.RapidLength))
            && keyboard.Files.All(file => file.Value.SequenceEqual(beforeRefused[file.Key])),
            "an analog save is refused on FN+F5, nothing written");
    }

    // Keys with their own actuation point and Rapid Trigger: what is sent live, saved to new files, read back and restored; then the file
    // G HUB wrote for #71's keys, by its control indexes.
    static void CheckOwnKeys()
    {
        Func<int, int, int, OwnKey> own = (usage, point, travel) => new OwnKey
        {
            Id = GameModeKeys.LightingId(usage), Actuation = point, RapidTrigger = travel > 0, Distance = travel > 0 ? travel : 4
        };
        const int CapsLock = 0x39, Enter = 0x28, LeftCtrl = 0xE0, PageDown = 0x4E, Right = 0x4F, Left = 0x50, Down = 0x51, Up = 0x52;
        var keyboard = FakeG915.RapidTklReport();
        var keys = Analog.Keys(keyboard);
        var ids = Analog.KeyIds(keyboard);
        // #71: Caps Lock is index 24, Enter 3C.
        Func<int, int> pointOf = key => key == 0x24 ? 4 : key == 0x3C ? 25 : 10, travelOf = key => key == 0x24 ? 2 : key == 0x3C ? 0 : 3;
        var settings = new AnalogSettings
        {
            Actuation = 10, RapidTrigger = true, Distance = 3, PerKey = true, Keys = new List<OwnKey> { own(CapsLock, 4, 2), own(Enter, 25, 0) }
        };
        Analog.SetLive(keyboard, settings, 25);
        Check(keyboard.RapidTrigger && keyboard.LiveTags[0].SequenceEqual(Analog.Tag(keys, pointOf))
            && keyboard.LiveTags[1].SequenceEqual(Analog.Tag(keys.Where(key => key != 0x3C).ToList(), travelOf)),
            "keys with their own values are sent with them, one with Rapid Trigger off left out of tag 1");
        var oneKey = new AnalogSettings { Actuation = 10, PerKey = true, Keys = new List<OwnKey> { own(CapsLock, 10, 2) } };
        Analog.SetLive(keyboard, oneKey, 25);
        Check(keyboard.RapidTrigger && keyboard.LiveTags[1].SequenceEqual(FakeHidpp.Hex("00012402")),
            "Rapid Trigger on one key only: switched on, with that key alone in tag 1");
        var hidden = settings.Clone();
        hidden.PerKey = false;
        Analog.SetLive(keyboard, hidden, 25);
        Check(keyboard.LiveTags[0].SequenceEqual(Analog.Tag(keys, 10)) && keyboard.LiveTags[1].SequenceEqual(Analog.Tag(keys, 3)),
            "with Per key off, every key follows the values for all");

        Check(settings.ToText() == "10 1 3 54:4:2 37:25:0" && AnalogSettings.FromText(settings.ToText()).ToText() == settings.ToText()
            && AnalogSettings.FromText(settings.ToText()).SameAs(settings, ids) && hidden.ToText() == "10 1 3"
            && AnalogSettings.FromText("10 1 3 54:4") == null, "the keys' own values are kept as text, those shown as every key's left out");

        Func<int, G515Profile.RunningProfile> running = entry =>
        {
            keyboard.RunningEntry = entry;
            return G515Profile.ReadRunning(keyboard, entry, G515Profile.RapidLength);
        };
        Func<AnalogSettings, byte[]> save = saving =>
        {
            byte[] directory;
            var before = running(2);
            var profile = Analog.Prepare(keyboard, before, saving, out directory);
            G515Profile.StoreRunning(keyboard, before, profile, directory);
            var entries = OnboardEntry.Read(keyboard.Files[0x0000]);
            Check(G515Profile.ValidDirectory(keyboard.Files[0x0000]) && entries.All(listed =>
                OnboardEntry.Fits(entries.Where(candidate => candidate != listed), listed.File, listed.Length)
                    && listed.Checksum == G515Profile.Crc32(keyboard.Files[listed.File])), "a per-key save leaves a directory whose files check");
            return profile.Skip(0x5B).Take(6).ToArray();
        };
        var links = save(settings);
        var saved = Analog.Read(keyboard, running(2));
        var listedFiles = OnboardEntry.Read(keyboard.Files[0x0000]);
        var pointsEntry = listedFiles.First(entry => entry.Number == links[3]);
        Check(links[0] == 10 && links[1] == 1 && links[2] == 0 && links[4] == 0 && links[3] != links[5] && listedFiles.Count == 7
            && keyboard.Files[0x0000][pointsEntry.At + 3] == 0x00 && keyboard.Files[pointsEntry.File].SequenceEqual(Analog.Tag(keys, pointOf)),
            "a save writes the points and the distances to two new files, the points' with the flags G HUB gives them");
        Check(saved.SameAs(settings, ids) && saved.PerKey && saved.Keys.Count == 2 && saved.Actuation == 10 && saved.RapidTrigger && saved.Distance == 3,
            "saved keys read back with their own values");
        Check(save(saved).SequenceEqual(links) && OnboardEntry.Read(keyboard.Files[0x0000]).Count == 7, "saved again unchanged, no file is written");

        var backup = running(2);
        var backupData = OnboardEntry.Read(backup.Directory).ToDictionary(entry => entry.File.ToString("X4"), entry => (byte[])keyboard.Files[entry.File].Clone());
        backupData["0000"] = backup.Directory;
        Check(save(new AnalogSettings { Actuation = 9 }).SequenceEqual(FakeHidpp.Hex("0900FFFF00").Concat(new[] { links[5] }))
            && OnboardEntry.Read(keyboard.Files[0x0000]).Count == 6, "with no key of its own, the points' file is no longer named nor listed");
        byte[] restoredDirectory;
        var restoring = running(2);
        var restored = Analog.PrepareRestore(keyboard, restoring, backup.Profile, backupData, out restoredDirectory);
        G515Profile.StoreRunning(keyboard, restoring, restored, restoredDirectory);
        Check(Analog.Read(keyboard, running(2)).SameAs(settings, ids), "a backup brings the keys' own values back");

        // A save stopped before the profile and the directory leaves the keyboard as it was, and the next one goes through.
        var stopped = keyboard.Files[0x0000];
        Analog.Prepare(keyboard, running(2), new AnalogSettings { Actuation = 12, RapidTrigger = true, Distance = 5, PerKey = true, Keys = settings.Keys },
            out restoredDirectory);
        Check(keyboard.Files[0x0000].SequenceEqual(stopped) && Analog.Read(keyboard, running(2)).SameAs(settings, ids),
            "a save stopped after its new files changes nothing the keyboard uses");

        // P1's backup from before 0.1.34, without G HUB's per-key points: they stay listed, so it still restores.
        var older = FakeG915.RapidTklReport();
        older.RunningEntry = 1;
        var olderRunning = G515Profile.ReadRunning(older, 1, G515Profile.RapidLength);
        var olderBackup = new Dictionary<string, byte[]> { { "0000", olderRunning.Directory }, { "0008", olderRunning.Profile } };
        var needed = Analog.NeededBy(olderBackup, olderRunning.Profile).ToList();
        var flat = Analog.Prepare(older, olderRunning, new AnalogSettings { Actuation = 9 }, out restoredDirectory, null, needed);
        G515Profile.StoreRunning(older, olderRunning, flat, restoredDirectory);
        olderRunning = G515Profile.ReadRunning(older, 1, G515Profile.RapidLength);
        Check(needed.Count == 1 && Analog.PrepareRestore(older, olderRunning, olderBackup["0008"], olderBackup, out restoredDirectory, needed)
            .SequenceEqual(olderBackup["0008"]), "an older backup without the per-key points still restores after a save");

        // Both links naming one entry, and a distances file that lists keys at 0.
        var twice = (byte[])olderBackup["0008"].Clone();
        FakeHidpp.Hex("0100060006").CopyTo(twice, 0x5C);
        Check(Analog.NamedEntries(olderBackup["0000"], twice).Count == 1, "an entry named twice is taken once");
        G515Profile.StoreRunning(older, olderRunning, twice);
        olderRunning = G515Profile.ReadRunning(older, 1, G515Profile.RapidLength);
        Analog.Prepare(older, olderRunning, new AnalogSettings { Actuation = 9, RapidTrigger = true, Distance = 2 }, out restoredDirectory);
        Check(OnboardEntry.Read(restoredDirectory).All(entry => entry.Number != 6), "a profile naming one entry twice saves");
        var zeros = Analog.Tag(Analog.Keys(older), key => key == 0x24 ? 3 : 0);
        var zeroEntry = OnboardEntry.Read(older.Files[0x0000]).First(entry => entry.Number == 6);
        older.Files[zeroEntry.File] = zeros;
        FakeHidpp.Hex("01FFFF0006").CopyTo(twice, 0x5C);
        older.Files[0x0000] = G515Profile.WithChecksum(older.Files[0x0000], zeroEntry, zeros);
        olderRunning = G515Profile.ReadRunning(older, 1, G515Profile.RapidLength);
        G515Profile.StoreRunning(older, olderRunning, twice);
        var zeroRead = Analog.Read(older, G515Profile.ReadRunning(older, 1, G515Profile.RapidLength));
        Check(!zeroRead.RapidTrigger && zeroRead.Distance == 4 && zeroRead.Keys.Count == 1 && zeroRead.Keys[0].Distance == 3,
            "a key listed at 0 has Rapid Trigger off, and the distance for every key starts from the factory's");

        save(oneKey);
        saved = Analog.Read(keyboard, running(2));
        Check(saved.SameAs(oneKey, ids) && !saved.RapidTrigger && saved.Keys.Count == 1 && saved.Keys[0].RapidTrigger,
            "Rapid Trigger saved for one key reads back as that key's alone");

        // A letter pressed after Add is the key that types it here, not the one that does on a US layout.
        Check(Enumerable.Range(0x04, 26).All(usage =>
        {
            var typed = GameModeKeys.Typed(usage);
            return typed == null || typed[0] < 'A' || typed[0] > 'Z' || GameModeKeys.Pressed((System.Windows.Forms.Keys)typed[0], false) == usage;
        }) && GameModeKeys.Pressed(System.Windows.Forms.Keys.Divide, true) == Bindings.Usage(System.Windows.Forms.Keys.Divide),
            "a key pressed is found where Windows' keyboard layout has it");

        // #71: eight keys at 2.5 mm, the others at 1.0, the indexes with no key of the picture at 1.5.
        var issueKeys = new[] { 0x24, 0x3C, 0x42, 0x52, 0x53, 0x54, 0x55, 0x56 };
        var controls = GameModeKeys.Controls(keyboard);
        var file = Analog.Tag(keys, key => issueKeys.Contains(key) ? 25 : GameModeKeys.LightingId(GameModeKeys.ControlUsage(controls[key])) < 0 ? 15 : 10);
        var issue = running(1);
        var issueEntry = Analog.NamedEntries(issue.Directory, issue.Profile).Single();
        keyboard.Files[issueEntry.File] = file;
        keyboard.Files[0x0000] = G515Profile.WithChecksum(issue.Directory, issueEntry, file);
        var read = Analog.Read(keyboard, running(1));
        Check(read.Actuation == 10 && !read.RapidTrigger && read.Keys.All(key => key.Actuation == 25 && !key.RapidTrigger)
            && new HashSet<int>(read.Keys.Select(key => key.Id)).SetEquals(new[] { CapsLock, Enter, LeftCtrl, PageDown, Down, Right, Up, Left }
                .Select(GameModeKeys.LightingId)), "G HUB's per-key points (#71) show on the keys they were set on");
    }

    // The G715's format 5 profile, with its lighting: Static over the factory profile gives the records and flags of a real saved one.
    static void CheckG715Saves()
    {
        var keyboard = FakeG915.G715();
        var kind = KeyboardKinds.For(new FoundDevice { Name = "G715 Wireless Gaming Keyboard", Kind = "keyboard", Features = new[] { 0x8100 } });
        Check(kind.Profile && kind.SavesReportRate && kind.GShift && kind.ButtonSlots == 12, "the G715 saves its lighting, F keys and report rate");
        int sector, buttons;
        var saved = G915Lighting.ReadProfile(keyboard, out sector, out buttons, 5);
        var factory = MouseProtocol.ReadSector(keyboard, 0x101, 255);
        Check(MouseProtocol.Valid(factory) && G915Lighting.Decode(factory, 0, false, 5) == null, "the G715's factory lighting isn't shown as its second record's");
        var lighting = G915Lighting.Decode(saved, 0, false, 5);
        Check(lighting.Effect == 0x01 && lighting.Color == 0xF552FF && lighting.Idle == 0 && lighting.Sleep == 300, "the G715's saved Static is read, its dim time never");
        var clusters = G915Lighting.Clusters(keyboard);
        var built = G915Lighting.Build(factory, clusters, lighting, null, true, 5);
        Check(built.Skip(0xD0).Take(45).SequenceEqual(saved.Skip(0xD0).Take(45)) && MouseProtocol.Valid(built)
            && Enumerable.Range(0, 0xD0).All(at => built[at] == factory[at]), "Static saved on a G715 gives a real saved profile's records and flags");
        Check(G915Lighting.Build(saved, clusters, lighting, null, true, 5).SequenceEqual(saved), "a dim time of never stays");
        foreach (byte id in new byte[] { 0x00, 0x0A, 0x15, 0x16, 0x17 })
        {
            var wanted = new Lighting { Effect = id, Color = 0x3080FF, Period = id == 0x17 ? 20 : 4000, Direction = id == 0x16 ? 6 : 1, Dim = 25, Idle = 120, Sleep = 600 };
            var effect = G515Profile.EffectById(id);
            var back = G915Lighting.Decode(G915Lighting.Build(saved, clusters, wanted, null, true, 5), 0, false, 5);
            Check(back != null && back.Effect == id && back.Idle == 120 && back.Sleep == 600 && (!effect.Color || back.Color == 0x3080FF)
                && (!effect.Speed || back.Period == Math.Min(effect.MaxPeriod, Math.Max(effect.MinPeriod, wanted.Period)))
                && (!effect.Direction || back.Direction == 6), effect.Name + " saved on a G715 reads back");
        }
        var ripple = G915Lighting.Build(saved, clusters, new Lighting { Effect = 0x17, Color = 0x3080FF, Period = 20 }, null, true, 5);
        Check(ripple[0xDB] == 0x17 && ripple[0xD0] == 0x01, "Ripple goes on the G715's keys, Static on its edge");
        var mixed = (byte[])saved.Clone();
        mixed[0xD1] ^= 0xFF;
        Check(G915Lighting.Decode(mixed, 0, false, 5) == null, "an edge colour of its own isn't shown as the keys'");
        Check(G915Lighting.FactoryLighting(keyboard, 1, saved, 5).Skip(0xD0).Take(45).SequenceEqual(factory.Skip(0xD0).Take(45)),
            "the G715's factory lighting comes back with its flags");
    }

    // The PRO X TKL's format 5 profile (#74): F1 to F12 and the report rate written, every other byte kept; a write cut halfway put
    // back; a profile with a bad checksum never written again but by a backup.
    static void CheckProXTklSaves()
    {
        var keyboard = FakeG915.ProXTkl();
        var kind = KeyboardKinds.For(new FoundDevice { Name = "PRO X TKL LIGHTSPEED", Kind = "keyboard", Features = new[] { 0x8100 } });
        Check(kind.Profile && !kind.GShift && kind.SavesReportRate && kind.ButtonSlots == 12 && kind.BrightnessLevels.Contains(12) && KeyboardKinds.G915Tkl.ButtonSlots == 15
            && !KeyboardKinds.For(new FoundDevice { Name = "PRO X TKL RAPID", Kind = "keyboard", Features = new[] { 0x8101 } }).Profile,
            "the PRO X TKL saves its lighting, F keys and report rate, without G-Shift");
        int sector, buttons;
        Check(Refused(() => G915Lighting.ReadProfile(keyboard, out sector)), "a format 5 keyboard profile is refused where format 4 is expected");
        var profile = G915Lighting.ReadProfile(keyboard, out sector, out buttons, kind.ProfileFormat);
        var keysWere = G915Lighting.ReadButtons(profile, 12);
        var keys = Bindings.Copy(keysWere);
        keys[11] = Hex("80020105");
        var built = G915Lighting.WithReportRate(G915Lighting.WithButtons(profile, keys, keysWere), 500);
        Check(sector == 1 && buttons == 12 && G915Lighting.ReportRate(profile) == 1000 && G915Lighting.ReportRate(built) == 500
            && built[0] == 2 && MouseProtocol.Valid(built) && built.Skip(0x4C).Take(4).SequenceEqual(Hex("80020105"))
            && Enumerable.Range(1, 252).Where(at => at < 0x4C || at > 0x4F).All(at => built[at] == profile[at]),
            "F12 and the rate are written in the PRO X TKL's profile, and nothing else");
        var red = G915Lighting.Build(profile, G915Lighting.Clusters(keyboard), new Lighting { Color = 0xFF0000, Dim = 50, Idle = 60, Sleep = 300 }, null, true, 5);
        string on = "01FF0000020000000000" + "00", dim = "017F0000020000000000" + "00";
        Check(red.Skip(0xD0).Take(45).SequenceEqual(Hex(on + on + dim + dim + "00")) && red.Skip(0x1C).Take(4).SequenceEqual(Hex("3C002C01"))
            && Enumerable.Range(0, 0xD0).Where(at => at < 0x1C || at > 0x1F).All(at => red[at] == profile[at])
            && G915Lighting.Decode(profile, 0, false, 5).Color == 0x00DCFF,
            "the PRO X TKL's lighting, one cluster, is written in both records and their dimmed ones, and read");
        keyboard.StopWriteAt = 0x40;
        bool failed = false;
        try { G915Lighting.Store(keyboard, sector, built, false, profile); }
        catch (TimeoutException) { failed = true; }
        Check(failed && keyboard.StopWriteAt < 0 && keyboard.Sectors[1].SequenceEqual(profile), "a write cut halfway puts the profile back as read");
        keyboard.RefuseWrites = true;
        bool refusedOnly = false;
        try { G915Lighting.Store(keyboard, sector, built, false, profile); }
        catch (HidppError) { refusedOnly = true; }
        keyboard.RefuseWrites = false;
        Check(refusedOnly && keyboard.Sectors[1].SequenceEqual(profile), "a write refused at its first call is reported as that, the profile untouched");
        keyboard.Sectors[1][0x30] ^= 0xFF;
        Check(Refused(() => G915Lighting.ReadProfile(keyboard, out sector, out buttons, 5))
            && G915Lighting.ReadProfile(keyboard, out sector, out buttons, 5, true).Length == 255,
            "a damaged profile is refused, but for a backup about to replace it");
    }

    // The G915 X's save (docs/G915X.md): the RAPID's, into the running one of its report's three profiles, with the G515's length, the
    // idle times written, and every other file as read.
    static void CheckG915XSaves()
    {
        var keyboard = FakeG915.G915X();
        var before = keyboard.Files.ToDictionary(file => file.Key, file => (byte[])file.Value.Clone());
        keyboard.RunningEntry = 2;
        var running = G515Profile.ReadRunning(keyboard, 2, G515Profile.G515Length);
        var lighting = new Lighting { Effect = 0x01, Color = 0x30D050, Dim = 50, Idle = 120, Sleep = 600 };
        var saved = G515Profile.BuildProfile(running.Profile, lighting);
        G515Profile.StoreRunning(keyboard, running, saved);
        G515Profile.SetIdleTimes(keyboard, saved);
        var entries = OnboardEntry.Read(keyboard.Files[0x0000]);
        Check(running.Entry.File == 0x09 && running.Directory.Length == 36 && saved.Length == 99
            && saved.Take(2).SequenceEqual(before[0x0009].Take(2)) && saved.Skip(2).Take(4).SequenceEqual(FakeHidpp.Hex("00780258"))
            && saved.Skip(0x29).Take(5).SequenceEqual(new byte[] { 0x01, 0x30, 0xD0, 0x50, 0x02 }) && saved[0x4A] == 0
            && saved.Skip(0x4B).SequenceEqual(before[0x0009].Skip(0x4B))
            && keyboard.Files[0x0009].SequenceEqual(saved) && G515Profile.ValidDirectory(keyboard.Files[0x0000])
            && entries[1].Checksum == G515Profile.Crc32(saved) && entries[0].Checksum == OnboardEntry.Read(before[0x0000])[0].Checksum
            && keyboard.Files.Where(file => file.Key != 0x0000 && file.Key != 0x0009).All(file => file.Value.SequenceEqual(before[file.Key]))
            && keyboard.RunningEntry == 2 && keyboard.IdleTimes.SequenceEqual(FakeHidpp.Hex("00780258")),
            "a G915 X save writes its running profile's light records, record choice and idle times, that entry's CRC32 and the"
            + " directory's, sets the idle times live, and leaves the other profiles and the factory files");
        Check(Refused(() => G515Profile.ReadRunning(FakeG915.RapidTkl(), 1, G515Profile.G515Length)),
            "the G915 X's save refuses a RAPID's longer profile");
        var neverProfile = (byte[])before[0x0008].Clone();
        FakeHidpp.Hex("FFFF012C").CopyTo(neverProfile, 2);
        var neverRead = new Lighting();
        G515Profile.ReadIdleTimes(neverProfile, neverRead);
        var keptNever = G515Profile.BuildKeepingNever(neverProfile, new Lighting { Effect = 0x01, Idle = neverRead.Idle, Sleep = 600 });
        var timesBefore = (byte[])keyboard.IdleTimes.Clone();
        G515Profile.SetIdleTimes(keyboard, keptNever);
        Check(neverRead.Idle == 0 && neverRead.Sleep == 300 && keptNever.Skip(2).Take(4).SequenceEqual(FakeHidpp.Hex("FFFF0258"))
            && keyboard.IdleTimes.SequenceEqual(timesBefore),
            "a G915 X profile's FFFF reads as 0, is kept as read by a save, and isn't sent live");
        var g915x = new FoundDevice { Name = "G915 X LIGHTSPEED", Kind = "keyboard", Features = new[] { 0x8071, 0x8081, 0x8101 } };
        var g915xKind = KeyboardKinds.For(g915x);
        Check(g915xKind.SavesRunningProfile && g915xKind.RunningLength == 99 && !g915xKind.NoHostMode && !g915xKind.NoIdleTimes,
            "the G915 X saves into its running profile, keeps host mode for live lighting and has idle times");
    }

    // The G-Shift layer (docs/g-shift.md).
    static void CheckGShift()
    {
        Func<string, byte[][]> bindings = hex => Enumerable.Range(0, hex.Length / 8).Select(i => FakeHidpp.Hex(hex.Substring(i * 8, 8))).ToArray();
        Func<byte[], int, int, string> bytes = (data, at, count) => BitConverter.ToString(data, at, count).Replace("-", "");
        var buttons = bindings("80010001" + "80010002" + "900B0000");
        Check(Bindings.CompleteLayer(buttons, bindings("FFFFFFFF" + "800300E9" + "FFFFFFFF" + "FFFFFFFF")).SelectMany(binding => binding)
                .SequenceEqual(FakeHidpp.Hex("80010001" + "800300E9" + "FFFFFFFF" + "FFFFFFFF"))
            && Bindings.CompleteLayer(buttons, bindings("900B0000" + "800300E9" + "80010004"))
                .SelectMany(binding => binding).SequenceEqual(FakeHidpp.Hex("80010001" + "800300E9" + "900B0000"))
            && Bindings.CompleteLayer(bindings("80010001" + "80010002"), bindings("FFFFFFFF" + "900B0000"))
                .SelectMany(binding => binding).SequenceEqual(FakeHidpp.Hex("FFFFFFFF" + "900B0000")),
            "a G-Shift slot never set takes the button's binding, the G-Shift button's own is G-Shift or unset, and nothing changes while no "
                + "button is G-Shift");

        var device = FakeMouse.G502XPlus();
        var state = MouseProtocol.Read(device);
        var before = device.Sectors[1];
        Func<MouseSettings> read = () => new MouseSettings
        {
            Dpi = state.Dpi, Stage = state.Stage, Rate = state.Rate, Buttons = Bindings.Copy(state.Buttons),
            ShiftButtons = Bindings.Copy(state.ShiftButtons), ShiftWheelAt = 11
        };
        var kept = MouseProtocol.Build(before, read(), 0);
        var want = read();
        want.Buttons[4] = (byte[])Bindings.GShift.Clone();
        want.ShiftButtons = want.ShiftButtons.Select(binding => (byte[])Bindings.Unset.Clone()).ToArray();
        want.ShiftButtons[12] = FakeHidpp.Hex("800300E9");
        var unwheeled = (byte[])before.Clone();
        for (int i = 0x4C; i < 0x54; i++) unwheeled[i] = 0xFF;
        var built = MouseProtocol.Build(unwheeled, want, 0);
        Check(state.ShiftButtons.Length == 16 && kept.Skip(0x20).Take(0x80).SequenceEqual(before.Skip(0x20).Take(0x80))
            && bytes(built, 0x30, 4) == "900B0000" && bytes(built, 0x4C, 8) == "9010000090110000"
            && bytes(built, 0x60, 12) == bytes(built, 0x20, 12) && bytes(built, 0x70, 4) == "FFFFFFFF"
            && bytes(built, 0x8C, 12) == "90100000800300E9FFFFFFFF" && MouseProtocol.Valid(built),
            "a save leaves the G-Shift layer as read while no button is G-Shift, and fills it, a G502 X's wheel too, once one is");

        var text = want.ToText();
        var preset = MouseSettings.FromText(text);
        want.ShiftButtons = Bindings.CompleteLayer(want.Buttons, want.ShiftButtons);
        want.ShiftButtons[11] = Bindings.Wheel(0);
        Check(preset.ShiftButtons.Length == 13 && preset.ShiftButtons[12].SequenceEqual(FakeHidpp.Hex("800300E9")) && want.ToText() == text
            && read().ToText().Split(',').Length <= 12,
            "a preset holds the G-Shift layer only with a G-Shift button, and reads the same once the layer is saved");

        var report = new FakeG600().Modes[0];
        var g600 = G600Mouse.Decode(report);
        var g600Want = new MouseSettings
        {
            Dpi = g600.Dpi, Stage = g600.Stage, Rate = g600.Rate, Light = g600.Light, ShiftDpi = g600.ShiftDpi,
            Buttons = Bindings.Copy(g600.Buttons), ShiftButtons = Bindings.Copy(g600.ShiftButtons)
        };
        g600Want.ShiftButtons[8] = FakeHidpp.Hex("80020106");
        var g600Built = G600Mouse.Build(report, g600Want);
        Check(g600Built.Take(94).SequenceEqual(report.Take(94)) && bytes(g600Built, 94 + 5 * 3, 3) == "170000"
            && bytes(g600Built, 94 + 8 * 3, 3) == "000106",
            "the G600's G-Shift layer is written from byte 94, its G-Shift button's own slot G-Shift");
        var g600Unset = (byte[])report.Clone();
        Array.Clear(g600Unset, 94, 60);
        var g600Fill = g600Want.Clone();
        g600Fill.ShiftButtons = G600Mouse.Decode(g600Unset).ShiftButtons;
        var g600Filled = G600Mouse.Build(g600Unset, g600Fill);
        Check(bytes(g600Filled, 94, 15) == bytes(report, 31, 15) && bytes(g600Filled, 94 + 5 * 3, 3) == "000000"
            && bytes(g600Filled, 94 + 6 * 3, 42) == bytes(report, 31 + 6 * 3, 42), "a G600 layer of zeros is filled with the buttons");
        Check(Bindings.SlotNames(bindings("900B0000" + "80010001" + "00060000" + "FFFFFFFF" + "00060000" + "00060000"), 3, new List<int> { 2, 4, 5 },
                new[] { "A", "B", "C" }, new[] { "A", "B", "C" }) == "C, G-Shift + B"
            && Bindings.SlotNames(bindings("80010002" + "80010001" + "FFFFFFFF" + "00060000"), 2, new List<int> { 3 }, new[] { "A", "B" },
                new[] { "A", "B" }) == "",
            "a macro's buttons are named, the G-Shift layer's only while a button is G-Shift and doesn't have it itself");

        var profile = (byte[])new FakeG915().Sectors[1].Clone();
        var keys = G915Lighting.ReadLayers(profile, 5);
        var keysWere = Bindings.Copy(keys);
        keys[0] = (byte[])Bindings.GShift.Clone();
        keys[7] = FakeHidpp.Hex("800300E2");
        var keysBuilt = G915Lighting.WithLayers(profile, keys, keysWere);
        Check(bytes(keysBuilt, 0x20, 4) == "900B0000" && bytes(keysBuilt, 0x60, 4) == "900B0000" && bytes(keysBuilt, 0x68, 4) == "800300E2"
            && bytes(keysBuilt, 0x24, 60) == bytes(profile, 0x24, 60) && MouseProtocol.Valid(keysBuilt),
            "a keyboard's G-Shift layer is written at 0x60, the other keys kept");
    }

    // The G600's save (docs/G600.md): the mode's report built from the screen, unchanged fields as read, written and read back.
    static void CheckG600Saves(byte[] report, MouseProtocol.State state)
    {
        Func<MouseSettings> asRead = () => new MouseSettings
        {
            Dpi = state.Dpi, Stage = state.Stage, Rate = state.Rate, Light = state.Light.Clone(), Buttons = Bindings.Copy(state.Buttons),
            ShiftDpi = state.ShiftDpi
        };
        var want = asRead();
        want.Stage = 2;
        want.Dpi = 2500;
        want.Rate = 500;
        want.Light = new MouseLight { Effect = 0x01, Color = 0xFF0000 };
        want.Buttons[8] = Hex("90050000");
        want.ShiftDpi = 800;
        var built = G600Mouse.Build(report, want);
        var changed = new[] { 1, 2, 3, 4, 11, 12, 13, 16, 55, 56, 57 };
        Check(G600Mouse.Build(report, asRead()).SequenceEqual(report)
            && BitConverter.ToString(built, 1, 4) == "FF-00-00-00" && built[11] == 1 && built[12] == 16 && built[13] == 3
            && built[16] == 50 && BitConverter.ToString(built, 55, 3) == "13-00-00"
            && Enumerable.Range(0, report.Length).All(i => changed.Contains(i) || built[i] == report[i])
            && G600Mouse.Entry(Hex("80010040")).SequenceEqual(Hex("070000")) && G600Mouse.Entry(Hex("900A0000")).SequenceEqual(Hex("140000"))
            && G600Mouse.Entry(Hex("80010080")) == null,
            "G600: a save writes the levels, the default level (from 1), the rate, the light, the DPI shift and the buttons, and nothing "
                + "else; a mode as read builds back to the same bytes");

        var unset = (byte[])report.Clone();
        unset[5] = 0;
        unset[13] = 0;
        var unsetState = G600Mouse.Decode(unset);
        var recolored = new MouseSettings
        {
            Dpi = unsetState.Dpi, Stage = unsetState.Stage, Rate = unsetState.Rate, Light = unsetState.Light.Clone(),
            Buttons = Bindings.Copy(unsetState.Buttons), ShiftDpi = unsetState.ShiftDpi
        };
        recolored.Light.Color = 0x0000FF;
        var recoloredBuilt = G600Mouse.Build(unset, recolored);
        Check(Enumerable.Range(0, unset.Length).All(i => (i >= 1 && i <= 3) || recoloredBuilt[i] == unset[i]),
            "G600: a new colour keeps a duration of 0 and a default level of 0 as read");

        Func<Action<MouseSettings>, bool> refused = change =>
        {
            var refusedWant = asRead();
            change(refusedWant);
            return Refused(() => G600Mouse.Build(report, refusedWant));
        };
        Check(refused(settings => { settings.Stage = 0; settings.Dpi = 8250; }) && refused(settings => settings.Rate = 300)
            && refused(settings => settings.ShiftDpi = 150) && refused(settings => settings.Buttons[3] = Hex("80010080")),
            "G600: a DPI off 200 to 8200 in 50s, a rate it can't take and a binding it has nothing for are refused");

        var mouse = new FakeG600 { Mode = 2 };
        new G600Mouse().Save(mouse, state, (byte[])report.Clone(), want);
        Check(mouse.Modes[2].SequenceEqual(built) && Refused(() => new G600Mouse().Save(new FakeG600 { Mode = 0 }, state, report, want)),
            "G600: Save writes the mode in use and reads it back, and refuses when the mode switch moved the mouse off the one shown");
    }

    // The DPI shift (docs/dpi-shift.md): a stage index at byte 2 (formats 1 to 5) or 3 (6 to 8), a DPI on the G300 and G600.
    static void CheckDpiShift(byte[] classicProfile, byte[] g300Report, byte[] g600Report)
    {
        Func<FakeMouse, int, byte, int> shiftRead = (mouse, at, stage) =>
        {
            mouse.Sectors[1][at] = stage;
            MouseProtocol.WriteChecksum(mouse.Sectors[1]);
            return MouseProtocol.Read(mouse).ShiftStage;
        };
        var noShift = FakeMouse.G502XPlus();
        noShift.Info = "01050105020B1000FF0604";
        Check(shiftRead(FakeMouse.G502XPlus(), MouseProtocol.ShiftStageAt, 1) == 1
            && shiftRead(FakeMouse.ProX2(), MouseProtocol.WideShiftStageAt, 2) == 2
            && shiftRead(FakeMouse.G502XPlus(), MouseProtocol.ShiftStageAt, 7) == -1
            && shiftRead(noShift, MouseProtocol.ShiftStageAt, 1) == -1,
            "the DPI shift stage reads from byte 2 on formats 1 to 5 and 3 on 6 to 8; not when it isn't a stage or fn 0 byte 9 says "
                + "the mouse has no DPI shift");

        int defaultStage = classicProfile[MouseProtocol.DefaultStageAt];
        Func<int, MouseSettings> classicWant = shiftStage => new MouseSettings
        {
            Dpi = MouseProtocol.StagesOf(classicProfile)[defaultStage], Stage = defaultStage, ShiftStage = shiftStage
        };
        // A stage other than the one the profile holds, so the save changes the byte.
        int classicShift = classicProfile[MouseProtocol.ShiftStageAt] == 3 ? 2 : 3;
        var wideProfile = FakeMouse.ProX2().Sectors[1];
        int wideShift = wideProfile[MouseProtocol.WideShiftStageAt] == 3 ? 2 : 3;
        var classicShifted = MouseProtocol.Build(classicProfile, classicWant(classicShift), 0);
        var classicKept = MouseProtocol.Build(classicProfile, classicWant(-1), 0);
        var wideShifted = MouseProtocol.BuildWide(wideProfile, new MouseSettings { Dpi = 800, Stage = 1, ShiftStage = wideShift }, false);
        var wideKept = MouseProtocol.BuildWide(wideProfile, new MouseSettings { Dpi = 800, Stage = 1 }, false);
        Func<byte[], byte[], int, bool> onlyAt = (built, kept, at) => built[at] != kept[at] && MouseProtocol.Valid(built)
            && Enumerable.Range(0, built.Length - 2).All(i => i == at || built[i] == kept[i]);
        Check(classicShifted[MouseProtocol.ShiftStageAt] == classicShift && onlyAt(classicShifted, classicKept, MouseProtocol.ShiftStageAt)
            && classicKept[MouseProtocol.ShiftStageAt] == classicProfile[MouseProtocol.ShiftStageAt]
            && wideShifted[MouseProtocol.WideShiftStageAt] == wideShift && onlyAt(wideShifted, wideKept, MouseProtocol.WideShiftStageAt)
            && wideKept[MouseProtocol.WideShiftStageAt] == wideProfile[MouseProtocol.WideShiftStageAt],
            "a save writes the DPI shift stage at byte 2 (formats 1 to 5) or 3 (6 to 8) and nothing else for it; none leaves it");

        var g300 = G300Mouse.Decode(g300Report);
        Func<int, MouseSettings> g300Want = shiftDpi => new MouseSettings
        {
            Dpi = g300.Dpi, Stage = g300.Stage, Rate = g300.Rate, Light = g300.Light, Buttons = g300.Buttons, ShiftDpi = shiftDpi
        };
        var g300Off = G300Mouse.Build(g300Report, g300Want(0));
        var g300Changed = G300Mouse.Build(g300Report, g300Want(2500));
        var g300Back = G300Mouse.Build(g300Off, g300Want(1000));
        Check(g300.ShiftDpi == 1000 && g300.ShiftDpis.First() == 250 && g300.ShiftDpis.Last() == 2500
            && G300Mouse.Decode(new FakeG300().Profiles[0]).ShiftDpi == 0
            && g300Off[7] == 0x44 && g300Changed[7] == 0x0A && g300Back[7] == 0x04
            && G300Mouse.Build(g300Report, g300Want(1000)).SequenceEqual(g300Report)
            && g300Off.Where((value, i) => i != 7).SequenceEqual(g300Report.Where((value, i) => i != 7))
            && Refused(() => G300Mouse.Build(g300Report, g300Want(1100))),
            "G300: the DPI shift reads from byte 7 (DPI / 250, 0x40 off); off sets 0x40 and keeps the DPI, a DPI clears it; one off "
                + "its 250 steps is refused");

        var g600 = G600Mouse.Decode(g600Report);
        Check(g600.ShiftDpi == 400 && G600Mouse.Decode(new byte[G600Mouse.ReportLength]).ShiftDpi == 0
            && g600.ShiftDpis.First() == 200 && g600.ShiftDpis.Last() == 8200,
            "G600: the DPI shift reads from byte 12, × 50, 0 off");

        var stageText = new MouseSettings { Dpi = 1000, ShiftStage = 2 }.ToText();
        var dpiText = new MouseSettings { Dpi = 1000, ShiftDpi = 0 }.ToText();
        Check(stageText == "1000,1,FFFFFF,5000,100,0,,,,,2" && MouseSettings.FromText(stageText).ShiftStage == 2
            && MouseSettings.FromText(stageText).ShiftDpi == -1
            && dpiText == "1000,1,FFFFFF,5000,100,0,,,,,,0" && MouseSettings.FromText(dpiText).ShiftDpi == 0
            && MouseSettings.FromText("1200,10,30D050,3000,70,0").ShiftStage == -1,
            "a preset keeps the DPI shift stage and DPI after the picked stage; one without them reads none");
    }

    // What a save leaves as the profile has it when it wasn't changed on the screen.
    static void CheckKept()
    {
        var twoZones = new FakeMouse();
        Hex("01FF2020000000000000").CopyTo(twoZones.Sectors[1], 0xD0);
        Hex("012020FF000000000000").CopyTo(twoZones.Sectors[1], 0xDB);
        MouseProtocol.WriteChecksum(twoZones.Sectors[1]);
        var before = (byte[])twoZones.Sectors[1].Clone();
        var driver = new HidppMouse();
        var state = driver.Read(twoZones);
        var want = new MouseSettings { Dpi = 800, Stage = 1, Rate = state.Rate, Light = state.Light.Clone() };
        driver.Save(twoZones, state, before, want);
        bool zonesKept = twoZones.Sectors[1].Skip(0xD0).Take(22).SequenceEqual(before.Skip(0xD0).Take(22)) && twoZones.Sectors[1][1] == 1;
        want.Light.Color = 0x30D050;
        driver.Save(twoZones, state, twoZones.Sectors[1], want);
        Check(zonesKept && twoZones.Sectors[1].Skip(0xD1).Take(3).SequenceEqual(Hex("30D050")) && twoZones.Sectors[1].Skip(0xDC).Take(3).SequenceEqual(Hex("30D050")),
            "a save that doesn't change the light leaves two zones with their own; one that does writes both");
        before.CopyTo(twoZones.Sectors[1], 0);
        want = new MouseSettings { Dpi = 800, Stage = 1, Light = state.Light.Clone(), LightPicked = true };
        driver.Save(twoZones, state, before, want);
        Check(twoZones.Sectors[1].Skip(0xDC).Take(3).SequenceEqual(Hex("FF2020")), "the first zone's light picked again is saved to both");
        var fresh = FakeMouse.Hero();
        Hex("012020FF000000000000").CopyTo(fresh.Sectors[0x0101], 0xDB);
        var freshState = driver.Read(fresh);
        driver.Setup(fresh, freshState, new MouseSettings { Dpi = 800, Stage = 1, Light = freshState.Light.Clone() });
        Check(freshState.Fresh && fresh.Sectors[1].Skip(0xD0).Take(22).SequenceEqual(fresh.Sectors[0x0101].Skip(0xD0).Take(22)),
            "a first save that doesn't change the light keeps each zone's factory one");

        var page = (byte[])new FakeG9x().Pages[2].Clone();
        page[G9xRegisters.StagesAt + 3] ^= 0x10;
        MouseProtocol.WriteChecksum(page);
        int saved = G9xRegisters.StagesOf(page, G9xModel.G9x)[0];
        var apart = G9xRegisters.Build(page, new MouseSettings { Dpi = saved, Stage = 0 }, G9xModel.G9x);
        Check(apart.Skip(G9xRegisters.StagesAt).Take(G9xRegisters.StageLength).SequenceEqual(page.Skip(G9xRegisters.StagesAt).Take(G9xRegisters.StageLength)),
            "a G9x save keeps the picked stage's own Y while its DPI didn't change");

        var wide = FakeMouse.ProX2();
        Hex("20034006").CopyTo(wide.Sectors[1], 0x09);
        MouseProtocol.WriteChecksum(wide.Sectors[1]);
        var wideDriver = new HidppMouse();
        var wideState = wideDriver.Read(wide);
        int highest = wideState.Dpis.Max();
        wideDriver.Save(wide, wideState, wide.Sectors[1], new MouseSettings { Dpi = highest, Stage = 1 });
        var fast = wide.Sectors[1];
        Check((fast[0x09] | fast[0x0A] << 8) == highest && (fast[0x0B] | fast[0x0C] << 8) == highest,
            "a stage's Y, kept at its ratio to X, stops at the mouse's highest DPI");

        var light = new LightState { BackLevel = 40, Colors = Enumerable.Repeat(-1, LightState.Zones).ToArray() };
        var lightRead = new LightState();
        Check(light.BackText() == "1,40,,0,5000" && lightRead.ReadBack(light.BackText()) && lightRead.Colors.All(color => color == -1) && lightRead.BackLevel == 40,
            "a Litra's back light kept without colours reads back without them");
    }

    [STAThread]
    static int Main(string[] args)
    {
        Latency.Ms = 0;
        var factory = Hex("0101003c012cffffffffffffffffffffffffffffffffffffffffffffffff18ff008180aaff00006400000000000000000000000019ff008180aaff0000640000000000000000000000000300000000000000000010000104000200ffffffffffffffff");
        var factoryDir = Hex("5e380925010181014063996dec0101ff");
        var pyProfile = Hex("0101003c012cffffffffffffffffffffffffffffffffffffffffffffffff000000000000000000000001ffffff000000000000000000000000000000000000017f7f7f000000000000000000000000000000000010000104000200ffffffffffffffff");

        Check(G515Profile.Crc32(factoryDir.Skip(4).ToArray()) == 0x5e380925, "crc32");
        Check(G515Profile.BuildDirectory(factoryDir, pyProfile).SequenceEqual(Hex("8b5bf5610101810140639a0ad7d308ff")),
            "directory matches the one the keyboard accepted");

        var expected = (byte[])pyProfile.Clone();
        expected[45] = 0x02; expected[67] = 0x02;
        var white = new Lighting { Effect = 0x01, Color = 0xFFFFFF, Dim = 50, Idle = 60, Sleep = 300 };
        Check(G515Profile.BuildProfile(factory, white).SequenceEqual(expected), "static white profile");
        var factoryLighting = G515Profile.Decode(factory);
        Check(factoryLighting != null && factoryLighting.Effect == G515Profile.PulsarPoint, "the factory effect reads as Pulsar Point");
        // Pulsar Point saved over another effect gets the factory's parameters, the dimmed copy its intensity at the dim level; over
        // G HUB's (its colours ff00ab and 00b8fc, docs/reports/g515-40b4-20261218-0912.txt) it keeps them.
        var pulsar = new Lighting { Effect = G515Profile.PulsarPoint, Dim = 50, Idle = 60, Sleep = 300 };
        var overStatic = G515Profile.BuildProfile(G515Profile.BuildProfile(factory, white), pulsar);
        var ghubPulsar = Hex("0001003C012C00470035003100350000000000000000000000000000000018FF00AB00B8FC00326400000000000000000000000018FF00AB00B8FC0032320000000000000000000000000300000000000000000010000104000200FFFF0003FFFFFFFF");
        var overGHub = G515Profile.BuildProfile(ghubPulsar, pulsar);
        Check(overStatic.Skip(30).Take(11).SequenceEqual(Hex("18FF008180AAFF00006400")) && overStatic.Skip(52).Take(11).SequenceEqual(Hex("18FF008180AAFF00003200"))
            && overStatic[74] == 3 && overGHub.Skip(30).Take(44).SequenceEqual(ghubPulsar.Skip(30).Take(44)) && overGHub[74] == 3
            && G515Profile.Decode(overGHub).Dim == 50,
            "Pulsar Point is saved with the colours the profile holds, else the factory's");

        foreach (var effect in G515Profile.Effects)
        {
            var lighting = new Lighting
            {
                Effect = effect.Id, Color = 0x3080FF, Period = effect.Speed ? (effect.MinPeriod + effect.MaxPeriod) / 2 : 5000,
                Direction = 6, Dim = 25, Idle = 0, Sleep = 900
            };
            var back = G515Profile.Decode(G515Profile.BuildProfile(factory, lighting));
            Check(back != null && back.Effect == lighting.Effect && back.Idle == 0 && back.Sleep == 900, effect.Name + " effect/timers");
            if (effect.Color) Check(back.Color == lighting.Color && back.Dim == 25, effect.Name + " color/dim");
            if (effect.Speed) Check(back.Period == lighting.Period, effect.Name + " period");
            if (effect.Direction) Check(back.Direction == 6, effect.Name + " direction");
        }
        var fake = new FakeHidpp();
        Check(G515Profile.Decode(G515Profile.Snapshot(fake).FactoryProfile).Effect == G515Profile.PulsarPoint, "fake starts on factory profile");
        var blue = new Lighting { Effect = 0x0A, Color = 0x3080FF, Period = 3000, Dim = 25, Idle = 30, Sleep = 600 };
        G515Profile.Claim(fake);
        G515Profile.Preview(fake, blue);
        Check(fake.Live[1] == 2 && fake.Live[2] == 0x30, "preview sends breathe at effect index 2");
        G515Profile.Preview(fake, pulsar, 50);
        bool factoryColors = fake.Live.SequenceEqual(Hex("FF04FF008180AAFF00003200"));
        var ghubKeyboard = new FakeHidpp();
        ghubKeyboard.Flash[0x0008] = ghubPulsar;
        G515Profile.Preview(ghubKeyboard, pulsar);
        Check(factoryColors && ghubKeyboard.Live.SequenceEqual(Hex("FF04FF00AB00B8FC00326400")),
            "Pulsar Point plays live on all the lights, in the colours the profile holds, else the factory's");
        Check(G515Profile.PlaysLive(fake, G515Profile.PulsarPoint)
            && !G515Profile.PlaysLive(new FakeHidpp { AllLights = new byte[0] }, G515Profile.PulsarPoint),
            "Pulsar Point is live only on a keyboard that lists it");
        G515Profile.Store(fake, blue);
        Check(G515Profile.Decode(G515Profile.Snapshot(fake).UserProfile).Same(blue), "store then read back");
        G515Profile.Store(fake, white);
        Check(G515Profile.Decode(G515Profile.Snapshot(fake).UserProfile).Same(white), "second store overwrites");

        Backups.Root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "glite-selftest-" + Guid.NewGuid().ToString("N"));
        var keyboard = new FakeHidpp();
        G515Profile.Store(keyboard, blue);
        Backups.Save("T", G515Profile.Read(keyboard));
        Backups.Save("T", G515Profile.Read(keyboard));
        var saved = Backups.List("T");
        Check(saved.Count == 1 && saved[0].First && G515Profile.Decode(saved[0].Files.UserProfile).Effect == 0x0A,
            "first backup, and no copy of an unchanged keyboard");
        G515Profile.Store(keyboard, white);
        G515Profile.Restore(keyboard, saved[0].Files, null);
        Check(G515Profile.Decode(G515Profile.Snapshot(keyboard).UserProfile).Same(blue), "restoring a backup brings its lighting back");
        G515Profile.Restore(keyboard, new G515Profile.Files(), null);
        Check(G515Profile.Decode(G515Profile.Snapshot(keyboard).UserProfile).Effect == G515Profile.PulsarPoint,
            "restoring the factory lighting brings the factory animation back");
        keyboard.Flash[0x0008] = G515Profile.BuildProfile(keyboard.Flash[0x0008], white);
        bool half = false;
        try { G515Profile.Snapshot(keyboard); } catch (HalfWrittenException) { half = true; }
        Check(half && !G515Profile.FilesAreValid(G515Profile.Read(keyboard)), "a directory that doesn't match its profile is caught");
        G515Profile.Restore(keyboard, saved[0].Files, null);
        Check(G515Profile.Decode(G515Profile.Snapshot(keyboard).UserProfile).Same(blue), "a backup repairs a half written keyboard");
        var stranger = new G515Profile.Files
        {
            FactoryProfile = saved[0].Files.FactoryProfile, FactoryDir = (byte[])saved[0].Files.FactoryDir.Clone(),
            UserProfile = saved[0].Files.UserProfile, UserDir = saved[0].Files.UserDir
        };
        stranger.FactoryDir[11] ^= 1;
        bool refused = false;
        try { G515Profile.Restore(keyboard, stranger, null); } catch (RefusedException) { refused = true; }
        Check(refused, "a backup from another keyboard is refused");
        var foreign = G515Profile.Read(keyboard);
        foreign.UserDir = (byte[])foreign.UserDir.Clone();
        foreign.UserDir[15] = 0x00;
        bool other = false, offered = false;
        try { G515Profile.CheckFiles(foreign); } catch (HalfWrittenException) { offered = true; } catch (RefusedException) { other = true; }
        Check(other && !offered, "profiles G-Lite didn't write are refused, not offered for restore");
        // A wired G515 TKL's profile and directory as G HUB left them (docs/reports/g515tkl-c358-20261217-1815.txt).
        var ghub = new FakeHidpp();
        ghub.Flash[0x0008] = Hex("0001FFFFFFFF00500052004F00460049004C0045005F004E0041004D000000000000000000000000000100FFFF02000000000000000000000000000000000000000000000000000000000000000000000000000010000100000000FFFFFFFFFFFFFFFF");
        ghub.Flash[0x0000] = Hex("50C49C9C010181014063AE3DB67908FF");
        var ghubRead = G515Profile.Decode(G515Profile.Snapshot(ghub).UserProfile);
        Check(ghubRead != null && ghubRead.Effect == 0x01 && ghubRead.Color == 0x00FFFF && ghubRead.Idle == 0 && ghubRead.Sleep == 0,
            "a profile G HUB wrote (00 01, its name) is read");
        var ghubProfile = ghub.Flash[0x0008];
        G515Profile.Store(ghub, white);
        Check(ghub.Flash[0x0008].Take(2).SequenceEqual(ghubProfile.Take(2))
            && ghub.Flash[0x0008].Skip(6).Take(24).SequenceEqual(ghubProfile.Skip(6).Take(24))
            && G515Profile.Decode(G515Profile.Snapshot(ghub).UserProfile).Same(white), "a save over it keeps its header and name");
        // A G515 LIGHTSPEED after G HUB remapped F2, then F3 and F4 (docs/reports/g515-40b4-20261218-0912.txt): its directory lists the
        // profile as entry 01 and a 0x1B05 file as entry 03, which a save and a restore keep.
        var remapped = new FakeHidpp();
        remapped.Flash[0x0008] = Hex("0001003C012C00470035003100350000000000000000000000000000000018FF00AB00B8FC00326400000000000000000000000018FF00AB00B8FC0032320000000000000000000000000300000000000000000010000104000200FFFF0003FFFFFFFF");
        remapped.Flash[0x0000] = Hex("3E31A2EB020181014063E1D0539708031B054023D83B63730AFF");
        var remapEntry = Hex("031B054023D83B63730A");
        var remappedProfile = remapped.Flash[0x0008];
        Func<bool> remapKept = () => remapped.Flash[0x0000].Length == 26 && remapped.Flash[0x0000].Skip(15).Take(10).SequenceEqual(remapEntry)
            && G515Profile.ValidDirectory(remapped.Flash[0x0000])
            && OnboardEntry.Read(remapped.Flash[0x0000])[0].Checksum == G515Profile.Crc32(remapped.Flash[0x0008])
            && remapped.Flash[0x0008].Take(30).Skip(6).SequenceEqual(remappedProfile.Take(30).Skip(6))
            && remapped.Flash[0x0008].Skip(75).SequenceEqual(remappedProfile.Skip(75));
        Check(G515Profile.Decode(G515Profile.Snapshot(remapped).UserProfile).Effect == G515Profile.PulsarPoint, "G HUB's Pulsar Point reads");
        G515Profile.Store(remapped, blue);
        Check(remapKept() && G515Profile.Decode(G515Profile.Snapshot(remapped).UserProfile).Same(blue),
            "a save keeps the directory's 0x1B05 entry and the profile's name and pointer to it");
        G515Profile.Restore(remapped, new G515Profile.Files(), null);
        Check(remapKept() && G515Profile.Decode(G515Profile.Snapshot(remapped).UserProfile).Effect == G515Profile.PulsarPoint,
            "restoring the factory lighting keeps them too");
        var oldBackup = G515Profile.Read(keyboard);
        G515Profile.Restore(remapped, oldBackup, null);
        Check(remapKept() && G515Profile.Decode(G515Profile.Snapshot(remapped).UserProfile).Same(G515Profile.Decode(oldBackup.UserProfile)),
            "a backup from before the remap brings its lighting back and keeps the remap");
        // Its five bindings at 09:37 (docs/reports/g515-40b4-20261218-0937.txt): read, rebuilt the same, and a change written.
        var bound = new FakeHidpp();
        var boundProfileHex = "0001003C012C00470035003100350000000000000000000000000000000018FF00AB00B8FC00326400000000000000000000000018FF00AB00B8FC0032320000000000000000000000000300000000000000000010000104000200FFFF0002FFFFFFFF";
        bound.Flash[0x0008] = Hex(boundProfileHex);
        var boundFile = Hex("00050101008000000080020004020100800000018002000603010080000008800200151101008000000080020005120100800000038002002B");
        bound.Flash[0x0009] = boundFile;
        bound.Flash[0x0000] = Hex("261305DB020181014063DCB07A2708021B0540399EAE218C09FF");
        var boundProfile = bound.Flash[0x0008];
        var boundRead = G515KeyFiles.ReadBindings(bound);
        var boundRecords = KeyBindings.Records(boundRead.Data);
        Check(boundRecords.Count == 5 && KeyBindings.File(boundRecords).SequenceEqual(boundFile)
            && KeyBindings.Record(0x12, Bindings.Key(0x03, 0x2B)).SequenceEqual(boundRecords[4]) && boundRecords.All(record => KeyBindings.Binding(record)[1] == 0x02)
            && Bindings.Describe(KeyBindings.Binding(boundRecords[4])) == "Ctrl + Shift + Tab" && Bindings.Describe(KeyBindings.Binding(boundRecords[2])) == "Win + R",
            "the G515's key bindings read and built as G HUB wrote them");
        var fewer = boundRecords.Where(record => record[0] != 0x02).Concat(new[] { KeyBindings.Record(0x13, Bindings.Key(0x04, 0x3A)) }).ToList();
        G515KeyFiles.StoreBindings(bound, boundRead, KeyBindings.File(fewer));
        var boundEntries = OnboardEntry.Read(bound.Flash[0x0000]);
        Check(bound.Flash[0x000A].Length == 57 && KeyBindings.Records(bound.Flash[0x000A]).Select(record => (int)record[0])
                .SequenceEqual(new[] { 0x01, 0x03, 0x11, 0x12, 0x13 }) && bound.Flash[0x0009].SequenceEqual(boundFile)
            && G515Profile.ValidDirectory(bound.Flash[0x0000]) && boundEntries[1].Number == 2 && boundEntries[1].File == 0x0A
            && boundEntries[1].Length == 57 && boundEntries[1].Checksum == G515Profile.Crc32(bound.Flash[0x000A])
            && bound.Flash[0x0000].Skip(5).Take(10).SequenceEqual(Hex("0181014063DCB07A2708")) && bound.Flash[0x0008].SequenceEqual(boundProfile),
            "a change to the key bindings goes to a file the directory doesn't list, the entry keeping its number and the profile its link");
        G515KeyFiles.StoreBindings(bound, G515KeyFiles.ReadBindings(bound), KeyBindings.File(fewer.Take(2)));
        Check(OnboardEntry.Read(bound.Flash[0x0000])[1].Length == 24 && G515KeyFiles.ReadBindings(bound).Data.Length == 24,
            "fewer key bindings write a shorter file and entry");
        // With none left, as G HUB left it at 11:19 (docs/reports/g515-40b4-20261218-1119.txt): no 0x1B05 entry, the profile's link FF FF;
        // then the first ones in a new entry 02, file 0x0009, as at 09:37.
        bound.Flash[0x0008] = Hex(boundProfileHex);
        bound.Flash[0x0009] = boundFile;
        bound.Flash[0x0000] = Hex("261305DB020181014063DCB07A2708021B0540399EAE218C09FF");
        G515KeyFiles.StoreBindings(bound, G515KeyFiles.ReadBindings(bound), KeyBindings.File(new byte[0][]));
        var unbound = G515KeyFiles.ReadBindings(bound);
        Check(bound.Flash[0x0000].SequenceEqual(Hex("9BC985CA01018101406388D0450708FF"))
            && bound.Flash[0x0008].SequenceEqual(Hex(boundProfileHex.Replace("0002FFFFFFFF", "FFFFFFFFFFFF")))
            && unbound.Entry == null && KeyBindings.Records(unbound.Data).Count == 0,
            "removing the last key binding leaves the files as G HUB does");
        bound.Flash[0x0009] = new byte[0];
        G515KeyFiles.StoreBindings(bound, unbound, boundFile);
        Check(bound.Flash[0x0000].SequenceEqual(Hex("261305DB020181014063DCB07A2708021B0540399EAE218C09FF"))
            && bound.Flash[0x0008].SequenceEqual(Hex(boundProfileHex)) && bound.Flash[0x0009].SequenceEqual(boundFile),
            "the first key bindings get a file, an entry and the profile's link, as G HUB wrote them");
        // F2 Left click, F3 Mute and F4 a macro at 11:29 (docs/reports/g515-40b4-20261218-1129.txt): the macro in a second 0x1B05 file,
        // flag 00, kept; the bindings read as the mice's and built back the same.
        var actions = new FakeHidpp();
        var actionsFile = Hex("00030101008000000080010001020100000000000009000011010080000000800300E2");
        actions.Flash[0x0000] = Hex("AA82B82F030181014063E1D0539708021B050022CEB18D7009031B05402393AEA4FC0AFF");
        actions.Flash[0x0008] = Hex(boundProfileHex.Replace("0002FFFFFFFF", "0003FFFFFFFF"));
        actions.Flash[0x0009] = Hex("430004400032440004400032430005400032440005400032430006400032440006FF");
        actions.Flash[0x000A] = actionsFile;
        var actionsRead = G515KeyFiles.ReadBindings(actions);
        var actionBindings = KeyBindings.Records(actionsRead.Data).Select(KeyBindings.Binding).ToList();
        Check(actionsRead.Entry.File == 0x0A && actionsRead.Macros.ContainsKey(0x09)
            && actionBindings[0].SequenceEqual(Hex("80010001")) && actionBindings[1].SequenceEqual(Hex("00090000"))
            && actionBindings[2].SequenceEqual(Hex("800300E2"))
            && KeyBindings.File(KeyBindings.Records(actionsRead.Data).Select(record => KeyBindings.Record(record[0], KeyBindings.Binding(record))))
                .SequenceEqual(actionsFile)
            && Macros.Describe(Macros.Parse(actionsRead.Macros[0x09])).StartsWith("A"),
            "G HUB's clicks, media keys and macros on the G515 read as the mice's bindings and built back the same");
        // At 11:36 (docs/reports/g515-40b4-20261218-1136.txt) G HUB had the bindings in file 0x000B, entry 04, and three macros back to back
        // in 0x0009, at offsets 00, 22 and 38.
        var three = new FakeHidpp();
        three.Flash[0x0000] = Hex("9B9DA79503018101406353F08F8708021B050042987DB07409041B05403936BF8B140BFF");
        three.Flash[0x0008] = Hex(boundProfileHex.Replace("0002FFFFFFFF", "0004FFFFFFFF"));
        three.Flash[0x0009] = Hex("430004400032440004400032430005400032440005400032430006400032440006FF430007400032440007400032430008400032440008FF430010400032440010FF");
        three.Flash[0x000B] = Hex("000501010080000000800100010201000000000000090000030100000000000009003811010080000000800300E21201000000000000090022");
        var threeRead = G515KeyFiles.ReadBindings(three);
        Check(threeRead.Entry.File == 0x0B && threeRead.Entry.Number == 4
            && KeyBindings.Records(threeRead.Data).Select(KeyBindings.Binding).Where(Macros.IsMacro).Select(binding => binding[3])
                .SequenceEqual(new byte[] { 0x00, 0x38, 0x22 }),
            "key bindings in another file and three macros read as G HUB left them");
        // From 11:19's files (nothing bound), F2 Left click, F4 a new macro typing A, B, C and F3 Mute give 11:29's files byte for byte:
        // the macro file 0x0009 made first (entry 02, flags 00), then the bindings in 0x000A (entry 03), the profile pointing to it.
        var fileKeyboard = new FakeHidpp();
        fileKeyboard.Flash[0x0000] = Hex("9BC985CA01018101406388D0450708FF");
        fileKeyboard.Flash[0x0008] = Hex(boundProfileHex.Replace("0002FFFFFFFF", "FFFFFFFFFFFF"));
        var fileKeysWere = KeyBindings.Slots(new List<byte[]>(), 0x20);
        var fileKeys = Bindings.Copy(fileKeysWere);
        fileKeys[0x01] = Hex("80010001");
        fileKeys[0x02] = Macros.Taps(new[] { new byte[] { 0, 0x04 }, new byte[] { 0, 0x05 }, new byte[] { 0, 0x06 } });
        fileKeys[0x11] = Hex("800300E2");
        G515KeyFiles.StoreKeys(fileKeyboard, fileKeys, fileKeysWere);
        Check(fileKeyboard.Flash[0x0000].SequenceEqual(Hex("AA82B82F030181014063E1D0539708021B050022CEB18D7009031B05402393AEA4FC0AFF"))
            && fileKeyboard.Flash[0x0008].SequenceEqual(Hex(boundProfileHex.Replace("0002FFFFFFFF", "0003FFFFFFFF")))
            && fileKeyboard.Flash[0x0009].SequenceEqual(Hex("430004400032440004400032430005400032440005400032430006400032440006FF"))
            && fileKeyboard.Flash[0x000A].SequenceEqual(actionsFile) && fileKeys[0x02].SequenceEqual(Hex("00090000")),
            "a new macro and bindings on a G515 with none are written as G HUB wrote them");
        // A second macro goes after the first, its key pointing to it; the first and its key stay.
        var addedWere = Bindings.Copy(fileKeys);
        var added = Bindings.Copy(fileKeys);
        added[0x12] = Macros.Taps(new[] { new byte[] { 0, 0x07 }, new byte[] { 0, 0x08 } });
        G515KeyFiles.StoreKeys(fileKeyboard, added, addedWere);
        var addedRead = G515KeyFiles.ReadBindings(fileKeyboard);
        Check(added[0x12].SequenceEqual(Hex("00090022")) && addedRead.Macros[0x09].Length == 0x38
            && addedRead.Macros[0x09].Take(0x22).SequenceEqual(Hex("430004400032440004400032430005400032440005400032430006400032440006FF"))
            && KeyBindings.Slots(KeyBindings.Records(addedRead.Data), 0x20)[0x02].SequenceEqual(Hex("00090000"))
            && G515KeyFiles.MacrosOf(addedRead, added).Count == 2,
            "a second macro is added after the first in the G515's macro file");
        // Files over 255 bytes: 31 more bindings (35 in all, 387 bytes) and a macro file past 255, their lengths sent as two bytes.
        Func<byte[][], byte[][]> widened = keys => keys.Concat(Enumerable.Range(0, 0x40 - keys.Length)
            .Select(slot => (byte[])KeyBindings.DefaultAction.Bytes.Clone())).ToArray();
        var manyWere = widened(Bindings.Copy(added));
        var manyKeys = widened(Bindings.Copy(added));
        for (int slot = 0x20; slot < 0x3E; slot++) manyKeys[slot] = Hex("80020004");
        manyKeys[0x13] = Macros.Taps(Enumerable.Range(0x04, 26).Select(usage => new byte[] { 0, (byte)usage }).ToList());
        // The macros no longer fit between 09 and the bindings: they move, and the keys' pointers with them. Stopped before the
        // directory, the files it lists are still whole.
        fileKeyboard.RefusedWrites.Add(0x0000);
        bool moveStopped = false;
        try { G515KeyFiles.StoreKeys(fileKeyboard, Bindings.Copy(manyKeys), manyWere); }
        catch (TimeoutException) { moveStopped = true; }
        fileKeyboard.RefusedWrites.Clear();
        var afterMoveStop = G515KeyFiles.ReadBindings(fileKeyboard);
        Check(moveStopped && afterMoveStop.Data.SequenceEqual(addedRead.Data) && afterMoveStop.Macros[0x09].SequenceEqual(addedRead.Macros[0x09]),
            "a G515 macro file's move stopped before the directory leaves the listed files whole");
        G515KeyFiles.StoreKeys(fileKeyboard, manyKeys, manyWere);
        var manyRead = G515KeyFiles.ReadBindings(fileKeyboard);
        var manyEntries = OnboardEntry.Read(fileKeyboard.Flash[0x0000]);
        const int MovedTo = 0x0C;
        Check(manyEntries.All(entry => OnboardEntry.Fits(manyEntries.Where(neighbour => neighbour != entry), entry.File, entry.Length))
            && manyRead.Macros.Keys.SequenceEqual(new[] { MovedTo }) && manyKeys[0x02].SequenceEqual(Hex("000C0000"))
            && manyKeys[0x12].SequenceEqual(Hex("000C0022"))
            && KeyBindings.Slots(KeyBindings.Records(manyRead.Data), 0x40)[0x12].SequenceEqual(Hex("000C0022")),
            "a G515 macro file that would run into the next file moves, its keys' pointers with it");
        Check(manyRead.Data.Length == 2 + 11 * 35 && manyRead.Macros[MovedTo].Length > 0xFF
            && KeyBindings.Slots(KeyBindings.Records(manyRead.Data), 0x40)[0x3D].SequenceEqual(Hex("80020004"))
            && G515KeyFiles.MacrosOf(manyRead, manyKeys).Count == 3,
            "G515 files over 255 bytes are written whole");
        // A key given a macro at its old place, as the screen has it after a save that failed past the directory: refused.
        var staleKeys = Bindings.Copy(manyKeys);
        staleKeys[0x15] = Hex("00090000");
        Check(Refused(() => G515KeyFiles.StoreKeys(fileKeyboard, staleKeys, Bindings.Copy(manyKeys)))
            && G515KeyFiles.ReadBindings(fileKeyboard).Data.SequenceEqual(manyRead.Data), "a pointer to a macro file that moved isn't saved");
        // A macro with a jump (forward, or back to its own start), or a macro record of a layout not seen: the file doesn't move, and
        // nothing is written.
        foreach (var odd in new[]
        {
            new[] { "0201000000000000090000", "6000090005430004440004FF" },
            new[] { "0201000000000000090000", "4300044400046000090000FF" },
            new[] { "0201000000000100090000", "430004440004FF" }
        })
        {
            var jumping = new FakeHidpp();
            var jumpMacro = Hex(odd[1]);
            var oddBindings = Hex("0001" + odd[0]);
            jumping.Flash[0x0008] = Hex(boundProfileHex.Replace("0002FFFFFFFF", "0003FFFFFFFF"));
            jumping.Flash[0x0009] = jumpMacro;
            jumping.Flash[0x000A] = oddBindings;
            var jumpDirectory = Hex("0000000003" + "0181014063" + "0000000008FF");
            jumpDirectory[4] = 1;
            G515Profile.Put32(jumpDirectory, 10, G515Profile.Crc32(jumping.Flash[0x0008]));
            jumpDirectory = OnboardEntry.Added(jumpDirectory, OnboardEntry.Build(2, 0x1B05, 0x00, 0x09, jumpMacro));
            jumpDirectory = OnboardEntry.Added(jumpDirectory, OnboardEntry.Build(3, 0x1B05, 0x40, 0x0A, oddBindings));
            G515Profile.FixChecksum(jumpDirectory);
            jumping.Flash[0x0000] = jumpDirectory;
            var jumpWere = KeyBindings.Slots(KeyBindings.Records(oddBindings), 0x20);
            var jumpKeys = Bindings.Copy(jumpWere);
            jumpKeys[0x13] = Macros.Taps(Enumerable.Range(0x04, 26).Select(usage => new byte[] { 0, (byte)usage }).ToList());
            Check(Refused(() => G515KeyFiles.StoreKeys(jumping, jumpKeys, jumpWere)) && jumping.Flash[0x0000].SequenceEqual(jumpDirectory)
                && jumping.Flash[0x0009].SequenceEqual(jumpMacro) && jumping.Flash[0x000A].SequenceEqual(oddBindings),
                "a macro file G-Lite can't move whole stays (" + string.Join(", ", odd) + ")");
        }
        // A save that stops before the directory: the files it lists read as they were, and the save goes through again.
        var stopped = Bindings.Copy(manyKeys);
        stopped[0x14] = Macros.Taps(new[] { new byte[] { 0, 0x1D } });
        stopped[0x01] = Hex("800300E9");
        var stoppedWere = Bindings.Copy(manyKeys);
        var directoryBefore = fileKeyboard.Flash[0x0000];
        fileKeyboard.RefusedWrites.Add(0x0000);
        bool stoppedThrew = false;
        try { G515KeyFiles.StoreKeys(fileKeyboard, Bindings.Copy(stopped), stoppedWere); }
        catch (TimeoutException) { stoppedThrew = true; }
        fileKeyboard.RefusedWrites.Clear();
        var afterStop = G515KeyFiles.ReadBindings(fileKeyboard);
        Check(stoppedThrew && fileKeyboard.Flash[0x0000].SequenceEqual(directoryBefore) && afterStop.Data.SequenceEqual(manyRead.Data)
            && afterStop.Macros[MovedTo].SequenceEqual(manyRead.Macros[MovedTo]),
            "a G515 key save that stops before the directory leaves the files it lists as they were");
        G515KeyFiles.StoreKeys(fileKeyboard, stopped, stoppedWere);
        var retried = G515KeyFiles.ReadBindings(fileKeyboard);
        int macrosEnd = manyRead.Macros[MovedTo].Length;
        Check(stopped[0x14].SequenceEqual(new byte[] { 0x00, MovedTo, (byte)(macrosEnd >> 8), (byte)macrosEnd })
            && retried.Macros[MovedTo].Length == macrosEnd + Macros.NewBody(Macros.Taps(new[] { new byte[] { 0, 0x1D } })).Length
            && KeyBindings.Slots(KeyBindings.Records(retried.Data), 0x40)[0x01].SequenceEqual(Hex("800300E9")),
            "the save goes through again after one that stopped, its new macro placed once");
        // The first binding stopped between the profile and the directory: the profile links to an entry not listed and its CRC32 no
        // longer matches; a restore mends the CRC32, the stale link is read, and the next save sets it.
        var halfway = new FakeHidpp();
        halfway.Flash[0x0000] = Hex("9BC985CA01018101406388D0450708FF");
        halfway.Flash[0x0008] = Hex(boundProfileHex.Replace("0002FFFFFFFF", "FFFFFFFFFFFF"));
        var halfwayBackup = G515Profile.Read(halfway);
        var halfwayWere = KeyBindings.Slots(new List<byte[]>(), 0x20);
        var halfwayKeys = Bindings.Copy(halfwayWere);
        halfwayKeys[0x01] = Hex("80010001");
        halfway.RefusedWrites.Add(0x0000);
        try { G515KeyFiles.StoreKeys(halfway, Bindings.Copy(halfwayKeys), halfwayWere); }
        catch (TimeoutException) { }
        halfway.RefusedWrites.Clear();
        bool halfwayRefused = false;
        try { G515KeyFiles.ReadBindings(halfway); }
        catch (RefusedException) { halfwayRefused = true; }
        bool linkedAhead = halfway.Flash[0x0008][93] == 0x00 && halfway.Flash[0x0008][94] == 0x02;
        G515Profile.Restore(halfway, halfwayBackup, null);
        var mended = G515KeyFiles.ReadBindings(halfway);
        G515KeyFiles.StoreKeys(halfway, Bindings.Copy(halfwayKeys), halfwayWere);
        var relinked = G515KeyFiles.ReadBindings(halfway);
        Check(halfwayRefused && linkedAhead && mended.Entry == null && relinked.Entry != null
            && halfway.Flash[0x0008][94] == relinked.Entry.Number && KeyBindings.Records(relinked.Data).Count == 1,
            "a first key binding stopped halfway is mended by a restore and the next save");
        // A whole backup (G515Profile.Whole), from the 11:36 files: restored after a factory reset, every file goes back where it was,
        // byte for byte; one stopped before the directory is mended by the same restore again.
        Func<FakeHidpp, string> keysOf = keyFileKeyboard =>
        {
            var keysRead = G515KeyFiles.ReadBindings(keyFileKeyboard);
            var keySlots = KeyBindings.Slots(KeyBindings.Records(keysRead.Data), 0x20);
            var bodies = G515KeyFiles.MacrosOf(keysRead, keySlots);
            return string.Join(" ", keySlots.Select(binding =>
            {
                byte[] body;
                return !Macros.IsMacro(binding) ? Macros.Key(binding) : bodies.TryGetValue(Macros.Key(binding), out body) ? Macros.Key(body) : "missing";
            }));
        };
        string threeKeys = keysOf(three);
        var threeFiles = three.Flash.Where(pair => pair.Key < 0x0100).ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone());
        Func<bool> threeBack = () => threeFiles.All(pair => three.Flash[pair.Key].SequenceEqual(pair.Value));
        var wholeBackup = G515Profile.Whole(three);
        G515Profile.FactoryReset(three);
        bool resetDropped = G515KeyFiles.ReadBindings(three).Entry == null;
        G515Profile.Restore(three, new Backups.Entry { Data = wholeBackup }.Files, wholeBackup);
        Check(resetDropped && wholeBackup.ContainsKey("0009") && wholeBackup.ContainsKey("000B") && threeBack() && keysOf(three) == threeKeys
            && !threeKeys.Contains("missing"),
            "a whole G515 backup puts every file back where it was");
        G515Profile.FactoryReset(three);
        three.RefusedWrites.Add(0x0000);
        bool restoreStopped = false;
        try { G515Profile.Restore(three, new Backups.Entry { Data = wholeBackup }.Files, wholeBackup); }
        catch (TimeoutException) { restoreStopped = true; }
        three.RefusedWrites.Clear();
        G515Profile.Restore(three, new Backups.Entry { Data = wholeBackup }.Files, wholeBackup);
        Check(restoreStopped && threeBack(), "a whole restore stopped before the directory is mended by the same restore again");
        var incomplete = new Dictionary<string, byte[]>(wholeBackup);
        incomplete.Remove("0009");
        bool incompleteRefused = false;
        try { G515Profile.Restore(three, new Backups.Entry { Data = incomplete }.Files, incomplete); }
        catch (RefusedException) { incompleteRefused = true; }
        Check(incompleteRefused && threeBack(), "a whole backup missing a file it lists is refused");
        // A backup from before (no WholeMark) still restores the lighting only, the keys as they are.
        var lightingOnly = Backups.FromFiles(G515Profile.Read(three));
        G515Profile.Restore(three, new Backups.Entry { Data = lightingOnly }.Files, lightingOnly);
        Check(threeBack() && keysOf(three) == threeKeys, "a G515 backup without its key files leaves the key bindings as they are");
        G515Profile.FactoryReset(remapped);
        Check(remapped.Flash[0x0008].SequenceEqual(factory)
            && remapped.Flash[0x0000].SequenceEqual(G515Profile.BuildDirectory(factoryDir, factory)),
            "a factory reset writes the factory profile and a directory without the key bindings");
        System.IO.File.WriteAllLines(System.IO.Path.Combine(Backups.Folder("T"), "20250101-120000-000.txt"),
            System.IO.File.ReadAllLines(saved[0].File));
        Check(Backups.List("T").Any(entry => entry.When == new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Local).ToUniversalTime()),
            "backups named in local time still read");
        System.IO.File.Delete(System.IO.Path.Combine(Backups.Folder("T"), "20250101-120000-000.txt"));
        for (int i = 0; i < Backups.Keep + 3; i++)
        {
            G515Profile.Store(keyboard, new Lighting { Effect = 0x01, Color = i + 1 });
            Backups.Save("T", G515Profile.Read(keyboard));
        }
        saved = Backups.List("T");
        Check(saved.Count == Backups.Keep + 1 && saved.Count(entry => entry.First) == 1 && saved.Last().First,
            "the first backup stays, with the last ten");
        G515Profile.Store(keyboard, blue);
        Backups.Save("U", G515Profile.Read(keyboard));
        Backups.Move("T", "U");
        saved = Backups.List("U");
        Check(saved.Count == Backups.Keep + 2 && saved.Count(entry => entry.First) == 2
            && !System.IO.Directory.Exists(Backups.Folder("T")), "backups moved to a folder that exists merge into it");
        System.IO.Directory.Delete(Backups.Root, true);

        var dpis = MouseProtocol.DpiList(Hex("000064e0326400"));
        Check(dpis.Length == 511 && dpis[0] == 100 && dpis[1] == 150 && dpis.Last() == 25600, "DPI range with a step");
        var g602 = new FakeG602();
        var g602State = new G602Mouse().Read(g602);
        Check(g602State.Stages.SequenceEqual(new[] { 500, 1000, 1500, 2000, 2500 }) && g602State.Stage == 2 && g602State.Dpi == 1500
            && g602State.Rate == 500 && g602State.ShiftDpi == 1000 && g602State.Savable && !g602State.HasLight, "a G602's profile is read");
        Check(string.Join(", ", g602State.Buttons.Select(Bindings.Describe))
            == "Left click, Right click, Middle click, Disabled, V, Disabled, Disabled, Alt, Battery level, DPI down, DPI up",
            "a G602's buttons are read, the left one first");
        var g602Built = G602Mouse.Build(g602.Profile, new MouseSettings { Dpi = 1750, Stage = 3, Rate = 125 }, 2);
        Check(g602Built[7] == 7 && g602Built[1] == 3 && g602Built[2] == 3
            && Enumerable.Range(0, 45).All(i => i == 7 || i == 1 || i == 2 || g602Built[i] == g602.Profile[i]),
            "a G602 save writes only the stage's DPI, the default stage and the rate");
        var g602Buttons = Bindings.Copy(g602State.Buttons);
        g602Buttons[3] = new byte[] { 0x90, 0x07, 0x00, 0x00 };
        g602Buttons[4] = new G602Mouse().Actions.First(action => action.Name == "Default DPI").Bytes;
        g602Buttons[10] = Bindings.Key(3, 0x04);
        g602Built = G602Mouse.Build(g602.Profile, new MouseSettings { Dpi = 2000, Stage = 3, ShiftDpi = 250, Buttons = g602Buttons }, 3);
        Check(g602Built[3] == 1 && g602Built[18] == 0x15 && g602Built[21] == 0x16 && g602Built[23] == 0 && g602Built[39] == 0 && g602Built[40] == 3 && g602Built[41] == 4
            && Enumerable.Range(0, 45).All(i => i == 3 || i == 18 || i == 21 || i == 23 || i >= 39 && i <= 41 || g602Built[i] == g602.Profile[i]),
            "a G602 save writes the DPI shift and only the buttons that changed, and no default stage when none was picked");
        var g602Backup = (byte[])g602.Profile.Clone();
        new G602Mouse().Save(g602, g602State, g602.Profile, new MouseSettings { Dpi = 2500, Stage = 4 });
        bool g602Moved = g602.Stage == 4 && g602.Profile[2] == 4;
        new G602Mouse().Restore(g602, g602State, g602.Profile, g602Backup);
        Check(g602Moved && g602.Stage == 2 && g602.Profile.SequenceEqual(g602Backup), "a G602 restore goes back to the backup's default stage");
        Check(MouseProtocol.RateList(0x8B).SequenceEqual(new[] { 125, 250, 500, 1000 }), "report rates from their bits");
        foreach (var effect in MouseProtocol.Effects)
        {
            var light = new MouseLight { Effect = effect.Id, Color = 0x3080FF, Period = 4000, Bright = 50 };
            var back = MouseProtocol.Decode(new[] { effect.Id }.Concat(MouseProtocol.Encode(light)).ToArray());
            Check(back != null && back.Effect == effect.Id, effect.Name + " mouse effect");
            if (effect.Id != 0) Check(back.Bright == 50, effect.Name + " mouse brightness");
            if (effect.Color) Check(back.Color == 0x3080FF, effect.Name + " mouse color");
            if (effect.Speed) Check(back.Period == 4000, effect.Name + " mouse period");
        }
        var mouse = new FakeMouse();
        var mouseState = MouseProtocol.Read(mouse);
        Check(mouseState.Dpi == 1600 && mouseState.Stage == 2 && mouseState.Stages.SequenceEqual(new[] { 400, 800, 1600, 3200, 6400 })
            && mouseState.Onboard && mouseState.Rate == 1000
            && mouseState.Light != null && mouseState.Light.Effect == 0x03
            && mouseState.Light.Period == 8000 && mouseState.Zones.Count == 2,
            "mouse state read from its onboard profile");
        MouseProtocol.SetStage(mouse, 3);
        MouseProtocol.SetLight(mouse, mouseState, new MouseLight { Effect = 0x0A, Color = 0xFF0000, Period = 3000, Bright = 80 });
        Check(mouse.Dpi == 3200 && mouse.Zones[1][1] == 3 && mouse.Zones[1][2] == 0xFF && mouse.Zones[1][8] == 80,
            "mouse stage and lighting are set");
        var mouseRoundTrip = MouseSettings.FromText(
            new MouseSettings { Dpi = 1200, Light = new MouseLight { Effect = 0x0A, Color = 0x30D050, Period = 3000, Bright = 70 } }
                .ToText());
        Check(mouseRoundTrip.Dpi == 1200
            && mouseRoundTrip.Light.Same(new MouseLight { Effect = 0x0A, Color = 0x30D050, Period = 3000, Bright = 70 }),
            "a mouse profile round-trips through text");
        var real = Hex("01020290012003d007800c0019ffffffff00ffffffffffffffffffffffffffff8001000180010002800100048001000880010010900500008001000880010010ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff8001000180010002800100048001000880010010900500008001000880010010ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff440065006600610075006c0074000000000000000000000000000000000000000000000000000000000000000000000001ffffff0000000000000001ffffff00000000000000ffffffffffffffffffffffffffffffffffffffffffff00bfdd");
        Check(MouseProtocol.Valid(real) && MouseProtocol.Crc(real, 253) == 0xBFDD, "the profile checksum matches the real mouse");
        var mouseLight = new MouseLight { Effect = 0x0A, Color = 0xFF0000, Period = 3000, Bright = 80 };
        var built = MouseProtocol.Build(real, new MouseSettings { Dpi = 1200, Rate = 500, Light = mouseLight, Stage = 2 }, 2);
        var allowed = new HashSet<int>(new[] { 0, 1, 253, 254 }.Concat(Enumerable.Range(3, 10)).Concat(Enumerable.Range(0xD0, 22)));
        Check(MouseProtocol.Valid(built) && built[0] == 2 && built[1] == 2
            && MouseProtocol.StagesOf(built).SequenceEqual(new[] { 400, 800, 1200, 3200, 6400 })
            && built[0xD0] == 0x0A && built[0xDB] == 0x0A && Enumerable.Range(0, 255).All(i => allowed.Contains(i) || built[i] == real[i]),
            "a saved mouse profile changes only DPI, report rate and lighting");
        var picked = MouseProtocol.Build(real, new MouseSettings { Dpi = 800, Stage = 1 }, 2);
        Check(picked[1] == 1 && MouseProtocol.StagesOf(picked).SequenceEqual(MouseProtocol.StagesOf(real)) && picked[0] == real[0],
            "saving a DPI stage only makes it the default");
        var moved = MouseProtocol.Build(real, new MouseSettings { Dpi = 800, Stage = 2 }, 2);
        Check(moved[1] == 2 && MouseProtocol.StagesOf(moved).SequenceEqual(new[] { 400, 800, 800, 3200, 6400 }),
            "a stage dragged to another stage's value keeps its place");
        var secondMouse = new FakeMouse();
        var secondState = MouseProtocol.Read(secondMouse);
        Check(secondState.Savable && secondState.Sector == 1 && secondState.SectorSize == 255 && secondState.Format == 3,
            "the fake mouse can be saved to");
        MouseProtocol.Store(secondMouse, secondState, MouseProtocol.Build(secondState.Profile,
            new MouseSettings
            {
                Dpi = 3200, Rate = 500, Stage = 3,
                Light = new MouseLight { Effect = 0x01, Color = 0xFF2020, Bright = 100 }
            },
            2));
        var savedState = MouseProtocol.Read(secondMouse);
        Check(savedState.Dpi == 3200 && savedState.Rate == 500
            && savedState.Light != null && savedState.Light.Effect == 0x01 && savedState.Light.Color == 0xFF2020
            && secondMouse.Reloads == 1 && savedState.ProfileOk, "saving to the mouse sticks and reloads the profile");
        MouseProtocol.Store(secondMouse, savedState,
            MouseProtocol.Factory(MouseProtocol.ReadSector(secondMouse, MouseProtocol.RomSector, 255), savedState.Profile, savedState));
        var restoredState = MouseProtocol.Read(secondMouse);
        Check(restoredState.Dpi == 1600 && restoredState.Light.Effect == 0x03 && restoredState.ProfileOk
            && System.Text.Encoding.Unicode.GetString(restoredState.Profile, 0xA0, 14) == "Default",
            "the factory profile comes back with the profile's name");
        int refusals = 0;
        foreach (var sector in new[] { 0x0000, 0x0101 })
        {
            try { MouseProtocol.WriteSector(secondMouse, sector, restoredState.Profile); } catch (RefusedException) { refusals++; }
        }
        var broken = (byte[])restoredState.Profile.Clone();
        broken[5] ^= 1;
        try { MouseProtocol.WriteSector(secondMouse, 1, broken); } catch (RefusedException) { refusals++; }
        Check(refusals == 3 && MouseProtocol.Valid(secondMouse.Sectors[1]) && MouseProtocol.Valid(secondMouse.Sectors[0x0101]) == false,
            "the directory, the factory profile and bad checksums are never written");
        Check(!restoredState.Fresh, "a mouse with a profile isn't set up again");
        var fresh = new FakeMouse(true);
        var freshFactory = (byte[])fresh.Sectors[0x0101].Clone();
        var freshState = MouseProtocol.Read(fresh);
        Check(freshState.Fresh && freshState.Writable && freshState.Savable && freshState.Sector == 0x0101,
            "a mouse with only its factory profile can be saved to");
        int freshRefusals = 0;
        try { MouseProtocol.Store(fresh, freshState, MouseProtocol.Build(freshState.Profile, new MouseSettings { Dpi = 800 }, 2)); }
        catch (RefusedException) { freshRefusals++; }
        try { MouseProtocol.Setup(secondMouse, restoredState, restoredState.Profile); } catch (RefusedException) { freshRefusals++; }
        try { MouseProtocol.Directory(255, 0); } catch (RefusedException) { freshRefusals++; }
        Check(freshRefusals == 3 && !fresh.Sectors.ContainsKey(0x0001) && !fresh.Sectors.ContainsKey(0x0000),
            "setting up is refused on a mouse that has a profile, and a save never writes the factory profile");
        MouseProtocol.Setup(fresh, freshState,
            MouseProtocol.Build(freshState.Profile, new MouseSettings { Dpi = 3200, Rate = 500, Stage = 3 }, 2));
        var setUpState = MouseProtocol.Read(fresh);
        var writtenDirectory = fresh.Sectors[0x0000];
        Check(setUpState.Sector == 1 && !setUpState.Fresh && setUpState.Savable
            && setUpState.Dpi == 3200 && setUpState.Rate == 500 && fresh.Reloads == 1
            && MouseProtocol.Valid(writtenDirectory) && writtenDirectory.Take(8).SequenceEqual(FakeHidpp.Hex("00010100FFFF0000"))
            && writtenDirectory.Skip(8).Take(245).All(value => value == 0xFF) && fresh.Sectors[0x0101].SequenceEqual(freshFactory),
            "the first save writes the profile and the directory, and leaves the factory profile as it was");

        var hero = new FakeMouse { Info = "01020105050B1000FF0A01" };
        var heroState = MouseProtocol.Read(hero);
        MouseProtocol.Store(hero, heroState, MouseProtocol.Build(heroState.Profile, new MouseSettings { Dpi = 3200 }, 2));
        var heroFresh = new FakeMouse(true) { Info = "01020105050B1000FF0A01" };
        heroFresh.Sectors[0x0000] = new byte[255];
        var heroFreshState = MouseProtocol.Read(heroFresh);
        MouseProtocol.Setup(heroFresh, heroFreshState, MouseProtocol.Build(heroFreshState.Profile, new MouseSettings { Dpi = 800 }, 2));
        Check(heroState.Savable && MouseProtocol.Read(hero).Dpi == 3200 && heroFreshState.Fresh && heroFreshState.Savable
            && MouseProtocol.Valid(heroFresh.Sectors[0x0000]) && MouseProtocol.Read(heroFresh).Sector == 1
            && MouseProtocol.Unwritten(Enumerable.Repeat((byte)0xFF, 255).ToArray()) && !MouseProtocol.Unwritten(restoredState.Profile),
            "profile format 2 (G502 HERO) saves like format 3, a directory of zeros counts as none");

        var proteus = FakeMouse.ProteusCore();
        var proteusState = MouseProtocol.Read(proteus);
        Check(proteusState.LedLogo == 2 && proteusState.DpiLed == 0 && proteusState.DpiLightMode == MouseProtocol.DpiLightsAfterChange
            && proteusState.DpiLightModes.Length == 3 && proteusState.AngleSnapping == false,
            "the original G502's logo, DPI lights and angle snapping are read");
        MouseProtocol.SetAngleSnapping(proteus, true);
        var snappingLive = MouseProtocol.Read(proteus);
        var snappingBuilt = MouseProtocol.Build(snappingLive.Profile, new MouseSettings { Dpi = 2400, Stage = 1, AngleSnapping = true }, 0);
        MouseProtocol.SetAngleSnapping(proteus, false);
        Check(snappingLive.AngleSnapping == true && snappingLive.SavedAngleSnapping == false && snappingBuilt[0x11] == 1 && MouseProtocol.Valid(snappingBuilt)
            && Enumerable.Range(0, 254).All(i => i == 0x11 || snappingBuilt[i] == snappingLive.Profile[i]),
            "angle snapping set live isn't in the profile until a save, which writes only byte 0x11 for it");
        var gproLeds = MouseProtocol.Read(FakeMouse.ProWireless());
        var logoAndZones = MouseProtocol.Read(new FakeMouse { Leds = new[] { "000203000307", "010401008000" } });
        Check(gproLeds.DpiLed == 1 && gproLeds.AngleSnapping == null && logoAndZones.DpiLed == 0 && logoAndZones.LedLogo == -1,
            "a mouse with 0x8070 zones gets its DPI lights from 0x1300, not its logo");
        var proteusBefore = (byte[])proteus.Sectors[0x0001].Clone();
        var proteusWant = new MouseSettings { Dpi = 2800, Stage = 1, Rate = 500 };
        MouseProtocol.Store(proteus, proteusState, MouseProtocol.Build(proteusState.Profile, proteusWant, 0));
        var proteusSaved = proteus.Sectors[0x0001];
        Check(proteusState.Savable && proteusState.SectorSize == 256 && proteusState.Stages.SequenceEqual(new[] { 1200, 2400, 3200, 6400 })
            && proteusSaved.Length == 256 && MouseProtocol.Valid(proteusSaved) && MouseProtocol.Read(proteus).Stages[1] == 2800
            && proteusSaved[0] == 2 && Enumerable.Range(0, 254).All(i => proteusSaved[i] == proteusBefore[i] || i == 0 || i == 5 || i == 6)
            && MouseProtocol.Valid(MouseProtocol.Factory(proteus.Sectors[0x0101], proteusSaved, proteusState)),
            "profile format 1 (the original G502) saves like format 3 in its 256-byte sectors, only the stage and rate change");

        int[] offSlots, gamingSoftwareOffSlots;
        var slots = MouseProtocol.DirectoryProfiles(FakeHidpp.Hex("000101FF000200FF000300FFFFFFFFFF"), 5, out offSlots);
        var gamingSoftwareSlots = MouseProtocol.DirectoryProfiles(FakeHidpp.Hex("0001010000020100FFFF0000"), 3, out gamingSoftwareOffSlots);
        Check(slots.SequenceEqual(new[] { 1, 2, 3 }) && offSlots.SequenceEqual(new[] { 2, 3 })
            && gamingSoftwareSlots.SequenceEqual(new[] { 1, 2 }) && gamingSoftwareOffSlots.Length == 0
            && MouseProtocol.DirectoryProfiles(FakeHidpp.Hex("000101FF000202FF"), 5, out offSlots).Length == 0
            && MouseProtocol.DirectoryProfiles(FakeHidpp.Hex("000101FF000102FF"), 5, out offSlots).Length == 0
            && MouseProtocol.DirectoryProfiles(FakeHidpp.Hex("000101FF000100FF"), 5, out offSlots).Length == 0,
            "the profile directory lists every profile, those turned off too (G HUB), and an odd entry makes it no list");

        var dex = FakeMouse.Dex();
        dex.Sectors[0x0000] = FakeHidpp.Hex("000101FF000201FF").Concat(Enumerable.Repeat((byte)0xFF, 247)).ToArray();
        var dexListed = MouseProtocol.Read(dex).Profiles;
        dex.Sectors[0x0000] = FakeHidpp.Hex("000100FF000200FF").Concat(Enumerable.Repeat((byte)0xFF, 247)).ToArray();
        Check(dexListed.SequenceEqual(new[] { 1, 2 }) && MouseProtocol.Read(dex).Profiles.Length == 0,
            "a format 7 mouse (the DEX) lists its profiles, but none when the one running reads as off, the byte meaning something else");

        var headset = new FakeHeadset();
        var headsetState = HeadsetProtocol.Read(headset, new FoundDevice { Name = "PRO X Wireless Gaming Headset" }, true);
        Check(headsetState.HasSidetone && headsetState.HasOff && headsetState.Set.Sidetone == 30 && headsetState.Set.AutoOffMinutes == 30
            && headsetState.Millivolts == 3926 && !headsetState.Charging, "headset sidetone, auto-off and battery are read");
        HeadsetProtocol.SetSidetone(headset, 55);
        HeadsetProtocol.SetOff(headset, 10);
        Check(headset.Sidetone == 55 && headset.AutoOffMinutes == 10, "headset sidetone and auto-off are set");
        var headsetRoundTrip = HeadsetSettings.FromText(new HeadsetSettings { Sidetone = 20, AutoOffMinutes = 15 }.ToText());
        Check(headsetRoundTrip.Sidetone == 20 && headsetRoundTrip.AutoOffMinutes == 15, "a headset profile round-trips through text");
        var g733 = new FakeHeadset { Lights = true };
        var g733State = HeadsetProtocol.Read(g733, new FoundDevice { Name = "G733 Gaming Headset", Features = new[] { 0x8070 } }, false);
        Check(g733State.Zones.Count == 2 && (g733State.Zones[0][ZoneLighting.Place] & 0xFF) == 2 && g733State.Set.Lights.Length == 2
            && g733State.Set.Lights.All(light => light.Effect == 0x03 && light.Period == 10000 && light.Bright == 100)
            && g733State.PowerOn[StartupEffect.Effect] == true, "a G733's zones, what they run (fn 14) and its startup effect are read");
        HeadsetProtocol.SetLight(g733, g733State, 1, new MouseLight { Effect = 0x0A, Color = 0x3080FF, Period = 4000, Bright = 50 }, true);
        Check(g733.Slots[1] == 2 && g733.LightPersistence == 1
            && g733.Parameters[1].SequenceEqual(new byte[] { 0x30, 0x80, 0xFF, 0x0F, 0xA0, 0, 50, 0, 0, 0 }),
            "a headset zone's Breathe goes as g733-control encodes it, with persistence 1");
        var refusingG733 = new FakeHeadset { Lights = true, LightsInfoRefused = true };
        var refusingState = HeadsetProtocol.Read(refusingG733,
            new FoundDevice { Name = "G733 Gaming Headset", Path = "hid#vid_046d&pid_0afe", Features = new[] { 0x8070 } }, false);
        Check(refusingState.Zones != null && refusingState.Zones.Count == 2 && refusingState.Set.Lights.All(light => light != null && light.Effect == 0x03),
            "a G733 that refuses 0x8070 fn 0 still gets its two zones");
        Check(HeadsetProtocol.Read(new FakeHeadset { Lights = true, LightsInfoRefused = true },
            new FoundDevice { Name = "G935 Gaming Headset", Path = "hid#vid_046d&pid_0a87", Features = new[] { 0x8070 } }, false).Zones == null,
            "another headset that refuses it gets no lights");
        var silentState = HeadsetProtocol.Read(new FakeHeadset { Lights = true, LightsInfoRefused = true, SilentLights = true },
            new FoundDevice { Name = "G733 Gaming Headset", Path = "hid#vid_046d&pid_0afe", Features = new[] { 0x8070 } }, false);
        Check(silentState.HasSidetone && silentState.Zones.Count == 2 && silentState.Set.Lights.All(light => light == null),
            "one that doesn't say what its zones run still gets them, and its sidetone");
        var lightsRoundTrip = HeadsetSettings.FromText(new HeadsetSettings
        {
            Sidetone = 20, AutoOffMinutes = 15, Lights = new[] { new MouseLight { Effect = 0x01, Color = 0xFF2020 }, null }
        }.ToText());
        Check(lightsRoundTrip.Bands == null && lightsRoundTrip.Lights.Length == 2 && lightsRoundTrip.Lights[0].Color == 0xFF2020
            && lightsRoundTrip.Lights[1] == null && HeadsetSettings.FromText("20,15,0 1").Lights == null,
            "a headset profile's lights round-trip through text, and older ones have none");
        var dimmed = new MouseLight { Effect = 0x01, Color = 0xFF2020, Bright = 40 };
        var dimmedRead = MouseProtocol.Decode(new byte[] { 0x01 }.Concat(ZoneLighting.Encode(dimmed)).ToArray());
        Check(dimmedRead.Color != dimmed.Color && HeadsetSettings.SameLights(new[] { dimmed }, new[] { dimmedRead })
            && !HeadsetSettings.SameLights(new[] { dimmed }, new[] { new MouseLight { Effect = 0x01, Color = 0xFF2020, Bright = 50 } }),
            "a dimmed Static that reads back rounded is the same light as sent");
        // The A50 X's sidetone set to 5 with software id 0xB, as LibreHub's frames: `02 0C 06 00 09 1B 01 FF 05`, 64 bytes.
        var sidetoneFrame = A50XBaseStation.Frame(0x09, 0x1B, new byte[] { 0x01, 0xFF, 0x05 });
        Check(sidetoneFrame.Length == 64 && sidetoneFrame.Take(9).SequenceEqual(new byte[] { 0x02, 0x0C, 0x06, 0x00, 0x09, 0x1B, 0x01, 0xFF, 0x05 })
            && sidetoneFrame.Skip(9).All(value => value == 0), "an A50 X Centurion frame");
        var a50xPreset = A50XSettings.FromText(new A50XSettings { Sidetone = 3, NoiseGate = 4, Light = 0, SleepMinutes = 0, Tones = 2 }.ToText());
        Check(a50xPreset.Sidetone == 3 && a50xPreset.NoiseGate == 4 && a50xPreset.Light == 0 && a50xPreset.SleepMinutes == 0
            && a50xPreset.Tones == 2 && a50xPreset.Volume == -1 && A50XSettings.FromText("20,15") == null, "A50 X presets");
        var withBands = new A50XSettings { Sidetone = 3, NoiseGate = 4, Light = 0, SleepMinutes = 0, Tones = 2 };
        withBands.Bands[A50XProtocol.Headphones] = Enumerable.Range(0, 10).Select(i => 100 + i).ToArray();
        var bandsRead = A50XSettings.FromText(withBands.ToText());
        Check(bandsRead.SameBands(withBands, A50XProtocol.Headphones) && bandsRead.Bands[A50XProtocol.Microphone] == null
            && A50XSettings.FromText(withBands.ToText().Replace(" 109", " 241")).Bands[A50XProtocol.Headphones] == null,
            "an A50 X preset's equalizers round-trip through text");
        // An equalizer write as LibreHub and HeadsetControl's A50 Gen 5 give it: fn 2 `01 03 00`, then each band `<hertz BE16> 16 <gain
        // BE16>`, 56 bytes long.
        var station = new FakeA50X();
        string written = null;
        Hidpp.Tap = text => written = text;
        var stationState = A50XProtocol.Read(station);
        A50XProtocol.SetEqualizer(station, stationState.Equalizers[A50XProtocol.Headphones], A50XProtocol.Headphones,
            Enumerable.Repeat(140, 10).ToArray());
        Hidpp.Tap = null;
        Check(written != null && written.Replace(" ", "").ToUpperInvariant().Contains("010300001416008C00321600 8C".Replace(" ", ""))
            && station.Bands[1].All(gain => gain == 140) && station.Qs[1].All(q => q == 0x16), "an A50 X equalizer write: " + written);
        // An equalizer event (`<instance> <slot> 00` and the bands) is taken only with the frequencies read.
        Func<int, byte[]> equalizerEvent = hertz => FakeA50X.Event(A50XProtocol.Equalizer, new byte[] { 1, 3, 0 }.Concat(Enumerable.Range(0, 10)
            .SelectMany(i => new[] { (byte)((i == 0 ? hertz : stationState.Equalizers[1].Frequencies[i]) >> 8),
                (byte)(i == 0 ? hertz : stationState.Equalizers[1].Frequencies[i]), (byte)0x16, (byte)0, (byte)150 })).ToArray());
        var heard = stationState.Set.Clone();
        bool rightTaken = A50XProtocol.Heard(stationState, equalizerEvent(20), heard) == A50XProtocol.Equalizer && heard.Bands[1].All(gain => gain == 150);
        var notHeard = stationState.Set.Clone();
        A50XProtocol.Heard(stationState, equalizerEvent(21), notHeard);
        Check(rightTaken && notHeard.SameBands(stationState.Set, 1), "an A50 X equalizer event, and one with other frequencies left out");
        // A base station whose root doesn't answer (the A50 Gen 5, maybe) is read at HeadsetControl's indexes.
        var silent = A50XProtocol.Read(new FakeA50X { SilentRoot = true });
        Check(silent.Set.Volume == 15 && silent.Set.Sidetone == 3 && silent.Set.Mix == 6 && silent.Set.Light == 50
            && silent.Equalizers[A50XProtocol.Headphones] != null && silent.Set.SleepMinutes == -1, "an A50 X read without root");
        // The A30's dongle's five collections in a30-004f-20261229-1325.txt: page, usage.
        var a30Collections = new[] { new[] { 0x000C, 1 }, new[] { 0xFF03, 3 }, new[] { 0xFF03, 2 }, new[] { 0xFF03, 1 }, new[] { 0xFF00, 1 } };
        Check(Array.FindIndex(a30Collections, collection => Devices.IsVendorCollection(0xFF03, collection[0], collection[1])) == 3
            && Devices.IsVendorCollection(0xFF32, 0xFF32, 0x0074), "the A30's collection is its page's usage 1");
        // The A30's frames (docs/research/a30.md): volume 16 set, in the G735's header, and the headset's volume and battery events as captured.
        var volumeFrame = A30Dongle.Frame(0x07, 1, 0x10);
        Check(volumeFrame.Length == 47 && volumeFrame.Take(19).SequenceEqual(Hex("F201051EFA8240 CE00000020000000 00071E10".Replace(" ", "")))
            && volumeFrame.Skip(19).All(value => value == 0), "an A30 volume frame");
        Func<string, byte[]> a30Message = start => A30Dongle.Message(Hex(start.Replace(" ", "")).Concat(new byte[64]).ToArray());
        var a30Heard = new A30Settings();
        Check(A30Protocol.Heard(a30Message("F20000 0C1E82400000F200 05 000000 0007001000"), a30Heard) == A30Protocol.Volume && a30Heard.Volume == 16
            && a30Message("F20000 1E1E82400000F200 03 000000 000201") == null && a30Message("F20000 0C1E82400000F200 05 000000 0107001000") == null,
            "an A30 volume event, and no echo or part of a longer message");
        var a30Battery = A30Protocol.BatteryHeard(a30Message("F20000 0C1E82400000F200 06 000000 000200484602"));
        var a30Off = A30Protocol.BatteryHeard(a30Message("F20000 0C1E82400000F200 05 000000 0007001F01"));
        Check(a30Battery.Battery == 72 && a30Battery.Charging && a30Off.Battery == -1
            && A30Protocol.Heard(a30Message("F20000 0C1E82400000F200 05 000000 0007001F01"), a30Heard) == A30Protocol.Volume && a30Heard.Volume == 16,
            "the A30's battery, and turning off");
        // Events that don't read as the setting of their index are left out: another firmware may have moved it.
        Check(new[] { "070020 00", "080003002801280228", "08000200650128", "0900020004 0100", "0A0015", "0E00047F0000 0000", "0F0001CAC3", "070110 00" }
            .All(text => A30Protocol.Heard(Hex(text.Replace(" ", "")), a30Heard) == 0), "A30 events out of range are left out");
        var a30Preset = new A30Settings { Sidetone = new[] { 10, 40 }, NoiseGate = new[] { 0, 3 }, Mode = 4, Gains = new[] { -12, 0, 1, 2, 12 }, Volume = 5, Mix = 7 };
        Check(A30Settings.FromMemory(a30Preset.ToMemory()).ToMemory() == a30Preset.ToMemory() && A30Settings.FromText(a30Preset.ToText()).Volume == -1
            && A30Settings.FromText("1,2") == null && A30Settings.FromMemory("").Volume == -1, "A30 settings round-trip through text");
        // Nothing is written that no event gave; a preset's part is, even when it seems set already.
        var a30Fake = new FakeA30();
        A30Protocol.Write(a30Fake, a30Preset, new A30Settings(), a30Preset);
        bool a30Silent = a30Fake.LastFrame == null;
        var a30BoomOnly = new A30Settings { Sidetone = new[] { -1, 40 } };
        var a30Written = A30Protocol.Write(a30Fake, a30BoomOnly, a30BoomOnly, null).Count;
        A30Protocol.Write(a30Fake, a30BoomOnly, a30BoomOnly, a30Preset);
        Check(a30Silent && a30Written == 0 && a30Fake.LastFrame[11] == 0x20 && a30Fake.LastFrame[16] == 0x08 && a30Fake.LastFrame[17] >> 4 == 1
            && a30Fake.LastFrame[18] == 1 && a30Fake.LastFrame[19] == 40, "an A30 is only written what it said it holds");
        // The volume can be set once the headset turned off, its level not known (a30-004f-20261229-1731.txt); not knowing it is never sent.
        var a30NoLevel = new A30Settings();
        A30Protocol.Heard(Hex("07001F01"), a30NoLevel);
        A30Protocol.Write(a30Fake, new A30Settings { Volume = 12 }, a30NoLevel, null);
        bool a30VolumeSent = a30Fake.LastFrame[16] == 0x07 && a30Fake.LastFrame[18] == 12;
        Check(a30NoLevel.Volume == A30Settings.LevelNotSaid && a30VolumeSent
            && A30Protocol.Write(a30Fake, a30NoLevel, new A30Settings { Volume = 12 }, null).Count == 0, "an A30's volume whose level isn't known");
        // The equalizer is written unheard once the sidetone, noise gate and mix were heard, not before; not knowing it is never sent.
        var a30Three = new A30Settings();
        A30Protocol.Heard(Hex("0800020064 0164".Replace(" ", "")), a30Three);
        A30Protocol.Heard(Hex("09000200020100"), a30Three);
        var a30Footstep = a30Three.Clone();
        a30Footstep.Mode = 0x81;
        bool a30TooEarly = A30Protocol.Write(a30Fake, a30Footstep, a30Three, null).Count > 0;
        a30Three.Mix = a30Footstep.Mix = 7;
        var a30Equalizer = A30Protocol.Write(a30Fake, a30Footstep, a30Three, null);
        Check(!a30TooEarly && a30Equalizer.Contains(A30Protocol.Equalizer) && a30Fake.LastFrame[16] == 0x0E && a30Fake.LastFrame[17] >> 4 == 1
            && a30Fake.LastFrame[18] == 0x81 && A30Protocol.Write(a30Fake, a30Three, a30Footstep, null).Count == 0, "an A30's equalizer that isn't known");
        // So is the volume, in a headset that never said it (a30-004f-20261229-2024.txt).
        var a30NoVolume = new A30Settings();
        var a30Quiet = new A30Settings { Volume = 9 };
        bool a30VolumeTooEarly = A30Protocol.Write(a30Fake, a30Quiet, a30NoVolume, null).Count > 0;
        A30Protocol.Heard(Hex("08000200640164"), a30NoVolume, a30Quiet);
        A30Protocol.Heard(Hex("09000200020102"), a30NoVolume, a30Quiet);
        A30Protocol.Heard(Hex("0A0000"), a30NoVolume, a30Quiet);
        var a30VolumeWritten = A30Protocol.Write(a30Fake, a30Quiet, a30NoVolume, null);
        Check(!a30VolumeTooEarly && a30NoVolume.Volume == -1 && a30VolumeWritten.SetEquals(new[] { A30Protocol.Volume })
            && a30Fake.LastFrame[16] == 0x07 && a30Fake.LastFrame[17] >> 4 == 1 && a30Fake.LastFrame[18] == 9
            && A30Protocol.Write(a30Fake, a30NoVolume, a30Quiet, null).Count == 0, "an A30's volume that was never heard");
        // The report's questions: only reads, and only two when they aren't answered. Once they are, the settings' too, the battery's at
        // the index answered, past an event that comes in between.
        var a30Unanswering = new FakeA30();
        var a30NoAnswer = A30Protocol.Questions(() => a30Unanswering);
        Check(a30Unanswering.Asked.Count == 2 && a30Unanswering.Asked[0].SequenceEqual(Hex("F201051EFA8240CE0000002000000000" + "000E0104").Concat(new byte[27]))
            && a30Unanswering.Asked[1].SequenceEqual(Hex("F201051EFA8240CE0000002000000000" + "020E").Concat(new byte[29]))
            && a30NoAnswer.Split(new[] { "no answer" }, StringSplitOptions.None).Length == 3, "an A30's questions, unanswered");
        var a30Answering = new FakeA30();
        // The mix is elsewhere, the others where they're known to be; a message of the name's index isn't listed.
        foreach (var text in new[] { "07001000", "000E02", "020E3B3202", "000E07", "070E1000", "000E08", "080E020028", "04006162", "000E09", "090E020001", "000E0B", "000E0E", "0E0E80", "000E0C", "0C0E1E1E" })
            a30Answering.Heard.Enqueue(Hex("F200000C1E82400000F200" + (text.Length / 2 + 1).ToString("X2") + "00000000" + text).Concat(new byte[32]).ToArray());
        var a30Answered = A30Protocol.Questions(() => a30Answering);
        Check(a30Answering.Asked.Select(frame => (int)frame[16]).SequenceEqual(new[] { 0, 2, 0, 7, 0, 8, 0, 9, 0, 0, 14, 0, 12 }) && a30Answering.Asked.All(frame => frame[17] == 0x0E)
            && a30Answering.Heard.Count == 0 && !a30Answered.Contains("no answer") && !a30Answered.Contains("61 62"), "an A30's questions, answered");
        // The answers: to a read as an event is, to a write that it was taken, and an error is neither.
        var a30Told = new A30Settings();
        Check(A30Protocol.Heard(Hex("0A0E07"), a30Told) == A30Protocol.Mix && a30Told.Mix == 7 && A30Protocol.BatteryHeard(Hex("020E3B3202")).Battery == 59
            && A30Protocol.Taken(Hex("071E10")) == A30Protocol.Volume && A30Protocol.Heard(Hex("071E10"), a30Told) == 0 && a30Told.Volume == -1
            && A30Protocol.Taken(Hex("0910020000010000")) == 0 && A30Protocol.Taken(Hex("FF071E05")) == 0 && A30Protocol.Refused(Hex("FF071E05")) == A30Protocol.Volume && A30Protocol.Refused(Hex("FF070E05")) == 0
            && A30Protocol.Refused(Hex("071E10")) == 0 && A30Protocol.Heard(Hex("FF071E05"), a30Told) == 0,
            "an A30's answers");
        Check(A30Protocol.Questions(() => { throw new System.IO.IOException("gone"); }).Contains("failed: gone"), "an A30's questions that can't be asked");
        // Turn off after: asked for with its own software id, forgotten when it's elsewhere or missing, and written with the minutes twice.
        var a30Timer = new FakeA30();
        A30Protocol.AskSleep(a30Timer);
        bool a30TimerAsked = a30Timer.LastFrame.Skip(16).Take(4).SequenceEqual(Hex("000C0108"));
        var a30Timed = new A30Settings();
        var a30Sixty = new A30Settings { Sleep = 60 };
        bool a30TimerTooEarly = A30Protocol.Write(a30Timer, a30Sixty, a30Timed, a30Sixty).Count > 0;
        Check(a30TimerAsked && !a30TimerTooEarly && A30Protocol.Heard(Hex("0C0E1E1E"), a30Timed) == A30Protocol.Sleep && a30Timed.Sleep == 30
            && A30Protocol.Write(a30Timer, a30Sixty, a30Timed, null).SetEquals(new[] { A30Protocol.Sleep })
            && a30Timer.LastFrame.Skip(16).Take(5).SequenceEqual(Hex("0C1E3C3C00")) && A30Protocol.Write(a30Timer, a30Timed, a30Timed, null).Count == 0
            && A30Protocol.SleepFound(Hex("000C0C0000")) && !A30Protocol.SleepFound(Hex("000E0C0000")) && !A30Protocol.SleepFound(Hex("000C0B0000")) && A30Protocol.ListDiffers(Hex("000C0B0000"))
            && A30Protocol.ListDiffers(Hex("FF000C05")) && !A30Protocol.ListDiffers(Hex("FF000C02")) && !A30Protocol.ListDiffers(Hex("000C0C0000")) && !A30Protocol.ListDiffers(Hex("000E0B0000"))
            && A30Settings.FromMemory(a30Sixty.ToMemory()).Sleep == 60 && A30Settings.FromText(new A30Settings().ToText()).Sleep == -1,
            "an A30's Turn off after");
        // Then the rest is read, only read, and the equalizer looked up with an id of its own.
        a30Timer.Asked.Clear();
        A30Protocol.ReadKnown(a30Timer);
        Check(string.Join(" ", a30Timer.Asked.Select(frame => frame[16].ToString("X2") + frame[17].ToString("X2"))) == "020E 070E 080E 090E 0A0E 0C0E 000A"
            && a30Timer.LastFrame[18] == 0x02 && a30Timer.LastFrame[19] == 0x01
            && A30Protocol.EqualizerFound(Hex("000A0E")) && !A30Protocol.EqualizerFound(Hex("000C0E")) && A30Protocol.ListDiffers(Hex("000A0F"))
            && A30Protocol.ListDiffers(Hex("FF000A05")) && !A30Protocol.ListDiffers(Hex("000A0E")), "an A30's settings read");
        // With another feature list, the volume and the equalizer wait for their own events, also after a restart.
        var a30Other = new A30Settings { Sidetone = new[] { 1, 1 }, NoiseGate = new[] { 1, 1 }, Mix = 1 };
        bool a30KnownList = a30Other.TakesVolume && a30Other.TakesEqualizer;
        a30Other.OtherFeatureList = true;
        a30Other = A30Settings.FromMemory(a30Other.ToMemory());
        Check(a30KnownList && a30Other.Mix == 1 && !a30Other.TakesVolume && !a30Other.TakesEqualizer, "an A30 with another feature list");
        // The PRO X 2 LIGHTSPEED's frames (docs/research/prox2.md): HeadsetControl's `51 04 00 02 11 99`, and a call through the bridge,
        // `<bridge> <1 << 4 | swid> <length BE16> 00 <feature index> <fn/swid> <parameters>`.
        var direct = ProX2Dongle.Frame(ProX2Dongle.Unaddressed, 0, new byte[] { 0x02, 0x11, 0x99 });
        var sidetoneCall = ProX2Dongle.BridgeFrames(ProX2Dongle.Unaddressed, 3, 1, 7, 1, new byte[] { 0x01, 0x1E });
        Check(direct.Length == 64 && direct.Take(6).SequenceEqual(new byte[] { 0x51, 0x04, 0x00, 0x02, 0x11, 0x99 }) && direct.Skip(6).All(value => value == 0)
            && sidetoneCall.Count == 1 && sidetoneCall[0].Take(12).SequenceEqual(new byte[] { 0x51, 0x0A, 0x00, 0x03, 0x11, 0x00, 0x05, 0x00, 0x07, 0x11, 0x01, 0x1E }),
            "PRO X 2 frames, direct and through the bridge");
        // An equalizer write: 3 + 253 bytes, in five frames flagged 01 03 05 07 08, 56 bytes then 60 a frame.
        var bassBoost = ProX2Protocol.EqualizerPayload(0x00, FakeProX2.Frequencies, ProX2Protocol.Presets[1], new byte[] { 2, 2, 2, 2, 2 });
        var equalizerFrames = ProX2Dongle.BridgeFrames(ProX2Dongle.Unaddressed, 3, 2, 9, 2, bassBoost);
        Check(equalizerFrames.Count == 5 && equalizerFrames.Select(frame => frame[2]).SequenceEqual(new byte[] { 0x01, 0x03, 0x05, 0x07, 0x08 })
            && equalizerFrames[0].Take(10).SequenceEqual(new byte[] { 0x51, 0x3D, 0x01, 0x03, 0x12, 0x01, 0x00, 0x00, 0x09, 0x22 })
            && equalizerFrames[1][1] == 0x3D && equalizerFrames[4][1] == 0x15
            && equalizerFrames.SelectMany((frame, i) => frame.Skip(i == 0 ? 10 : 3).Take(frame[1] - (i == 0 ? 8 : 1))).SequenceEqual(bassBoost),
            "a PRO X 2 equalizer write in parts");
        // HeadsetControl's test (-100 / 2^30 as b1 gives FFFF FF00), and its bands at Q 2, as a real one reads; the coefficients as
        // docs/research/prox2.md computes them (worked out apart from this code): the first band and the rescale of each section.
        var negative = ProX2Protocol.Quantized(new[] { 0, -100.0 / (1L << 30), 0, 0, 0 });
        Func<string, byte[]> fromHex = text => text.Split(' ').Select(part => Convert.ToByte(part, 16)).ToArray();
        Check(negative.Length == 10 && negative[2] == 0xFFFF && negative[3] == 0xFF00 && bassBoost.Length == 253
            && bassBoost.Take(6).SequenceEqual(new byte[] { 0x00, 0x05, 0x00, 0x50, 0x04, 0x02 })
            && bassBoost.Skip(22).Take(11).SequenceEqual(fromHex("05 5A E3 00 03 0E 00 02 00 00 00"))
            && bassBoost.Skip(33).Take(26).SequenceEqual(fromHex("01 00 35 00 05 00 80 6B 00 08 DB 94 00 DF CB 6A 00 3A 45 80 00 CA 78 7F 00 00"))
            && bassBoost.Skip(139).Take(4).SequenceEqual(fromHex("C4 04 00 C0"))
            && bassBoost.Skip(143).Take(26).SequenceEqual(fromHex("02 00 35 00 05 00 61 6B 00 C9 B8 95 00 BE 47 69 00 95 DB 80 00 32 69 7E 00 BE"))
            && bassBoost.Skip(249).Take(4).SequenceEqual(fromHex("C9 04 00 0A")), "PRO X 2 equalizer coefficients");
        var flat = ProX2Protocol.EqualizerPayload(0x80, FakeProX2.Frequencies, new int[5], new byte[] { 2, 2, 2, 2, 2 });
        Check(flat[0] == 0x80 && flat.Skip(39).Take(4).SequenceEqual(fromHex("90 6B 00 22")) && flat.Skip(139).Take(4).SequenceEqual(fromHex("C2 04 00 8F")),
            "a flat PRO X 2 equalizer: b0 over 1.19, and 1.19 itself");
        // Read through the fake (Solaar's dump: sidetone 55, sleep 10, five flat bands), an equalizer written to slots 0 and 80.
        var proX2Headset = new FakeProX2();
        var proX2State = ProX2Protocol.Read(proX2Headset);
        ProX2Protocol.SetEqualizer(proX2Headset, proX2State, ProX2Protocol.Presets[2]);
        Check(proX2State.Set.Sidetone == 55 && proX2State.Set.SleepMinutes == 10 && proX2State.SidetoneVersion == 0
            && proX2State.Sleep.Length == 1 && proX2State.Frequencies.SequenceEqual(FakeProX2.Frequencies) && proX2State.Set.Gains.All(gain => gain == 0)
            && proX2Headset.Gains.SequenceEqual(ProX2Protocol.Presets[2]) && proX2Headset.SavedGains.SequenceEqual(ProX2Protocol.Presets[2])
            && proX2Headset.LastEqualizer.Length == 253 && proX2Headset.HeadsetConnected(), "a PRO X 2 read and its equalizer written");
        var proX2Preset = ProX2Settings.FromText(new ProX2Settings { Sidetone = 30, SleepMinutes = 0, Gains = new[] { -1, -1, 4, 3, 2 } }.ToText());
        Check(proX2Preset.Sidetone == 30 && proX2Preset.SleepMinutes == 0 && proX2Preset.Gains.SequenceEqual(new[] { -1, -1, 4, 3, 2 })
            && ProX2Settings.FromText("30,0|1 2 3 4 13").Gains == null && ProX2Settings.FromText("20,15").Gains == null
            && ProX2Settings.FromText("3,4,0,0,2") == null, "PRO X 2 presets");
        var offHeadset = new FakeProX2 { Off = true };
        bool timedOut = false;
        try { ProX2Protocol.Read(offHeadset); }
        catch (TimeoutException) { timedOut = true; }
        Check(!offHeadset.HeadsetConnected() && timedOut, "a PRO X 2 that's off says so");
        // The G522's frames (docs/research/g522.md): HeadsetLink's call to FeatureSet, HeadsetControl's sidetone and sleep writes, and the
        // longest call one frame takes.
        Func<int, byte, int, string, byte[]> g522Call = (softwareId, featureIndex, fn, parameters) => ProX2Dongle.BridgeFrames(
            ProX2Dongle.Addressed, 3, (byte)softwareId, featureIndex, fn, parameters == "" ? new byte[0] : fromHex(parameters)).Single();
        Func<byte[], string, bool> startsAs = (frame, text) => frame.Length == 64 && frame.Take(fromHex(text).Length).SequenceEqual(fromHex(text))
            && frame.Skip(fromHex(text).Length).All(value => value == 0);
        Check(startsAs(g522Call(0x0A, 1, 0, ""), "50 23 08 00 03 1A 00 03 00 01 0A")
            && startsAs(g522Call(1, 0x0D, 1, "01 FF 04"), "50 23 0B 00 03 11 00 06 00 0D 11 01 FF 04")
            && startsAs(g522Call(1, 0x14, 1, "0F 01 10"), "50 23 0B 00 03 11 00 06 00 14 11 0F 01 10")
            && ProX2Dongle.BridgeFrames(ProX2Dongle.Addressed, 3, 1, 0x0F, 2, new byte[53]).Single()[2] == 0x3D, "G522 frames");
        // Its feature list comes in three frames, its equalizer's bands in two, and the calls after them are still answered.
        var g522 = new FakeG522();
        var g522List = g522.CallUnlogged(1, 1, 0x00);
        var g522Bands = g522.CallUnlogged(0x0F, 1, 0x00, 0x00);
        Check(g522List.Length == 121 && g522List[0] == 30 && g522List.Skip(117).SequenceEqual(new byte[] { 0x03, 0x05, 0x00, 0x01 })
            && g522Bands.Length == 54 && g522Bands.Skip(46).Take(5).SequenceEqual(new byte[] { 0x4E, 0x20, 0x16, 0x00, 0x78 })
            && g522.HeadsetConnected(), "a G522 answer in several frames");
        var g522State = ProX2Protocol.Read(g522);
        // Another app sets the light timers after the screen was read.
        g522.SleepTimers = new byte[] { 30, 5, 20 };
        ProX2Protocol.SetSleep(g522, g522State, 15);
        Check(g522State.Set.Sidetone == 4 && g522State.SidetoneLevels == 10 && g522State.Set.SleepMinutes == 30 && g522State.Set.Gains == null
            && g522.SleepTimers.SequenceEqual(new byte[] { 15, 5, 20 }), "a G522 read, and its light timers kept");
        // Its equalizer's bands and light: G HUB's captured light, each effect's bytes, and a preset's text back to the same.
        var g522Set = g522State.Set;
        Check(g522Set.Bands.SequenceEqual(G522Protocol.Presets[0]) && g522Set.Light.Effect == G522Light.TwoColors
            && g522Set.Light.Color == 0x00B8FC && g522Set.Light.SecondColor == 0xFF00AB && g522Set.Light.Encode().SequenceEqual(g522.Light)
            && ProX2Settings.FromText(g522Set.ToText()).ToText() == g522Set.ToText(), "a G522's equalizer and light read");
        Func<int, string> g522Encoded = effect => BitConverter.ToString(new G522Light
        {
            Effect = effect, Color = 0x102030, SecondColor = 0x405060, Period = 0x1388, Bright = 50, Saturation = 0xFE, Direction = 2
        }.Encode()).Replace("-", " ");
        Check(g522Encoded(G522Light.Off) == "00 00 00 00 00 00 00 00 00 00" && g522Encoded(G522Light.Static) == "00 00 00 10 20 30 00 00 00 00"
            && g522Encoded(G522Light.Cycle) == "00 00 01 32 13 88 FE 00 00 00" && g522Encoded(G522Light.Wave) == "00 00 02 32 13 88 FE 02 00 00"
            && g522Encoded(G522Light.Breathe) == "00 00 03 10 20 30 32 13 88 00"
            && g522Encoded(G522Light.TwoColors) == "00 00 04 10 20 30 40 50 60 32", "a G522's light effects");
        Check(G522Light.Effects.All(effect => new G522Light { Effect = effect, Direction = 1 }.Same(
                G522Light.Decode(new G522Light { Effect = effect, Direction = 1 }.Encode())))
            && G522Light.Decode(fromHex("00 00 05 00 00 00 00 00 00 00")) == null && G522Light.FromText("0000") == null
            && G522Protocol.BandsFrom("20 22 120") == null, "a G522 light read back, and odd ones refused");
        G522Protocol.SetEqualizer(g522, G522Protocol.Presets[3]);
        Check(BitConverter.ToString(g522.BandBytes).Replace("-", " ") == "00 14 16 00 78 00 32 16 00 78 00 7D 16 00 78 01 90 16 00 64 "
            + "03 20 16 00 64 04 E2 40 00 C3 09 C4 20 00 D2 13 88 16 00 9B 27 10 16 00 96 4A 38 16 00 96", "a G522's Gaming FPS bands");
        var g522Report = ProX2Protocol.Report(g522);
        Check(!g522Report.Contains("stopped") && g522Report.Contains("1D 0305  01 03 05 00 01") && g522Report.Contains("0601 fn0=00")
            && g522Report.Contains("020D fn1 00 00=00 00 14 16 00 78 00 32"), "a G522 report");
        g522.Silent = 0x0601;
        g522Report = ProX2Protocol.Report(g522);
        g522.Silent = -1;
        Check(!g522Report.Contains("stopped") && g522Report.Contains("0601 fn0=no answer") && g522Report.Contains("060B fn0=error 02")
            && g522Report.Contains("0636 fn1 00=none"), "a read that fails costs a G522 report only its line");
        // Turn off after refused, between two settings: the others are taken, and noted as such.
        g522.SleepTimers = new byte[] { 30, 0, 0 };
        var g522Sent = g522State.Set.Clone();
        var g522Want = g522Sent.Clone();
        g522Want.Sidetone = 7; g522Want.SleepMinutes = 45; g522Want.Light = new G522Light { Effect = G522Light.Off };
        bool sleepRefused = false;
        try { ProX2Protocol.Write(g522, g522State, g522Want, g522Sent); }
        catch (HidppError) { sleepRefused = true; }
        Check(sleepRefused && g522.Sidetone == 7 && g522Sent.Sidetone == 7 && g522Sent.SleepMinutes == 30
            && g522.Light.All(value => value == 0) && g522Sent.Light.Effect == G522Light.Off, "a refused setting stops none of the others");
        var g522Found = new FoundDevice { Name = "G522 LIGHTSPEED", PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b18&mi_03&col03" };
        var g522Cable = new FoundDevice { Name = "G522 LIGHTSPEED", PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b19&mi_03&col03" };
        Check(g522Found.IsG522 && !g522Found.IsProX2 && g522Found.ShortName == "G522" && !g522Cable.IsBridgedHeadset, "a G522 by its dongle's id");
        // The G735's frame, as TaskbarVitals sends G HUB's battery lookup, and what it answers (docs/research/g735.md).
        Check(BitConverter.ToString(G735Dongle.Frame(0, 0x0B, new byte[] { 0x01, 0x04 }), 0, 21).Replace("-", " ")
            == "F2 01 05 1E FA 82 40 CE 00 00 00 20 00 00 00 00 00 0B 01 04 00" && G735Dongle.Frame(0, 0, new byte[29]).Length == 271, "a G735 frame");
        var g735 = new FakeG735 { Charging = true };
        var g735Battery = new FoundDevice();
        var g735State = G735Protocol.Read(g735);
        Check(G735Protocol.ReadBattery(g735, g735Battery) && g735Battery.Battery == 41 && g735Battery.Charging && g735State.HasLight
            && g735State.Set.ToText() == "4,30|" && g735State.Layout.SidetoneLevels == 10, "a G735 read");
        var g735Want = new G735Settings { Sidetone = 7, SleepMinutes = 45, Light = new G735Light { Colors = new[] { 0x102030, 0x405060 } } };
        var g735Sent = g735State.Set.Clone();
        G735Protocol.Write(g735, g735State, g735Want, g735Sent);
        Check(g735.Sidetone == 7 && g735.SleepTimers.SequenceEqual(new byte[] { 45, 0x01, 0x10 }) && g735.Shown.SequenceEqual(new[] { 0x102030, 0x405060 })
            && g735Sent.ToText() == g735Want.ToText(), "a G735's settings and light written");
        Check(G735Settings.FromText(g735Want.ToText()).ToText() == g735Want.ToText() && G735Settings.FromText("7,45|").Light == null
            && G735Settings.FromText("7,45") == null && G735Settings.FromText("7,45|static 102030") == null
            && G735Settings.FromText("7,45|blink 102030 405060") == null, "G735 presets");
        // Refused at the colours: handed back, and neither the new light nor the one before is noted as shown.
        g735.Refusing = 0x0635;
        g735Want.Light.Off = true;
        bool lightRefused = false;
        try { G735Protocol.Write(g735, g735State, g735Want, g735Sent); }
        catch (HidppError) { lightRefused = true; }
        Check(lightRefused && g735Sent.Light == null && !g735.HostMode && !g735.Controlled, "a G735 light refused is handed back");
        var oddState = G735Protocol.Read(new FakeG735 { TwoMicrophones = true, SleepTimers = new byte[] { 30, 1, 16, 9 } });
        Check(oddState.Set.Sidetone == -1 && oddState.Set.SleepMinutes == -1 && oddState.HasLight, "a G735's settings in another layout are left alone");
        bool g735Off = false;
        try { G735Protocol.Read(new FakeG735 { Off = true }); }
        catch (TimeoutException) { g735Off = true; }
        Check(g735Off, "a G735 that's off");
        var g735Report = G735Protocol.Report(new FakeG735());
        Check(g735Report.Contains("02 0104  01 01 04 00 02") && g735Report.Contains("0104 fn0=29 1E 00") && g735Report.Contains("0636 fn0=none")
            && g735Report.Contains("0634 fn2=01") && !g735Report.Contains("stopped"), "a G735 report");
        var g735Found = new FoundDevice { Name = "G735 Gaming Headset", PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0ad8&mi_00&col04" };
        Check(g735Found.IsG735 && !g735Found.IsBridgedHeadset && !g735Found.IsA30 && g735Found.SettingsKey == "g735", "a G735 by its dongle's id");
        var g321Found = new FoundDevice { Name = "G321 LIGHTSPEED Gaming Headset", PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_0b39&mi_03&col02" };
        Check(g321Found.IsG321 && g321Found.IsBehindDongle && g321Found.ShortName == "G321" && !g735Found.IsG321, "a G321 by its dongle's id");
        // A real one's at 77%, its address zeroed (Wireless-Device-Battery-Monitor's tests).
        var g321Reply = Hex("272B000B000000000000010101004D").Concat(new byte[G321.ReplyLength - 15]).ToArray();
        int g321Percent = G321.Percent(g321Reply, g321Reply.Length), g321Short = G321.Percent(g321Reply, 20);
        g321Reply[14] = 101;
        int g321Over = G321.Percent(g321Reply, g321Reply.Length);
        g321Reply[14] = 77;
        g321Reply[1] = 0x2C;
        Check(g321Percent == 77 && g321Short == -1 && g321Over == -1 && G321.Percent(g321Reply, g321Reply.Length) == -1, "a G321's battery, and no other report taken for it");
        Check(new FoundDevice { Name = "G Pro Wireless Gaming Mouse" }.SettingsKey == "gprowireless", "profile names for a device");
        // A battery icon takes the lowest threshold its level is at or below, the charging colour while charging, else none (the taskbar's ink).
        var batteryIcon = BatteryIcon.FromText("G915|30D050|40:FF8000,20:FF2020");
        Check(batteryIcon.ColorFor(15, false) == 0xFF2020 && batteryIcon.ColorFor(20, false) == 0xFF2020 && batteryIcon.ColorFor(21, false) == 0xFF8000
            && batteryIcon.ColorFor(41, false) == null && batteryIcon.ColorFor(15, true) == 0x30D050
            && BatteryIcon.FromText(batteryIcon.ToText()).ToText() == batteryIcon.ToText() && BatteryIcon.FromText("G915|30D050|").ColorFor(5, false) == null
            && BatteryIcon.FromText("G915|off|20:off,40:FF8000").ColorFor(15, true) == 0xFF8000
            && BatteryIcon.FromText("G915|off|20:off,40:FF8000").ToText() == "G915|off|20:off,40:FF8000,60:off"
            && BatteryIcon.FromText("G915|off|0:FF2020,100:30D050").ColorFor(0, false) == 0xFF2020
            && BatteryIcon.FromText("G915|off|0:FF2020,100:30D050").ColorFor(100, false) == 0x30D050
            && BatteryIcon.FromText("G915|30D050|33:FF2020") == null && BatteryIcon.FromText("G915") == null, "battery icon thresholds and text");
        var layout = KeyLayout.Load("g515-tkl.json");
        Check(layout.Name == "G515 LIGHTSPEED TKL" && layout.Rows.Length == 9 && layout.Rows[8].EndsWith("→"), "keyboard model loads");
        var game = new Blocks();
        for (int y = 0; y < Game.Rows; y++) game.Cells[y, Game.Columns - 1] = 1;
        game.Cells[0, Game.Columns - 2] = 2;
        game.ClearFull();
        Check(game.Score == 1 && game.Cells[0, Game.Columns - 1] == 2 && game.Cells[0, Game.Columns - 2] == 0,
            "full column clears and shifts");
        game.Key(System.Windows.Forms.Keys.Space);
        Check(!game.Over, "piece locks after drop");
        var rects = new System.Drawing.RectangleF[Game.Columns * Game.Rows];
        var cells = new List<System.Drawing.Point>[rects.Length];
        for (int i = 0; i < rects.Length; i++)
        {
            rects[i] = new System.Drawing.RectangleF(i % Game.Columns * 40, i / Game.Columns * 40, 36, 36);
            cells[i] = new List<System.Drawing.Point> { new System.Drawing.Point(i % Game.Columns, i / Game.Columns) };
        }
        var snake = new Snake(cells);
        snake.Key(System.Windows.Forms.Keys.Left);
        snake.Step();
        Check(!snake.Over && snake.At(2, 5) != 0, "snake ignores reversing into itself");
        for (int i = 0; i < Game.Columns - 5; i++) snake.Step();
        Check(!snake.Over && snake.At(2, 0) != 0, "snake wraps through the wall");
        var mines = new Mines(rects, cells);
        mines.Open(2 * Game.Columns + 7);
        Check(!mines.Over && mines.Opened(2 * Game.Columns + 7) && mines.MinesAround(2 * Game.Columns + 7) == 0,
            "first open is never a mine");
        mines = new Mines(rects, cells) { Placed = true };
        mines.Mine[0] = true;
        mines.Open(rects.Length - 1);
        Check(mines.Over && mines.Score == rects.Length - 1, "opening an empty key floods the board and wins");
        mines = new Mines(rects, cells) { Placed = true };
        mines.Mine[0] = true;
        mines.Open(0);
        Check(mines.Over && mines.Score == 0 && mines.At(0, 0) == 0xFF3030, "opening a mine ends the game and shows it");
        var wide = new[]
        {
            new System.Drawing.RectangleF(0, 0, 76, 36), new System.Drawing.RectangleF(80, 0, 36, 36),
            new System.Drawing.RectangleF(20, 40, 36, 36)
        };
        var wideCells = new[]
        {
            new List<System.Drawing.Point> { new System.Drawing.Point(0, 0), new System.Drawing.Point(1, 0) },
            new List<System.Drawing.Point> { new System.Drawing.Point(2, 0) },
            new List<System.Drawing.Point> { new System.Drawing.Point(0, 1) }
        };
        mines = new Mines(wide, wideCells) { Placed = true };
        mines.Mine[1] = true;
        Check(mines.MinesAround(0) == 1 && mines.MinesAround(2) == 0, "neighbours follow the keys, not the grid");
        Check(Updater.IsNewerVersion("0.0.2-alpha", "0.0.1-alpha") && Updater.IsNewerVersion("0.0.1", "0.0.1-alpha")
            && Updater.IsNewerVersion("0.0.1-beta", "0.0.1-alpha")
            && Updater.IsNewerVersion("v0.1.0", "0.0.9")
            && !Updater.IsNewerVersion("0.0.1-alpha", "0.0.1-alpha") && !Updater.IsNewerVersion("0.0.1-alpha", "0.0.1")
            && !Updater.IsNewerVersion("0.0.9", "0.0.10"), "versions compare");
        var releases = Updater.Releases(
            "# Changelog\r\n\r\n## [Unreleased]\r\n\r\n## [0.0.3-alpha] - 2026-11-12\r\n\r\n### Added\r\n\r\n- One\r\n- Two\r\n\r\n## [0.0.2-alpha] - 2026-11-01\r\n\r\n### Fixed\r\n\r\n- Three\r\n\r\n## [0.0.1-alpha] - 2026-10-20\r\n\r\n- Four\r\n");
        var newer = Updater.Between(releases, "0.0.1-alpha", "0.0.3-alpha");
        Check(releases.Count == 4 && newer.Count == 2 && newer[0].Version == "0.0.3-alpha" && newer[0].Date == "12 November 2026"
            && string.Join("|", newer[0].Lines) == "### Added|- One|- Two" && newer[1].Version == "0.0.2-alpha",
            "changelog sections between two versions");
        Check(Updater.TagFrom("https://github.com/csmarvz/g-lite/releases/tag/v0.0.2-alpha") == "v0.0.2-alpha"
            && Updater.TagFrom("https://github.com/csmarvz/g-lite/releases") == null, "latest tag read from the redirect");
        Settings.Location = System.IO.Path.GetTempFileName();
        Settings.Init();
        MacroList.Location = System.IO.Path.GetTempFileName();
        Check(Settings.Get("check-updates") == "1" && Settings.Get("skip-version") == "", "settings file starts with the defaults");
        Settings.Set("skip-version", "0.0.3-alpha");
        Check(Settings.Get("skip-version") == "0.0.3-alpha"
            && System.IO.File.ReadAllText(Settings.Location).Contains("skip-version=0.0.3-alpha"),
            "settings are written to the file");
        using (System.IO.File.Create(Settings.Location + ".new"))
            Settings.Set("skip-version", "0.0.4-alpha");
        Check(Settings.Get("skip-version") == "0.0.3-alpha", "settings go to a new file first: a write that fails leaves the old one whole");
        // A folder by that name refuses the new file as one that takes no new files does.
        System.IO.File.Delete(Settings.Location + ".new");
        System.IO.Directory.CreateDirectory(Settings.Location + ".new");
        Settings.Set("skip-version", "0.0.5-alpha");
        System.IO.Directory.Delete(Settings.Location + ".new");
        Check(Settings.Get("skip-version") == "0.0.5-alpha", "settings are written to the file itself where a new one can't be made");
        Settings.Set("skip-version", "0.0.3-alpha");
        System.IO.File.Move(Settings.Location, Settings.Location + ".new");
        System.IO.File.Create(Settings.Location).Dispose();
        Settings.Init();
        Check(Settings.Get("skip-version") == "0.0.3-alpha" && !System.IO.File.Exists(Settings.Location + ".new"),
            "settings left in the new file by a stop halfway through the swap come back");
        System.IO.File.Move(Settings.Location, Settings.Location + ".new");
        using (System.IO.File.Open(Settings.Location + ".new", System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read))
        {
            Settings.Init();
            Settings.Set("check-updates", "0");
        }
        Check(Settings.Get("skip-version") == "0.0.3-alpha" && Settings.Get("check-updates") == "1",
            "a new file another program holds isn't written over, and comes back once it's let go");
        var macrosAt = MacroList.Location;
        MacroList.Location = macrosAt + ".recovered";
        System.IO.File.WriteAllText(MacroList.Location + ".new", "Test.1=FF,Left");
        Check(new MacroList("Test", "").Entries().Count == 1 && System.IO.File.Exists(MacroList.Location),
            "macros left in the new file come back too");
        System.IO.File.Delete(MacroList.Location);
        MacroList.Location = macrosAt;
        System.IO.File.WriteAllText(Settings.Location + ".new", "skip-version=0.0.1-alpha");
        Settings.Init();
        Check(Settings.Get("skip-version") == "0.0.3-alpha", "a new file left beside a whole settings.txt isn't used");
        System.IO.File.Delete(Settings.Location + ".new");
        var writers = new[] { "one.", "two." }.Select(prefix => System.Threading.Tasks.Task.Run(() =>
        {
            for (int i = 0; i < 20; i++) Settings.Set(prefix + i, "1");
        })).ToArray();
        System.Threading.Tasks.Task.WaitAll(writers);
        Check(Settings.Keys().Count(key => key.StartsWith("one.") || key.StartsWith("two.")) == 40,
            "two threads changing settings at once keep each other's");
        System.IO.File.AppendAllText(Settings.Location, "one.20=by hand" + Environment.NewLine);
        bool readAgain = Settings.Get("one.20") == "by hand";
        Settings.Set("two.20", "1");
        Check(readAgain && Settings.Get("one.20") == "by hand" && Settings.Get("two.20") == "1" && Settings.Get("one.0") == "1",
            "settings.txt changed by another program is read again, and the next change keeps it");
        using (System.IO.File.Open(Settings.Location, System.IO.FileMode.Open))
            Check(Settings.Writable(Settings.Location) && !Settings.Writable(System.IO.Path.Combine(Settings.Location, "settings.txt")),
                "a settings.txt another program holds is still the one used; one that can't be made isn't");
        int setBright;
        var set = Lighting.FromText(new Lighting { Effect = 0x16, Color = 0x3080FF, Period = 2500, Direction = 6 }.ToText(40),
            out setBright);
        Check(set.Same(new Lighting { Effect = 0x16, Color = 0x3080FF, Period = 2500, Direction = 6 }) && setBright == 40,
            "a set round-trips through text");
        var audio = new Lighting { Effect = 0xE2, Color = 0x3080FF, Intensity = 100, Solid = true };
        int audioBright;
        Check(audio.ToText(40) == "226,3080FF,5000,1,50,60,300,40,100,1" && Lighting.FromText(audio.ToText(40), out audioBright).Same(audio)
            && new Lighting { Intensity = 30 }.ToText(40).EndsWith(",40,30") && new Lighting().ToText(40).EndsWith(",300,40"),
            "the intensity and Solid are written only when set, and read back");
        var full = new FoundDevice { BatteryId = 0x1001 };
        Devices.Decode(full, new byte[] { 0x10, 0x72, 0x81 });
        var charging = new FoundDevice { BatteryId = 0x1001 };
        Devices.Decode(charging, new byte[] { 0x10, 0x72, 0x80 });
        var notCharging = new FoundDevice { BatteryId = 0x1001 };
        Devices.Decode(notCharging, new byte[] { 0x10, 0x72, 0x82 });
        var unplugged = new FoundDevice { BatteryId = 0x1001 };
        Devices.Decode(unplugged, new byte[] { 0x0F, 0x3C, 0x00 });
        Check(!full.Charging && full.Battery == 100 && charging.Charging && charging.Battery == 68
            && !notCharging.Charging && notCharging.ExternalPower && notCharging.Battery == 68
            && !unplugged.Charging && !unplugged.ExternalPower && unplugged.Battery == 66 && unplugged.Millivolts == 3900,
            "battery voltage flags: charging, full, not charging, unplugged");
        // 0FF401 and 10CF03 from a G733's and a PRO X Wireless's reports.
        Func<int, string, string> decoded = (id, reply) =>
        {
            var device = new FoundDevice { BatteryId = id };
            Devices.Decode(device, Hex(reply));
            return device.Battery + (device.Charging ? " charging" : "");
        };
        Check(decoded(0x1F20, "0FF401") == "97" && decoded(0x1F20, "10CF03") == "68 charging" && decoded(0x1F20, "0FA707") == "100"
            && decoded(0x1F20, "000000") == "-1", "0x1F20: on the battery, charging, full, and off without a level");
        Check(decoded(0x1000, "321400") == "50" && decoded(0x1000, "000000") == "0" && decoded(0x1000, "000001") == "-1 charging"
            && decoded(0x1000, "000003") == "100" && decoded(0x1000, "500001") == "80 charging", "0x1000: a level of 0 while it charges isn't known, and charged is 100");
        Func<string, FoundDevice> unified = reply =>
        {
            var device = new FoundDevice { BatteryId = 0x1004 };
            Devices.Decode(device, Hex(reply));
            return device;
        };
        Check(new[] { "000100", "000200", "000400", "000800" }.Select(reply => unified(reply).Battery).SequenceEqual(new[] { 5, 20, 50, 90 })
            && unified("000100").BatteryText == "" && unified("000100").Level == 5 && unified("000100").BatterySpoken == "battery about 5%" && !unified("370400").BatteryIsRough
            && unified("000101").Battery == 0 && unified("000101").Charging && unified("000000").Battery == 0
            && unified("370400").Battery == 55 && unified("370400").BatteryText == "55%",
            "0x1004 with 0 percent and a level, off the charger, shows the level's icon without a percentage");
        var good = new FoundDevice { Battery = 30, BatteryGoodOrLowOnly = true };
        var low = new FoundDevice { Battery = 5, BatteryGoodOrLowOnly = true };
        Check(good.Level == 100 && good.BatteryText == "" && low.Level == 5 && low.BatteryText == "",
            "a battery that only reports good or low shows a full or low icon, without a percentage");
        var fourLevels = new FoundDevice { Battery = 50, BatteryLevels = 4 };
        Check(fourLevels.Level == 50 && fourLevels.BatteryText == "" && BatteryIcons.Fits(fourLevels)
            && fourLevels.BatterySpoken == "battery 50%" && good.BatterySpoken == "battery good" && low.BatterySpoken == "battery low"
            && new FoundDevice { Battery = 50, BatteryLevels = 100 }.BatteryText == "50%" && new FoundDevice { Battery = 50 }.BatteryText == "50%",
            "a battery with a few levels shows its icon without a percentage, and can still have a tray icon");
        var pro = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 95 };
        Devices.Remember(pro, 1000);
        pro = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 68, ExternalPower = true, Charging = true };
        Devices.Remember(pro, 1010);
        var later = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 68, ExternalPower = true, Charging = true };
        Devices.Remember(later, 1013);
        var chargeStopped = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 68, ExternalPower = true };
        Devices.Remember(chargeStopped, 1014);
        var stillStopped = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 68, ExternalPower = true };
        Devices.Remember(stillStopped, 1020);
        var stale = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 30 };
        Devices.Remember(stale, 2000);
        stale = new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Battery = 68, ExternalPower = true, Charging = true };
        Devices.Remember(stale, 2100);
        Check(pro.Battery == 95 && later.Battery == 98 && chargeStopped.Battery == 99 && stillStopped.Battery == 99 && stale.Battery == 68,
            "a charging battery keeps the level it had before and counts up, and stays there when it stops charging");
        Settings.Set("set.Night", "1,FFFFFF,5000,1,50,60,300,20");
        Settings.Remove("set.Night");
        Check(!Settings.Keys().Contains("set.Night"), "a removed set is gone from the file");
        Settings.Set("set.Evening", "1,FF8000,5000,1,50,60,300,40");
        Settings.Set("profile.g515.Day", "1,FFFFFF,5000,1,50,60,300,100");
        Settings.Set("set.Day", "1,000000,5000,1,50,60,300,0");
        Settings.Init();
        Check(Settings.Get("profile.g515.Evening").StartsWith("1,FF8000") && Settings.Get("profile.g515.Day").StartsWith("1,FFFFFF")
            && !Settings.Keys().Any(key => key.StartsWith("set.")),
            "old sets move to G515 profiles without overwriting");
        Check(FoundDevice.LooksG("G515 LIGHTSPEED TKL") && FoundDevice.LooksG("G Pro Wireless Gaming Mouse")
            && FoundDevice.LooksG("PRO X Wireless Gaming Headset")
            && FoundDevice.LooksG("G502 X PLUS")
            && FoundDevice.LooksG("MX518 Gaming Mouse") && FoundDevice.LooksG("G MX518 Gaming Mouse") && !FoundDevice.LooksG("MX5000")
            && !FoundDevice.LooksG("MX KEYS S") && !FoundDevice.LooksG("Logitech USB Receiver") && !FoundDevice.LooksG(""),
            "G devices are told from other Logitech devices");
        Check(new FoundDevice { Name = "G Pro Wireless Gaming Mouse" }.ShortName == "G Pro Wireless"
            && new FoundDevice { Name = "G515 LIGHTSPEED TKL" }.ShortName == "G515 TKL", "short device names");
        Check(FoundDevice.FromVolts(4200) == 100 && FoundDevice.FromVolts(3300) == 0 && FoundDevice.FromVolts(3800) == 46
            && FoundDevice.FromVolts(3717) == 20 && FoundDevice.FromHeadsetVolts(3800, null) == 50, "battery estimate from the voltage");
        const string g733Path = @"\\?\hid#vid_046d&pid_0ab5&mi_03&col01";
        Check(FoundDevice.FromHeadsetVolts(3667, g733Path) == 7 && FoundDevice.FromHeadsetVolts(4089, g733Path) == 90
            && FoundDevice.FromHeadsetVolts(3300, g733Path) == 0 && FoundDevice.FromHeadsetVolts(4200, g733Path) == 100
            && FoundDevice.FromHeadsetVolts(3667, g733Path.Replace("0ab5", "0afe")) == 27, "the G733 0AB5 has G HUB's curve, the other headsets the line");
        var lowG733 = new FoundDevice { BatteryId = 0x1F20, Path = g733Path };
        Devices.Decode(lowG733, Hex("0E5301"));
        Check(lowG733.Battery == 7, "a G733's battery reading uses its curve");
        Check(FoundDevice.FromChargingVolts(4096) == 44 && FoundDevice.FromChargingVolts(4200) == 68
            && FoundDevice.FromChargingVolts(4300) == 68 && FoundDevice.FromChargingVolts(3000) == 2,
            "battery estimate from the charging voltage");
        Check(new FoundDevice { Name = "G515 LIGHTSPEED TKL", Features = new[] { 0x8071, 0x8040, 0x8101 } }.IsG515
            && !new FoundDevice { Name = "G515 LIGHTSPEED TKL", Features = new[] { 0x8071 } }.IsG515, "the G515 needs its three features");
        Check(new FoundDevice { Name = "G512 X 75", Features = new[] { 0x8071, 0x8040, 0x8081, 0x8101 } }.IsG512X
            && !new FoundDevice { Name = "G512 X 98", Features = new[] { 0x8071, 0x8040, 0x8081, 0x8101 } }.IsG512X
            && !new FoundDevice { Name = "G512 X 75", Features = new[] { 0x8071 } }.IsG512X,
            "the G512 X 75 is told apart, with its features");
        var g512 = new FoundDevice { Name = "G512 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Features = new[] { 0x8070, 0x8080 } };
        var g213 = new FoundDevice { Name = "Gaming Keyboard G213", Kind = "keyboard", Features = new[] { 0x8070 } };
        Check(new FoundDevice { Link = "USB", Kind = "keyboard" }.Level == Ui.Usb
            && new FoundDevice { Link = "USB", Kind = "keyboard", Battery = 80 }.Level == 80
            && new FoundDevice { Link = "LIGHTSPEED" }.Level == -1
            && new FoundDevice { Link = "USB", Kind = "headset", PlainHid = true }.Level == -1
            && new FoundDevice { Link = "USB", Asleep = true }.Level == Ui.Asleep,
            "a wired device without a battery shows the USB mark, a wireless one without a level shows nothing");
        Check(g213.IsG && g213.ShortName == "G213" && DeviceTable.For(g213).Screen == typeof(ZonesPage)
            && !FoundDevice.LooksG("Gaming Keyboard") && !FoundDevice.LooksG("Wireless Keyboard K270")
            && ZoneLighting.ZoneName(1, 0) == "Keys" && ZoneLighting.ZoneName(8, 3) == "Zone 3" && ZoneLighting.ZoneName(0, 1) == "Zone 2",
            "the G213 counts as a G device with its model last, and its zones are named from their location");
        var wave = new MouseLight { Effect = 0x04, Period = 0x1388, Bright = 80, Direction = 3 };
        Check(ZoneLighting.Encode(wave).SequenceEqual(new byte[] { 0, 0, 0, 0, 0, 0, 0x88, 3, 80, 0x13 })
            && ZoneLighting.FromText(ZoneLighting.ToText(new[] { wave }), 1)[0].Same(wave)
            && ZoneLighting.FromText("1,FF0000,5000,100", 1)[0].Direction == 6
            && KeyLayout.Load("g213.json").KeyIds().All(zone => zone >= 1 && zone <= 5)
            && KeyLayout.Load("g213.json").Iso().KeyIds().All(zone => zone >= 1 && zone <= 5),
            "0x8070 Wave is encoded with its direction and kept in text, and every G213 key has a zone");
        int dpiShift = Array.FindIndex(Bindings.MouseActions, action => action.Name == "DPI Shift"),
            disabled =Array.FindIndex(Bindings.MouseActions, action => action.Name == "Disabled");
        var mouseActions = Bindings.MouseActions;
        Check(Bindings.Find(mouseActions, Hex("9007FFFF")) == dpiShift && Bindings.Find(mouseActions, Hex("9007FF00")) == dpiShift
            && Bindings.Find(mouseActions, Hex("8000FFFF")) == disabled && Bindings.Find(mouseActions, Hex("80010005")) < 0
            && Bindings.Describe(Hex("900AFFFF")) == "Cycle profile" && Bindings.Describe(Hex("900D0003")) == "Profile 3"
            && Bindings.Describe(Hex("90000000")) == "Disabled" && Bindings.Find(Bindings.KeyboardActions, Hex("9000FF00")) >= 0
            && Bindings.Names(new FoundDevice { Models = "USB C08B" }, 11)[5] == "Sniper"
            && Bindings.Names(new FoundDevice { WirelessId = 0x40BB }, 6)[5] == "DPI button"
            && Bindings.Names(new FoundDevice { WirelessId = 0x40BC }, 6)[5] == "DPI button"
            && Bindings.Names(new FoundDevice { Path = @"\\?\hid#vid_046d&pid_c0a7&mi_02" }, 6)[3] == "Thumb, back"
            && Bindings.Names(new FoundDevice { Models = "USB C332" }, 11)[9] == "Wheel tilt right"
            && Bindings.Names(new FoundDevice { Models = "USB C080" }, 6)[5] == "DPI button"
            && Bindings.Names(new FoundDevice { Path = @"\\?\hid#vid_046d&pid_c07e" }, 8)[7] == "DPI up"
            && Bindings.Names(new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c24e" }, 13)[8] == "DPI up"
            && Bindings.Names(new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c07c" }, 13)[8] == "DPI down"
            && Bindings.Names(new FoundDevice { Models = "Bluetooth B046" }, 6)[3] == "Thumb, back"
            && Bindings.Names(new FoundDevice { WirelessId = 0x4074 }, 6)[4] == "Thumb, front",
            "factory special bindings (90 xx FF FF) are named, the G502 HERO gets the G502's button names, and the G305, G305 X "
                + "and G304 X name their thumb and DPI buttons");
        Check(Bindings.Describe(Hex("8002005E")) == "Keypad 6" && Bindings.Describe(Hex("80020056")) == "Keypad -"
            && Bindings.Describe(Hex("80020062")) == "Keypad 0" && Bindings.Usage(System.Windows.Forms.Keys.NumPad6) == 0x5E
            && Bindings.Usage(System.Windows.Forms.Keys.Subtract) == 0x56 && Bindings.Usage(System.Windows.Forms.Keys.NumPad0) == 0x62,
            "keypad keys are named and recorded (a G604's G HUB profile binds them, docs/reports/g604-4085.txt)");
        // Macro sectors of 255 bytes, FF after the steps given (their CRC isn't read).
        Func<string, byte[]> macroSector = steps => Hex(steps).Concat(Enumerable.Repeat((byte)0xFF, 255)).Take(255).ToArray();
        var macroSectors = new Dictionary<int, byte[]>
        {
            // The G Pro Wireless's, as G HUB saved a tap of A on the wheel click (docs/reports/gprowireless-4079-20261211-1604.txt).
            { 6, macroSector("430004400032440004FF430004400032440004FF") },
            // The G815's asd (docs/G815-G915.md), its last key after a jump to sector 5.
            { 4, macroSector("430004400032440004400032430016400032440016400032600005000A") },
            { 5, macroSector("FFFFFFFFFFFFFFFFFFFF430007400032440007FF") },
            // PeriHub's steps (docs/macros-plan.md): a key held until released, a click repeated while held, Shift with Mute and the
            // wheel, a repeat; then broken ones: no end before the CRC, a jump to itself, an unknown step.
            { 7, macroSector("43000401440004FF" + "024100014000324200" + "01FF" + "43020045" + "00E2" + "2002FF" + "0343001CFF") },
            { 8, Enumerable.Repeat((byte)0x43, 255).ToArray() },
            { 9, Hex("43000460000900000000").Concat(Enumerable.Repeat((byte)0x00, 245)).ToArray() },
            { 10, macroSector("430004800000FF") },
            // Jumps alone, to each other: no step is ever added.
            { 11, macroSector("60000C0000") },
            { 12, macroSector("60000B0000") },
        };
        Func<int, int, string> macroText = (sector, offset) =>
        {
            var steps = Macros.Steps(at => macroSectors[at], sector, offset);
            return steps == null ? null : Macros.Describe(steps);
        };
        Check(macroText(6, 0) == "A" && macroText(6, 0x0A) == "A" && macroText(4, 0) == "A, S, D"
            && macroText(7, 0) == "A, held until released" && macroText(7, 8) == "Left click (repeats while held)"
            && macroText(7, 0x13) == "Shift, Mute, Scroll up ×2" && macroText(7, 0x1C) == "Y (repeats until the profile changes)"
            && macroText(8, 0) == null && macroText(9, 0) == null && macroText(10, 0) == null && macroText(11, 0) == null
            && Macros.Describe(Hex("00060000"), new Dictionary<string, string> { { "00060000", "Macro: A" } }) == "Macro: A"
            && Macros.Describe(Hex("00060000"), null) == "Macro",
            "macros (format 1) are followed through jumps and named by what they press, and broken ones read as null");
        // A tap of A as G HUB saved it on a G Pro Wireless, then a save of a new macro there: sector 6 holds G HUB's, so the first free
        // one is 7; the same macro on two buttons written once; the backup taken before the write.
        var tapA = Macros.Taps(new[] { new byte[] { 0x00, 0x04 } });
        var proWireless = FakeMouse.ProWireless();
        var proState = MouseProtocol.Read(proWireless);
        var proButtons = Bindings.Copy(proState.Buttons);
        var asd = Macros.Taps(new[] { new byte[] { 0x00, 0x04 }, new byte[] { 0x02, 0x16 }, new byte[] { 0x00, 0x07 } });
        proButtons[3] = asd;
        proButtons[4] = (byte[])asd.Clone();
        var free = MouseProtocol.FreeSectors(proWireless, proState, proWireless.Sectors[1]);
        Dictionary<string, byte[]> macroBackup = null;
        MouseProtocol.PlaceMacros(proWireless, proState, proWireless.Sectors[1], proButtons, sectors => macroBackup = sectors);
        Check(Macros.NewBody(tapA).SequenceEqual(Hex("430004400032440004FF")) && proState.SavesMacros
            && Macros.Describe(asd, null) == "Macro: A, Shift + S, D"
            && proButtons[3].SequenceEqual(Hex("00070000")) && proButtons[4].SequenceEqual(Hex("00070000"))
            && proWireless.Sectors[7].Take(Macros.NewBody(asd).Length).SequenceEqual(Macros.NewBody(asd)) && MouseProtocol.Valid(proWireless.Sectors[7])
            && macroBackup != null && macroBackup.Keys.Single() == "0007" && macroBackup["0007"].All(value => value == 0xFF)
            && free.First() == 7 && free.Count == 9
            && Macros.Place(new[] { asd, tapA }, new[] { 9 }, 255)[9].Skip(34).Take(10).SequenceEqual(Macros.NewBody(tapA)),
            "a new macro is G HUB's taps, placed once in the first free sector with its CRC, after a backup, at an even offset after another");
        // A free sector never written, which a G305 refuses to read (error 02): backed up as all FF, then written.
        var unwrittenMouse = FakeMouse.ProWireless();
        unwrittenMouse.Sectors.Remove(7);
        var unwrittenState = MouseProtocol.Read(unwrittenMouse);
        var unwrittenButtons = Bindings.Copy(unwrittenState.Buttons);
        unwrittenButtons[3] = (byte[])tapA.Clone();
        Dictionary<string, byte[]> unwrittenBackup = null;
        MouseProtocol.PlaceMacros(unwrittenMouse, unwrittenState, unwrittenMouse.Sectors[1], unwrittenButtons, sectors => unwrittenBackup = sectors);
        Check(unwrittenButtons[3].SequenceEqual(Hex("00070000")) && unwrittenBackup["0007"].All(value => value == 0xFF)
            && unwrittenMouse.Sectors[7].Take(10).SequenceEqual(Macros.NewBody(tapA)) && MouseProtocol.Valid(unwrittenMouse.Sectors[7]),
            "a macro goes to a free sector the mouse refuses to read (never written, as on a G305), backed up as all FF");
        // Sector 7 now holds asd, which no profile points to yet: free, unless the buttons being saved point there (a preset's pointer).
        Check(MouseProtocol.FreeSectors(proWireless, proState, proWireless.Sectors[1]).Contains(7)
            && !MouseProtocol.FreeSectors(proWireless, proState, proWireless.Sectors[1], new[] { Hex("00070000") }).Contains(7),
            "a sector a button being saved points to isn't free");
        // A backup keeps the sectors its profile's macros use (G HUB's tap of A in sector 6, on the wheel click). Restored after
        // sector 6 was written over, the macro goes to the first free sector, after a backup of it, and the wheel click points there; restored
        // while sector 6 still holds it, or from a backup without it (taken before backups kept macros), the profile is as backed up.
        var revivedMouse = FakeMouse.ProWireless();
        var revivedState = MouseProtocol.Read(revivedMouse);
        var backedUpProfile = revivedMouse.Sectors[1];
        var keptMacros = MouseProtocol.MacroBackup(revivedMouse, backedUpProfile, revivedState.SectorSize, false);
        Func<int, byte[]> fromBackup = sector => { byte[] data; return keptMacros.TryGetValue(Macros.BackupKey(sector), out data) ? data : null; };
        Func<byte[][], List<int>> revivedFree = kept => MouseProtocol.FreeSectors(revivedMouse, revivedState, backedUpProfile, kept);
        Dictionary<string, byte[]> revivedBackup = null;
        var unchanged = MouseProtocol.WithMacros(revivedMouse, backedUpProfile, false, revivedState.SectorSize, fromBackup, revivedFree,
            sectors => revivedBackup = sectors);
        var withoutMacros = MouseProtocol.WithMacros(revivedMouse, backedUpProfile, false, revivedState.SectorSize, sector => null,
            revivedFree, sectors => revivedBackup = sectors);
        revivedMouse.Sectors[6] = macroSector("430005400032440005FF");
        MouseProtocol.WriteChecksum(revivedMouse.Sectors[6]);
        var revived = MouseProtocol.WithMacros(revivedMouse, backedUpProfile, false, revivedState.SectorSize, fromBackup, revivedFree,
            sectors => revivedBackup = sectors);
        var revivedMacros = MouseProtocol.BindingsOf(revived, false).Where(Macros.IsMacro).ToList();
        Check(keptMacros.Keys.Single() == "M006" && unchanged == backedUpProfile && withoutMacros == backedUpProfile
            && revivedMacros.Count == 1 && revivedMacros.All(binding => binding.SequenceEqual(Hex("00070000")))
            && revivedMouse.Sectors[7].Take(10).SequenceEqual(Hex("430004400032440004FF")) && MouseProtocol.Valid(revived)
            && revivedBackup != null && revivedBackup.Keys.Single() == "0007",
            "a backup keeps its macros, and restoring it puts back one written over since, in a free sector");
        // Format 7, experimental: only a sector that reads empty or holds a macro from its start is free. 0006 empty, 0007 a macro,
        // 0008 FF then data with a CRC, 0009 a macro jumping to a sector the mouse refuses, 000A other data with a CRC; a G-shift
        // pointer at 0x70 keeps 000B, which holds another macro.
        var macroMouse = FakeMouse.G305XSuperlight();
        Func<string, byte[]> emptyOrMacro = hex =>
        {
            var data = Enumerable.Repeat((byte)0xFF, 255).ToArray();
            Hex(hex).CopyTo(data, 0);
            MouseProtocol.WriteChecksum(data);
            return data;
        };
        macroMouse.Sectors[7] = emptyOrMacro("430004440004FF");
        macroMouse.Sectors[8] = emptyOrMacro("FF0102030405");
        macroMouse.Sectors[9] = emptyOrMacro("4300046000200000");
        macroMouse.Sectors[10] = emptyOrMacro("0303000020032003");
        macroMouse.Sectors[11] = emptyOrMacro("430005440005FF");
        Hex("000B0000").CopyTo(macroMouse.Sectors[1], 0x70);
        MouseProtocol.WriteChecksum(macroMouse.Sectors[1]);
        var macroState = MouseProtocol.Read(macroMouse);
        var macroFree = MouseProtocol.FreeSectors(macroMouse, macroState, macroMouse.Sectors[1]);
        Check(macroState.SavesMacros && macroState.MacrosExperimental && macroFree.SequenceEqual(new[] { 6, 7, 12, 13, 14, 15 }),
            "on format 7 only an empty sector or one holding a macro is free, and the G-shift layer at 0x70 counts");
        // The kinds' bodies (PeriHub's steps, docs/macros-plan.md), and the model's list in macros.txt: G HUB's tap of A added once,
        // named by what it presses, and the Bindings view naming macros by the list.
        var keyDownA = Hex("430004"); var keyUpA = Hex("440004");
        var holdA = Macros.Build(Macros.Kind.Sequence, new[] { keyDownA }, new[] { keyUpA });
        var spamA = Macros.Build(Macros.Kind.RepeatWhileHeld, new[] { keyDownA, Hex("400032"), keyUpA }, null);
        var macroList = new MacroList("selftestmouse", "0A0B0C0D");
        macroList.AddFound(new Dictionary<string, byte[]> { { "00060000", Macros.NewBody(tapA) }, { "00080010", Macros.NewBody(tapA) } });
        int holdNumber = macroList.Store(0, " Hold A ", holdA);
        macroList.AddFound(new Dictionary<string, byte[]> { { "00070000", holdA } });
        var listed = macroList.Entries();
        var listNames = Macros.Names(new Dictionary<string, byte[]> { { "00070000", holdA }, { "00060000", Macros.NewBody(tapA) },
            { "00080000", spamA } }, macroList);
        Check(holdA.SequenceEqual(Hex("43000401440004FF")) && spamA.SequenceEqual(Hex("43000440003244000402FF"))
            && Macros.KindOf(Macros.Parse(holdA)) == Macros.Kind.Sequence && Macros.KindOf(Macros.Parse(spamA)) == Macros.Kind.RepeatWhileHeld
            && Macros.KindOf(Macros.Parse(Macros.NewBody(tapA))) == Macros.Kind.Once
            && Macros.KindOf(Macros.Parse(Hex("0343001CFF"))) == Macros.Kind.Forever
            && listed.Count == 2 && listed[0].Name == "A" && listed[0].Number == 1 && holdNumber == 2 && listed[1].Name == "Hold A"
            && System.IO.File.ReadAllLines(MacroList.Location).Contains("selftestmouse.2=43000401440004FF,Hold A")
            && listed[0].Spots.SequenceEqual(new[] { "0A0B0C0D:00060000", "0A0B0C0D:00080010" })
            && listed[1].Spots.SequenceEqual(new[] { "0A0B0C0D:00070000" })
            && listNames["00070000"] == "Macro: Hold A" && listNames["00060000"] == "Macro: A"
            && listNames["00080000"] == "Macro: A (repeats while held)",
            "macros are built as Once, Sequence and Repeat while held, and kept per model in macros.txt, those found added once with "
                + "where the device holds them");
        // A copy with A's steps is told apart from A by where each is held, and a new binding by the number in its header.
        var stepsOfA = Macros.NewBody(tapA);
        int copyNumber = macroList.Store(0, "Copy of A", stepsOfA);
        listed = macroList.Entries();
        var ownerAtA = macroList.Owner(listed, Hex("00060000"), stepsOfA);
        var ownerOfNew = macroList.Owner(listed, Macros.NewBinding(stepsOfA, copyNumber), stepsOfA);
        var placing = new[] { Hex("80010001"), Macros.NewBinding(stepsOfA, copyNumber) };
        var copyOwners = macroList.NewOwners(placing);
        placing[1] = Hex("00090000");
        macroList.RememberPlaced(copyOwners, placing);
        listed = macroList.Entries();
        Check(ownerAtA.Number == 1 && ownerOfNew.Number == copyNumber && Macros.NewNumber(Macros.NewBinding(stepsOfA, copyNumber)) == copyNumber
            && copyOwners.Count == 1 && copyOwners[1] == copyNumber
            && macroList.Owner(listed, Hex("00090000"), stepsOfA).Number == copyNumber
            && new MacroList("selftestmouse", "").Owner(listed, Hex("00090000"), stepsOfA).Number == 1
            && macroList.Owner(listed, Hex("00060000"), Hex("430005FF")) == null
            && Macros.Names(new Dictionary<string, byte[]> { { "00090000", stepsOfA } }, macroList)["00090000"] == "Macro: Copy of A",
            "a macro with the same steps as another is told apart by where this device holds it (the other device's by its steps), a "
                + "new binding by its number, which the save's pointer is remembered for");
        macroList.Delete(1);
        macroList.Delete(2);
        macroList.Delete(copyNumber);
        // An empty macro (FF alone) and one of 3 bytes are as long as a pointer once 00 is put before them: their bindings have a
        // header, are placed, and a binding left unplaced isn't saved (a G Pro Wireless got 00 FF 00 00, 2026-12-13). Each starts at an even offset.
        var shortMacros = new[] { Macros.NewBinding(Hex("FF")), Macros.NewBinding(Hex("2001FF")) };
        var shortSectors = Macros.Place(shortMacros, new[] { 9 }, 255);
        var unplaced = Bindings.Copy(proState.Buttons);
        unplaced[3] = Hex("00FF");
        Check(shortMacros[0].SequenceEqual(Hex("00090000")) && shortMacros[1].SequenceEqual(Hex("00090002"))
            && shortSectors[9].Take(5).SequenceEqual(Hex("FFFF2001FF"))
            && Refused(() => MouseProtocol.Build(proWireless.Sectors[1], new MouseSettings { Buttons = unplaced }, 0)),
            "a short new macro is placed like a long one, and a button that isn't 4 bytes isn't saved");
        // The same steps twice from one list macro are written once; from two (a copy, its own number) each get a place, remembered apart.
        var sameTwice = new[] { Macros.NewBinding(Hex("FF"), 1), Macros.NewBinding(Hex("FF"), 1), Macros.NewBinding(Hex("FF"), 2) };
        Macros.Place(sameTwice, new[] { 9 }, 255);
        Check(sameTwice[0].SequenceEqual(Hex("00090000")) && sameTwice[1].SequenceEqual(Hex("00090000")) && sameTwice[2].SequenceEqual(Hex("00090002")),
            "one macro's steps on two buttons are placed once, a copy's with the same steps apart");
        var g604 = new FoundDevice { WirelessId = 0x4085 };
        var g604Names = Bindings.Names(g604, 16);
        Check(g604Names[3] == "G4" && g604Names[8] == "G9" && g604Names[14] == "Wheel up"
            && string.Join(",", Bindings.Order(g604, 16).Select(slot => g604Names[slot]))
                == "Left button,Right button,Wheel click,Wheel up,Wheel down,Wheel tilt left,Wheel tilt right,DPI up,DPI down,G4,G5,G6,G7,G8,G9"
            && Bindings.Order(new FoundDevice { WirelessId = 0x4079 }, 8).SequenceEqual(new[] { 0, 1, 2, 4, 3, 5, 7, 6 })
            && Bindings.Order(new FoundDevice { WirelessId = 0x409F }, 11).SequenceEqual(new[] { 0, 1, 2, 5, 3, 4, 6, 7, 8, 9, 10 })
            && Bindings.Order(new FoundDevice { Models = "Bluetooth B024" }, 16).Length == 15
            && MouseShape.For("G604 Wireless Gaming Mouse") is G604Shape && MouseShape.For("G9x Laser Mouse") is G9xShape
            && MouseShape.For("G9 Laser Mouse") is G9xShape && !(MouseShape.For("G915 X") is G9xShape),
            "the G604's buttons are named as in its manual and listed wheel first, thumb last, without the 16th slot; it gets its own picture;"
            + " on every mouse front comes before back");
        Check(g512.IsLedKeyboard && g512.ShortName == "G512" && DeviceTable.For(g512).Screen == typeof(ZonesPage)
            && !new FoundDevice { Name = "G515 LIGHTSPEED TKL", Kind = "keyboard", Features = new[] { 0x8070, 0x8071 } }.IsLedKeyboard
            && !new FoundDevice { Name = "G502 HERO Gaming Mouse", Kind = "mouse", Features = new[] { 0x8070 } }.IsLedKeyboard,
            "a keyboard with 0x8070 and no 0x8071 gets the zone lighting screen");
        var g413 = new FoundDevice
        {
            Name = "G413 Silver Mechanical Gaming Keyboard", Kind = "keyboard", Features = new[] { 0x4540, 0x8060, 0x8070 }
        };
        bool g413Monochrome, speakersMonochrome;
        var g413Zones = ZoneLighting.Zones(FakeSpeaker.G413Silver(), out g413Monochrome);
        ZoneLighting.Zones(new FakeSpeaker(), out speakersMonochrome);
        Check(g413.ShortName == "G413 Silver" && g413.IsLedKeyboard && DeviceTable.For(g413).Screen == typeof(ZonesPage)
            && g413Monochrome && !speakersMonochrome && g413Zones.Count == 1 && g413Zones[0][ZoneLighting.Place] == 1
            && g413Zones[0].ContainsKey(0x0A) && !g413Zones[0].ContainsKey(0x03),
            "a G413 Silver is named without Mechanical and gets the zones screen; its 0x8070 says monochrome (fn 0 byte 4 bit 3)");
        var g513 = FakeSpeaker.G512();
        var g513Sent = new List<string>();
        Hidpp.Tap = line => g513Sent.Add(line);
        ZoneLighting.SendKeys(g513, new Dictionary<int, int>
        {
            { 0x01, 0xFF0000 }, { 0x02, 0x00FF00 }, { 0x03, 0x0000FF }, { 0x68, 0x101010 }, { -1, 0xFFFFFF }
        });
        Hidpp.Tap = null;
        Check(g513.KeyColors.Count == 4 && g513.KeyColors[0x04] == 0xFF0000 && g513.KeyColors[0x06] == 0x0000FF
            && g513.KeyColors[0xE0] == 0x101010 && g513.Frames == 1 && g513Sent.Count == 3
            && g513Sent[0] == "8080 fn3  00 01 00 03 04 FF 00 00 05 00 FF 00 06 00 00 FF" && g513Sent[2] == "8080 fn5",
            "0x8080 colours go three keys to a message by USB usage (modifiers E0-E7), and fn 5 shows them");
        var g512Device = new FoundDevice
        {
            Name = "G512 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Features = new[] { 0x4540, 0x8060, 0x8070, 0x8080 }
        };
        Check(ZoneLighting.Picture(g512Device) == "g413.json" && ZoneLighting.Picture(new FoundDevice { Name = "G513", Kind = "keyboard" }) == "g413.json"
            && ZoneLighting.FromText("227,FF0000,2000,80,7", 2)[0].Direction == 7 && ZoneLighting.FromText("227,FF0000,2000,80,4", 2)[0].Direction == 2,
            "the G512 and G513 get the G413's picture; a live effect's direction reads back, and a wrong one is its default");
        Check(new FoundDevice
            {
                Name = "G815 RGB MECHANICAL GAMING KEYBOARD", Kind = "keyboard", Features = new[] { 0x8071, 0x8040, 0x8081, 0x8100 }
            }.IsG915,
            "the G815 is taken as a wired G915");
        var rapid = new FoundDevice { Name = "G515 RAPID TKL", Kind = "keyboard", Features = new[] { 0x8071, 0x8040, 0x8101 } };
        var bigBoard = KeyboardKinds.For(new FoundDevice { Name = "PRO X 75", Kind = "keyboard" });
        Check(!rapid.IsG515 && rapid.IsRgbKeyboard && DeviceTable.For(rapid).Screen == typeof(KeyboardPage)
            && !KeyboardKinds.For(rapid).Guessed && !KeyboardKinds.For(rapid).Saves && KeyboardKinds.For(rapid).SavesRunningProfile
            && KeyboardKinds.For(rapid).NoHostMode && KeyboardKinds.For(rapid).NoIdleTimes
            && KeyboardKinds.For(rapid).Keys.Name == "G515 RAPID TKL"
            && KeyboardKinds.For(new FoundDevice { Name = "PRO X TKL RAPID", Kind = "keyboard", Features = new[] { 0x8101 } }).SavesRunningProfile
            && !KeyboardKinds.For(new FoundDevice { Name = "PRO X2 RAPID", Kind = "keyboard", Features = new[] { 0x8102 } }).SavesRunningProfile
            && KeyboardKinds.For(new FoundDevice { Name = "PRO X TKL RAPID", Kind = "keyboard" }).Guessed
            && KeyboardKinds.File("PRO X 60") == "g-60.json" && KeyboardKinds.File("G512 X 98") == "g-full.json"
            && KeyboardKinds.File("G915 X LIGHTSPEED TKL") == "g915-x-tkl.json" && KeyboardKinds.File("G915 X") == "g915-x.json"
            && KeyboardKinds.File("G715") == "g515-tkl.json"
            && bigBoard.Keys.Rows.Length == 7 && KeyboardKinds.For(new FoundDevice { Name = "G915 X LIGHTSPEED TKL" }).Keys.Rows.Length == 9
            && bigBoard.Bar == null && bigBoard.Prefix == "profile.prox75.",
            "other G keyboards with 0x8071 get live lighting with a picture picked by their name, and only the RAPID keyboards with 0x8101 save");
        var g316x98 = KeyboardKinds.For(new FoundDevice { Name = "G316 X 98", Kind = "keyboard" });
        var g316x75 = KeyboardKinds.For(new FoundDevice { Name = "G316 X 75", Kind = "keyboard" });
        Check(g316x98.Bar.Length == 30 && g316x98.Bar[19] == 0xB3 && g316x98.Bar[20] == 0xD4 && g316x98.Bar[29] == 0xDD
            && g316x98.Keys.KeyIds().Where(id => id >= 0xA0).SequenceEqual(g316x98.Bar)
            && g316x75.Keys.KeyIds().Where(id => id >= 0xA0).SequenceEqual(g316x75.Bar)
            && g316x98.Keys.KeyIds().Count == 95 + 30 && g316x75.Keys.KeyIds().Count == 81 + 30
            && g316x98.Keys.KeyIds().Distinct().Count() == 95 + 30 && g316x75.Keys.KeyIds().Distinct().Count() == 81 + 30
            && g316x98.Bar.All(KeyLights.Present(FakeG915.G316X()).Contains)
            && !g316x98.Guessed && g316x75.Guessed && !g316x98.SavesRunningProfile && g316x75.Prefix == "profile.g316x75.",
            "the G316 X 98 and 75 have their own pictures, each key once, with the light bar A0 to B3 then D4 to DD, and don't save");
        Check(Devices.Unfound(@"HID\VID_046D&PID_0AD8&MI_03\8&1A2B3C&0&0000",
                new string[] { null, @"\\?\hid#vid_046d&pid_c547&mi_02&col02#x" }) == "0AD8"
            && Devices.Unfound(@"HID\VID_046D&PID_0ABA&MI_03&COL02\8&1A2B3C&0&0001",
                new[] { @"\\?\hid#vid_046d&pid_0aba&mi_03&col02#x" }) == null
            && Devices.Unfound(@"HID\VID_046D&PID_C24C&MI_01&COL02\8&1A2B3C&0&0001", new string[0]) == "C24C"
            && Devices.Unfound(@"HID\VID_046D&PID_C066&MI_01&COL04\8&1A2B3C&0&0003",
                new[] { @"\\?\hid#vid_046d&pid_c066&mi_01&col04#x" }) == null
            && Devices.Unfound(@"HID\VID_046D&PID_C547&MI_02&COL02\8&1A2B3C&0&0001", new string[0]) == null,
            "a Logitech audio device or old G device the HID++ scan didn't find is listed for its report, others aren't");
        var superlight = FakeMouse.Superlight();
        var superlightMouse = new HidppMouse();
        var superlightState = superlightMouse.Read(superlight);
        var superlightBefore = (byte[])superlight.Sectors[1].Clone();
        var superlightButtons = superlightState.Buttons.Select(binding => (byte[])binding.Clone()).ToArray();
        superlightButtons[3] = FakeHidpp.Hex("90050000");
        superlightMouse.Save(superlight, superlightState, superlightBefore, new MouseSettings
        {
            Dpi = 1000, Stage = 1, Rate = 500, Buttons = superlightButtons, Light = new MouseLight { Effect = 0x01, Color = 0xFF0000 }
        });
        var superlightSaved = superlight.Sectors[1];
        var superlightFresh = new FakeMouse(true) { Info = "0104010501051000ff0a04" };
        superlightFresh.Sectors[0x0000] = new byte[255];
        var superlightFreshState = MouseProtocol.Read(superlightFresh);
        Check(superlightState.Format == 4 && superlightState.Savable && superlightState.Zones.Count == 0
            && MouseProtocol.Read(new FakeMouse()).Zones.Count == 2 && superlightMouse.HasFactory
            && superlightState.Stages.SequenceEqual(new[] { 400, 600, 800, 1000 }) && superlightState.Buttons.Length == 5
            && MouseProtocol.Valid(superlightSaved) && superlight.Reloads == 1
            && BitConverter.ToString(superlightSaved, 0, 0x0D) == "02-01-00-90-01-E8-03-20-03-E8-03-00-00"
            && BitConverter.ToString(superlightSaved, 0x2C, 4) == "90-05-00-00"
            && superlightSaved.Skip(0x30).Take(0xFD - 0x30).SequenceEqual(superlightBefore.Skip(0x30).Take(0xFD - 0x30))
            && superlightSaved.Skip(0x0D).Take(0x2C - 0x0D).SequenceEqual(superlightBefore.Skip(0x0D).Take(0x2C - 0x0D))
            && !superlightFreshState.Fresh && !superlightFreshState.Writable,
            "a format 4 mouse (the original SUPERLIGHT) saves format 3's fields and keeps its LED records; its hidden 0x8070 shows no "
                + "lighting; one on its factory profile isn't set up");
        int superlightDefault = superlightBefore[MouseProtocol.DefaultStageAt];
        var timed = MouseProtocol.Build(superlightBefore, new MouseSettings
        {
            Dpi = MouseProtocol.StagesOf(superlightBefore)[superlightDefault], Stage = superlightDefault, Sleep = 120, PowerOff = 3600
        }, 0);
        var g502xPlusTimed = MouseProtocol.Read(FakeMouse.G502XPlus());
        Check(superlightState.Sleep == -1 && superlightState.PowerOff == -1 && g502xPlusTimed.Sleep == MouseProtocol.DefaultTimeout
            && g502xPlusTimed.PowerOff == MouseProtocol.DefaultTimeout
            && BitConverter.ToString(timed, MouseProtocol.TimeoutsAt, 4) == "78-00-10-0E" && MouseProtocol.Valid(timed)
            && timed.Take(MouseProtocol.TimeoutsAt).SequenceEqual(superlightBefore.Take(MouseProtocol.TimeoutsAt))
            && timed.Skip(0x20).Take(0xFD - 0x20).SequenceEqual(superlightBefore.Skip(0x20).Take(0xFD - 0x20))
            && MouseProtocol.Read(new FakeMouse()).Sleep == -1,
            "formats 1 to 5 read the sleep and power-off timeouts at 0x1C and 0x1E, only where the factory profile sets them, and write "
                + "them in seconds, little-endian");
        var g502xPlus = FakeMouse.G502XPlus();
        var g502xPlusBefore = (byte[])g502xPlus.Sectors[1].Clone();
        var g502xPlusMouse = new HidppMouse();
        var g502xPlusState = g502xPlusMouse.Read(g502xPlus);
        g502xPlusMouse.Save(g502xPlus, g502xPlusState, g502xPlusBefore,
            new MouseSettings { Dpi = 1000, Stage = 1, Rate = 500, Buttons = g502xPlusState.Buttons });
        var fastRateBuild = MouseProtocol.Build(g502xPlusBefore, new MouseSettings { Dpi = 800, Stage = 1, Rate = 2000 }, 0);
        Check(g502xPlusState.Format == 5 && g502xPlusState.Savable && g502xPlusMouse.HasFactory && g502xPlusState.Zones.Count == 0
            && BitConverter.ToString(g502xPlus.Sectors[1], 0, 7) == "02-01-00-20-03-E8-03"
            && g502xPlus.Sectors[1].Skip(0x0D).Take(0xFD - 0x0D).SequenceEqual(g502xPlusBefore.Skip(0x0D).Take(0xFD - 0x0D))
            && fastRateBuild[0] == g502xPlusBefore[0],
            "a format 5 mouse (the G502 X PLUS) saves format 3's fields, keeps the write counter at 0x12 and its LED records, and a rate "
                + "above 1000 Hz leaves the interval byte alone");
        var g502xPlusRed = new MouseLight { Effect = 0x01, Color = 0xFF0000, Bright = 100 };
        var g502xPlusLit = MouseProtocol.Build(g502xPlusBefore, new MouseSettings { Dpi = 1600, Stage = 2, Light = g502xPlusRed }, 0,
            g502xPlusState.Clusters, true);
        var g502xPlusUnflagged = MouseProtocol.Build(g502xPlusBefore, new MouseSettings { Dpi = 1600, Stage = 2, Light = g502xPlusRed }, 0,
            g502xPlusState.Clusters);
        Check(g502xPlusState.SavesRgbLight && g502xPlusState.Light != null && g502xPlusState.Light.Effect == 0x00
            && MouseProtocol.Valid(g502xPlusLit)
            && BitConverter.ToString(g502xPlusLit, 0xD0, 0x2D) == "01-FF-00-00-02-00-00-00-00-00-00-01-FF-00-00-02-00-00-00-00-00-00"
                + "-01-7F-00-00-02-00-00-00-00-00-00-01-7F-00-00-02-00-00-00-00-00-00-00"
            && g502xPlusLit.Take(0xD0).SequenceEqual(g502xPlusBefore.Take(0xD0))
            && g502xPlusUnflagged[0xFC] == g502xPlusBefore[0xFC] && g502xPlusBefore[0xFC] == 0x02,
            "a format 5 save on a 0x8071 mouse (the G502 X PLUS) writes the light's records and half copy in slots 0 and 1 (it lights "
                + "its one cluster from slot 1, libratbag's G502X_PLUS quirk) and, told to, the flags at 0xFC to 0, as on formats 6 to 8 "
                + "(OMM); profile 1's Off reads from 0xD0");
        var g502xPlusPerLed = MouseProtocol.Build(g502xPlusBefore, new MouseSettings
        {
            Dpi = 1600, Stage = 2, Light = new MouseLight { Effect = MouseProtocol.EachLed, Leds = new[] { 0xFF0000, 0x00FF00 } }
        }, 0, g502xPlusState.Clusters, true);
        var g502xPlusOffOnly = MouseProtocol.Build(g502xPlusBefore, new MouseSettings { Dpi = 1600, Stage = 2, Light = g502xPlusRed }, 0,
            new List<byte[]> { new byte[] { 0x00 } }, true);
        Check(g502xPlusPerLed.Skip(0xD0).Take(0x2D).SequenceEqual(g502xPlusBefore.Skip(0xD0).Take(0x2D))
            && g502xPlusOffOnly.Skip(0xD0).Take(0x2D).SequenceEqual(g502xPlusBefore.Skip(0xD0).Take(0x2D)),
            "a format 5 save that writes no light record (Each LED, or an effect its cluster doesn't have) leaves the records and the "
                + "flags at 0xFC as read");
        var factoryLit = FakeMouse.G502XPlus();
        factoryLit.Sectors[1] = (byte[])factoryLit.Sectors[2].Clone();
        var factoryLitBefore = (byte[])factoryLit.Sectors[1].Clone();
        var factoryLitMouse = new HidppMouse();
        var factoryLitState = factoryLitMouse.Read(factoryLit);
        factoryLitMouse.Save(factoryLit, factoryLitState, factoryLitBefore,
            new MouseSettings { Dpi = 1000, Stage = 1, Rate = 500, Buttons = factoryLitState.Buttons });
        var factoryLight = factoryLitState.FactoryLight;
        var neutron = MouseProtocol.FactoryRecords(factoryLight, 0x10);
        Check(factoryLitState.Light != null && factoryLitState.Light.Effect == 0x0F
            && factoryLitState.Effects.Select(effect => effect.Name).Reverse().Take(2).SequenceEqual(new[] { "Neutron Null", "Pulsar Point" })
            && MouseProtocol.FactoryRecords(factoryLight, 0x0F).SequenceEqual(factoryLitBefore.Skip(0xD0).Take(0x2D))
            && BitConverter.ToString(neutron, 0, 0x2D) == "10-00-00-00-00-00-00-00-64-00-00-10-00-00-00-00-00-00-00-64-00-00"
                + "-10-00-00-00-00-00-00-00-32-00-00-10-00-00-00-00-00-00-00-32-00-00-03"
            && MouseProtocol.FactoryRecords(factoryLight, 0x01) == null
            && factoryLit.Sectors[1].Skip(0xD0).Take(0x2D).SequenceEqual(factoryLitBefore.Skip(0xD0).Take(0x2D)),
            "a G502 X PLUS profile holding the factory light (0x0F at 0xD0) shows it picked, both factory effects are offered (Pulsar "
                + "Point as the factory light, Neutron Null in all four records, the power-save ones at half intensity), and a save that doesn't change the light keeps "
                + "its records and flags");
        var proX2 = MouseProtocol.Read(FakeMouse.ProX2());
        Check(new FoundDevice { Name = "PRO X SUPERLIGHT 2", Kind = "mouse", Features = new[] { 0x2202, 0x8061 } }.IsMouse
            && proX2.Dpi == 800 && proX2.Dpis.First() == 100 && proX2.Dpis.Last() == 32000 && proX2.Dpis.Length == 639
            && proX2.Stages.SequenceEqual(new[] { 400, 800, 1600, 3200 }) && proX2.Stage == 1 && proX2.Rate == 1000
            && proX2.Rates.SequenceEqual(new[] { 125, 250, 500, 1000, 2000, 4000, 8000 })
            && proX2.Onboard && proX2.Savable && proX2.Format == 7 && new MouseProtocol.State().ProfileOk && proX2.ProfileOk
            && proX2.Buttons.Length == 5 && proX2.Buttons[4].SequenceEqual(FakeHidpp.Hex("80010010"))
            && new MouseProtocol.State { Onboard = true, Format = 6, SectorSize = 255, Sector = 1 }.Writable
            && new MouseProtocol.State { Onboard = true, Format = 8, SectorSize = 255, Sector = 1 }.Writable
            && !new MouseProtocol.State { Onboard = true, Format = 9, SectorSize = 255, Sector = 1 }.Writable
            && !new MouseProtocol.State { Onboard = true, Format = 10, SectorSize = 255, Sector = 1 }.Writable,
            "a format 7 mouse with 0x2202 and 0x8061 reads its DPI, stages, rate and buttons (from 0x30) and can be saved to, like 6 and 8; "
                + "9 and 10 can't");
        var proX2Profile = FakeMouse.ProX2().Sectors[1];
        var wideButtons = proX2.Buttons.Select(binding => (byte[])binding.Clone()).ToArray();
        wideButtons[3] = FakeHidpp.Hex("90050000");
        var wideProfile = MouseProtocol.BuildWide(proX2Profile, new MouseSettings { Dpi = 1800, Stage = 2, Rate = 2000, Buttons = wideButtons }, false);
        var wideWiredProfile = MouseProtocol.BuildWide(proX2Profile, new MouseSettings { Dpi = 800, Stage = 1, Rate = 500 }, true);
        Check(MouseProtocol.Valid(wideProfile) && wideProfile.Length == 255
            && BitConverter.ToString(wideProfile, 0, 0x1D) == "04-03-02-00-90-01-90-01-02-20-03-20-03-02-08-07-08-07-02-80-0C-80-0C-02-00-00-00-00-00"
            && BitConverter.ToString(wideProfile, 0x3C, 4) == "90-05-00-00"
            && wideProfile.Skip(0x44).Take(0xFD - 0x44).SequenceEqual(proX2Profile.Skip(0x44).Take(0xFD - 0x44))
            && wideWiredProfile[0] == 3 && wideWiredProfile[1] == 2 && wideWiredProfile[2] == 1
            && MouseProtocol.DescribeWide(wideProfile) == "1800 DPI",
            "a format 7 save changes the stage (X and Y), the default stage, the rate of the link in use and the buttons, nothing else");
        var proX2Read = MouseProtocol.Read(FakeMouse.ProX2());
        var heightsSaved = MouseProtocol.BuildWide(proX2Profile, new MouseSettings { Dpi = 800, Stage = 1, LiftOff = 3, BunnyHop = 20 }, false);
        var heightsOff = MouseProtocol.BuildWide(heightsSaved, new MouseSettings { Dpi = 800, Stage = 1, BunnyHop = 0 }, false);
        var heightPlaces = new[] { 0x08, 0x0D, 0x12, 0x17, 0x25 };
        var wideTimed = MouseProtocol.BuildWide(proX2Profile, new MouseSettings { Dpi = 800, Stage = 1, Sleep = 120, PowerOff = 3600 }, false);
        var dexTimes = MouseProtocol.Read(FakeMouse.Dex());
        var userTimesOnly = FakeMouse.ProX2();
        Hex("3C002C01").CopyTo(userTimesOnly.Sectors[1], MouseProtocol.WideTimeoutsAt);
        MouseProtocol.WriteChecksum(userTimesOnly.Sectors[1]);
        Check(dexTimes.Sleep == 60 && dexTimes.PowerOff == 300 && MouseProtocol.Read(userTimesOnly).Sleep == -1 && MouseProtocol.Valid(wideTimed)
            && BitConverter.ToString(wideTimed, 0x2C, 4) == "78-00-10-0E"
            && Enumerable.Range(0, 0xFD).All(at => at >= 0x2C && at < 0x30 || wideTimed[at] == proX2Profile[at]),
            "formats 6 to 8 read and write the timeouts at 0x2C and 0x2E, only where the factory profile sets them");
        var g305xDpis = MouseProtocol.Read(FakeMouse.G305XSuperlight());
        var fineSteps = FakeMouse.ProX2();
        fineSteps.WideDpiPages = new[] { "0064E001ABE00000" };
        var fineDpis = MouseProtocol.Read(fineSteps);
        // A stage past the last multiple of 50 (44010 of 44010) is in range too.
        fineSteps.WideDpiPages = new[] { "0064E001ABEA0000" };
        Hex("EAABEAAB").CopyTo(fineSteps.Sectors[1], 0x09);
        MouseProtocol.WriteChecksum(fineSteps.Sectors[1]);
        var fineEnd = MouseProtocol.Read(fineSteps);
        Check(new[] { 101, 202, 505, 1010, 2120, 10000 }.All(g305xDpis.Dpis.Contains) && g305xDpis.AllDpis == g305xDpis.Dpis
            && fineDpis.AllDpis.Contains(2111) && fineDpis.Dpis.All(value => value % 50 == 0) && fineEnd.Stages.Contains(44010),
            "a sensor with more than 1000 DPIs keeps them all for a typed one, and steps of 50 for the slider");
        var mixedHeights = FakeMouse.Superstrike();
        mixedHeights.Sectors[1][0x08] = 1;
        mixedHeights.Sectors[1][0x25] = 0;
        MouseProtocol.WriteChecksum(mixedHeights.Sectors[1]);
        var mixedRead = MouseProtocol.Read(mixedHeights);
        var mixedKept = MouseProtocol.BuildWide(mixedHeights.Sectors[1],
            new MouseSettings { Dpi = 800, Stage = 1, LiftOff = mixedRead.LiftOff, BunnyHop = mixedRead.BunnyHop }, false);
        var mixedSaved = MouseProtocol.BuildWide(mixedHeights.Sectors[1], new MouseSettings { Dpi = 800, Stage = 1, BunnyHop = 100 }, false);
        Check(mixedRead.LiftOff == 0 && mixedRead.BunnyHop == 0 && mixedKept.SequenceEqual(mixedHeights.Sectors[1]) && mixedSaved[0x25] == 100
            && mixedSaved.Skip(0x26).Take(6).SequenceEqual(mixedHeights.Sectors[1].Skip(0x26).Take(6)),
            "stages with different lift-offs, and bunny hopping off as 00, stay as they are; on format 8 it leaves the clicks at 0x26");
        var formatSixHeights = FakeMouse.ProX2();
        formatSixHeights.Info = "0106010501051000ff0a04";
        var g305xHeights = MouseProtocol.Read(FakeMouse.G305XSuperlight());
        Check(proX2Read.LiftOffs.SequenceEqual(new[] { 1, 2, 3 }) && proX2Read.LiftOff == 2 && proX2Read.BunnyHop == 0
            && MouseProtocol.Valid(heightsSaved) && heightPlaces.Select(at => (int)heightsSaved[at]).SequenceEqual(new[] { 3, 3, 3, 3, 20 })
            && Enumerable.Range(0, 0xFD).All(at => heightPlaces.Contains(at) || heightsSaved[at] == proX2Profile[at])
            && heightsOff[0x25] == 0xFF && heightsOff[0x08] == 3
            && MouseProtocol.Read(formatSixHeights).BunnyHop == -1 && MouseProtocol.Read(formatSixHeights).LiftOffs.Length == 3
            && g305xHeights.LiftOffs.Length == 0 && g305xHeights.LiftOff == 0 && g305xHeights.BunnyHop == 0,
            "a format 7 save writes lift-off in every stage and bunny hopping at 0x25, nothing else; format 6 has no bunny hopping, a "
                + "G305 X SUPERLIGHT no lift-off");
        var apart = (byte[])proX2Profile.Clone();
        apart[0x0B] = 0x40; apart[0x0C] = 0x06;
        MouseProtocol.WriteChecksum(apart);
        var apartSame = MouseProtocol.BuildWide(apart, new MouseSettings { Dpi = 800, Stage = 1, Buttons = wideButtons }, false);
        var apartChanged = MouseProtocol.BuildWide(apart, new MouseSettings { Dpi = 1000, Stage = 1 }, false);
        var damagedMouse = FakeMouse.ProX2();
        damagedMouse.Sectors[1][0x40] ^= 0xFF;
        var damaged = MouseProtocol.Read(damagedMouse);
        var formatSix = FakeMouse.ProX2();
        formatSix.Info = "0106010501051000ff0a04";
        var formatTen = FakeMouse.ProX2();
        formatTen.Info = "010A010501101000ff0a04";
        var manyButtons = FakeMouse.ProX2();
        manyButtons.Info = "0108010501101000ff0a04";
        Check(BitConverter.ToString(apartSame, 0x09, 4) == "20-03-40-06"
            && BitConverter.ToString(apartChanged, 0x09, 4) == "E8-03-D0-07"
            && !damaged.ProfileOk && !damaged.Savable
            && MouseProtocol.Read(formatSix).Buttons.Length == 5 && MouseProtocol.Read(formatSix).Savable
            && MouseProtocol.Read(formatTen).Stages.Length == 0
            && !MouseProtocol.Read(formatTen).Writable
            && MouseProtocol.Read(manyButtons).Buttons.Length == 12,
            "a format 7 stage is left alone unless its DPI changes, a Y apart from X keeps its ratio, a bad CRC isn't saved; format 6 "
                + "reads its buttons, format 10 shows no stages past the mouse's DPI, and at most 12 buttons are read from 0x30");
        var updatedG502X = MouseProtocol.Read(FakeMouse.G502XUpdated());
        Check(updatedG502X.Stages.SequenceEqual(new[] { 800, 1200, 1600, 2400, 3200 }) && updatedG502X.Stage == 2 && updatedG502X.ShiftStage == 0
            && updatedG502X.Rate == 1000 && updatedG502X.Dpis.First() == 100 && updatedG502X.Dpis.Last() == 44000
            && updatedG502X.Buttons.Length == 11 && updatedG502X.Buttons[3].SequenceEqual(FakeHidpp.Hex("80010008"))
            && updatedG502X.Buttons[10].SequenceEqual(FakeHidpp.Hex("90040000")) && updatedG502X.ShiftButtons.Length == 16
            && !updatedG502X.Writable && !updatedG502X.SavesMacros,
            "a G502 X on profile format 10 shows its stages, DPI shift and buttons from format 1's offsets, and can't be saved to");
        var updatedUser = FakeMouse.G502XUpdated();
        updatedUser.Sectors[0x0001] = (byte[])updatedUser.Sectors[0x0102].Clone();
        MouseProtocol.WriteChecksum(updatedUser.Sectors[0x0001]);
        updatedUser.Call(updatedUser.FeatureIndex(0x8100), 3, 0, 1);
        var updatedUserRead = MouseProtocol.Read(updatedUser);
        updatedUser.Sectors[0x0001][0x20] ^= 0xFF;
        var updatedDamaged = MouseProtocol.Read(updatedUser);
        Check(updatedUserRead.ShiftButtons[2].SequenceEqual(FakeHidpp.Hex("80020117")) && !updatedUserRead.Writable
            && updatedDamaged.Buttons == null && updatedDamaged.Stages.Length == 0,
            "its user profile's G-Shift layer is read at 0x60, and nothing from one with a bad CRC");
        var g305x = FakeMouse.G305XSuperlight();
        var g305xRead = MouseProtocol.Read(g305x);
        var g305xProfile = (byte[])g305x.Sectors[0x0001].Clone();
        g305xProfile[0xFC] = 3;
        MouseProtocol.WriteChecksum(g305xProfile);
        var redLight = new MouseLight { Effect = 0x01, Color = 0xFF0000, Bright = 100 };
        var g305xLit = MouseProtocol.BuildWide(g305xProfile, new MouseSettings { Dpi = 800, Stage = 0, Light = redLight }, false,
            g305xRead.Clusters);
        var g305xUnlit = MouseProtocol.BuildWide(g305xProfile, new MouseSettings { Dpi = 800, Stage = 0, Light = redLight }, false);
        Check(g305xRead.SavesRgbLight && g305xRead.Light != null && g305xRead.Light.Effect == 0x01
            && MouseProtocol.Valid(g305xLit)
            && BitConverter.ToString(g305xLit, 0xD0, 0x2D) == "01-FF-00-00-02-00-00-00-00-00-00-" + string.Join("-", Enumerable.Repeat("00", 11))
                + "-01-7F-00-00-02-00-00-00-00-00-00-" + string.Join("-", Enumerable.Repeat("00", 11)) + "-00"
            && g305xLit.Take(0xD0).SequenceEqual(g305xProfile.Take(0xD0))
            && g305xUnlit.Take(0xFD).SequenceEqual(g305xProfile.Take(0xFD))
            && !new MouseProtocol.State { Onboard = true, Format = 7, SectorSize = 255, Sector = 1, Clusters = g305xRead.Clusters,
                Zones = { { 0, new Dictionary<int, int>() } } }.SavesRgbLight,
            "a format 7 save on a 0x8071 mouse writes the light's records and half copy, and the flags at 0xFC to 0 (OMM), only when "
                + "given the clusters; the light reads from 0xD0; a mouse with 0x8070 zones doesn't");
        var g305xPerLed = MouseProtocol.BuildWide(g305xProfile, new MouseSettings
        {
            Dpi = 800, Stage = 0, Light = new MouseLight { Effect = MouseProtocol.EachLed, Leds = new[] { 0xFF0000, 0x00FF00 } }
        }, false, g305xRead.Clusters);
        Check(g305xPerLed.Skip(0xD0).Take(0x2D).SequenceEqual(g305xProfile.Skip(0xD0).Take(0x2D)),
            "a format 7 save that writes no light record (Each LED) leaves the flags at 0xFC as read");
        var superstrike = FakeMouse.Superstrike();
        var superstrikeRead = MouseProtocol.Read(superstrike);
        var superstrikeProfile = (byte[])superstrike.Sectors[0x0001].Clone();
        superstrikeProfile[MouseProtocol.AnalogButtonsAt] |= 0x03;
        MouseProtocol.WriteChecksum(superstrikeProfile);
        var superstrikeClicks = new[] { FakeHidpp.Hex("1C0814"), FakeHidpp.Hex("041700") };
        var superstrikeSaved = MouseProtocol.BuildWide(superstrikeProfile,
            new MouseSettings { Dpi = 800, Stage = 1, AnalogButtons = superstrikeClicks }, false, null, true);
        var superstrikeLeft = MouseProtocol.BuildWide(superstrikeProfile,
            new MouseSettings { Dpi = 800, Stage = 1, AnalogButtons = superstrikeClicks }, false);
        Check(superstrikeRead.AnalogLimits.SequenceEqual(new[] { 10, 5, 5 }) && superstrikeRead.SavesAnalogButtons
            && BitConverter.ToString(superstrikeRead.AnalogButtons[0]) == "0C-09-0C" && MouseProtocol.Valid(superstrikeSaved)
            && BitConverter.ToString(superstrikeSaved, MouseProtocol.AnalogButtonsAt, 6) == "1F-08-14-04-15-00"
            && superstrikeSaved.Take(0x26).SequenceEqual(superstrikeProfile.Take(0x26))
            && superstrikeSaved.Skip(0x2C).Take(0xFD - 0x2C).SequenceEqual(superstrikeProfile.Skip(0x2C).Take(0xFD - 0x2C))
            && superstrikeLeft.Take(0xFD).SequenceEqual(superstrikeProfile.Take(0xFD))
            && !new MouseProtocol.State { Onboard = true, Format = 7, SectorSize = 255, Sector = 1, AnalogButtons = superstrikeClicks }
                .SavesAnalogButtons,
            "a SUPERSTRIKE (format 8) reads 0x1B0C's limits and both clicks; a save writes their levels and rapid trigger's on bit at "
                + "0x26, bits 0 and 1 kept from the profile (and bit 1 of rapid trigger), nothing else; only when told to; format 7 "
                + "doesn't");
        var millisecondRateMouse = FakeMouse.ProX2();
        millisecondRateMouse.Info = "0104010501051000ff0a04";
        Check(MouseProtocol.Read(millisecondRateMouse).Rates.SequenceEqual(new[] { 125, 250, 500, 1000 })
            && MouseProtocol.Read(FakeMouse.ProX2()).Rates.Last() == 8000,
            "a mouse whose profile keeps the rate in ms (formats 2 to 5) isn't offered rates above 1000 Hz, even with 0x8061");
        var wideFactoryMouse = FakeMouse.ProX2();
        var wideFactory = wideFactoryMouse.Sectors[0x0101];
        wideFactory[4] = 0x20; wideFactory[5] = 0x03; wideFactory[6] = 0x20; wideFactory[7] = 0x03;
        wideFactory[0xFD] = 0; wideFactory[0xFE] = 0;
        var wideNamed = (byte[])wideFactoryMouse.Sectors[1].Clone();
        System.Text.Encoding.Unicode.GetBytes("Mine").CopyTo(wideNamed, 0xA0);
        MouseProtocol.WriteChecksum(wideNamed);
        wideFactoryMouse.Sectors[1] = wideNamed;
        var wideMouse = new HidppMouse();
        var wideState = wideMouse.Read(wideFactoryMouse);
        wideMouse.Restore(wideFactoryMouse, wideState, wideNamed, null);
        var wideRestored = wideFactoryMouse.Sectors[1];
        Func<int, byte, bool> factoryRefused = (offset, value) =>
        {
            var bad = (byte[])wideFactory.Clone();
            bad[offset] = value;
            try { MouseProtocol.Factory(bad, wideNamed, wideState); return false; }
            catch (RefusedException) { return true; }
        };
        var noFactory = FakeMouse.ProX2();
        noFactory.Info = "0107010500051000ff0a04";
        var noFactoryMouse = new HidppMouse();
        noFactoryMouse.Read(noFactory);
        Check(wideMouse.HasFactory && MouseProtocol.Valid(wideRestored) && wideRestored[4] == 0x20 && wideRestored[5] == 0x03
            && System.Text.Encoding.Unicode.GetString(wideRestored, 0xA0, 8) == "Mine"
            && wideRestored.Take(0xA0).SequenceEqual(wideFactory.Take(0xA0))
            && wideRestored.Skip(0xD0).Take(0xFD - 0xD0).SequenceEqual(wideFactory.Skip(0xD0).Take(0xFD - 0xD0))
            && wideFactoryMouse.Reloads == 1
            && factoryRefused(0, 0xFF) && factoryRefused(1, 0x07) && factoryRefused(2, 0x04) && factoryRefused(5, 0x7D) && !factoryRefused(2, 0x03)
            && !noFactoryMouse.HasFactory && new HidppMouse().HasFactory,
            "a format 7 factory restore copies the factory profile (which has no CRC) with the profile's name and a new CRC; it refuses "
                + "one whose rate bytes aren't 0x8061 indexes, whose default stage isn't one of its stages or whose stages are out of "
                + "the mouse's range, and isn't offered when the mouse has no factory profile");
        var g300Report = new FakeG300().Profiles[1];
        var g300 = G300Mouse.Decode(g300Report);
        Check(g300.SaveOnly && g300.Writable && g300.Stages.SequenceEqual(new[] { 1000, 2000, 2500, 2000 })
            && g300.Stage == 1 && g300.Dpi == 2000 && g300.Rate == 500 && g300.Light.Effect == 0x01 && g300.Light.Color == 0x0000FF
            && g300.Buttons.Length == 9 && g300.Buttons[5].SequenceEqual(FakeHidpp.Hex("80020106"))
            && g300.Buttons[8].SequenceEqual(FakeHidpp.Hex("90070000")) && new G300Mouse().DefaultStage(g300Report) == 1
            && G300Mouse.Build(g300Report, new MouseSettings
                {
                    Dpi = g300.Dpi, Stage = g300.Stage, Rate = g300.Rate, Light = g300.Light, Buttons = g300.Buttons
                }).SequenceEqual(g300Report)
            && G300Mouse.Entry(FakeHidpp.Hex("80010010")).SequenceEqual(FakeHidpp.Hex("050000"))
            && G300Mouse.Entry(FakeHidpp.Hex("900A0000")).SequenceEqual(FakeHidpp.Hex("0D0000"))
            && G300Mouse.Entry(FakeHidpp.Hex("80020106")).SequenceEqual(FakeHidpp.Hex("000106"))
            && G300Mouse.Entry(FakeHidpp.Hex("90010000")) == null
            && G300Mouse.ColorBits(new MouseLight { Color = 0xFFD000 }) == 3 && G300Mouse.ColorBits(new MouseLight { Color = 0x202020 }) == 7
            && G300Mouse.ColorBits(new MouseLight { Color = 0x7F0000, Bright = 40 }) == 1
            && G300Mouse.ColorBits(new MouseLight { Effect = 0x00 }) == 0
            && G300Mouse.Entry(FakeHidpp.Hex("90080000")).SequenceEqual(FakeHidpp.Hex("0D0000"))
            && G300Mouse.Binding(FakeHidpp.Hex("0D0000"), 0).SequenceEqual(FakeHidpp.Hex("90080000"))
            && g300.Effects.Select(effect => effect.Id).SequenceEqual(new byte[] { 0x00, 0x01 })
            && G300Mouse.Decode(FakeHidpp.Hex("F302000284060A40" + new string('0', 54))).Stage == 1,
            "G300: the profile report decodes (DPI × 250, the 0x80 default, rate codes, colour bits, buttons), builds back to the "
                + "same bytes, and maps bindings both ways");
        bool g300Refused = false;
        try { G300Mouse.Build(g300Report, new MouseSettings { Dpi = 2600, Stage = 0 }); }
        catch (RefusedException) { g300Refused = true; }
        var rightChanged = g300.Buttons.Select(binding => (byte[])binding.Clone()).ToArray();
        rightChanged[1] = FakeHidpp.Hex("80010008");
        bool rightRefused = false;
        try { G300Mouse.Build(g300Report, new MouseSettings { Dpi = g300.Dpi, Stage = g300.Stage, Buttons = rightChanged }); }
        catch (RefusedException) { rightRefused = true; }
        Check(rightRefused, "G300: a change to the right button is refused, not dropped");
        Check(g300Refused, "G300: a DPI it can't take is refused");
        var unreadLevel = (byte[])g300Report.Clone();
        // Byte 4 is level 2, the default: 0x80 alone reads as 0 DPI.
        unreadLevel[4] = 0x80;
        Check(G300Mouse.Build(unreadLevel, new MouseSettings { Dpi = 0, Stage = 1, Light = new MouseLight { Effect = 0x01, Color = 0xFF0000 } })[4]
                == 0x80,
            "G300: a level read outside 250 to 2500 DPI stays as it was when a save changes something else");
        bool otherProfileRefused = false;
        try { new G300Mouse().Save(new FakeG300 { Profile = 0 }, g300, g300Report, new MouseSettings { Dpi = g300.Dpi, Stage = g300.Stage }); }
        catch (RefusedException) { otherProfileRefused = true; }
        Check(otherProfileRefused, "G300: Save refuses when the mouse's profile button moved it off the profile shown");
        var g600Report = new FakeG600().Modes[2];
        var g600 = G600Mouse.Decode(g600Report);
        Check(g600.SaveOnly && g600.Writable && g600.Stages.SequenceEqual(new[] { 400, 1200, 2000, 3200 })
            && g600.Stage == 1 && g600.Dpi == 1200 && g600.Rate == 1000 && g600.Light.Effect == 0x0A && g600.Light.Color == 0x00FF00
            && g600.Light.Period == 4000 && g600.Buttons.Length == 20 && new G600Mouse().DefaultStage(g600Report) == 1
            && G600Mouse.Binding(FakeHidpp.Hex("070000"), 0).SequenceEqual(FakeHidpp.Hex("80010040"))
            && G600Mouse.Binding(FakeHidpp.Hex("140000"), 0).SequenceEqual(FakeHidpp.Hex("900A0000"))
            && G600Mouse.Binding(FakeHidpp.Hex("170000"), 0).SequenceEqual(FakeHidpp.Hex("900B0000"))
            && G600Mouse.Binding(FakeHidpp.Hex("000205"), 0).SequenceEqual(FakeHidpp.Hex("80020205"))
            && G600Mouse.Binding(FakeHidpp.Hex("000000"), 0).SequenceEqual(FakeHidpp.Hex("80000000"))
            && G600Mouse.Decode(new FakeG600().Modes[0]).Light.Effect == 0x03
            && G600Mouse.Decode(new byte[G600Mouse.ReportLength]).Light.Effect == 0x00,
            "a G600 mode report reads as DPI levels (the default one shown, counted from 1), rate, lighting (solid black is off) and its "
                + "20 buttons as HID++ bindings");
        CheckG600Saves(g600Report, g600);
        CheckGShift();
        Check(MouseProtocol.WideStages(FakeHidpp.Hex("03030100" + "9001900102" + "FFFF") .Concat(new byte[40]).ToArray(),
                new[] { 100, 32000 }).SequenceEqual(new[] { 400 })
            && MouseProtocol.WideStages(FakeHidpp.Hex("03030100" + "0A00000002").Concat(new byte[40]).ToArray(),
                new[] { 100, 32000 }).Length == 0,
            "DPI stages outside the mouse's range mean the profile isn't the layout we know");
        Check(new FoundDevice { Name = "G560 Gaming Speaker", Features = new[] { 0x8070, 0x8040 } }.IsG560
            && !new FoundDevice { Name = "G560 Gaming Speaker", Features = new[] { 0x8040 } }.IsG560,
            "the G560 needs its lighting feature");
        Check(new FoundDevice { Name = "Litra Beam LX", Features = new[] { 0x1990 } }.IsLight
            && new FoundDevice { Path = @"\?\hid#vid_046d&pid_c903&col02", Features = new[] { 0x1990 } }.IsLight
            && !new FoundDevice { Name = "Litra Beam LX" }.IsLight, "a Litra is found by its name or product id, with its light feature");
        Check(DeviceTable.For(new FoundDevice { Name = "888-000535", Index = 0xFF, Path = @"\?\hid#vid_046d&pid_0ad5&mi_02",
                    Features = new[] { 0x8071 } }).Screen == typeof(MicPage)
            && DeviceTable.For(new FoundDevice { Name = "Yeti GX", Index = 0xFF, Features = new[] { 0x8071, 0x8370 } }).Screen
                == typeof(MicPage)
            && !new FoundDevice { Name = "888-000535", Index = 0xFF, Features = new[] { 0x8071 } }.IsMicrophone,
            "the Yeti Orb is found by its USB id, the Yeti GX by its microphone settings");
        Check(MicProtocol.Level(-45, 50) == 0 && MicProtocol.Level(-15, 50) == 1 && MicProtocol.Level(-30, 50) == 0.5
            && MicProtocol.Level(-65, 100) == 0 && MicProtocol.Level(-30, 0) == 0,
            "a voice level is a 30 dB window, lower with more sensitivity");
        var voice = new MicLight { Effect = MicLight.VoiceMeter, Color = 0x0000FF, Loud = 0xFF0000 };
        Check(MicProtocol.Frame(voice, 0.5, 4).SequenceEqual(new[] { 0x0000FF, 0x5500AA, 0, 0 })
            && MicProtocol.Frame(voice, 0.625, 4)[2] == 0x55002A
            && MicProtocol.Frame(new MicLight { Effect = MicLight.VoiceColor, Color = 0x0000FF, Loud = 0xFF0000 }, 0.5, 2)
                .SequenceEqual(new[] { 0x800080, 0x800080 })
            && MicProtocol.Frame(new MicLight { Effect = MicLight.VoiceBrightness, Color = 0xFF8000 }, 0.5, 1)[0] == 0x804000,
            "voice frames: the meter lights clusters in turn from the quiet colour to the loud one");
        Check(BitConverter.ToString(MicProtocol.Parameters(0x0A, 0x102030, 1000)) == "10-20-30-03-E8-00-64-00-00-00"
            && BitConverter.ToString(MicProtocol.Parameters(0x03, 0, 8000)) == "00-00-00-00-00-1F-40-64-00-00",
            "a microphone's Breathe and Cycle as lumen sends them");
        var orb = FakeMicrophone.YetiOrb();
        var orbState = new MicState();
        orbState.Clusters = MicProtocol.Clusters(orb, out orbState.Locations);
        MicProtocol.SetEffect(orb, orbState, new MicLight { Effect = 0x01, Color = 0x102030 });
        Check(orb.Effects[0] != null && orb.Effects[1] != null && orb.Effects[2] == null && orb.Effects[3] == null,
            "a Yeti Orb's idle and in-use lights are set, its muted ones left alone");
        MicProtocol.SetColors(orb, orbState, new[] { 0x405060 }, null);
        Check(orb.Effects[0][2] == 0x10 && orb.Effects[1][2] == 0x40 && orbState.Lights == 1, "a voice effect shows on a Yeti Orb's in-use light only");
        var meter = new MicLight { Effect = MicLight.VoiceMeter };
        Check(meter.For(1).Effect == MicLight.VoiceColor && meter.For(4).Effect == MicLight.VoiceMeter, "a kept Voice meter runs as Voice color on one light");
        Check(new AnalogSettings { Actuation = 40, Distance = 40 }.Within(25).Distance == 15
            && new AnalogSettings { Actuation = 40, Distance = 40 }.Within(40).Distance == 20
            && new AnalogSettings { Actuation = 40, Distance = 40 }.Within(40).Actuation == 40, "Rapid Trigger's distance stays within G HUB's");
        Check(MicLight.FromText(new MicLight { Effect = MicLight.VoiceColor, Color = 0x123456 }.ToText()).Color == 0x123456
            && MicLight.FromText("101,123456,FF2020,5000,50").Effect == MicLight.VoiceColor && MicLight.FromText("1,2") == null,
            "a microphone's light is kept as text");
        Check(DeviceTable.For(new FoundDevice { Name = "MX Master 3", Kind = "mouse", Features = new[] { 0x2201, 0x8100 } })
                == DeviceTable.Other
            && DeviceTable.For(new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Features = new[] { 0x2201 } }).Screen
                == typeof(MousePage)
            && DeviceTable.For(new FoundDevice { Name = "M720 Triathlon", Kind = "mouse", Features = new[] { 0x8100, 0x1B04 } }) == null
            && DeviceTable.For(new FoundDevice
                {
                    Name = "K295 Silent Wireless Keyboard", BatteryGoodOrLowOnly = true, Features = new[] { 0x40A0, 0x1814 }
                }) == null,
            "a device that isn't a G device gets the other devices' screen only with a setting it can change, and one with media keys keeps the info page");
        {
            var original = new FoundDevice { Name = "Wireless Mouse MX Master", Kind = "mouse", Features = new[] { 0x1B04, 0x2110, 0x6501 } };
            var read = OtherDevice.Read(FakeOther.MxMaster(), original);
            Check(read.Set.ToText() == "shift:10,wheelmode:1,natural:1,button0052:0052,button0053:0053,button0056:0056,button00C3:00C3,button00C4:00C4"
                && read.ActionsOf(0x0053).SequenceEqual(new[] { 0x0050, 0x0051, 0x0053, 0x0056 })
                && OtherDevice.KeepSupported(OtherSettings.FromText("button0053:00C3,button0056:0050,button0050:0051"), read).ToText()
                    == "button0056:0050",
                "the first MX Master: its wheel mode, natural scrolling (0x6501 gesture 45) and the buttons it can remap within their groups");
            var remaps = OtherSettings.FromText("button0053:0056,button00C3:0052");
            remaps.Restore(OtherSettings.Remap + 0x00C3, OtherSettings.FromText("button00C3:00C3"));
            string restored = remaps.ToText();
            remaps.Forget(OtherSettings.Remap + 0x0053);
            Check(restored == "button0053:0056,button00C3:00C3" && remaps.ToText() == "button00C3:00C3",
                "a refused remap goes back and is forgotten alone, the other buttons' kept");
        }
        {
            var craft = new FoundDevice { Name = "Craft Advanced Keyboard", Kind = "keyboard", Features = new[] { 0x1814, 0x1982, 0x1C00 } };
            var read = OtherDevice.Read(FakeOther.Craft(), craft);
            Func<byte[], string> hex = bytes => BitConverter.ToString(bytes).Replace("-", " ");
            Check(read.Keys.Length == 17 && read.Keys[0] == 0x00C7 && read.KeysHost == 0
                && read.Levels == 16 && read.LevelNow == 9 && read.Set[OtherSettings.Level] < 0 && read.Set[OtherSettings.Light] == 1
                && hex(OtherDevice.KeyAction(read, 0x000A, Bindings.Key(3, 0x06))) == "00 0A 00 01 00 06 03 01"
                && hex(OtherDevice.KeyAction(read, 0x00E7, OtherDevice.KeyActions[1].Bytes)) == "00 E7 00 07 00 CD 00 01"
                && hex(OtherDevice.KeyAction(read, 0x00E7, OtherDevice.KeyActions[0].Bytes)) == "00 E7 00 00 00 00 00 00"
                && hex(OtherDevice.KeyBinding(FakeHidpp.Hex("000A000100060301"))) == "80 02 03 06"
                && hex(OtherDevice.KeyBinding(FakeHidpp.Hex("00E7000701920001"))) == "80 03 01 92"
                && hex(OtherDevice.KeyBinding(read.Assigned[0])) == "FF 00 00 00"
                && hex(OtherDevice.KeyBinding(FakeHidpp.Hex("000A000200030001"))) == "80 01 00 04"
                && hex(OtherDevice.KeyAction(read, 0x000A, FakeHidpp.Hex("80010004"))) == "00 0A 00 02 00 03 00 01",
                "the Craft: its backlight level read but not settable (0x1982 v0), its keys (0x1C00) read for this computer's Easy-Switch index, a binding stored as action, code and modifiers");
        }
        Check(OtherSettings.FromText("dpi:1600,shift:255,invert:1,level:3,bogus:2").ToText() == "dpi:1600,shift:255,invert:1,level:3"
            && OtherSettings.FromText("").ToText() == "", "other devices' settings read back as written, skipping what isn't known");
        {
            var mxMaster = new FoundDevice { Name = "MX Master 3S", Kind = "mouse", Features = new[] { 0x2110, 0x2121, 0x2201 } };
            var device = new FakeOther { RefuseDpi = true };
            var read = OtherDevice.Read(device, mxMaster);
            var want = read.Set.Clone();
            want.Merge(OtherDevice.KeepSupported(OtherSettings.FromText("dpi:1625,invert:1,shift:120,thumb:1,bright:30,level:2"), read));
            var refusedSettings = OtherDevice.Apply(device, read, want, read.Set);
            Check(want.ToText() == "dpi:1600,shift:10,invert:1,wheelmode:1" && refusedSettings.SequenceEqual(new[] { OtherSettings.Dpi })
                && device.Wheel == 0x04 && device.Shift == 10,
                "other devices: a setting the device lacks or out of range isn't sent, and a refused one doesn't stop the others");
        }
        {
            var mini = new FoundDevice { Name = "MX Mechanical Mini", Kind = "keyboard", Features = new[] { 0x1982, 0x40A3, 0x4521 } };
            var device = FakeOther.For(mini);
            var read = OtherDevice.Read(device, mini);
            var want = read.Set.Clone();
            want.Merge(OtherDevice.KeepSupported(OtherSettings.FromText("effect:6,saver:0,mediakeys:0,disabled:19"), read));
            var refusedSettings = OtherDevice.Apply(device, read, want, read.Set);
            int effectSent = device.Effect;
            device.Effect = 1;
            var unlisted = OtherDevice.Read(device, mini);
            Check(read.Set.ToText().Contains("effect:0,saver:1,mediakeys:1,disabled:0") && refusedSettings.Count == 0
                && effectSent == 6 && (device.Backlight[1] & 0x04) == 0 && (device.Backlight[1] >> 3 & 3) == 3 && device.MediaKeys == 0
                && device.DisabledKeys == 0x11 && unlisted.Set[OtherSettings.Effect] == 0xFF,
                "MX keyboards: the effect in fn 1 b2, battery saving as options bit 2, F1–F12 in 0x40A3 fn 1, the disabled keys the keyboard"
                + " can disable as 0x4521 fn 2's bits (no Num Lock on the Mini), and an effect not in the list read as FF");
        }
        {
            var mini = new FoundDevice { Name = "MX Mechanical Mini", Kind = "keyboard", Features = new[] { 0x1982, 0x1B04 } };
            var device = FakeOther.For(mini);
            int released = OtherDevice.ReleaseDiverted(device);
            var read = OtherDevice.Read(device, mini);
            // The keyboard's own keys set level 5 after the read; a fade delay changed on the screen keeps it.
            device.Backlight[5] = 5;
            var want = read.Set.Clone();
            want[OtherSettings.Away] = 120;
            OtherDevice.Apply(device, read, want, read.Set);
            Check(released == 3 && device.Reporting.All(flags => flags == 0) && device.Backlight[5] == 5,
                "0x1B04: the three diverted controls given back (fn 3 with the valid bit, the flag off), none diverted; in manual mode, a"
                + " backlight change keeps the level stored on the keyboard");
        }
        var lightState = new LightState
        {
            FrontOn = true, Lumen = 120, Kelvin = 5000,
            BackOn = false, BackLevel = 40, Colors = new[] { 1, 2, 3, 4, 5, 6, 0xFF0000 }
        };
        var lightCopy = new LightState();
        Check(lightCopy.ReadFront(lightState.FrontText()) && lightCopy.ReadBack(lightState.BackText())
            && lightCopy.FrontText() == lightState.FrontText() && lightCopy.BackText() == lightState.BackText()
            && !lightCopy.ReadBack("1,50,FFFFFF"), "the light's settings round-trip through text, with all seven zones");
        var breatheState = new LightState { Effect = LightState.Breathe, Period = 4000, Colors = Enumerable.Repeat(0xFF8000, 7).ToArray() };
        var waveState = new LightState { Effect = LightState.Wave, Period = 7000 };
        var waveCopy = new LightState();
        Check(LitraProtocol.Frame(breatheState, 0)[0] == 0 && LitraProtocol.Frame(breatheState, 2000)[3] == 0xFF8000
            && Math.Abs((LitraProtocol.Frame(breatheState, 1000)[6] >> 16) - 128) <= 1
            && LitraProtocol.Hue(0) == 0xFF0000 && LitraProtocol.Hue(1 / 3.0) == 0x00FF00 && LitraProtocol.Hue(-1 / 3.0) == 0x0000FF
            && LitraProtocol.Frame(waveState, 1000)[1] == LitraProtocol.Frame(waveState, 0)[0]
            && LitraProtocol.Frame(new LightState { Effect = LightState.Cycle, Period = 3000 }, 1000).All(channel => channel == 0x00FF00)
            && waveCopy.ReadBack(waveState.BackText()) && waveCopy.Effect == LightState.Wave && waveCopy.Period == 7000
            && !waveCopy.ReadBack("1,50,FFFFFF/FFFFFF/FFFFFF/FFFFFF/FFFFFF/FFFFFF/FFFFFF,9,5000"),
            "the light's breathe, cycle and wave frames, and its effect round-trips through text");
        var lightScreen = LitraProtocol.Screen("");
        Check(lightScreen.Zones.Count == 7 && LitraProtocol.Screen(lightScreen.ToText()).Zones[6].Area == lightScreen.Zones[6].Area
            && LitraProtocol.Screen(new ScreenSettings().ToText()).Zones.Count == 7,
            "the light's screen effect has seven areas and keeps them");
        var fakeLight = new FakeLight();
        var lumenRange = LitraProtocol.Lumens(fakeLight);
        var kelvinRange = LitraProtocol.Kelvins(fakeLight);
        LitraProtocol.Colors(fakeLight, new[] { 0x000000, 0xFF0000, 0x00FF00, 0x0000FF, 0x123456, 0xFFFFFF, 0x808080 }, false);
        Check(lumenRange.Min == 30 && lumenRange.Max == 400 && kelvinRange.Min == 2700 && kelvinRange.Max == 6500
            && kelvinRange.Step == 100 && kelvinRange.Snap(4049) == 4000
            && fakeLight.Colors[0] == 0x010101 && fakeLight.Colors[1] == 0xFF0101
            && fakeLight.Colors[6] == 0x808080 && fakeLight.Frames == 1,
            "the light reads its ranges, and sets its seven back zones in two messages and one frame");
        var breathe = new MouseLight { Effect = 0x0A, Color = 0x30D050, Period = 4800, Bright = 50 };
        var speakerScreen = ZoneLighting.Screen("");
        Check(speakerScreen.Zones.Count == 4 && ZoneLighting.Screen(speakerScreen.ToText()).Zones[3].Area == speakerScreen.Zones[3].Area
            && ZoneLighting.Screen(new ScreenSettings().ToText()).Zones.Count == 4,
            "the speakers' screen effect has one area per zone and keeps it");
        var speakerLights = ZoneLighting.FromText(ZoneLighting.ToText(new[] { breathe, null, new MouseLight(), breathe }), 4);
        var oneForAll = ZoneLighting.FromText("1,FF0000,5000,100", 4);
        Check(speakerLights != null && speakerLights[0].Same(breathe) && speakerLights[1] == null
            && speakerLights[2].Same(new MouseLight()) && speakerLights[3].Same(breathe)
            && oneForAll.All(light => light != null && light.Color == 0xFF0000)
            && ZoneLighting.FromText("7,FFFFFF,1000,100", 4) == null && ZoneLighting.FromText("", 4) == null,
            "speaker zone lighting round-trips through text, one light sets every zone, unknown effects are dropped");
        Check(new FoundDevice
            {
                Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Features = new[] { 0x8071, 0x8040, 0x8100 }
            }.IsG915
            && !new FoundDevice { Name = "G915 X LIGHTSPEED", Features = new[] { 0x8071, 0x8040, 0x8100 } }.IsG915
            && new FoundDevice { Name = "G915 WIRELESS RGB MECHANICAL GAMING KEYBOARD" }.ShortName == "G915"
            && new FoundDevice { Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard" }.ShortName == "G915 TKL",
            "the G915 is found, and the G915 X isn't");
        Check(new FoundDevice { Index = 0, Hidpp10 = true }.Slot == "" && new FoundDevice { Index = 0xFF }.Slot == ""
            && new FoundDevice { Index = 2 }.Slot == ", slot 2"
            && FoundDevice.LooksG("G9x Laser Mouse")
            && !new FoundDevice { Name = "G9x Laser Mouse", Kind = "mouse", Hidpp10 = true }.IsMouse,
            "an old HID++ 1.0 device has no slot and isn't taken for a HID++ 2.0 mouse");
        Check(G9xModel.G9x.Dpi(17) == 400 && G9xModel.G9x.Dpi(136) == 3200 && G9xModel.G9x.Dpi(242) == 5700
            && G9xModel.G9x.Dpi(9) == 200 && G9xModel.G9x.Dpi(85) == 2000
            && G9xModel.G9x.DpiToRaw(5700) == 242 && G9xModel.G9x.DpiToRaw(800) == 34, "G9x DPI matches what LGS shows");
        var g9xMouse = new FakeG9x();
        var g9xState = G9xRegisters.Read(g9xMouse, G9xModel.G9x);
        Check(g9xState.Dpi == 800 && g9xState.Stage == 1 && g9xState.Stages.SequenceEqual(new[] { 400, 800, 1600, 3200 })
            && g9xState.Rate == 500 && g9xState.Light.Effect == 0x01 && g9xState.Light.Color == 0xFF0000 && g9xState.Light.Bright == 100,
            "the G9x reads its DPI, stages, rate and colour");
        G9xRegisters.SetDpi(g9xMouse, 5700, G9xModel.G9x);
        G9xRegisters.SetRate(g9xMouse, 1000);
        G9xRegisters.SetLight(g9xMouse, new MouseLight { Effect = 0x01, Color = 0x0000FF, Bright = 50 });
        Check(g9xMouse.Registers[0x63].Take(6).SequenceEqual(FakeHidpp.Hex("F200F2008001")) && g9xMouse.Registers[0x64][0] == 1
            && g9xMouse.Registers[0x57].SequenceEqual(FakeHidpp.Hex("00007F")), "the G9x sets DPI, rate and colour through its registers");
        G9xRegisters.SetLight(g9xMouse, new MouseLight { Effect = 0x00 });
        Check(g9xMouse.Registers[0x57].SequenceEqual(new byte[3]) && G9xRegisters.Read(g9xMouse, G9xModel.G9x).Light.Effect == 0x00,
            "the G9x light turns off");
        Check(G9xRegisters.StagesOf(g9xMouse.Pages[3], G9xModel.G9x).SequenceEqual(new[] { 200, 800, 2000 })
            && new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c066&mi_01&col04" }.IsG9x
            && !new FoundDevice { Path = @"\\?\hid#vid_046d&pid_c066" }.IsG9x, "G9x profile 2 and detection");
        Check(FoundDevice.ModelText(FakeHidpp.Hex("0400000000000EB38940B4C35500")) == "USB C355, LIGHTSPEED 40B4, Bluetooth B389"
            && FoundDevice.ModelText(FakeHidpp.Hex("0300000000000C4079C0880000")) == "USB C088, LIGHTSPEED 4079"
            && FoundDevice.ModelText(FakeHidpp.Hex("02000000000005B35040660000"), "Unifying") == "Unifying 4066, Bluetooth B350"
            && FoundDevice.ModelText(FakeHidpp.Hex("01000000000003000000000ABA")) == "0ABA",
            "product IDs from 0x0003 as the G515, G Pro Wireless and PRO X Wireless answer");
        var g9xSaver = new FakeG9x();
        var g9xBefore = G9xRegisters.Read(g9xSaver, G9xModel.G9x);
        var g9xOtherPage = (byte[])g9xSaver.Pages[3].Clone();
        var g9xPage = G9xRegisters.Build(g9xSaver.Pages[2],
            new MouseSettings { Dpi = 1200, Stage = 2, Rate = 1000, Light = new MouseLight { Effect = 0x01, Color = 0x00FF00, Bright = 100 } },
            G9xModel.G9x);
        G9xRegisters.Store(g9xSaver, g9xBefore, g9xPage, g9xBefore.Profile);
        var g9xAfter = G9xRegisters.Read(g9xSaver, G9xModel.G9x);
        Check(g9xBefore.Writable && g9xSaver.Pages[2].SequenceEqual(g9xPage) && g9xAfter.ProfileOk
            && g9xAfter.Stages.SequenceEqual(new[] { 400, 800, 1200, 3200 })
            && g9xPage[16] == 0 && g9xPage[17] == 51 && g9xPage[18] == 0 && g9xPage[19] == 51 && g9xPage[0x23] == 2 && g9xPage[0x26] == 1
            && g9xPage.Take(3).SequenceEqual(FakeHidpp.Hex("00FF00"))
            && g9xSaver.Pages[3].SequenceEqual(g9xOtherPage)
            && g9xSaver.Writes.SequenceEqual(new[] { "erase 2:0", "copy 2:0", "copy 2:128" })
            && g9xSaver.Registers[0x0F][0] == 0x00 && g9xSaver.Registers[0x0F][1] == 0x00,
            "the G9x saves a profile page through RAM, erase and copy, and loads it again");
        // Every stage edited on the screen is saved, on each kind of profile; the others stay as read.
        var twoStages = MouseProtocol.Build(real,
            new MouseSettings { Dpi = 1200, Stage = 2, StageDpis = new[] { 400, 1000, 900, 3200, 6400 } }, 2);
        var wideStagesProfile = FakeMouse.ProX2().Sectors[0x0001];
        var wideTwoStages = MouseProtocol.BuildWide(wideStagesProfile,
            new MouseSettings { Dpi = 800, Stage = 1, StageDpis = new[] { 400, 800, 2000, 3200 } }, false);
        var g9xStagesPage = new FakeG9x().Pages[2];
        var g9xTwoStages = G9xRegisters.Build(g9xStagesPage,
            new MouseSettings { Dpi = 400, Stage = 0, StageDpis = new[] { 400, 800, 2000, 3200 } }, G9xModel.G9x);
        var g300TwoStages = G300Mouse.Build(g300Report, new MouseSettings
            {
                Dpi = 2000, Stage = 1, Rate = g300.Rate, Light = g300.Light, Buttons = g300.Buttons,
                StageDpis = new[] { 1000, 2000, 1500, 2000 }
            });
        bool g300StageRefused = false;
        try { G300Mouse.Build(g300Report, new MouseSettings { Dpi = 2000, Stage = 1, StageDpis = new[] { 1600, 2000, 2500, 2000 } }); }
        catch (RefusedException) { g300StageRefused = true; }
        Check(MouseProtocol.Valid(twoStages) && MouseProtocol.StagesOf(twoStages).SequenceEqual(new[] { 400, 1000, 1200, 3200, 6400 })
            && twoStages[1] == 2
            && MouseProtocol.Valid(wideTwoStages)
            && MouseProtocol.WideStagesOf(wideTwoStages).SequenceEqual(new[] { 400, 800, 2000, 3200 })
            && wideTwoStages.Take(4 + 5).SequenceEqual(wideStagesProfile.Take(4 + 5)) && wideTwoStages[2] == 1
            && G9xRegisters.StagesOf(g9xTwoStages, G9xModel.G9x).SequenceEqual(new[] { 400, 800, 2000, 3200 })
            && g9xTwoStages.Take(0x10).SequenceEqual(g9xStagesPage.Take(0x10))
            && G300Mouse.Decode(g300TwoStages).Stages.SequenceEqual(new[] { 1000, 2000, 1500, 2000 }) && g300StageRefused,
            "a save writes every stage edited (MouseSettings.StageDpis), the picked one with Dpi, on formats 2 to 5, 6 to 8, the G9x and "
                + "the G300 (which refuses a DPI off its 250 steps); the others stay as read");
        var stagesText = new MouseSettings { Dpi = 1000, Stage = 1, StageDpis = new[] { 400, 1000, 1600 } }.ToText();
        var stagesRead = MouseSettings.FromText(stagesText);
        var olderRead = MouseSettings.FromText("1200,10,30D050,3000,70,0");
        Check(stagesRead.StageDpis.SequenceEqual(new[] { 400, 1000, 1600 }) && stagesRead.Stage == 1 && stagesRead.Dpi == 1000
            && stagesText == "1000,1,FFFFFF,5000,100,0,,,400 1000 1600,1"
            && olderRead.StageDpis == null && olderRead.Stage == -1
            && new MouseSettings { Dpi = 1200 }.ToText() == "1200,1,FFFFFF,5000,100,0"
            && new MouseSettings { StageDpis = new[] { 0, 900 } }.StageDpi(0, 400) == 400
            && new MouseSettings { StageDpis = new[] { 0, 900 } }.StageDpi(1, 800) == 900,
            "a preset keeps every stage's DPI and the picked stage after the other fields; one without them reads as before and writes "
                + "the same text; a stage at 0 (not edited, as a save passes it) is the saved one");
        CheckDpiShift(superlightBefore, g300Report, g600Report);
        CheckKept();
        var g9xDirectory = G9xRegisters.Read(new FakeG9x(), G9xModel.G9x);
        g9xDirectory.Sector = 1;
        bool g9xRefused = false;
        try { G9xRegisters.Store(g9xSaver, g9xDirectory, g9xPage, null); } catch (RefusedException) { g9xRefused = true; }
        Check(g9xRefused && !g9xDirectory.Writable && g9xSaver.Writes.Count == 3, "the G9x never writes the directory page");
        var g9xCut = new FakeG9x();
        var g9xCutState = G9xRegisters.Read(g9xCut, G9xModel.G9x);
        var g9xKept = (byte[])g9xCut.Pages[2].Clone();
        g9xCut.FailSecondHalf = true;
        string g9xCutError = null;
        try
        {
            G9xRegisters.Store(g9xCut, g9xCutState,
                G9xRegisters.Build(g9xKept, new MouseSettings { Dpi = 1200, Stage = 2, Rate = 1000 }, G9xModel.G9x), g9xKept);
        }
        catch (System.IO.IOException ex) { g9xCutError = ex.Message; }
        Check(g9xCutError != null && g9xCutError.Contains("as it was is back")
            && g9xCut.Pages[2].SequenceEqual(g9xKept) && g9xCut.Registers[0x0F][0] == 0x00
            && g9xCut.Writes.SequenceEqual(new[] { "erase 2:0", "copy 2:0", "erase 2:0", "copy 2:0", "copy 2:128" }),
            "a G9x save cut off after the erase puts the page back as it was and loads it, instead of leaving the mouse on its factory profile");
        var g9xProfiles = new FakeG9x();
        var g9xRead = G9xRegisters.Read(g9xProfiles, G9xModel.G9x);
        Check(g9xRead.Profiles.SequenceEqual(new[] { 2, 3, 4 }) && g9xRead.ProfileName(3) == "P2" && g9xRead.Buttons.Length == 13
            && Bindings.Describe(g9xRead.Buttons[3]) == "Back" && Bindings.Describe(g9xRead.Buttons[6]) == "Scroll left"
            && Bindings.Describe(g9xRead.Buttons[9]) == "DPI down" && Bindings.Describe(g9xRead.Buttons[5]) == "Disabled",
            "the G9x lists its directory's profiles as P1 to P3 and reads its buttons");
        G9xRegisters.Run(g9xProfiles, g9xRead, 4);
        var g9xOnThird = G9xRegisters.Read(g9xProfiles, G9xModel.G9x);
        Check(g9xProfiles.Registers[0x0F].SequenceEqual(new byte[] { 0x00, 0x02, 0x00 }) && g9xOnThird.Sector == 4
            && Bindings.Describe(g9xOnThird.Buttons[3]) == "Macro" && g9xOnThird.ProfileName(4) == "P3",
            "the G9x runs a profile by its place in the directory");
        // The mouse's own button moved it to P1 since P3 was read: the save is refused, and nothing is written.
        g9xProfiles.Registers[0x0F] = new byte[3];
        bool g9xMoved = false;
        try { new G9xMouse(G9xModel.G9x).Save(g9xProfiles, g9xOnThird, g9xProfiles.Pages[4], new MouseSettings { Dpi = 800, Stage = 1 }); }
        catch (RefusedException) { g9xMoved = true; }
        var g9xFactoryListed = new FakeG9x();
        g9xFactoryListed.Pages[1] = FakeG9x.Page("020001110003");
        Check(g9xMoved && g9xProfiles.Writes.Count == 0 && G9xRegisters.Read(g9xFactoryListed, G9xModel.G9x).Profiles.Length == 0
            && Bindings.Describe(FakeHidpp.Hex("A684E900")) == "Other action",
            "a G9x save is refused when the mouse left the profile shown, and a directory listing a page G-Lite can't write shows no profiles");
        // Every button entry the references give turns into a binding and back, unchanged.
        var g9xFound = new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c066&mi_01&col04" };
        var g9xEntries = new[] { "810100", "818000", "820229", "830100", "830200", "830400", "830800", "830500", "831000", "832000",
            "831100", "830900", "832100", "834001", "84CD00", "8F0000", "070900", "016600", "810000" };
        Check(g9xEntries.All(hex =>
            {
                var bytes = FakeHidpp.Hex(hex);
                var entry = G9xRegisters.ButtonEntry(G9xRegisters.Binding(bytes, 0));
                return entry != null && entry.SequenceEqual(bytes);
            })
            && G9xRegisters.Binding(FakeHidpp.Hex("818000"), 0).SequenceEqual(FakeHidpp.Hex("80010080"))
            && G9xRegisters.Binding(FakeHidpp.Hex("830400"), 0).SequenceEqual(FakeHidpp.Hex("90030000"))
            && G9xRegisters.ButtonEntry(FakeHidpp.Hex("900B0000")) == null && G9xRegisters.ButtonEntry(FakeHidpp.Hex("800300CD")) == null
            && Bindings.Names(g9xFound, 13)[8] == "DPI up" && Bindings.Order(g9xFound, 13)
                .SequenceEqual(new[] { 0, 1, 2, 6, 7, 8, 9, 4, 3 }),
            "G9x buttons turn into bindings and back, refuse what the G9x hasn't, and are named and ordered");
        var g9xOffered = new G9xMouse(G9xModel.G9x).Actions.Select(action => action.Name).ToArray();
        var g300Offered = new G300Mouse().Actions.Select(action => action.Name).ToArray();
        Check(g9xOffered.Contains("DPI cycle") && g9xOffered.Contains("Cycle profile") && g9xOffered.Contains("Task Manager")
            && !g9xOffered.Contains("DPI Shift") && !g9xOffered.Contains("G-Shift") && !g9xOffered.Contains("Battery level")
            && !g9xOffered.Contains("Play or pause")
            && g300Offered.Contains("DPI Shift") && !g300Offered.Contains("Scroll left") && !g300Offered.Contains("Mute")
            && new HidppMouse().Actions.Length == Bindings.MouseActions.Length,
            "the Bindings view offers only what the mouse's profile can hold: fewer on the G9x and G300");
        Check(FoundDevice.FirmwareText(new byte[] { 0x00, 0x55, 0x31, 0x00, 0x12, 0x01, 0x00, 0x05 }) == "U1 12.01, build 0005"
            && FoundDevice.FirmwareText(new byte[] { 0x00, 0x4D, 0x50, 0x4D, 0x17, 0x00, 0x00, 0x08 }) == "MPM 17.00, build 0008",
            "a zero byte in the firmware name doesn't end the report");
        Check(new FoundDevice { Name = "G510 Gaming Keyboard" }.ShortName == "G510" && FoundDevice.LooksG("G510 Gaming Keyboard"),
            "the G510 gets a short name and counts as a G device");
        var g510 = new FoundDevice
        {
            Name = "G510s Gaming Keyboard", Kind = "keyboard", Link = "USB",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c22d&mi_01&col02"
        };
        Check(g510.IsG510 && DeviceTable.For(g510).Screen == typeof(G510Page)
            && !new FoundDevice { Name = "G510s Gaming Keyboard", PlainHid = true, Path = g510.Path }.IsG510
            && G510Lighting.Frame(new G510Settings { Color = 0xFF2020, Bright = 50 }, 0) == 0x7F1010
            && G510Lighting.Frame(new G510Settings { On = false }, 0) == 0
            && G510Lighting.Frame(new G510Settings { Effect = G510Settings.Breathe, Period = 2000 }, 1000) == 0xFFFFFF
            && G510Lighting.Frame(new G510Settings { Effect = G510Settings.Breathe, Period = 2000 }, 0) == 0
            && G510Lighting.Frame(new G510Settings { Effect = G510Settings.Cycle }, 0) == 0xFF0000
            && G510Settings.FromText(new G510Settings { Color = 0x3080FF, Bright = 40, On = false }.ToText())
                .Same(new G510Settings { Color = 0x3080FF, Bright = 40, On = false })
            && G510Settings.FromText(new G510Settings { Effect = G510Settings.Cycle, Period = 3000 }.ToText())
                .Same(new G510Settings { Effect = G510Settings.Cycle, Period = 3000 })
            && G510Settings.FromText("1,FF0000,100").Effect == G510Settings.Static,
            "the G510 gets its screen only when its vendor collection was found, and its backlight is the colour scaled by brightness");
        var g510Keys = G510Keys.FromText("80020105 800300E9 nonsense", 18);
        var g510Switch = new FakeG510 { GameMode = true };
        Check(g510Keys.Length == 18 && G510Keys.ToText(g510Keys).StartsWith("80020105 800300E9 80000000 ")
            && G510Keys.FromText(G510Keys.ToText(g510Keys), 18).Zip(g510Keys, (x, y) => x.SequenceEqual(y)).All(same => same)
            && G510Keys.GameMode(g510Switch, G510Model.G510) && !G510Keys.GameMode(new FakeG510(), G510Model.G510)
            && G510Keys.LitBank(g510Switch, G510Model.G510, 2) == 0 && LightsM3(g510Switch)
            && KeyLayout.Load("g510.json").KeyIds().Count(id => id >= 0) == 18 + 104,
            "the G510's G key bindings read back from their text, unbound keys as Disabled; its Game mode switch is bit 2 of byte 3 of "
                + "input report 03; M1 to M3 light as 80, 40 and 20 in feature 04; its picture lights the 18 G keys and the 104 others");
        var g19 = new FoundDevice
        {
            Name = "G19 Gaming Keyboard", Kind = "keyboard", Link = "USB",
            PlainHid = true, HasVendorCollection = true, Path = @"\\?\hid#vid_046d&pid_c229&mi_01&col02"
        };
        var g19Keyboard = FakeG510.G19();
        G510Keys.LightBank(g19Keyboard, G510Model.G19, 2);
        G510Lighting.Set(g19Keyboard, G510Model.G19, 0x3080FF);
        Check(g19.IsG19 && !g510.IsG19 && DeviceTable.For(g19).Screen == typeof(G510Page) && G510Model.For(g19) == G510Model.G19
            && G510Model.For(g510) == G510Model.G510
            && g19Keyboard.Features[0x05].SequenceEqual(new byte[] { 0x05, 0x20 }) && G510Keys.LitBank(g19Keyboard, G510Model.G19, 0) == 2
            && g19Keyboard.Features[0x07].SequenceEqual(new byte[] { 0x07, 0x30, 0x80, 0xFF })
            && G510Lighting.Read(g19Keyboard, G510Model.G19) == 0x3080FF
            && G510Keys.FromText("", G510Model.G19.GKeys).Length == 12 && G510Model.G19.Names.Last() == "G12"
            && KeyLayout.Load("g19.json").KeyIds().Count(id => id >= 0) == 12 + 104,
            "the G19 gets the G510's screen, with its colour in feature 07 and its M keys lit in 05 (M3 as 20); 12 G keys, all lit in "
                + "its picture with the 104 others");
        CheckG710();
        CheckWheel();
        var keyBTap = Macros.Taps(new[] { new byte[] { 0x00, 0x05 } });
        var presetButtons = new[] { new byte[] { 0x80, 0x01, 0x00, 0x01 }, new byte[] { 0x00, 0x06, 0x00, 0x00 }, keyBTap };
        Func<byte[], byte[]> presetSteps = binding => Macros.IsNew(binding) ? Macros.NewBody(binding)
            : Macros.IsMacro(binding) ? Hex("430004FF") : null;
        var macroPreset = new MouseSettings { Dpi = 1000, Buttons = presetButtons }.ToText(presetSteps, null);
        var savedUnder = new MouseSettings { Dpi = 1000, Buttons = presetButtons }.ToText(presetSteps, new[] { presetButtons[0], presetButtons[1], new byte[] { 0x80, 0x01, 0x00, 0x04 } });
        var macroPresetRead = MouseSettings.FromText(macroPreset);
        Check(macroPreset == "1000,1,FFFFFF,5000,100,0,800100010006000000000000,,,,,,1:430004FF 2:" + Macros.Key(Macros.NewBody(keyBTap))
            && macroPresetRead.MacroSteps.Count == 2 && macroPresetRead.MacroSteps[1].SequenceEqual(Hex("430004FF"))
            && macroPresetRead.MacroSteps[2].SequenceEqual(Macros.NewBody(keyBTap)) && macroPresetRead.Buttons.Length == 3
            && savedUnder.StartsWith("1000,1,FFFFFF,5000,100,0,800100010006000080010004,")
            && MouseSettings.FromText("1000,1,FFFFFF,5000,100,0,80010001").MacroSteps == null,
            "a preset keeps each macro button's steps by slot, a new macro's slot the saved binding in the buttons, else 00000000; older presets have none");
        var eachLed = new MouseLight { Effect = MouseProtocol.EachLed, Color = 0xFF2020, Bright = 50, Leds = new[] { 0xFF2020, 0x3080FF, 0x30D050 } };
        var eachPreset = new MouseSettings { Dpi = 1600, Rate = 1000, Light = eachLed }.ToText();
        Check(MouseLight.FromText(eachLed.ToText()).Same(eachLed) && !MouseLight.FromText("240,FF2020,5000,50,FF2020 3080FF 000000").Same(eachLed)
            && MouseSettings.FromText(eachPreset).Light.Same(eachLed) && MouseSettings.FromText(eachPreset).Buttons == null
            && MouseLight.FromText("1,FF2020,5000,50").Leds == null && new MouseLight().ToText() == "1,FFFFFF,5000,100"
            && MouseProtocol.RgbIndex(0x03, new byte[] { 0x00, 0x01, 0x15 }) == 2 && MouseProtocol.RgbIndex(MouseProtocol.EachLed, new byte[] { 0x00, 0x01 }) == 1,
            "a mouse light with a colour per LED reads back from its text and from a preset without buttons; older text has none; "
                + "Cycle falls back to 0x8071's smooth cycle and Each LED runs on Static");
        var startupMouse = new FakeMouse { Rgb = true };
        var startupFound = new FoundDevice { Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse", Features = new[] { 0x2201, 0x8071, 0x8100 } };
        var startupColors = (byte[])startupMouse.StartupColors.Clone();
        var startupWas = StartupEffect.Read(startupMouse, startupFound);
        StartupEffect.Set(startupMouse, startupFound, StartupEffect.Effect, false);
        StartupEffect.Set(startupMouse, startupFound, StartupEffect.Demo, false);
        var startupNow = StartupEffect.Read(startupMouse, startupFound);
        Check(startupWas.Count == 2 && startupWas[StartupEffect.Effect] == true && startupWas[StartupEffect.Demo] == true
            && startupNow[StartupEffect.Effect] == false && startupNow[StartupEffect.Demo] == false
            && startupMouse.StartupState == 2 && startupMouse.DemoState == 2 && startupMouse.StartupColors.SequenceEqual(startupColors)
            && StartupEffect.Read(new FakeMouse(), new FoundDevice { Kind = "mouse", Features = new[] { 0x2201, 0x8070 } }).Count == 0
            && Report.IsRead(0x8071, 3, new byte[] { 0x00, 0x00, 0x01 }) && !Report.IsRead(0x8071, 3, new byte[] { 0x01, 0x00, 0x01, 0x02 })
            && Report.IsRead(0x8070, 4, new byte[] { 0x00, 0x01 }) && !Report.IsRead(0x8070, 5, new byte[] { 0x00, 0x01, 0x02 }),
            "the startup effect and demo at startup: 0x8071 fn 3 sets 2 (off) and sends the colours back as read; a device that advertises "
                + "neither has none; "
                + "the report reads it (0x8070 fn 4, 0x8071 fn 3 with 00) and never sets it");
        var lightsyncMouse = FakeMouse.G203Lightsync();
        var lightsyncFound = new FoundDevice { Key = "selftest|g203", Name = "G203 LIGHTSYNC Gaming Mouse", Kind = "mouse",
            Features = new[] { 0x2201, 0x8071, 0x8100 } };
        var lightsyncWas = StartupEffect.Read(lightsyncMouse, lightsyncFound);
        bool readFailureFails = false;
        try { StartupEffect.Set(lightsyncMouse, lightsyncFound, StartupEffect.Effect, false); }
        catch (HidppError) { readFailureFails = true; }
        bool untouched = lightsyncMouse.StartupState == 1;
        StartupEffect.Set(lightsyncMouse, lightsyncFound, StartupEffect.Effect, false, false);
        Check(readFailureFails && untouched && lightsyncWas.Count == 1 && lightsyncWas.ContainsKey(StartupEffect.Effect) && lightsyncWas[StartupEffect.Effect] == null
            && StartupEffect.Shown(lightsyncWas, StartupEffect.Effect, lightsyncFound)
            && lightsyncMouse.StartupState == 2 && lightsyncMouse.StartupColors.All(value => value == 0),
            "a G203 LIGHTSYNC: the startup effect it won't read shows, as on, and is set with zero colours, as g203-led does; "
                + "its demo (0x0002) isn't the demo at startup; a setting read at load whose read fails at the set isn't written");
        var lightsyncProfile = FakeMouse.G203Lightsync().Sectors[0x0001];
        var rgbClusters = new List<byte[]> { new byte[] { 0x00, 0x01, 0x03, 0x0A }, new byte[] { 0x00, 0x01 } };
        var smoothClusters = new List<byte[]> { new byte[] { 0x00, 0x01, 0x15 } };
        Func<byte[], int, string> recordAt = (profile, at) => BitConverter.ToString(profile, at, 11).Replace("-", "");
        var breatheSaved = MouseProtocol.Build(lightsyncProfile, new MouseSettings
        {
            Dpi = 3200, Stage = 4, Light = new MouseLight { Effect = 0x0A, Color = 0xFF2020, Period = 5000, Bright = 50 }
        }, 0, rgbClusters);
        var cycleSaved = MouseProtocol.Build(lightsyncProfile, new MouseSettings
        {
            Dpi = 3200, Stage = 4, Light = new MouseLight { Effect = 0x03, Period = 8000, Bright = 80 }
        }, 0, rgbClusters);
        var smoothSaved = MouseProtocol.Build(lightsyncProfile, new MouseSettings
        {
            Dpi = 3200, Stage = 4, Light = new MouseLight { Effect = 0x03, Period = 8000, Bright = 80 }
        }, 0, smoothClusters);
        var eachSaved = MouseProtocol.Build(lightsyncProfile, new MouseSettings
        {
            Dpi = 3200, Stage = 4, Light = new MouseLight { Effect = MouseProtocol.EachLed, Leds = new[] { 0xFF0000, 0x00FF00, 0x0000FF, 0xFFFFFF } }
        }, 0, rgbClusters);
        var savedCycle = MouseProtocol.DecodeRgb(smoothSaved.Skip(0xD0).Take(11).ToArray());
        Check(MouseProtocol.Valid(lightsyncProfile)
            && recordAt(breatheSaved, 0xD0) == "0AFF2020138800320000" + "00" && recordAt(breatheSaved, 0xE6) == "0AFF2020138800190000" + "00"
            && recordAt(breatheSaved, 0xDB) == recordAt(lightsyncProfile, 0xDB) && recordAt(breatheSaved, 0xF1) == recordAt(lightsyncProfile, 0xF1)
            && recordAt(cycleSaved, 0xD0) == "030000000000" + "1F4050" + "0000" && recordAt(cycleSaved, 0xE6) == "030000000000" + "1F4028" + "0000"
            && MouseProtocol.Valid(breatheSaved) && MouseProtocol.Valid(cycleSaved)
            && breatheSaved.Take(0xD0).SequenceEqual(lightsyncProfile.Take(0xD0))
            && recordAt(smoothSaved, 0xD0) == "1500FF000000001F4050" + "00" && recordAt(smoothSaved, 0xE6) == "1500FF000000001F4028" + "00"
            && savedCycle != null && savedCycle.Effect == 0x03 && savedCycle.Period == 8000 && savedCycle.Bright == 80
            && MouseProtocol.DecodeRgb(breatheSaved.Skip(0xD0).Take(11).ToArray()).Same(
                new MouseLight { Effect = 0x0A, Color = 0xFF2020, Period = 5000, Bright = 50 })
            && eachSaved.Skip(0xD0).Take(44).SequenceEqual(lightsyncProfile.Skip(0xD0).Take(44))
            && MouseProtocol.DecodeRgb(FakeMouse.G203Lightsync().Sectors[0x0101].Skip(0xD0).Take(11).ToArray()) == null
            && MouseProtocol.DecodeRgb(lightsyncProfile.Skip(0xD0).Take(11).ToArray()).Effect == 0x00,
            "format 4 on a 0x8071 mouse: the light goes in its cluster's record at 0xD0 and a half-intensity copy at 0xE6 (OMM), a "
                + "cluster without the effect keeps its records, the smooth cycle reads back, Each LED isn't saved; the G203 LIGHTSYNC's "
                + "profile reads Off, its factory colour wave as unknown");
        int g19Keys, g19Banks, g510KeysDown, g510Banks, otherKeys, otherBanks;
        Check(G510Model.G19.Decode(new byte[] { 0x02, 0x01, 0x18, 0x40 }, 4, out g19Keys, out g19Banks) && g19Keys == 0x801 && g19Banks == 1
            && G510Model.G510.Decode(new byte[] { 0x03, 0x01, 0x00, 0x22, 0x00 }, 5, out g510KeysDown, out g510Banks)
            && g510KeysDown == (1 | 1 << 17) && g510Banks == 2
            && !G510Model.G19.Decode(new byte[] { 0x03, 0x01, 0x00, 0x22 }, 4, out otherKeys, out otherBanks)
            && BindingInput.Acts(Hex("800300CD")) && BindingInput.Acts(Hex("80020329")) && BindingInput.Acts(Bindings.Key(0, 0x04))
            && BindingInput.Acts(Hex("80010010")) && !BindingInput.Acts(Hex("80000000")) && !BindingInput.Acts(Hex("90030000"))
            && Bindings.Find(G510Model.G19.Actions, G510Keys.Unbound) >= 0
            && G510Model.G19.Actions[Bindings.Find(G510Model.G19.Actions, G510Keys.Unbound)].Name == "Default"
            && G510Model.G19.Actions[Bindings.Find(G510Model.G19.Actions, G510Keys.Disabled)].Name == "Disabled"
            && G510Model.G510.Actions[Bindings.Find(G510Model.G510.Actions, G510Keys.Unbound)].Name == "Disabled"
            && Bindings.Describe(G510Keys.Disabled) == "Disabled" && G510Keys.ToText(G510Keys.FromText("90000000", 12)).StartsWith("90000000 ")
            && G510Model.G19.Handles(G510Keys.Disabled) && !G510Model.G19.Handles(G510Keys.Unbound)
            && !G510Model.G510.Handles(G510Keys.Disabled) && G510Model.G510.Handles(Hex("800300CD")),
            "the G keys' reports: the G19's 02 with G1, G12 and M1 down, the G510's 03 with G1, G18 and M2; G-Lite sends media keys, "
                + "keystrokes and clicks, not Disabled or the mouse's specials; the G19's unbound keys are Default (their F key), its Disabled (90 00) is kept apart and "
                + "taken by G-Lite to swallow the F key");
        var g500s = FakeG9x.G500s();
        var g500sState = G9xRegisters.Read(g500s, G9xModel.G500s);
        G9xRegisters.SetDpi(g500s, 8200, G9xModel.G500s);
        var g500sPage = G9xRegisters.Build(g500s.Pages[2],
            new MouseSettings { Dpi = 6400, Stage = 3, Rate = 1000, Light = new MouseLight { Effect = 0x01, Color = 0x00FF00, Bright = 100 } },
            G9xModel.G500s);
        G9xRegisters.Store(g500s, g500sState, g500sPage, g500sState.Profile);
        var g500sAfter = G9xRegisters.Read(g500s, G9xModel.G500s);
        Check(g500sState.Dpi == 800 && g500sState.Light == null
            && g500sState.Stages.SequenceEqual(new[] { 400, 800, 1600, 3200 }) && g500sState.Dpis.Last() == 8200
            && g500s.Registers[0x63][0] == 164 && g500sAfter.Stages.SequenceEqual(new[] { 400, 800, 1600, 6400 })
            && g500s.Pages[2][0x23] == 3 && g500s.Pages[2].Take(3).All(value => value == 0)
            && new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c24e&mi_01&col04" }.G500Model == G9xModel.G500s
            && new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c068" }.IsG500,
            "the G500s reads and saves its DPI in units of 50 up to 8200, and has no colour light to read or save");
        var g5Mouse = FakeG9x.Short(0x82);
        var g5State = G5Mouse.G5().Read(g5Mouse);
        G5Mouse.G5().SendDpi(g5Mouse, g5State, new MouseSettings { Dpi = 2000 }, null);
        bool g5Refused = false, g5LightRefused = false;
        try { G5Mouse.G5().SendDpi(g5Mouse, g5State, new MouseSettings { Dpi = 1000 }, null); }
        catch (RefusedException) { g5Refused = true; }
        try { G5Mouse.G5().SetLight(g5Mouse, g5State, new MouseLight { Effect = 0x01, Color = 0xFF0000 }); }
        catch (RefusedException) { g5LightRefused = true; }
        Check(g5State.Dpi == 1600 && g5State.Rate == 500 && !g5State.Writable && g5State.Light == null && !g5State.HasLight
            && g5Mouse.Registers[0x63][0] == 0x83 && g5Refused && g5LightRefused
            && new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c049&mi_00" }.IsG5,
            "the G5 reads and sets its DPI as 0x80 + an index into its list, and has no light");
        // The G9, from a real one's report: DPI codes 0x80 + dpi / 200, its 56-byte profile, the G9x's directory and save.
        var g9Mouse = FakeG9x.G9();
        var g9State = G9xRegisters.Read(g9Mouse, G9xModel.G9);
        var g9Found = new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c048&mi_00" };
        Check(g9State.Dpi == 1200 && g9State.Rate == 1000 && g9State.Dpis.Length == 16 && g9State.Dpis.Last() == 3200
            && g9State.Stages.SequenceEqual(new[] { 1200, 1600, 2000 }) && g9State.Stage == 0 && g9State.Writable
            && g9State.Sector == 3 && g9State.Profiles.SequenceEqual(new[] { 2, 3, 4 }) && g9State.Buttons.Length == 10
            && g9State.Buttons[3].SequenceEqual(FakeHidpp.Hex("00070000")) && g9State.Buttons[6].SequenceEqual(FakeHidpp.Hex("80010040"))
            && g9State.Light.Color == 0x00FF00
            && G9xRegisters.StagesOf(g9Mouse.Pages[2], G9xModel.G9).SequenceEqual(new[] { 400, 800, 1600 })
            && G9xModel.G9.DpiToRaw(200) == 0x81 && G9xModel.G9.DpiToRaw(3200) == 0x90 && G9xModel.G9.Dpi(0x80) == 0
            && G9xRegisters.Describe(g9Mouse.Pages[4], G9xModel.G9) == "800 DPI, 500 Hz"
            && g9Found.IsG9 && !g9Found.LightIsLiveOnly
            && Bindings.Order(g9Found, 10).Select(i => Bindings.Names(g9Found, 10)[i]).SequenceEqual(new[]
                { "Left button", "Right button", "Wheel click", "Wheel tilt left", "Wheel tilt right", "DPI up", "DPI down",
                  "Thumb, front", "Thumb, back" }),
            "the G9 reads its DPI (0x80 + dpi / 200), rate, colour, stages, buttons and profiles as a real one's report has them");
        G9xRegisters.SetDpi(g9Mouse, 3200, G9xModel.G9);
        var g9Before = (byte[])g9Mouse.Pages[3].Clone();
        var g9Other = (byte[])g9Mouse.Pages[2].Clone();
        var g9Buttons = (byte[][])g9State.Buttons.Clone();
        g9Buttons[9] = FakeHidpp.Hex("90050000");
        var g9Page = G9xRegisters.Build(g9Before, new MouseSettings
        {
            Dpi = 3200, Stage = 2, Rate = 500, Buttons = g9Buttons, Light = new MouseLight { Effect = 0x01, Color = 0xFF0000, Bright = 100 }
        }, G9xModel.G9);
        new G9xMouse(G9xModel.G9).Save(g9Mouse, g9State, g9Before, new MouseSettings
        {
            Dpi = 3200, Stage = 2, Rate = 500, Buttons = g9Buttons, Light = new MouseLight { Effect = 0x01, Color = 0xFF0000, Bright = 100 }
        });
        var g9Changed = Enumerable.Range(0, 510).Where(offset => g9Page[offset] != g9Before[offset]).ToArray();
        Check(g9Mouse.Registers[0x63][0] == 0x90 && g9Mouse.Pages[3].SequenceEqual(g9Page) && MouseProtocol.Valid(g9Page)
            && g9Changed.SequenceEqual(new[] { 0, 1, 10, 19, 22, 51 })
            && g9Page[10] == 0x90 && g9Page[19] == 2 && g9Page[22] == 2 && g9Page[51] == 0x05 && g9Page.Take(3).SequenceEqual(FakeHidpp.Hex("FF0000"))
            && g9Mouse.Pages[2].SequenceEqual(g9Other) && g9Mouse.Writes.SequenceEqual(new[] { "erase 3:0", "copy 3:0", "copy 3:128" })
            && g9Mouse.Registers[0x0F][0] == 0x00 && g9Mouse.Registers[0x0F][1] == 0x01,
            "the G9 sets DPI through short 0x63 and saves its page: the mode's code, the default mode, the interval, the colour and a "
            + "changed button, its LED bytes and the rest as read");
        G9xRegisters.Run(g9Mouse, g9State, 4);
        var g9OnThird = G9xRegisters.Read(g9Mouse, G9xModel.G9);
        Check(g9Mouse.Registers[0x0F][1] == 0x02 && g9OnThird.Sector == 4 && g9OnThird.Stages.SequenceEqual(new[] { 400, 800, 1600 }),
            "the G9 runs a profile by its place in the directory");
        // The G9's macros, from a real one's page 7 (LGS's): read as macro format 1's steps, and a new one placed in a free page.
        var g9MacroMouse = FakeG9x.G9();
        var g9MacroState = G9xRegisters.Read(g9MacroMouse, G9xModel.G9);
        byte[] g9Zoom;
        g9MacroState.Macros.TryGetValue("00070A00", out g9Zoom);
        Check(g9MacroMouse.Pages[7].Skip(510).SequenceEqual(FakeHidpp.Hex("F45C")) && g9MacroState.SavesMacros && !g9MacroState.MacrosExperimental && G9xRegisters.Read(new FakeG9x(), G9xModel.G9x).MacrosExperimental
            && g9MacroState.Macros.Count == 2
            && g9MacroState.Macros["00070000"].SequenceEqual(Hex("43013101440131FF"))
            && g9MacroState.Macros["00070500"].SequenceEqual(Hex("43013401440134FF")) && g9Zoom == null
            && G9xMacros.Body(G9xMacros.Steps(g9MacroMouse.Pages[7], 20)).SequenceEqual(Hex("430100" + "20FF" + "400094" + "400008" + "02" + "440100" + "FF"))
            && G9xMacros.FromBody(Hex("43013101440131FF")).SequenceEqual(Hex("220120310121312301FF"))
            && G9xMacros.FromBody(Hex("4500E24600E2" + "410001" + "420001" + "400032" + "FF")).SequenceEqual(Hex("4200E2" + "400100" + "410100" + "430032" + "FF"))
            && G9xMacros.FromBody(Hex("2101FF")) == null && G9xMacros.FromBody(Hex("4500E2FF")) == null
            && Macros.Describe(Macros.Parse(g9MacroState.Macros["00070000"])) == Macros.Describe(Macros.Parse(Hex("43013101440131FF"))),
            "the G9 reads the macros its buttons point to (page, offset in words), each turned into macro format 1's steps, and turns them back");
        // A wheel step has one byte after its code: the steps pane crashed drawing the G9's zoom macro (2026-12-15).
        string zoomRows;
        using (var zoomSteps = new StepList())
        {
            zoomSteps.Show(Macros.Parse(Hex("43010020FF400094400008440100FF")), null);
            zoomRows = zoomSteps.RowsText();
        }
        Check(zoomRows.Contains("Scroll down") && zoomRows.Contains("148 ms"), "the Onboard macros view draws a wheel step: " + zoomRows);
        var g9Defaults = new G9xMouse(G9xModel.G9).DefaultButtons;
        var g9xDefaults = new G9xMouse(G9xModel.G9x).DefaultButtons;
        Check(g9Defaults.Length == 10 && g9Defaults[3].SequenceEqual(Hex("80010008")) && g9Defaults[4].SequenceEqual(Hex("80010010"))
            && g9Defaults[5].SequenceEqual(Hex("80000000")) && g9Defaults[6].SequenceEqual(Hex("80010040")) && g9Defaults[8].SequenceEqual(Hex("90030000"))
            && g9xDefaults.Length == 13 && g9xDefaults[6].SequenceEqual(Hex("90010000")) && new G9xMouse(G9xModel.G500).DefaultButtons == null
            && g9Defaults.Take(10).Select((binding, slot) => G9xRegisters.ButtonEntry(binding)).SelectMany(entry => entry)
                .SequenceEqual(g9MacroMouse.Pages[2].Skip(G9xModel.G9.ButtonsAt).Take(30)),
            "Unbind gives the G9 and G9x the buttons LGS makes a profile with, as their pages read; the G500 has none known");
        string comboRows;
        using (var comboSteps = new StepList())
        {
            comboSteps.Show(Macros.Parse(Hex("430100" + "400032" + "410001" + "400032" + "420001" + "400032" + "440100" + "400032"
                + "430100" + "20FF" + "440100" + "400032" + "430100" + "400032" + "440100" + "FF")), null);
            comboRows = comboSteps.RowsText();
        }
        Check(comboRows == "Ctrl + Left click; 50 ms; Ctrl + Scroll down; 50 ms; Ctrl",
            "the Onboard macros view shows Ctrl held around a click or a notch as one row, and Ctrl alone as its own: " + comboRows);
        // The editor splits a body into its type, parts and standard delays and builds it back the same; a type or standard delays
        // changed give the body that type makes. A Repeat's steps after its 02 never run, so they go.
        using (var editorView = new MacrosView(new MacroList("selftesteditor", "")))
        {
            Func<string, string> roundTrip = hex => { editorView.Load("Test", Hex(hex)); return Macros.Key(editorView.Body()); };
            string pressA = "430004" + "400032" + "440004";
            string uneven = "430004" + "400010" + "440004" + "400020" + "430005" + "FF";
            string sequence = "430004" + "400032" + "430005" + "01" + "440004" + "400032" + "440005" + "FF";
            string repeat = pressA + "400032" + "02" + "FF";
            string forever = pressA + "400032" + "03" + "FF";
            bool roundTrips = new[] { pressA + "FF", uneven, sequence, "43000401440004FF", repeat, forever, "FF" }.All(hex => roundTrip(hex) == hex)
                && roundTrip(pressA + "400032" + "02" + "430005" + "FF") == repeat;
            editorView.Load("Test", Hex(pressA + "FF"));
            editorView.SetKind(Macros.Kind.RepeatWhileHeld);
            string asRepeat = Macros.Key(editorView.Body());
            editorView.SetStandard(false);
            editorView.SetKind(Macros.Kind.Once);
            string unstandard = Macros.Key(editorView.Body());
            editorView.Load("Test", Hex(forever));
            editorView.SetKind(Macros.Kind.Once);
            string foreverAsOnce = Macros.Key(editorView.Body());
            Check(roundTrips && asRepeat == repeat && unstandard == pressA + "400032" + "FF" && foreverAsOnce == pressA + "FF",
                "the macro editor builds back each type's body it loads (standard delays, uneven ones, a Sequence's parts, Repeat, its endless 03), "
                + "and a type or standard delays changed give that type's body: " + asRepeat + " " + unstandard + " " + foreverAsOnce);
        }
        // Recording: modifiers around one key's tap fold into its step, released in either order; around two keys they stay.
        Func<string, string[], string> fold = (recorded, ups) =>
        {
            var target = Enumerable.Range(0, recorded.Length / 6).Select(i => Hex(recorded.Substring(i * 6, 6))).ToList();
            foreach (var up in ups) if (!MacrosView.FoldModifiers(target, Hex(up))) target.Add(Hex(up));
            return string.Concat(target.SelectMany(step => step).Select(value => value.ToString("X2")));
        };
        string ctrlShiftS = "430100" + "400032" + "430200" + "400032" + "430016" + "400032" + "440016";
        Check(fold(ctrlShiftS, new[] { "440200", "440100" }) == "430316" + "400032" + "440316"
            && fold(ctrlShiftS, new[] { "440100", "440200" }) == "430316" + "400032" + "440316"
            && fold("430100" + "430400" + "43004C" + "44004C", new[] { "440400", "440100" }) == "43054C" + "44054C"
            && fold("430100" + "430006" + "440006" + "430019" + "440019", new[] { "440100" }) == "430100" + "430006" + "440006" + "430019" + "440019" + "440100",
            "recording folds Ctrl + Shift + S and Ctrl + Alt + Delete into one key step, released in either order; Ctrl over two keys stays as held");
        var g9MacroBefore = (byte[])g9MacroMouse.Pages[3].Clone();
        var g9MacroButtons = Bindings.Copy(g9MacroState.Buttons);
        g9MacroButtons[9] = Macros.Taps(new[] { new byte[] { 0x00, 0x04 }, new byte[] { 0x02, 0x05 } });
        g9MacroButtons[8] = (byte[])g9MacroButtons[9].Clone();
        g9MacroButtons[6] = Macros.NewBinding(Hex("2001FF"));
        Dictionary<string, byte[]> g9MacroBackup = null;
        var g9Free = G9xMacros.FreePages(g9MacroMouse, g9MacroState, g9MacroBefore, G9xModel.G9);
        var g9MacroDriver = new G9xMouse(G9xModel.G9);
        g9MacroDriver.PlaceMacros(g9MacroMouse, g9MacroState, g9MacroBefore, g9MacroButtons, sectors => g9MacroBackup = sectors);
        g9MacroDriver.Save(g9MacroMouse, g9MacroState, g9MacroBefore, new MouseSettings { Dpi = 1200, Stage = 0, Buttons = g9MacroButtons });
        Check(g9Free.SequenceEqual(Enumerable.Range(8, 9)) && g9MacroBackup != null && g9MacroBackup.Keys.SequenceEqual(new[] { "0008" })
            && g9MacroButtons[9].SequenceEqual(Hex("00080200")) && g9MacroButtons[8].SequenceEqual(Hex("00080200"))
            && g9MacroButtons[6].SequenceEqual(Hex("00080000"))
            && g9MacroMouse.Pages[8].Take(27).SequenceEqual(Hex("2401FFFF" + "2004430032210443003222022005430032210523 02FF".Replace(" ", "") + "FF"))
            && MouseProtocol.Valid(g9MacroMouse.Pages[8])
            && g9MacroMouse.Pages[3].Skip(G9xModel.G9.ButtonsAt + 3 * 6).Take(3).SequenceEqual(Hex("080000"))
            && g9MacroMouse.Pages[3].Skip(G9xModel.G9.ButtonsAt + 3 * 9).Take(3).SequenceEqual(Hex("080200"))
            && g9MacroMouse.Pages[7].Skip(510).SequenceEqual(FakeHidpp.Hex("F45C"))
            && g9MacroMouse.Writes.SequenceEqual(new[] { "erase 8:0", "copy 8:0", "copy 8:128", "erase 3:0", "copy 3:0", "copy 3:128" })
            && G9xMacros.FreePages(g9MacroMouse, g9MacroState, g9MacroMouse.Pages[3], G9xModel.G9).SequenceEqual(Enumerable.Range(9, 8)),
            "the G9 places new macros in the first free page (a macro used twice written once, each at an even offset), backed up, "
            + "before the profile that points to them by page and offset in words; LGS's page 7 stays");
        // A page holding only macros nothing points to is reused; a profile page out of the directory isn't, nor a page a kept
        // binding's macro jumps to.
        var g9Pages = FakeG9x.G9();
        g9Pages.Pages[8] = (byte[])g9Pages.Pages[7].Clone();
        g9Pages.Pages[9] = (byte[])g9Pages.Pages[2].Clone();
        g9Pages.Pages[11] = FakeG9x.Page("440C00FF");
        var g9PagesState = G9xRegisters.Read(g9Pages, G9xModel.G9);
        Check(G9xMacros.FreePages(g9Pages, g9PagesState, g9Pages.Pages[3], G9xModel.G9, new[] { Hex("000B0000") })
                .SequenceEqual(new[] { 8, 10, 13, 14, 15, 16 })
            && G9xRegisters.ButtonEntry(Macros.NewBinding(Hex("2001FF"))) == null
            && G9xMacros.FromBody(Hex("430100" + "20FF" + "400094" + "400008" + "02" + "FF")).SequenceEqual(Hex("220124FF4300944300080223" + "01FF"))
            && G9xMacros.FromBody(Hex("43013101440131FF")).SequenceEqual(Hex("220120310121312301FF")),
            "the G9 reuses a page of macros nothing points to, not a stale profile page nor a jump's target; a macro not placed has no "
            + "entry; a repeat releases what it still holds, as LGS's zoom macros do");
        // What MousePage.Follow reads every second: the DPI and the running profile's place, set by the mouse's own buttons.
        int followedDpi, followedProfile, g9xFollowedDpi, g9xFollowedProfile;
        g9Mouse.Registers[0x63] = FakeHidpp.Hex("8A0080");
        new G9xMouse(G9xModel.G9).ReadRunning(g9Mouse, out followedDpi, out followedProfile);
        new G9xMouse(G9xModel.G9x).ReadRunning(new FakeG9x(), out g9xFollowedDpi, out g9xFollowedProfile);
        Check(followedDpi == 2000 && followedProfile == 2 && g9xFollowedDpi == 800 && g9xFollowedProfile == 0
            && new G9xMouse(G9xModel.G9).Pages && !new G9xMouse(G9xModel.G700sWireless).Pages,
            "the G9 and G9x read the DPI and profile their buttons picked, for the screen to follow; the G700s through its receiver isn't followed");
        var g700sFound = new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c07c&mi_01" };
        var g700s = FakeG9x.G700s();
        var g700sState = G9xRegisters.Read(g700s, g700sFound.G500Model);
        var g700sBefore = (byte[])g700s.Pages[2].Clone();
        var g700sButtons = (byte[][])g700sState.Buttons.Clone();
        g700sButtons[5] = FakeHidpp.Hex("90030000");
        new G9xMouse(g700sFound.G500Model).Save(g700s, g700sState, g700sBefore,
            new MouseSettings { Dpi = 6400, Stage = 3, Buttons = g700sButtons });
        var g700sChanged = Enumerable.Range(0, 510).Where(offset => g700s.Pages[2][offset] != g700sBefore[offset]).ToArray();
        var g700sOffsetMouse = FakeG9x.G700s();
        g700sOffsetMouse.Pages[1] = FakeG9x.Page("022001030003");
        var g700sOffset = G9xRegisters.Read(g700sOffsetMouse, G9xModel.G700s);
        var g700sWireless = FakeG9x.G700s();
        var g700sWirelessState = G9xRegisters.Read(g700sWireless,
            new FoundDevice { Hidpp10 = true, Index = 1, WirelessId = 0x102A, Path = @"\\?\hid#vid_046d&pid_c531&mi_01" }.G500Model);
        Check(g700sState.Dpi == 800 && g700sState.Dpis.Last() == 8200 && g700sState.Writable && g700sState.Buttons.Length == 13
            && g700sState.Stages.SequenceEqual(new[] { 400, 800, 1600, 3200 }) && g700sState.Stage == 1
            && G9xRegisters.Describe(g700sBefore, G9xModel.G700s) == "800 DPI, 500 Hz"
            && g700sChanged.SequenceEqual(new[] { 12, 13, 20, 50, 51 }) && g700s.Pages[2][12] == 128 && g700s.Pages[2][13] == 128
            && g700s.Pages[2][20] == 3 && g700s.Pages[2][50] == 0x83 && g700s.Pages[2][51] == 0x04
            && g700s.Writes.SequenceEqual(new[] { "erase 2:0", "copy 2:0", "copy 2:128" })
            && g700sWirelessState.Profile == null && !g700sWirelessState.Writable && g700sWirelessState.Stages.Length == 0
            && g700sWireless.Writes.Count == 0
            && G9xRegisters.StagesOf(FakeG9x.G700().Pages[2], G9xModel.G700).SequenceEqual(new[] { 400, 800, 1600, 3200 })
            && G9xRegisters.Read(FakeG9x.G700(), G9xModel.G700).Dpi == 800 && g700sOffset.Profile == null && !g700sOffset.Writable
            && new FoundDevice { Hidpp10 = true, Path = @"\\?\hid#vid_046d&pid_c06b" }.G500Model == G9xModel.G700
            && new FoundDevice { Hidpp10 = true, Index = 1, WirelessId = 0x1023, Path = @"\\?\hid#vid_046d&pid_c531&mi_01" }.IsG500
            && !new FoundDevice { Hidpp10 = true, Index = 1, Path = @"\\?\hid#vid_046d&pid_c531&mi_01" }.IsG500,
            "the G700 and G700s on a cable read and save the G700 layout (a mode's X and Y bytes, the default mode at 20, the buttons "
            + "from 35) in the G500's and G500s's units; through their receiver they never read or write a profile page, nor a profile that doesn't start its page");
        var g9xReport = Report.Registers(new FakeG9x(),
            new FoundDevice { Name = "G9x Laser Mouse", Kind = "mouse", Link = "USB", Hidpp10 = true }, "MousePage");
        var g9Report = Report.Registers(FakeG9x.G9(),
            new FoundDevice { Name = "G9 Laser Mouse", Kind = "mouse", Link = "USB", Hidpp10 = true }, "MousePage");
        Check(g9xReport.Contains("long 63=22 00 22 00 80 01") && g9xReport.Contains("page 02, current") && g9xReport.Contains("page 04")
            && g9Report.Contains("page 07, not listed" + Environment.NewLine + "000=22 01 20 31 01 23 01 21 31 FF 22 01 20 34 01 21")
            && g9Report.Contains("pages all FF: 08 09 0A 0B 0C 0D 0E 0F 10"),
            "the G9x and G9 reports have their registers, profile pages and the other pages (the G9's macros on page 7)");
        Check(new[] { "g515-tkl.json", "g915-tkl.json", "g915.json", "g512-x-75.json" }.All(x => KeyLayout.Load(x).Rows.Length > 5),
            "the key layouts load");
        var g915 = new FakeG915();
        var clusters = G915Lighting.Clusters(g915);
        Check(clusters.Count == 2 && G915Lighting.Keys(clusters) == 1, "the G915's keys are the cluster with the most effects");
        bool g515Vertical, g915Vertical;
        G915Lighting.Clusters(new FakeHidpp(), out g515Vertical);
        G915Lighting.Clusters(new FakeG915(), out g915Vertical);
        Check(g515Vertical && !g915Vertical, "Wave goes up and down when its capabilities say so (the G515's DC E1), not otherwise");
        G915Lighting.Claim(g915);
        G915Lighting.Preview(g915, clusters, new Lighting { Effect = 0x15, Period = 3000 });
        Check(g915.Claimed == 3 && g915.Live[1][1] == 3
            && g915.Live[1][7] == 0x0B && g915.Live[1][8] == 0xB8 && g915.Live[1][9] == 100 && g915.Live[1][12] == 1,
            "cycle on the G915 uses effect 0x03, with its period at byte 5");
        Check(g915.Live[0][1] == 2 && g915.Live[0][7] == 0x0B, "the logo cycles too");
        G915Lighting.Preview(g915, clusters, new Lighting { Effect = 0x16, Period = 4000, Direction = 1 });
        Check(g915.Live[1][1] == 4 && g915.Live[1][8] == 0xA0
            && g915.Live[1][9] == 1 && g915.Live[1][10] == 100 && g915.Live[1][11] == 0x0F,
            "wave on the G915 uses effect 0x04");
        Check(g915.Live[0][1] == 2, "the logo cycles when the keys wave");
        G915Lighting.Preview(g915, clusters, new Lighting { Effect = 0x17, Color = 0x3080FF, Period = 20 });
        Check(g915.Live[1][1] == 5 && g915.Live[1][2] == 0x30 && g915.Live[1][7] == 20 && g915.Live[0][1] == 1 && g915.Live[0][4] == 0xFF,
            "ripple on the keys, the ripple's colour on the logo");
        G915Lighting.Preview(g915, clusters, new Lighting { Effect = 0x0A, Color = 0xFF0000, Period = 5000 });
        Check(g915.Live[1][1] == 2 && g915.Live[0][1] == 3 && g915.Live[1][5] == 0x13 && g915.Live[1][6] == 0x88,
            "breathe on keys and logo");
        bool lacks = false;
        try { G915Lighting.Preview(g915, clusters, new Lighting { Effect = 0x02 }); }
        catch (RefusedException) { lacks = true; }
        Check(lacks && g915.Live[1][1] == 2, "an effect the G915 lacks is refused without sending anything");
        G915Lighting.Release(g915);
        Check(g915.Claimed == 0, "release gives the lighting back to the G915");
        int g9Sector;
        var g9Profile = G915Lighting.ReadProfile(g915, out g9Sector);
        var g9Saved = G915Lighting.Decode(g9Profile, 1);
        Check(g9Sector == 1 && g9Saved.Effect == 0x15 && g9Saved.Period == 10000
            && g9Saved.Idle == 60 && g9Saved.Sleep == 300 && g9Saved.Dim == 50,
            "the G915 TKL's profile reads as Cycle at 10 s, dimmed to half after 60 s, off after 300 s");
        var g9Built = G915Lighting.Build(g9Profile, clusters,
            new Lighting { Effect = 0x16, Period = 3000, Direction = 1, Dim = 50, Idle = 15, Sleep = 600 }, null, true);
        // Profile 3 of the same keyboard, Cycle on the logo and Wave on the keys, normal then dimmed
        // (its Wave also has FF in its first and sixth parameter bytes).
        var g9Want = FakeHidpp.Hex("0300000000000BB864000004000000000000B801640B0300000000000BB832000004000000000000B801320B");
        Check(g9Built.Skip(0xD0).Take(44).SequenceEqual(g9Want) && MouseProtocol.Valid(g9Built)
            && g9Built[0x1C] == 15 && g9Built[0x1E] == 0x58 && g9Built[0x1F] == 2
            && g9Built.Take(0xD0).Where((x, i) => i < 0x1C || i > 0x1F)
                .SequenceEqual(g9Profile.Take(0xD0).Where((x, i) => i < 0x1C || i > 0x1F)),
            "saving Wave on the G915 writes the records the keyboard's own Wave profile has, the idle times, and keeps every other byte");
        // Profile 2 of a real G815 (256-byte sectors, the CRC as reported): Breathe, no idle times,
        // the power-save records copies of the others.
        var g815Profile = FakeHidpp.Hex("01000000000000000000000000" + new string('F', 30) + "00000000"
            + "8002001E8002001F800200208002002180020022900DFF01900DFF02900DFF03"
            + new string('F', 192) + new string('0', 96) + string.Concat(Enumerable.Repeat("0A00DCFF0BB80000000000", 4)) + "FFFF74A5");
        var g815Saved = G915Lighting.Decode(g815Profile, 1);
        var g815Built = G915Lighting.Build(g815Profile, clusters,
            new Lighting { Effect = 0x01, Color = 0xFF0000, Dim = 50, Idle = 60, Sleep = 300 }, null, false);
        Check(g815Profile.Length == 256 && MouseProtocol.Valid(g815Profile)
            && g815Saved.Effect == 0x0A && g815Saved.Color == 0x00DCFF && g815Saved.Period == 3000 && g815Saved.Idle == 0
            && MouseProtocol.Valid(g815Built) && g815Built.Skip(0xD0).Take(22).SequenceEqual(g815Built.Skip(0xE6).Take(22))
            && g815Built[0xDB] == 0x01 && g815Built[0xDC] == 0xFF
            && g815Built.Take(0xD0).SequenceEqual(g815Profile.Take(0xD0)) && g815Built.Skip(0xFC).Take(2).All(value => value == 0xFF),
            "the G815's profile reads, and saving keeps its idle times at 0 and writes the power-save records as copies, as G HUB does");
        G915Lighting.Claim(g915);
        G915Lighting.Store(g915, g9Sector, g9Built);
        Check(g915.Sectors[1].SequenceEqual(g9Built) && g915.Reloads == 1 && g915.Claimed == 0,
            "the G915's profile is written, loaded again, and the lighting given back");
        Check(g915.Modes.Count == 1, "the G915 stays in onboard mode while saving");
        var g815 = new FakeG915();
        G915Lighting.Store(g815, g9Sector, g9Built, KeyboardKinds.G815.ReloadThroughHostMode);
        Check(g815.Reloads == 1 && g815.Modes.SequenceEqual(new byte[] { 1, 2, 1 }),
            "the G815's profile is loaded again by leaving onboard mode and coming back, which ends in onboard mode");
        CheckProXTklSaves();
        CheckG715Saves();
        Check(Settings.Get("theme") == "system" && Theme.Mode == "system", "theme starts on system");
        Theme.Mode = "light";
        Check(Theme.Light && Settings.Get("theme") == "light", "light theme is saved and applied");
        Theme.Mode = "dark";
        Check(!Theme.Light && Theme.Text.R > 200, "dark theme is applied");
        Settings.Set("theme", "pink");
        Check(Theme.Mode == "system", "an unknown theme falls back to system");
        var red = G515Profile.Encode(new Lighting { Effect = 0x01, Color = 0xFF0000 }, 100);
        Check(KeyboardView.EffectColorAt(0x01, red, 0.5, 0.5, 0, 0) == System.Drawing.Color.FromArgb(255, 0, 0)
            && KeyboardView.EffectColorAt(0x00, new byte[10], 0.5, 0.5, 0, 0).ToArgb() == System.Drawing.Color.Black.ToArgb(),
            "key colors for static and off");
        var moving = G515Profile.Encode(new Lighting { Effect = 0x16, Color = 0x3080FF, Period = 5000, Direction = 6 }, 100);
        Check(Enumerable.Range(0, 256).All(id => KeyboardView.Moves((byte)id) == Enumerable.Range(1, 20).Any(step =>
                KeyboardView.EffectColorAt((byte)id, moving, 0.3, 0.5, step * 0.1, step * 0.05)
                    != KeyboardView.EffectColorAt((byte)id, moving, 0.3, 0.5, 0, 0))),
            "the key picture is drawn again by itself for every effect that moves, and no other");
        DevicePage.Manual = true;
        // Started in the tray, no screen has a window yet: those that keep something for their device read it all the same.
        var gKeys = Enumerable.Range(0, 18).Select(key => (byte[])G510Keys.Unbound.Clone()).ToArray();
        gKeys[0] = new byte[] { 0x80, 0x01, 0x00, 0x10 };
        var keeping = new Dictionary<string, Action<string>>
        {
            { "demo|litra", key => Settings.Set("lighting." + key, "1,80,") },
            { "demo|g512", key => Settings.Set("lighting." + key, ZoneLighting.ToText(new[] { new MouseLight(), new MouseLight() })) },
            { "demo|mxmaster", key => Settings.Set("device." + key, "dpi:1000") },
            { "demo|g510", key => Settings.Set("gkeys." + key + ".m1", G510Keys.ToText(gKeys)) },
            { "demo|g915x", key => { } }
        };
        foreach (var device in DemoDevices.Scan().Where(device => keeping.ContainsKey(device.Key)))
        {
            keeping[device.Key](device.SettingsKey);
            Check(ReadsHidden(device), "a screen not opened yet reads its device to send again what it keeps: " + device.Name);
        }
        foreach (var device in DemoDevices.Scan().Where(device => device.Key == "demo|g512" || device.Key == "demo|g515"))
        {
            Settings.Remove("lighting." + device.SettingsKey);
            Settings.Set("gamemode." + device.SettingsKey, GameModeKeys.ToText(new[] { 0x2B }));
            Check(ReadsHidden(device), "a screen not opened yet sends its Game mode keys: " + device.Name);
        }
        var closed = DemoDevices.Scan().GroupBy(device => DeviceTable.For(device) == null ? null : DeviceTable.For(device).Screen)
            .Where(screens => screens.Key != null).SelectMany(screens => ClosedScreen(screens.First())).ToList();
        Ui.Forget();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var stillHeld = closed.Where(control => control.Value.IsAlive).Select(control => control.Key).Distinct().ToList();
        Check(stillHeld.Count == 0, "a closed screen leaves memory: " + string.Join(", ", stillHeld));
        System.IO.File.Delete(Settings.Location);
        System.IO.File.Delete(MacroList.Location);
        using (var logo = Logo.Draw(64))
            Check(logo.GetPixel(0, 0).A == 0 && logo.GetPixel(32, 4).A == 255 && logo.GetPixel(32, 32).A < 255,
                "logo is a white disc with a transparent GL");
        bool trayFits = true;
        for (int side = 16; side <= 64; side++)
            using (var tray = Logo.Slanted(side, System.Drawing.Color.White))
                trayFits &= tray.GetPixel(0, 0).A == 0 && tray.GetPixel(side - 1, side - 1).A == 0;
        Check(trayFits, "the slanted GL fits the tray icon at every size");
        if (args.Length > 0 && !args[0].StartsWith("--")) Logo.WriteIco(args[0]);
        Log.File = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "glite-selftest-log.txt");
        Log.Clear();
        var labeledMouse = new FakeMouse { DeviceLabel = "M" };
        labeledMouse.Call(labeledMouse.FeatureIndex(0x2201), 2, 0);
        MouseProtocol.SetDpi(labeledMouse, 1600);
        var logged = Log.Read();
        Check(logged.Count == 1 && logged[0].Who == "M" && logged[0].Text == "2201 fn3  00 06 40" && logged[0].Result == "ok",
            "the log keeps commands and leaves out reads");
        Log.Sent("M", 0x8100, 7, new byte[] { 1 }, "ok");
        Log.Sent("M", 0x8100, 7, new byte[] { 2 }, "ok");
        var folded = Log.MergeRepeatedSends(Log.Read());
        Check(folded.Count == 2 && folded[1].Times == 2 && Log.Format(folded[1]).Contains("8100 fn7  ok ×2       01"),
            "the log folds calls in a row to the same function");
        try { labeledMouse.Call(labeledMouse.FeatureIndex(0x8100), 5, 0x00, 0x42, 0x00, 0x00); } catch (HidppError) { }
        var refusedRead = Log.Read().Last();
        Check(refusedRead.Text == "8100 fn5  00 42 00 00" && refusedRead.Result == "error 02", "a read the device refuses is logged");
        Log.Clear();
        var mouseSpy = new Recorder(new FakeMouse());
        var mouseReport = Report.Build(mouseSpy, new FoundDevice
            {
                Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x4079,
                Path = @"\\?\hid#vid_046d&pid_c547&mi_02&col02#7&abc&0&0001#{x}", Features = new[] { 0x2201, 0x8060, 0x8070, 0x8100 }
            }, "MousePage");
        Check(mouseReport.Contains("ID 4079, USB 046D:C547") && mouseReport.Contains("0000=0001")
            && mouseReport.Contains("0001=" + BitConverter.ToString(mouseSpy.Inner.Sectors[1]).Replace("-", ""))
            && mouseReport.Contains("0101=") && mouseReport.Contains("dpi list=")
            && mouseReport.Contains("zone 1 effect 3=") && !mouseReport.Contains("abc")
            && mouseReport.Contains("profiles shown=none, one profile listed") && mouseReport.Contains("\nSoftware  ")
            && Report.Build(FakeMouse.ProWireless(), new FoundDevice { Name = "G Pro Wireless Gaming Mouse", Kind = "mouse", Features = new[] { 0x8100 } },
                "MousePage").Contains("profiles shown=P1 P2 (off) P3 (off) P4 (off) P5 (off), running P1"),
            "the mouse report has its features, profiles, the profiles G-Lite shows and no device path");
        Check(mouseSpy.Calls.Count > 20
            && mouseSpy.Calls.All(call => Report.IsRead(call.Item1, call.Item2, call.Item3)),
            "the mouse report only reads");
        var plus = FakeMouse.G502XPlus();
        plus.StoredEffects[0] = new FakeMouse.StoredEffect();
        plus.StoredEffects[1] = new FakeMouse.StoredEffect(576, "Colours of the whole strip");
        var plusSpy = new Recorder(plus);
        var plusReport = Report.Build(plusSpy, new FoundDevice
            { Name = "G502 X PLUS", Kind = "mouse", Index = 1, WirelessId = 0x4099, Features = new[] { 0x0003, 0x00D0, 0x8071 } }, "MousePage");
        Check(plusReport.Contains("entity 11=08") && plusReport.Contains("stored effect 0=FF 01 01 00 00 00 FF FF")
            && plusReport.Contains("stored effect 1=FF 01 01 00 00 01 02 40") && plusReport.Contains("\"Colours of the whole strip\"")
            && plusReport.Contains("stored effect 9=") && !plusReport.Contains("stored effect 10=")
            && plusSpy.Calls.All(call => Report.IsRead(call.Item1, call.Item2, call.Item3) && call.Item1 != 0x00D0),
            "the report lists the effects kept on a G502 X PLUS and never calls 0x00D0");
        Func<int, FakeEffectSlots> reported = version =>
        {
            var keyboardWithSlots = new FakeEffectSlots { UploadVersion = version };
            Report.Build(keyboardWithSlots, new FoundDevice { Name = "G815", Kind = "keyboard", Features = new[] { 0x0001, 0x0003, 0x00D0, 0x8071 } }, "KeyboardPage");
            return keyboardWithSlots;
        };
        Check(reported(0).SlotReads == 0 && reported(3).SlotReads > 0 && reported(-1).SlotReads == 0,
            "a report doesn't ask a keyboard with 0x00D0 version 0, or one not known, for stored effects, which restarts a G815");
        var litPlus = FakeMouse.G502XPlus(true);
        var litPlusMouse = new HidppMouse { HasEffectSlots = true };
        var litPlusBefore = (byte[])litPlus.Sectors[1].Clone();
        Func<int, int[]> ledsOf = color => Enumerable.Range(0, 8).Select(led => color + led).ToArray();
        // Each save as the page does it: what's read, then what the profile holds.
        Func<int, MouseProtocol.State> saveLeds = color =>
        {
            var read = litPlusMouse.Read(litPlus);
            litPlusMouse.Save(litPlus, read, (byte[])litPlus.Sectors[1].Clone(), new MouseSettings
                { Dpi = 1600, Stage = 2, Light = new MouseLight { Effect = MouseProtocol.EachLed, Bright = 80, Leds = ledsOf(color) } });
            return litPlusMouse.Read(litPlus);
        };
        Func<string> slotsPlayed = () => litPlus.Sectors[1][0xD1] + ":" + string.Join("", litPlus.StoredEffects.Take(6).Select(effect => effect.Used ? "1" : "0"));
        var litState = saveLeds(0xFF0020);
        Check(litState.SavesEachLed && MouseProtocol.Valid(litPlus.Sectors[1]) && litState.Light != null && litState.Light.Effect == MouseProtocol.EachLed
            && litState.Light.Bright == 80 && litState.Light.Leds.SequenceEqual(ledsOf(0xFF0020))
            && BitConverter.ToString(litPlus.Sectors[1], 0xD0, 0x2D) == "0C-02-00-00-00-01-00-20-50-00-00-00-00-00-00-00-00-00-00-00-00-00"
                + "-0C-02-00-00-00-01-00-20-28-00-00-00-00-00-00-00-00-00-00-00-00-00-03"
            && litPlus.Sectors[1].Take(0xD0).Where((value, at) => at > 12).SequenceEqual(litPlusBefore.Take(0xD0).Where((value, at) => at > 12))
            && BitConverter.ToString(litPlus.StoredEffects[2].Commands, 0, 52)
                == "1B-01-FF-00-20-02-FF-00-21-03-FF-00-22-04-FF-00-23-1B-05-FF-00-24-06-FF-00-25-07-FF-00-26-08-FF-00-27"
                + "-7B-00-00-00-00-01-00-00-00-00-00-00-00-00-00-00-00-FF"
            && System.Text.Encoding.ASCII.GetString(litPlus.StoredEffects[2].Name, 0, 7) == "G-Lite\0" && slotsPlayed() == "2:111000",
            "Each LED saved on a G502 X PLUS on its cable goes in the first empty slot, which the profile plays, and reads back");
        // The second colours go beside the first, the third over them; the same colours again are found where they are.
        saveLeds(0x00FF00);
        var second = slotsPlayed();
        saveLeds(0x0000F0);
        var third = slotsPlayed();
        saveLeds(0x00FF00);
        Check(second == "3:111100" && third == "2:111100" && slotsPlayed() == "3:111100" && !litPlus.WroteElsewhere
            && System.Text.Encoding.ASCII.GetString(litPlus.StoredEffects[1].Name, 0, 6) == "Second",
            "Each LED's later saves take turns between two slots, and other effects are left alone");
        var litProfile = (byte[])litPlus.Sectors[1].Clone();
        litPlus.FailsAtPacket = 9;
        bool uploadRefused = false;
        try { saveLeds(0xABCD00); } catch (RefusedException) { uploadRefused = true; }
        Check(uploadRefused && litPlus.Sectors[1].SequenceEqual(litProfile) && litPlusMouse.Read(litPlus).Light.Leds.SequenceEqual(ledsOf(0x00FF00)),
            "an upload that stops halfway leaves the profile and the light it plays");
        litPlus.FailsAtPacket = -1;
        litPlus.SilentAtPacket = 9;
        bool uploadTimedOut = false;
        try { saveLeds(0xABCD00); } catch (TimeoutException) { uploadTimedOut = true; }
        litPlus.SilentAtPacket = -1;
        litPlus.RefuseWrites = true;
        bool profileRefused = false;
        litPlus.Frames = 0;
        try { saveLeds(0x777700); } catch (HidppError) { profileRefused = true; }
        litPlus.RefuseWrites = false;
        Check(uploadTimedOut && profileRefused && litPlus.Frames == 1 && litPlus.Sectors[1].SequenceEqual(litProfile),
            "an upload the mouse doesn't answer is a timeout, which drops the connection; a profile it refuses brings the live colours back");
        // Dimmed only: the slot stays, and nothing is uploaded.
        litPlus.FailsAtPacket = 1;
        var litDimmed = litPlusMouse.Read(litPlus);
        litDimmed.Light.Bright = 30;
        var litDimmedLight = litDimmed.Light.Clone();
        litDimmed.Light.Bright = 80;
        litPlusMouse.Save(litPlus, litDimmed, (byte[])litPlus.Sectors[1].Clone(), new MouseSettings { Dpi = 1600, Stage = 2, Light = litDimmedLight });
        Check(litPlus.Sectors[1][0xD1] == 3 && litPlus.Sectors[1][0xD8] == 30 && litPlus.Sectors[1][0xEE] == 15, "Each LED's brightness is saved without an upload");
        litPlus.FailsAtPacket = -1;        saveLeds(0xABCD00);
        Check(slotsPlayed() == "2:111100", "the slot an upload stopped in is used again");
        // Another profile playing slot 3 keeps it, and with every other place taken the save is refused.
        litPlus.Sectors[3][0xD0] = 0x0C;
        litPlus.Sectors[3][0xD1] = 0x03;
        // One with G-Lite's name but not its id, and one marked unused that isn't empty: both another's.
        litPlus.StoredEffects[4] = new FakeMouse.StoredEffect(9, "G-Lite");
        litPlus.StoredEffects[5] = new FakeMouse.StoredEffect(9, "Mine") { Used = false };
        saveLeds(0x123400);
        Check(slotsPlayed() == "2:111110" && litPlusMouse.Read(litPlus).Light.Leds.SequenceEqual(ledsOf(0x123400)),
            "with no slot free, the one only this profile plays is replaced, not another profile's");
        litPlus.StoredEffects[2] = new FakeMouse.StoredEffect(9, "Mine");
        bool fullRefused = false;
        try { saveLeds(0x555500); } catch (RefusedException) { fullRefused = true; }
        Check(fullRefused && !litPlus.WroteElsewhere && litPlus.StoredEffects[4].Frames == 9 && litPlus.StoredEffects[5].Frames == 9 && litPlusMouse.Read(litPlus).Light == null, "with every slot another's, nothing is replaced");
        var radioPlus = FakeMouse.G502XPlus();
        var radioState = litPlusMouse.Read(radioPlus);
        Check(!radioState.SavesEachLed && radioState.SavesEachLedOnCable && !new HidppMouse().Read(FakeMouse.G502XPlus(true)).SavesEachLed,
            "Each LED is saved only on the cable, and only on a G502 X PLUS");
        var keyboardSpy = new Recorder(new FakeHidpp());
        var keyboardReport = Report.Build(keyboardSpy, new FoundDevice
            {
                Name = "G515 LS TKL", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1, WirelessId = 0x40B4,
                Features = new[] { 0x1B10, 0x4540, 0x8040, 0x8071, 0x8081, 0x8101 }
            }, "KeyboardPage");
        Check(keyboardReport.Contains("lit ids=01 02 03") && keyboardReport.Contains(" 4F 61 62") && keyboardReport.Contains("layout=0D")
            && keyboardReport.Contains("0008=") && keyboardReport.Contains("0101=") && keyboardReport.Contains("cluster 0 effect 1=")
            && keyboardReport.Contains("all lights effect 5=FF 05 00 19") && !keyboardReport.Contains("all lights effect 6")
            && keyboardReport.Contains("control=") && keyboardReport.Contains("power mode=")
            && keyboardReport.Contains("controls 00=01 4C 00 EF") && keyboardReport.Contains("controls 78=")
            && keyboardSpy.Calls.All(call => Report.IsRead(call.Item1, call.Item2, call.Item3)),
            "the keyboard report reads its files and effects only");
        var rapidKeyboard = new FakeHidpp();
        rapidKeyboard.Flash[0x0000] = Hex("145A457F030181014063AABBCCDD080281014063AABBCCDD09031B050010AABBCCDD0B");
        rapidKeyboard.Flash[0x0009] = Enumerable.Repeat((byte)0x09, 0x63).ToArray();
        rapidKeyboard.Flash[0x000B] = Enumerable.Repeat((byte)0x0B, 0x10).ToArray();
        var rapidReport = Report.Build(rapidKeyboard, new FoundDevice
            {
                Name = "G515 RAPID TKL", Kind = "keyboard", Features = new[] { 0x8101 }
            }, "KeyboardPage");
        Check(rapidReport.Contains("0000=145A457F030181014063AABBCCDD080281014063AABBCCDD09031B050010AABBCCDD0B\r\n")
            && rapidReport.Split('\n').Count(line => line.StartsWith("0000=")) == 1
            && rapidReport.Contains("0008=") && rapidReport.Contains("0009=" + string.Concat(Enumerable.Repeat("09", 0x63)) + "\r\n")
            && rapidReport.Contains("000B=" + string.Concat(Enumerable.Repeat("0B", 0x10)) + "\r\n") && rapidReport.Contains("state=")
            && Report.IsRead(0x8101, 6, new byte[] { 0 }) && !Report.IsRead(0x8101, 6, new byte[] { 5 }),
            "the report reads a directory of several entries whole, each file it lists and the onboard state");
        CheckKeyboardOpenFailure();
        CheckRapidSaves();
        CheckRapidAnalog();
        CheckOwnKeys();
        CheckG915XSaves();
        var g915WithMacros = new FakeG915();
        g915WithMacros.Sectors[4] = Enumerable.Repeat((byte)0xAB, 255).ToArray();
        g915WithMacros.Sectors[6] = Enumerable.Repeat((byte)0xFF, 255).ToArray();
        g915WithMacros.Sectors[7] = new byte[255];
        g915WithMacros.Sectors.Remove(2);
        var g915Report = Report.Build(g915WithMacros, new FoundDevice
            {
                Name = "G915 TKL LIGHTSPEED Wireless RGB Mechanical Gaming Keyboard", Kind = "keyboard", Link = "LIGHTSPEED", Index = 1,
                Features = new[] { 0x4540, 0x8040, 0x8071, 0x8100 }
            }, "KeyboardPage");
        Check(g915Report.Contains("0000=000101FF000201FF000301FF") && g915Report.Contains("0001=0100")
            && g915Report.Contains("0002=error 02") && g915Report.Contains("0101=0100"),
            "the G915 report reads the profiles its directory lists, and goes on past one it can't read");
        var g915Lines = g915Report.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        Check(g915Lines.Contains("0004=" + string.Concat(Enumerable.Repeat("AB", 255)))
            && g915Lines.Contains("unused=0006 0007")
            && g915Lines.Any(line => line.StartsWith("unreadable=0005 (error 02) 0008 (error 02)"))
            && g915Lines.Count(line => line.StartsWith("0001=")) == 1,
            "the G915 report reads every other user sector once, for the macros, and lists the unused and unreadable ones");
        var headsetReport = Report.Build(new FakeHeadset(),
            new FoundDevice
            {
                Name = "PRO X Wireless Gaming Headset", Kind = "headset", Link = "LIGHTSPEED", Index = 0xFF,
                Features = new[] { 0x8300, 0x1F20 }
            },
            "HeadsetPage");
        Check(headsetReport.Contains("sidetone=1E") && headsetReport.Contains("auto-off=1E") && headsetReport.Contains("%, 3926 mV"),
            "the headset report reads sidetone, auto-off and the battery");
        Func<string, FoundDevice> headsetById = id => new FoundDevice { Path = @"\\?\hid#vid_046d&pid_" + id, Features = new[] { 0x8300, 0x1F20 } };
        Check(new[] { "0a66", "0ac4", "0a5b", "0a87", "0ab5" }.All(id => headsetById(id).HasAutoOff) && !headsetById("0a89").HasAutoOff
            && HeadsetProtocol.Read(new FakeHeadset(), headsetById("0a87"), true).HasOff
            && !HeadsetProtocol.Read(new FakeHeadset { NoAutoOff = true }, headsetById("0a87"), true).HasOff
            && !HeadsetProtocol.Read(new FakeHeadset { SilentAutoOff = true }, headsetById("0a87"), true).HasOff,
            "the G533, G535, G933 and G935 offer auto-off, only when the headset answers its read");
        Check(!Report.IsRead(0x80E0, 2, new byte[] { 10 }), "the report never sets bunny hopping");
        Check(!Report.IsRead(0x1300, 7, new byte[] { 1, 2 }) && !Report.IsRead(0x2230, 1, new byte[] { 0 })
            && !Report.IsRead(0x40A2, 1, new byte[] { 0 }), "the report never sets the DPI lights, angle snapping or F1–F12");
        Check(!Report.Reads[0x8100].Intersect(new[] { 1, 3, 6, 7, 8, 0xC }).Any()
            && !Report.Reads[0x8101].Intersect(new[] { 2, 3, 6, 7 }).Any()
            && !Report.Reads[0x8071].Contains(1) && !Report.Reads[0x8070].Contains(3)
            && Report.IsRead(0x8071, 8, new byte[] { 0, 0, 0 }) && !Report.IsRead(0x8071, 8, new byte[] { 1, 1, 0 })
            && !Report.IsRead(0x8071, 5, new byte[] { 1, 0, 0 }), "the report never calls a write function");

        Check(GameModeKeys.Usage(0x01) == 0x04 && GameModeKeys.Usage(0x17) == 0x1A && GameModeKeys.Usage(0x62) == 0x65
            && GameModeKeys.Usage(0x68) == 0xE0 && GameModeKeys.Usage(0x6F) == 0xE7 && GameModeKeys.Usage(0xB4) == -1
            && GameModeKeys.Usage(0x99) == -1 && GameModeKeys.LightingId(0x1A) == 0x17 && GameModeKeys.LightingId(0xE3) == 0x6B,
            "Game mode keys: lighting ids are USB usages minus 3, the modifiers 0x68-0x6F, and G, media and brightness keys have none");
        Check(!GameModeKeys.CanPick(0xE3, false) && !GameModeKeys.CanPick(0xE7, false) && !GameModeKeys.CanPick(0x65, false)
            && GameModeKeys.CanPick(0x2B, false)
            && GameModeKeys.Clean(new[] { 0x1A, 0xE3, 0x0E, 0x1A, 0xC0 }, false).SequenceEqual(new[] { 0x0E, 0x1A }),
            "Game mode keys: Windows and Menu are always off and can't be picked, and the list is sorted without repeats");
        var gamePackets = GameModeKeys.Packets(Enumerable.Range(4, 18).ToList());
        Check(gamePackets.Count == 2 && gamePackets[0].SequenceEqual(Enumerable.Range(4, 16).Select(usage => (byte)usage))
            && gamePackets[1][0] == 20 && gamePackets[1][1] == 21 && gamePackets[1].Skip(2).All(value => value == 0)
            && GameModeKeys.Packets(new int[0]).Count == 0,
            "Game mode keys: 16 usages per fn 1 call, the last one ended by zeros");
        string gameText, oldPreset = GameModeKeys.Split("1,FF0000,0,0,0,0,0,100", out gameText);
        string noKeys, emptyPreset = GameModeKeys.Split("1,FF0000,0,0,0,0,0,100!", out noKeys);
        string zoneKeys, zonePreset = GameModeKeys.Split("254,FF0000,0,0,0,0,0,100|zones:Hey!,FF0000!0E1A", out zoneKeys);
        Check(gameText == null && oldPreset == "1,FF0000,0,0,0,0,0,100" && noKeys == "" && emptyPreset == oldPreset
            && zoneKeys == "0E1A" && zonePreset.EndsWith("Hey!,FF0000")
            && GameModeKeys.FromText("1A0EE3zz", false).SequenceEqual(new[] { 0x0E, 0x1A }) && GameModeKeys.ToText(new[] { 0x0E, 0x1A }) == "0E1A",
            "Game mode keys in a preset: after the last !, none in an older preset, read back without what can't be picked");
        var g515Controls = Enumerable.Range(0, FakeHidpp.ControlList.Length / 2)
            .Select(i => FakeHidpp.ControlList[i * 2] << 8 | FakeHidpp.ControlList[i * 2 + 1]).ToArray();
        var aAndEnter = GameModeKeys.Bitmap(g515Controls, new[] { 0x04, 0x28 });
        Check(aAndEnter[7] == 0x41 && aAndEnter.Where((bits, index) => index != 7).All(bits => bits == 0),
            "Game mode bitmap (0x4523): A and Enter are the G515's controls 0x38 and 0x3E, bits 0 and 6 of byte 7 (tried)");
        var g515Usages = KeyLayout.Load("g515-tkl.json").KeyIds().Select(GameModeKeys.Usage).Where(usage => GameModeKeys.CanPick(usage, true))
            .Concat(new[] { 0x32, 0x64 }).Distinct().ToList();
        Check(g515Usages.Count == 88 && g515Usages.All(usage =>
            GameModeKeys.Bitmap(g515Controls, new[] { usage }).Sum(bits => Convert.ToString(bits, 2).Count(bit => bit == '1')) == 1),
            "Game mode bitmap: each key that can be picked on the G515 (ANSI and ISO) is one control");
        Check(GameModeKeys.CanPick(0xE3, true) && GameModeKeys.CanPick(0x65, true) && !GameModeKeys.CanPick(0xE7, true)
            && GameModeKeys.FromText("E365", true).SequenceEqual(new[] { 0x65, 0xE3 }),
            "Game mode bitmap: Windows and Menu can be picked (the G515 leaves them on), the Fn key can't (no control)");
        var g915xControls = Enumerable.Range(0, FakeHidpp.G915XControlList.Length / 2)
            .Select(i => FakeHidpp.G915XControlList[i * 2] << 8 | FakeHidpp.G915XControlList[i * 2 + 1]).ToArray();
        var g915xPicked = KeyLayout.Load("g915-x.json").KeyIds().Where(id => id >= 0).Select(GameModeKeys.Code)
            .Where(code => GameModeKeys.CanPick(code, true)).Distinct().ToList();
        Check(GameModeKeys.Code(0xB8) == 0xB8 && GameModeKeys.Code(0x9C) == 0x9C && GameModeKeys.Code(0x5C) == 0x5F
            && GameModeKeys.LightingIdOf(0xB8) == 0xB8 && GameModeKeys.LightingIdOf(0x5F) == 0x5C
            && GameModeKeys.CanPick(0xB8, true) && !GameModeKeys.CanPick(0xB8, false) && !GameModeKeys.CanPick(0x9C, false)
            && GameModeKeys.FromText("B89C5F", true).SequenceEqual(new[] { 0x5F, 0x9C, 0xB8 }) && GameModeKeys.FromText("B89C", false).Count == 0
            && g915xPicked.Count(code => code >= 0x53 && code <= 0x63) == 17 && g915xPicked.Count(code => code >= 0xB4 && code <= 0xBC) == 9
            && g915xPicked.All(code =>
                GameModeKeys.Bitmap(g915xControls, new[] { code }).Sum(bits => Convert.ToString(bits, 2).Count(bit => bit == '1')) == 1),
            "Game mode bitmap: the G915 X's numpad (usages), G keys and media keys (their lighting ids) are each one of its controls, and only on 0x4523");
        var g512xGamePicture = GameModeKeys.Picture(KeyLayout.Load("g512-x-75.json"), true);
        Check(GameModeKeys.Picture(KeyLayout.Load("g915-x.json"), true).CanPick(0xB8)
            && Enumerable.Range(0xA0, 33).All(id => !g512xGamePicture.CanPick(id)),
            "Game mode keys: G5 can be picked on the G915 X, none of the G512 X 75's light bar (ids in the G keys' range)");

        foreach (var file in new[] { "g515-tkl.json", "g915-tkl.json", "g915.json", "g915-x.json", "g915-x-tkl.json", "g815.json", "g512-x-75.json", "g316-x-98.json", "g316-x-75.json", "g-full.json", "g-60.json" })
        {
            var board = KeyLayout.Load(file);
            int keys = board.Rows.Sum(row => row.Split('|').Count(cell => !cell.StartsWith("_")));
            var keyIds = board.KeyIds();
            Check(keyIds.Count == keys && board.Ids.Length == board.Rows.Length, file + " has one key id per key");
            Check(keyIds.Where(i => i >= 0).All(i => (i >= 0x01 && i <= 0x6F) || (i >= 0x99 && i <= 0xFE)),
                file + " key ids are lighting ids");
        }
        // A negative height sits at the bottom of its row: the K380's ↑ over ↓, with ← and → beside ↓.
        using (var k380 = new KeyPicture(KeyLayout.Load("k380.json")))
        {
            var k380Names = KeyLayout.Load("k380.json").KeyNames();
            int up = k380Names.IndexOf("↑"), down = k380Names.IndexOf("↓"), left = k380Names.IndexOf("←"),
                rightControl = k380Names.LastIndexOf("Ctrl");
            Check(k380.XOf(up) == k380.XOf(down) && k380.YOf(down) > k380.YOf(up) && k380.YOf(left) == k380.YOf(down)
                && k380.YOf(up) < k380.YOf(rightControl) && k380.YOf(down) > k380.YOf(rightControl) && k380.HeightInKeys == 5.5f,
                "the K380's arrows: ↑ over ↓ in the bottom row's right corner, ← and → beside ↓; the top row half height");
        }
        var g815Layout = KeyLayout.Load("g815.json");
        var g815Names = g815Layout.Rows.SelectMany(row => row.Split('|')).Where(cell => !cell.StartsWith("_"))
            .Select(cell => cell.Split(':')[0]).ToList();
        Check(LayoutFiles.All(file => (KeyLayout.Load(file).Shaped ?? new string[0]).All(name =>
                KeyLayout.Load(file).Rows.Any(row => row.Split('|').Any(cell => cell.Split(':')[0] == name))))
            && g815Layout.Shaped.Length == 12 && g815Layout.KeyIds()[g815Names.IndexOf("Wheel")] == -1,
            "every shaped key is in its layout; the G815's volume roller has no lighting id");
        Check(LayoutFiles.All(file => KeyLayout.Load(file).KeyNames().Count == KeyLayout.Load(file).KeyIds().Count)
            && KeyboardKinds.G815.GameMode == GameModeSupport.Tested && KeyboardKinds.G915.GameMode == GameModeSupport.Experimental
            && KeyboardKinds.G915Tkl.GameMode == GameModeSupport.Experimental
            && KeyboardKinds.G515.GameMode == GameModeSupport.Tested && KeyboardKinds.G512X.GameMode == GameModeSupport.Experimental
            && KeyboardKinds.For(new FoundDevice { Name = "G915 X LIGHTSPEED TKL", Kind = "keyboard" }).GameMode
                == GameModeSupport.Experimental
            && KeyboardKinds.For(new FoundDevice { Name = "PRO X 60", Kind = "keyboard" }).GameMode == GameModeSupport.None,
            "Game mode: set on the G815 and the G515, experimental on the G915s, the G915 X models and the G512 X 75, none elsewhere");
        var borrowedTkl = KeyboardKinds.For(new FoundDevice { Name = "G515 RAPID TKL", Kind = "keyboard" }).Keys;
        var borrowed75 = KeyboardKinds.For(new FoundDevice { Name = "PRO X 75", Kind = "keyboard" }).Keys;
        Check(borrowedTkl.Shaped == null && borrowedTkl.Rows[0].StartsWith("Esc|") && borrowedTkl.Rows.Length == 7
            && borrowed75.Shaped == null && borrowed75.Rows[0].EndsWith("|F12") && !borrowed75.Ids[0].Contains("--")
            && borrowed75.KeyNames().Count == borrowed75.KeyIds().Count && borrowedTkl.KeyNames().Count == borrowedTkl.KeyIds().Count,
            "a keyboard that borrows the G515's or the G512 X 75's picture shows neither the top strip nor the knobs");
        Check(Devices.LinkUp(FakeHidpp.Hex("1001411001B440")) && !Devices.LinkUp(FakeHidpp.Hex("1001411041B440"))
            && Devices.LinkUp(FakeHidpp.Hex("1001414001B440")),
            "0x41: the link is down when bit 6 of the flags byte (after the protocol type) is set, whatever the protocol byte holds");
        Check(!KeyLayout.IsIso(-1) && !KeyLayout.IsIso(0) && !KeyLayout.IsIso(1) && KeyLayout.IsIso(2) && KeyLayout.IsIso(0x0D)
            && KeyLayout.IsIso(0x3E), "0x4540: 1 is ANSI, 2 and up have ISO's shape (Solaar), unknown stays ANSI");
        var turnedOff = LogitechSoftware.ApprovedValue(false, new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc));
        Check(LogitechSoftware.ApprovedValue(true, DateTime.UtcNow).SequenceEqual(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })
            && turnedOff.Length == 12 && turnedOff[0] == 3
            && BitConverter.ToInt64(turnedOff, 4) == new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc()
            && LogitechSoftware.Mentions(@"C:\Program Files\Logitech Gaming Software\LCore.exe /minimized", "LCore.exe")
            && !LogitechSoftware.Mentions(null, "LCore.exe")
            && LogitechSoftware.ByIds(new[] { "lgs", "Spooler", "ghub" }).Select(item => item.Id).SequenceEqual(new[] { "ghub", "lgs" })
            && LogitechSoftware.RunElevated(new[] { "--services", "delete", "ghub" }) != 0,
            "Services: Task Manager's startup values (02 on, 03 off with a FILETIME at byte 4), Run entries found by program, "
                + "and the elevated G-Lite acting only on its own list and commands");
        // The built ISO pictures were checked equal to the hand-made g515-tkl-iso.json and g213-iso.json they replaced.
        foreach (var file in LayoutFiles)
        {
            var isoBoard = KeyLayout.Load(file).Iso();
            int isoKeys = isoBoard.Rows.Sum(row => row.Split('|').Count(cell => !cell.StartsWith("_")));
            Check(isoBoard.KeyIds().Count == isoKeys && isoBoard.Ids.All(row => row.Split(' ').Length <= 40),
                file + " builds an ISO picture with one key id per key");
        }
        var g515Iso = KeyLayout.Load("g515-tkl.json").Iso();
        Check(g515Iso.Rows[5] == "Tab:1.5|Q|W|E|R|T|Y|U|I|O|P|[|]|_.25|Enter:1.25:2:.25|_.25|Del|End|PgDn"
            && g515Iso.Rows[6] == "Caps:1.75|A|S|D|F|G|H|J|K|L|;|'|#"
            && g515Iso.Rows[7] == "Shift:1.25|<>|Z|X|C|V|B|N|M|,|.|/|Shift:2.75|_1.25|↑" && g515Iso.Rows[8].Contains("|AltGr:1.25|")
            && g515Iso.Ids[5] == "28 11 17 05 12 14 19 15 09 0F 10 2C 2D 25 49 4A 4B"
            && g515Iso.Ids[6] == "36 01 13 04 06 07 08 0A 0B 0C 30 31 2F"
            && g515Iso.Ids[7] == "69 61 1A 18 03 16 02 0E 0D 33 34 35 6D 4F",
            "the G515's ISO picture: an L-shaped Enter from the Tab row with its id, # (2F), a short left Shift and <> (61), AltGr");
        var g213Iso = KeyLayout.Load("g213.json").Iso();
        Check(g213Iso.Rows[6] == "Caps:1.75|A|S|D|F|G|H|J|K|L|;|'|#|_4.75|4|5|6"
            && g213Iso.Ids[6] == "1 1 1 1 1 2 2 2 2 3 3 3 3 5 5 5" && g213Iso.Ids[7] == "1 1 1 1 1 1 2 2 2 2 3 3 3 4 5 5 5 5"
            && g213Iso.Zones && !KeyLayout.Load("g515-tkl.json").Zones,
            "on the G213's zones, # and <> take the zone of the key they replace or sit by");
        var isoIds = g515Iso.KeyIds();
        var ansiIds = KeyLayout.Load("g515-tkl.json").KeyIds();
        Check(isoIds.Contains(0x61) && isoIds.Contains(0x2F) && !isoIds.Contains(0x2E) && ansiIds.Contains(0x2E) && !ansiIds.Contains(0x61),
            "ISO has <> and the key next to Enter, ANSI has \\");
        Check(ansiIds.Where(id => id >= 0).Distinct().Count() == 87 && isoIds.Where(id => id >= 0).Distinct().Count() == 88,
            "the G515 has 87 lit keys in ANSI and 88 in ISO (its top strip is unlit)");
        Check(ansiIds.Contains(0x6F) && ansiIds.Contains(0x62) && ansiIds.Contains(0x6E), "Fn, Menu and AltGr have ids");

        var screen = new ScreenSettings
        {
            Monitor = @"\\.\DISPLAY2", Boost = 60, Interval = 300, Smooth = false, PauseOnBattery = false, PauseWhenLocked = false
        };
        screen.Keys[0x26] = 3;
        screen.Add();
        screen.Zones[4].Area = new System.Drawing.RectangleF(0.1f, 0.2f, 0.3f, 0.4f);
        var screenRoundTrip = ScreenSettings.FromText(screen.ToText());
        Check(screenRoundTrip.Monitor == screen.Monitor && screenRoundTrip.Boost == 60 && screenRoundTrip.Interval == 300
            && !screenRoundTrip.Smooth && !screenRoundTrip.PauseOnBattery && !screenRoundTrip.PauseWhenLocked
            && screenRoundTrip.Zones.Count == 5 && screenRoundTrip.Zones[4].Name == "Zone 5"
            && Math.Abs(screenRoundTrip.Zones[4].Area.Height - 0.4f) < 0.001f
            && screenRoundTrip.Keys[0x26] == 3, "screen setup round-trips through text");
        Check(ScreenSettings.FromText("garbage;zones:x").Zones.Count == 4 && ScreenSettings.FromText("ms:5000").Interval == 1000,
            "bad screen setup text falls back to defaults");
        Check(screen.Add() == -1, "at most five zones");
        var stripes = new ScreenSettings();
        stripes.Zones[1].Area = new System.Drawing.RectangleF(0.3f, 0.1f, 0.4f, 0.2f);
        stripes.Add();
        Check(Enumerable.Range(0, 5).All(i => Math.Abs(stripes.Zones[i].Area.X - i * 0.2f) < 0.001f
                && Math.Abs(stripes.Zones[i].Area.Width - 0.2f) < 0.001f)
            && Math.Abs(stripes.Zones[1].Area.Y - 0.1f) < 0.001f && Math.Abs(stripes.Zones[4].Area.Height - 0.35f) < 0.001f,
            "an added zone makes every zone an equal strip, left to right with the new one at the right, each keeping its height");
        screen.Remove(3);
        Check(screen.Zones.Count == 4 && screen.Keys[0x26] == 2, "removing a zone moves its keys to the zone before");
        Check(screen.ZoneOf(0x01, 0.1f) == 0 && screen.ZoneOf(0x01, 0.99f) == 3 && screen.ZoneOf(0x26, 0.1f) == 2,
            "keys go to the zone under them unless picked");
        Check(ScreenCapture.Boost(0x808080, 0) == 0xFFFFFF && ScreenCapture.Boost(0x050505, 50) == 0
            && ScreenCapture.Boost(0x804020, 0) == 0xFF7F3F,
            "boost keeps the hue and brightens to full");
        int boosted = ScreenCapture.Boost(0x806060, 100);
        Check((boosted & 0xFF) < 0x60 * 255 / 0x80, "boost adds saturation");
        Check(ScreenCapture.Blend(0x000000, 0xFF0000, 0.5) == 0x800000, "blend mixes halfway");

        var perKey = new FakeHidpp();
        var groups = new Dictionary<int, List<int>>
        {
            { 0xFF0000, Enumerable.Range(0x01, 20).ToList() }, { 0x0000FF, new List<int> { 0x61, 0x6F } }
        };
        Check(KeyLights.Present(perKey).Count == 94, "the fake reports 94 lighting ids");
        KeyLights.Send(perKey, groups);
        Check(perKey.Keys.Count == 22 && perKey.Keys[0x14] == 0xFF0000 && perKey.Keys[0x6F] == 0x0000FF && perKey.Frames == 1,
            "per-key colours go out in groups of 13 and end with a frame");
        var busyKeyboard = new FakeHidpp { BusyFrames = 3 };
        bool individualColors = true;
        KeyLights.SendColors(busyKeyboard, new Dictionary<int, int> { { 0x04, 0xFF0000 }, { 0x05, 0x00FF00 } }, ref individualColors);
        bool shownAfterWaiting = busyKeyboard.Frames == 1 && busyKeyboard.BusyFrames == 0 && individualColors;
        busyKeyboard.BusyFrames = 25;
        bool gaveUp = false;
        try { KeyLights.Send(busyKeyboard, new Dictionary<int, List<int>> { { 0x0000FF, new List<int> { 0x06 } } }); }
        catch (HidppError ex) { gaveUp = ex.Code == 8; }
        Check(shownAfterWaiting && gaveUp && busyKeyboard.Frames == 1 && busyKeyboard.BusyFrames == 5,
            "a busy fn 7 is sent again until the frame shows, and after 20 tries the error stands");
        Check(perKey.Call(perKey.FeatureIndex(0x4540), 0)[0] == 0x0D, "the fake keyboard reports a Swiss layout");

        // models/iso keeps each layout's ISO picture as a file to read; it isn't embedded, the app builds it with KeyLayout.Iso.
        var isoFolder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\models\iso");
        foreach (var file in LayoutFiles)
        {
            var builtIso = KeyLayout.Load(file).Iso();
            var path = System.IO.Path.Combine(isoFolder, file.Replace(".json", "-iso.json"));
            if (args.Contains("--record"))
            {
                System.IO.Directory.CreateDirectory(isoFolder);
                System.IO.File.WriteAllText(path, builtIso.ToJson(), new System.Text.UTF8Encoding(false));
            }
            var kept = System.IO.File.Exists(path) ? KeyLayout.Parse(System.IO.File.ReadAllText(path)) : null;
            Check(kept != null && kept.Rows.SequenceEqual(builtIso.Rows) && kept.Ids.SequenceEqual(builtIso.Ids)
                && kept.Zones == builtIso.Zones && kept.Name == builtIso.Name
                && (kept.Shaped ?? new string[0]).SequenceEqual(builtIso.Shaped ?? new string[0]),
                "models/iso/" + System.IO.Path.GetFileName(path) + " is the ISO picture built from " + file
                    + " (run build\\selftest.exe --record after changing a layout)");
        }

        using (var stepped = new Slider { Stops = KeyboardKinds.G815.BrightnessLevels, Value = 100 })
        {
            stepped.SetValue(40);
            int dragged = stepped.Value;
            stepped.SetValue(90);
            Check(dragged == 50 && stepped.Value == 100, "a slider with stops takes the nearest one (the G815's brightness levels)");
        }

        // --only g815,headset: the checks above, and only these traces.
        int onlyAt = Array.IndexOf(args, "--only");
        var only = onlyAt < 0 ? null : args.Skip(onlyAt + 1).Take(1).SelectMany(names => names.Split(',')).ToArray();
        var traceFailures = Traces.Run(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\tests"),
            args.Contains("--record"), only);
        foreach (var failure in traceFailures) Console.WriteLine("FAIL " + failure);
        if (traceFailures.Count > 0) return 1;
        foreach (var trace in System.IO.Directory.GetFiles(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\tests"), "*.txt"))
            Check(!System.IO.File.ReadAllText(trace).Contains("\" (cut)"),
                System.IO.Path.GetFileName(trace) + " shows no status cut short (shorten the text, or make room in the footer)");
        Console.WriteLine(only == null ? "selftest ok" : "selftest ok, but of the traces only " + string.Join(", ", only) + " ran");
        return 0;
    }
}

// A direct drive wheel's features, each answering with 32 bytes (docs/research/rs50.md, section 2).
class FakeDirectDrive : Hidpp
{
    static readonly int[] Features = { 0x0001, 0x0003, 0x0005, 0x00C3, 0x8040, 0x807A, 0x807B, 0x80A3, 0x80A4, 0x80B1, 0x80D0, 0x8120, 0x8123,
        0x8127, 0x812C, 0x8130, 0x8132, 0x8133, 0x8134, 0x8135, 0x8136, 0x8137, 0x8138, 0x8139, 0x8140, 0x1B30 };

    public FakeDirectDrive() : base(false) { }

    protected override byte[] Send(byte featureIndex, int fn, byte[] parameters)
    {
        var reply = new byte[32];
        if (featureIndex == 0) reply[0] = (byte)(Array.IndexOf(Features, parameters[0] << 8 | parameters[1]) + 1);
        else if (Features[featureIndex - 1] == 0x0001 && fn == 0) reply[0] = (byte)Features.Length;
        else if (Features[featureIndex - 1] == 0x0001)
        {
            reply[0] = (byte)(Features[parameters[0] - 1] >> 8);
            reply[1] = (byte)Features[parameters[0] - 1];
        }
        else { reply[0] = 2; reply[31] = 0xAB; }
        return reply;
    }
}

// A keyboard with two custom effect slots, for the report; -1 for a feature list that doesn't answer.
class FakeEffectSlots : Hidpp
{
    static readonly int[] Ids = { 0x0000, 0x0001, 0x0003, 0x00D0, 0x8071 };
    public int UploadVersion, SlotReads;

    public FakeEffectSlots() : base(false) { }

    public override void Dispose() { }

    protected override byte[] Send(byte feature, int fn, byte[] parameters)
    {
        var reply = new byte[16];
        int id = Ids[feature];
        if (id == 0x0000) reply[0] = (byte)Math.Max(0, Array.IndexOf(Ids, parameters[0] << 8 | parameters[1]));
        else if (id == 0x0001 && UploadVersion < 0) throw new HidppError(2, "HID++ error 0x02");
        else if (id == 0x0001 && fn == 0) reply[0] = (byte)(Ids.Length - 1);
        else if (id == 0x0001)
        {
            int listed = Ids[parameters[0]];
            reply[0] = (byte)(listed >> 8);
            reply[1] = (byte)listed;
            reply[3] = (byte)(listed == 0x00D0 ? UploadVersion : 0);
        }
        else if (id == 0x0003) reply[0] = (byte)(fn == 0 ? 2 : 8);
        else if (id == 0x8071 && fn == 0 && parameters[0] == 0xFF && parameters[2] == 1) SlotReads++;
        else throw new HidppError(2, "HID++ error 0x02");
        return reply;
    }
}

class Recorder : Hidpp
{
    public readonly FakeMouse Inner;
    readonly Hidpp inner;
    readonly Dictionary<byte, int> ids = new Dictionary<byte, int>();
    public readonly List<Tuple<int, int, byte[]>> Calls = new List<Tuple<int, int, byte[]>>();

    public Recorder(Hidpp inner) : base(false) { this.inner = inner; Inner = inner as FakeMouse; }

    public override void Dispose() { }

    protected override byte[] Send(byte feature, int fn, byte[] parameters)
    {
        var reply = inner.Call(feature, fn, parameters);
        if (feature == 0) { if (reply[0] != 0) ids[reply[0]] = parameters[0] << 8 | parameters[1]; }
        else Calls.Add(Tuple.Create(ids.ContainsKey(feature) ? ids[feature] : -1, fn, parameters));
        return reply;
    }
}
