using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Opt-in test against the desktop shell. No registry writes, config access or HID.
internal sealed partial class TrayIcon
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetMenuString(IntPtr menu, int id, StringBuilder text, int count, int flags);
    [DllImport("user32.dll")]
    static extern bool EndMenu();
    async Task Notify(params int[] codes)
    {
        foreach (int code in codes)
            if (!PostMessage(data.Window, Callback, IntPtr.Zero, new IntPtr((data.Id << 16) | code)))
                throw new Exception("Failed to post tray notification " + code);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }
    internal async Task VisibleMenu()
    {
        await Notify(RightUp, ContextMenu);
        TraySmoke.Check(menuOpen && visibleMenu != null && visibleMenu.IsOpen, "WPF dispatcher responsive with menu open");
        visibleMenu.IsOpen = false;
        for (int i=0; i<30 && menuOpen; i++) await Task.Delay(20);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(!menuOpen,"visible menu released");
    }
    internal Task DoubleClick()
    {
        return Notify(0x201, 0x202, 0x400, 0x203, 0x202, 0x400);
    }
    internal async Task CheckClicks(Window editor)
    {
        TraySmoke.Check(displayed && !disposed, "registered with Explorer");
        TraySmoke.Check(data.Tip == (L.English ? "Mouse Control" : "Настройка мыши") &&
                            (data.Flags & (TipFlag | ShowTipFlag)) == (TipFlag | ShowTipFlag),
                        "native tooltip with the window title");
        var commands = new List<string>();
        HwndSourceHook watch = delegate(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0117) // WM_INITMENUPOPUP
            {
                foreach (int id in new[] { 1, 2, 3 })
                {
                    var buf = new StringBuilder(64);
                    GetMenuString(w, id, buf, buf.Capacity, 0);
                    commands.Add(buf.ToString());
                }
                EndMenu();
                PostMessage(hwnd, 0x001F, IntPtr.Zero, IntPtr.Zero);
            }
            return IntPtr.Zero;
        };
        source.AddHook(watch);
        try
        {
            await Notify(0x201, 0x202, 0x400);
            TraySmoke.Check(!editor.IsVisible && !menuOpen && commands.Count == 0,
                            "single left-click leaves the window and menu hidden");
            foreach (var codes in new[] { new[] { RightUp, ContextMenu }, new[] { KeySelect } })
            {
                commands.Clear();
                await Notify(codes);
                string expected = L.English ? "Open window|Settings|Exit" : "Открыть окно|Настройки|Выход";
                TraySmoke.Check(!editor.IsVisible && !menuOpen && string.Join("|", commands) == expected,
                                "single menu for " + codes[0] + " [" + string.Join("|", commands) + "]");
            }
            commands.Clear();
            await DoubleClick();
            TraySmoke.Check(!menuOpen && commands.Count == 0, "double-click skips the menu");
        }
        finally
        {
            source.RemoveHook(watch);
        }
    }
}

