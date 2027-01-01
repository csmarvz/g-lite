using System;
using System.Linq;
using System.Windows.Forms;

class DeviceTable
{
    public Func<FoundDevice, bool> Matches;
    public Type Screen;
    public Func<FoundDevice, Hidpp, Control> Make;
    public Func<FoundDevice, Hidpp> Fake;

    public static readonly DeviceTable[] All =
    {
        new DeviceTable { Matches = found => found.IsG515, Screen = typeof(KeyboardPage),
            Make = (found, fake) => new KeyboardPage(found, fake, KeyboardKinds.G515) },
        new DeviceTable { Matches = found => found.IsG915, Screen = typeof(KeyboardPage),
            Make = (found, fake) => new KeyboardPage(found, fake,
                found.Name.ToUpper().Contains("TKL") ? KeyboardKinds.G915Tkl
                : found.Name.ToUpper().Contains("G815") ? KeyboardKinds.G815
                : KeyboardKinds.G915),
            Fake = found => new FakeG915 { ButtonSlots = found.Name.ToUpper().Contains("TKL") ? 15 : 8 } },
        new DeviceTable { Matches = found => found.IsG512X, Screen = typeof(KeyboardPage),
            Make = (found, fake) => new KeyboardPage(found, fake, KeyboardKinds.G512X),
            Fake = found => FakeG915.G512XAnalog() },
        new DeviceTable { Matches = found => found.IsRgbKeyboard, Screen = typeof(KeyboardPage),
            Make = (found, fake) => new KeyboardPage(found, fake, KeyboardKinds.For(found)),
            Fake = found => found.Name.ToUpper().Contains("G915 X") ? FakeG915.G915X()
                : found.Name.ToUpper().Contains("RAPID") ? FakeG915.RapidTklReport()
                : found.Name.ToUpper().Contains("PRO X TKL") ? FakeG915.ProXTkl()
                : found.Name.ToUpper().Contains("G715") ? FakeG915.G715()
                : found.Name.ToUpper().Contains("G316 X") ? FakeG915.G316X() : FakeG915.G512X() },
        new DeviceTable { Matches = found => found.IsLedKeyboard, Screen = typeof(ZonesPage),
            Make = (found, fake) => new ZonesPage(found, fake),
            Fake = found => found.ShortName.ToUpper().StartsWith("G413") ? FakeSpeaker.G413Silver()
                : found.ShortName.ToUpper() == "G213" ? new FakeSpeaker { Count = 6, G213 = true }
                : found.Has(0x8080) ? FakeSpeaker.G512()
                : new FakeSpeaker { Count = 2 } },
        new DeviceTable { Matches = found => found.IsG510, Screen = typeof(G510Page),
            Make = (found, fake) => new G510Page(found, fake),
            Fake = found => found.IsG19 ? FakeG510.G19() : found.IsG710 ? FakeG510.G710() : new FakeG510() },
        new DeviceTable { Matches = found => found.IsG29, Screen = typeof(WheelPage),
            Make = (found, fake) => new WheelPage(found, fake),
            Fake = found => new FakeWheel() },
        new DeviceTable { Matches = found => found.IsRs50, Screen = typeof(DirectDrivePage),
            Make = (found, fake) => new DirectDrivePage(found, fake),
            Fake = found => new FakeRs50() },
        new DeviceTable { Matches = found => found.IsG9x, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G9xMouse(G9xModel.G9x)),
            Fake = found => new FakeG9x() },
        new DeviceTable { Matches = found => found.IsG5, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, G5Mouse.G5()),
            Fake = found => FakeG9x.Short(0x82) },
        new DeviceTable { Matches = found => found.IsG9, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G9xMouse(G9xModel.G9)),
            Fake = found => FakeG9x.G9() },
        new DeviceTable { Matches = found => found.IsG500, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G9xMouse(found.G500Model)),
            Fake = found => found.G500Model == G9xModel.G700 ? FakeG9x.G700() : found.G500Model == G9xModel.G700s ? FakeG9x.G700s() : FakeG9x.G500s() },
        new DeviceTable { Matches = found => found.IsG600, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G600Mouse()),
            Fake = found => new FakeG600() },
        new DeviceTable { Matches = found => found.IsG300, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G300Mouse()),
            Fake = found => new FakeG300() },
        new DeviceTable { Matches = found => found.IsG602, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new G602Mouse()),
            Fake = found => new FakeG602() },
        new DeviceTable { Matches = found => found.IsMouse && found.Has(0x2202), Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new HidppMouse()),
            Fake = found => found.WirelessId == 0x40B8 ? FakeMouse.Dex() : found.WirelessId == 0x40BD ? FakeMouse.Superstrike()
                : found.WirelessId == 0x40BB ? FakeMouse.G305XSuperlight() : FakeMouse.ProX2() },
        new DeviceTable { Matches = found => found.IsMouse, Screen = typeof(MousePage),
            Make = (found, fake) => new MousePage(found, fake, new HidppMouse { NoLight = found.IsG604, HasEffectSlots = found.IsG502XPlus }),
            Fake = found => FakeMouse.For(found) },
        new DeviceTable { Matches = found => found.IsG560, Screen = typeof(ZonesPage),
            Make = (found, fake) => new ZonesPage(found, fake),
            Fake = found => new FakeSpeaker() },
        new DeviceTable { Matches = found => found.IsPowerplay, Screen = typeof(ZonesPage),
            Make = (found, fake) => new ZonesPage(found, fake),
            Fake = found => FakeSpeaker.Powerplay() },
        new DeviceTable { Matches = found => found.IsLight, Screen = typeof(LightPage),
            Make = (found, fake) => new LightPage(found, fake),
            Fake = found => new FakeLight() },
        new DeviceTable { Matches = found => found.IsMicrophone, Screen = typeof(MicPage),
            Make = (found, fake) => new MicPage(found, fake),
            Fake = found => found.Has(0x8370) ? FakeMicrophone.YetiGX() : FakeMicrophone.YetiOrb() },
        new DeviceTable { Matches = found => found.IsA50X, Screen = typeof(A50XPage),
            Make = (found, fake) => new A50XPage(found, fake),
            Fake = found => new FakeA50X() },
        new DeviceTable { Matches = found => found.IsA30, Screen = typeof(A30Page),
            Make = (found, fake) => new A30Page(found, fake),
            Fake = FakeA30.For },
        new DeviceTable { Matches = found => found.IsBridgedHeadset, Screen = typeof(ProX2Page),
            Make = (found, fake) => new ProX2Page(found, fake),
            Fake = found => found.IsG522 ? new FakeG522() : new FakeProX2() },
        new DeviceTable { Matches = found => found.IsG735, Screen = typeof(G735Page),
            Make = (found, fake) => new G735Page(found, fake),
            Fake = found => new FakeG735() },
        new DeviceTable { Matches = found => found.IsHeadset, Screen = typeof(HeadsetPage),
            Make = (found, fake) => new HeadsetPage(found, fake),
            Fake = FakeHeadset.For },
    };

    public static readonly DeviceTable Other = new DeviceTable { Matches = OtherDevice.Supports, Screen = typeof(OtherDevicePage),
        Make = (found, fake) => new OtherDevicePage(found, fake),
        Fake = FakeOther.For };

    public static DeviceTable For(FoundDevice found)
    {
        if (found.Asleep) return null;
        if (!found.IsG) return Other.Matches(found) ? Other : null;
        return All.FirstOrDefault(entry => entry.Matches(found));
    }
}
