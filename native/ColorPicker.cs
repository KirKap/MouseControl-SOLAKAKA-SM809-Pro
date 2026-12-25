using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

internal partial class Editor
{
    sealed class Swatch
    {
        internal readonly string Code;
        internal readonly Color Value;
        internal readonly Point3D Lab;
        readonly string ru, en;
        public Swatch(string code, string russian, string english)
        {
            Code = code;
            Value = Hex(code);
            Lab = ToLab(Value);
            ru = russian;
            en = english;
        }
        public string Name { get { return L.Pick(ru, en); } }
    }
    static readonly Swatch[] namedColors = {
        new Swatch("#FF0000", "Красный", "Red"),         new Swatch("#DC143C", "Малиновый", "Crimson"),
        new Swatch("#800020", "Бордовый", "Burgundy"),   new Swatch("#FF7F50", "Коралловый", "Coral"),
        new Swatch("#FFA500", "Оранжевый", "Orange"),    new Swatch("#FFD700", "Золотой", "Gold"),
        new Swatch("#FFFF00", "Жёлтый", "Yellow"),       new Swatch("#00FF00", "Лаймовый", "Lime"),
        new Swatch("#008000", "Зелёный", "Green"),       new Swatch("#67EDAC", "Мятный", "Mint"),
        new Swatch("#40E0D0", "Бирюзовый", "Turquoise"), new Swatch("#00FFFF", "Циан", "Cyan"),
        new Swatch("#00BFFF", "Голубой", "Sky blue"),    new Swatch("#0000FF", "Синий", "Blue"),
        new Swatch("#00008B", "Тёмно-синий", "Dark blue"), new Swatch("#8A2BE2", "Фиолетовый", "Violet"),
        new Swatch("#C8A2C8", "Сиреневый", "Lilac"),     new Swatch("#FF00FF", "Фуксия", "Fuchsia"),
        new Swatch("#FFC0CB", "Розовый", "Pink"),        new Swatch("#8B4513", "Коричневый", "Brown"),
        new Swatch("#F5F5DC", "Бежевый", "Beige"),       new Swatch("#FFFFFF", "Белый", "White"),
        new Swatch("#808080", "Серый", "Gray"),          new Swatch("#000000", "Чёрный", "Black")
    };

