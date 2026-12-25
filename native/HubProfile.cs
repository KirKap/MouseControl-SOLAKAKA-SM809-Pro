using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

// SOLAKAKA Hub v1, SM809 Pro only. Convert to validated local assignments
// instead of passing arbitrary bytes from a profile through to the device.
internal static class HubProfile
{
    const string Format = "solakaka-sm809-profile", ProtocolId = "yuandaxin-mouse-v1";
    const int MaxBytes = 512 * 1024;
    static readonly int[] ButtonIds = Enumerable.Range(1, 18).ToArray();
    static readonly int[] MouseUsages = { 240, 242, 241, 243, 244 };
    static readonly Dictionary<int, string> KeyCodes = new Dictionary<int, string>
    {
        {44, "Space"}, {45, "Minus"}, {46, "Equal"}, {47, "BracketLeft"}, {48, "BracketRight"},
        {49, "Backslash"}, {51, "Semicolon"}, {52, "Quote"}, {53, "Backquote"}, {54, "Comma"},
        {133, "NumpadComma"}, {135, "IntlRo"}, {136, "KanaMode"}, {137, "IntlYen"},
        {138, "Convert"}, {139, "NonConvert"}, {144, "Lang1"},
        {55, "Period"}, {56, "Slash"}, {100, "IntlBackslash"}, {224, "ControlLeft"}, {225, "ShiftLeft"},
        {226, "AltLeft"}, {227, "MetaLeft"}, {228, "ControlRight"}, {229, "ShiftRight"},
        {230, "AltRight"}, {231, "MetaRight"}
    };
    static string KeyName(int code)
    {
        string name;
        return DriverExport.Keys.TryGetValue(code, out name) ? name : Catalog.KeyNames[code];
    }
    static string KeyCode(int code)
    {
        if (code < 30) return "Key" + KeyName(code);
        if (code < 40) return "Digit" + KeyName(code);
        if (code == 50 || code == 103 || (code >= 104 && code <= 115) || code >= 240) return null;
        string result;
        return KeyCodes.TryGetValue(code, out result) ? result : KeyName(code);
    }
    static void Check(bool ok)
    {
        Store.Require(ok, L.Pick("Профиль SOLAKAKA Hub повреждён или несовместим с SM809 Pro.",
                                 "Invalid or incompatible SOLAKAKA Hub profile for SM809 Pro."));
    }
    static void Compatible(bool ok)
    {
        Store.Require(ok, L.Pick("Hub не поддерживает эти назначения или паузы. Используйте обычный экспорт.",
                                 "Hub cannot represent these actions or delays. Use regular export."));
    }
    public sealed class Document
    {
        public string format { get; set; }
        public string protocolId { get; set; }
        public string modelId { get; set; }
        public int version { get; set; }
        public int[] buttonIds { get; set; }
        public NamedProfile profile { get; set; }
    }
    public sealed class NamedProfile
    {
        public string name { get; set; }
        public Data data { get; set; }
    }
    public sealed class Data
    {
        public Dictionary<string, Binding> bindings { get; set; }
        public List<BoundMacro> macros { get; set; }
        public Dpi dpi { get; set; }
        public Performance performance { get; set; }
        public Lighting lighting { get; set; }
    }
    public sealed class Dpi
    {
        public int[] levels { get; set; }
        public int? currentLevel { get; set; }
    }
    public sealed class Performance
    {
        public int pollingRate { get; set; }
        public int lod { get; set; }
        public Power power { get; set; }
        public Sensor sensor { get; set; }
    }
    public sealed class Power
    {
        public int sleepTime { get; set; }
        public bool? moveLighting { get; set; }
        public bool? moveWakeup { get; set; }
    }
    public sealed class Sensor
    {
        public bool? angleSnap { get; set; }
        public bool? motionSync { get; set; }
        public bool? rippleControl { get; set; }
    }
    public sealed class Lighting
    {
        public int? mode { get; set; }
        public string color { get; set; }
    }
    public sealed class Binding
    {
        public string label { get; set; }
        public int[] value { get; set; }
    }
    public sealed class BoundMacro
    {
        public int? buttonIndex { get; set; }
        public Sequence macro { get; set; }
    }
    public sealed class Sequence
    {
        public string id { get; set; }
        public string name { get; set; }
        public int executeType { get; set; }
        public int repeatCount { get; set; }
        public List<Input> events { get; set; }
    }
    public sealed class Input
    {
        public string type { get; set; }
        public string key { get; set; }
        public string code { get; set; }
        public int? button { get; set; }
        public int? deltaY { get; set; }
        public int delay { get; set; }
    }
    // Hub combines explicit delay entries with the delay BEFORE the next
    // event. MouseControl stores the gap AFTER the preceding event.
    static Sequence Encode(Macro m)
    {
        m.Pack(true);
        Compatible(m.Name.Length <= 40 && m.Steps.Count <= 120);
        var events = new List<Input>();
        int gap = 0;
        foreach (var s in m.Steps)
        {
            if (s.Kind == "wait")
            {
                gap += s.Delay;
                continue;
            }
            Compatible(gap <= 4095 && (events.Count != 0 || gap == 0));
            var e = new Input { delay = gap };
            if (s.Kind == "wheel")
            {
                e.type = "wheel";
                e.deltaY = -s.Code;
            }
            else
            {
                Compatible(s.Kind == "down" || s.Kind == "up");
                if (s.Code >= 240)
                {
                    e.type = "mouse" + s.Kind;
                    e.button = Array.IndexOf(MouseUsages, s.Code);
                }
                else
                {
                    e.type = "key" + s.Kind;
                    e.code = KeyCode(s.Code);
                    Compatible(e.code != null);
                    e.key = KeyName(s.Code);
                }
            }
            events.Add(e);
            gap = s.Delay;
        }
        Compatible(events.Count > 0 && gap == 0);
        return new Sequence { id = m.Id, name = m.Name, executeType = m.Mode, repeatCount = m.Count, events = events };
    }
    static Macro Decode(Sequence m)
    {
        Check(m.events.Count <= 120 && m.name.Length <= 40 && !string.IsNullOrEmpty(m.id) && m.id.Length <= 100);
        var result = new Macro { Name = m.name, Mode = m.executeType, Count = m.repeatCount };
        int gap = 0;
        foreach (var e in m.events)
        {
            Check(e.delay >= 0 && e.delay <= 4095);
            gap += e.delay;
            if (e.type == "delay") continue;
            if (result.Steps.Count != 0) result.Steps.Last().Delay = Math.Min(4095, gap);
            gap = 0;
            var s = new Step();
            if (e.type == "wheel")
            {
                s.Kind = "wheel";
                s.Code = -e.deltaY.Value;
            }
            else
            {
                s.Kind = e.type.EndsWith("up", StringComparison.Ordinal) ? "up" : "down";
                if (e.type == "mouse" + s.Kind)
                    s.Code = MouseUsages[e.button.Value];
                else
                {
                    Check(e.type == "key" + s.Kind && !string.IsNullOrEmpty(e.code));
                    s.Code = Catalog.KeyNames.Keys.Single(k => KeyCode(k) == e.code);
                }
            }
            result.Steps.Add(s);
        }
        result.Pack(true);
        return result;
    }
    internal static Document Create(Profile p)
    {
        p.Validate();
        Compatible(p.Full && p.Name.Length <= 40 && p.Dpi.Min() >= 200);
        var d = new Data {
            bindings = new Dictionary<string, Binding>(), macros = new List<BoundMacro>(),
            dpi = new Dpi { currentLevel = p.Level, levels = p.Dpi },
            performance = new Performance { pollingRate = p.Hz, lod = p.Lod,
                power = new Power { sleepTime = p.Sleep, moveWakeup = p.Wake, moveLighting = p.Dim },
                sensor = new Sensor { angleSnap = p.Snap, motionSync = p.Sync, rippleControl = p.Ripple } },
            lighting = new Lighting { mode = p.Mode, color = p.RGB }
        };
        var physical = Store.Copy(p);
        physical.SmallPanel = false;
        for (int i = 0; i < 18; i++)
        {
            string binding = physical.Buttons[i] = p.DeviceAssignment(i);
            d.bindings.Add(i.ToString(), new Binding {
                label = physical.Label(i), value = p.Binding(i).Select(v => (int)v).ToArray()
            });
            if (binding.StartsWith("macro:"))
            {
                Compatible(i < 15);
                var macro = p.Macros.Single(m => binding == "macro:" + m.Id);
                d.macros.Add(new BoundMacro { buttonIndex = i, macro = Encode(macro) });
            }
        }
        var doc = new Document { format = Format, protocolId = ProtocolId, version = 1, modelId = "19",
            buttonIds = ButtonIds, profile = new NamedProfile { name = p.Name, data = d } };
        Compatible(Encoding.UTF8.GetByteCount(new JavaScriptSerializer().Serialize(doc)) <= MaxBytes);
        return doc;
    }
    internal static Profile Parse(string json)
    {
        try
        {
            Check(Encoding.UTF8.GetByteCount(json) <= MaxBytes);
            var doc = new JavaScriptSerializer { RecursionLimit = 20 }.Deserialize<Document>(json);
            Check(doc.format == Format && doc.protocolId == ProtocolId && doc.version == 1 &&
                  (doc.modelId == "19" || doc.modelId == "sm809") && doc.buttonIds.SequenceEqual(ButtonIds));
            var p = Profile.Defaults(true);
            var d = doc.profile.data;
            p.Name = doc.profile.name;
            var f = d.performance;
            p.Hz = f.pollingRate;
            p.Lod = f.lod;
            p.Wake = f.power.moveWakeup.Value;
            p.Dim = f.power.moveLighting.Value;
            p.Sleep = f.power.sleepTime;
            p.Snap = f.sensor.angleSnap.Value;
            p.Sync = f.sensor.motionSync.Value;
            p.Ripple = f.sensor.rippleControl.Value;
            p.Dpi = d.dpi.levels;
            p.Level = d.dpi.currentLevel.Value;
            p.Colors = p.Colors.Take(p.Dpi.Length).ToArray();
            p.Mode = d.lighting.mode.Value;
            p.RGB = d.lighting.color;
            Check(p.Name.Length <= 40 && p.Dpi.Min() >= 200 && d.bindings.Count == 18 && d.macros.Count <= 15);
            var slots = d.macros.ToDictionary(x => x.buttonIndex.Value, x => x.macro);
            var known = new Dictionary<string, Macro>();
            for (int i = 0; i < 18; i++)
            {
                var value = d.bindings[i.ToString()].value;
                Check(value.Length == 3 && value.All(v => v >= 0 && v <= 255));
                if (value[0] != 144)
                {
                    p.Buttons[i] = DriverImport.Assignment(value.Select(v => (byte)v).ToArray());
                    continue;
                }
                Check(i < 15);
                var source = slots[i];
                slots.Remove(i);
                Macro m;
                var decoded = Decode(source);
                if (known.TryGetValue(source.id, out m))
                {
                    decoded.Id = m.Id;
                    Check(Store.Equal(m, decoded));
                }
                else
                {
                    known.Add(source.id, m = decoded);
                    p.Macros.Add(m);
                }
                p.Buttons[i] = "macro:" + m.Id;
                Check(value.SequenceEqual(p.Binding(i).Select(v => (int)v)));
            }
            Check(slots.Count == 0);
            p.Validate();
            return p;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception) { throw new InvalidDataException(L.Pick("Ошибка чтения профиля SOLAKAKA Hub.",
                                                                   "Unable to read the SOLAKAKA Hub profile.")); }
    }
}
