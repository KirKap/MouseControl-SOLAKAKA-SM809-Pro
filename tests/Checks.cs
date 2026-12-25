using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
public static class Checks
{
    static int total;
    public static void Is(bool ok, string name)
    {
        if (!ok)
            throw new Exception("FAIL: " + name);
        total++;
    }
    static void Reject(Action a, string test)
    {
        bool rejected = false;
        try
        {
            a();
        }
        catch (Exception)
        {
            rejected = true;
        }
        Is(rejected, test);
    }
    static DeviceStatus Device(int id = 32926)
    {
        return DeviceStatus.Parse(id, 257, new byte[] { 4, 1, 1, 2, 99, 0, 2, 0, 1, 17 });
    }
    static void Frames()
    {
        var p = Profile.Defaults(true);
        var all = new Protocol().Build(p, Part.All);
        Is(all.Select(x => x[0]).SequenceEqual(new[] { 1, 1, 2, 2, 3, 4, 5, 8, 7, 6 }), "packet order");
        Is(all[0].SequenceEqual(new[] { 1,  2, 2, 44, 16, 1, 0,   16,  2, 0,   16, 4, 0,   64, 2, 0,
                                        64, 3, 0, 48, 16, 2, 128, 148, 1, 112, 8,  7, 112, 0,  31 }),
           "first button report");
        Is(all[1].SequenceEqual(new[] { 1,  3, 18, 178, 112, 0,  32,  16, 16, 0,  112, 0, 34, 112, 0, 35,
                                        16, 8, 0,  112, 0,   36, 112, 0,  37, 16, 32,  0, 16, 64,  0 }),
           "full second report");
        var classic = new Protocol().Build(Profile.Defaults(false), Part.Buttons);
        Is(classic[1].Skip(4).SequenceEqual(new[] { 112, 0,   30, 16, 16,  0, 112, 0,   33,  112, 0,   32,  16, 8,
                                                    0,   112, 0,  35, 112, 0, 34,  255, 255, 255, 255, 255, 255 }),
           "classic remap + padding");
        Is(all[2].Skip(4).Take(18).SequenceEqual(
               new[] { 1, 63, 11, 0, 15, 0, 23, 0, 31, 0, 63, 0, 159, 0, 255, 255, 255, 255 }),
           "PAW3311 dpi");
        Is(all[3][2] == 18 && all[2].Skip(4).SequenceEqual(all[3].Skip(4)), "linked axes");
        Is(all[4].Skip(4).Take(3).SequenceEqual(new[] { 255, 0, 0 }), "color order");
        Is(all[5][4] == 2 && all[5].Skip(5).All(v => v == 0), "500 Hz");
        Is(all[7][5] == 1 && all[8][4] == 20, "sync and power");
        Is(all.All(a => a.Length == 31 && ((a.Sum() - a[3] + 6) & 255) == a[3]), "checksums");
        p.Mode = 15;
        p.RGB = "#FF1616";
        var single = new Protocol().Build(p, Part.Light).Single();
        Is(single.Take(11).SequenceEqual(new[] { 6, 2, 1, 52, 255, 15, 0, 0, 255, 22, 22 }), "custom rgb");
        p.Full = false;
        Reject(() => new Protocol().Build(p, Part.Light), "unsupported lighting");
        p = Profile.Defaults(true);
        foreach (var entry in Catalog.Codes)
        {
            p.Buttons[0] = entry.Key;
            Is(new Protocol().Build(p, Part.Buttons) [0].Skip(25).Take(3).SequenceEqual(
                   entry.Value.Select(x => (int)x)),
               entry.Key);
        }
        p.Buttons[0] = "key:7:9";
        Is(p.Label(0) == "Ctrl + Shift + Alt + F", "shortcut");
        p.Buttons[11] = "Отключить";
        Reject(() => p.Validate(), "main button");
        p = Profile.Defaults(true);
        p.Dpi[0] = 24001;
        Reject(() => p.Validate(), "DPI bound");
        p.Dpi[0] = 100;
        Reject(() => new Protocol().Build(p, Part.Dpi), "legacy 100 DPI blocked on write");
        Is(new Protocol().Build(p, Part.Light).Count == 1, "legacy local profile still usable");
        p.Dpi[0] = 200;
        p.Dpi[5] = 24000;
        Is(new Protocol().Build(p, Part.Dpi) [0][16] == 239, "max dpi");
        var reset = new Protocol().Reset().Single();
        Is(reset[0] == 15 && reset[4] == 255 && reset.Length == 31, "reset command");
        var wrap = new Protocol();
        int last = 0;
        for (int n = 0; n < 256; n++)
            last = wrap.Build(p, Part.Light) [0][1];
        Is(last == 1, "sequence wrap");
    }
    static void Macros()
    {
        var m = new Macro { Name = "Тест", Count = 9 };
        m.Steps.Add(new Step { Code = 224, Delay = 500 });
        m.Steps.Add(new Step { Code = 6, Delay = 85 });
        m.Steps.Add(new Step { Code = 6, Kind = "up", Delay = 4095 });
        m.Steps.Add(new Step { Code = 224, Kind = "up" });
        m.Steps.Add(new Step { Kind = "x", Code = -9 });
        m.Steps.Add(new Step { Kind = "y", Code = 30 });
        m.Steps.Add(new Step { Kind = "wait", Delay = 120 });
        m.Steps.Add(new Step { Code = 241 });
        m.Steps.Add(new Step { Code = 241, Kind = "up" });
        Is(m.Pack().SequenceEqual(new byte[] { 33,  244, 1, 48, 85, 6,   191, 255, 6, 160, 0,   1, 64, 0,
                                               247, 80,  0, 30, 0,  120, 0,   16,  0, 2,   144, 0, 2 }),
           "macro byte stream");
        var p = new Profile();
        p.Macros.Add(m);
        p.Buttons[15] = "macro:" + m.Id;
        var parts = new Protocol().Build(p, Part.Buttons);
        Is(parts.Count == 5 && parts[2][0] == 17 && parts[3][0] == 16 && parts[4][2] == 18,
           "erase and multipart macro");
        Is(parts[3].Length == 32 && parts[3][5] == 12 && parts[3][4] == 26 && parts[4][4] == 3, "slot 16 remap");
        Is(parts[0][16] == 144 && parts[0][17] == 44 && parts[0][18] == 9, "repeat binding");
        Is(parts.Skip(3).SelectMany(x => x.Skip(6).Take(x[4] - 1)).Select(x => (byte)x).SequenceEqual(m.Pack()),
           "round trip");
        p.Buttons[16] = "macro:" + m.Id;
        Reject(() => p.Validate(), "scroll binding guard");
        p.Buttons[16] = "Прокрутка вверх";
        m.Steps.RemoveAt(8);
        Reject(() => m.Pack(), "stuck key");
        m.Steps = Enumerable.Range(0, 125).Select(i => new Step { Kind = "wait", Delay = 1 }).ToList();
        Is(new Protocol().Build(p, Part.Buttons).Last()[2] == 239, "15 fragments");
        m.Steps.Add(new Step { Kind = "wait" });
        Reject(() => new Protocol().Build(p, Part.Buttons), "overlong macro");
    }
    static void Hub()
    {
        var p = Profile.Defaults(true);
        p.Buttons[9] = "Левый клик";
        p.Buttons[11] = "key:128:7";
        var first = new Protocol().Build(p, Part.Buttons)[0];
        Is(Protocol.HasLeftClick(true, first) && !Protocol.HasLeftClick(false, first), "New only left click reassignment");
        p.Buttons[0] = "Левый клик";
        p.Buttons[9] = "key:0:4";
        Reject(() => p.Validate(), "alternate cannot disappear with the side panel");
        first[19] = 0;
        Is(!Protocol.HasLeftClick(true, first), "reject unsafe partial button table");
        p.Buttons[9] = "Левый клик";
        for (int i = 0; i < 8; i++)
        {
            p.Buttons[1] = "key:0:" + (224 + i);
            Is(p.Binding(1).SequenceEqual(new byte[] {112, (byte)(1 << i), 0}), "standalone modifier " + i);
            p.Buttons[1] = "key:" + (1 << i) + ":10";
            Is(p.Binding(1)[1] == (1 << i) && p.Label(1).Contains(" + G"), "modifier chord " + i);
        }
        p.Buttons[1] = "key:64:0";
        Is(p.Label(1) == "AltGr", "standalone right alt");
        var m = new Macro { Name = "Steps", Folder = "MMO", Mode = 4 };
        m.Steps.AddRange(new[] {new Step { Code = 228, Delay = 8 }, new Step { Code = 241, Delay = 30 },
            new Step { Kind = "up", Code = 241, Delay = 4095 }, new Step { Kind = "wheel", Code = 1, Delay = 263 },
            new Step { Kind = "wheel", Code = -1, Delay = 10 }, new Step { Kind = "up", Code = 228 }});
        byte[] bytes = m.Pack(true);
        Is(bytes.Skip(9).Take(6).SequenceEqual(new byte[] {97,7,1,96,10,255}), "wheel direction and delay");
        Reject(() => m.Pack(false), "no inferred Classic wheel opcode");
        var converted = Profile.Defaults(false);
        converted.Buttons[8] = "macro:" + m.Id;
        converted.SelectPanel(true);
        converted.ResetMacroBindings(m);
        Is(m.RequiresNewVersion && converted.Buttons[8] == Profile.Defaults(false).Buttons[8], "reset incompatible shared macro");
        m.SetTiming(35);
        m.SetTiming(47);
        Is(m.Steps.Take(5).All(s => s.Delay == 47) && m.Steps.Last().Delay == 0, "standard timing");
        m = Store.Copy(m);
        m.SetTiming(null);
        Is(bytes.SequenceEqual(m.Pack(true)), "restore timing after reopening");
        p.Macros.Add(m);
        p.Buttons[11] = p.Buttons[15] = "macro:" + m.Id;
        Reject(() => new Protocol().Build(p, Part.Buttons), "protect shared slot 12");
        p.Buttons[15] = "DPI −";
        p.Buttons[4] = "macro:" + m.Id;
        p.Buttons[8] = "burst:16:0";
        var doc = HubProfile.Create(p);
        Is(doc.modelId == "19" && doc.profile.data.bindings["11"].value.SequenceEqual(new[]{144,76,0}),
           "Hub model and left macro");
        Is(doc.profile.data.macros[0].macro.events[1].button == 2 &&
           doc.profile.data.macros[0].macro.events[3].deltaY == -1, "Hub mouse and wheel conversion");
        var json = new System.Web.Script.Serialization.JavaScriptSerializer();
        var data = json.Serialize(doc);
        var copy = HubProfile.Parse(data);
        Is(copy.Macros.Count == 1 && copy.Macros[0].Pack().SequenceEqual(bytes), "Hub shared macro round-trip");
        Is(new Protocol().Build(p, Part.All).SelectMany(x => x).SequenceEqual(
           new Protocol().Build(copy, Part.All).SelectMany(x => x)), "Hub round trip all HID packets");
        Reject(() => HubProfile.Parse(data.Replace("\"19\"", "\"27\"")), "wrong Hub model");
        Reject(() => HubProfile.Parse(data.Replace("\"deltaY\":-1", "\"deltaY\":-2")), "bad wheel direction");
        doc.profile.data.bindings["11"].value[1] = 72;
        Reject(() => HubProfile.Parse(json.Serialize(doc)), "reject mismatched macro pointer");
        Reject(() => DriverExport.Create(p), "legacy export rejects unlocked left key");
        p.Buttons[11] = "Левый клик";
        Reject(() => DriverExport.Create(p), "legacy export rejects wheel");
        p.Buttons[15] = "macro:" + m.Id;
        Reject(() => HubProfile.Create(p), "Hub forbids macro on button 16");
        p.Buttons[15] = "DPI −";
        var cfg = new Settings();
        var file = new MacroArchive { Format = MacroArchive.Schema, Items = new List<Macro> { m } };
        file.AppendTo(cfg);
        Is(cfg.Library.Count == 1 && cfg.Library[0].Id != m.Id && cfg.Library[0].Folder == "MMO",
           "library import retains folder and isolates IDs");
        file.Items.Add(new Macro { Count = 0 });
        Reject(() => file.AppendTo(cfg), "invalid library refused");
        Is(cfg.Library.Count == 1, "no partial library import");
        p.Buttons[0] = "key:0:145";
        Is(p.Binding(0).SequenceEqual(new byte[] {112, 0, 145}), "Lang2 direct key");
        m.Steps = new List<Step> { new Step { Code = 145 }, new Step { Kind = "up", Code = 145 } };
        Reject(() => m.Pack(), "Hub treats Lang2 as Shift inside macros");
        int[] international = { 100, 133, 135, 136, 137, 138, 139, 144 };
        m.Steps = international.SelectMany(k => new[] {
            new Step { Code = k }, new Step { Kind = "up", Code = k }
        }).ToList();
        var internationalDoc = HubProfile.Create(p);
        Is(internationalDoc.profile.data.macros[0].macro.events.Where(x => x.type == "keydown")
            .Select(x => x.code).SequenceEqual(new[] { "IntlBackslash", "NumpadComma", "IntlRo", "KanaMode",
                "IntlYen", "Convert", "NonConvert", "Lang1" }), "Hub non-US keyboard codes");
        Is(HubProfile.Parse(json.Serialize(internationalDoc)).Macros.Single().Pack().SequenceEqual(m.Pack()),
           "Hub international macro round-trip");
        m.Steps = Enumerable.Range(0,120).Select(i => new Step { Kind = "wheel", Code = 1 }).ToList();
        Is(HubProfile.Create(p).profile.data.macros[0].macro.events.Count == 120, "Hub 120 events");
        m.Steps.Add(new Step { Kind = "wheel", Code = 1 });
        Reject(() => HubProfile.Create(p), "Hub over 120 events");
        Is(Editor.MouseUsage(MouseButton.Left) == 240 && Editor.MouseUsage(MouseButton.Right) == 241 &&
           Editor.MouseUsage(MouseButton.Middle) == 242 && Editor.MouseUsage(MouseButton.XButton1) == 243 &&
           Editor.MouseUsage(MouseButton.XButton2) == 244, "WPF button numbering");
    }
    static void Mock()
    {
        Is(MouseHid.Matches(@"\\?\hid#vid_04f3&pid_809e&mi_01&col07#123"), "USB path");
        Is(MouseHid.Matches(@"\\?\HID#{00001812}_Dev_VID&000204F3_PID&026D_REV&0111#123"), "BLE path");
        Is(!MouseHid.Matches(@"\\?\hid#vid_25a7&pid_fa08&mi_01&col01#123"), "unrelated mouse");
        Is(!MouseHid.Matches(@"\\?\hid#vid_04f3&pid_809ee&mi_01#123"), "strict PID");

        foreach (int id in new[] { 621, 622, 623, 32925, 32926, 32927 })
        {
            var d = Device(id);
            string mode = id == 621 || id == 32925 ? "Bluetooth" : id == 622 || id == 32926 ? "USB" : "2.4G";
            Is(d.Transport == mode, "reported connection " + mode);
            string path =
                (mode == "Bluetooth" ? @"\\?\HID#{00001812}_Dev_VID&000204F3_PID&" : @"\\?\hid#vid_04f3&pid_") +
                id.ToString("X4") + "&col01#abc";
            Is(MouseHid.PathId(path) == id, "Windows path maps to " + mode + " " + id);
            Is(d.Full == (id >= 32925) && d.Ready && d.Level == 2 && d.Rate == 500 && d.Power == "99%",
               "status " + id);
            var p = Profile.Defaults(d.Full);
            var packets = new Protocol().Build(p, Part.All);
            int count = 0, progress = 0;
            Protocol.Transmit(d, p, packets,
                              (pid, bytes, r) =>
                              {
                                  Is(!r && pid == id, "target");
                                  count++;
                                  return count >= 3;
                              },
                              (i, n) => progress = i,
                              x =>
                              {});
            Is(progress == 10 && count == 12, "retry and ACK");
            count = 0;
            Reject(() => Protocol.Transmit(d, p, packets,
                                           (pid, bytes, r) =>
                                           {
                                               count++;
                                               return false;
                                           },
                                           (i, n) =>
                                           {},
                                           x =>
                                           {}),
                   "negative ACK");
            Is(count == 3, "stop after missing ACK");
            count = 0;
            d.Sensor = 149;
            Reject(() => Protocol.Transmit(d, p, packets,
                                           (pid, bytes, r) =>
                                           {
                                               count++;
                                               return true;
                                           },
                                           (i, n) =>
                                           {},
                                           x =>
                                           {}),
                   "wrong sensor");
            Is(count == 0, "no writes on rejected sensor");
        }
        Reject(() => Device(1234), "unknown device");
        var full = Profile.Defaults(true);
        var frames = new Protocol().Build(full, Part.Dpi | Part.Rate);
        int writes = 0, reads = 0;
        Func<int, int[], bool, bool> accept = (id, bytes, reset) => { writes++; return true; };
        Protocol.Transmit(Device(), full, frames, accept, (i, n) => {}, ms => {}, () => {
            var status = Device();
            if (++reads == 1)
                status.Level = 5;
            return status;
        });
        Is(writes == 4 && reads == 3, "retry stale DPI without resending and check polling rate");
        writes = reads = 0;
        Reject(() => Protocol.Transmit(Device(), full, frames, accept, (i, n) => {}, ms => {}, () => {
            reads++;
            var status = Device();
            status.Level = 5;
            return status;
        }), "unconfirmed DPI stage");
        Is(writes == 2 && reads == 2, "abort before DPI colors and polling after wrong stage");
        writes = reads = 0;
        Reject(() => Protocol.Transmit(Device(), full, new Protocol().Build(full, Part.Rate), accept,
                                       (i, n) => {}, ms => {}, () => {
            reads++;
            var status = Device();
            status.Rate = 125;
            return status;
        }), "unconfirmed rate");
        Is(writes == 1 && reads == 2, "retry only the rate read");
        var lamp = Profile.Defaults(true);
        lamp.Mode = 15;
        lamp.RGB = "#FF1616";
        var rgb = new Protocol().Build(lamp, Part.Light);
        var steady = DeviceStatus.Parse(0x809E, 0x0109, new byte[] {4, 1, 2, 1, 90, 1, 15, 0, 1, 17});
        var off = DeviceStatus.Parse(0x809E, 0x0109, new byte[] {4, 1, 2, 1, 90, 1, 0, 0, 1, 17});
        Is(steady.EffectName == L.T("Один цвет") && off.EffectName == L.T("Выкл."), "USB lighting modes");
        writes = reads = 0;
        Protocol.Transmit(off, lamp, rgb, accept, (i, n) => {}, ms => {}, () => ++reads == 1 ? off : steady);
        Is(writes == 1 && reads == 2, "retry stale lighting status without resending RGB");
        writes = reads = 0;
        int completed = 0;
        Reject(() => Protocol.Transmit(steady, lamp, rgb, accept, (i, n) => completed++, ms => {},
               () => { reads++; return off; }), "ACK alone cannot confirm lighting mode");
        Is(writes == 1 && reads == 2 && completed == 0, "no success or further writes on mismatched effect");
        Reject(() => Protocol.Transmit(steady, lamp, rgb, accept, (i, n) => {}, ms => {}, () => null),
               "missing lighting status");
        Reject(() => Protocol.Transmit(steady, lamp, rgb, accept, (i, n) => {}, ms => {}, () => Device(32927)),
               "wrong HID during lighting verification");
        lamp.Mode = 0;
        writes = reads = 0;
        Protocol.Transmit(steady, lamp, new Protocol().Build(lamp, Part.Light), accept,
                          (i, n) => {}, ms => {}, () => { reads++; return off; });
        Is(writes == 1 && reads == 1, "light off is a valid reported effect");
        Reject(() => Protocol.Transmit(Device(), full, frames, accept, (i, n) => {}, ms => {}, () => Device(32927)),
               "wrong device during verification");
        var old = Profile.Defaults(false);
        Protocol.Transmit(Device(0x026E), old, new Protocol().Build(old, Part.Dpi | Part.Rate | Part.Light), accept,
                          (i, n) => {}, ms => {}, () => { throw new Exception("Hub request on Classic"); });
        var dev = Device();
        dev.MaxRate = 49;
        var cfg = Profile.Defaults(true);
        Reject(() => Protocol.Transmit(dev, cfg, new Protocol().Build(cfg, Part.Rate), (id, p, r) => true,
                                       (n, i) =>
                                       {},
                                       x =>
                                       {}),
               "rate cap");
        cfg.Full = false;
        Reject(() => Protocol.Transmit(dev, cfg, new Protocol().Build(cfg, Part.Buttons), (id, p, r) => true,
                                       (n, i) =>
                                       {},
                                       x =>
                                       {}),
               "revision mismatch");
    }
    static void Files()
    {
        Store.Dir =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tests-" + Guid.NewGuid().ToString("N"), "Config");
        var config = new Settings();
        Is(!config.StartInTray && !config.CloseToTray && config.Placement == null,
           "window by default, close normally");
        config.Profiles.Add(Profile.Defaults(false));
        config.Active = 1;
        Store.Save(Store.FileName, config, true);
        config.Profiles[1].Name = "Проверка USB";
        config.Dark = false;
        config.Accent = "#FF8040";
        config.StartInTray = true;
        config.CloseToTray = true;
        config.English = true;
        Store.Save(Store.FileName, config, true);
        Store.Save(Store.FileName, config, true);
        var loaded = Store.Load<Settings>(Store.FileName);
        Is(loaded.StartInTray && loaded.CloseToTray, "tray preferences persist");
        Is(loaded.English, "language preference persists");
        var legacy = File.ReadAllText(Store.FileName)
                         .Replace("\"Placement\":null,", "")
                         .Replace("\"StartInTray\":true,", "")
                         .Replace("\"CloseToTray\":true,", "")
                         .Replace("\"English\":true,", "");
        var oldFile = Path.Combine(Store.Dir, "v1.json");
        File.WriteAllText(oldFile, legacy);
        var old = Store.Load<Settings>(oldFile);
        Is(!old.StartInTray && !old.CloseToTray && !old.English && old.Accent == config.Accent &&
               old.Placement == null,
           "previous version config");
        Is(!loaded.Dark && loaded.Accent == config.Accent && loaded.Profiles.Count == 2 &&
               loaded.Profiles[1].Name == "Проверка USB",
           "settings persistence");
        Is(Store.Load<Settings>(Store.FileName + ".bak").Dark, "previous copy");
        var placement =
            new WindowPlacement { Left = -1440, Top = 108.5, Width = 1176, Height = 846, Maximized = true };
        config.Placement = placement;
        Store.Save(Store.FileName, config, true);
        Is(Store.Equal(Store.Load<Settings>(Store.FileName).Placement, placement), "placement JSON round trip");
        var monitors = new[] { new Rect(0, 0, 1920, 1040), new Rect(-1600, 0, 1600, 1000) };
        Rect chosen;
        Is(placement.Fit(monitors, out chosen) == new Rect(-1440, 108.5, 1176, 846) && chosen == monitors[1],
           "negative coordinates on secondary display");
        Is(placement.Fit(new[] { monitors[0] }, out chosen) == new Rect(372, 97, 1176, 846),
           "disconnected display falls back to primary");
        placement.Left = -560;
        Is(placement.Fit(monitors, out chosen).Left == -560, "spanning two screens");
        placement.Left = 1650;
        placement.Top = 800;
        Is(placement.Fit(monitors, out chosen) == new Rect(744, 194, 1176, 846), "recover after resolution change");
        var tiny = new Rect(32, 40, 900, 555);
        Is(placement.Fit(new[] { tiny }, out chosen) == tiny, "fit smaller working area including taskbar");
        placement.Width = 0;
        Is(!placement.Valid, "zero size rejected");
        placement.Width = double.NaN;
        Is(!placement.Valid, "invalid geometry ignored");
        var import = Path.Combine(Store.Dir, "import.json");
        File.WriteAllText(import, "{}");
        Reject(() => Store.Load<Profile>(import), "wrong import");
        Store.Save(import, config.Profiles[1]);
        Is(!Store.Load<Profile>(import).Full, "export import");
        var db = new Settings { Rotation = 3, SlimRight = true, MacroDelays = false, TimedShortcut = true };
        var m = new Macro { Name = "Привязка" };
        m.Steps.Add(new Step { Kind = "down", Code = 4, Delay = 62 });
        m.Steps.Add(new Step { Kind = "up", Code = 4 });
        db.Library.Add(m);
        db.Library.Add(new Macro { Name = "Черновик" });
        db.Profiles.Add(Profile.Defaults(false));
        foreach (var p in db.Profiles)
            p.Buttons[0] = "macro:" + m.Id;
        db.Sync();
        Is(db.Profiles.All(p => p.Macros.Count == 1) && db.Uses(m).Count() == 2, "cross profile linking");
        Store.Save(Store.FileName, db, true);
        db = Store.Load<Settings>(Store.FileName);
        Is(db.Library.Count == 2 && db.Profiles.All(p => ReferenceEquals(p.Macros.Single(), db.Library[0])),
           "retain draft and share after restart");
        Is(db.Rotation == 3 && db.SlimRight && db.TimedShortcut && !db.MacroDelays, "stored UI options");
        m = db.Library[0];
        m.Steps[0].Delay = 333;
        Is(db.Profiles.All(p => p.Macros[0].Steps[0].Delay == 333), "shared edits");
        var copy = Store.Copy(db.Profiles[0]);
        copy.Macros[0].Name = "Другая";
        db.Attach(copy);
        Is(db.Library.Count == 3 && copy.Buttons[0] == "macro:" + db.Library[2].Id && db.Library[2].Id != m.Id,
           "import conflicting ids");
        db.Remove(m);
        Is(db.Library.Count == 2 && db.Profiles.All(p => p.Macros.Count == 0 && p.Buttons[0] == "key:8:7"),
           "unlink on delete");
        db.Rotation = 4;
        Reject(() => db.Validate(), "reject invalid rotation");
        foreach (bool full in new[] { false, true })
        {
            var model = Profile.Defaults(full);
            model.Buttons[9] = "burst:5:0";
            model.Buttons[10] = "burst:255:255";
            Is(new Protocol().Build(model, Part.Buttons) [0].Skip(19).Take(6).SequenceEqual(
                   new[] { 48, 5, 0, 48, 255, 255 }),
               "held and finite bursts in button packet");
            var mapping =
                Enumerable.Range(0, full ? 18 : 16)
                    .ToDictionary(i => "button" + (i + 1), i => new {
                        currentKey = new { code = model.Binding(i).Select(x => "0x" + x.ToString("x2")).ToArray() }
                    });
            var vendor = new {
                name = "Игры",
                keys = mapping,
                sensorType = 17,
                performance = new { pollingRate = 2, liftOffDistance = 2, powerSleepTime = 10, powerMoveWakeup = true,
                                    powerMoveLighting = false, motionSync = 1 },
                dpi = new { levels = model.Dpi, currentLevel = 1, colorsX = model.Colors },
                other = new { lightingMode = 2, lightingColor = "#FF0000" },
                macros =
                    new[] { new { id = "1", name = "Q", executeType = 2, repeatCount = 1,
                                  events = new[] { new { type = "keydown", key = "q", keyCode = 81, delay = 0 },
                                                   new { type = "keyup", key = "q", keyCode = 81, delay = 123 } } } }
            };
            Store.Save(import, vendor);
            var decoded = Store.Load<Profile>(import);
            Is(decoded.Assignment(9) == "burst:5:0" && decoded.Label(9).Contains("∞") &&
                   decoded.Assignment(10) == "burst:255:255",
               "import click burst counts");
            Is(decoded.Full == full && decoded.Macros.Single().Steps.First().Delay == 123 && decoded.Hz == 500 &&
                   decoded.Sleep == 10,
               "driver import");
            Is(new Protocol()
                   .Build(model, Part.Buttons)
                   .SelectMany(x => x)
                   .SequenceEqual(new Protocol().Build(decoded, Part.Buttons).SelectMany(x => x)),
               "driver button map");
            var move = new Macro { Name = "XY", Mode = 4 };
            move.Steps.AddRange(new[] { new Step { Kind = "x", Code = 11 }, new Step { Kind = "y", Code = 12 },
                                        new Step { Kind = "x", Code = -1 }, new Step { Kind = "y", Code = -12 },
                                        new Step { Code = 224, Delay = 29 }, new Step { Kind = "up", Code = 224 } });
            model.SelectPanel(true);
            model.Assign(1,"macro:" + move.Id);
            model.Macros.Add(move);
            var frames = new Protocol().Build(model, Part.All);
            Is(frames[3].Skip(6).Take(12).SequenceEqual(
                   new[] { full ? 64 : 65, 0, 11, full ? 80 : 81, 0, 12, 64, 0, 255, 80, 0, 244 }),
               "revision-specific cursor offsets");
            Store.Save(import, DriverExport.Create(model));
            var exchange = Store.Load<Profile>(import);
            Is(exchange.Assignment(9) == "burst:5:0", "unlimited burst through driver export and import");
            Is(exchange.Full == full && exchange.Buttons[3].StartsWith("macro:") &&
                   frames.SelectMany(f => f).SequenceEqual(
                       new Protocol().Build(exchange, Part.All).SelectMany(f => f)),
               "SM809 web JSON preserves selected physical panel and macro packets");
        }
        var fake = "<article data-sola-driver-card data-sola-has-firmware=\"false\"><h2>SM809 Pro New " +
                   "Version</h2></article><article data-sola-driver-card><h2>SM809 Pro</h2><a " +
                   "href=\"https://cdn.shopify.com/test.rar?v=1\" aria-label=\"firmware\">Test</a></article>";
        Is(Firmware.Find(fake, true) == null && Firmware.Find(fake, false) == "https://cdn.shopify.com/test.rar?v=1",
           "firmware separation");
        Reject(() => Firmware.Find(fake + fake, false), "ambiguous catalogue");
        Reject(() => Firmware.Find(fake.Replace("cdn.shopify.com", "example.org"), false), "foreign origin");
    }
    static void Plates()
    {
        foreach (bool full in new[] { false, true })
        {
            var p = Profile.Defaults(full);
            var db = new Settings { Profiles = new List<Profile> { p } };
            var old = (string[])p.Buttons.Clone();
            var original = new Protocol().Build(p, Part.Buttons);
            p.SelectPanel(true);
            Is(p.SideCount == 3 && Enumerable.Range(0,3).Select(p.Assignment).SequenceEqual(new[] {old[0],old[3],old[8]}),
               "seed compact from 1/4/9");
            Is(original.SelectMany(a => a).SequenceEqual(new Protocol().Build(p, Part.Buttons).SelectMany(a => a)),
               "switch alone does not change wire format");
            p.Assign(0, "key:0:4");
            p.Assign(1, "key:0:5");
            p.Assign(2, "key:0:6");
            var packets = new Protocol().Build(p, Part.Buttons);
            Is(packets[0][27] == 4 && packets[1][9] == 5 && packets[1][18] == 6,
               "compact switch positions in two reports");
            Is(p.Buttons[0]=="key:0:4" && p.Buttons[3]=="key:0:5" && p.Buttons[8]=="key:0:6","shared assignments");
            for (int i = 0; i < 18; i++)
                if (!p.SmallSlots.Contains(i + 1))
                    Is(p.DeviceAssignment(i) == old[i], "other physical switches unchanged");
            var macro =
                new Macro { Name = "Тест панели",
                            Steps = new List<Step> { new Step { Code = 6 }, new Step { Kind = "up", Code = 6 } } };
            db.Library.Add(macro);
            p.Assign(2, "macro:" + macro.Id);
            db.Sync();
            Is(p.Label(2)==macro.Name && db.Uses(macro).Single().Contains("9"),"shared macro slot");
            packets = new Protocol().Build(p, Part.Buttons);
            Is(packets.Last()[0] == 16 && packets.Last()[5] == 9 && packets[1][17] == 41,
               "compact macro uses ninth hardware slot");
            p.SelectPanel(false);
            db.Sync();
            Is(p.Macros.Count==1 && p.Label(8)==macro.Name && packets.SelectMany(a=>a).SequenceEqual(
                new Protocol().Build(p,Part.Buttons).SelectMany(a=>a)), "shared assignments survive panel changes");
            var baseline=Store.Copy(p);
            p.SelectPanel(true);
            Is(Protocol.Changes(baseline,p)==0,"panel switch never writes");
            baseline.Mode=0;
            p.Mode=2;
            Is(Protocol.Changes(baseline,p)==Part.Light,"isolated lighting write");
            baseline.Mode=2;
            baseline.Dim=!p.Dim;
            Is(Protocol.Changes(baseline,p)==Part.Power,"isolated power write");
            baseline.Dim = p.Dim;
            baseline.Level = (p.Level + 1) % p.Dpi.Length;
            Is(Protocol.Changes(baseline,p)==Part.Dpi,"isolated DPI write");
            baseline.Level = p.Level;
            baseline.Hz = 125;
            Is(Protocol.Changes(baseline,p)==Part.Rate,"isolated polling write");
            baseline.Hz = p.Hz;
            baseline.Snap = !p.Snap;
            Is(Protocol.Changes(baseline,p)==Part.Sensor,"isolated sensor write");
            baseline.Snap = p.Snap;
            baseline.Buttons[0]="key:0:12";
            Is(Protocol.Changes(baseline,p)==Part.Buttons,"shared button assignment write");
            baseline.Buttons[0]=p.Buttons[0];
            baseline.Macros[0].Steps[0].Delay = 142;
            Is(Protocol.Changes(baseline,p)==Part.Buttons,"bound macro changes reach hardware");
            baseline = Store.Copy(p);
            baseline.Name = "Other name";
            Is(Protocol.Changes(baseline,p)==0,"cosmetic edits never write");
            var path = Path.Combine(Store.Dir, "panel-test.json");
            Store.Save(path, db);
            var again = Store.Load<Settings>(path);
            var copy = again.Profiles.Single();
            Is(copy.SmallPanel && copy.SmallSlots.SequenceEqual(p.SmallSlots) && copy.Label(2) == macro.Name &&
               copy.Buttons.SequenceEqual(p.Buttons),
               "local panel save and restore");
            Store.Save(path, copy);
            var imported = Store.Load<Profile>(path);
            imported.Macros[0].Name = "Новое имя";
            again.Attach(imported);
            Is(imported.Buttons[8] != "macro:"+macro.Id && imported.Label(2)=="Новое имя",
               "small-panel import conflict");
            again.Remove(again.Library.First());
            Is(copy.Buttons[8]==old[8] && copy.Buttons[0]=="key:0:4",
               "macro removal follows compact slots");
            copy.SmallSlots = new[] { 1, 1, 9 };
            Reject(() => copy.Validate(), "duplicate slot");
            copy.SmallSlots = new[] { 1, 4, 12 };
            Reject(() => copy.Validate(), "cannot override primary click");
            copy.SmallSlots = new[] { 1, 4, 9 };
            copy.SmallPanel = false;
            copy.Buttons[3]="broken";
            Reject(() => copy.Validate(), "inactive panel validated");
        }
    }
    static void LaunchAndTray()
    {
        string value = null;
        var exe = @"D:\Новая папка\MouseControl.exe";
        var entry = new StartupRegistration(exe, () => value, x => value = x);
        Is(!entry.Enabled() && value == null, "no startup side effects on read");
        entry.Set(true);
        Is(value == "\"" + exe + "\" --autostart" && entry.Enabled(), "quoted launch");
        entry.Set(false);
        Is(value == null, "unregister");
        value = "other";
        Reject(() => entry.Set(false), "foreign startup entry protected");
        Reject(() => entry.Set(true), "no overwriting a different copy");
        Is(value == "other", "startup conflict preserved");
        var unavailable = new StartupRegistration(exe, () => null,
                                                  x =>
                                                  {});
        Reject(() => unavailable.Set(true), "verify startup write");
        var longPath = new StartupRegistration(new string('x', 260), () => null, x => value = x);
        Reject(() => longPath.Set(true), "too long for Windows Run");
        Is(value == "other", "no truncated startup entry");
        foreach (var color in new[] { Colors.Black, Colors.White })
            foreach (int size in new[] { 16, 20, 24, 28, 32, 48 })
            {
                var bitmap = TrayIcon.Symbol(size, color);
                var pixels = new byte[size * size * 4];
                bitmap.CopyPixels(pixels, size * 4, 0);
                int painted = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    if (pixels[i + 3] > 110)
                        painted++;
                    if (pixels[i] != pixels[i + 1] || pixels[i + 1] != pixels[i + 2] ||
                        pixels[i] != (color == Colors.Black ? 0 : pixels[i + 3]))
                        throw new Exception("not monochrome");
                }
                Is(painted > size && painted < size * size / 2 && pixels[3] == 0, "transparent tray glyph");
                var h = TrayIcon.CreateSymbol(size, color);
                Is(h != IntPtr.Zero && TrayIcon.DestroyIcon(h), "valid native icon");
            }
        foreach (var code in new[] { 0x205, 0x7B, 0x401 })
            Is(TrayIcon.OpensMenu(code), "tray menu on right-click or keyboard activation");
        foreach (var code in new[] { 0x201, 0x202, 0x203, 0x400 })
            Is(!TrayIcon.OpensMenu(code), "no tray menu on left button or NIN_SELECT");
        Is(!TrayIcon.OpensMenu(0x200) && !TrayIcon.OpensMenu(0x406), "hover leaves tooltip to Windows");
    }
    [STAThread]
    public static int Main()
    {
        new Application();
        Frames();
        Macros();
        Hub();
        Mock();
        Files();
        Plates();
        LaunchAndTray();
        var ui = new Editor(new Settings(), true);
        new Editor(new Settings(), true).TestHubControls();
        new Editor(new Settings(), true).TestFeedback();
        new Editor(new Settings(), true).TestColorPicker();
        ui.TestBurst();
        ui.TestUi();
        Console.WriteLine("PASS: " + total + " checks. Matching local HID collections: " + MouseHid.Count());
        return 0;
    }
}
internal partial class Editor
{
    static IEnumerable<T> Elements<T>(DependencyObject p)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(p); i++)
        {
            var el = VisualTreeHelper.GetChild(p, i);
            if (el is T)
                yield return (T)el;
            foreach (var c in Elements<T>(el))
                yield return c;
        }
    }
    void ArrangeUI()
    {
        root.Measure(new Size(1200, 714));
        root.Arrange(new Rect(0, 0, 1200, 714));
        root.UpdateLayout();
    }
    void CheckSwitchBed()
    {
        int mode = P.Mode;
        string rgb = P.RGB;
        Func<string, byte[]> capture = value =>
        {
            P.Mode = value == null ? 0 : 15;
            P.RGB = value ?? "#FF0000";
            var view = new DrawingVisual();
            using (var ctx = view.RenderOpen())
            {
                ctx.PushTransform(new TranslateTransform(-470, -570));
                ctx.DrawDrawing(OpenChassis());
            }
            var bmp = new RenderTargetBitmap(360, 930, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(view);
            var pixels = new byte[360 * 930 * 4];
            bmp.CopyPixels(pixels, 360 * 4, 0);
            return pixels;
        };
        var red = capture("#FF1616");
        var green = capture("#20DF89");
        var none = capture(null);
        for (int i = 0; i < 9; i++)
        {
            int lens = ((Sockets[i, 1] - 570) * 360 + Sockets[i, 0] - 470) * 4;
            int hole = ((Sockets[i, 3] - 570) * 360 + Sockets[i, 2] - 470) * 4;
            Checks.Is(red[lens + 2] > red[lens + 1] + 100 && green[lens + 1] > green[lens + 2] + 90 &&
                          none[lens + 1] < 65,
                      "light pipe changes color or turns off " + i);
            Checks.Is(Enumerable.Range(hole, 3).All(k => red[k] == green[k] && red[k] == none[k] && red[k] < 35),
                      "dark socket unaffected by lighting " + i);
        }
        P.Mode = mode;
        P.RGB = rgb;
    }
    void TestResize()
    {
        var screen = (Workspace)Content;
        Action<Size> resize = size =>
        {
            screen.Measure(size);
            screen.Arrange(new Rect(size));
            screen.UpdateLayout();
        };
        var sizes = new[] { new Size(1160, 807),  new Size(1580, 700),  new Size(964, 576), new Size(1920, 1000),
                            new Size(1000, 1100), new Size(2560, 1032), new Size(1200, 714) };
        foreach (bool english in new[] { false, true })
        {
            SetLanguage(english);
            for (int page = 0; page <= SettingsTab; page++)
            {
                Go(page);
                var pageGrid = root.Children.OfType<Grid>().Single(g => g.Name == "Page");
                var header = root.Children.OfType<Grid>().Single(g => g.Name == "Header");
                var footer = root.Children.OfType<Grid>().Single(g => g.Name == "Footer");
                double wideSlider = 0, tallList = 0;
                foreach (var size in sizes)
                {
                    resize(size);
                    var bounds = footer.TransformToAncestor(screen).TransformBounds(new Rect(footer.RenderSize));
                    var top = header.TransformToAncestor(screen).TransformBounds(new Rect(header.RenderSize));
                    Checks.Is(top.Left == 0 && top.Top == 0 && Math.Abs(top.Width - size.Width) < 2 &&
                                  Math.Abs(bounds.Bottom - size.Height) < 2 && bounds.Left == 0 &&
                                  Math.Abs(bounds.Width - size.Width) < 2,
                              "header and footer cover client area " + size);
                    var cards = pageGrid.Children.OfType<Border>().ToArray();
                    Checks.Is(cards.Length == 2 &&
                                  cards.All(c => Math.Abs(c.ActualHeight - pageGrid.ActualHeight) < 1) &&
                                  Math.Abs(cards.Sum(c => c.ActualWidth) + 18 - pageGrid.ActualWidth) < 2 &&
                                  Math.Abs(pageGrid.ActualHeight + 198 - root.ActualHeight) < 2,
                              "cards fill page " + page);
                    var status = Elements<Border>(header).Single(b => b.Name == "ConnectionStatus");
                    Checks.Is(!status.IsHitTestVisible && !status.Focusable && status.ToolTip == null,
                              "connection status cannot change tabs");
                    if (page == 0)
                    {
                        var map = Elements<Canvas>(pageGrid).Single(c => c.Name == "ButtonMap");
                        var zones = Elements<Border>(map).Where(b => Equals(b.Tag, "AssignmentHover"))
                            .OrderBy(b => Canvas.GetTop(b)).ToArray();
                        Checks.Is(zones.Length == 9 && zones.Zip(zones.Skip(1), (a,b) =>
                            Canvas.GetTop(a) + a.ActualHeight >= Canvas.GetTop(b) &&
                            VisualTreeHelper.HitTest(a, new Point(10, a.ActualHeight - 1)) != null &&
                            VisualTreeHelper.HitTest(b, new Point(10, 1)) != null).All(ok => ok),
                            "continuous rows " + zones.Length + " " + string.Join(",",zones.Select(z => z.ActualHeight)));
                        var path = Elements<System.Windows.Shapes.Polyline>(map).First(l => l.Visibility ==
                                                                                            Visibility.Visible);
                        var row = Elements<Button>(map).First(b => b.Height == 40);
                        var pin = Elements<Button>(map).Single(b => b.Width == 23 && (b.Content as string) == "1");
                        var start = path.TranslatePoint(path.Points[0], map);
                        var end = path.TranslatePoint(path.Points[3], map);
                        var edge = row.TranslatePoint(new Point(row.ActualWidth, row.ActualHeight / 2), map);
                        var center = pin.TranslatePoint(new Point(11.5, 11), map);
                        Checks.Is((start - edge).Length < 2 && (end - center).Length < 2 &&
                                      Math.Abs(row.TranslatePoint(new Point(), map).X) < 1,
                                  "leader line stays attached at both ends " + size);
                        var hit = VisualTreeHelper.HitTest(map, center);
                        Checks.Is(pin.IsHitTestVisible && hit != null &&
                                      (hit.VisualHit == pin || pin.IsAncestorOf(hit.VisualHit)),
                                  "mouse pin has a visible target " + size + " " +
                                      (hit == null ? "none" : hit.VisualHit.ToString()));
                    }
                    if (page == 1)
                    {
                        var bar = Elements<Slider>(pageGrid).First();
                        if (size.Width == 1580)
                            wideSlider = bar.ActualWidth;
                        if (size.Width == 1200)
                            Checks.Is(wideSlider > bar.ActualWidth + 100, "DPI sliders use extra width");
                    }
                    if (page == 4)
                    {
                        var list = Elements<ScrollViewer>(pageGrid).First();
                        if (size.Height == 807)
                            tallList = list.ActualHeight;
                        if (size.Width == 1200)
                            Checks.Is(tallList > list.ActualHeight + 90, "profile list uses extra height");
                    }
                }
            }
        }
        SetLanguage(false);
        Go(0);
    }
    void CheckOverheadLighting()
    {
        if (topShell == null)
            MakeLayers(true);
        var source = new FormatConvertedBitmap(Photo(true), PixelFormats.Bgra32, null, 0);
        int stride = source.PixelWidth * 4;
        byte[] original = new byte[stride * source.PixelHeight], lit = new byte[original.Length],
               rgb = new byte[original.Length];
        Checks.Is(source.PixelHeight == topShell.PixelHeight && source.PixelWidth == topShell.PixelWidth,
                  "top texture size preserved");
        source.CopyPixels(original, stride, 0);
        topShell.CopyPixels(lit, stride, 0);
        topMask.CopyPixels(rgb, stride, 0);
        int highlights = 0, maskChanges = 0, alphaChanges = 0;
        for (int i = 0; i < original.Length; i += 4)
        {
            int b = original[i], g = original[i + 1], r = original[i + 2], a = original[i + 3];
            int floor = (r + b) / 2;
            int alpha = g - Math.Max(r, b) > 5 ? (int)Math.Round(a * (double)(g - floor) / (255 - floor)) : 0;
            int x = i % stride / 4, y = i / stride;
            bool grille = Math.Abs(y - 356) <= 18 && Math.Abs(x - 669) + Math.Abs(y - 356) * .56 <= 20;
            if ((!grille && alpha != rgb[i + 3]) || (grille && rgb[i + 3] > 144))
                maskChanges++;
            if (a != lit[i + 3])
                alphaChanges++;
            if (x >= 610 && x < 680 && y >= 160 && y < 230 && a == 255 && lit[i + 2] <= 50 && lit[i + 2] > 12)
                highlights++;
        }
        Checks.Is(highlights > 4650, "overhead highlight softened");
        Checks.Is(alphaChanges == 0 && maskChanges == 0,
                  "silhouette preserved and RGB mask unchanged outside grille");
        Checks.Is(rgb[350 * stride + 673 * 4 + 3] == 0 && lit[350 * stride + 673 * 4 + 2] <= 10 &&
                      rgb[359 * stride + 677 * 4 + 3] > 100,
                  "saturated spot beside wheel disabled for all colors");
        Checks.Is(lit[581 * stride + 712 * 4] < 35 && lit[672 * stride + 700 * 4] < 35 &&
                      lit[746 * stride + 709 * 4] < 35,
                  "no bright pixels at right grip seam");
        int spikes = 0;
        for (int y = 544; y <= 765; y++)
            // Follow the joint, excluding the polished bevel further right.
            for (int x = 695; x <= (y < 575 || y > 739 ? 728 : 719); x++)
            {
                int i = y * stride + 4 * x;
                if (lit[i + 3] == 255 && lit[i] > 35 && lit[i] > Math.Max(lit[i - 16], lit[i + 16]) + 15)
                    spikes++;
            }
        Checks.Is(spikes == 0, "isolated glints along right grip joint: " + spikes);
        byte[] curve = OverheadToneCurve();
        Checks.Is(Enumerable.Range(0, 255).All(i => curve[i] <= curve[i + 1] && curve[i] <= i) &&
                      Enumerable.Range(0, 55).All(i => curve[i] == i),
                  "shadow detail and monotone lighting");
    }
    static void CheckTurnSurface()
    {
        var mesh = TurnMesh.Instance;
        var faces = mesh.Create(false).TriangleIndices;
        Checks.Is(faces.SequenceEqual(mesh.Create(true).TriangleIndices), "shared turn surface");
        double last = 0;
        for (int n = 0; n <= 60; n++)
        {
            double t = n / 60d, angle = TurnProgress(t);
            Checks.Is(angle >= last && angle - last < .024 && Math.Abs(angle + TurnProgress(1 - t) - 1) < 1e-9,
                      "continuous reversible turn " + n);
            last = angle;
            var pose = CameraPose(angle, 0);
            var vertices = mesh.Positions(angle).Select(p => pose.Transform(p)).ToArray();
            for (int i = 0; i < faces.Count; i += 3)
            {
                var p = vertices[faces[i]];
                var a = vertices[faces[i + 1]] - p;
                var b = vertices[faces[i + 2]] - p;
                if (a.X * b.Y <= a.Y * b.X)
                    throw new Exception("Folded triangle " + i / 3 + " on frame " + n);
            }
        }
    }
    byte[] TurnPixels()
    {
        ArrangeUI();
        var image = new RenderTargetBitmap(1200, 714, 96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        var area = new Int32Rect(341, 177, 315, 409);
        var pixels = new byte[4 * area.Width * area.Height];
        image.CopyPixels(area, pixels, 4 * area.Width, 0);
        return pixels;
    }
    void CheckTurnGrips()
    {
        bool original = cfg.SlimRight, compact = P.SmallPanel;
        foreach (bool small in new[] { false, true })
        {
            P.SelectPanel(small);
            byte[] shelf = null;
            foreach (bool slim in new[] { false, true })
            {
                cfg.SlimRight = slim;
                SelectButton(9);
                frame(.5);
                var outward = TurnPixels();
                if (slim)
                {
                    var changes = outward.Zip(shelf, (a, b) => Math.Abs(a - b)).ToArray();
                    Checks.Is(changes.Count(delta => delta > 10) > 500 &&
                                  !changes.Where((delta, i) => i / 4 % 315 < 230).Any(delta => delta > 1),
                              "changing the grip affects only the right edge");
                }
                else
                    shelf = outward;
                frame(1);
                SelectButton(0);
                frame(.5);
                Checks.Is(outward.SequenceEqual(TurnPixels()), "matching reverse view " + small + "/" + slim);
                frame(1);
            }
        }
        P.SelectPanel(compact);
        cfg.SlimRight = original;
    }
    public void TestColorPicker()
    {
        var hsv = new PickerValue();
        Checks.Is(namedColors.Length == 24 && namedColors.Select(c => c.Code).Distinct().Count() == 24,
                  "24 unique named swatches");
        foreach (var item in namedColors)
        {
            hsv.SetColor(item.Value);
            Checks.Is(ColorCode(HSV(hsv.Hue, hsv.Saturation, hsv.Value)) == item.Code, "HSV " + item.Code);
        }
        hsv.SetHsv(360, 1, 1);
        Checks.Is(ColorCode(hsv.Color) == "#FF0000", "right edge of hue band");
        hsv.SetHsv(240, -1, 2);
        Checks.Is(ColorCode(hsv.Color) == "#FFFFFF", "white corner");
        hsv.SetHsv(140, 2, -.1);
        Checks.Is(ColorCode(hsv.Color) == "#000000", "black corner");
        foreach (bool english in new[] { false, true })
        foreach (bool dark in new[] { false, true })
        {
            cfg.Dark = dark;
            L.English = cfg.English = english;
            Palette();
            string result = null;
            bool canceled = false;
            var panel = ColorPickerBody("#FF1616", code => result = code, () => canceled = true);
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            var inputs = Elements<TextBox>(panel).ToDictionary(t => t.Name);
            var hex = inputs["ColorHEX"];
            var label = Elements<TextBlock>(panel).Single(t => t.Name == "ChosenColorName");
            var preview = Elements<TextBlock>(panel).Single(t => t.Name == "ChosenColorCode");
            var error = Elements<TextBlock>(panel).Single(t => t.Name == "ColorError");
            var all = Elements<Button>(panel).ToArray();
            var colors = all.Where(b => b.Tag is string).ToArray();
            var ok = all.Single(b => b.Name == "ApplyColor");
            Action<Button> click = b => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Func<int> ticks = () => Elements<System.Windows.Shapes.Path>(panel)
                .Count(x => x.Visibility == Visibility.Visible);
            Checks.Is(colors.Length == 24 && inputs.Count == 4 && ticks() == 0, "custom color is not a preset");
            Checks.Is(label.Text == (english ? "≈ Red" : "≈ Красный") && preview.Text == "#FF1616", "approximate name");
            Checks.Is(panel.ActualWidth == 788 && panel.ActualHeight < 470, "picker layout");
            foreach (var b in colors)
            {
                click(b);
                var item = namedColors.Single(x => x.Code == b.Tag.ToString());
                var v = item.Value;
                Checks.Is(label.Text == item.Name && hex.Text == item.Code && preview.Text == item.Code &&
                          inputs["ColorR"].Text == v.R.ToString() && inputs["ColorG"].Text == v.G.ToString() &&
                          inputs["ColorB"].Text == v.B.ToString(), "synchronized preset " + item.Name);
                Checks.Is(ticks() == 1 && b.IsTabStop && colors.Count(x => x.IsTabStop) == 1 &&
                          System.Windows.Automation.AutomationProperties.GetItemStatus(b).Length > 0,
                          "one accessible selection " + item.Name);
                Checks.Is(b.TranslatePoint(new Point(b.ActualWidth,0), panel).X <= panel.ActualWidth,
                          "no clipped preset border " + item.Name);
            }
            hex.Text = "67edac";
            Checks.Is(ok.IsEnabled && label.Text == (english ? "Mint" : "Мятный") && ticks() == 1,
                      "six HEX digits without prefix");
            var source = new System.Windows.Interop.HwndSourceParameters("Color keyboard test")
                { WindowStyle = 0, Width = 1, Height = 1 };
            using (var hidden = new System.Windows.Interop.HwndSource(source))
            {
                Action<UIElement, Key> arrow = (control, key) =>
                {
                    var args = new KeyEventArgs(Keyboard.PrimaryDevice, hidden, 0, key)
                        { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                    control.RaiseEvent(args);
                    Checks.Is(args.Handled, "color picker handles " + key);
                };
                arrow(colors[9], Key.Right);
                Checks.Is(hex.Text == "#40E0D0" && ticks() == 1, "right selects turquoise");
                arrow(colors[10], Key.Down);
                Checks.Is(hex.Text == "#0000FF" && ticks() == 1, "down selects blue");
                arrow(Elements<Canvas>(panel).Single(c => c.Height == 18), Key.Left);
                string adjusted = hex.Text;
                Checks.Is(ticks() == 0 && adjusted != "#0000FF", "hue arrow changes custom color");
                arrow(Elements<Canvas>(panel).Single(c => c.Height == 172), Key.Down);
                Checks.Is(hex.Text != adjusted && result == null, "brightness arrow changes only preview");
            }
            hex.Text = "#GG1234";
            click(ok);
            Checks.Is(!ok.IsEnabled && result == null && error.Text.Length != 0, "invalid hex cannot apply");
            hex.Text = "#abcdef";
            Checks.Is(ticks() == 0 && ok.IsEnabled && preview.Text == "#ABCDEF" &&
                      inputs["ColorR"].Text == "171" && inputs["ColorB"].Text == "239", "custom HEX to RGB");
            foreach (string value in new[] { "", "256", "-1", "9a", "1.2" })
            {
                inputs["ColorR"].Text = value;
                Checks.Is(!ok.IsEnabled && error.Text.Length > 0, "invalid channel " + value);
            }
            inputs["ColorR"].Text = "0";
            inputs["ColorG"].Text = "255";
            inputs["ColorB"].Text = "255";
            Checks.Is(ok.IsEnabled && hex.Text == "#00FFFF" && ticks() == 1, "RGB to named color");
            click(all.Single(b => b.Name == "RestoreColor"));
            Checks.Is(hex.Text == "#FF1616" && ticks() == 0 && result == null, "restore original without commit");
            click(all.Single(b => b.Name == "CancelColor"));
            Checks.Is(canceled && result == null, "cancel keeps original");
            hex.Text = "fe1617";
            click(ok);
            Checks.Is(result == "#FE1617", "no snapping of custom colors");
        }
        L.English = cfg.English = false;
    }
    public void TestFeedback()
    {
        Checks.Is(System.Runtime.InteropServices.Marshal.SizeOf(typeof(InputPacket)) == 48 &&
                  System.Runtime.InteropServices.Marshal.OffsetOf(typeof(InputPacket), "buttons").ToInt32() == 28 &&
                  System.Runtime.InteropServices.Marshal.OffsetOf(typeof(InputPacket), "value").ToInt32() == 30,
                  "native x64 mouse and keyboard packet offsets");
        Checks.Is(!InputActive && !rawMouse && !rawKeys, "no background input on hidden window");
        var source = new System.Windows.Interop.HwndSourceParameters("SM809 input registration check")
            { WindowStyle = 0, Width = 1, Height = 1 };
        using (var hidden = new System.Windows.Interop.HwndSource(source))
        {
            inputSource = hidden;
            try
            {
                rawMouse = Subscribe(2, true);
                rawKeys = Subscribe(6, true);
                Checks.Is(rawMouse && rawKeys, "foreground usage registration on a hidden HWND");
            }
            finally
            {
                StopFeedback();
                inputSource = null;
            }
        }
        var m = new ButtonMotion();
        m.Press(11, true, 0);
        m.Press(11, false, 2);
        Checks.Is(m.Sample(20) && m.Depth[11] > .25, "short tap stays visible");
        m.Sample(62);
        Checks.Is(m.Depth[11] == 1, "short tap reaches full travel");
        m.Press(12, true, 90);
        m.Sample(116);
        Checks.Is(m.Depth[11] < .8 && m.Depth[11] > 0 && m.Depth[12] > 0, "simultaneous independent switches");
        Checks.Is(!m.Sample(400) && m.Depth[11] == 0 && m.Depth[12] == 1, "no rendering loop on held button");
        m.Press(12, false, 410);
        Checks.Is(!m.Sample(600) && m.Depth[12] == 0, "button returned");
        m.Wheel(120, 700);
        m.Sample(750);
        double previous = m.Angle;
        Checks.Is(previous < 0 && m.Depth[16] > 0 && m.Depth[17] == 0, "wheel upwards");
        m.Wheel(-120, 750);
        m.Sample(774);
        Checks.Is(m.Angle > previous && m.Depth[17] > 0, "wheel reverses immediately");
        Checks.Is(!m.Sample(1200) && m.WheelLight == 0, "wheel idle after scrolling");
        m.Wheel(15, 1220);
        m.Sample(1330);
        Checks.Is(m.Angle < 0 && m.Angle > -.1, "fractional scroll");
        for (int i = 0; i < 300; i++) m.Wheel(-120, 1500 + i);
        Checks.Is(!m.Sample(2140) && m.WheelLight == 0, "long fast scrolling stops without a backlog");

        var old = Profile.Defaults(false);
        Checks.Is(ButtonMotion.Find(old, 16, 32, 0) < 0, "no virtual scroll slots in Classic");
        Checks.Is(ButtonMotion.DpiChange(old, 2, 3) == 14 && ButtonMotion.DpiChange(old, 3, 2) == 15 &&
                  ButtonMotion.DpiChange(old, 2, 2) < 0, "DPI transitions from live status");
        old.Buttons[5] = "Следующий DPI";
        Checks.Is(ButtonMotion.DpiChange(old, 2, 3) < 0 && ButtonMotion.DpiChange(old, 6, 1) == 5,
                  "ambiguous and wraparound DPI events");
        var profile = Profile.Defaults(true);
        profile.Buttons[3] = "Назад";
        Checks.Is(ButtonMotion.Find(profile, 16, 8, 0) < 0, "no guessing between duplicate commands");
        profile.SelectPanel(true);
        profile.Assign(0,"key:0:42"); profile.Assign(1,"Вперёд"); profile.Assign(2,"Назад");
        Checks.Is(ButtonMotion.Find(profile, 16, 8, 0) == 2 && ButtonMotion.Find(profile, 112, 0, 42) == 0 &&
                  ButtonMotion.Find(profile, 112, 0, 31) < 0, "only active compact assignments");

        cfg.Rotation = 0;
        P.Mode = 15;
        P.RGB = "#FF1221";
        Go(0);
        matchedProfile = true;
        P.Buttons[11] = "Правый клик";
        P.Buttons[12] = "Левый клик";
        MousePacket(1, 0);
        Checks.Is(depressed[240] == 12, "primary action follows a remapped physical button");
        MousePacket(2, 0);
        P.Buttons[11] = "Левый клик";
        P.Buttons[12] = "Правый клик";
        MousePacket(1 | 4 | 16 | 64 | 256, 0);
        Checks.Is(depressed.Count == 5 && depressed[240] == 11 && depressed[241] == 12 &&
                  depressed[242] == 13 && depressed[243] == 8 && depressed[244] == 3, "five raw mouse buttons");
        MousePacket(2 | 8 | 32 | 128 | 512, 0);
        Checks.Is(depressed.Count == 0, "all release flags");
        MousePacket(1024, -120);
        Checks.Is(motion.Depth[17] > 0, "native wheel message");
        DeviceKey(new InputPacket { value = 0x32 });
        DeviceKey(new InputPacket { value = 0x32 });
        Checks.Is(depressed.Count == 1 && depressed[31] == 1, "side 2, key repeat filtered");
        DeviceKey(new InputPacket { value = 0x32, keyFlags = 1 });
        Checks.Is(depressed.Count == 0, "side key released");
        DeviceKey(new InputPacket { value = 0x5b });
        DeviceKey(new InputPacket { value = 0x44 });
        Checks.Is(depressed[7] == 0, "Win+D on first side switch");
        StopFeedback();
        Checks.Is(depressed.Count == 0 && mouseModifiers == 0 && !motionTicking &&
                  motion.Depth.All(d => d == 0) && motion.WheelLight == 0, "deactivation resets input");
        Func<byte[]> snapshot = () =>
        {
            ArrangeUI();
            var bitmap = new RenderTargetBitmap(1200, 714, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var pixels = new byte[440 * 414 * 4];
            bitmap.CopyPixels(new Int32Rect(268, 172, 440, 414), pixels, 440 * 4, 0);
            return pixels;
        };
        foreach (bool compact in new[] { false, true })
        {
            cfg.SlimRight = compact;
            P.SelectPanel(compact);
            foreach (int id in new[] { 0, 9, 16 })
            {
                SelectButton(id);
                int selection = selected;
                byte[] before = snapshot();
                motion.Wheel(120, 0);
                motion.Sample(24);
                RefreshMotion();
                byte[] first = snapshot();
                motion.Sample(96);
                RefreshMotion();
                byte[] next = snapshot();
                Checks.Is(!before.SequenceEqual(first) && !first.SequenceEqual(next), "visible wheel motion " + id);
                ResetMotion();
                motion.Press(id == 0 ? 1 : 11, true, 0);
                motion.Sample(100);
                RefreshMotion();
                Checks.Is(!before.SequenceEqual(snapshot()) && selected == selection, "press keeps selection " + id);
                ResetMotion();
                Checks.Is(before.SequenceEqual(snapshot()), "no residual drawing " + id);
            }
        }
        manualAnimation = true;
        cfg.Rotation = 2;
        SelectButton(0);
        frame(.5);
        Checks.Is(pressLayers.Count == 2, "both turn textures receive feedback");
        MousePacket(4, 0);
        frame(1);
        Checks.Is(pressLayers.Count == 1 && motion.Depth[12] > 0, "held state survives rotation");
        StopFeedback();
        Go(1);
        Checks.Is(pressLayers.Count == 0 && pressPins == null && !InputActive, "feedback detached on tab change");
    }
    public void TestHubControls()
    {
        Go(0);
        SelectButton(11);
        ArrangeUI();
        Func<Button> unlock = () => Elements<Button>(root).Single(b =>
            Elements<TextBlock>(b).Any(t => t.Text == L.Pick("Разблокировать", "Unlock")));
        Checks.Is(!unlock().IsEnabled, "locked by default");
        SelectButton(10);
        Assign("Левый клик");
        SelectButton(11);
        ArrangeUI();
        unlock().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assign("key:16:8");
        Checks.Is(P.Buttons[11] == "key:16:8", "explicit guarded unlock");
        SelectButton(9);
        SelectButton(11);
        Checks.Is(LeftLocked, "auto relock on selection change");
        Assign(P.DefaultAssignment(11));
        Checks.Is(P.Buttons[11] == "Левый клик", "restore left button while locked");
        Go(3);
        AddMacro(new Macro());
        recording = true;
        CaptureStep(242, true, 0);
        RecordWheel(-120, 63);
        CaptureStep(242, false, 80);
        ArrangeUI();
        StopRecord();
        Checks.Is(Current.Pack(true).SequenceEqual(new byte[] {16,63,4,96,80,255,144,0,4}),
                  "mouse, wheel and release with delays");
        recording = true;
        cfg.MacroDelays = false;
        recordedFrom = Current.Steps.Count;
        RecordWheel(120, 9);
        RecordWheel(-120, 8);
        StopRecord();
        Checks.Is(Current.Steps.Skip(3).All(e => e.Delay == 0), "wheel without recording delays");
    }
    public void TestBurst()
    {
        var previous = P.Assignment(9);
        Go(0);
        SelectButton(9);
        ArrangeUI();
        Func<CheckBox> box = () => Elements<CheckBox>(root).Single();
        Func<string, TextBox> input = name => Elements<TextBox>(root).Single(
            t => System.Windows.Automation.AutomationProperties.GetName(t) == L.T(name));
        Action<string> click = label =>
        {
            var button = Elements<Button>(root).Single(b => b.Content as string == L.T(label) ||
                                                            Elements<TextBlock>(b).Any(t => t.Text == L.T(label)));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ArrangeUI();
        };
        Action<TextBox, string> edit = (field, value) =>
        {
            field.Text = value;
            field.RaiseEvent(new KeyboardFocusChangedEventArgs(
                Keyboard.PrimaryDevice, 0, field, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        };
        var fire = Elements<Grid>(root).Single(g => Equals(g.Tag, Hint.Fire));
        var tap = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                  { RoutedEvent = Mouse.PreviewMouseDownEvent };
        fire.RaiseEvent(tap);
        Checks.Is(tap.Handled && category != 6 &&
                  System.Windows.Automation.AutomationProperties.GetHelpText(fire).Contains("Fire"), "Fire help is passive");
        click("Серия ЛКМ");
        Checks.Is(Elements<TextBlock>(root).Any(t => t.Text == "Передняя  →  Левый клик"), "visible fire output");
        Checks.Is(Matches("Fire").First().Value == "edit:fire" && Matches("Серия кликов").First().Value == "edit:fire",
                  "Fire and legacy label open the burst editor");
        var testArea = ClickTestArea();
        var pad = Elements<Border>(testArea).First(b => b.Height == 94);
        foreach (MouseButton key in new[] { MouseButton.Left, MouseButton.Left, MouseButton.Right })
            pad.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, key)
                           { RoutedEvent = Mouse.PreviewMouseDownEvent });
        Checks.Is(Elements<TextBlock>(testArea).Count(t => t.Text == "0") == 3 &&
                  Elements<TextBlock>(testArea).Any(t => t.Text == "2") && P.Assignment(9) == previous,
                  "independent local click counters, no assignment changes");
        var amount = input("Число кликов");
        var interval = input("Интервал, мс");
        Checks.Is(box().IsChecked == false && amount.Text == "3" && interval.Text == "50", "finite burst default");
        edit(amount, "17");
        edit(interval, "37");
        box().IsChecked = true;
        ArrangeUI();
        Checks.Is(!amount.IsEnabled && interval.IsEnabled && P.Assignment(9) == previous &&
                      Elements<TextBlock>(root).Any(t => t.Text == "∞"),
                  "unlimited burst is staged until assigned");
        var help = Elements<Grid>(root).Single(g => Equals(g.Tag, Hint.InfiniteClicks));
        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0,
                                            MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        help.RaiseEvent(down);
        Checks.Is(down.Handled && box().IsChecked == true &&
                      System.Windows.Automation.AutomationProperties.GetHelpText(help).Contains("Отпустите"),
                  "burst help leaves checkbox unchanged");
        box().IsChecked = false;
        Checks.Is(amount.IsEnabled && amount.Text == "17", "finite count survives checkbox toggle");
        box().IsChecked = true;
        click("Назначить серию");
        Checks.Is(P.Assignment(9) == "burst:37:0" && P.Binding(9).SequenceEqual(new byte[] { 48, 37, 0 }) &&
                  P.Label(9) == "ЛКМ × ∞",
                  "checkbox encodes repeat while held");
        SelectButton(10);
        SelectButton(9);
        SetLanguage(true);
        ArrangeUI();
        help = Elements<Grid>(root).Single(g => Equals(g.Tag, Hint.InfiniteClicks));
        fire = Elements<Grid>(root).Single(g => Equals(g.Tag, Hint.Fire));
        Checks.Is(P.Label(9) == "LMB × ∞" &&
                  System.Windows.Automation.AutomationProperties.GetHelpText(fire).Contains("left clicks"), "Fire in English");
        Checks.Is(box().IsChecked == true && input("Интервал, мс").Text == "37" &&
                      System.Windows.Automation.AutomationProperties.GetHelpText(help).Contains("Release"),
                  "reopen infinite clicks in English");
        box().IsChecked = false;
        edit(input("Число кликов"), "9");
        click("Назначить серию");
        Checks.Is(P.Assignment(9) == "burst:37:9" && box().IsChecked == false, "return to fixed click count");
        SetLanguage(false);
        Assign(previous);
        SelectButton(0);
    }
    public void TestUi()
    {
        CheckOverheadLighting();
        TestLanguages();
        TestConnections();
        TestResize();
        CheckSwitchBed();
        Checks.Is(Matches("гРоМчЕ").Single().Value == "Громче" && Matches("F12").Any(x => x.Value == "key:0:69"),
                  "assignment lookup in current language");
        Go(0);
        manualAnimation = true;
        BeginPanelChoice();
        frame(.45);
        Checks.Is(choosingPanel && !P.SmallPanel && opened > .4, "panel detaches");
        FinishPanelChoice(false);
        frame(1);
        Checks.Is(!choosingPanel && !P.SmallPanel && frame == null, "cancel while opening");
        BeginPanelChoice();
        frame(1);
        ArrangeUI();
        Checks.Is(Elements<Button>(root).Count(b => b.IsHitTestVisible && b.Width == 276) == 2,
                  "two clickable panels");
        var sideBySide = new RenderTargetBitmap(1200, 714, 96, 96, PixelFormats.Pbgra32);
        sideBySide.Render(root);
        var largeRibs = new byte[27 * 107 * 4];
        var smallRibs = new byte[largeRibs.Length];
        sideBySide.CopyPixels(new Int32Rect(149, 288, 27, 107), largeRibs, 27 * 4, 0);
        sideBySide.CopyPixels(new Int32Rect(447, 288, 27, 107), smallRibs, 27 * 4, 0);
        double error = largeRibs.Zip(smallRibs, (a, b) => Math.Abs(a - b)).Average();
        Checks.Is(error < 1 && largeRibs.Distinct().Count() > 40, "matching textured thumb rests: " + error);
        FinishPanelChoice(true);
        frame(1);
        ArrangeUI();
        Checks.Is(!choosingPanel && P.SmallPanel && Elements<Button>(root).Count(b => b.Width == 23) == 3,
                  "three compact pins");
        SelectButton(2);
        Assign("key:0:7");
        SelectButton(9);
        frame(1);
        SelectButton(0);
        frame(1);
        Checks.Is(P.Assignment(2)=="key:0:7" && P.Buttons[8]=="key:0:7","small assignment survives rotations");
        SelectButton(2);
        BeginPanelChoice();
        frame(1);
        ArrangeUI();
        var activePlate = Elements<Button>(root).Single(
            b => System.Windows.Automation.AutomationProperties.GetName(b) == "3 кнопки");
        activePlate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Is(frame != null && choosingPanel && docking == true, "click selected panel starts return");
        frame(1);
        Checks.Is(P.SmallPanel && !choosingPanel && selected == 2 && P.Assignment(2) == "key:0:7",
                  "selected plate docks without resetting");
        BeginPanelChoice();
        Go(2);
        Checks.Is(!choosingPanel && frame == null && tick == null && P.SmallPanel, "cancel picker on navigation");
        Go(0);
        cfg.Rotation = 0;
        BeginPanelChoice();
        Checks.Is(opened == 1 && frame == null, "instant detach");
        FinishPanelChoice(false);
        Checks.Is(!P.SmallPanel && !choosingPanel && frame == null, "instant attach");
        cfg.Rotation = 2;
        manualAnimation = false;
        Go(5);
        ArrangeUI();
        Checks.Is(!Elements<TextBlock>(root).Any(b => b.Text == "Скорость поворота мыши"), "speed moved");
        Go(SettingsTab);
        Action<string> click = title =>
        {
            ArrangeUI();
            var button = Elements<Button>(root).Single(b => Elements<TextBlock>(b).Any(t => t.Text == title));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        var originalProfile = Store.Copy(P);
        click("Рельефная");
        Checks.Is(cfg.SlimRight && frame == null && Store.Equal(P, originalProfile),
                  "slim grip only affects appearance");
        click("С упором");
        Checks.Is(!cfg.SlimRight && frame == null && Store.Equal(P, originalProfile), "restore shelf");
        click("В трей");
        Checks.Is(cfg.StartInTray && !cfg.CloseToTray && !startup.Enabled(), "prepare tray startup");
        click("Запускать вместе с Windows");
        click("Сворачивать в трей при закрытии");
        Checks.Is(startup.Enabled() && cfg.StartInTray && cfg.CloseToTray, "independent toggles");
        click("Открыть окно");
        click("Запускать вместе с Windows");
        Checks.Is(!startup.Enabled() && !cfg.StartInTray && cfg.CloseToTray, "independent tray close");
        click("Сворачивать в трей при закрытии");
        click("Медленно");
        Checks.Is(!cfg.CloseToTray && cfg.Rotation == 3, "slower rotation");
        click("Выкл.");
        Checks.Is(cfg.Rotation == 0, "disable rotation");
        click("Обычно");
        click("Светлая");
        Checks.Is(cfg.Rotation == 2 && !cfg.Dark, "theme and normal motion");
        click("Тёмная");
        foreach (bool full in new[] { true, false })
            foreach (bool dark in new[] { true, false })
            {
                cfg.Profiles[0] = Profile.Defaults(full);
                cfg.Dark = dark;
                for (int t = 0; t <= SettingsTab; t++)
                {
                    Go(t);
                    ArrangeUI();
                    Checks.Is(root.Children.OfType<Grid>().Any(g => g.Name == "Page" && g.Children.Count == 2),
                              "render page");
                }
                Go(0);
                for (int i = 0; i < (full ? 18 : 16); i++)
                {
                    SelectButton(i);
                    ArrangeUI();
                    Checks.Is(selected == i, "select button");
                }
                SelectButton(0);
                for (category = 0; category < 8; category++)
                {
                    Draw();
                    ArrangeUI();
                }
                Assign("key:3:9");
                Checks.Is(P.Label(0) == "Ctrl + Shift + F", "shortcut change");
                SelectButton(11);
                Assign("key:3:9");
                Checks.Is(P.Buttons[11] == "Левый клик", "left click protected");
                Go(3);
                AddMacro(new Macro());
                recording = true;
                recordedFrom = 0;
                CaptureStep(4, true);
                CaptureStep(5, true);
                CaptureStep(5, false);
                StopRecord();
                ArrangeUI();
                Checks.Is(Current.Steps.Count == 4 && Current.Pack().Length == 12, "release on stop");
                Insert(new Step { Kind = "wait", Delay = 90 });
                MoveStep(4, 2);
                Checks.Is(Current.Steps[2].Kind == "wait", "insert and reorder");
                Go(0);
                SelectButton(0);
                cfg.TimedShortcut = true;
                StartShortcut();
                TimedKey(224, true, 0);
                TimedKey(9, true, 51);
                TimedKey(9, false, 78);
                TimedKey(224, false, 16);
                Checks.Is(!listening && P.Buttons[0] == "macro:" + Current.Id, "timed capture assignment");
                Checks.Is(Current.Steps.Select(e => e.Delay).SequenceEqual(new[] { 51, 78, 16, 0 }),
                          "captured intervals");
                Checks.Is(Current.Pack().SequenceEqual(new byte[] { 32, 51, 1, 48, 78, 9, 176, 16, 9, 160, 0, 1 }),
                          "timed chord packet");
                cfg.TimedShortcut = false;
                StartShortcut();
                Checks.Is(pendingChord == null, "simple chord");
                listening = false;
                Go(3);
                AddMacro(new Macro());
                cfg.MacroDelays = false;
                recordedFrom = 0;
                recording = true;
                CaptureStep(224, true);
                System.Threading.Thread.Sleep(20);
                CaptureStep(224, false);
                StopRecord();
                Checks.Is(Current.Steps.All(e => e.Delay == 0), "no timing");
                cfg.MacroDelays = true;
                recordedFrom = 2;
                recording = true;
                CaptureStep(5, true);
                System.Threading.Thread.Sleep(35);
                CaptureStep(5, false);
                StopRecord();
                Checks.Is(Current.Steps[2].Delay >= 30, "elapsed timing");
                Go(1);
                ArrangeUI();
                var bar = Elements<Slider>(root).First();
                bar.Value = 2200;
                Checks.Is(P.Dpi[0] == 2200, "slider edit");
            }
        cfg.Profiles[0] = Profile.Defaults(true);
        P.Mode = 15;
        Func<string, byte[]> pixels = hex =>
        {
            P.Colors[P.Level] = hex;
            Go(2);
            ArrangeUI();
            var bmp = new RenderTargetBitmap(1200, 714, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            var bytes = new byte[80 * 80 * 4];
            bmp.CopyPixels(new Int32Rect(345, 202, 80, 80), bytes, 320, 0);
            return bytes;
        };
        var red = pixels("#FF0000");
        var blue = pixels("#0000FF");
        Checks.Is(Enumerable.Range(0, 6400).Count(i => red[4 * i + 2] > blue[4 * i + 2] + 70 &&
                                                       blue[4 * i] > red[4 * i] + 70) > 110,
                  "wheel responds to DPI color");
        foreach (bool top in new[]{false,true})
        {
            var zones = (DrawingGroup)((DrawingBrush)ZoneLight(top, Brushes.Red)).Drawing;
            var lights = zones.Children.OfType<GeometryDrawing>().ToArray();
            var wheel = top ? new Point(557,300) : new Point(990,475);
            var lamp = top ? new Point(551,420) : new Point(1020,686);
            foreach (var point in new[]{wheel,lamp})
            {
                var layers = lights.Where(d=>d.Geometry.FillContains(point)).Select(d=>d.Brush).ToArray();
                Checks.Is(layers.Contains(Brushes.Black) && ((SolidColorBrush)layers.Last()).Color == Colors.Blue,
                          "DPI light isolated from logo " + top + " " + point);
            }
            var mark = top ? new Point(554,765) : new Point(917,1300);
            Checks.Is(lights.Last(d=>d.Geometry.FillContains(mark)).Brush == Brushes.Red, "logo unchanged");
        }
        manualAnimation = true;
        Go(0);
        SelectButton(0);
        if (frame != null)
            frame(1);
        cfg.Rotation = 0;
        SelectButton(9);
        Checks.Is(frame == null && yaw == 1, "instant top");
        SelectButton(0);
        foreach (int n in new[] { 1, 2, 3 })
        {
            cfg.Rotation = n;
            SelectButton(9);
            frame(.5);
            Checks.Is(Math.Abs(yaw - .5) < .001, "turn midpoint");
            SelectButton(0);
            frame(.5);
            Checks.Is(Math.Abs(yaw - .25) < .001, "rapid reversal");
            frame(1);
            Checks.Is(frame == null && yaw == 0, "end of turn");
            SelectButton(16);
            frame(1);
            Checks.Is(zoomIn == 1 && yaw == 1, "wheel");
            SelectButton(0);
            frame(1);
            Checks.Is(zoomIn == 0 && yaw == 0, "wheel return");
        }
        CheckTurnSurface();
        CheckTurnGrips();
        SelectButton(9);
        Go(4);
        Checks.Is(frame == null && tick == null, "cancel on page change");
        Checks.Is(Usage(Key.Z) == 29 && Usage(Key.F12) == 69 && Usage(Key.LeftCtrl) == 224, "physical usage ids");
    }
    static bool HasCyrillic(string s) { return s != null && s.Any(c => c >= '\u0400' && c <= '\u04FF'); }
    void CheckEnglishPage()
    {
        ArrangeUI();
        var untranslated = Elements<TextBlock>(root)
                               .Select(t => t.Text)
                               .Concat(Elements<FrameworkElement>(root).Select(c => c.ToolTip as string))
                               .Where(t => t != "Русский" && HasCyrillic(t))
                               .Distinct()
                               .ToArray();
        Checks.Is(untranslated.Length == 0, "English tab " + tab + " " + string.Join(" / ", untranslated));
    }
    void CheckAlignment(params string[] labels)
    {
        var xs =
            labels
                .Select(label =>
                            Elements<TextBlock>(root).First(t => t.Text == label).TranslatePoint(new Point(), root).X)
                .ToArray();
        Checks.Is(xs.Max() - xs.Min() < .1, "aligned text on tab " + tab + " " + string.Join(", ", xs));
    }
    void TestLanguages()
    {
        var original = Store.Copy(P);
        var bytes = new Protocol().Build(P, Part.All).SelectMany(p => p).ToArray();
        foreach (bool english in new[] { true, false })
        {
            Go(SettingsTab);
            ArrangeUI();
            var button =
                Elements<Button>(root).Single(b => (b.Content as string) == (english ? "English" : "Русский"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Is(cfg.English == english && L.English == english &&
                          Title == (english ? "Mouse Control" : "Настройка мыши"),
                      "immediate language switch");
            if (english)
            {
                foreach (string key in Catalog.Codes.Keys.Concat(Catalog.KeyNames.Values)
                             .Concat(Catalog.Lighting)
                             .Concat(Protocol.Labels)
                             .Concat(ButtonNames)
                             .Concat(SmallNames))
                    Checks.Is(!HasCyrillic(L.T(key)), "translated catalog " + key);
                for (int i = 0; i < 7; ++i)
                {
                    Go(i);
                    CheckEnglishPage();
                }
                Go(0);
                for (int i = 0; i < 8; ++i)
                {
                    category = i;
                    Draw();
                    CheckEnglishPage();
                }
                category = CategoryOf(P.Assignment(0));
                var named = Store.Copy(P);
                named.Name = "Назад";
                var m = new Macro { Name = "Левый клик" };
                named.Macros.Add(m);
                named.Assign(0, "macro:" + m.Id);
                Checks.Is(named.DisplayName == "Назад" && named.Label(0) == "Левый клик",
                          "user data is not translated");
                Checks.Is(new Step { Code = 44 }.Describe() == "Press   Space", "localized step key");
            }
            foreach (bool dark in new[] { true, false })
            {
                cfg.Dark = dark;
                Go(SettingsTab);
                ArrangeUI();
                CheckAlignment(L.T("Запуск и закрытие"), L.T("Запускать вместе с Windows"), L.T("При автозапуске"),
                               L.T("Сворачивать в трей при закрытии"));
                CheckAlignment(L.T("Оформление"), L.Pick("Язык", "Language"), L.T("Тема"), L.T("Цвет акцента"),
                               L.T("Скорость поворота мыши"));
                Go(1);
                ArrangeUI();
                var marks = Elements<Grid>(root).Where(g => g.Tag is Hint).ToList();
                Checks.Is(marks.Select(g => g.Tag).Distinct().Count() == 10, "nine help marks and DPI");
                var labels = new List<string>();
                foreach (var mark in marks)
                {
                    var tip = mark.ToolTip as ToolTip;
                    string description = System.Windows.Automation.AutomationProperties.GetHelpText(mark);
                    string title = System.Windows.Automation.AutomationProperties.GetName(mark);
                    var label = Elements<TextBlock>(root).First(t => t.Text == title);
                    if ((Hint)mark.Tag != Hint.Dpi)
                        labels.Add(title);
                    var offset = mark.TranslatePoint(new Point(), label);
                    Checks.Is(offset.X >= label.ActualWidth && offset.X - label.ActualWidth < 12 &&
                                  Math.Abs(offset.Y + mark.ActualHeight / 2 - label.ActualHeight / 2) <= 1,
                              "info next to " + title);
                    Checks.Is(tip != null && tip.Content is Border && description.Length > 90 &&
                                  HasCyrillic(description) != english &&
                                  ToolTipService.GetShowDuration(mark) >= 30000,
                              "localized help for " + title);
                    var down = new MouseButtonEventArgs(
                        Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
                    mark.RaiseEvent(down);
                    Checks.Is(down.Handled, "help should not trigger toggle " + title);
                }
                CheckAlignment(labels.ToArray());
                var dim = marks.Single(g => Equals(g.Tag, Hint.DimOnSensorPage));
                string sensorTip = System.Windows.Automation.AutomationProperties.GetHelpText(dim);
                Go(2);
                ArrangeUI();
                dim = Elements<Grid>(root).Single(g => Equals(g.Tag, Hint.DimOnLightingPage));
                string lightingTip = System.Windows.Automation.AutomationProperties.GetHelpText(dim);
                Checks.Is(sensorTip.Contains(L.T("Подсветка")) && lightingTip.Contains(L.T("DPI и сенсор")) &&
                              lightingTip.Contains(L.T("Питание")) && !lightingTip.Contains(L.T("Подсветка")) &&
                              HasCyrillic(lightingTip) != english,
                          "motion lighting help points to the other tab in both languages");
            }
            Checks.Is(Store.Equal(original, P) &&
                          new Protocol().Build(P, Part.All).SelectMany(p => p).SequenceEqual(bytes),
                      "switching language preserves assignments and exact device data");
        }
        cfg.Dark = true;
        Go(0);
    }
    void CheckBatteryCenter(Canvas battery, string text)
    {
        var badge = Elements<Border>(root).Single(b => b.Name == "ConnectionStatus");
        var caption = Elements<TextBlock>(badge).Single(t => t.Text == text);
        // Check the painted caption, including descenders, against the case without its bolt.
        var bmp = new RenderTargetBitmap(1200, 714, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        Func<FrameworkElement, int, int, double> center = (item, offset, width) =>
        {
            var origin = item.TranslatePoint(new Point(offset, 0), root);
            int y = (int)badge.TranslatePoint(new Point(), root).Y;
            var data = new byte[width * 35 * 4];
            bmp.CopyPixels(new Int32Rect((int)origin.X, y, width, 35), data, width * 4, 0);
            var rows = Enumerable.Range(0, 35)
                           .Where(i => Enumerable.Range(0, width).Any(
                                      x => Math.Abs(data[(i * width + x) * 4 + 1] - data[1]) > 45))
                           .ToArray();
            return (rows.First() + rows.Last()) / 2d;
        };
        double letters = center(caption, 0, (int)caption.ActualWidth);
        double shell = center(battery, 12, 12);
        Checks.Is(Math.Abs(letters - shell) <= .5,
                  "caption and battery centers " + text + " " + letters + "/" + shell);
    }
    void CheckBatterySymbols()
    {
        foreach (bool charging in new[] { false, true })
        {
            var sample = new DeviceStatus { Id = 0x809F, Linked = true, Charge = charging ? 1 : 0 };
            foreach (var level in Enumerable.Range(0, 101).Concat(new[] { 255 }))
            {
                sample.Battery = level;
                var meter = BatteryMeter(sample);
                var values =
                    Elements<System.Windows.Shapes.Path>(meter).Where(p => p.Name == "BatteryValue").ToArray();
                var bounds = values[0].Data.Bounds;
                Checks.Is(values.Length == 2 && values[0].Data == values[1].Data &&
                              Math.Abs(bounds.Top + bounds.Height / 2 - 5) < .01 &&
                              Math.Abs(bounds.Left + bounds.Width / 2 - (charging ? 19.5 : 15)) < .01 &&
                              bounds.Left > (charging ? 10 : 1) && bounds.Right < 29 && bounds.Top >= 1 &&
                              bounds.Bottom <= 9 && (level == 255 ? bounds.Height < 2 : bounds.Height > 6),
                          "centered battery symbol " + level + ", charging " + charging);
            }
        }
    }
    void TestConnections()
    {
        var receiver = @"\\?\hid#vid_04f3&pid_809f&mi_02&col01#test";
        var cable = @"\\?\hid#vid_04f3&pid_809e&mi_02&col01#test";
        var bt = @"\\?\HID#{00001812}_Dev_VID&000204F3_PID&809D_REV&0111#test";
        var collection = receiver.Replace("col01", "col02");
        SyncPaths(new List<string> { receiver, collection });
        Checks.Is(links.Count == 1 && links[0].Paths.Length == 2 && device == null, "group HID collections by PID");
        Func<int, bool, DeviceStatus> report = (pid, up) =>
            DeviceStatus.Parse(pid, 1, new byte[] { 4, (byte)(up ? 1 : 0), 0, 2, 82, 0, 2, 0, 1, 17 });
        var first = links.Single();
        first.Status = report(first.Id, true);
        SyncPaths(new List<string> { collection, receiver });
        Checks.Is(activeLink == first && device.Transport == "2.4G" && !CanWrite, "read-only channel status");
        first.Status.Linked = false;
        Checks.Is(activeLink == null && LinkMessage() == "Нет связи с мышью", "dongle alone is not the active mouse");
        SyncPaths(new List<string> { receiver, collection, cable });
        Checks.Is(links.Count == 2 && links.All(x => x.Status == null), "fresh status required on cable insertion");
        var usb = links.Single(x => x.Kind == ConnectionKind.Usb);
        var radio = links.Single(x => x.Kind == ConnectionKind.Radio);
        usb.Status = report(usb.Id, true);
        radio.Status = report(radio.Id, false);
        usb.Writable = true;
        Checks.Is(CanWrite && device.Transport == "USB", "USB active while receiver idle");
        int selectedMode = P.Mode;
        Go(2);
        ArrangeUI();
        Checks.Is(new Protocol().Build(P,Part.Light).Single()[0]==6,"lighting command");
        Checks.Is(Elements<TextBlock>(root).Any(t=>t.Text=="Автозапись" && t.Foreground==signal),
                  "accent auto-save label in footer");
        Checks.Is(Elements<TextBlock>(root).Any(t => t.Text.Contains("Перелив (2)")) && P.Mode == selectedMode,
                  "show actual effect separately from the current selection");
        usb.Status.Effect = 15;
        Draw();
        ArrangeUI();
        Checks.Is(Elements<TextBlock>(root).Any(t => t.Text.Contains("Один цвет (15)")),
                  "show the mode number reported by the device without claiming an RGB value");
        usb.Status.Effect = 2;
        Go(1);
        ArrangeUI();
        var badge = Elements<Border>(root).Single(b => b.Name == "ConnectionStatus");
        Checks.Is(!badge.IsHitTestVisible && !badge.Focusable && badge.ToolTip == null &&
                      Elements<TextBlock>(badge).Any(t => t.Text == "USB"),
                  "passive connection indicator");
        Func<Canvas> battery = () => Elements<Canvas>(root).Single(c => c.Name == "Battery");
        Func<bool> bolt = () => Elements<System.Windows.Shapes.Path>(battery()).Any(p => p.Name == "Lightning");
        var position = battery().TranslatePoint(new Point(), root);
        Checks.Is(bolt() && System.Windows.Automation.AutomationProperties.GetName(battery()).Contains("82%"),
                  "wired battery and bolt");
        CheckBatteryCenter(battery(), "USB");
        CheckBatterySymbols();
        var deviceTab = Elements<Button>(root).Single(b => Elements<TextBlock>(b).Any(t => t.Text == "Устройство"));
        deviceTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ArrangeUI();
        Func<string, int> instances = s => Elements<TextBlock>(root).Count(t => t.Text == s);
        Checks.Is(tab == 5 && instances("Активно") == 1 && instances("Нет связи") == 1 &&
                      instances("Не обнаружено") == 1,
                  "device tab shows all three states");
        radio.Status.Linked = true;
        Checks.Is(activeLink == null && !CanWrite && device == null && LinkMessage() == "Несколько подключений",
                  "ambiguous connection");
        usb.Status.Linked = false;
        Checks.Is(activeLink == radio && device.Transport == "2.4G", "switch without unplugging receiver");
        Draw();
        ArrangeUI();
        CheckBatteryCenter(battery(), "2.4G");
        SyncPaths(new List<string> { bt });
        Checks.Is(device == null && !CanWrite, "stale reports removed");
        Checks.Is(LinkMessage() == "Проверка связи…", "wait for Bluetooth confirmation");
        links.Single().Problem = "Нет отчёта состояния.";
        Go(5);
        ArrangeUI();
        Checks.Is(instances("Видно в Windows") == 1 && instances("Активно") == 0, "BT present, link unconfirmed");
        var bluetooth = links.Single();
        bluetooth.Problem = null;
        bluetooth.Status = report(bluetooth.Id, true);
        bluetooth.Status.Rate = 125;
        Go(1);
        ArrangeUI();
        Checks.Is(instances("Bluetooth") == 2 && instances("·  125 Гц") == 1 && P.Hz == 500,
                  "live Bluetooth rate separate from profile");
        Checks.Is(!bolt() && battery().TranslatePoint(new Point(), root) == position, "Bluetooth meter position");
        bluetooth.Status.Battery = 255;
        Checks.Is(device.BatteryPercent == null, "no fabricated percent");
        bluetooth.Status.Charge = 2;
        Checks.Is(device.BatteryPercent == 100 && !device.ExternalPower, "full wireless battery");
        bluetooth.Status.Battery = 82;
        bluetooth.Status.Charge = 1;
        Checks.Is(device.Transport == "Bluetooth" && device.Power == "Идёт зарядка · 82%",
                  "charging is not a USB link");
        foreach (bool dark in new[] { true, false })
        {
            cfg.Dark = dark;
            Go(5);
            ArrangeUI();
            Checks.Is(bolt(), "bolt when charging over Bluetooth");
            var meter = battery();
            CheckBatteryCenter(meter, "Bluetooth");
            var status = Elements<Border>(root).Single(b => b.Name == "ConnectionStatus");
            var label = Elements<TextBlock>(status).Single(t => t.Text == "Bluetooth");
            double capHeight =
                label.FontSize *
                new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch).CapsHeight;
            Checks.Is(meter.ActualWidth == 34 && meter.ActualHeight == 10 &&
                          Math.Abs(meter.ActualHeight - capHeight) <= 1 &&
                          meter.TranslatePoint(new Point(), root) == position,
                      "battery follows connection text height and stays in place");
            var flash = Elements<System.Windows.Shapes.Path>(meter).Single(p => p.Name == "Lightning");
            Checks.Is(!meter.ClipToBounds && flash.Parent == meter && Canvas.GetTop(flash) < 0 &&
                          Canvas.GetTop(flash) + flash.Data.Bounds.Height > meter.ActualHeight,
                      "bolt extends beyond battery at both ends");
            bluetooth.Status.Battery = 100;
            Draw();
            ArrangeUI();
            var digits =
                Elements<System.Windows.Shapes.Path>(battery()).Where(p => p.Name == "BatteryValue").ToArray();
            Checks.Is(digits.Length == 2 && bolt() && digits[0].Data.Bounds.Left > 10 &&
                          System.Windows.Automation.AutomationProperties.GetName(battery()).Contains("100%"),
                      "three digits fit next to charging bolt");
            bluetooth.Status.Battery = 82;
            var rim = Elements<Border>(battery()).SingleOrDefault(x => x.Name == "BatteryOutline");
            Checks.Is(dark ? rim == null
                           : rim != null && rim.BorderBrush == muted && rim.BorderThickness.Left >= 1 &&
                                 battery().Children.IndexOf(rim) >
                                     battery().Children.IndexOf((UIElement)digits[1].Parent),
                      "continuous light-theme outline over fill");
            Checks.Is(instances("Только чтение") == 1 && instances("Активно") == 1, "read only mode stays visible");
            var boxes = Elements<Viewbox>(root).ToList();
            Checks.Is(boxes.All(box => box.ActualWidth <= 1140), "navigation fits");
            foreach (int level in new[] { 0, 255 })
            {
                bluetooth.Status.Battery = level;
                Draw();
                ArrangeUI();
                var value = Elements<System.Windows.Shapes.Path>(battery()).First(p => p.Name == "BatteryValue");
                Checks.Is(bolt() && (value.Data.Bounds.Height < 2) == (level == 255),
                          "zero and unknown remain distinct while charging");
            }
            bluetooth.Status.Battery = 82;
        }
        cfg.Dark = true;
        SyncPaths(new List<string>());
        Checks.Is(device == null && LinkMessage() == "Не подключена", "disconnect clears state");
        Go(0);
        ArrangeUI();
        var cross = Elements<System.Windows.Shapes.Path>(battery()).Single().Data.Bounds;
        Checks.Is(!bolt() && battery().TranslatePoint(new Point(), root).X == position.X &&
                      cross.Left + cross.Width / 2 == 15 && cross.Top + cross.Height / 2 == 5,
                  "offline meter position with centered cross and no stale charge");
        CheckBatteryCenter(battery(), "Не подключена");
        cfg.Dark = false;
        Draw();
        ArrangeUI();
        CheckBatteryCenter(battery(), "Не подключена");
        SetLanguage(true);
        ArrangeUI();
        CheckBatteryCenter(battery(), "Disconnected");
        SetLanguage(false);
        cfg.Dark = true;
        Draw();
    }
}