    // Use CIE Lab (D65) only for the suggested name. The saved sRGB bytes are
    // always the ones the user chose, even very close to a preset.
    static double LabCurve(double x) { return x > .00885645 ? Math.Pow(x, 1.0 / 3) : 7.787037 * x + 16.0 / 116; }
    static Point3D ToLab(Color color)
    {
        double r = color.ScR, g = color.ScG, b = color.ScB;
        double x = LabCurve((.4124564*r + .3575761*g + .1804375*b) / .95047);
        double y = LabCurve(.2126729*r + .7151522*g + .072175*b);
        double z = LabCurve((.0193339*r + .119192*g + .9503041*b) / 1.08883);
        return new Point3D(116*y - 16, 500*(x-y), 200*(y-z));
    }
    static string ColorCode(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }
    static string ColorName(Color c)
    {
        Point3D target = ToLab(c);
        double best = double.MaxValue;
        string nearest = "";
        foreach (var swatch in namedColors)
        {
            if (swatch.Value == c) return swatch.Name;
            double d = (target - swatch.Lab).LengthSquared;
            if (d < best)
            {
                best = d;
                nearest = swatch.Name;
            }
        }
        return "≈ " + nearest;
    }
    static string ColorDescription(string code)
    {
        Color c = Hex(code);
        return ColorName(c) + "  ·  " + ColorCode(c) + "  ·  RGB " + c.R + ", " + c.G + ", " + c.B;
    }
    Brush SwatchBorder(Color c)
    {
        return Contrast(c, ((SolidColorBrush)surface).Color) < 1.8 ? muted : line;
    }
    static bool Channel(string input, out byte value)
    {
        return byte.TryParse(input.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    static Color HSV(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        double[] rgb = h < 60    ? new[] { c, x, 0 }
                       : h < 120 ? new[] { x, c, 0 }
                       : h < 180 ? new[] { 0, c, x }
                       : h < 240 ? new[] { 0, x, c }
                       : h < 300 ? new[] { x, 0, c }
                                 : new[] { c, 0, x };
        return Color.FromRgb((byte)Math.Round((rgb[0] + m) * 255), (byte)Math.Round((rgb[1] + m) * 255),
                             (byte)Math.Round((rgb[2] + m) * 255));
    }

    sealed class PickerValue
    {
        internal Color Color;
        internal double Hue, Saturation, Value;
        internal void SetColor(Color c)
        {
            Color = c;
            double r = c.R / 255d, g = c.G / 255d, b = c.B / 255d;
            Value = Math.Max(r, Math.Max(g, b));
            double diff = Value - Math.Min(r, Math.Min(g, b));
            Saturation = Value == 0 ? 0 : diff / Value;
            if (diff != 0)
                Hue = ((Value == r ? (g-b)/diff : Value == g ? (b-r)/diff + 2 : (r-g)/diff + 4) * 60 + 360) % 360;
        }
        internal void SetHsv(double h, double s, double v)
        {
            Hue = Math.Max(0, Math.Min(360, h));
            Saturation = Math.Max(0, Math.Min(1, s));
            Value = Math.Max(0, Math.Min(1, v));
            Color = HSV(Hue, Saturation, Value);
        }
    }

    // Both black and white strokes stay visible at either end of the gradient.
    static Grid PickerHandle(Canvas track)
    {
        var marker = new Grid { Width = 16, Height = 16, IsHitTestVisible = false };
        foreach (int size in new[] { 16, 14, 10 })
            marker.Children.Add(new Ellipse { Width = size, Height = size, StrokeThickness = size == 14 ? 2 : 1,
                                              Stroke = size == 14 ? Brushes.White : Brushes.Black });
        return Put(track, marker, 0, 0);
    }
    static void SetMarker(Grid marker, double x, double y, Canvas parent)
    {
        Canvas.SetLeft(marker, Math.Min(parent.Width - 16, Math.Max(0, x * parent.Width - 8)));
        Canvas.SetTop(marker, Math.Min(parent.Height - 16, Math.Max(0, y * parent.Height - 8)));
    }
    Canvas PickerTrack(string name, double height, Action<double, double> change, Action<double, double> nudge)
    {
        var track = new Canvas { Width = 317, Height = height, Focusable = true, Cursor = Cursors.Cross };
        track.Clip = new RectangleGeometry(new Rect(0, 0, track.Width, height), 9, 9);
        AutomationProperties.SetName(track, name);
        AutomationProperties.SetHelpText(track, L.Pick("Стрелки меняют значение. Удерживайте Shift для крупного шага.",
                                                        "Use the arrow keys. Hold Shift for larger steps."));
        var focus = Put(track, new Rectangle { Width = track.Width - 2, Height = height - 2,
            Stroke = signal, StrokeThickness = 2, RadiusX = 8, RadiusY = 8, IsHitTestVisible = false, Opacity = 0 }, 1, 1);
        Panel.SetZIndex(focus, 1);
        track.GotKeyboardFocus += (s, e) => focus.Opacity = 1;
        track.LostKeyboardFocus += (s, e) => focus.Opacity = 0;
        Action<MouseEventArgs> move = e =>
        {
            var p = e.GetPosition(track);
            change(p.X / (track.Width - 1), p.Y / (height - 1));
        };
        track.MouseLeftButtonDown += (s, e) => { track.CaptureMouse(); move(e); };
        track.MouseLeftButtonUp += (s, e) => track.ReleaseMouseCapture();
        track.MouseMove += (s, e) => { if (track.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) move(e); };
        track.PreviewKeyDown += (s, e) =>
        {
            int x = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
            int y = e.Key == Key.Down ? -1 : e.Key == Key.Up ? 1 : 0;
            if (x == 0 && y == 0) return;
            int step = (Keyboard.Modifiers & ModifierKeys.Shift) == 0 ? 1 : 10;
            nudge(step * x, step * y);
            e.Handled = true;
        };
        return track;
    }

    FrameworkElement ColorPickerBody(string original, Action<string> commit, Action cancel)
    {
        var state = new PickerValue();
        var hex = Field(original, 113);
        var red = Field("", 60);
        var green = Field("", 60);
        var blue = Field("", 60);
        var inputs = new[] { hex, red, green, blue };
        string[] captions = { "HEX", "R", "G", "B" };
        string[] labels = { L.Pick("Код HEX", "HEX code"), L.Pick("Красный", "Red"),
                            L.Pick("Зелёный", "Green"), L.Pick("Синий", "Blue") };
        var fields = Row();
        for (int i = 0; i < inputs.Length; i++)
        {
            var field = inputs[i];
            field.Name = "Color" + captions[i];
            field.FontFamily = new FontFamily("Consolas");
            field.FontSize = 14;
            var help = labels[i] + (i == 0 ? "  #RRGGBB" : "  0–255");
            field.ToolTip = help;
            AutomationProperties.SetName(field, help);
            fields.Children.Add(Gap(Stack(Text(captions[i], 12, muted, true), Gap(field, 0, 5)), i == 0 ? 0 : 8));
        }
        var sample = Size(Box(null, B(original), 0, 8, line), 46, 46);
        var name = Text("", 15, ink, true);
        name.Name = "ChosenColorName";
        var code = Text("", 13, muted);
        code.Name = "ChosenColorCode";
        var error = Text("", 13, danger, true);
        error.Name = "ColorError";
        var buttons = new Button[namedColors.Length];
        var ticks = new UIElement[buttons.Length];
        bool syncing = false;
        Action<TextBox> refresh = null;
        Action<Color> load = c => { state.SetColor(c); refresh(null); };
        Action<double, double, double> hsv = (h, s, v) => { state.SetHsv(h, s, v); refresh(null); };

        var plane = PickerTrack(L.Pick("Насыщенность и яркость", "Saturation and brightness"), 172,
                                (x,y) => hsv(state.Hue, x, 1-y),
                                (x,y) => hsv(state.Hue, state.Saturation + x/100, state.Value + y/100));
        plane.Children.Add(new Rectangle { Width = plane.Width, Height = plane.Height,
            Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0,255,255,255), 0) });
        plane.Children.Add(new Rectangle { Width = plane.Width, Height = plane.Height,
            Fill = new LinearGradientBrush(Color.FromArgb(0,0,0,0), Colors.Black, 90) });
        var mark = PickerHandle(plane);
        var band = PickerTrack(L.Pick("Цветовой тон", "Hue"), 18,
                               (x,y) => hsv(x * 360, state.Saturation, state.Value),
                               (x,y) => hsv(state.Hue + x + y, state.Saturation, state.Value));
        var spectrum = new LinearGradientBrush { StartPoint = new Point(0,0), EndPoint = new Point(1,0) };
        for (int i = 0; i <= 6; i++)
            spectrum.GradientStops.Add(new GradientStop(HSV(i * 60, 1, 1), i / 6.0));
        band.Background = spectrum;
        var grip = PickerHandle(band);

        var palette = new UniformGrid { Columns = 3, Width = 452 };
        for (int i = 0; i < buttons.Length; i++)
        {
            int pos = i;
            var item = namedColors[i];
            var chip = new Grid { Width = 24, Height = 24 };
            chip.Children.Add(new Ellipse { Fill = Paint(item.Value), Stroke = SwatchBorder(item.Value), StrokeThickness = 1 });
            var check = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,6 L5,10 L13,1"),
                Stroke = Contrast(item.Value, Colors.White) > Contrast(item.Value, Colors.Black) ? Brushes.White : Brushes.Black,
                StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center };
            chip.Children.Add(check);
            ticks[i] = check;
            var b = Btn(Row(chip, Gap(Text(item.Name, 14), 8)), () => load(item.Value), "flat", 38);
            b.Tag = item.Code;
            b.Padding = new Thickness(8, 0, 4, 0);
            b.BorderThickness = new Thickness(1);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.ToolTip = ColorDescription(item.Code);
            AutomationProperties.SetName(b, item.Name + ", " + item.Code);
            b.PreviewKeyDown += (s,e) =>
            {
                int delta = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 :
                            e.Key == Key.Up ? -3 : e.Key == Key.Down ? 3 : 0;
                int next = pos + delta;
                if (delta == 0 || next < 0 || next >= buttons.Length) return;
                load(namedColors[next].Value);
                buttons[next].Focus();
                e.Handled = true;
            };
            palette.Children.Add(Gap(b, 1, 1, 1, 1));
            buttons[i] = b;
        }

