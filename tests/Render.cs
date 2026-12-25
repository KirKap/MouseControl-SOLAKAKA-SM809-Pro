using System.Linq;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
internal partial class Editor
{
    static MouseLink SampleLink(int pid, int level, int charge)
    {
        var report = new byte[] { 4, 1, 1, 2, (byte)level, (byte)charge, 15, 0, 1, 17 };
        return new MouseLink { Id = pid, Writable = true, Status = DeviceStatus.Parse(pid, 0x0101, report) };
    }
    void BatterySamples()
    {
        var examples = Row();
        examples.UseLayoutRounding = true;
        System.Windows.Documents.TextElement.SetFontFamily(examples, FontFamily);
        TextOptions.SetTextFormattingMode(examples, TextFormattingMode.Display);
        foreach (bool dark in new[] { true, false })
        {
            cfg.Dark = dark;
            Palette();
            var rows = Stack();
            foreach (var sample in new[] { new[] { 0, 0, 0 }, new[] { 0x809F, 82, 0 }, new[] { 0x809D, 7, 0 },
                                           new[] { 0x809D, 12, 0 }, new[] { 0x809E, 63, 1 }, new[] { 0x809E, 100, 2 },
                                           new[] { 0x809F, 255, 0 } })
            {
                links.Clear();
                if (sample[0] != 0)
                    links.Add(SampleLink(sample[0], sample[1], sample[2]));
                var badge = ConnectionBadge();
                badge.HorizontalAlignment = HorizontalAlignment.Right;
                rows.Children.Add(Gap(badge, 0, 5, 0, 5));
            }
            examples.Children.Add(Size(Box(rows, surface, 15, 0), 230, 348));
        }
        links.Clear();
        cfg.Dark = true;
        Palette();
        foreach (int percent in new[] { 100, 125, 150, 200 })
        {
            double scale = percent / 100d;
            VisualTreeHelper.SetRootDpi(examples, new DpiScale(scale, scale));
            examples.Measure(new Size(460, 348));
            examples.Arrange(new Rect(0, 0, 460, 348));
            examples.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)(460 * scale), (int)(348 * scale), 96 * scale, 96 * scale,
                                             PixelFormats.Pbgra32);
            bmp.Render(examples);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var file = File.Create(percent == 200 ? "artifacts/Battery.png"
                                                         : "artifacts/Battery-" + percent + ".png")) enc.Save(file);
        }
    }
    internal void RenderConnections()
    {
        BatterySamples();
        Func<int, bool, MouseLink> sample = (pid, linked) =>
            new MouseLink { Id = pid, Writable = true,
                            Status = DeviceStatus.Parse(
                                pid, 0x0101, new byte[] { 4, (byte)(linked ? 1 : 0), 1, 2, 82, 0, 15, 0, 1, 17 }) };
        cfg.Dark = true;
        cfg.Accent = "#67EDAC";
        links.Add(sample(0x809F, true));
        RenderFile("artifacts/Connection-2.4G.png", 5);
        RenderFile("artifacts/Connection-Buttons.png", 0);
        links[0].Status.Linked = false;
        RenderFile("artifacts/Connection-Receiver.png", 5);
        var usb = sample(0x809E, true);
        usb.Status.Charge = 1;
        links.Add(usb);
        RenderFile("artifacts/Connection-USB.png", 5);
        links[0].Status.Linked = true;
        RenderFile("artifacts/Connection-Ambiguous.png", 5);
        links.Clear();
        var bt = sample(0x809D, true);
        bt.Status.Rate = 125;
        cfg.Dark = false;
        links.Add(bt);
        RenderFile("artifacts/Connection-Bluetooth.png", 5);
        RenderFile("artifacts/Connection-Sensor.png", 1);
        ShowHelpSample("artifacts/Sensor-Help.png");
        SetLanguage(true);
        RenderFile("artifacts/English-Device.png", 5);
        cfg.Dark = true;
        RenderFile("artifacts/English-Sensor.png", 1);
        ShowHelpSample("artifacts/English-Help.png");
        RenderFile("artifacts/English-Settings.png", 6);
        RenderFile("artifacts/English-Buttons.png", 0);
        RenderFile("artifacts/English-Macros.png", 3);
        RenderFile("artifacts/English-Lighting.png", 2);
        RenderFile("artifacts/English-Profiles.png", 4);
        SetLanguage(false);
        links.Clear();
        RenderFile("artifacts/Lighting.png", 2);
        ShowHelpSample("artifacts/Lighting-Help.png", Hint.DimOnLightingPage);
    }
    void ShowHelpSample(string file, Hint hint = Hint.Lift)
    {
        // Offscreen renders do not include separate WPF popup windows.
        // Use the same help card at the hovered mark's position.
        var card = PlaceHelp(hint);
        Snapshot(file);
        root.Children.Remove(card);
    }
    FrameworkElement PlaceHelp(Hint hint)
    {
        var target = FindHint(root, hint);
        var tool = (System.Windows.Controls.ToolTip)target.ToolTip;
        var pos = tool.PlacementTarget.TranslatePoint(new Point(tool.HorizontalOffset, tool.VerticalOffset), root);
        target.RaiseEvent(new System.Windows.Input.MouseEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = MouseEnterEvent });
        var card = new System.Windows.Controls.Border {
            Child = HelpCard(System.Windows.Automation.AutomationProperties.GetName(target),
                             System.Windows.Automation.AutomationProperties.GetHelpText(target))
        };
        card.Measure(new Size(500, 500));
        Put(root, card, pos.X - card.DesiredSize.Width, pos.Y);
        return card;
    }
    static FrameworkElement FindHint(DependencyObject parent, Hint hint)
    {
        var node = parent as FrameworkElement;
        if (node != null && Equals(node.Tag, hint))
            return node;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
        {
            var match = FindHint(VisualTreeHelper.GetChild(parent, i), hint);
            if (match != null)
                return match;
        }
        return null;
    }
    public void PanelVideo(bool showcase = false, bool turnsOnly = false)
    {
        manualAnimation = true;
        cfg.Rotation = 2;
        cfg.Profiles[0].Mode = 15;
        cfg.Profiles[0].RGB = "#FF1616";
        if (showcase)
            links.Add(SampleLink(0x809F, 82, 0));
        Go(0);
        const double fps = 60;
        string dir = turnsOnly  ? "artifacts/turn-frames/"
                     : showcase ? "artifacts/showcase-frames/"
                                : "artifacts/panel-frames/";
        Directory.CreateDirectory(dir);
        int index = 0;
        Point pointer = new Point(315, 303);
        var mouse = new System.Windows.Shapes.Path { Data = Geometry.Parse(
                                                         "M0,0 L0,19 L5,14.5 L8.5,22 L12,20.3 L8.5,13.1 L15.3,13 Z"),
                                                     Stroke = Brushes.Black,
                                                     StrokeThickness = 1.25,
                                                     StrokeLineJoin = PenLineJoin.Round,
                                                     Fill = Brushes.White,
                                                     IsHitTestVisible = false };
        var pulse =
            new System.Windows.Shapes.Ellipse { Stroke = signal, StrokeThickness = 2, IsHitTestVisible = false };
        int clickAt = -60;
        // Sample the production animations at fixed timestamps, independent
        // of the time taken to render and save each WPF frame.
        bool extended = showcase && !turnsOnly;
        int liveUntil = -1;
        Func<double> now = () => index * 1000d / fps;
        Action<int, bool> key = (id, down) =>
        {
            motion.Press(id, down, now());
            liveUntil = index + (down ? 5 : 17);
        };
        Action<int> wheel = delta =>
        {
            motion.Wheel(delta, now());
            liveUntil = index + 21;
        };
        Action snap = () =>
        {
            if (index <= liveUntil)
            {
                motion.Sample(now());
                RefreshMotion();
            }
            double pct = (index - clickAt) / 16d, r = 7 + 16 * pct;
            if (pct <= 1)
            {
                pulse.Width = pulse.Height = r * 2;
                pulse.Opacity = 1 - pct;
                Put(root, pulse, pointer.X - r, pointer.Y - r);
            }
            Put(root, mouse, pointer.X, pointer.Y);
            Snapshot(dir + (index++).ToString("D4") + ".png", scale: extended ? 1.6 : 1);
            root.Children.Remove(mouse);
            root.Children.Remove(pulse);
        };
        Action<int> wait = count =>
        {
            for (int n = 0; n < count; n++)
            {
                if (n == 0 || index <= liveUntil || index <= clickAt + 16)
                    snap();
                else
                {
                    File.Copy(dir + (index - 1).ToString("D4") + ".png", dir + index.ToString("D4") + ".png", true);
                    index++;
                }
            }
        };
        Action<Point, int> point = (end, count) =>
        {
            Point start = pointer;
            for (int n = 1; n <= count; n++)
            {
                double f = Ease((double)n / count);
                pointer = start + (end - start) * f + new Vector(0, Math.Sin(f * Math.PI) * 13);
                snap();
            }
        };
        Action press = () =>
        {
            DependencyObject hit = null;
            VisualTreeHelper.HitTest(root,
                                     obj => obj is UIElement && (!(obj as UIElement).IsHitTestVisible ||
                                                                 ((UIElement)obj).Visibility != Visibility.Visible)
                                                ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                                                : HitTestFilterBehavior.Continue,
                                     result =>
                                     {
                                         hit = result.VisualHit;
                                         while (hit != null && !(hit is System.Windows.Controls.Button))
                                             hit = VisualTreeHelper.GetParent(hit);
                                         return hit == null ? HitTestResultBehavior.Continue
                                                            : HitTestResultBehavior.Stop;
                                     },
                                     new PointHitTestParameters(pointer));
            if (hit == null)
                throw new Exception("No WPF button at " + pointer);
            ((System.Windows.Controls.Button)hit)
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            clickAt = index;
        };
        Action<bool> click = closing =>
        {
            press();
            int count = (int)Math.Round(PanelDuration[cfg.Rotation] * fps * (closing ? .86 : 1) / 1000);
            for (int f = 0; f <= count; f++)
            {
                frame((double)f / count);
                snap();
            }
        };
        Action<int, int> tap = (id, duration) =>
        {
            key(id, true);
            wait(duration);
            key(id, false);
            wait(14);
        };
        Action<int, int> spin = (direction, ticks) =>
        {
            for (int i = 0; i < ticks; i++)
            {
                wheel(direction * 120);
                wait(i == 0 ? 10 : 7);
            }
            wait(21);
        };
        wait(28);
        if (extended)
        {
            Console.WriteLine("Side buttons and wheel " + index);
            foreach (int button in new[] { 1, 3, 5, 8 }) tap(button, 15);
            tap(11, 20);
            tap(12, 20);
            spin(1, 3);
            spin(-1, 3);
        }
        if (showcase)
        {
            Action<double, double> instant = (x, y) =>
            {
                point(new Point(x, y), 29);
                press();
                for (int n = 0; n < 17; n++)
                    snap();
            };
            foreach (bool slim in new[] { false, true })
            {
                if (slim)
                {
                    instant(804, 40);
                    wait(30);
                    instant(438, 545);
                    wait(37);
                    if (!cfg.SlimRight)
                        throw new Exception("Grip selection failed");
                    links.Clear();
                    links.Add(SampleLink(0x809E, 100, 2));
                    instant(72, 39);
                }
                cfg.Rotation = turnsOnly || slim ? 2 : 3;
                foreach (int next in turnsOnly ? new[] { 1, 0 } : new[] { 1, 2, 1, 0 })
                {
                    int from = group;
                    if (extended && slim && next == 2)
                        key(12, true);
                    point(new Point(435 + next * 109, 138), 23);
                    press();
                    if (group != next || frame == null)
                        throw new Exception("Wrong button view");
                    int frames = (int)Math.Round(TurnDuration[cfg.Rotation] * fps / 1000d);
                    for (int n = 1; n <= frames; n++)
                    {
                        frame((double)n / frames);
                        snap();
                    }
                    if (extended && next == 1 && from == 0)
                    {
                        Console.WriteLine("Top buttons " + index);
                        point(new Point(321, 276), 20);
                        if (!slim)
                        {
                            foreach (int button in new[] { 11, 12, 13, 14, 15 }) tap(button, 16);
                            spin(-1, 4);
                            Console.WriteLine("Fire " + index);
                            instant(849, 341);
                            if (selected != 9 || category != 6) throw new Exception("Fire editor unavailable");
                            var hint = FindHint(root, Hint.Fire);
                            point(hint.TranslatePoint(new Point(hint.ActualWidth / 2, hint.ActualHeight / 2), root), 18);
                            wait(14);
                            var card = PlaceHelp(Hint.Fire);
                            wait(200);
                            root.Children.Remove(card);
                            hint.RaiseEvent(new System.Windows.Input.MouseEventArgs(
                                System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = MouseLeaveEvent });
                            point(new Point(897, 491), 19);
                            var box = VisualTreeHelper.GetParent(FindHint(root, Hint.InfiniteClicks));
                            var toggle = ((System.Windows.Controls.Panel)box).Children
                                .OfType<System.Windows.Controls.CheckBox>().Single();
                            toggle.IsChecked = true;
                            clickAt = index;
                            wait(35);
                            instant(952, 544);
                            if (P.Assignment(9) != "burst:50:0") throw new Exception("Fire assignment failed");
                            wait(44);
                        }
                        else
                        {
                            tap(10, 18);
                            tap(13, 18);
                            spin(1, 4);
                        }
                    }
                    else if (extended && next == 2)
                    {
                        Console.WriteLine("Wheel detail " + index);
                        if (slim)
                        {
                            wait(12);
                            key(12, false);
                        }
                        point(new Point(328, 235), 20);
                        spin(1, slim ? 3 : 6);
                        spin(-1, slim ? 4 : 7);
                        tap(13, 21);
                        wait(8);
                    }
                    else wait(next == 1 ? 36 : 24);
                }
                cfg.Rotation = 2;
                Console.WriteLine("Turn finished at frame " + index);
            }
        }
        if (turnsOnly)
        {
            Console.WriteLine(index + " frames");
            return;
        }
        if (showcase)
        {
            links.Clear();
            links.Add(SampleLink(0x809D, 63, 0));
            Draw();
        }
        int swapNumber = 0;
        foreach (bool small in new[] { true, true, false })
        {
            point(new Point(297, 142), 30);
            wait(10);
            click(false);
            wait(32);
            point(new Point(small ? 493 : 203, 343), 35);
            wait(12);
            click(true);
            if (P.SmallPanel != small || choosingPanel)
                throw new Exception("Wrong panel after click");
            point(new Point(302, 319), 20);
            if (extended && swapNumber++ == 0)
            {
                Console.WriteLine("Three-button panel " + index);
                wait(14);
                foreach (int id in new[] { 0, 1, 2 }) tap(id, 20);
            }
            else wait(52);
        }
        if (extended)
        {
            Console.WriteLine("Macro editor " + index);
            AddMacro(new Macro { Name = "Масштаб", Folder = "Работа" });
            point(new Point(435, 39), 31);
            press();
            if (tab != 3) throw new Exception("Macro tab");
            wait(41);
            point(new Point(1084, 242), 32);
            press();
            if (!recording) throw new Exception("Macro recording");
            wait(22);
            point(new Point(861, 560), 27);
            CaptureStep(224, true, 0);
            wait(22);
            RecordWheel(120, 367);
            wait(16);
            RecordWheel(120, 267);
            wait(28);
            RecordWheel(-120, 467);
            wait(20);
            CaptureStep(224, false, 333);
            wait(31);
            point(new Point(1084, 242), 25);
            press();
            if (recording || Current.Steps.Count != 5) throw new Exception("Macro events");
            wait(69);
            point(new Point(70, 40), 38);
            press();
            if (tab != 0) throw new Exception("Return to buttons");
            point(new Point(315, 303), 24);
            tap(3, 18);
            tap(8, 18);
        }
        if (showcase)
        {
            links.Clear();
            Draw();
            wait(75);
        }
        Console.WriteLine(index + " frames");
    }
    public void PanelPreview()
    {
        manualAnimation = true;
        cfg.Rotation = 2;
        Go(0);
        SelectButton(0);
        BeginPanelChoice();
        frame(.48);
        Snapshot("artifacts/Panel-Flight.png");
        frame(1);
        Snapshot("artifacts/Panel-Choice.png");
        var originalColor = P.RGB;
        P.RGB = "#20DF89";
        Draw();
        Snapshot("artifacts/Panel-Choice-Green.png");
        var view = new DrawingVisual();
        using (var ctx = view.RenderOpen())
        {
            ctx.DrawRectangle(surface, null, new Rect(0, 0, 460, 984));
            ctx.PushTransform(new TranslateTransform(-412, -548));
            ctx.DrawDrawing(OpenChassis());
            ctx.Pop();
        }
        var bitmap = new RenderTargetBitmap(460, 984, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bitmap));
        using (var file = File.Create("artifacts/Panel-Detail.png")) enc.Save(file);
        P.RGB = originalColor;
        Draw();
        FinishPanelChoice(true);
        frame(1);
        Snapshot("artifacts/Panel-3.png");
        Go(2);
        Snapshot("artifacts/Panel-3-Light.png");
        Go(0);
        cfg.Dark = false;
        BeginPanelChoice();
        frame(1);
        Snapshot("artifacts/Panel-Choice-Light.png");
        FinishPanelChoice(false);
        frame(1);
        cfg.Dark = true;
        manualAnimation = false;
    }
    public void PreviewStartup() { startup.Set(true); }
    public void RenderFile(string path, int page)
    {
        tab = page;
        Draw();
        Snapshot(path);
    }
    public void ColorPreviews()
    {
        foreach (var style in new[] { "Dark", "Light", "English", "Custom" })
        {
            cfg.Dark = style != "Light";
            L.English = cfg.English = style == "English";
            Palette();
            var panel = ColorPickerBody("#FF5666", value => {}, () => {});
            var view = Box(panel, surface, 24, 0);
            System.Windows.Documents.TextElement.SetFontFamily(view, FontFamily);
            TextOptions.SetTextFormattingMode(view, TextFormattingMode.Display);
            view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            view.Arrange(new Rect(view.DesiredSize));
            view.UpdateLayout();
            var input = FindPickerField(view);
            input.Text = style == "Custom" ? "#FF1616" : style == "Light" ? "#00008B" : "#67EDAC";
            view.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth), (int)Math.Ceiling(view.ActualHeight),
                96, 96, PixelFormats.Pbgra32);
            bmp.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using (var output = File.Create("artifacts/Picker-" + style + ".png")) encoder.Save(output);
        }
    }
    static System.Windows.Controls.TextBox FindPickerField(DependencyObject visual)
    {
        var input = visual as System.Windows.Controls.TextBox;
        if (input != null && input.Name == "ColorHEX") return input;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
        {
            input = FindPickerField(VisualTreeHelper.GetChild(visual, i));
            if (input != null) return input;
        }
        return null;
    }
    public void FeedbackPreview()
    {
        P.Mode = 15;
        P.RGB = "#FF1616";
        cfg.Rotation = 0;
        foreach (bool small in new[] { false, true })
        {
            cfg.SlimRight = small;
            P.SelectPanel(small);
            string suffix = small ? "-small" : "";
            foreach (int id in new[] {0, 9, 16})
            {
                ResetMotion();
                SelectButton(id);
                motion.Press(id == 0 ? (small ? 1 : 5) : id == 9 ? 11 : 12, true, 0);
                motion.Wheel(small ? -120 : 120, 0);
                motion.Sample(88);
                RefreshMotion();
                Snapshot("artifacts/Press-" + group + suffix + ".png");
            }
        }
        ResetMotion();
        P.SelectPanel(false);
        cfg.Rotation = 2;
        manualAnimation = true;
        SelectButton(0);
        motion.Press(12, true, 0);
        motion.Sample(64);
        RefreshMotion();
        frame(.50);
        Snapshot("artifacts/Press-turn.png");
        frame(1);
    }
    public void AuditPreview()
    {
        SelectButton(10);
        Assign("Левый клик");
        SelectButton(11);
        RenderFile("artifacts/Hub-Left.png", 0);
        Go(3);
        var m = new Macro { Name = "Прокрутка", Folder = "MMO" };
        m.Steps.AddRange(new[] { new Step { Code = 224, Delay = 50 }, new Step { Kind = "wheel", Code = 1, Delay = 120 },
                                 new Step { Kind = "wheel", Code = -1, Delay = 50 }, new Step { Kind = "up", Code = 224 } });
        AddMacro(m);
        RenderFile("artifacts/Hub-Macros.png", 3);
        recording = true;
        RenderFile("artifacts/Hub-Recording.png", 3);
        recording = false;
        RenderFile("artifacts/Hub-Settings.png", 6);
    }
    public void Snapshot(string path, int width = 1200, int height = 714, double scale = 1)
    {
        var screen = (Workspace)Content;
        screen.Measure(new Size(width, height));
        screen.Arrange(new Rect(0, 0, width, height));
        screen.UpdateLayout();
        // Render WPF at the requested pixel density without changing hit targets.
        int pixelsX = (int)Math.Round(width * scale), pixelsY = (int)Math.Round(height * scale);
        var bmp = new RenderTargetBitmap(pixelsX, pixelsY, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(screen);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var stream = File.Create(path)) enc.Save(stream);
    }
    public void RenderSizes()
    {
        cfg.Dark = true;
        cfg.Accent = "#67EDAC";
        for (int page = 0; page <= SettingsTab; page++)
        {
            Go(page);
            Snapshot("artifacts/Resize-" + page + ".png", 1160, 807);
            Snapshot("artifacts/Wide-" + page + ".png", 1580, 700);
        }
        Go(0);
        Snapshot("artifacts/Large-Buttons.png", 1920, 1000);
        BeginPanelChoice();
        Snapshot("artifacts/Wide-Panels.png", 1580, 700);
        FinishPanelChoice(P.SmallPanel);
        Go(5);
        Snapshot("artifacts/Small-Device.png", 964, 576);
    }
    public void TurnSample(bool slim)
    {
        cfg.Dark = true;
        cfg.Accent = "#67EDAC";
        P.Mode = 15;
        P.RGB = "#FF1616";
        manualAnimation = true;
        cfg.SlimRight = slim;
        Go(0);
        string path = slim ? "artifacts/turn-slim/" : "artifacts/turn-check/";
        Directory.CreateDirectory(path);
        int index = 0;
        Action snap = () => Snapshot(path + (index++).ToString("D4") + ".png");
        snap();
        cfg.Rotation = 2;
        foreach (int id in new[] { 9, 0 })
        {
            SelectButton(id);
            for (int n = 1; n <= 20; n++)
            {
                frame(n / 20d);
                snap();
            }
        }
        Console.WriteLine(index + " frames");
    }
    public void Demo()
    {
        manualAnimation = true;
        cfg.Rotation = 3;
        Go(0);
        int n = 0;
        Directory.CreateDirectory("artifacts/frames");
        Action snap = () => Snapshot("artifacts/frames/" + (n++).ToString("D3") + ".png");
        Action<int> hold = k =>
        {
            for (int j = 0; j < k; j++)
                File.Copy("artifacts/frames/" + (n - 1).ToString("D3") + ".png",
                          "artifacts/frames/" + (n++).ToString("D3") + ".png", true);
        };
        snap();
        hold(30);
        foreach (int id in new[] { 9, 16, 9, 0 })
        {
            SelectButton(id);
            for (int j = 1; j <= 52; j++)
            {
                frame(j / 52d);
                snap();
            }
            hold(40);
        }
    }
    public void BurstSamples()
    {
        P.Mode = 15;
        P.RGB = "#FF1616";
        Go(0);
        SelectButton(9);
        category = 6;
        Draw();
        Snapshot("artifacts/Burst-Count.png");
        Assign("burst:50:0");
        Snapshot("artifacts/Burst.png");
        ShowHelpSample("artifacts/Fire-Help.png", Hint.Fire);
        ShowHelpSample("artifacts/Burst-Help.png", Hint.InfiniteClicks);
        cfg.Dark = false;
        SetLanguage(true);
        Snapshot("artifacts/Burst-English.png", 964, 576);
        SetLanguage(false);
    }
    public void ShowViews()
    {
        manualAnimation = true;
        Go(0);
        SelectButton(9);
        frame(.5);
        Snapshot("artifacts/Mid.png");
        frame(.76);
        Snapshot("artifacts/Turn-Grip.png");
        frame(1);
        Snapshot("artifacts/Top.png");
        SelectButton(16);
        frame(1);
        Snapshot("artifacts/Wheel.png");
        cfg.SlimRight = true;
        Draw();
        Snapshot("artifacts/Wheel-Slim.png");
        SelectButton(9);
        frame(.5);
        Snapshot("artifacts/Turn-Slim.png");
        frame(1);
        Snapshot("artifacts/Top-Slim.png");
        GripDetail();
        cfg.SlimRight = false;
        SelectButton(0);
        frame(1);
        manualAnimation = false;
    }
    void GripDetail()
    {
        var view = new DrawingVisual();
        using (var dc = view.RenderOpen())
        {
            dc.DrawRectangle(surface, null, new Rect(0, 0, 720, 550));
            for (int n = 0; n < 2; n++)
            {
                cfg.SlimRight = n == 1;
                dc.PushClip(new RectangleGeometry(new Rect(360 * n, 0, 360, 550)));
                dc.PushTransform(new TranslateTransform(360 * n - 615 * 1.55, -467 * 1.55));
                dc.PushTransform(new ScaleTransform(1.55, 1.55));
                dc.DrawRectangle(Texture(true), null, new Rect(0, 0, 1000, 1000));
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
        }
        var bmp = new RenderTargetBitmap(720, 550, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(view);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var file = File.Create("artifacts/Grip-Detail.png")) enc.Save(file);
    }
}
public static class Render
{
    static void TrayPreview()
    {
        var drawing = new DrawingVisual();
        using (var g = drawing.RenderOpen())
        {
            for (int i = 0; i < 2; i++)
            {
                int y = 100 * i;
                var fg = i == 0 ? Colors.White : Colors.Black;
                g.DrawRectangle(
                    new SolidColorBrush(i == 0 ? Color.FromRgb(28, 30, 33) : Color.FromRgb(244, 246, 249)), null,
                    new Rect(0, y, 380, 100));
                g.DrawImage(TrayIcon.Artwork(fg), new Rect(20, y + 18, 64, 64));
                int x = 121;
                foreach (int pixels in new[] { 16, 20, 24, 32, 40 })
                {
                    g.DrawImage(TrayIcon.Symbol(pixels, fg), new Rect(x, y + 50 - pixels / 2, pixels, pixels));
                    x += pixels + 25;
                }
            }
        }
        var bmp = new RenderTargetBitmap(380, 200, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(drawing);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var file = File.Create("artifacts/TrayIcon.png")) enc.Save(file);
    }
    [STAThread]
    public static void Main(string[] args)
    {
        new Application();
        if (args.Contains("colors"))
        {
            new Editor(new Settings(), true).ColorPreviews();
            return;
        }
        if (args.Contains("feedback"))
        {
            new Editor(new Settings(), true).FeedbackPreview();
            return;
        }
        if (args.Contains("audit"))
        {
            new Editor(new Settings(), true).AuditPreview();
            return;
        }
        TrayPreview();
        var cfg = new Settings();
        if (args.Contains("check"))
        {
            new Editor(cfg, true).TurnSample(args.Contains("slim"));
            return;
        }
        if (args.Contains("showcase") || args.Contains("turn"))
        {
            new Editor(cfg, true).PanelVideo(true, args.Contains("turn"));
            return;
        }
        if (args.Contains("panels"))
        {
            new Editor(cfg, true).PanelVideo();
            return;
        }
        if (args.Contains("demo"))
        {
            new Editor(cfg, true).Demo();
            return;
        }
        cfg.Profiles[0].Mode = 15;
        cfg.Profiles[0].RGB = "#67EDAC";
        var view = new Editor(cfg, true);
        view.RenderFile("artifacts/Dark.png", 0);
        cfg.Profiles[0].RGB = "#3384FF";
        cfg.Dark = false;
        cfg.Accent = "#306CE8";
        view.RenderFile("artifacts/Light.png", 0);
        view.RenderFile("artifacts/Settings-Light.png", 6);
        cfg.Dark = true;
        cfg.Accent = "#67EDAC";
        cfg.Profiles[0].RGB = "#FF409B";
        view.RenderFile("artifacts/RGB.png", 2);
        cfg.Profiles[0].RGB = "#FF1616";
        view.RenderFile("artifacts/Red.png", 2);
        view.RenderFile("artifacts/Mint-Red.png", 0);
        view.PanelPreview();
        view.ShowViews();
        cfg.Accent = "#FF5252";
        view.RenderFile("artifacts/Red-Buttons.png", 0);
        if (args.Length != 0)
        {
            cfg.Dark = true;
            cfg.Accent = "#67EDAC";
            cfg.TimedShortcut = true;
            view.RenderFile("artifacts/Timing.png", 0);
            var m = new Macro { Name = "Ctrl + F" };
            m.Steps.AddRange(new[] { new Step { Code = 224, Delay = 51 }, new Step { Code = 9, Delay = 78 },
                                     new Step { Code = 9, Kind = "up", Delay = 16 },
                                     new Step { Code = 224, Kind = "up" } });
            cfg.Library.Add(m);
            cfg.Profiles[0].Buttons[1] = "macro:" + m.Id;
            cfg.Sync();
            for (int i = 1; i <= 6; i++)
                view.RenderFile("artifacts/Tab" + i + ".png", i);
            cfg.CloseToTray = cfg.StartInTray = true;
            view.PreviewStartup();
            view.RenderFile("artifacts/Settings-Dark.png", 6);
            view.RenderConnections();
            view.RenderSizes();
            new Editor(new Settings(), true).BurstSamples();
        }
    }
}
