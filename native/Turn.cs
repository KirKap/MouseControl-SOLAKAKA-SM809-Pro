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

using System.Windows.Media.Media3D;
internal partial class Editor : Window
{

    static readonly int[,] upper = { { 335, 390 }, { 341, 491 }, { 344, 435 }, { 350, 424 }, { 344, 576 },
                                     { 348, 531 }, { 379, 713 }, { 357, 632 }, { 352, 550 }, { 393, 233 },
                                     { 386, 319 }, { 476, 210 }, { 639, 199 }, { 557, 300 }, { 554, 467 },
                                     { 554, 538 }, { 557, 255 }, { 556, 342 } };
    static Point Side(double x, double y)
    {
        return new Point(88 + (x - 348) * 406 / 1340, 5 + (y - 226) * 406 / 1340);
    }
    static Point Overhead(double x, double y) { return new Point(222 + (x - 537) * .534, 208 + (y - 517) * .534); }
    const double angle = .73;
    static Point3D Surface(Point a, Point b, double turn)
    {
        double x = b.X - 220;
        double z = (a.X - 220 - x * Math.Cos(angle)) / Math.Sin(angle);
        return new Point3D(x, 207 - (a.Y + (b.Y - a.Y) * turn), z);
    }
    static Transform3DGroup CameraPose(double turn, double zoom)
    {
        var result = new Transform3DGroup();
        result.Children.Add(new RotateTransform3D(
            new AxisAngleRotation3D(new Vector3D(0, 1, 0), (1 - turn) * angle * 180 / Math.PI)));
        result.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), -12 * zoom)));
        double scale = 1 + zoom * .56;
        result.Children.Add(new ScaleTransform3D(scale, scale, 1));
        result.Children.Add(new TranslateTransform3D(-55 * zoom, -137 * zoom, 0));
        return result;
    }
    static Point Anchor(int id, double turn, Transform3D pose)
    {
        var v =
            pose.Transform(Surface(Side(Points[id, 0], Points[id, 1]), Overhead(upper[id, 0], upper[id, 1]), turn));
        return new Point(435 + v.X, 262 - v.Y);
    }
    DrawingBrush Texture(bool top, TurnEmitter emitter = null)
    {
        if (topShell == null)
            MakeLayers(true);
        int size = top ? 1000 : 1600;
        var rect = new Rect(0, 0, size, size);
        var body = new DrawingGroup();
        body.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(rect)));
        var lightBrush = ZoneLight(top, emitter == null ? LogoLight() : emitter.ShellLight(top));
        if (!top)
            body = SideDrawing(P.SmallPanel, lightBrush);
        else
        {
            body.Children.Add(RightGripShell(cfg.SlimRight));
            var light = new DrawingGroup { OpacityMask = new ImageBrush(topMask) };
            light.Children.Add(new GeometryDrawing(lightBrush, null, new RectangleGeometry(rect)));
            body.Children.Add(light);
        }
        return new DrawingBrush(WithPressSurface(body, top)) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = rect,
                                        Stretch = Stretch.Fill };
    }
    EventHandler tick;
    double yaw, zoomIn;
    int lastGroup = -1;
    bool manualAnimation = false;
    internal async void ShowTurn()
    {
        // Optional one-shot viewing mode. Any input hands navigation back immediately.
        bool interrupted = false;
        MouseButtonEventHandler click = (s, e) => interrupted = true;
        KeyEventHandler key = (s, e) => interrupted = true;
        PreviewMouseDown += click;
        PreviewKeyDown += key;
        try
        {
            await Task.Delay(1350);
            foreach (int id in P.Full ? new[] { 9, 16, 9, 0 } : new[] { 9, 0 })
            {
                if (interrupted || closed || tab != 0 || busy || !IsEnabled || choosingPanel)
                    return;
                SelectButton(id);
                await Task.Delay(TurnDuration[cfg.Rotation] + 760);
            }
        }
        finally
        {
            PreviewMouseDown -= click;
            PreviewKeyDown -= key;
        }
    }
    Action<double> frame;
    static double Ease(double x)
    {
        x = Math.Max(0, Math.Min(1, x));
        return x * x * x * (10 + x * (-15 + 6 * x));
    }
    void CancelTurn()
    {
        if (tick != null)
            CompositionTarget.Rendering -= tick;
        tick = null;
        frame = null;
        if (tab != 0 || choosingPanel)
            lastGroup = -1;
    }
    static readonly int[] TurnDuration = { 0, 260, 560, 860 };

    // Integrate a smooth velocity ramp, then coast at constant angular speed.
    // Reversing the path produces exactly the same sequence of poses.
    static double TurnProgress(double time)
    {
        if (time <= 0 || time >= 1)
            return Math.Max(0, Math.Min(1, time));
        if (time > .5)
            return 1 - TurnProgress(1 - time);
        const double ramp = .26;
        double t = time / ramp;
        return (time < ramp ? ramp * t * t * t * (1 - .5 * t) : time - ramp * .5) / (1 - ramp);
    }

    // The right grip is revealed first, while the side buttons remain visible
    // until their mounting plate turns edge-on. Share the centre projection
    // over most of the turn to keep the wheel and grille in focus.
    static LinearGradientBrush Coverage()
    {
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (double offset in new[] { .298, .326, .348, .375, .41, .56, .64, .69, .728 })
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, offset));
        return mask;
    }
    static void Expose(LinearGradientBrush mask, double turn)
    {
        double center = Ramp(.12, .86, turn);
        double[] weights = {
            Ramp(.27, .64, turn),  Ramp(.41, .74, turn), Ramp(.63, .927, turn), Ramp(.43, .81, turn), center, center,
            Ramp(.045, .51, turn), Ramp(0, .33, turn),   Ramp(0, .11, turn)
        };
        for (int i = 0; i < weights.Length; i++)
            mask.GradientStops[i].Color = Color.FromArgb((byte)Math.Round(255 * weights[i]), 255, 255, 255);
    }
    void DrawRest(Canvas plate)
    {
        pressLayers.Clear();
        if (group == 0)
        {
            Put(plate, MouseImage(406, true), 88, 5);
            return;
        }
        var rest = new Rectangle { Width = 1000, Height = 1000, Fill = Texture(true), IsHitTestVisible = false };
        var origin = Overhead(0, 0);
        var mat = Matrix.Identity;
        mat.Scale(.534, .534);
        mat.Translate(origin.X, origin.Y);
        if (group == 2)
        {
            mat.RotateAt(12, 220, 207);
            mat.ScaleAt(1.56, 1.56, 220, 207);
            mat.Translate(-55, 137);
        }
        rest.RenderTransform = new MatrixTransform(mat);
        RenderOptions.SetBitmapScalingMode(rest, BitmapScalingMode.HighQuality);
        Put(plate, rest, 0, 0);
    }
    int previousSelection;
    static double ViewDistance(int view, double turn, double zoom)
    {
        return Math.Max(Math.Abs((view == 0 ? 0 : 1) - turn), Math.Abs((view == 2 ? 1 : 0) - zoom));
    }
    void PlaceMarkers(int view, Transform3D pose, Dictionary<int, Button> pins, Dictionary<int, Polyline> lines)
    {
        // Opacity follows the actual angle so reversing halfway cannot flash the labels.
        double visibility = 1 - Ramp(.012, .31, ViewDistance(view, yaw, zoomIn));
        foreach (int i in pins.Keys)
        {
            var pos = Anchor(P.SmallPanel && i < 3 ? SmallAnchors[i] : i, yaw, pose);
            Canvas.SetLeft(pins[i], pos.X - 11.5);
            Canvas.SetTop(pins[i], pos.Y - 11);
            pins[i].Opacity = visibility;
            pins[i].IsHitTestVisible = lines != null && visibility > .75;
            if (lines != null)
            {
                lines[i].Points[2] = new Point(Math.Min(310, pos.X - 15), pos.Y);
                lines[i].Points[3] = pos;
                lines[i].Opacity = visibility;
            }
        }
    }
    void Pose(Canvas plate, Dictionary<int, Button> pins, Dictionary<int, Polyline> lines)
    {
        double to = group == 0 ? 0 : 1, close = group == 2 ? 1 : 0, from = yaw, startZoom = zoomIn;
        double distance = ViewDistance(group, from, startZoom);
        int previous = lastGroup, oldSelection = previousSelection;
        lastGroup = group;
        previousSelection = selected;
        if (previous < 0 || distance <= .0001 || cfg.Rotation == 0 ||
            (!manualAnimation && (test || !SystemParameters.ClientAreaAnimation)))
        {
            yaw = to;
            zoomIn = close;
            PlaceMarkers(group, CameraPose(yaw, zoomIn), pins, lines);
            DrawRest(plate);
            return;
        }
        var layer = (Canvas)plate.Parent;
        var departing = new Dictionary<int, Button>();
        if (previous != group && ViewDistance(previous, from, startZoom) < .31)
        {
            int first = previous == 0 ? 0 : previous == 1 ? 9 : 16;
            int count = previous == 0 ? P.SideCount : previous == 1 ? 7 : 2;
            for (int i = first; i < first + count; i++)
            {
                var pin = ButtonPin(i, oldSelection == i);
                pin.IsHitTestVisible = pin.Focusable = false;
                departing[i] = Put(layer, pin, 0, 0);
            }
        }
        var emitter = from != to && P.Mode != 0 ? new TurnEmitter(LogoLight()) : null;
        var side = Texture(false, emitter);
        var top = Texture(true, emitter);
        var viewport = new Viewport3D { Width = 440, Height = 414, IsHitTestVisible = false,
                                        Camera = new OrthographicCamera(
                                            new Point3D(0, 0, 1000), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0),
                                            440) { NearPlaneDistance = 1, FarPlaneDistance = 2000 } };
        var mask = Coverage();
        var drawing = (DrawingGroup)top.Drawing;
        if (from < 1 || to < 1)
            drawing.OpacityMask = mask;
        var model = new Model3DGroup();
        model.Children.Add(new AmbientLight(Colors.White));
        var a = TurnMesh.Instance.Create(false);
        var b = TurnMesh.Instance.Create(true);
        var m1 = new GeometryModel3D(a, new DiffuseMaterial(side));
        var m2 = new GeometryModel3D(b, new DiffuseMaterial(top));
        m2.Transform = new TranslateTransform3D(0, 0, .03);
        model.Children.Add(m1);
        model.Children.Add(m2);
        if (emitter != null)
            model.Children.Add(emitter.Layer(b));
        viewport.Children.Add(new ModelVisual3D { Content = model });
        Put(plate, viewport, 0, 0);
        Point3DCollection cached = null;
        frame = progress =>
        {
            double u = from == to ? Ease(progress) : TurnProgress(progress);
            yaw = from + (to - from) * u;
            zoomIn = startZoom + (close - startZoom) * u;
            var transform = CameraPose(yaw, zoomIn);
            model.Transform = transform;
            Expose(mask, yaw);
            var xyz = from == to && cached != null ? cached : TurnMesh.Instance.Positions(yaw);
            cached = xyz;
            a.Positions = xyz;
            b.Positions = xyz;
            side.Opacity = 1 - Ramp(.73, .98, yaw);
            if (emitter != null)
                emitter.Rotate(yaw);
            PlaceMarkers(group, transform, pins, lines);
            if (departing.Count != 0)
            {
                PlaceMarkers(previous, transform, departing, null);
                if (ViewDistance(previous, yaw, zoomIn) >= .31 || progress >= 1)
                {
                    foreach (var pin in departing.Values)
                        layer.Children.Remove(pin);
                    departing.Clear();
                }
            }
            if (progress >= 1)
            {
                plate.Children.Remove(viewport);
                DrawRest(plate);
                CancelTurn();
            }
        };
        frame(0);
        if (manualAnimation)
            return;
        StartTurnClock(TurnDuration[cfg.Rotation] * Math.Max(.22, distance));
    }
    void StartTurnClock(double duration)
    {
        TimeSpan? start = null;
        tick = (s, e) =>
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (!start.HasValue)
                start = now;
            else if (frame != null)
                frame(Math.Min(1, (now - start.Value).TotalMilliseconds / duration));
        };
        CompositionTarget.Rendering += tick;
    }
}
