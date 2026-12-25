using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

internal partial class Editor
{
    // Foreground only. Keep the normal WPF messages intact. A mouse can expose
    // a keyboard collection as well as a pointer, so check the originating PID
    // before interpreting a key as one of the programmable buttons.
    [StructLayout(LayoutKind.Sequential)]
    struct InputRegistration
    {
        internal ushort page, usage;
        internal uint flags;
        internal IntPtr window;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct InputPacket
    {
        internal uint type, size;
        internal IntPtr source, flags;
        internal ushort scan, keyFlags, buttons, value;
        internal int rawButtons, x, y, extra;
    }
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(InputRegistration[] entries, uint count, uint stride);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr packet, uint command, out InputPacket result, ref uint size, uint header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder name, ref uint length);

    HwndSource inputSource;
    bool rawMouse, rawKeys;
    int inputPid, lastLevel;
    bool matchedProfile;
    MouseLink inputLink;
    Profile inputProfile;
    bool inputSmall;
    byte mouseModifiers;
    readonly Dictionary<IntPtr, int> inputSources = new Dictionary<IntPtr, int>();
    readonly Dictionary<int, int> depressed = new Dictionary<int, int>();
    DispatcherTimer levelWatcher;
    bool InputActive
    {
        get { return !closed && IsActive && IsVisible && IsEnabled && WindowState != WindowState.Minimized &&
                     tab == 0 && !recording && !listening && !busy && !choosingPanel; }
    }

    void InitFeedback()
    {
        if (test) return;
        SourceInitialized += (s, e) =>
        {
            inputSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            inputSource.AddHook(WindowInput);
        };
        Activated += (s, e) => SyncFeedback();
        Deactivated += (s, e) => StopFeedback();
        IsVisibleChanged += (s, e) => SyncFeedback();
        IsEnabledChanged += (s, e) => SyncFeedback();
        StateChanged += (s, e) => SyncFeedback();
        Closed += (s, e) => StopFeedback();
        PreviewMouseDown += FallbackButton;
        PreviewMouseUp += FallbackButton;
        PreviewMouseWheel += (s, e) =>
        {
            if (!rawMouse && InputActive) WheelInput(e.Delta);
        };
        MouseLeave += (s, e) =>
        {
            if (!rawMouse && depressed.Count > 0) ClearInput();
        };
    }
    bool Subscribe(ushort usage, bool enable)
    {
        var entry = new InputRegistration { page = 1, usage = usage, flags = enable ? 0x2000u : 1u,
                                            window = enable ? inputSource.Handle : IntPtr.Zero };
        return RegisterRawInputDevices(new[] { entry }, 1, (uint)Marshal.SizeOf(typeof(InputRegistration)));
    }
    void StopFeedback()
    {
        if (rawMouse) Subscribe(2, false);
        if (rawKeys) Subscribe(6, false);
        rawMouse = rawKeys = matchedProfile = false;
        if (levelWatcher != null) levelWatcher.Stop();
        inputPid = lastLevel = 0;
        inputLink = null;
        inputProfile = null;
        inputSources.Clear();
        ClearInput();
    }
    void ClearInput()
    {
        mouseModifiers = 0;
        depressed.Clear();
        ResetMotion();
    }
    void SyncFeedback()
    {
        if (test) return;
        var active = activeLink;
        if (!InputActive || inputSource == null || inputSource.IsDisposed)
        {
            StopFeedback();
            return;
        }
        if (inputLink != active || inputProfile != P || inputSmall != P.SmallPanel)
        {
            StopFeedback();
            inputLink = active;
            inputPid = active == null ? 0 : active.Id;
            inputProfile = P;
            inputSmall = P.SmallPanel;
            lastLevel = active == null || active.Client == null ? 0 : active.Client.ReportedLevel;
        }
        if (!rawMouse) rawMouse = Subscribe(2, true);
        bool matched = active != null && active.Status.Ready && active.Status.Full == P.Full;
        matchedProfile = matched;
        if (matched && !rawKeys) rawKeys = Subscribe(6, true);
        if (!matched && rawKeys)
        {
            Subscribe(6, false);
            rawKeys = false;
            ClearInput();
        }
        if (matched && active.Client != null)
        {
            if (levelWatcher == null)
            {
                levelWatcher = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                levelWatcher.Tick += (s, e) => WatchLevel();
            }
            if (!levelWatcher.IsEnabled) levelWatcher.Start();
        }
        else if (levelWatcher != null) levelWatcher.Stop();
    }
    void WatchLevel()
    {
        if (!InputActive || inputLink == null || inputLink.Client == null || busy) return;
        // Only sample the last unsolicited status. Never poll the mouse for animation.
        int level = inputLink.Client.ReportedLevel;
        int previous = lastLevel;
        lastLevel = level;
        if (level == 0 || previous == 0 || level == previous) return;
        int id = ButtonMotion.DpiChange(P, previous, level);
        if (id >= 0)
        {
            Trigger(id, inputTime.Elapsed.TotalMilliseconds);
            RunMotion();
        }
    }

