using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

// Only normal window bounds belong in Config, even when closing from
// the taskbar or while maximized. Coordinates use WPF logical units.
public sealed class WindowPlacement
{
    public double Left, Top, Width, Height;
    public bool Maximized;

    internal bool Valid
    {
        get {
            return Math.Abs(Left) < 1000000 && Math.Abs(Top) < 1000000 && Width > 0 && Width < 1000000 &&
                   Height > 0 && Height < 1000000;
        }
    }

    internal Rect Fit(Rect[] areas, out Rect work)
    {
        var saved = new Rect(Left, Top, Width, Height);
        // The primary display comes first. If the old display has gone,
        // center the window there instead of restoring it outside the desktop.
        work = areas[0];
        double best = 0;
        foreach (var area in areas)
        {
            var common = Rect.Intersect(area, saved);
            if (!common.IsEmpty && common.Width * common.Height > best)
            {
                work = area;
                best = common.Width * common.Height;
            }
        }
        double width = Math.Min(work.Width, Math.Max(980, Width));
        double height = Math.Min(work.Height, Math.Max(615, Height));
        if (best == 0)
            return new Rect(work.X + (work.Width - width) / 2, work.Y + (work.Height - height) / 2, width, height);

        // Keep intentional positions across adjacent monitors and allow the
        // invisible resize frame of a snapped window to extend past an edge.
        var visible = new Rect(Left + 8, Top + 8, Math.Max(0, Width - 16), Math.Max(0, Height - 16));
        if (Width >= 980 && Height >= 615 &&
            new[] { visible.TopLeft, visible.TopRight, visible.BottomLeft, visible.BottomRight }.All(
                point => areas.Any(area => area.Contains(point))))
            return saved;
        return new Rect(Math.Max(work.Left, Math.Min(Left, work.Right - width)),
                        Math.Max(work.Top, Math.Min(Top, work.Bottom - height)), width, height);
    }
}

internal partial class Editor
{
    bool lastMaximized;

    void InitializePlacement()
    {
        var work = SystemParameters.WorkArea;
        var placement = cfg.Placement;
        if (placement != null && placement.Valid)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var areas = Screen.AllScreens.OrderByDescending(screen => screen.Primary)
                            .Select(screen => screen.WorkingArea)
                            .Where(a => a.Width > 0 && a.Height > 0)
                            .Select(a => new Rect(a.X / dpi.DpiScaleX, a.Y / dpi.DpiScaleY, a.Width / dpi.DpiScaleX,
                                                  a.Height / dpi.DpiScaleY))
                            .ToArray();
            var bounds = placement.Fit(areas.Length == 0 ? new[] { work } : areas, out work);
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
            lastMaximized = placement.Maximized;
            if (lastMaximized)
                WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = Math.Min(1220, work.Width);
            Height = Math.Min(764, work.Height);
        }
        MinWidth = Math.Min(980, work.Width);
        MinHeight = Math.Min(615, work.Height);
        StateChanged += (s, e) =>
        {
            if (WindowState != WindowState.Minimized)
                lastMaximized = WindowState == WindowState.Maximized;
        };
    }

    void RememberPlacement()
    {
        // A tray-only launch has no useful geometry until the first Show().
        if (!IsVisible)
            return;
        Rect bounds = RestoreBounds;
        if (bounds.IsEmpty)
            return;
        var current = new WindowPlacement { Left = bounds.Left, Top = bounds.Top, Width = bounds.Width,
                                            Height = bounds.Height, Maximized = lastMaximized };
        if (current.Valid)
            cfg.Placement = current;
    }
}