internal partial class Editor
{
    // Real HWNDs, hidden from the taskbar and fully transparent. All config
    // changes are restricted to the in-memory settings of these test windows.
    static Editor PlacementWindow(Settings data)
    {
        // WPF requires ShowActivated for the first Show of a maximized window.
        return new Editor(data, true) { ShowInTaskbar = false,
                                        ShowActivated = data.Placement != null && data.Placement.Maximized,
                                        WindowStyle = WindowStyle.None,
                                        AllowsTransparency = true,
                                        Opacity = 0,
                                        IsHitTestVisible = false };
    }
    static bool SamePosition(Rect a, Rect b)
    {
        return Math.Abs(a.Left - b.Left) < 2 && Math.Abs(a.Top - b.Top) < 2 && Math.Abs(a.Width - b.Width) < 2 &&
               Math.Abs(a.Height - b.Height) < 2;
    }
    async Task CheckTurnClock()
    {
        manualAnimation = true;
        cfg.Rotation = 2;
        foreach (bool slim in new[] { false, true })
        {
            cfg.SlimRight = slim;
            foreach (int target in new[] { 9, 0 })
            {
                SelectButton(target);
                StartTurnClock(TurnDuration[cfg.Rotation]);
                var samples = new List<double>();
                EventHandler sample = (s, e) => samples.Add(yaw);
                CompositionTarget.Rendering += sample;
                try
                {
                    for (int i = 0; i < 100 && frame != null; ++i)
                        await Task.Delay(25);
                }
                finally
                {
                    CompositionTarget.Rendering -= sample;
                }
                TraySmoke.Check(
                    frame == null && tick == null && yaw == (target == 0 ? 0 : 1) &&
                        samples.Any(value => value > 0 && value < 1) &&
                        samples.Zip(samples.Skip(1), (a, b) => target == 0 ? a >= b : a <= b).All(ok => ok),
                    "WPF turn to " + target + ", slim " + slim + ", samples " + samples.Distinct().Count());
            }
        }
        manualAnimation = false;
    }
    internal static async Task CheckPlacement()
    {
        var data = new Settings();
        var work = SystemParameters.WorkArea;
        var initial = PlacementWindow(data);
        initial.WindowStartupLocation = WindowStartupLocation.Manual;
        initial.Width = Math.Min(1176, work.Width);
        initial.Height = Math.Min(846, work.Height);
        initial.Left = work.Left + Math.Min(117, work.Width - initial.Width);
        initial.Top = work.Top + Math.Min(78, work.Height - initial.Height);
        initial.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await initial.CheckTurnClock();
        Rect expected = new Rect(initial.Left, initial.Top, initial.ActualWidth, initial.ActualHeight);
        initial.Close();
        TraySmoke.Check(data.Placement != null && !data.Placement.Maximized, "remember on ordinary close");

        data = Store.Copy(data);
        data.CloseToTray = data.StartInTray = true;
        var reopened = PlacementWindow(data);
        reopened.Start(false);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(SamePosition(expected, reopened.RestoreBounds), "restore size and coordinates on next start");
        reopened.WindowState = WindowState.Maximized;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        reopened.Close();
        TraySmoke.Check(!reopened.IsVisible && data.Placement.Maximized, "remember maximized when hiding to tray");
        var saved = Store.Copy(data.Placement);
        reopened.TrayCommand(TrayIcon.Command.Exit);
        TraySmoke.Check(Store.Equal(data.Placement, saved), "exit from tray preserves normal bounds");

        var hidden = PlacementWindow(data);
        hidden.Start(true);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(!hidden.IsVisible, "maximized preference respects silent login");
        hidden.TrayCommand(TrayIcon.Command.Exit);
        TraySmoke.Check(Store.Equal(data.Placement, saved), "tray-only session keeps placement");

        data.CloseToTray = false;
        var maximized = PlacementWindow(data);
        maximized.Start(false);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(maximized.WindowState == WindowState.Maximized &&
                            SamePosition(maximized.RestoreBounds, expected),
                        "maximized restart preserves restore bounds");
        maximized.WindowState = WindowState.Normal;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        maximized.WindowState = WindowState.Minimized;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        maximized.Close();
        var normal = PlacementWindow(data);
        TraySmoke.Check(normal.WindowState == WindowState.Normal &&
                            SamePosition(new Rect(normal.Left, normal.Top, normal.Width, normal.Height), expected),
                        "closing minimized restores normal window, not taskbar coordinates");
        normal.Close();
    }

