using System;
using System.Collections.Generic;
using System.Linq;

// Interchange format used by the SM809 Pro 3311 and 3311_Full configurators.
// A web profile contains one physical button table, not the two local layouts.
internal static class DriverExport
{
    internal static readonly Dictionary<int, string> Keys =
        new Dictionary<int, string> { { 41, "Escape" },         { 44, " " },
                                      { 70, "PrintScreen" },    { 75, "PageUp" },
                                      { 78, "PageDown" },       { 79, "ArrowRight" },
                                      { 80, "ArrowLeft" },      { 81, "ArrowDown" },
                                      { 82, "ArrowUp" },        { 84, "NumpadDivide" },
                                      { 85, "NumpadMultiply" }, { 86, "NumpadSubtract" },
                                      { 87, "NumpadAdd" },      { 88, "NumpadEnter" },
                                      { 89, "Numpad1" },        { 90, "Numpad2" },
                                      { 91, "Numpad3" },        { 92, "Numpad4" },
                                      { 93, "Numpad5" },        { 94, "Numpad6" },
                                      { 95, "Numpad7" },        { 96, "Numpad8" },
                                      { 97, "Numpad9" },        { 98, "Numpad0" },
                                      { 99, "NumpadDecimal" },  { 101, "ContextMenu" },
                                      { 224, "Control" },       { 227, "Meta" },
                                      { 240, "左键" },          { 241, "右键" },
                                      { 242, "中键" },          { 243, "前进" },
                                      { 244, "后退" } };
    static object ConvertMacro(Macro macro, bool full)
    {
        macro.Pack(full);
        var events = new List<object>();
        int pending = 0;
        foreach (var step in macro.Steps)
        {
            Store.Require(step.Kind != "wheel", L.Pick("Для макросов с прокруткой выберите формат SOLAKAKA Hub.",
                                                       "For wheel macros, choose the SOLAKAKA Hub format."));
            bool key = step.Kind == "down" || step.Kind == "up";
            if (!key && pending > 0)
            {
                events.Add(new { index = events.Count + 1, type = "delay", delay = pending });
                pending = 0;
            }
            int n = events.Count + 1;
            int code = step.Code;
            if (step.Kind == "wait")
                events.Add(new { index = n, type = "delay", delay = step.Delay });
            else if (!key)
            {
                int direction = (step.Kind == "x" ? 0 : 2) + (code < 0 ? 0 : 1);
                string dir =
                    (full ? new[] { "left", "right", "up", "down" } : new[] { "左", "右", "上", "下" })[direction];
                events.Add(new { index = n, type = "cursorMove", direction = dir, key = dir, delay = 0,
                                 value = Math.Abs(code) });
            }
            else
            {
                Store.Require((code <= 99 && code != 50) || code == 101 || (code >= 224 && code < 228) || code >= 240,
                              L.Pick("Веб-драйвер не поддерживает эту клавишу макроса. Используйте обычный экспорт.",
                                     "The web driver cannot represent this macro key. Use regular export."));
                string keyName;
                if (!Keys.TryGetValue(code, out keyName))
                    keyName = Catalog.KeyNames[code];
                if (code >= 4 && code <= 29)
                    keyName = keyName.ToLowerInvariant();
                int vk = code >= 4 && code <= 29    ? code + 61
                         : code >= 30 && code <= 38 ? code + 19
                         : code == 39               ? 48
                         : code >= 58 && code <= 69 ? code + 54
                                                    : 0;
                events.Add(new { index = n, type = "key" + step.Kind, key = keyName, keyCode = vk,
                                 button = code >= 240 ? code - 239 : 0, delay = pending });
                pending = step.Delay;
            }
        }
        if (pending != 0)
            events.Add(new { index = events.Count + 1, type = "delay", delay = pending });
        Store.Require(events.Count <= 125, L.T("Не больше 125 событий на одну кнопку."));
        return new { id = macro.Id, name = macro.Name, executeType = macro.Mode == 4 ? 3 : macro.Mode,
                     repeatCount = macro.Count, events };
    }
    internal static object Create(Profile p)
    {
        p.Validate();
        Store.Require(p.Buttons[11] == "Левый клик",
                      L.Pick("Для переназначенной левой кнопки выберите формат SOLAKAKA Hub.",
                             "For a remapped left button, choose the SOLAKAKA Hub format."));
        var keys = new Dictionary<string, object>();
        var macros = new List<Macro>();
        var mapped = Store.Copy(p);
        mapped.SmallPanel = false;
        for (int i = 0; i < (p.Full ? 18 : 16); i++)
        {
            var binding = p.DeviceAssignment(i);
            mapped.Buttons[i] = binding;
            string label = mapped.Label(i);
            var code = p.Binding(i).Select(x => "0x" + x.ToString("x2")).ToArray();
            object current = new { id = "m" + (i + 1), name = label, code };
            if (binding.StartsWith("macro:"))
            {
                var m = p.Macros.Single(x => binding == "macro:" + x.Id);
                if (!macros.Contains(m))
                    macros.Add(m);
                current = new { id = "macro_" + m.Id, name = label, code, type = "macro", macroId = m.Id };
            }
            keys.Add("button" + (i + 1),
                     new { id = i + 1, name = label, enabled = i != 11, allowMacro = i < 16, currentKey = current });
        }
        Store.Require(macros.Select(m => m.Name).Distinct().Count() == macros.Count,
                      L.Pick("Для веб-драйвера назначенные макросы должны иметь разные имена.",
                             "Assigned macros must have unique names for web driver export."));
        var dpi = new {
            levels = p.Dpi,          levelsX = p.Dpi,         levelsY = p.Dpi,           currentLevel = p.Level,
            currentLevelX = p.Level, currentLevelY = p.Level, levelCount = p.Dpi.Length, currentDPI = p.Dpi[p.Level],
            colorsX = p.Colors,      colorsY = p.Colors,      xyIndependent = false
        };
        var performance =
            new { pollingRate = 1000 / p.Hz,  liftOffDistance = p.Lod,     powerSleepTime = p.Sleep,
                  powerTimeRange = 20,        powerMoveWakeup = p.Wake,    powerMoveLighting = p.Dim,
                  angleSnap = p.Snap ? 1 : 0, motionSync = p.Sync ? 1 : 0, rippleControl = p.Ripple ? 1 : 0 };
        var other = new { lightingMode = p.Mode, lightingColor = p.RGB, lightingBrightness = 4, lightingSpeed = 3,
                          lightingDirection = 0 };
        return new { id = Guid.NewGuid().ToString("N"),
                     name = p.Name,
                     sensorType = 17,
                     keys,
                     dpi,
                     performance,
                     other,
                     macros = macros.Select(m => ConvertMacro(m, p.Full)).ToArray() };
    }
}
