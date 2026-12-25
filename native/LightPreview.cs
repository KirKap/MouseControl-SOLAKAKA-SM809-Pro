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

    static BitmapSource shell, mask, topShell, topMask;
    static BitmapImage inside;
    static void GrilleInterior(DrawingContext dc)
    {
        if (inside == null)
        {
            using (var stream = typeof(Editor).Assembly.GetManifestResourceStream("inner.png"))
            {
                inside = new BitmapImage();
                inside.BeginInit();
                inside.DecodePixelWidth = 60;
                inside.CacheOption = BitmapCacheOption.OnLoad;
                inside.StreamSource = stream;
                inside.EndInit();
                inside.Freeze();
            }
        }
        // The housing is set back. Keep the centre open, with only the lip
        // and the edge of a support visible near the bottom of this cell.
        dc.PushClip(Geometry.Parse("M660,341 L677,341 L685,356 L677,371 L661,371 L653,356 Z"));
        dc.PushOpacityMask(Shade("#00000000", "#B8000000", 82));
        dc.DrawImage(inside, new Rect(642, 335, 51, 51));
        dc.Pop();
        dc.Pop();
    }
    static BitmapSource Shell
    {
        get {
            if (shell == null)
                MakeLayers();
            return shell;
        }
    }
    static BitmapSource Mask
    {
        get {
            if (mask == null)
                MakeLayers();
            return mask;
        }
    }
    // Retain the fine reflections on the polished edges of the top shell.
    static byte[] OverheadToneCurve()
    {
        var tone = new byte[256];
        for (int value = 0; value < tone.Length; value++)
        {
            double reflection = Math.Max(0, value - 220) / 35.0;
            double diffuse = value - .56 * Math.Max(0, value - 54);
            tone[value] = (byte)Math.Round(diffuse + 55 * reflection * reflection);
        }
        return tone;
    }

    static double Ramp(double start, double end, double value)
    {
        double t = Math.Min(1, Math.Max(0, (value - start) / (end - start)));
        return t * t * (3 - 2 * t);
    }

    // The overhead photo has a large reflection across the front buttons.
    // Match the side view at the nose, the wheel and the outside edge separately.
    // Coordinates are in the 1000-unit top texture used by the rotation mesh.
    static double ShellLight(double x, double y)
    {
        double front = Ramp(405, 430, x) * (1 - Ramp(490, 635, y));
        if (front == 0)
            return 1;
        double slope = Ramp(120, 505, y);
        double left = .43 + .53 * slope;
        double right = .19 + .52 * slope + (.09 + .15 * slope) * Ramp(580, 735, x);
        double surface = left + (right - left) * Ramp(420, 620, x);
        // Keep the silver DPI switches distinct from the matte plastic.
        double switches = Ramp(419, 442, y) * Ramp(513, 532, x) * (1 - Ramp(572, 590, x));
        return 1 - front * (1 - switches) * (1 - surface);
    }
    // In the top exposure the rear highlight sits on the left edge. Carry the
    // side view's softer reflection along the centre of the perforated shell.
    // Use the diffuse response so the open cells and LEDs stay dark underneath.
    static double RearLight(int x, int y, int value)
    {
        if (y < 485 || x < 370 || x > 716)
            return 0;
        double area =
            Ramp(370 + (y - 485) * .18, 431 + (y - 485) * .16, x) * (1 - Ramp(655, 716, x)) * Ramp(485, 660, y);
        double center = 538 + (y - 670) * .10;
        double reflection = 51 - 29 * Ramp(20, 154, Math.Abs(center - x));
        double heel = Ramp(829, 859, y);
        double response = Ramp(1.5, 12, value);
        return area * ((reflection - Math.Min(80, value) * .62) * response * (1 - heel) +
                       (reflection + 8 - Math.Min(80, value) * .67) * heel);
    }

    // Isolated bright pixels in the joint of the moulded right grip. Sample
    // either shoulder of the joint, keeping the original edge alpha.
    static void CleanGripJoint(byte[] pixels, int stride)
    {
        int[] rows = { 516, 545, 581, 625, 668, 691, 714, 737, 747, 756, 764, 767 };
        int[] seam = { 721, 717, 712, 705, 700, 699, 701, 705, 710, 717, 727, 727 };
        for (int j = 1; j < rows.Length; j++)
            for (int y = rows[j - 1]; y < rows[j]; y++)
            {
                double t = (y - rows[j - 1]) / (double)(rows[j] - rows[j - 1]);
                double center = seam[j - 1] + t * (seam[j] - seam[j - 1]);
                int mid = (int)Math.Round(center);
                int i = y * stride + mid * 4;
                double blend = Ramp(516, 543, y);
                for (int channel = 0; channel < 3; channel++, i++)
                {
                    int baseTone = Math.Min(pixels[i - 20], pixels[i + 20]);
                    for (int k = -4; k <= 4; k++)
                    {
                        double mix = Ramp(0, 5, Math.Abs(mid + k - center));
                        // At the tip the right sample falls outside the silhouette.
                        double joint = baseTone + (pixels[i + 20 * Math.Sign(k)] - baseTone) * mix *
                                                      (k > 0 ? 1 - Ramp(745, 758, y) : 1);
                        pixels[i + 4 * k] = (byte)Math.Round(pixels[i + 4 * k] * (1 - blend) + joint * blend);
                    }
                }
            }
    }
    // Build the LED mask from the original, before applying material lighting.
    static void MakeLayers(bool overhead = false)
    {
        var src = new FormatConvertedBitmap(Photo(overhead), PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight;
        var body = new byte[w * h * 4];
        var leds = new byte[body.Length];
        var tone = overhead ? OverheadToneCurve() : null;
        src.CopyPixels(body, w * 4, 0);
        for (int i = 0; i < body.Length; i += 4)
        {
            int b = body[i], g = body[i + 1], r = body[i + 2];
            int emission = g - Math.Max(r, b);
            if (emission > 5)
            {
                int floor = (r + b) / 2;
                body[i + 1] = (byte)floor;
                // A single reflected rectangle in the grille next to the wheel
                // is not a light source. Suppress it before any RGB tinting.
                int dx = Math.Abs(i / 4 % w - 669), dy = Math.Abs(i / 4 / w - 356);
                if (overhead && dy <= 18 && dx + dy * .56 <= 20)
                    body[i] = body[i + 1] = body[i + 2] = (byte)Math.Min(10, floor);
                else
                    leds[i + 3] = (byte)Math.Min(255, Math.Round(body[i + 3] * (double)(g - floor) / (255 - floor)));
            }
            if (overhead && body[i + 3] != 0)
            {
                int pixel = i / 4;
                double light = ShellLight(pixel % w, pixel / w);
                double reflection = RearLight(pixel % w, pixel / w, Math.Min(r, b));
                for (int c = i; c < i + 3; c++)
                    body[c] = (byte)Math.Min(255, Math.Max(0, tone[body[c]] * light + reflection + .5));
            }
        }
        if (overhead && w == 1000 && h == 1000)
        {
            CleanGripJoint(body, w * 4);
            // Narrow reflected light under the lip. The source is the same
            // live LED brush as the wheel, including when lighting is off.
            for (int x = 666; x < 682; x++)
                for (int y = 357; y <= 362; y++)
                {
                    double lip = 360 - .07 * (x - 666);
                    double intensity = Ramp(666, 672, x) * (1 - Ramp(678, 682, x));
                    leds[(y * w + x) * 4 + 3] = (byte)(144 * intensity * (1 - Ramp(.3, 1.65, Math.Abs(y - lip))));
                }
        }
        var baseLayer = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, body, w * 4);
        var litLayer = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, leds, w * 4);
        baseLayer.Freeze();
        litLayer.Freeze();
        if (overhead)
        {
            topShell = baseLayer;
            topMask = litLayer;
            return;
        }
        shell = baseLayer;
        mask = litLayer;
    }
    Brush LogoLight()
    {
        var b = new SolidColorBrush(Hex("#37DCC3"));
        if (!test && SystemParameters.ClientAreaAnimation && P.Mode != 0)
        {
            var cycle = new System.Windows.Media.Animation.ColorAnimationUsingKeyFrames {
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            };
            int i = 0;
            foreach (string color in new[]{"#37DCC3","#337AFF","#A04AFF","#FF2048","#FFAE21","#54FF57","#37DCC3"})
                cycle.KeyFrames.Add(new System.Windows.Media.Animation.LinearColorKeyFrame(Hex(color),
                    System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.7*i++))));
            b.BeginAnimation(SolidColorBrush.ColorProperty,cycle);
        }
        return b;
    }
    Brush ZoneLight(bool top, Brush logo)
    {
        if (P.Mode == 0) return clear;
        int size = top ? 1000 : 1600;
        var rect = new Rect(0,0,size,size);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRectangle(logo,null,rect);
            var live = device;
            int stage = live != null && live.Ready && live.Full == P.Full && live.Level > 0 && live.Level <= P.Colors.Length
                ? live.Level - 1 : P.Level;
            var color = Hex(P.Colors[stage]);
            var wheel = new SolidColorBrush(color);
            var indicator = new SolidColorBrush(color);
            bool full = live != null && live.Ready && live.BatteryPercent == 100;
            if (!test && SystemParameters.ClientAreaAnimation)
            {
                var pulse = new System.Windows.Media.Animation.DoubleAnimation(1,0,TimeSpan.FromSeconds(1.5)) {
                    AutoReverse=true, RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever
                }.CreateClock();
                wheel.ApplyAnimationClock(Brush.OpacityProperty,pulse);
                if (!full) indicator.ApplyAnimationClock(Brush.OpacityProperty,pulse);
            }
            // The logo spans the full texture. Isolate both DPI lights before varying opacity.
            var rim = top ? new Rect(493,195,113,186) : new Rect(875,340,183,294);
            var lamp = top ? new Rect(518,399,70,43) : new Rect(982,660,90,50);
            dc.DrawRectangle(Brushes.Black,null,rim);
            dc.DrawRectangle(new SolidColorBrush(color) { Opacity=.35 },null,rim);
            dc.DrawRectangle(wheel,null,rim);
            dc.DrawRectangle(Brushes.Black,null,lamp);
            dc.DrawRectangle(indicator,null,lamp);
            if (!top) dc.DrawGeometry(Illumination(),null,Geometry.Parse(PlatePath));
        }
        return new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=rect,Stretch=Stretch.Fill};
    }
    Brush Illumination()
    {
        if (P.Mode == 0)
            return clear;
        if (P.Mode == 15)
            return B(P.RGB);
        if (P.Mode >= 8)
            return B(new[] { "#FF1821", "#13FF32", "#166BFF" }[P.Mode - 8]);
        string[] hues = { "#2BFF97", "#2CD5FF", "#515BFF", "#EB40FF", "#FF244F", "#FFBC30", "#5CFF3B" };
        var brush = new LinearGradientBrush { StartPoint = new Point(0, .2), EndPoint = new Point(.78, .93) };
        for (int j = 0; j < 4; j++)
        {
            int offset = (P.Mode + j * (P.Mode == 5 || P.Mode == 4 ? 0 : 1)) % 7;
            var stop = new GradientStop(Hex(hues[offset]), j / 3.0);
            brush.GradientStops.Add(stop);
            if (!test && SystemParameters.ClientAreaAnimation)
            {
                var anim = new System.Windows.Media.Animation.ColorAnimationUsingKeyFrames {
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                for (int n = 0; n <= 7; n++)
                {
                    var time = TimeSpan.FromSeconds(n * (P.Mode == 6 ? .4 : P.Mode == 4 ? .8 : 1.65));
                    Color col = Hex(hues[(offset + n) % 7]);
                    if (P.Mode == 4 || P.Mode == 6)
                        anim.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteColorKeyFrame(col, time));
                    else
                        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearColorKeyFrame(col, time));
                }
                stop.BeginAnimation(GradientStop.ColorProperty, anim);
            }
        }
        if (!test && SystemParameters.ClientAreaAnimation &&
            (P.Mode == 5 || P.Mode == 1 || P.Mode == 6 || P.Mode == 4))
        {
            var pulse = new System.Windows.Media.Animation.DoubleAnimation(1, .08,
                                                                           TimeSpan.FromSeconds(P.Mode == 5   ? 1.7
                                                                                                : P.Mode == 1 ? .55
                                                                                                              : .2));
            pulse.RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever;
            pulse.AutoReverse = true;
            brush.BeginAnimation(Brush.OpacityProperty, pulse);
        }
        return brush;
    }
}
