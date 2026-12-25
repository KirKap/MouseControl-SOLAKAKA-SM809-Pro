using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Markup;
using Path = System.IO.Path;
using Shape = System.Windows.Shapes.Path;
using Color = System.Windows.Media.Color;
using Microsoft.Win32;

internal partial class Editor : Window
{

    readonly Settings cfg;
    Profile P
    {
        get {
            return cfg.Profiles[cfg.Active];
        }
    }
    Brush bg, surface, layer, ink, muted, line, accent, onAccent, signal, soft, danger;
    static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    static SolidColorBrush Paint(Color c) { return new SolidColorBrush(c); }
    static SolidColorBrush B(string s) { return Paint(Hex(s)); }
    static readonly Brush clear = Brushes.Transparent;
    static Color Mix(Color a, Color b, double x)
    {
        return Color.FromRgb((byte)(a.R + (b.R - a.R) * x), (byte)(a.G + (b.G - a.G) * x),
                             (byte)(a.B + (b.B - a.B) * x));
    }
    static double Luma(Color c)
    {
        Func<double, double> lin = x => x < 0.04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4);
        return .2126 * lin(c.R / 255.0) + .7152 * lin(c.G / 255.0) + .0722 * lin(c.B / 255.0);
    }
    static double Contrast(Color a, Color b)
    {
        double x = Luma(a) + .05, y = Luma(b) + .05;
        return Math.Max(x / y, y / x);
    }
    void Palette()
    {
        bool d = cfg.Dark;
        bg = B(d ? "#111315" : "#EFF2F5");
        surface = B(d ? "#191C1F" : "#FFFFFF");
        layer = B(d ? "#24282D" : "#F0F3F6");
        ink = B(d ? "#F2F5F6" : "#161C23");
        muted = B(d ? "#A3ADB7" : "#535F6D");
        line = B(d ? "#32373C" : "#D9DFE5");
        danger = B(d ? "#FFA6A3" : "#AF3038");
        Color a = Hex(cfg.Accent), baseC = ((SolidColorBrush)surface).Color, txt = ((SolidColorBrush)ink).Color;
        accent = Paint(a);
        onAccent = Contrast(a, Colors.Black) > Contrast(a, Colors.White) ? B("#090D10") : Brushes.White;
        Color legible = a;
        for (int j = 1; j <= 20 && Contrast(legible, baseC) < 5.4; j++)
            legible = Mix(a, txt, j / 20.0);
        signal = Paint(legible);
        soft = Paint(Mix(baseC, legible, d ? .13 : .1));
        Background = bg;
        Foreground = ink;
        Resources["Hover"] = Paint(Mix(baseC, txt, .09));
        Resources["Focus"] = signal;
        Resources["Inactive"] = muted;
        Resources["Knob"] = accent;
        Resources["TrackFill"] = Paint(Mix(baseC, txt, .19));
        var sbStyle = new Style(typeof(ScrollBar));
        sbStyle.Setters.Add(new Setter(Control.TemplateProperty, ScrollLook));
        sbStyle.Setters.Add(new Setter(WidthProperty, 11d));
        Resources[typeof(ScrollBar)] = sbStyle;
        DarkTitle(this);
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int sz);
    void DarkTitle(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        if (h != IntPtr.Zero)
        {
            int val = cfg.Dark ? 1 : 0;
            DwmSetWindowAttribute(h, 20, ref val, 4);
        }
    }
    static readonly ControlTemplate ScrollLook = (ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
 <Grid Background='Transparent'>
  <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
   <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
   <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='3,0' CornerRadius='3' Background='{DynamicResource Inactive}' Opacity='.55'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
  </Track>
 </Grid></ControlTemplate>");
    static readonly ControlTemplate SliderLook = (ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Slider}'>
 <Grid Height='30' Background='Transparent'>
  <Border Height='4' CornerRadius='2' Background='{DynamicResource TrackFill}'/>
  <Track x:Name='PART_Track'>
   <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate><Border Height='4' CornerRadius='2' Background='{DynamicResource Focus}'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
   <Track.Thumb><Thumb Width='16' Height='16' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Stroke='{DynamicResource Focus}' Fill='{DynamicResource Knob}' StrokeThickness='2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
  </Track>
 </Grid></ControlTemplate>");
    static readonly ControlTemplate CheckLook = (ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type CheckBox}'>
   <StackPanel Orientation='Horizontal' Background='Transparent' Height='32'>
     <Border x:Name='square' Width='16' Height='16' CornerRadius='4' BorderThickness='1'
             Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
       <Path x:Name='tick' Visibility='Hidden' Data='M0,3 L3.5,6.5 10,0' Stroke='{TemplateBinding Foreground}'
             StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
             HorizontalAlignment='Center' VerticalAlignment='Center'/>
     </Border>
     <ContentPresenter Margin='7,0,0,0' VerticalAlignment='Center'/>
   </StackPanel>
   <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='square' Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
     <Trigger Property='IsChecked' Value='True'>
       <Setter TargetName='square' Property='Background' Value='{DynamicResource Knob}'/>
       <Setter TargetName='square' Property='BorderBrush' Value='{DynamicResource Knob}'/>
       <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
     </Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='square' Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
   </ControlTemplate.Triggers>
 </ControlTemplate>");
    static readonly ControlTemplate ButtonLook = (ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>
   <Grid>
    <Border x:Name='edge' CornerRadius='7' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}'/>
    <Border x:Name='over' CornerRadius='7' IsHitTestVisible='False'/>
    <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' Margin='{TemplateBinding Padding}'/>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='over' Property='Background' Value='{DynamicResource Hover}'/><Setter TargetName='over' Property='Opacity' Value='.46'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='over' Property='Opacity' Value='.72'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='over' Property='BorderBrush' Value='{DynamicResource Focus}'/><Setter TargetName='over' Property='BorderThickness' Value='2'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.47'/></Trigger>
   </ControlTemplate.Triggers>
 </ControlTemplate>");
    static T Gap<T>(T c, double l = 0, double t = 0, double r = 0, double b = 0)
        where T : FrameworkElement
    {
        c.Margin = new Thickness(l, t, r, b);
        return c;
    }
    static T Size<T>(T c, double w = double.NaN, double h = double.NaN)
        where T : FrameworkElement
    {
        c.Width = w;
        c.Height = h;
        return c;
    }
    TextBlock Text(string s, double size = 15, Brush color = null, bool bold = false)
    {
        return new TextBlock { Text = s,
                               Foreground = color ?? ink,
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               FontSize = size,
                               VerticalAlignment = VerticalAlignment.Center,
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    TextBlock Note(string s, double width = double.NaN)
    {
        var t = Text(s, 14, muted);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = 21;
        t.Width = width;
        t.HorizontalAlignment = HorizontalAlignment.Left;
        return t;
    }
    new TextBlock Icon(string s, Brush color = null, double size = 18)
    {
        var t = Text(s, size, color ?? ink);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.TextTrimming = TextTrimming.None;
        return t;
    }
    static StackPanel Row(params UIElement[] children)
    {
        var s = Stack(children);
        s.Orientation = Orientation.Horizontal;
        return s;
    }
    static StackPanel Stack(params UIElement[] children)
    {
        var s = new StackPanel();
        foreach (var c in children)
            if (c != null)
                s.Children.Add(c);
        return s;
    }
    static DockPanel Pair(UIElement left, UIElement right)
    {
        var d = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        d.Children.Add(right);
        d.Children.Add(left);
        return d;
    }
    Border Box(UIElement content, Brush fill = null, int padding = 0, int radius = 10, Brush stroke = null)
    {
        return new Border { Child = content,
                            Background = fill ?? surface,
                            Padding = new Thickness(padding),
                            CornerRadius = new CornerRadius(radius),
                            BorderBrush = stroke ?? clear,
                            BorderThickness = new Thickness(stroke == null ? 0 : 1) };
    }
    Border Rule(double gap = 14)
    {
        return Gap(Size(new Border { Background = line }, double.NaN, 1), 0, gap, 0, gap);
    }
    Button Btn(object content, Action action, string kind = "", double height = 38)
    {
        var fill = kind == "main" ? accent : kind == "sel" ? soft : kind == "flat" || kind == "edge" ? clear : layer;
        var fg = kind == "main" ? onAccent : kind == "sel" ? signal : kind == "warn" ? danger : ink;
        var b = new Button { Background = fill,
                             Foreground = fg,
                             Content = content,
                             Template = ButtonLook,
                             FontSize = 14,
                             FontWeight = FontWeights.SemiBold,
                             Height = height,
                             Padding = new Thickness(13, 0, 13, 0),
                             BorderBrush = kind == "edge" ? line : clear,
                             BorderThickness = new Thickness(kind == "edge" ? 1 : 0),
                             Cursor = Cursors.Hand,
                             HorizontalContentAlignment = HorizontalAlignment.Center };
        b.Click += (s, e) =>
        {
            try
            {
                action();
            }
            catch (Exception err)
            {
                Error(err.Message);
            }
        };
        return b;
    }
    Button Glyph(string glyph, string title, Action click, string kind = "flat")
    {
        var b = Size(Btn(Icon(glyph, kind == "warn" ? danger : muted), click, kind), 38, 38);
        b.Padding = new Thickness(0);
        b.ToolTip = title;
        System.Windows.Automation.AutomationProperties.SetName(b, title);
        return b;
    }
    Button WithIcon(string glyph, string title, Action click, string kind = "")
    {
        Brush c = kind == "main" ? onAccent : kind == "sel" ? signal : ink;
        return Btn(Row(Gap(Icon(glyph, c, 16), 0, 0, 9), Text(title, 14, c, true)), click, kind);
    }
    UniformGrid Seg(string[] names, int index, Action<int> act)
    {
        var row = new UniformGrid { Rows = 1 };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var b = Btn(names[i], () => act(n), i == index ? "sel" : "flat", 35);
            b.Padding = new Thickness(3);
            if (n != index)
                b.Foreground = muted;
            row.Children.Add(b);
        }
        return row;
    }
    FrameworkElement Toggle(string title, bool value, Action<bool> set, string help = null, Hint? hint = null)
    {
        var ball = new Ellipse { Width = 16, Height = 16, Fill = value ? onAccent : surface,
                                 HorizontalAlignment = value ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        var sw = Size(Box(ball, value ? accent : muted, 3, 12), 40, 22);
        var caption = Text(title, 15);
        caption.FontWeight = help == null ? FontWeights.Normal : FontWeights.SemiBold;
        var b = Btn(Pair(Stack(hint.HasValue ? Explained(caption, hint.Value) : caption, help == null ? null : Gap(Note(help), 0, 4)), sw), () => set(!value),
                    "flat", help == null ? 42 : 62);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Padding = new Thickness(0, 2, 0, 2);
        return b;
    }
    TextBox Field(string value, double width = double.NaN)
    {
        var t = new TextBox { Text = value,
                              Background = layer,
                              Foreground = ink,
                              CaretBrush = signal,
                              SelectionBrush = signal,
                              BorderThickness = new Thickness(1),
                              BorderBrush = line,
                              Padding = new Thickness(9, 4, 9, 4),
                              Height = 36,
                              Width = width,
                              FontSize = 15,
                              VerticalContentAlignment = VerticalAlignment.Center,
                              MaxLength = 48 };
        t.GotKeyboardFocus += (s, e) =>
        {
            t.SelectAll();
            t.BorderBrush = signal;
        };
        t.LostKeyboardFocus += (s, e) => t.BorderBrush = line;
        return t;
    }
    TextBox Number(int value, int min, int max, Action<int> set, int step = 1, double width = 74)
    {
        var t = Field(value.ToString(), width);
        t.TextAlignment = TextAlignment.Center;
        t.MaxLength = 6;
        t.ToolTip = min + " – " + max;
        Action commit = () =>
        {
            int v;
            if (!int.TryParse(t.Text, out v))
                v = value;
            v = Math.Max(min, Math.Min(max, (int)Math.Round(v / (double)step) * step));
            t.Text = v.ToString();
            if (v != value)
            {
                value = v;
                set(v);
            }
        };
        t.LostKeyboardFocus += (s, e) => commit();
        t.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                commit();
                Keyboard.ClearFocus();
            }
        };
        return t;
    }
    ScrollViewer Scroll(UIElement content, double h = double.NaN)
    {
        return new ScrollViewer { Content = content, Height = h, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                  HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                  PanningMode = PanningMode.VerticalOnly };
    }
    void Error(string s)
    {
        MessageBox.Show(this, s, L.T("Настройка мыши"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    bool Confirm(string s)
    {
        Window dialog = null;
        var cancel = Btn(L.T("Отмена"), () => dialog.Close(), "edge");
        var confirm = Btn(L.Pick("Подтвердить", "Confirm"), () => dialog.DialogResult = true, "main");
        var text = Note(s, 408);
        text.Foreground = ink;
        var title = L.T("Подтверждение");
        dialog = Dialog(title, Stack(Text(title, 19, ink, true), Gap(text, 0, 14, 0, 22), Pair(cancel, confirm)), 482);
        dialog.Loaded += (sender, e) => cancel.Focus();
        return dialog.ShowDialog() == true;
    }
    Window Dialog(string title, FrameworkElement body, double width)
    {
        var w = new Window { Title = title,
                             Owner = this,
                             Width = width,
                             SizeToContent = SizeToContent.Height,
                             ResizeMode = ResizeMode.NoResize,
                             WindowStartupLocation = WindowStartupLocation.CenterOwner,
                             Background = surface,
                             Foreground = ink,
                             ShowInTaskbar = false,
                             FontFamily = FontFamily,
                             FontSize = 15,
                             Content = Box(body, surface, 24, 0) };
        w.Resources["Hover"] = Resources["Hover"];
        w.Resources["Focus"] = signal;
        w.SourceInitialized += (s, e) => DarkTitle(w);
        w.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                w.Close();
            }
        };
        return w;
    }
    void Ask(string title, string initial, Action<string> accept)
    {
        var input = Field(initial);
        Window w = null;
        var ok = Btn(L.T("Готово"),
                     () =>
                     {
                         if (!Store.NameOk(input.Text))
                         {
                             input.Focus();
                             return;
                         }
                         w.DialogResult = true;
                     },
                     "main");
        ok.IsDefault = true;
        w = Dialog(
            title,
            Stack(Text(title, 20, ink, true), Gap(input, 0, 17, 0, 18), Pair(Btn(L.T("Отмена"), () => w.Close(), "flat"), ok)),
            390);
        w.Loaded += (s, e) => input.Focus();
        if (w.ShowDialog() == true)
            accept(input.Text.Trim());
    }
}
