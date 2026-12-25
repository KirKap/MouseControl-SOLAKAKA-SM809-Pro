using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;

// Compatibility reader for the JSON profile exported by the two public
// V1000_SM809_3311 configurators. Unknown commands never pass through to HID.
internal static class DriverImport
{
    public class Data
    {
        public string name { get; set; }
        public int? sensorType { get; set; }
        public Dictionary<string, ButtonData> keys { get; set; }
        public Levels dpi { get; set; }
        public Performance performance { get; set; }
        public Other other { get; set; }
        public MacroData[] macros { get; set; }
    }
    public class ButtonData
    {
        public KeyData currentKey { get; set; }
    }
    public class KeyData
    {
        public string[] code { get; set; }
        public string macroId { get; set; }
    }
    public class Levels
    {
        public int[] levels { get; set; }
        public int[] levelsX { get; set; }
        public int? levelCount { get; set; }
        public int? currentLevelX { get; set; }
        public int? currentLevel { get; set; }
        public bool xyIndependent { get; set; }
        public string[] colorsX { get; set; }
    }
    public class Performance
    {
        public int pollingRate { get; set; }
        public int liftOffDistance { get; set; }
        public int powerSleepTime { get; set; }
        public int angleSnap { get; set; }
        public int motionSync { get; set; }
        public int rippleControl { get; set; }
        public bool powerMoveWakeup { get; set; }
        public bool powerMoveLighting { get; set; }
    }
    public class Other
    {
        public int lightingMode { get; set; }
        public string lightingColor { get; set; }
    }
    public class MacroData
    {
        public string id { get; set; }
        public string name { get; set; }
        public int executeType { get; set; }
        public int repeatCount { get; set; }
        public Item[] events { get; set; }
    }
    public class Item
    {
        public int index { get; set; }
        public string type { get; set; }
        public string key { get; set; }
        public string direction { get; set; }
        public int button { get; set; }
        public int delay { get; set; }
        public int value { get; set; }
        public int keyCode { get; set; }
    }
    static byte Byte(string s)
    {
        return Convert.ToByte(s, s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? 16 : 10);
    }
    static int Usage(Item e)
    {
        if (e.button > 0 && e.button <= 5)
            return 239 + e.button;
        if (e.keyCode >= 96 && e.keyCode <= 105)
            return e.keyCode == 96 ? 98 : e.keyCode - 97 + 89;
        foreach (var pair in DriverExport.Keys)
            if (pair.Value == e.key)
                return pair.Key;
        if (e.keyCode >= 65 && e.keyCode <= 90)
            return e.keyCode - 65 + 4;
        if (e.keyCode >= 48 && e.keyCode <= 57)
            return e.keyCode == 48 ? 39 : e.keyCode - 49 + 30;
        if (e.keyCode >= 112 && e.keyCode <= 123)
            return e.keyCode - 112 + 58;
        var match =
            Catalog.KeyNames.FirstOrDefault(k => string.Equals(k.Value, e.key, StringComparison.OrdinalIgnoreCase));
        if (match.Key <= 0)
            throw new InvalidDataException(L.T("Неизвестная клавиша в файле веб-драйвера."));
        return match.Key;
    }
    static Macro ConvertMacro(MacroData d)
    {
        var m = new Macro { Name = d.name, Mode = d.executeType == 3 ? 4 : d.executeType,
                            Count = d.executeType == 2 ? d.repeatCount : 1 };
        foreach (var e in d.events.OrderBy(ev => ev.index))
        {
            int ms = Math.Max(0, Math.Min(4095, e.delay));
            if (e.type == "delay")
            {
                m.Steps.Add(new Step { Kind = "wait", Delay = ms });
                continue;
            }
            if (e.type == "cursorMove")
            {
                string dir = e.direction.Trim().ToLowerInvariant();
                if (dir.Length == 1 && "lrud".Contains(dir))
                    dir = new[] { "left", "right", "up", "down" }["lrud".IndexOf(dir)];
                Store.Require(new[] { "left", "right", "up", "down", "左", "右", "上", "下" }.Contains(dir),
                              L.T("Неизвестное направление сдвига."));
                bool neg = dir == "left" || dir == "up" || dir == "左" || dir == "上";
                bool horizontal = dir == "left" || dir == "right" || dir == "左" || dir == "右";
                m.Steps.Add(new Step { Kind = horizontal ? "x" : "y", Code = neg ? -e.value : e.value });
                continue;
            }
            Store.Require(e.type == "keydown" || e.type == "keyup", L.T("Неизвестный тип события в файле."));
            Step last = m.Steps.LastOrDefault();
            if (last != null && (last.Kind == "down" || last.Kind == "up"))
                last.Delay = ms;
            m.Steps.Add(new Step { Kind = e.type == "keydown" ? "down" : "up", Code = Usage(e) });
        }
        m.Validate();
        return m;
    }
    internal static string Assignment(byte[] code)
    {
        Store.Require(code.Length == 3, L.T("Неизвестная длина назначения."));
        var known = Catalog.Codes.FirstOrDefault(a => a.Value.SequenceEqual(code)).Key;
        if (known != null)
            return known;
        if (code[0] == 112 || code[0] == 48)
            return (code[0] == 112 ? "key:" : "burst:") + code[1] + ":" + code[2];
        throw new InvalidDataException(L.T("Неизвестное назначение кнопки "));
    }
    public static Profile Parse(string json)
    {
        try
        {
            var d = new JavaScriptSerializer { MaxJsonLength = 8388608, RecursionLimit = 20 }.Deserialize<Data>(json);
            Store.Require((d.keys.Count == 16 || d.keys.Count == 18) && (d.sensorType ?? 17) == 17,
                          L.T("Требуется профиль SM809 Pro с PAW3311."));
            var p = Profile.Defaults(d.keys.Count == 18);
            p.Name = d.name;
            var map = new Dictionary<string, Macro>();
            foreach (var m in d.macros ?? new MacroData[0])
            {
                var local = ConvertMacro(m);
                map.Add(m.id, local);
                p.Macros.Add(local);
            }
            for (int i = 0; i < d.keys.Count; i++)
            {
                var k = d.keys["button" + (i + 1)].currentKey;
                var code = k.code.Select(Byte).ToArray();
                Store.Require(code.Length == 3, L.T("Неизвестная длина назначения."));
                p.Buttons[i] = code[0] == 144 ? "macro:" + map[k.macroId].Id : Assignment(code);
            }
            var l = d.dpi;
            var levels = l.levelsX ?? l.levels;
            int count = l.levelCount ?? Math.Min(6, levels.Length);
            Store.Require(count <= 6 && !l.xyIndependent && count <= levels.Length,
                          L.T("Этот вариант DPI не поддерживается."));
            p.Dpi = levels.Take(count).ToArray();
            p.Level = l.currentLevelX ?? l.currentLevel ?? 0;
            p.Colors = (l.colorsX ?? p.Colors).Take(count).ToArray();
            var f = d.performance;
            Store.Require(new[] { 1, 2, 4, 8 }.Contains(f.pollingRate), L.T("Неизвестная частота опроса."));
            p.Hz = 1000 / f.pollingRate;
            p.Lod = f.liftOffDistance;
            p.Sleep = f.powerSleepTime;
            p.Wake = f.powerMoveWakeup;
            p.Dim = f.powerMoveLighting;
            p.Snap = f.angleSnap == 1;
            p.Ripple = f.rippleControl == 1;
            p.Sync = f.motionSync == 1;
            p.Mode = d.other.lightingMode;
            p.RGB = d.other.lightingColor ?? p.RGB;
            p.Validate();
            return p;
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new InvalidDataException(
                L.T("Не удалось прочитать профиль веб-драйвера SM809 Pro. Проверьте версию и содержимое файла."));
        }
    }
}
