using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Linq;

// One HID interface may be split into several top-level collections by Windows.
// Only open data handles for the known SM809 reports, never the pointer or keyboard.
internal sealed class MouseHid : IDisposable
{
    const string K = "kernel32.dll", H = "hid.dll", S = "setupapi.dll";
    [DllImport(H)]
    static extern void HidD_GetHidGuid(out Guid id);
    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr parent, uint flags);
    [DllImport(S, SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr dev, ref Guid g, uint index, IntPtr data);
    [DllImport(S, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr h, IntPtr data, IntPtr detail, uint length,
                                                       out uint need, IntPtr dev);
    [DllImport(S)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
    [DllImport(K, CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition,
                                            uint flags, IntPtr tpl);
    [DllImport(H)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
    [DllImport(H)]
    static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport(H)]
    static extern int HidP_GetCaps(IntPtr pp, [Out] ushort[] caps);
    [DllImport(H)]
    static extern int HidP_GetButtonCaps(int type, [Out] byte[] buf, ref ushort len, IntPtr pp);
    [DllImport(H)]
    static extern int HidP_GetValueCaps(int type, [Out] byte[] buf, ref ushort len, IntPtr pp);
    [DllImport(H)]
    static extern bool HidD_GetAttributes(SafeFileHandle h, [In, Out] ushort[] a);
    [DllImport(H, SetLastError = true)]
    static extern bool HidD_GetFeature(SafeFileHandle h, [In, Out] byte[] b, int n);
    [DllImport(H, SetLastError = true)]
    static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
    static SafeFileHandle Open(string path, uint access, bool async = false)
    {
        var h = CreateFile(path, access, 3, IntPtr.Zero, 3, async ? 0x40000000u : 0, IntPtr.Zero);
        if (h.IsInvalid)
            throw new Win32Exception();
        return h;
    }
    static readonly Regex mousePath =
        new Regex(@"^\\\\\?\\hid#(?:vid_04f3&pid_|[^#]*_vid&000[12]04f3_pid&)(026[def]|809[def])(&|#|_)",
                  RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static int PathId(string path)
    {
        var m = mousePath.Match(path);
        return m.Success ? Convert.ToInt32(m.Groups[1].Value, 16) : 0;
    }
    internal static bool Matches(string path) { return PathId(path) != 0; }
    internal static List<string> Paths()
    {
        Guid g;
        HidD_GetHidGuid(out g);
        var ret = new List<string>();
        var h = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 18);
        if (h.ToInt64() == -1)
            throw new Win32Exception();
        var info = Marshal.AllocHGlobal(32);
        try
        {
            Marshal.WriteInt32(info, 32);
            for (uint i = 0; SetupDiEnumDeviceInterfaces(h, IntPtr.Zero, ref g, i, info); i++)
            {
                uint n;
                SetupDiGetDeviceInterfaceDetail(h, info, IntPtr.Zero, 0, out n, IntPtr.Zero);
                if (n < 8 || n > 65536)
                    continue;
                var b = Marshal.AllocHGlobal((int)n);
                try
                {
                    Marshal.WriteInt32(b, 8);
                    if (!SetupDiGetDeviceInterfaceDetail(h, info, b, n, out n, IntPtr.Zero))
                        continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(b, 4)).ToLowerInvariant();
                    if (Matches(path))
                        ret.Add(path);
                }
                finally
                {
                    Marshal.FreeHGlobal(b);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(info);
            SetupDiDestroyDeviceInfoList(h);
        }
        return ret;
    }
    sealed class Endpoint
    {
        internal string path;
        internal int id, version, input, feature;
        internal bool stat, read, write;
        // HIDP_CAPS is 32 USHORTs. The two capability record kinds are both 72 bytes.
        static HashSet<byte> Ids(IntPtr pp, ushort[] caps, int type)
        {
            var ids = new HashSet<byte>();
            for (int k = 0; k < 2; k++)
            {
                ushort count = caps[23 + type * 3 + k];
                if (count == 0 || count > 4000)
                    continue;
                var bytes = new byte[count * 72];
                int result = k == 0 ? HidP_GetButtonCaps(type, bytes, ref count, pp)
                                    : HidP_GetValueCaps(type, bytes, ref count, pp);
                if (result >= 0)
                    for (int n = 0; n < count; n++)
                        ids.Add(bytes[n * 72 + 2]);
            }
            return ids;
        }
        internal Endpoint(string p)
        {
            path = p;
            using (var h = Open(p, 0))
            {
                ushort[] attrs = { 12, 0, 0, 0, 0, 0 };
                if (!HidD_GetAttributes(h, attrs) || attrs[2] != 0x04f3 ||
                    !new[] { 621, 622, 623, 32925, 32926, 32927 }.Contains((int)attrs[3]))
                    return;
                id = attrs[3];
                version = attrs[4];
                IntPtr pp;
                if (!HidD_GetPreparsedData(h, out pp))
                    throw new Win32Exception();
                try
                {
                    var caps = new ushort[32];
                    if (HidP_GetCaps(pp, caps) < 0)
                        return;
                    input = caps[2];
                    feature = caps[4];
                    stat = input >= 10 && input <= 1024 && Ids(pp, caps, 0).Contains(4);
                    if (feature > 1 && feature <= 1024)
                    {
                        var reports = Ids(pp, caps, 2);
                        read = reports.Contains(5);
                        write = reports.Contains(6) && feature >= 32;
                    }
                }
                finally
                {
                    HidD_FreePreparsedData(pp);
                }
            }
        }
    }
    SafeFileHandle poll, write;
    FileStream stream;
    readonly System.Threading.Tasks.TaskCompletionSource<bool> statusReady =
        new System.Threading.Tasks.TaskCompletionSource<bool>();
    volatile byte[] last;
    volatile bool gone;
    int pid, version, pollLen, writeLen;
    public static int Count() { return Paths().Count; }
    static Endpoint Pick(List<Endpoint> list, Func<Endpoint, bool> test)
    {
        var items = list.Where(test).ToList();
        if (items.Count == 0)
            throw new Exception(L.T(
                "Не найден канал настройки SM809 Pro. Подключите мышь по USB и проверьте поддержку веб-драйвера."));
        if (items.Count > 1)
            throw new Exception(L.T("Оставьте подключённой одну мышь или один приёмник SM809 Pro."));
        return items[0];
    }
    public bool Writable
    {
        get {
            return write != null && !write.IsInvalid && !write.IsClosed && !gone;
        }
    }
    public DeviceStatus Connect(int expected, string[] paths)
    {
        var list = paths.Where(path => PathId(path) == expected)
                       .Select(path => new Endpoint(path))
                       .Where(ep => ep.id == expected)
                       .ToList();
        var s = Pick(list, x => x.stat);
        pid = expected;
        version = s.version;
        var r = list.Any(x => x.read) ? Pick(list, x => x.read) : null;
        var w = list.Any(x => x.write) ? Pick(list, x => x.write) : null;
        if (w != null && r != null)
        {
            writeLen = w.feature;
            version = w.version;
            try
            {
                write = Open(w.path, 0xc0000000);
            }
            catch (Win32Exception)
            { /* A read-only channel can still report its status. */
            }
        }
        if (r != null)
        {
            if (r == w && write != null)
                poll = write;
            else
            {
                try
                {
                    poll = Open(r.path, write != null ? 0xc0000000u : 0x80000000u);
                }
                catch (Win32Exception)
                {
                    poll = Open(r.path, 0);
                }
            }
            pollLen = r.feature;
        }
        stream = new FileStream(Open(s.path, 0x80000000, true), FileAccess.Read, s.input, true);
        Listen(s.input);
        Thread.Sleep(55);
        if (poll != null)
            Feature(poll, 5, pollLen);
        if (!statusReady.Task.Wait(3000))
            throw new Exception(L.T("Мышь не прислала статус. Разбудите её или подключите кабелем."));
        return Status();
    }
    async void Listen(int n)
    {
        try
        {
            while (true)
            {
                var b = new byte[n];
                int read = await stream.ReadAsync(b, 0, n).ConfigureAwait(false);
                if (read <= 0)
                    break;
                if (read >= 10 && b[0] == 4)
                {
                    last = b;
                    statusReady.TrySetResult(true);
                }
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            gone = true;
            statusReady.TrySetResult(true);
        }
    }
    static byte[] Feature(SafeFileHandle h, byte id, int length)
    {
        var b = new byte[length];
        b[0] = id;
        if (!HidD_GetFeature(h, b, length))
            throw new Win32Exception();
        if (b[0] != id)
            throw new Exception(L.T("Неожиданный номер ответа HID."));
        return b;
    }
    internal int ReportedLevel
    {
        get {
            var report = last;
            return !gone && report != null && report[1] != 0 && report[9] == 17 ? report[2] + 1 : 0;
        }
    }
    public DeviceStatus Status()
    {
        if (gone || last == null)
            throw new Exception(L.T("Мышь отключена. Подключите её снова."));
        return DeviceStatus.Parse(pid, version, last);
    }
    // Listen allocates a new buffer for every input report. Do not satisfy
    // a post-write check with the cached report from before the request.
    public DeviceStatus FreshStatus()
    {
        if (poll == null || gone || !Writable)
            throw new Exception(L.T("Мышь отключена. Подключите её снова."));
        var previous = last;
        Feature(poll, 5, pollLen);
        if (!SpinWait.SpinUntil(() => gone || last != previous, 1200))
            throw new Exception(L.Pick("После записи не получен новый отчёт мыши. Проверьте настройки после переподключения.",
                                       "No fresh status after the write. Check settings after reconnecting."));
        return Status();
    }
    public bool Send(int expected, int[] packet, bool reset)
    {
        var b = last;
        if (!Writable || expected != pid || b == null || b[1] == 0 || b[9] != 17)
            throw new Exception(L.T("Нет связи с PAW3311. Запись остановлена."));
        if (packet == null || packet.Length < 31 || packet.Length > 32 || packet.Any(x => x < 0 || x > 255) ||
            ((packet.Sum() - packet[3] + 6) & 255) != packet[3])
            throw new Exception(L.T("Некорректный пакет."));
        int cmd = packet[0];
        if (reset ? cmd != 15 || packet[4] != 255 : !new[] { 1, 2, 3, 4, 5, 6, 7, 8, 16, 17 }.Contains(cmd))
            throw new Exception(L.T("Неизвестная команда."));
        if (cmd == 1 && packet[2] == 2 && !Protocol.HasLeftClick(pid >= 0x809D, packet))
            throw new Exception(L.T("Не назначен левый клик."));
        if (cmd == 4 && b[8] == 49 && packet[4] < 4)
            throw new Exception(L.T("Снизьте частоту опроса до 250 Гц."));
        var report = new byte[writeLen];
        report[0] = 6;
        for (int i = 0; i < packet.Length; i++)
        {
            if (i + 1 < writeLen)
                report[i + 1] = (byte)packet[i];
            else if (packet[i] != 0)
                throw new Exception(L.T("Недостаточная длина отчёта."));
        }
        if (!HidD_SetFeature(write, report, report.Length))
            throw new Win32Exception();
        Thread.Sleep(65);
        return Feature(write, 6, writeLen)[1] == 1;
    }
    public void Dispose()
    {
        if (stream != null)
            stream.Dispose();
        if (write != null)
            write.Dispose();
        if (poll != null && poll != write)
            poll.Dispose();
    }
}
