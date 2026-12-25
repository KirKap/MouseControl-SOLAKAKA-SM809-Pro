using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal partial class Editor
{
    // Keep a readable minimum layout in logical units. Surplus space goes
    // back into WPF layout, so neither dimension is letterboxed. Resizing never
    // recreates controls, resets focus or cancels an animation.
    sealed class Workspace : Decorator
    {
        readonly ScaleTransform zoom = new ScaleTransform();
        internal Workspace(Grid page)
        {
            ClipToBounds = true;
            Child = page;
            page.RenderTransform = zoom;
        }
        static double Scale(Size available)
        {
            double fit = Math.Min(available.Width / 1200, available.Height / 714);
            if (fit <= 0 || double.IsInfinity(fit))
                return 1;
            return fit > 1 ? Math.Sqrt(fit) : fit;
        }
        static Size Logical(Size available, double scale)
        {
            return new Size(Math.Ceiling(available.Width / scale), Math.Ceiling(available.Height / scale));
        }
        protected override Size MeasureOverride(Size available)
        {
            if (double.IsInfinity(available.Width))
                available.Width = 1200;
            if (double.IsInfinity(available.Height))
                available.Height = 714;
            Child.Measure(Logical(available, Scale(available)));
            return available;
        }
        protected override Size ArrangeOverride(Size size)
        {
            double scale = Scale(size);
            zoom.ScaleX = zoom.ScaleY = scale;
            Child.Arrange(new Rect(Logical(size, scale)));
            return size;
        }
    }

    // Each card has either a list that takes the remaining height, or
    // settings rows whose spacing can increase without stretching controls.
    sealed class FormRows : Panel
    {
        ScrollViewer list;
        double fixedHeight;
        protected override Size MeasureOverride(Size available)
        {
            double widest = 0;
            fixedHeight = 0;
            list = null;
            foreach (UIElement row in InternalChildren)
            {
                if (row is ScrollViewer)
                {
                    list = (ScrollViewer)row;
                    continue;
                }
                row.Measure(new Size(available.Width, double.PositiveInfinity));
                widest = Math.Max(widest, row.DesiredSize.Width);
                fixedHeight += row.DesiredSize.Height;
            }
            if (list == null)
                return new Size(widest, fixedHeight);
            list.Measure(new Size(available.Width, Math.Max(0, available.Height - fixedHeight)));
            return new Size(Math.Max(widest, list.DesiredSize.Width), fixedHeight + list.DesiredSize.Height);
        }
        protected override Size ArrangeOverride(Size size)
        {
            double extra = Math.Max(0, size.Height - Math.Max(470, fixedHeight));
            double gap = list == null ? Math.Min(32, extra / Math.Max(1, InternalChildren.Count - 1)) : 0;
            double top = 0;
            foreach (UIElement row in InternalChildren)
            {
                double h = row == list ? Math.Max(0, size.Height - fixedHeight) : row.DesiredSize.Height;
                row.Arrange(new Rect(0, top, size.Width, h));
                top += h + gap;
            }
            return size;
        }
    }
    static FormRows Form(params UIElement[] children)
    {
        var rows = new FormRows();
        foreach (var child in children)
            rows.Children.Add(child);
        return rows;
    }

    void Columns(Grid target, UIElement a, UIElement b, int left = 703)
    {
        target.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(left, GridUnitType.Star) });
        target.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        target.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1122 - left, GridUnitType.Star) });
        var first = Box(a, surface, 22, 14, line);
        var second = Box(b, surface, 22, 14, line);
        Grid.SetColumn(second, 2);
        target.Children.Add(first);
        target.Children.Add(second);
    }

    // The drawing, pins and their hit targets share the same coordinate system.
    static Viewbox Illustration(FrameworkElement drawing, double width, double height)
    {
        return new Viewbox { Child = Size(drawing, width, height), Stretch = Stretch.Uniform };
    }

    static Grid WithDrawing(UIElement heading, UIElement drawing, double top)
    {
        var panel = new Grid();
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(top) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        panel.Children.Add(heading);
        Grid.SetRow(drawing, 1);
        panel.Children.Add(drawing);
        return panel;
    }
}