        var restore = Btn(Row(new Ellipse { Width = 22, Height = 22, Fill = B(original), Stroke = SwatchBorder(Hex(original)), StrokeThickness = 1 },
                              Gap(Text(L.Pick("Вернуть", "Restore"), 14), 9)), () => load(Hex(original)), "edge", 36);
        restore.Name = "RestoreColor";
        restore.Padding = new Thickness(10, 0, 10, 0);
        restore.ToolTip = ColorDescription(original);
        AutomationProperties.SetName(restore, L.Pick("Вернуть исходный цвет ", "Restore original color ") + restore.ToolTip);
        var ok = Size(Btn(L.T("Применить"), () =>
        {
            if (error.Text.Length == 0) commit(ColorCode(state.Color));
        }, "main", 36), 125, 36);
        ok.Name = "ApplyColor";
        ok.IsDefault = true;
        var back = Size(Btn(L.T("Отмена"), cancel, "edge", 36), 104, 36);
        back.Name = "CancelColor";
        refresh = editing =>
        {
            syncing = true;
            var c = state.Color;
            string valid = ColorCode(c);
            var values = new[] { valid, c.R.ToString(), c.G.ToString(), c.B.ToString() };
            for (int i = 0; i < inputs.Length; i++)
                if (inputs[i] != editing) inputs[i].Text = values[i];
            syncing = false;
            error.Text = "";
            ok.IsEnabled = true;
            plane.Background = Paint(HSV(state.Hue, 1, 1));
            SetMarker(mark, state.Saturation, 1 - state.Value, plane);
            SetMarker(grip, state.Hue / 360, .5, band);
            sample.Background = Paint(c);
            sample.BorderBrush = SwatchBorder(c);
            name.Text = ColorName(c);
            code.Text = valid;
            bool exact = Array.Exists(namedColors, item => item.Code == valid);
            name.ToolTip = exact ? null : L.Pick("Ближайший цвет из списка. Сохранится точный код.",
                                                 "Closest named color. Your exact code will be saved.");
            AutomationProperties.SetName(sample, ColorDescription(valid));
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = namedColors[i].Code == valid;
                var b = buttons[i];
                b.Background = selected ? soft : clear;
                b.BorderBrush = selected ? signal : clear;
                b.IsTabStop = selected || (!exact && i == 0);
                ticks[i].Visibility = selected ? Visibility.Visible : Visibility.Hidden;
                AutomationProperties.SetItemStatus(b, selected ? L.Pick("Выбрано", "Selected") : "");
            }
        };
        foreach (var field in inputs)
        {
            field.TextChanged += (s,e) =>
            {
                if (syncing) return;
                if (field == hex)
                {
                    string value = hex.Text.Trim();
                    if (!value.StartsWith("#")) value = "#" + value;
                    if (!Store.ColorOk(value))
                    {
                        error.Text = L.Pick("HEX должен содержать 6 цифр или букв A–F.", "Enter six HEX digits (0–9 or A–F).");
                        ok.IsEnabled = false;
                        return;
                    }
                    state.SetColor(Hex(value));
                }
                else
                {
                    byte r, g, b;
                    if (!Channel(red.Text, out r) || !Channel(green.Text, out g) || !Channel(blue.Text, out b))
                    {
                        error.Text = L.Pick("Введите целые значения R, G и B от 0 до 255.",
                                            "Enter whole numbers from 0 to 255 for R, G and B.");
                        ok.IsEnabled = false;
                        return;
                    }
                    state.SetColor(Color.FromRgb(r,g,b));
                }
                refresh(field);
            };
        }
        load(Hex(original));

        var custom = Size(Stack(Text(L.Pick("Свой цвет", "Custom color"), 19, ink, true),
                                Gap(plane, 0, 14), Gap(band, 0, 14), Gap(fields, 0, 16),
                                Gap(Pair(Row(sample, Gap(Stack(name, code), 12, 2)), restore), 0, 18)), 317);
        var preset = Stack(Gap(Text(L.Pick("Цвета по названию", "Colors by name"), 19, ink, true), 5),
                           Gap(palette, 0, 9), Gap(error, 5, 4));
        var actions = Row(back, Gap(ok, 10));
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        return Size(Stack(Row(custom, Gap(preset, 19)), Rule(17), actions), 788);
    }

    void PickColor(string original, Action<string> accept)
    {
        Window dialog = null;
        string result = null;
        var body = ColorPickerBody(original, code => { result = code; dialog.DialogResult = true; }, () => dialog.Close());
        var monitor = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        var fit = new Viewbox { Child = body, StretchDirection = StretchDirection.DownOnly,
            MaxWidth = Math.Max(1, monitor.Width / dpi.DpiScaleX - 80),
            MaxHeight = Math.Max(1, monitor.Height / dpi.DpiScaleY - 110) };
        dialog = Dialog(L.T("Выбор цвета"), fit, 852);
        dialog.SizeToContent = SizeToContent.WidthAndHeight;
        if (dialog.ShowDialog() == true) accept(result);
    }
}
