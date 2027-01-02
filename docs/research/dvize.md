# DviZe.Logitech compared with G-Lite

[DviZe.Logitech](https://github.com/kwerty/DviZe.Logitech) (C#, GPL-3.0: facts only), read on 2027-01-01 at 9e1bba7, nothing run (#80). It doesn't say what was tried on a real device, so neither does this page unless another source is named. What to do about it is in [TODO.md](../TODO.md).

## Batteries

- 0x1F20 fn 0 and its event, flags in byte 2: bit 0 the headset is linked, bit 1 charging, bit 2 charging complete (from version 3). [OpenLogi](https://github.com/AprilNEA/OpenLogi)'s `adc_measurement.rs` has the same link bit, and error 05 from a real G733 that was off. A PRO X Wireless's dongle (0ABA) answers the same while the headset is off or not linked: 0x8300 fn 0, 0x1F20 fn 0 and 1 and 0x8310 fn 0 all gave error 05 (G-Lite's log, 2027-01-02). Its dongle unplugged for about 20 s and plugged in again, the battery came back without Scan devices (#69). The error doesn't tell off from not linked yet; since then the log has when the headset stops and starts answering. `Devices.HeadsetLevel` and `HeadsetCharging` since 2027-01-01; before, G-Lite compared the whole byte with 3.
- 0x1000: a level of 0 means unknown in any state but discharging; status 3 is full. OpenLogi says so too, citing the Linux driver. No report of ours shows a 0x1000 device charging.
- Voltage: a straight line from 3500 to 4100 mV reads high at the low end. `FoundDevice.FromVolts` (0x1001) has Solaar's curve since 2027-01-01; `FromHeadsetVolts` (0x1F20) keeps the line, except for the G733 0AB5, which since 2027-01-02 has G HUB's own curve (`battery_0ab5.xml`), as control-logitech shortened it (`bateria.rs`, under 0.6 points off; MIT): G HUB showed 7% at 3667 mV, where the line gave 27. It has the charging curve too, not used here: up to 4424 mV (86%), then the voltage falls until full at 4234. The voltage drops a few millivolts when the volume goes up, so it averages five readings; G-Lite shows each one. Solaar's measured curve, as OpenLogi has it: 4186 mV 100%, 4067 90, 3989 80, 3922 70, 3859 60, 3811 50, 3778 40, 3751 30, 3717 20, 3671 10, 3646 5, 3579 2, 3500 0. By it 3717 mV is 20%, where the line shows 36. DviZe has a curve per model: this one is close to its curves of the G502 LIGHTSPEED, G Pro Wireless, G703, G535 and G733 (0AB5), but worse than the line for the G533, G933, G935, G733 (0AFE) and PRO X Wireless.
- 0x1004 status 4 and 5: error and charging wirelessly in DviZe, charging slowly and invalid battery in OpenLogi. Not settled.

## Receivers: 0x1895

The PRO X3 SUPERSTRIKE's receiver (C54F; the mouse is 40BE, C0A9 on its cable) speaks HID++ 2.0 and announces its devices through 0x1895, in DviZe and in G HUB's code. `Devices.ScanPort` takes a port that answers the 2.0 ping at FF for one device and doesn't look at slots 1 to 6, so the mouse probably isn't found without its cable. No report of ours has this receiver.

- Event 0: device gone, `<index> <type>`. Event 1: device, `<index> <protocol> <flags> <wireless id, little-endian>`; flags: the low nibble is the kind, bit 6 the link down. Both from index FF.
- fn 2 announces all, fn 3 reads the reporting, fn 4 `03` turns it on.

## 0x8071

- The effects for all the lights at once are a list of their own, cluster `FF`: fn 0 `FF FF 00` counts them in byte 7, fn 0 `FF <n> 00` describes each as in a cluster, fn 1 `FF <n> <10 parameters> 01` plays one. Our reports count 6 on the G515, 4 on the G515 RAPID, 5 on the G502 X PLUS and G705, 8 on the G915 X, 0 on the G203 LIGHTSYNC, G305 X, G815 and Yeti Orb. G-Lite's reports read the list, and the G515's screen plays Pulsar Point (0x18) from it: index 4 on a [real one](../reports/g515-40b4-20270101-2328.txt). By DviZe's and G HUB's tables it should hold the G705's Color wave (0x16) and the G502 X PLUS's Wave (0x04). The Litra Beam LX's "cluster 1", whose effects lit nothing ([Litra.md](../Litra.md)), may be this list, to be played with `FF`.
- Effect ids: 0C stored custom, 0D Kitt, 0E Blend, 0F and 10 signature frames (active, inactive), 11 snipe pulse, 12 neural wave, 13 host streaming, 14 HSV breathing, 18 and 19 signature (active, inactive), 1A and 1B fixed signature (active, inactive), 1C key travel glow.
- Parameters by position: 0E period 6 to 7 little-endian, intensity 8. 0D colour 0 to 2, overlap % 3, period 4 to 5, background 6 to 8, brightness 9. 18 and 19 colours 0 to 2 and 3 to 5, period 6 to 7, intensity 8, choice 9 (on the G512 X 75: 1 Kitt, 2 Neon, 3 Outer Space).
- fn 8 `01 01` on an idle G915 TKL makes it report active, then idle again within about a second; setting the idle times first (fn 7) restarts its timers. G-Lite's G515 watch claims the lights without fn 7.
- fn 5's flags, bit 0: the device sends effect sync events. `MouseProtocol.SetRgbLight` sets it (`01 03 05`) and does nothing with them; the keyboards send `01 03 04`.

### Effects in step across devices

Event fn 0 `<cluster> <elapsed ms>`, once asked for with fn 5's bit 0. The drift is the PC's clock in ms modulo the period, less the elapsed time, the shorter way round; under 3% of the period it's left. fn 6 `<cluster> 00 <signed ms>` corrects it. On 0x8070 from version 1 (the G560 and G733 have 0): fn 8 `01 01` asks for the event, fn 13 `<zone> <signed ms>` corrects. Bit 0x4000 of an effect's capabilities says it can be kept in step. The G915, G913 and their TKLs swap the keys' and logo's clusters in the event and the correction only. It works only while G-Lite holds the lights, so never for a saved lighting. How often the events come isn't said.

## Ids G-Lite's notes lack

- Wireless: 1024 M310, 1025 M510, 101D M505, 2010 K800, 4008 M185 (M225), 4009 M315 (M235), 400A M325, 400F K750, 4016 K330, 4019 M187, 4024 K400, 4054 M187 Gen 2, 4055 M185/M235/M310, 4075 K470, 4077 K540e, 4091 M185/M220. Receiver: C53B Unifying.
- Extended model id (0x0003 fn 0 byte 13): C084 2 and 3 G203, 4 G103, others G102; C092 1, 3, 5, 6, 7 and 9 G102 LIGHTSYNC, others G203; C09D 1, 3, 5 and 9 G102 LIGHTSYNC, others G203.
- Behind a wheel base, by 0x0003's accessory id: 1 RS PlayStation Rim, 2 RS Xbox Rim, 3 RS PC Rim, 4 RS50 Drive, 5 RS Shifter & Handbrake, 0B RS Pedals, 0C RS H-Shifter.
- C52B and the G203/G102 LIGHTSYNC can hold an answer back until the next command; DviZe pings after each one.