    int SourcePid(IntPtr source)
    {
        int result;
        if (inputSources.TryGetValue(source, out result)) return result;
        uint count = 1024;
        var path = new StringBuilder((int)count);
        uint length = GetRawInputDeviceInfo(source, 0x20000007, path, ref count);
        result = length == uint.MaxValue || length == 0 ? 0 : MouseHid.PathId(path.ToString());
        inputSources[source] = result;
        return result;
    }
    IntPtr WindowInput(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == 0xFE)
        {
            inputSources.Remove(l);
            if (w.ToInt64() == 2) ClearInput();
        }
        // RIM_INPUT only. Leave WM_INPUT unhandled so DefWindowProc can clean up.
        if (message != 0xFF || w != IntPtr.Zero || !InputActive) return IntPtr.Zero;
        // The application targets x64. RAWINPUTHEADER is 24 bytes and
        // RAWMOUSE adds 24, while RAWKEYBOARD adds 16.
        uint size = 48;
        InputPacket packet;
        if (GetRawInputData(l, 0x10000003, out packet, ref size, 24) == uint.MaxValue ||
            size < 40 || packet.type > 1 || (packet.type == 0 && packet.buttons == 0)) return IntPtr.Zero;
        if ((packet.type == 1 && !rawKeys) || (packet.type == 0 && !rawMouse)) return IntPtr.Zero;
        if (inputPid != 0 && SourcePid(packet.source) != inputPid) return IntPtr.Zero;
        if (packet.type == 0) MousePacket(packet.buttons, unchecked((short)packet.value));
        else if (inputPid != 0) DeviceKey(packet);
        return IntPtr.Zero;
    }
    void FallbackButton(object sender, MouseButtonEventArgs e)
    {
        if (!rawMouse && InputActive)
            PointerButton(MouseUsage(e.ChangedButton) - 240, e.ButtonState == MouseButtonState.Pressed);
    }
    void MousePacket(int flags, int delta)
    {
        for (int i = 0; i < 5; i++)
        {
            if ((flags & (1 << (2 * i))) != 0) PointerButton(i, true);
            if ((flags & (2 << (2 * i))) != 0) PointerButton(i, false);
        }
        if ((flags & 0x400) != 0) WheelInput(delta);
    }
    static readonly int[] defaultButtons = { 11, 12, 13 };
    void PointerButton(int button, bool down)
    {
        int position = -1;
        if (down)
        {
            if (!matchedProfile && button < defaultButtons.Length) position = defaultButtons[button];
            else if (matchedProfile || inputPid == 0) position = ButtonMotion.Find(P, 16, (byte)(1 << button), 0);
        }
        Track(button + 240, position, down);
    }
    void WheelInput(int delta)
    {
        if (delta == 0) return;
        double now = inputTime.Elapsed.TotalMilliseconds;
        int id = !matchedProfile || !P.Full ? (delta > 0 ? 16 : 17)
            : ButtonMotion.Find(P, 16, (byte)(delta > 0 ? 32 : 64), 0);
        if (id >= 0)
        {
            Trigger(id, now, Math.Abs(delta));
            RunMotion();
        }
    }
    void DeviceKey(InputPacket packet)
    {
        if (packet.value == 0xff || packet.scan == 0xff) return;
        bool down = (packet.keyFlags & 1) == 0, extended = (packet.keyFlags & 2) != 0;
        int code = packet.value == 0x10 ? (packet.scan == 0x36 ? 229 : 225)
                 : packet.value == 0x11 ? (extended ? 228 : 224)
                 : packet.value == 0x12 ? (extended ? 230 : 226)
                 : packet.value == 13 && extended ? 88 : Usage(KeyInterop.KeyFromVirtualKey(packet.value));
        if (code == 0) return;
        int id = -1;
        if (code >= 224 && code <= 231)
        {
            byte bit = (byte)(1 << (code - 224));
            if (down) mouseModifiers |= bit;
            else mouseModifiers &= (byte)~bit;
            if (down) id = ButtonMotion.Find(P, 112, bit, 0);
        }
        else if (down) id = ButtonMotion.Find(P, 112, mouseModifiers, (byte)code);
        Track(code, id, down);
    }
    void Trigger(int position, double now, int delta = 120)
    {
        if (position >= 16) motion.Wheel(position == 16 ? delta : -delta, now);
        else motion.Pulse(position, now);
    }
    void Track(int channel, int position, bool down)
    {
        if (down)
        {
            if (position < 0 || depressed.ContainsKey(channel)) return;
            depressed[channel] = position;
        }
        else
        {
            if (!depressed.TryGetValue(channel, out position)) return;
            depressed.Remove(channel);
        }
        double now = inputTime.Elapsed.TotalMilliseconds;
        if (position < 16) motion.Press(position, down, now);
        else if (down) Trigger(position, now);
        RunMotion();
    }
}
