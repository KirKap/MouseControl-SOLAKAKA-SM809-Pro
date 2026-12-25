using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

// A native shell icon and popup menu. The main window's HWND survives Hide().
internal sealed partial class TrayIcon : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyData
    {
        public int Size;
        public IntPtr Window;
        public int Id, Flags, Callback;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public int State, Mask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public int InfoFlags;
        public Guid Guid;
        public IntPtr Balloon;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Position
    {
        public int X, Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIcon(int command, ref NotifyData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int RegisterWindowMessage(string message);
    [DllImport("user32.dll")]
    static extern IntPtr CreateIconFromResourceEx(byte[] image, int length, bool icon, int version, int x, int y,
                                                  int flags);
    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool AppendMenu(IntPtr menu, int flags, UIntPtr id, string text);
    [DllImport("user32.dll")]
    static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")]
    static extern int TrackPopupMenuEx(IntPtr menu, int flags, int x, int y, IntPtr window, IntPtr reserved);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out Position pos);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int metric);

    const int Callback = 0x8000 + 51;
    const int Add = 0, Modify = 1, Delete = 2, SetFocus = 3, SetVersion = 4;
    const int MessageFlag = 1, IconFlag = 2, TipFlag = 4, ShowTipFlag = 0x80;
    const int LeftDoubleClick = 0x203, RightUp = 0x205, ContextMenu = 0x7B, KeySelect = 0x401;
    readonly int taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    readonly HwndSource source;
    readonly Action<Command> execute;
    readonly Func<bool> canAct;
    NotifyData data;
    bool displayed, disposed, menuOpen, pendingUpdate;
    internal enum Command
    {
        Open = 1,
        Preferences,
        Exit
    }

    internal TrayIcon(Window window, Action<Command> execute, Func<bool> canAct)
    {
        this.execute = execute;
        this.canAct = canAct;
        data = new NotifyData { Size = Marshal.SizeOf(typeof(NotifyData)),
                                Window = new WindowInteropHelper(window).EnsureHandle(),
                                Id = 1,
                                Flags = MessageFlag | IconFlag | TipFlag | ShowTipFlag,
                                Callback = Callback,
                                Tip = Program.Title,
                                Version = 4 };
        source = HwndSource.FromHwnd(data.Window);
        source.AddHook(Handle);
    }

    static Color TaskbarInk()
    {
        if (SystemParameters.HighContrast)
            return SystemColors.WindowTextColor;
        try
        {
            const string theme = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            if (object.Equals(Registry.GetValue(theme, "SystemUsesLightTheme", 0), 1))
                return Colors.Black;
        }
        catch (System.Security.SecurityException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (IOException)
        {
        }
        return Colors.White;
    }

    // Top view of the SM809 Pro on a 16-unit grid. Keep the left thumb rest
    // and the exposed column of switches distinct even on a 100% taskbar.
    internal static DrawingImage Artwork(Color color)
    {
        var brush = new SolidColorBrush(color);
        var pen = new Pen(brush, 1.12) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round,
                                         EndLineCap = PenLineCap.Round };
        var drawing = new DrawingGroup();
        using (var ctx = drawing.Open())
        {
            ctx.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 16, 16));
            ctx.DrawGeometry(
                null, pen,
                Geometry.Parse(
                    "M4.45,5.1 L4.65,2.85 Q4.78,1.43 6.28,1.16 Q8.1,0.84 10.37,0.84 Q12.39,0.84 12.55,2.92 " +
                    "L12.58,3.12 C13.8,4.31 14.34,4.88 14.33,6.41 C14.28,10.54 12.26,15.17 8.68,15.17 Q6.3,15.17 " +
                    "3.9,13.15 C2.63,12.09 2.38,11.44 1.73,7.58 Q1.55,6.03 4.45,5.1 Z"));
            ctx.DrawLine(new Pen(brush, .94), new Point(8.5, 1), new Point(8.5, 4));
            ctx.DrawRoundedRectangle(brush, null, new Rect(7.67, 3.25, 1.66, 3.58), .82, .82);
            for (int i = 0; i < 3; i++)
                ctx.DrawRoundedRectangle(brush, null, new Rect(i == 2 ? 4.53 : 4, 6.05 + i * 2.21, 1.35, 1.40), .38,
                                         .38);
        }
        var result = new DrawingImage(drawing);
        result.Freeze();
        return result;
    }
    internal static BitmapSource Symbol(int pixels, Color color)
    {
        var visual = new DrawingVisual();
        using (var ctx = visual.RenderOpen()) ctx.DrawImage(Artwork(color), new Rect(0, 0, pixels, pixels));
        var image = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        return image;
    }
    internal static IntPtr CreateSymbol(int pixels, Color color)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Symbol(pixels, color)));
        using (var stream = new MemoryStream())
        {
            encoder.Save(stream);
            return CreateIconFromResourceEx(stream.ToArray(), (int)stream.Length, true, 0x30000, pixels, pixels, 0);
        }
    }
    internal bool Ensure()
    {
        if (disposed)
            return false;
        try
        {
            data.Tip = Program.Title;
            int size = Math.Max(16, GetSystemMetrics(49)); // SM_CXSMICON
            data.Icon = CreateSymbol(size, TaskbarInk());
            if (data.Icon == IntPtr.Zero)
                return false;
            if (displayed && Shell_NotifyIcon(Modify, ref data))
                return true;
            displayed = Shell_NotifyIcon(Add, ref data);
            if (displayed)
                Shell_NotifyIcon(SetVersion, ref data);
            return displayed;
        }
        catch (Exception)
        {
            // If the shell is unavailable, always leave a way back via the window.
            return false;
        }
        finally
        {
            if (data.Icon != IntPtr.Zero)
                DestroyIcon(data.Icon);
            data.Icon = IntPtr.Zero;
        }
    }

    internal static bool OpensMenu(int code)
    {
        return code == RightUp || code == ContextMenu || code == KeySelect;
    }
    IntPtr Handle(IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (disposed)
            return IntPtr.Zero;
        // Explorer restart, theme, system settings or display scale change.
        if ((taskbarCreated != 0 && message == taskbarCreated) || message == 0x031A || message == 0x001A ||
            message == 0x007E || message == 0x02E0)
        {
            if (!pendingUpdate)
            {
                pendingUpdate = true;
                source.Dispatcher.BeginInvoke(new Action(() =>
                                                         {
                                                             pendingUpdate = false;
                                                             if (!disposed && !Ensure())
                                                                 execute(Command.Open);
                                                         }));
            }
        }
        else if (message == Callback)
        {
            handled = true;
            int code = (int)(l.ToInt64() & 0xffff);
            // Ignore WM_LBUTTONUP and NIN_SELECT, including those sent during a double-click.
            if (menuOpen)
                return IntPtr.Zero;
            if (code == LeftDoubleClick)
                execute(Command.Open);
            else if (OpensMenu(code))
            {
                // One right-click can send both WM_RBUTTONUP and WM_CONTEXTMENU.
                menuOpen = true;
                Position pos;
                if (code == KeySelect)
                    pos = new Position { X = (short)w.ToInt64(), Y = (short)(w.ToInt64() >> 16) };
                else
                    GetCursorPos(out pos);
                source.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Popup(pos)));
            }
        }
        return IntPtr.Zero;
    }

    internal static IntPtr BuildMenu(bool enabled)
    {
        var menu = CreatePopupMenu();
        int flags = enabled ? 0 : 1;
        AppendMenu(menu, 0, (UIntPtr)Command.Open, L.T("Открыть окно"));
        AppendMenu(menu, flags, (UIntPtr)Command.Preferences, L.T("Настройки"));
        AppendMenu(menu, 0x800, UIntPtr.Zero, null);
        AppendMenu(menu, flags, (UIntPtr)Command.Exit, L.T("Выход"));
        return menu;
    }
    System.Windows.Controls.ContextMenu visibleMenu;
    void Popup(Position pos)
    {
        if (disposed)
            return;
        var owner = source.RootVisual as Window;
        if (owner != null && owner.IsVisible)
        {
            // Keep the WPF dispatcher running while the editor is visible.
            var popup = new System.Windows.Controls.ContextMenu {
                PlacementTarget = owner, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint
            };
            Action<Command,string> add = (id, label) => {
                var item = new System.Windows.Controls.MenuItem { Header = L.T(label), IsEnabled = id == Command.Open || canAct() };
                item.Click += (s,e) => source.Dispatcher.BeginInvoke(new Action(() => execute(id)));
                popup.Items.Add(item);
            };
            add(Command.Open,"Открыть окно");
            add(Command.Preferences,"Настройки");
            popup.Items.Add(new System.Windows.Controls.Separator());
            add(Command.Exit,"Выход");
            visibleMenu = popup;
            popup.Closed += (s,e) => { menuOpen = false; visibleMenu = null; };
            SetForegroundWindow(data.Window);
            popup.IsOpen = true;
            return;
        }
        var menu = BuildMenu(canAct());
        int result;
        try
        {
            SetForegroundWindow(data.Window);
            // TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_RIGHTALIGN | TPM_BOTTOMALIGN
            result = TrackPopupMenuEx(menu, 0x012A, pos.X, pos.Y, data.Window, IntPtr.Zero);
            PostMessage(data.Window, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            DestroyMenu(menu);
            menuOpen = false;
        }
        if (disposed)
            return;
        if (result == 0)
            Shell_NotifyIcon(SetFocus, ref data);
        else
            execute((Command)result);
    }
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (!source.IsDisposed)
            source.RemoveHook(Handle);
        if (displayed)
            Shell_NotifyIcon(Delete, ref data);
    }
}
