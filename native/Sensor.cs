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

    FrameworkElement Choice(string[] labels, int current, Action<int> set)
    {
        return Box(Seg(labels, current, set), bg, 3, 9);
    }
    void SensorPage(Grid target)
    {
        var add = Glyph("\uE710", L.T("Добавить ступень DPI"),
                        () =>
                        {
                            var d = P.Dpi.ToList();
                            var c = P.Colors.ToList();
                            d.Add(Math.Min(24000, d.Last() + 400));
                            c.Add(Profile.Defaults(P.Full).Colors[c.Count]);
                            P.Dpi = d.ToArray();
                            P.Colors = c.ToArray();
                            P.Level = d.Count - 1;
                            Update();
                        },
                        "edge");
        add.IsEnabled = P.Dpi.Length < 6;
        var left =
            Form(Pair(Explained(Text(L.T("Уровни DPI"), 21, ink, true), Hint.Dpi),
                      Row(Text(P.Dpi.Length + L.T(" из 6"), 14, muted), Gap(add, 14))),
                 Gap(Note(L.T("Выберите активную ступень. Цвет задаёт индикацию при смене DPI.")), 0, 6, 0, 14));
        for (int j = 0; j < P.Dpi.Length; j++)
        {
            int i = j;
            bool active = i == P.Level;
            var num = Number(P.Dpi[i], 200, 24000,
                             v =>
                             {
                                 P.Dpi[i] = v;
                                 Update();
                             },
                             100, 79);
            var bar = new Slider { Template = SliderLook,
                                   Maximum = 24000,
                                   Minimum = 200,
                                   TickFrequency = 100,
                                   SmallChange = 100,
                                   LargeChange = 400,
                                   Value = P.Dpi[i],
                                   IsSnapToTickEnabled = true,
                                   VerticalAlignment = VerticalAlignment.Center,
                                   IsMoveToPointEnabled = true,
                                   Foreground = signal };
            bar.ValueChanged += (s, e) =>
            {
                P.Dpi[i] = (int)Math.Round(bar.Value / 100) * 100;
                num.Text = P.Dpi[i].ToString();
            };
            bar.AddHandler(Mouse.PreviewMouseUpEvent,
                           new MouseButtonEventHandler((s, e) => Dispatcher.BeginInvoke(new Action(Update))), true);
            bar.KeyUp += (s, e) => Update();
            var chip = Btn(
                new Ellipse { Fill = B(P.Colors[i]), Width = 21, Height = 21, Stroke = SwatchBorder(Hex(P.Colors[i])), StrokeThickness = 1 },
                () => PickColor(P.Colors[i],
                                v =>
                                {
                                    P.Colors[i] = v;
                                    Update();
                                }),
                "flat");
            chip.ToolTip = L.T("Цвет уровня ") + (i + 1) + "  ·  " + ColorDescription(P.Colors[i]);
            System.Windows.Automation.AutomationProperties.SetName(chip, chip.ToolTip.ToString());
            var del = Glyph("\uE74D", L.T("Убрать уровень"),
                            () =>
                            {
                                P.Dpi = P.Dpi.Where((v, n) => n != i).ToArray();
                                P.Colors = P.Colors.Where((v, n) => n != i).ToArray();
                                if (P.Level > i)
                                    P.Level--;
                                P.Level = Math.Min(P.Level, P.Dpi.Length - 1);
                                Update();
                            });
            del.IsEnabled = P.Dpi.Length > 1;
            var choose = Size(Btn(Row(Gap(Icon(active ? "\uE73E" : "\uECCA", active ? signal : muted, 16), 0, 0, 8),
                                      Text((i + 1).ToString(), 15, active ? signal : muted, true)),
                                  () =>
                                  {
                                      P.Level = i;
                                      Update();
                                  },
                                  "flat"),
                              68, 38);
            choose.ToolTip = L.T("Сделать активным");
            var stage = new DockPanel();
            stage.Children.Add(choose);
            stage.Children.Add(chip);
            stage.Children.Add(Pair(Gap(bar, 6, 0, 14), Row(num, Gap(del, 8))));
            left.Children.Add(Gap(Box(stage, active ? soft : clear, 6, 8), 0, 2, 0, 2));
        }
        left.Children.Add(Gap(Note(L.T("Диапазон от 200 до 24 000 DPI с шагом 100.")), 0, 10));
        var hz = new[] { 125, 250, 500, 1000 };
        var right = Form(
            RateTitle(),
            Gap(Choice(hz.Select(x => x + L.T(" Гц")).ToArray(), Array.IndexOf(hz, P.Hz),
                       i =>
                       {
                           P.Hz = hz[i];
                           Update();
                       }),
                0, 13),
            Rule(13),
            Pair(Explained(Text(L.T("Высота отрыва"), 16, ink, true), Hint.Lift),
                 Size(Choice(new[] { L.T("1 мм"), L.T("2 мм") }, P.Lod - 1,
                             i =>
                             {
                                 P.Lod = i + 1;
                                 Update();
                             }),
                      173)),
            Gap(Toggle(L.T("Выпрямление траектории"), P.Snap,
                       v =>
                       {
                           P.Snap = v;
                           Update();
                       },
                       hint: Hint.Snap),
                0, 8),
            Toggle("Motion Sync", P.Sync,
                   v =>
                   {
                       P.Sync = v;
                       Update();
                   },
                   hint: Hint.Sync),
            Toggle(L.T("Сглаживание дрожания"), P.Ripple,
                   v =>
                   {
                       P.Ripple = v;
                       Update();
                   },
                   hint: Hint.Ripple),
            Rule(14), Explained(Text(L.T("Питание"), 18, ink, true), Hint.Power),
            Gap(Pair(Explained(Text(L.T("Переход в сон")), Hint.Sleep), Row(Number(P.Sleep, 1, 20,
                                                                                   v =>
                                                                                   {
                                                                                       P.Sleep = v;
                                                                                       Save(true);
                                                                                   }),
                                                                            Gap(Text(L.T("мин"), 14, muted), 10))),
                0, 12),
            Gap(Toggle(L.T("Пробуждать при движении"), P.Wake,
                       v =>
                       {
                           P.Wake = v;
                           Update();
                       },
                       hint: Hint.Wake),
                0, 5),
            Toggle(L.T("Гасить подсветку при движении"), P.Dim,
                   v =>
                   {
                       P.Dim = v;
                       Update();
                   },
                   hint: Hint.DimOnSensorPage));
        Columns(target, left, right, 648);
    }
    void LightingPage(Grid target)
    {
        var left = new Canvas();
        var heading = Text(L.Pick("Подсветка боковых кнопок", "Side button lighting"), 21, ink, true);
        string[] colors = { "#A2A9B1", "#BB9DFF", "#38DBFF", "#E67FE2", "#FF7F56", "#7AFFA0",
                            "#FE5D71", "#F5C744", "#FF2020", "#23FF43", "#256BFF" };
        var color = Hex(P.Mode == 15 ? P.RGB : colors[P.Mode]);
        var glow =
            new RadialGradientBrush(Color.FromArgb(P.Mode == 0 ? (byte)16 : (byte)110, color.R, color.G, color.B),
                                    Color.FromArgb(0, color.R, color.G, color.B));
        Put(left, new Ellipse { Width = 240, Height = 268, Fill = glow }, 105, 121);
        Put(left, MouseImage(362), 175, 51);
        var sample = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        if (P.Mode > 0 && P.Mode < 8)
        {
            string[] palette = { "#FB6169", "#FFCB54", "#49EA89", "#44C7FF", "#9460FF", "#E759B7" };
            for (int i = 0; i < 6; i++)
                sample.GradientStops.Add(new GradientStop(Hex(palette[i]), i / 5.0));
        }
        else
        {
            sample.GradientStops.Add(new GradientStop(color, 0));
            sample.GradientStops.Add(new GradientStop(color, 1));
        }
        Put(left, Size(Box(null, sample, 0, 3), 225, 6), 182, 429);
        string preview = L.T("Предпросмотр эффекта");
        var live = device;
        if (live != null && live.Ready && live.Full == P.Full)
            preview += L.Pick("   ·   По отчёту мыши — ", "   ·   Mouse reports ") +
                       live.EffectName + " (" + live.Effect + ")";
        var caption = Text(preview, 13, muted);
        caption.TextAlignment = TextAlignment.Center;
        Put(left, Size(caption, 550), 19, 447);
        var right =
            Form(Pair(Text(L.T("Эффект"), 21, ink, true), Text(P.Full ? "New Version" : "Classic", 14, muted)));
        var modes = new List<int> { 1, 2, 3, 4, 5, 6, 7 };
        if (P.Full)
            modes.Add(15);
        else
            modes.AddRange(new[] { 8, 9, 10 });
        modes.Add(0);
        var grid = new UniformGrid { Columns = 2 };
        foreach (int id in modes)
        {
            bool current = id == P.Mode;
            var btn = Btn(Row(Gap(Icon(current ? "\uE73E" : "\uECCA", current ? signal : muted, 14), 0, 0, 9),
                              Text(L.T(Catalog.Lighting[id]), 14, current ? signal : ink, true)),
                          () =>
                          {
                              P.Mode = id;
                              Update();
                          },
                          current ? "sel" : "flat", 41);
            btn.HorizontalContentAlignment = HorizontalAlignment.Left;
            grid.Children.Add(Gap(btn, 0, 2, 4, 2));
        }
        right.Children.Add(Gap(grid, 0, 17));
        right.Children.Add(Rule());
        if (P.Full)
        {
            right.Children.Add(Pair(Text(L.T("Постоянный цвет"), 16, ink, true),
                                    Btn(Row(Gap(new Ellipse { Width = 18, Height = 18, Fill = B(P.RGB), Stroke = SwatchBorder(Hex(P.RGB)), StrokeThickness = 1 }, 0, 0, 10),
                                            Text(ColorName(Hex(P.RGB)) + "  ·  " + P.RGB, 14, ink, true)),
                                        () => PickColor(P.RGB,
                                                        v =>
                                                        {
                                                            P.RGB = v;
                                                            P.Mode = 15;
                                                            Update();
                                                        }),
                                        "edge")));
        }
        right.Children.Add(Gap(Toggle(L.T("Гасить при движении"), P.Dim,
                                      v =>
                                      {
                                          P.Dim = v;
                                          Update();
                                      },
                                      hint: Hint.DimOnLightingPage),
                               0, 9));
        right.Children.Add(
            Note(L.Pick("Предпросмотр показывает эффект на боковых кнопках, цвет DPI на колесе и переливы логотипа.", "Preview shows the selected effect on side buttons, DPI color on the wheel and a cycling logo."), 418));
        var drawing = new Canvas();
        Put(drawing, left, 0, -35);
        Columns(target, WithDrawing(heading, Illustration(drawing, 588, 435), 35), right, 634);
    }
}
