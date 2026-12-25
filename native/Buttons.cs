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

    static readonly string[] ButtonNames = { "Боковая 1", "Боковая 2",    "Боковая 3",  "Боковая 4", "Боковая 5",
                                             "Боковая 6", "Боковая 7",    "Боковая 8",  "Боковая 9", "Передняя",
                                             "Задняя",    "Левая",        "Правая",     "Колесо",    "DPI +",
                                             "DPI −",     "Колесо вверх", "Колесо вниз" };
    static readonly int[,] Points = { { 576, 718 },  { 573, 908 },  { 614, 828 },  { 701, 785 }, { 589, 1075 },
                                      { 641, 985 },  { 645, 1228 }, { 694, 1114 }, { 730, 987 }, { 692, 380 },
                                      { 724, 539 },  { 817, 357 },  { 1035, 317 }, { 983, 491 }, { 1045, 775 },
                                      { 1060, 900 }, { 956, 410 },  { 1008, 565 } };
    static BitmapImage photo, topPhoto;
    static BitmapImage Photo(bool overhead = false)
    {
        if (overhead)
        {
            if (topPhoto == null)
            {
                topPhoto = new BitmapImage();
                using (var stream = typeof(Editor).Assembly.GetManifestResourceStream("top.png"))
                {
                    topPhoto.BeginInit();
                    topPhoto.CacheOption = BitmapCacheOption.OnLoad;
                    topPhoto.StreamSource = stream;
                    topPhoto.EndInit();
                    topPhoto.Freeze();
                }
            }
            return topPhoto;
        }
        if (photo == null)
        {
            photo = new BitmapImage();
            using (var stream = typeof(Editor).Assembly.GetManifestResourceStream("mouse.jpg"))
            {
                photo.BeginInit();
                photo.CacheOption = BitmapCacheOption.OnLoad;
                photo.StreamSource = stream;
                photo.EndInit();
                photo.Freeze();
            }
        }
        return photo;
    }
    // The original product photo is embedded unchanged. This WPF geometry clips its white margins.
    static Geometry Silhouette()
    {
        return Geometry.Parse(
            "M 598,610 L 597,480 Q 594,369 680,276 L 691,271 Q 820,227 1008,237 Q 1091,238 1123,338 C 1197,550 " +
            "1230,759 1216,892 Q 1207,1044 1138,1220 Q 1081,1386 1002,1484 C 898,1606 743,1554 552,1426 C 443,1349 " +
            "405,1317 390,1197 L 357,870 Q 349,772 447,728 Q 522,696 598,610 Z");
    }
    FrameworkElement MouseImage(double height, bool feedback = false)
    {
        if (P.SmallPanel || feedback)
        {
            var grip = new Canvas { Height = 1340, Width = 880, ClipToBounds = true };
            var body = SideDrawing(P.SmallPanel);
            var art = new Image { Source = new DrawingImage(feedback ? WithPressSurface(body, false) : body),
                                  Width = 1600, Height = 1600 };
            RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
            Put(grip, art, -348, -226);
            return new Viewbox { Child = grip, Height = height, Width = height * 880 / 1340,
                                 IsHitTestVisible = false };
        }
        var image = new Image { Source = Shell, Width = 1600, Height = 1600, Stretch = Stretch.Fill };
        image.Clip = Silhouette();

        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var canvas = new Canvas { Height = 1340, Width = 880, ClipToBounds = true };
        Put(canvas, image, -348, -226);
        var light =
            new Rectangle { Width = 1600, Height = 1600, OpacityMask = new ImageBrush(Mask), Fill = ZoneLight(false,LogoLight()) };
        light.Clip = image.Clip;
        Put(canvas, light, -348, -226);
        return new Viewbox { Child = canvas, Height = height, Width = height * 880 / 1340, IsHitTestVisible = false };
    }
    int CategoryOf(string binding)
    {
        if (binding.StartsWith("key:"))
            return 0;
        if (binding.StartsWith("macro:"))
            return 3;
        if (binding.StartsWith("burst:"))
            return 6;
        if (Catalog.dpi.Contains(binding))
            return 2;
        if (Catalog.media.Contains(binding))
            return 4;
        if (Catalog.shortcuts.Contains(binding))
            return 5;
        if (Catalog.system.Contains(binding))
            return 7;
        return 1;
    }
    bool leftUnlocked;
    bool LeftLocked
    {
        get { return selected == 11 && (!P.Full || !leftUnlocked || !P.HasAlternateClick()); }
    }
    void SelectButton(int id)
    {
        leftUnlocked = false;
        selected = id;
        group = id < 9 ? 0 : id < 16 ? 1 : 2;
        category = CategoryOf(P.Assignment(id));
        listening = false;
        Draw();
    }
    void Assign(string binding)
    {
        if (LeftLocked && binding != "Левый клик")
            return;
        listening = false;
        if (binding != "Левый клик" && !P.HasAlternateClick(selected) &&
            (selected == 11 || P.Buttons[11] != "Левый клик"))
        {
            Draw();
            Error(Profile.ClickRequired);
            return;
        }
        if (!P.Full && binding.StartsWith("macro:") &&
            cfg.Library.Any(m => binding == "macro:" + m.Id && m.RequiresNewVersion))
        {
            Draw();
            Error(Macro.WheelWarning);
            return;
        }
        if (binding.StartsWith("macro:") && P.MacroConflict(selected))
        {
            Draw();
            Error(Profile.SlotConflict);
            return;
        }
        P.Assign(selected, binding);
        category = CategoryOf(binding);
        if (selected == 11 && binding == "Левый клик")
            leftUnlocked = false;
        Update();
    }
    Button ButtonPin(int id, bool active)
    {
        var pin = Btn((P.SmallPanel && id < 3 ? P.SmallSlots[id] : id + 1).ToString(), () => SelectButton(id), active ? "main" : "", 22);
        pin.Padding = new Thickness(0);
        pin.FontSize = 12;
        pin.FontWeight = FontWeights.Bold;
        if (!active)
        {
            pin.Foreground = B("#F8FAFD");
            pin.Background = B("#252B31");
        }
        pin.BorderThickness = new Thickness(1);
        pin.BorderBrush = active ? onAccent : B("#A4ACB3");
        Panel.SetZIndex(pin, active ? 5 : 3);
        return Size(pin, 23, 22);
    }
    void ButtonsPage(Grid target)
    {
        if ((!P.Full && group == 2) || (group == 0 && selected >= P.SideCount))
        {
            group = selected = 0;
            category = CategoryOf(P.Assignment(0));
        }
        var left = new Canvas();
        var assignments = new Canvas();
        var extend = new List<FrameworkElement>();
        var heading = new Grid();
        Put(heading, Text(L.T("Карта кнопок"), 20, ink, true), 1, 6);
        if (group == 0)
        {
            var change = WithIcon("\uE8AB", L.T("Сменить панель"), BeginPanelChoice, "edge");
            change.ToolTip = L.T("Выбрано вручную • ") + P.PanelName;
            Put(heading, change, 148, 1);
        }
        var names = P.Full ? new[] { L.T("Боковые"), L.T("Верхние"), L.T("Прокрутка") }
                           : new[] { L.T("Боковые"), L.T("Верхние") };
        var views =
            Size(Box(Seg(names, group, n => SelectButton(new[] { 0, 9, 16 }[n])), bg, 3, 9), P.Full ? 332 : 224, 41);
        views.HorizontalAlignment = HorizontalAlignment.Right;
        views.VerticalAlignment = VerticalAlignment.Top;
        heading.Children.Add(views);
        var items = Enumerable.Range(new[] { 0, 9, 16 }[group], new[] { P.SideCount, 7, 2 }[group]).ToArray();
        bool compact = P.SmallPanel && group == 0;

        var plate = new Canvas { Width = 440, Height = 414, ClipToBounds = true };
        for (int i = 0; i < 21; i++)
            for (int j = 0; j < 19; j++)
                Put(plate, new Rectangle { Width = 1.5, Height = 1.5, Fill = line, Opacity = .8 }, 22 * i + 5,
                    22 * j + 6);
        var halo = new RadialGradientBrush();
        var src = ((SolidColorBrush)muted).Color;
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(64, src.R, src.G, src.B), 0));
        halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, src.R, src.G, src.B), 1));
        plate.Background = halo;
        Put(left, plate, 215, 55);

        var connectors = new Dictionary<int, Polyline>();
        var pins = new Dictionary<int, Button>();
        foreach (int id in items)
        {
            int i = id;
            double px = 0, py = 0;
            double top = compact ? 87 + i * 63 : 61 + (i - items[0]) * 45;
            double rowHeight = compact ? 55 : 40;
            bool active = i == selected;
            var number = Size(Text((compact ? P.SmallSlots[i] : i + 1).ToString("00"), 13, active ? signal : muted, true), 34);
            number.FontFamily = new FontFamily("Consolas");
            var title = Size(Text(P.Label(i), 15, active ? signal : ink, true), 131);
            extend.Add(title);
            UIElement label = title;
            if (compact)
                label = Stack(Size(Text(L.T(SmallNames[i]), 12, muted), 131), title);
            var row = Btn(Row(number, label, Icon("\uE76C", active ? signal : muted, 11)), () => SelectButton(i),
                          active ? "sel" : "flat", rowHeight);
            row.Padding = new Thickness(8, 0, 8, 0);
            Size(row, 199, rowHeight);
            row.ToolTip = L.T(ButtonNames[i]) + "  —  " + P.Label(i);
            if (active)
            {
                row.BorderBrush = signal;
                row.BorderThickness = new Thickness(1);
            }
            // Cover the gaps between rows without changing the visible button or its click target.
            double before = i == items[0] ? 0 : compact ? 4 : 2;
            double after = i == items[items.Length - 1] ? 0 : compact ? 4 : 3;
            var hit = new Border { Background = Brushes.Transparent, Child = row, Width = 199,
                                   Padding = new Thickness(0, before, 0, after), Tag = "AssignmentHover" };
            extend.Add(row);
            extend.Add(Put(assignments, hit, 0, top - before));
            var path = new Polyline { Stroke = signal, StrokeThickness = 1.5, IsHitTestVisible = false,
                                      Visibility = active ? Visibility.Visible : Visibility.Hidden };
            path.Points.Add(new Point(199, top + rowHeight / 2));
            path.Points.Add(new Point(241, top + rowHeight / 2));
            path.Points.Add(new Point(315, py));
            path.Points.Add(new Point(px, py));
            left.Children.Add(path);
            connectors[i] = path;
            var pin = ButtonPin(i, active);
            pin.ToolTip = row.ToolTip;
            pins[i] = pin;
            Action<bool> hover = show =>
            {
                foreach (var entry in connectors)
                    entry.Value.Visibility =
                        entry.Key == (show ? i : selected) ? Visibility.Visible : Visibility.Hidden;
                if (!active)
                {
                    pin.BorderBrush = show ? signal : B("#A4ACB3");
                    row.Background = show ? soft : clear;
                }
            };
            hit.MouseEnter += (s, e) => hover(true);
            hit.MouseLeave += (s, e) => hover(false);
            pin.MouseEnter += (s, e) => hover(true);
            pin.MouseLeave += (s, e) => hover(false);
            Put(left, pin, px - 11.5, py - 11);
        }
        pressPins = pins;
        Pose(plate, pins, connectors);
        if (compact)
        {
            extend.Add(Put(assignments, Size(new Border { Background = line }, 199, 1), 0, 296));
            Put(assignments, Text(L.T("Малая панель"), 16, ink, true), 2, 316);
            extend.Add(Put(assignments, Note(L.Pick("Общие назначения с кнопками 1, 4 и 9 большой панели.", "Shares assignments with buttons 1, 4 and 9 on the large panel."), 198), 2, 346));
        }
        if (group == 2)
            extend.Add(Put(assignments, Note(L.T("Назначения прокрутки доступны в New Version."), 205), 3, 177));
        var actions = Row();
        if (!LeftLocked)
            actions.Children.Add(Glyph("\uE721", L.Pick("Найти назначение", "Find assignment"), FindAssignment));
        actions.Children.Add(
            Glyph("\uE777", L.T("Вернуть стандартное назначение"), () => Assign(P.DefaultAssignment(selected))));
        var right = Form(Pair(Text(L.T(ButtonNames[selected]), 21, ink, true), actions));
        right.Children.Add(
            Gap(Pair(Text(L.T("Назначено"), 14, muted), Text(Short(P.Label(selected), 26), 15, signal, true)), 0, 8,
                0, 3));
        right.Children.Add(Rule(14));
        if (LeftLocked)
        {
            if (!P.Full)
                right.Children.Add(Note(L.Pick("В Classic левая кнопка защищена от переназначения.",
                                              "The left button is protected on Classic.")));
            else
            {
                right.Children.Add(Note(P.HasAlternateClick()
                    ? L.Pick("Левый клик сохранится на другой верхней кнопке. При смене кнопки редактор снова заблокируется.",
                             "Another top button will retain left click. Selecting another button locks this editor again.")
                    : Profile.ClickRequired));
                var unlock = WithIcon("\uE785", L.Pick("Разблокировать", "Unlock"), () =>
                {
                    leftUnlocked = true;
                    Draw();
                }, "edge");
                unlock.IsEnabled = P.HasAlternateClick();
                right.Children.Add(Gap(unlock, 0, 13));
            }
        }
        else
        {
            string[] opts = { L.T("Клавиатура"),   L.T("Мышь"),        "DPI",
                              L.T("Макрос"),       L.T("Мультимедиа"), L.T("Сочетания"),
                              L.T("Серия ЛКМ"), L.T("Система") };
            string[] icons = { "\uE765", "\uE962", "\uE9D9", "\uE768", "\uE8D6", "\uE8C8", "\uE945", "\uE770" };
            var categories = new UniformGrid { Columns = 2, Rows = 4 };
            for (int j = 0; j < opts.Length; j++)
            {
                int n = j;
                Brush c = category == n ? signal : muted;
                var caption = Text(opts[n], 14, c, true);
                var b = Btn(
                    Row(Gap(Icon(icons[n], c, 15), 0, 0, 10), n == 6 ? Explained(caption, Hint.Fire) : caption),
                    () =>
                    {
                        category = n;
                        listening = false;
                        Draw();
                    },
                    category == n ? "sel" : "flat", 34);
                b.IsEnabled = !(n == 3 && selected >= 16);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                categories.Children.Add(Gap(b, 0, 1, 3, 1));
            }
            right.Children.Add(categories);
            right.Children.Add(Rule(13));
            if (category == 0)
            {
                bool timed = cfg.TimedShortcut && selected < 16;
                var captureMode = Toggle(L.T("Записывать задержки"), timed,
                                         v =>
                                         {
                                             cfg.TimedShortcut = v;
                                             Update();
                                         });
                captureMode.IsEnabled = !listening && selected < 16;
                right.Children.Add(captureMode);
                string hint = selected >= 16 ? L.T("Для прокрутки доступно только обычное сочетание.")
                              : timed        ? L.T("После отпускания клавиш сочетание сохранится как макрос.")
                                             : L.T("Без пауз, например Ctrl + Shift + F.");
                right.Children.Add(
                    Gap(Size(Note(listening ? L.T("Нажмите и отпустите клавиши. Esc отменяет захват.") : hint, 362),
                             362, 45),
                        0, 0, 0, 6));
                right.Children.Add(WithIcon("\uE765", listening ? L.T("Отменить запись") : L.T("Записать сочетание"),
                                            StartShortcut, listening ? "sel" : "edge"));
                if (!timed)
                    right.Children.Add(
                    Gap(Btn(L.Pick("Открыть клавиатуру", "Open keyboard"), () => ChooseKey(null, false), "flat"),
                            0, 2));
            }
            else if (category == 3)
            {
                var area = Stack(Btn(L.T("Открыть библиотеку макросов"),
                                     () =>
                                     {
                                         int n =
                                             cfg.Library.FindIndex(m => P.Assignment(selected) == "macro:" + m.Id);
                                         if (n >= 0)
                                         {
                                             macroIndex = n;
                                             search = "";
                                             stepIndex = -1;
                                         }
                                         Go(3);
                                     },
                                     "edge"));
                foreach (var m in cfg.Library)
                {
                    var s = "macro:" + m.Id;
                    area.Children.Add(Option(m.Name, s));
                }
                right.Children.Add(Scroll(area));
            }
            else if (category == 6)
                BurstOptions(right);
            else
            {
                var options = category == 1   ? Catalog.mouse
                              : category == 2 ? Catalog.dpi
                              : category == 4 ? Catalog.media
                              : category == 5 ? Catalog.shortcuts
                                              : Catalog.system;
                var list = Stack();
                foreach (string name in options)
                    list.Children.Add(Option(L.T(name), name));
                right.Children.Add(Scroll(list));
            }
        }
        // Pose owns the mouse and pin coordinates. On a wide page the list
        // stays at the left edge and only the start of each leader line moves.
        var drawing = new Canvas { Name = "ButtonMap" };
        drawing.Children.Add(left);
        drawing.Children.Add(assignments);
        var widths = extend.Select(control => control.Width).ToArray();
        drawing.SizeChanged += (s, e) =>
        {
            double scale = Math.Min(e.NewSize.Width / 657, e.NewSize.Height / 415);
            if (scale <= 0)
                return;
            double spare = Math.Max(0, e.NewSize.Width / scale - 657);
            double wider = Math.Min(160, spare / 3);
            double move = (spare + wider) / 2;
            double top = (e.NewSize.Height - 415 * scale) / 2 - 55 * scale;
            assignments.RenderTransform = new MatrixTransform(scale, 0, 0, scale, 0, top);
            left.RenderTransform = new MatrixTransform(scale, 0, 0, scale, move * scale, top);
            for (int j = 0; j < extend.Count; j++)
                extend[j].Width = widths[j] + wider;
            foreach (var path in connectors.Values)
                path.Points[0] = new Point(199 + wider - move, path.Points[0].Y);
        };
        Columns(target, WithDrawing(heading, drawing, 55), right);
    }
    void BurstOptions(Panel right)
    {
        var binding = P.Assignment(selected).Split(':');
        int ms = binding[0] == "burst" ? int.Parse(binding[1]) : 50;
        int saved = binding[0] == "burst" ? int.Parse(binding[2]) : 3;
        // Both SM809 revisions encode repetition while held as a zero count.
        int count = saved == 0 ? 3 : saved;
        var interval = Number(ms, 5, 255, v => ms = v);
        var amount = Number(count, 1, 255, v => count = v);
        var countLabel = Text(L.T("Число кликов"));
        var title = Text(L.T("Бесконечные клики"), 14);
        var repeat = new CheckBox { Content = title,
                                    Template = CheckLook,
                                    Cursor = Cursors.Hand,
                                    IsChecked = saved == 0,
                                    VerticalAlignment = VerticalAlignment.Center,
                                    Foreground = onAccent,
                                    Background = layer,
                                    BorderBrush = muted };
        System.Windows.Automation.AutomationProperties.SetName(repeat, title.Text);
        System.Windows.Automation.AutomationProperties.SetHelpText(repeat, Explain(Hint.InfiniteClicks));
        System.Windows.Automation.AutomationProperties.SetName(interval, L.T("Интервал, мс"));
        System.Windows.Automation.AutomationProperties.SetName(amount, countLabel.Text);
        var infinity = Text("∞", 21, signal, true);
        infinity.TextAlignment = TextAlignment.Center;
        var unlimited = Size(Box(infinity, soft, 0, 3), amount.Width, amount.Height);
        var field = new Grid();
        field.Children.Add(amount);
        field.Children.Add(unlimited);
        Action refresh = () =>
        {
            bool finite = repeat.IsChecked != true;
            amount.IsEnabled = finite;
            amount.Visibility = finite ? Visibility.Visible : Visibility.Collapsed;
            unlimited.Visibility = finite ? Visibility.Collapsed : Visibility.Visible;
        };
        repeat.Checked += (s, e) => refresh();
        repeat.Unchecked += (s, e) => refresh();
        refresh();
        var result = Text(L.T(ButtonNames[selected]) + "  →  " + L.T("Левый клик"), 14, ink, true);
        right.Children.Add(Gap(Pair(result, Btn(L.Pick("Проверить", "Test clicks"), ClickTest, "flat")), 0, 0, 0, 5));
        right.Children.Add(Pair(Text(L.T("Интервал, мс")), interval));
        var controls = Row(repeat, Gap(HelpMark(title, Hint.InfiniteClicks, countLabel), 4, 0, 10), field);
        right.Children.Add(Gap(Pair(countLabel, controls), 0, 8));
        right.Children.Add(
            Gap(Btn(L.T("Назначить серию"),
                    () => Assign("burst:" + ms + ":" + (repeat.IsChecked == true ? 0 : count)), "edge"),
                0, 15));
    }
    // Observe only the mouse-down events Windows actually delivers to this pad.
    // This test never sends a command and never generates synthetic clicks.
    internal FrameworkElement ClickTestArea()
    {
        var count = new int[5];
        var buttons = new[] { "ЛКМ", "ПКМ", "Нажатие колеса", "Назад", "Вперёд" };
        var totals = buttons.Select(x => Text("0", 17, ink, true)).ToArray();
        var list = Stack();
        for (int i = 0; i < buttons.Length; i++)
            list.Children.Add(Gap(Pair(Text(L.T(buttons[i])), totals[i]), 0, 4));
        var pad = Box(Text(L.Pick("Удерживайте кнопку здесь", "Hold the button here"), 16, signal, true),
                      layer, 19, 10, signal);
        pad.Height = 94;
        pad.PreviewMouseDown += (s, e) =>
        {
            e.Handled = true;
            int at = MouseUsage(e.ChangedButton) - 240;
            totals[at].Text = (++count[at]).ToString();
        };
        pad.PreviewMouseUp += (s, e) => e.Handled = true;
        var clearCounts = Btn(L.Pick("Обнулить счётчики", "Clear counters"), () =>
        {
            Array.Clear(count, 0, count.Length);
            foreach (var total in totals) total.Text = "0";
        }, "flat");
        return Stack(Note(L.Pick("После записи в мышь наведите курсор на поле и нажмите назначенную кнопку. " +
                                  "Счётчики показывают нажатия, полученные от Windows. Настройки не меняются.",
                                  "After writing to the mouse, point at the pad and press the assigned button. " +
                                  "Counters show button presses received from Windows. No settings are changed."), 380),
                     Gap(pad, 0, 14, 0, 8), list, Gap(clearCounts, 0, 12));
    }
    void ClickTest()
    {
        Dialog(L.Pick("Проверка кликов", "Click test"), ClickTestArea(), 440).ShowDialog();
    }
    IEnumerable<KeyValuePair<string, string>> Matches(string query)
    {
        query = query.Trim();
        if (query.Length != 0 && new[] { "Fire", "Серия ЛКМ", "Серия кликов", "Автоклик", "Бесконечные клики",
                                         "Click burst", "Left-click burst", "Infinite clicks" }
                                     .Any(name => name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
            yield return new KeyValuePair<string, string>(L.T("Серия ЛКМ") + " · Fire", "edit:fire");
        foreach (string key in Catalog.mouse.Concat(Catalog.dpi)
                     .Concat(Catalog.media)
                     .Concat(Catalog.shortcuts)
                     .Concat(Catalog.system))
            if (L.T(key).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                yield return new KeyValuePair<string, string>(L.T(key), key);
        if (selected < 16)
            foreach (var m in cfg.Library)
                if (m.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    yield return new KeyValuePair<string, string>(L.T("Макрос") + " · " + m.Name, "macro:" + m.Id);
        foreach (var key in Catalog.KeyNames)
            if (key.Key < 240 && L.T(key.Value).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                yield return new KeyValuePair<string, string>(L.T("Клавиатура") + " · " + L.T(key.Value),
                                                              "key:0:" + key.Key);
    }
    void FindAssignment()
    {
        if (listening)
        {
            listening = false;
            Draw();
        }
        var query = Field("");
        var list = Stack();
        var scroll = Scroll(list, 345);
        var dialog =
            Dialog(L.Pick("Найти назначение", "Find assignment"),
                   Stack(Text(L.T(ButtonNames[selected]), 19, ink, true), Gap(query, 0, 12, 0, 12), scroll), 460);
        Action refresh = () =>
        {
            list.Children.Clear();
            foreach (var result in Matches(query.Text))
            {
                var item = Btn(result.Key,
                               () =>
                               {
                                   dialog.Close();
                                   if (result.Value == "edit:fire")
                                   {
                                       category = 6;
                                       Draw();
                                       return;
                                   }
                                   Assign(result.Value);
                               },
                               result.Value == P.Assignment(selected) ? "sel" : "flat", 35);
                item.HorizontalContentAlignment = HorizontalAlignment.Left;
                list.Children.Add(item);
            }
            if (list.Children.Count == 0)
                list.Children.Add(Note(L.T("Ничего не найдено.")));
            scroll.ScrollToTop();
        };
        query.TextChanged += (s, e) => refresh();
        query.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter && list.Children[0] is Button)
            {
                e.Handled = true;
                ((Button)list.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        dialog.Loaded += (s, e) => query.Focus();
        refresh();
        dialog.ShowDialog();
    }
    Button Option(string title, string binding)
    {
        bool sel = P.Assignment(selected) == binding;
        var b =
            Btn(Pair(Text(title, 14, sel ? signal : ink), Icon(sel ? "\uE73E" : "\uE76C", sel ? signal : muted, 13)),
                () => Assign(binding), sel ? "sel" : "flat", 35);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return b;
    }
    static string Short(string s, int limit) { return s.Length > limit ? s.Substring(0, limit - 1) + "…" : s; }
    void ChooseKey(Action<int> choose, bool mouse)
    {
        KeyboardDialog(choose, mouse);
    }
}
