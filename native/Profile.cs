using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class Step
{
    public string Kind = "down";
    public int Code, Delay;
    public int? OriginalDelay;
    public string Describe()
    {
        if (Kind == "wheel")
            return L.T(Code > 0 ? "Прокрутка вверх" : "Прокрутка вниз");
        if (Kind == "x" || Kind == "y")
            return L.T("Сдвиг по ") + Kind.ToUpper() + "   " + (Code > 0 ? "+" : "") + Code;
        if (Kind == "wait")
            return L.T("Пауза");
        return (Kind == "down" ? L.T("Нажать   ") : L.T("Отпустить   ")) + L.T(Catalog.KeyNames[Code]);
    }
}
public class Macro
{
    public string Id = Guid.NewGuid().ToString("N"), Name = L.T("Новый макрос");
    public int Mode = 2, Count = 1;
    public string Folder = "";
    public List<Step> Steps = new List<Step>();
    internal bool RequiresNewVersion { get { return Steps.Any(e => e.Kind == "wheel"); } }
    internal static string WheelWarning
    {
        get { return L.Pick("Прокрутка в макросе доступна только для New Version.",
                            "Wheel events in macros require New Version."); }
    }
    public void Validate()
    {
        Store.Require(Regex.IsMatch(Id, @"^[\w-]{1,48}$") && Store.NameOk(Name) &&
                          (Folder == "" || Store.NameOk(Folder)) && new[] { 1, 2, 4 }.Contains(Mode) &&
                          Count >= 1 && Count <= 255 && Steps.Count <= 125,
                      L.T("Проверьте имя, число повторов и длину макроса."));
        foreach (var e in Steps)
            Store.Require(e.Delay >= 0 && e.Delay <= 4095 &&
                              (!e.OriginalDelay.HasValue || e.OriginalDelay >= 0 && e.OriginalDelay <= 4095) &&
                              (((e.Kind == "x" || e.Kind == "y") && e.Code >= -127 && e.Code <= 127 && e.Code != 0 &&
                                e.Delay == 0) ||
                               e.Kind == "wait" || (e.Kind == "wheel" && (e.Code == 1 || e.Code == -1)) ||
                               // The vendor encoders treat Lang2 (145) as Shift in macros.
                               // Keep it available only for direct keyboard bindings.
                               ((e.Kind == "up" || e.Kind == "down") && e.Code != 145 && Catalog.KeyNames.ContainsKey(e.Code))),
                          L.T("Неизвестная команда макроса."));
    }
    internal void SetTiming(int? delay)
    {
        Store.Require(!delay.HasValue || (delay.Value >= 0 && delay.Value <= 4095), L.T("Пауза"));
        for (int i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            if (!delay.HasValue)
            {
                step.Delay = step.OriginalDelay ?? step.Delay;
                step.OriginalDelay = null;
                continue;
            }
            if (step.Kind == "x" || step.Kind == "y")
                continue;
            if (step.Kind != "wait" && (i + 1 == Steps.Count || Steps[i + 1].Kind == "wait"))
                continue;
            step.OriginalDelay = step.OriginalDelay ?? step.Delay;
            step.Delay = delay.Value;
        }
    }
    public byte[] Pack(bool full = true)
    {
        Validate();
        Store.Require(Steps.Count > 0, L.T("Макрос «") + Name + L.T("» пуст."));
        var held = new HashSet<int>();
        var data = new List<byte>();
        foreach (var e in Steps)
        {
            int key = e.Code, tag = 0;
            if (e.Kind == "x" || e.Kind == "y")
            {
                tag = e.Kind == "x" ? 64 : 80;
                // Classic uses separate opcodes for right/down. New Version
                // carries the direction only in the signed displacement.
                if (!full && key > 0)
                    tag++;
            }
            else if (e.Kind == "wheel")
            {
                Store.Require(full, WheelWarning);
                tag = 96;
            }
            else if (e.Kind == "wait")
                key = 0;
            else
            {
                bool down = e.Kind == "down";
                Store.Require(down ? held.Add(key) : held.Remove(key),
                              L.T("Нарушен порядок нажатий в макросе «") + Name + L.Pick("».", "”."));
                tag = key >= 240 ? 16 : key >= 224 ? 32 : 48;
                if (key >= 224)
                    key = 1 << (key & 7);
                if (!down)
                    tag |= 128;
            }
            data.Add((byte)(tag | (e.Delay >> 8)));
            data.Add((byte)e.Delay);
            data.Add(unchecked((byte)key));
        }
        Store.Require(held.Count == 0, L.T("Добавьте отпускание клавиши в макросе «") + Name + L.Pick("».", "”."));
        return data.ToArray();
    }
}
public class Profile
{
    public string Model = "SM809 Pro", Name = "Основной";
    internal string DisplayName
    {
        get {
            return Name == "Основной" ? L.T(Name) : Name;
        }
    }
    public bool Full = true;
    public string[] Buttons = (string[])Catalog.DefaultButtons.Clone();
    // Both plates use one hardware table. SmallButtons is read only for legacy imports.
    public bool SmallPanel;
    public int[] SmallSlots = { 1, 4, 9 };
    public string[] SmallButtons;
    internal void SelectPanel(bool small)
    {
        SmallPanel = small;
    }
    internal int SideCount
    {
        get {
            return SmallPanel ? 3 : 9;
        }
    }
    internal string PanelName
    {
        get {
            return SmallPanel ? L.T("3 кнопки") : L.T("9 кнопок");
        }
    }
    int Physical(int index) { return SmallPanel && index < 3 ? SmallSlots[index] - 1 : index; }
    internal string Assignment(int index) { return Buttons[Physical(index)]; }
    internal void Assign(int index, string value) { Buttons[Physical(index)] = value; }
    internal string DefaultAssignment(int index)
    {
        return Defaults(Full).Buttons[Physical(index)];
    }
    internal string DeviceAssignment(int position)
    {
        return Buttons[position];
    }
    internal IEnumerable<string[]> Tables()
    {
        yield return Buttons;
    }
    public List<Macro> Macros = new List<Macro>();
    internal void ResetMacroBindings(Macro macro)
    {
        var defaults = Defaults(Full);
        string binding = "macro:" + macro.Id;
        for (int i = 0; i < 16; i++)
            if (Buttons[i] == binding)
                Buttons[i] = defaults.Buttons[i];
    }
    public int Level = 1, Hz = 500, Lod = 2, Sleep = 20, Mode = 2;
    public int[] Dpi = { 1200, 1600, 2400, 3200, 6400, 16000 };
    public string[] Colors = { "#FF0000", "#245CFF", "#00FF00", "#FFFF00", "#00FFFF", "#FF00FF" };
    public string RGB = "#31F294";
    public bool Wake = true, Dim = true, Snap = false, Sync = true, Ripple = false;
    public static Profile Defaults(bool full)
    {
        var p = new Profile { Full = full };
        if (!full)
        {
            p.Buttons[2] = "key:0:30";
            p.Buttons[4] = "key:0:33";
            p.Buttons[5] = "key:0:32";
            p.Buttons[6] = "key:0:35";
            p.Buttons[7] = "key:0:34";
        }
        return p;
    }
    public string Label(int i)
    {
        string s = Assignment(i);
        var a = s.Split(':');
        if (a[0] == "key")
        {
            int m = int.Parse(a[1]);
            var mods = Enumerable.Range(0, 8).Where(j => (m & (1 << j)) != 0).Select(j => Catalog.KeyNames[224 + j]);
            int key = int.Parse(a[2]);
            return string.Join(" + ", key == 0 ? mods : mods.Concat(new[] { L.T(Catalog.KeyNames[key]) }));
        }
        if (a[0] == "macro")
            return Macros.Single(x => x.Id == a[1]).Name;
        if (a[0] == "burst")
            return L.T("ЛКМ") + " × " + (a[2] == "0" ? "∞" : a[2]);
        return L.T(s);
    }
    internal byte[] Binding(int i) { return Encode(i, DeviceAssignment(i)); }
    byte[] Encode(int i, string s)
    {
        byte[] code;
        if (Catalog.Codes.TryGetValue(s, out code))
            return code;
        var a = s.Split(':');
        if (a.Length == 2 && a[0] == "macro" && i < 16)
        {
            var m = Macros.Single(x => x.Id == a[1]);
            return new byte[] { 144, (byte)(m.Mode * 16 + Slot(i)), m.Mode == 2 ? (byte)m.Count : (byte)0 };
        }
        byte x1, x2;
        if (a.Length == 3 && byte.TryParse(a[1], out x1) && byte.TryParse(a[2], out x2))
        {
            if (a[0] == "key" && x2 >= 224 && x2 <= 231)
                return new byte[] { 112, (byte)(x1 | (1 << (x2 - 224))), 0 };
            if (a[0] == "key" && ((x2 == 0 && x1 != 0) || (x2 < 224 && Catalog.KeyNames.ContainsKey(x2))))
                return new byte[] { 112, x1, x2 };
            if (a[0] == "burst" && x1 >= 5)
                return new byte[] { 48, x1, x2 };
        }
        throw new InvalidDataException(L.T("Неверное назначение кнопки ") + (i + 1));
    }
    internal static int Slot(int i) { return i == 15 ? 12 : i + 1; }
    // The first report contains all seven top controls. Keep a usable click
    // even if the user changes a side panel or the second report fails.
    internal bool HasAlternateClick(int replacing = -1)
    {
        return Enumerable.Range(9, 7).Any(i => i != 11 && i != replacing && Buttons[i] == "Левый клик");
    }
    internal static string ClickRequired
    {
        get { return L.Pick("Сначала назначьте левый клик другой верхней кнопке.",
                            "Assign left click to another top button first."); }
    }
    internal static string SlotConflict
    {
        get { return L.Pick("Кнопки 12 и 16 используют одну ячейку макроса. Снимите макрос с одной из них.",
                            "Buttons 12 and 16 share a macro slot. Unassign one of the two macros."); }
    }
    internal bool MacroConflict(int i)
    {
        return (i == 11 || i == 15) && Buttons[i == 11 ? 15 : 11].StartsWith("macro:");
    }
    internal void Validate()
    {
        Store.Require(Model == "SM809 Pro" && Store.NameOk(Name) && Macros.Count <= 100 &&
                          Macros.Select(m => m.Id).Distinct().Count() == Macros.Count,
                      L.T("Профиль повреждён или создан для другой модели."));
        foreach (var m in Macros)
            m.Validate();
        Store.Require(new[] { 125, 250, 500, 1000 }.Contains(Hz) && Lod >= 1 && Lod <= 2 && Sleep >= 1 && Sleep <= 20,
                      L.T("Недопустимые параметры сенсора или питания."));
        Store.Require(Mode >= 0 && (Full ? (Mode <= 7 || Mode == 15) : Mode <= 10) && Store.ColorOk(RGB),
                      L.T("Режим подсветки не поддерживается."));
        Store.Require(Dpi.Length >= 1 && Dpi.Length <= 6 && Colors.Length == Dpi.Length && Level >= 0 &&
                          Level < Dpi.Length && Dpi.All(v => v >= 100 && v <= 24000 && v % 100 == 0) &&
                          Colors.All(Store.ColorOk),
                      L.T("Проверьте уровни DPI."));
        Store.Require(Buttons.Length == 18 && (Buttons[11] == "Левый клик" || (Full && HasAlternateClick())),
                      Full ? ClickRequired : L.T("Основная кнопка должна сохранять левый клик."));
        Store.Require(!Buttons[11].StartsWith("macro:") || !MacroConflict(11), SlotConflict);
        Store.Require(SmallSlots != null && SmallSlots.Length == 3 && SmallSlots.Distinct().Count() == 3 &&
                          SmallSlots.All(n => n >= 1 && n <= 9) &&
                          (SmallButtons == null || SmallButtons.Length == 3),
                      L.T("Проверьте позиции кнопок малой панели."));
        for (int i = 0; i < 18; i++)
            Encode(i, Buttons[i]);
        // Migrate only the previously active panel. The original file is backed up on save.
        if (SmallButtons != null && SmallPanel)
            for (int i = 0; i < 3; i++)
            {
                Encode(SmallSlots[i] - 1, SmallButtons[i]);
                Buttons[new[] {0,3,8}[i]] = SmallButtons[i];
            }
        SmallButtons = null;
        SmallSlots = new[] { 1, 4, 9 };
    }
}
public class Settings
{
    public int Format = 1, Active, Rotation = 2;
    public bool SlimRight;
    public List<Macro> Library = new List<Macro>();
    // Only assigned macros travel with an exported profile. All links point back
    // to the shared library while editing so changes propagate across profiles.
    internal void Attach(Profile p)
    {
        var additions = new List<Macro>();
        foreach (var m in p.Macros)
        {
            var existing = Library.SingleOrDefault(x => x.Id == m.Id);
            if (existing != null)
            {
                if (Store.Equal(existing, m))
                    continue;
                string id = m.Id;
                m.Id = Guid.NewGuid().ToString("N");
                foreach (var table in p.Tables())
                    for (int i = 0; i < table.Length; i++)
                        if (table[i] == "macro:" + id)
                            table[i] = "macro:" + m.Id;
            }
            additions.Add(m);
        }
        Store.Require(Library.Count + additions.Count <= 500,
                      L.T("В библиотеке нет места для импортируемых макросов."));
        Library.AddRange(additions);
    }
    internal void Sync()
    {
        foreach (var p in Profiles)
        {
            var references = new HashSet<string>(p.Tables().SelectMany(t => t));
            p.Macros = Library.Where(m => references.Contains("macro:" + m.Id)).ToList();
        }
    }
    internal void Remove(Macro m)
    {
        foreach (var p in Profiles)
            p.ResetMacroBindings(m);
        Library.Remove(m);
        Sync();
    }
    internal IEnumerable<string> Uses(Macro m)
    {
        foreach (var p in Profiles)
        {
            var indices =
                Enumerable.Range(0, 16)
                    .Where(i => p.Buttons[i] == "macro:" + m.Id)
                .Select(i => (i + 1).ToString())
                    .ToList();
            if (indices.Count > 0)
                yield return p.DisplayName + L.Pick("  № ", "  #") + string.Join(", ", indices);
        }
    }
    public bool Dark = true, TimedShortcut = false, MacroDelays = true;
    public bool StartInTray, CloseToTray, English;
    public WindowPlacement Placement;
    public string Accent = "#67EDAC";
    public List<Profile> Profiles = new List<Profile> { new Profile { Mode = 15, RGB = "#FF1616" } };
    public void Validate()
    {
        Store.Require(Rotation >= 0 && Rotation <= 3 && Format == 1 && Store.ColorOk(Accent) && Profiles.Count > 0 &&
                          Profiles.Count <= 100 && Active >= 0 && Active < Profiles.Count,
                      L.T("Неверный формат настроек."));
        Store.Require(Library.Count <= 500 && Library.Select(m => m.Id).Distinct().Count() == Library.Count,
                      L.T("Проверьте библиотеку макросов."));
        foreach (var m in Library)
            m.Validate();
        foreach (var p in Profiles)
            p.Validate();
    }
}
internal static class Store
{
    internal static string Dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config");
    internal static string FileName
    {
        get {
            return Path.Combine(Dir, "Vector.json");
        }
    }
    const int Max = 8 * 1024 * 1024;
    internal static void Require(bool ok, string msg)
    {
        if (!ok)
            throw new InvalidDataException(msg);
    }
    internal static bool ColorOk(string s) { return s != null && Regex.IsMatch(s, @"^#[0-9a-fA-F]{6}\z"); }
    internal static bool NameOk(string s)
    {
        return !string.IsNullOrWhiteSpace(s) && s.Length <= 48 && !s.Any(char.IsControl);
    }
    static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = Max, RecursionLimit = 20 };
    }
    internal static bool Equal<T>(T a, T b) { return Json().Serialize(a) == Json().Serialize(b); }
    internal static T Copy<T>(T x) { return Json().Deserialize<T>(Json().Serialize(x)); }
    internal static T Load<T>(string path)
    {
        Require(new FileInfo(path).Length <= Max, L.T("Файл больше 8 МБ."));
        var raw = File.ReadAllText(path, Encoding.UTF8);
        var meta = Json().Deserialize<Dictionary<string, object>>(raw);
        if (typeof(T) == typeof(Profile) && meta != null && meta.ContainsKey("format") && meta.ContainsKey("protocolId"))
            return (T)(object)HubProfile.Parse(raw);
        if (typeof(T) == typeof(Profile) && meta != null && meta.ContainsKey("keys") && meta.ContainsKey("dpi"))
            return (T)(object)DriverImport.Parse(raw);
        string[] needed = typeof(T) == typeof(Profile) ? new[] { "Model", "Buttons", "Macros", "Dpi", "Full" }
                          : typeof(T) == typeof(MacroArchive) ? new[] { "Format", "Items" }
                          : typeof(T) == typeof(Macro) ? new[] { "Name", "Steps", "Mode" }
                                                       : new[] { "Format", "Profiles", "Active" };
        Require(meta != null && needed.All(meta.ContainsKey), L.T("Файл не соответствует выбранному формату."));
        var data = Json().Deserialize<T>(raw);
        if (data is Settings)
        {
            var cfg = (Settings)(object)data;
            cfg.Validate();
            foreach (var p in cfg.Profiles)
                cfg.Attach(p);
            cfg.Sync();
            cfg.Validate();
        }
        if (data is Profile)
            ((Profile)(object)data).Validate();
        if (data is Macro)
            ((Macro)(object)data).Validate();
        return data;
    }
    internal static void Save(string path, object data, bool backup = false)
    {
        if (data is Settings)
            ((Settings)data).Validate();
        string json = Json().Serialize(data);
        Require(Encoding.UTF8.GetByteCount(json) <= Max, L.T("Конфигурация больше 8 МБ."));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if (backup && File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == json)
            return;
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (!File.Exists(path))
                File.Move(temp, path);
            else
                File.Replace(temp, path, backup ? path + ".bak" : null);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
}
