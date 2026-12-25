using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

internal partial class Editor
{
    bool choosingPanel, originalPanel;
    bool? docking;
    double opened;
    static readonly int[] PanelDuration = { 0, 365, 720, 1100 };

    void BeginPanelChoice()
    {
        if (busy || tab != 0 || choosingPanel)
            return;
        listening = false;
        choosingPanel = true;
        docking = null;
        originalPanel = P.SmallPanel;
        opened = 0;
        Draw();
        root.Focus();
    }
    void FinishPanelChoice(bool small)
    {
        if (!choosingPanel || docking.HasValue)
            return;
        docking = small;
        if (opened <= 0 || cfg.Rotation == 0 || (!manualAnimation && (test || !SystemParameters.ClientAreaAnimation)))
        {
            choosingPanel = false;
            docking = null;
        }
        if (small != P.SmallPanel)
        {
            P.SelectPanel(small);
            selected = group = 0;
            category = CategoryOf(P.Assignment(0));
            Update();
        }
        else
            Draw();
    }
    void Docked()
    {
        choosingPanel = false;
        docking = null;
        Draw();
    }

    void PanelScene(Grid target)
    {
        var scene = new Canvas { Width = 1138, Height = 514, ClipToBounds = true };
        target.Children.Add(Box(Illustration(scene, 1138, 514), surface, 0, 14, line));
        var ambient = new RadialGradientBrush();
        var color = ((SolidColorBrush)muted).Color;
        ambient.GradientStops.Add(new GradientStop(Color.FromArgb(70, color.R, color.G, color.B), 0));
        ambient.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
        var glow = Put(scene, Size(new Ellipse { Fill = ambient }, 468, 454), 0, 49);
        var header = Put(scene,
                         Stack(Text(L.T("Выберите боковую панель"), 22, ink, true),
                               Gap(Note(L.T("Укажите установленную панель. В этом профиле назначения для каждой " +
                                            "панели сохраняются отдельно.")),
                                   0, 6)),
                         32, 22);
        var cancel =
            Put(scene, WithIcon("\uE711", L.T("Отмена"), () => FinishPanelChoice(P.SmallPanel), "flat"), 998, 22);
        cancel.ToolTip = L.T("Отмена (Esc)");
        var cards = new Button[2];
        var labels = new FrameworkElement[2];
        var shadows = new Ellipse[2];
        var shade =
            new RadialGradientBrush(Color.FromArgb((byte)(cfg.Dark ? 160 : 66), 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
        for (int j = 0; j < 2; j++)
        {
            bool small = j == 1, active = originalPanel == small;
            int x = 32 + j * 298;
            var button = Btn(null, () => FinishPanelChoice(small), "edge", 389);
            button.Background = active ? soft : clear;
            button.BorderBrush = active ? signal : line;
            button.Width = 276;
            string title = small ? L.T("3 кнопки") : L.T("9 кнопок");
            System.Windows.Automation.AutomationProperties.SetName(button, title);
            cards[j] = Put(scene, button, x, 96);
            var label = Pair(Text(title, 18, active ? signal : ink, true),
                             active ? (FrameworkElement)Row(Gap(Icon("\uE73E", signal, 14), 0, 0, 6),
                                                            Text(L.T("Выбрана"), 14, signal))
                                    : Icon("\uE76C", muted, 16));
            label.IsHitTestVisible = false;
            labels[j] = Put(scene, Size(label, 229, 36), x + 24, 433);
            shadows[j] =
                Put(scene, Size(new Ellipse { Fill = shade, IsHitTestVisible = false }, 202, 28), x + 34, 390);
        }
        var under = Put(scene, Size(new Ellipse { Fill = shade, IsHitTestVisible = false }, 315, 38), 0, 458);
        const double scale = 406d / 1340;
        var body = new Image { Source = new DrawingImage(OpenChassis()), Width = scale * 1600, Height = scale * 1600,
                               IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(body, BitmapScalingMode.HighQuality);
        Put(scene, body, 0, 82 - 226 * scale);
        var world = new Viewport3D { Width = 1138, Height = 514, IsHitTestVisible = false,
                                     Camera = new OrthographicCamera(
                                         new Point3D(569, -257, 1000), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0),
                                         1138) { NearPlaneDistance = 1, FarPlaneDistance = 2000 } };
        var models = new Model3DGroup();
        models.Children.Add(new AmbientLight(Colors.White));
        var parts = new[] { RemovablePart(false), RemovablePart(true) };
        foreach (var part in parts)
            models.Children.Add(part);
        world.Children.Add(new ModelVisual3D { Content = models });
        Put(scene, world, 0, 0);

        bool closing = docking.HasValue;
        int flying = (docking ?? originalPanel) ? 1 : 0;
        double start = opened;
        double duration = PanelDuration[cfg.Rotation] * (closing ? .86 : 1) * Math.Abs((closing ? 0 : 1) - start);
        bool animate = duration > 0 && (manualAnimation || (!test && SystemParameters.ClientAreaAnimation));
        Grid map = null;
        if (animate && (closing || opened < .24))
        {
            map = new Grid { IsHitTestVisible = false, Background = bg };
            KeyboardNavigation.SetTabNavigation(map, KeyboardNavigationMode.None);
            ButtonsPage(map);
            target.Children.Add(map);
        }
        Action<double> show = t =>
        {
            opened = t;
            if (map != null)
            {
                map.Opacity = 1 - Ease(t / .218);
                map.Visibility = t < .22 ? Visibility.Visible : Visibility.Hidden;
            }
            double move = Ease((t - .15) / .82), pull = Ease((t - .105) / .825), fade = Ease((t - .37) / .55);
            double offset = 325 - 348 * scale + 410 * move;
            Canvas.SetLeft(body, offset);
            Canvas.SetLeft(glow, offset + 810 * scale - 234);
            Canvas.SetLeft(under, offset + 820 * scale - 157);
            under.Opacity = move;
            header.Opacity = cancel.Opacity = Ease((t - .18) / .42);
            cancel.IsHitTestVisible = !closing;
            for (int j = 0; j < 2; j++)
            {
                bool current = j == flying;
                double other = Ease((t - .39) / .60);
                double spin = current ? pull : other;
                double dest = 170 + j * 298;
                double x = current ? 325 + (575 - 348) * scale + (dest - (325 + (575 - 348) * scale)) * pull -
                                         (j == 1 ? 75 : 35) * Math.Sin(pull * Math.PI)
                                   : dest - 50 * (1 - other);
                double y = current ? 82 + (1040 - 226) * scale + (251 - (82 + (1040 - 226) * scale)) * pull +
                                         19 * Math.Sin(pull * Math.PI)
                                   : 251 + 28 * (1 - other);
                double size = current ? scale + (.314 - scale) * pull + .032 * Math.Sin(pull * Math.PI)
                                      : .314 * (.84 + .16 * other);
                var transform = new Transform3DGroup();
                transform.Children.Add(
                    new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -32 * spin)));
                transform.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(
                    new Vector3D(0, 0, 1), -5 * spin + (current ? 8 * Math.Sin(spin * Math.PI) : 0))));
                transform.Children.Add(new ScaleTransform3D(size, size, size));
                transform.Children.Add(new TranslateTransform3D(x + spin * 22, -y, 0));
                parts[j].Transform = transform;
                if (!current)
                    foreach (GeometryModel3D face in parts[j].Children)
                        ((DiffuseMaterial)face.Material).Brush.Opacity = other;
                cards[j].Opacity = fade;
                labels[j].Opacity = shadows[j].Opacity = Ease((t - .61) / .36);
                cards[j].IsHitTestVisible = cards[j].Focusable = !closing && t >= .94;
            }
        };
        frame = progress =>
        {
            show(start + ((closing ? 0d : 1d) - start) * progress);
            if (progress < 1)
                return;
            CancelTurn();
            if (closing)
                Docked();
        };
        if (!animate)
        {
            frame(1);
            return;
        }
        frame(0);
        if (manualAnimation)
            return;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        tick = (s, e) =>
        {
            if (frame != null)
                frame(Math.Min(1, watch.Elapsed.TotalMilliseconds / duration));
        };
        CompositionTarget.Rendering += tick;
    }

}
