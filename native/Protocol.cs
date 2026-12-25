using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

internal enum ConnectionKind
{
    Radio,
    Bluetooth,
    Usb
}
internal sealed class DeviceStatus
{
    public int Id, Sensor, Level, Rate, Battery, Charge, Effect, MaxRate;
    public bool Linked;
    public string Version;
    public bool Full
    {
        get {
            return Id >= 32925;
        }
    }
    internal static ConnectionKind Connection(int pid)
    {
        switch (pid)
        {
        case 0x026F:
        case 0x809F:
            return ConnectionKind.Radio;
        case 0x026D:
        case 0x809D:
            return ConnectionKind.Bluetooth;
        case 0x026E:
        case 0x809E:
            return ConnectionKind.Usb;
        default:
            throw new ArgumentOutOfRangeException("pid");
        }
    }
    internal static string Name(ConnectionKind kind)
    {
        return kind == ConnectionKind.Radio ? "2.4G" : kind == ConnectionKind.Usb ? "USB" : "Bluetooth";
    }
    public string Transport
    {
        get {
            return Name(Connection(Id));
        }
    }
    public int? BatteryPercent
    {
        get {
            if (Charge == 2)
                return 100;
            return Battery >= 0 && Battery <= 100 ? (int?)Battery : null;
        }
    }
    public bool ExternalPower
    {
        get {
            return Charge == 1 || Connection(Id) == ConnectionKind.Usb;
        }
    }
    public string Power
    {
        get {
            string amount = BatteryPercent.HasValue ? BatteryPercent + "%" : null;
            if (Charge == 1)
                return L.T("Идёт зарядка") + (amount == null ? "" : " · " + amount);
            return amount ?? L.T("Нет данных");
        }
    }
    public bool Ready
    {
        get {
            return Linked && Sensor == 17;
        }
    }
    public string EffectName
    {
        get {
            string name = Effect >= 0 && Effect < Catalog.Lighting.Length ? Catalog.Lighting[Effect] : null;
            return L.T(name ?? "Нет данных");
        }
    }
    public static DeviceStatus Parse(int pid, int version, byte[] bytes)
    {
        Store.Require(new[] { 621, 622, 623, 32925, 32926, 32927 }.Contains(pid) && bytes.Length >= 10 &&
                          bytes[0] == 4,
                      L.T("Неизвестная модель или отчёт HID."));
        return new DeviceStatus { Id = pid,
                                  Version = version.ToString("X4"),
                                  Linked = bytes[1] != 0,
                                  Level = bytes[2] + 1,
                                  Rate = new byte[] { 1, 2, 4, 8 }.Contains(bytes[3]) ? 1000 / bytes[3] : 0,
                                  Battery = bytes[4],
                                  Charge = bytes[5],
                                  Effect = bytes[6],
                                  MaxRate = bytes[8],
                                  Sensor = bytes[9] };
    }
}
[Flags]
internal enum Part
{
    Buttons = 1,
    Dpi = 2,
    Rate = 4,
    Sensor = 8,
    Power = 16,
    Light = 32,
    All = 63
}
internal sealed class Protocol
{
    public static string[] Labels = { "Кнопки и макросы", "Уровни DPI", "Частота опроса",
                                      "Сенсор",           "Питание",    "Подсветка" };
    int seq = 1;
    static byte[] Rgb(string s)
    {
        return new[] { 1, 3, 5 }.Select(i => Convert.ToByte(s.Substring(i, 2), 16)).ToArray();
    }
    int[] Frame(int cmd, int part, IEnumerable<byte> body, int pad = 255)
    {
        seq = (seq + 1) & 255;
        var bytes = new List<int> { cmd, seq, part, 0 };
        bytes.AddRange(body.Select(b => (int)b));
        Store.Require(bytes.Count <= 31, L.T("Пакет HID не помещается в отчёт."));
        while (bytes.Count < 31)
            bytes.Add(pad);
        bytes[3] = (bytes.Sum() + 6) & 255;
        if (cmd == 16)
            bytes.Add(0);
        return bytes.ToArray();
    }
    public List<int[]> Reset() { return new List<int[]> { Frame(15, 1, new byte[] { 255 }, 0) }; }
    internal static bool HasLeftClick(bool full, int[] first)
    {
        return first.Length >= 25 && Enumerable.Range(0, full ? 7 : 1).Any(i =>
            first[4 + i * 3] == 16 && first[5 + i * 3] == 1 && first[6 + i * 3] == 0);
    }
    internal static Part Changes(Profile a, Profile b)
    {
        if (a.Full != b.Full) return Part.All;
        Part parts = 0;
        if (!a.Buttons.SequenceEqual(b.Buttons) || !Store.Equal(a.Macros, b.Macros))
        {
            var x = new Protocol().Build(a, Part.Buttons);
            var y = new Protocol().Build(b, Part.Buttons);
            if (!x.SelectMany(v => v).SequenceEqual(y.SelectMany(v => v))) parts |= Part.Buttons;
        }
        if (a.Level != b.Level || !a.Colors.SequenceEqual(b.Colors) || !a.Dpi.SequenceEqual(b.Dpi)) parts |= Part.Dpi;
        if (a.Hz != b.Hz) parts |= Part.Rate;
        if (a.Lod != b.Lod || a.Snap != b.Snap || a.Sync != b.Sync || a.Ripple != b.Ripple) parts |= Part.Sensor;
        if (a.Sleep != b.Sleep || a.Dim != b.Dim || a.Wake != b.Wake) parts |= Part.Power;
        if (a.Mode != b.Mode || (b.Mode == 15 && a.RGB != b.RGB)) parts |= Part.Light;
        return parts;
    }
    public List<int[]> Build(Profile p, Part parts)
    {
        p.Validate();
        var packets = new List<int[]>();
        if (parts.HasFlag(Part.Buttons))
        {
            int[] order = { 11, 12, 13, 14, 15, 9, 10, 0, 1, 2, 3, 4, 5, 8, 6, 7, 16, 17 };
            packets.Add(Frame(1, 2, order.Take(9).SelectMany(p.Binding)));
            packets.Add(Frame(1, 18, order.Skip(9).Take(p.Full ? 9 : 7).SelectMany(p.Binding)));
            var assignments = Enumerable.Range(0, 16).Where(i => p.DeviceAssignment(i).StartsWith("macro:")).ToList();
            if (assignments.Count > 0)
                packets.Add(Frame(17, 1, new byte[] { 255 }, 0));
            foreach (int i in assignments)
            {
                var data = p.Macros.Single(m => p.DeviceAssignment(i) == "macro:" + m.Id).Pack(p.Full);
                int n = (data.Length + 24) / 25;
                for (int j = 0; j < n; j++)
                {
                    var chunk = data.Skip(j * 25).Take(25).ToArray();
                    var header = new[] { (byte)(chunk.Length + 1), (byte)Profile.Slot(i) };
                    packets.Add(Frame(16, (j << 4) | n, header.Concat(chunk), 0));
                }
            }
        }
        if (parts.HasFlag(Part.Dpi))
        {
            // Older local files with a 100 DPI stage must still load for editing.
            Store.Require(p.Dpi.All(x => x >= 200),
                          L.Pick("Перед записью увеличьте ступени ниже 200 DPI.",
                                 "Raise any stage below 200 DPI before writing."));
            var body = new List<byte> { (byte)p.Level, (byte)((1 << p.Dpi.Length) - 1) };
            for (int i = 0; i < 8; i++)
            {
                int v = i < p.Dpi.Length ? p.Dpi[i] / 100 - 1 : 65535;
                body.Add((byte)(v & 255));
                body.Add((byte)(v >> 8));
            }
            packets.Add(Frame(2, 2, body));
            packets.Add(Frame(2, 18, body));
            packets.Add(Frame(
                3, 1, Enumerable.Range(0, 8).SelectMany(i => Rgb(i < p.Colors.Length ? p.Colors[i] : "#EA5E56"))));
        }
        if (parts.HasFlag(Part.Rate))
            packets.Add(Frame(4, 1, new[] { (byte)(1000 / p.Hz) }, 0));
        if (parts.HasFlag(Part.Sensor))
        {
            packets.Add(Frame(5, 1, new[] { (byte)p.Lod }));
            packets.Add(
                Frame(8, 1, new[] { Convert.ToByte(p.Snap), Convert.ToByte(p.Sync), Convert.ToByte(p.Ripple) }));
        }
        if (parts.HasFlag(Part.Power))
            packets.Add(Frame(7, 1, new[] { (byte)p.Sleep, Convert.ToByte(p.Wake), Convert.ToByte(p.Dim) }));
        if (parts.HasFlag(Part.Light))
        {
            var body = new List<byte> { 255, (byte)p.Mode, 0, 0 };
            if (p.Mode == 15)
                body.AddRange(Rgb(p.RGB));
            packets.Add(Frame(6, 1, body));
        }
        Store.Require(packets.Count > 0, L.T("Выберите настройки для записи."));
        return packets;
    }
    public static void Transmit(DeviceStatus device, Profile p, List<int[]> packets,
                                Func<int, int[], bool, bool> send, Action<int, int> progress,
                                Action<int> delay = null, Func<DeviceStatus> refresh = null)
    {
        Store.Require(device != null && device.Ready, L.T("Устройство не подтвердило связь с PAW3311."));
        Store.Require(device.Full == p.Full, L.T("Сначала выберите профиль для этой ревизии."));
        Store.Require(device.MaxRate != 49 || !packets.Any(frame => frame[0] == 4 && frame[4] < 4),
                      L.T("В этом режиме доступны только 125 и 250 Гц."));
        if (delay == null)
            delay = Thread.Sleep;
        int n = 0;
        foreach (var frame in packets)
        {
            bool ok = false;
            for (int retry = 0; retry < 3 && !ok; retry++)
            {
                delay(100 + 50 * retry);
                ok = send(device.Id, frame, frame[0] == 15);
            }
            Store.Require(ok, L.T("Нет подтверждения пакета ") + (n + 1) + L.T(" из ") + packets.Count + ".");
            // Report 4 returns the effect number but no RGB. Retry the read, never the write.
            bool light = frame[0] == 6;
            if (device.Full && refresh != null && (light || frame[0] == 4 || (frame[0] == 2 && frame[2] == 18)))
            {
                bool dpi = frame[0] == 2;
                for (int sample = 0; sample < 2; sample++)
                {
                    var report = refresh();
                    Store.Require(report != null && report.Id == device.Id && report.Ready,
                                  L.T("Нет связи с PAW3311. Запись остановлена."));
                    if (light)
                    {
                        if (report.Effect == frame[5])
                            break;
                        Store.Require(sample == 0,
                            L.Pick("Ожидался режим подсветки ", "Expected lighting mode ") + frame[5] +
                            L.Pick(", мышь сообщает ", ", the mouse reports ") + report.Effect + ".");
                        delay(150);
                        continue;
                    }
                    if (dpi ? report.Level == frame[4] + 1 : report.Rate == 1000 / frame[4])
                        break;
                    Store.Require(sample == 0, dpi
                        ? L.Pick("Мышь сообщает другую активную ступень DPI.", "The active DPI stage does not match.")
                        : L.Pick("Мышь сообщает другую частоту опроса.", "The polling rate does not match."));
                }
            }
            progress(++n, packets.Count);
            if (frame[0] == 16 || frame[0] == 17)
                delay(120);
            if (frame[0] == 2)
                delay(200);
        }
    }
}