    static T FindElement<T>(DependencyObject node, Func<T, bool> match)
        where T : FrameworkElement
    {
        if (node is T && match((T)node))
            return (T)node;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var found = FindElement(VisualTreeHelper.GetChild(node, i), match);
            if (found != null)
                return found;
        }
        return null;
    }

    internal async Task CheckTray(bool login, bool hidden, bool closeToTray)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Top = -30000;
        ShowInTaskbar = ShowActivated = false;
        int visible = 0;
        IsVisibleChanged += (s, e) =>
        {
            if (IsVisible)
                visible++;
        };
        Start(login);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        TraySmoke.Check(IsVisible != hidden && visible == (hidden ? 0 : 1), "launch window state");
        if (hidden && closeToTray)
        {
            foreach (bool english in new[] { false, true })
            {
                SetLanguage(english);
                int before = visible;
                await tray.CheckClicks(this);
                TraySmoke.Check(IsVisible && visible == before + 1 && tab == 0, "double-click opens hidden editor");
                Close();
                TraySmoke.Check(!IsVisible && !closed, "back to tray after double-click");
            }
            SetLanguage(false);
            TrayCommand(TrayIcon.Command.Preferences);
            TraySmoke.Check(IsVisible && tab == SettingsTab, "tray opens preferences");
            await tray.VisibleMenu();
            int picked = 0;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(() => {
                var keyboard = OwnedWindows.Cast<Window>().Single(w => w.IsVisible);
                var source = PresentationSource.FromVisual(keyboard);
                var args = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,source,1,System.Windows.Input.Key.F9);
                args.RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent;
                keyboard.RaiseEvent(args);
                if (keyboard.IsVisible) keyboard.Close();
            }));
            ChooseKey(k=>picked=k,true);
            TraySmoke.Check(picked==66,"physical F9 selects a key in keyboard dialog");
            WindowState = WindowState.Minimized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await tray.DoubleClick();
            TraySmoke.Check(IsVisible && WindowState == WindowState.Normal && tab == SettingsTab,
                            "double-click restores minimized editor on the same tab");
            Go(5);
            var header = root.Children.OfType<Grid>().Single(g => g.Name == "Header");
            var footer = root.Children.OfType<Grid>().Single(g => g.Name == "Footer");
            var body = root.Children.OfType<Grid>().Single(g => g.Name == "Page");
            var screen = (Workspace)Content;
            foreach (Size size in new[] { new Size(1176, 846), new Size(1600, 734), new Size(980, 615) })
            {
                Width = size.Width;
                Height = size.Height;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var top = header.TransformToAncestor(screen).TransformBounds(new Rect(header.RenderSize));
                var bottom = footer.TransformToAncestor(screen).TransformBounds(new Rect(footer.RenderSize));
                TraySmoke.Check(top.Top == 0 && top.Left == 0 && Math.Abs(top.Right - screen.ActualWidth) < 2 &&
                                    Math.Abs(bottom.Bottom - screen.ActualHeight) < 2 && body.Parent == root &&
                                    tab == 5,
                                "live WPF resize " + screen.RenderSize);
            }
            Go(0);
            foreach (double width in new[] { 980, 1600, 1176 })
            {
                Width = width;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var status = FindElement<Border>(root, b => b.Name == "ConnectionStatus");
                var atStatus =
                    screen.InputHitTest(status.TranslatePoint(new Point(18, 17), screen)) as DependencyObject;
                bool clickable = false;
                for (var n = atStatus; n != null; n = VisualTreeHelper.GetParent(n))
                    clickable |= n is Button;
                var pin = FindElement<Button>(root, b => b.Width == 23 && (b.Content as string) == "1");
                var atPin = screen.InputHitTest(pin.TranslatePoint(new Point(11, 11), screen)) as DependencyObject;
                TraySmoke.Check(!clickable && atStatus != null && atPin != null &&
                                    (pin == atPin || pin.IsAncestorOf(atPin)),
                                "passive status and clickable pin " + screen.RenderSize);
            }
            busy = true;
            Close();
            TraySmoke.Check(IsVisible && !closed && !CanAct(), "write guard");
            busy = false;
        }
        TrayCommand(TrayIcon.Command.Open);
        TraySmoke.Check(IsVisible && !closed, "open editor");
        Close();
        TraySmoke.Check(!IsVisible && closed != closeToTray, "X follows close option");
        if (closeToTray)
        {
            await tray.DoubleClick();
            TraySmoke.Check(IsVisible && !closed, "restore without a second instance");
            Close();
            TrayCommand(TrayIcon.Command.Exit);
        }
        TraySmoke.Check(closed && !tray.Ensure(), "exit removes shell icon");
    }
}
internal static class TraySmoke
{
    internal static void Check(bool ok, string message)
    {
        if (!ok)
            throw new Exception("Failed: " + message);
        Console.WriteLine("PASS " + message);
    }
    [STAThread]
    public static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (s, e) =>
        {
            try
            {
                await Editor.CheckPlacement();
                foreach (bool login in new[] { true, false })
                    foreach (bool hidden in new[] { true, false })
                        foreach (bool close in new[] { true, false })
                        {
                            var cfg = new Settings { StartInTray = hidden, CloseToTray = close };
                            var window = new Editor(cfg, true);
                            app.MainWindow = window;
                            await window.CheckTray(login, login && hidden, cfg.CloseToTray);
                        }
                app.Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                app.Shutdown(1);
            }
        };
        return app.Run();
    }
}
