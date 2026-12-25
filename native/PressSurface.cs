using System;
using System.Windows;
using System.Windows.Media;

internal partial class Editor
{
    // Draw in the same two texture coordinate systems as the turn mesh. The
    // moving cap samples the original illuminated shell, with its original
    // light mask, so unrelated parts of the body never move or change colour.
    sealed class PressSurface
    {
        static Geometry[] Shapes(params string[] paths)
        {
            var result = new Geometry[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                result[i] = Geometry.Parse(paths[i]);
                result[i].Freeze();
            }
            return result;
        }
        static readonly Geometry[] sideKeys = Shapes(
            "M518,722 Q520,707 604,624 Q622,608 631,633 L648,691 Q652,712 552,810 Q533,828 529,803Z",
            "M535,871 Q535,854 578,825 Q586,819 589,838 L604,927 Q607,946 568,977 Q548,990 537,947Z",
            "M598,810 Q599,793 628,761 L633,760 652,842 Q657,861 621,906 L600,874Z",
            "M649,749 Q658,696 692,711 Q706,722 725,842 Q729,862 681,896 Q669,882 649,749Z",
            "M556,1043 Q556,1018 607,976 L614,979 637,1074 Q641,1098 597,1146 Q581,1159 574,1137Z",
            "M616,974 L652,898 Q660,884 664,905 L678,978 Q683,995 654,1054Z",
            "M594,1198 Q595,1180 646,1128 L654,1135 694,1244 Q686,1290 665,1305 Q622,1306 610,1268Z",
            "M662,1092 L686,1033 715,1127 705,1213 693,1205 669,1161Z",
            "M686,947 Q690,890 729,898 Q740,901 762,1038 Q770,1060 723,1098 Q709,1085 686,947Z",
            "M653,337 Q657,302 689,276 L699,279 746,451 681,451Z",
            "M683,462 L747,461 775,562 Q778,599 724,621Z",
            "M703,274 Q800,239 903,237 L936,345 Q878,346 897,408 L1004,837 770,842 727,629 Q789,607 783,558Z",
            "M911,237 Q1033,225 1075,269 Q1115,301 1152,445 Q1214,666 1219,822 L1106,831 1019,403 Q1006,348 945,346Z",
            "M906,391 Q918,351 978,377 Q1012,392 1034,498 L1040,586 Q1032,612 964,599Z",
            "M1012,729 Q1059,714 1067,737 L1082,819 1026,826Z",
            "M1030,852 L1085,848 1093,930 Q1091,955 1049,950Z");
        static readonly Geometry[] topKeys = Shapes(
            "M336,375 L346,369 346,404 338,401Z",
            "M334,471 L347,466 346,500 335,501Z",
            "M335,432 L348,423 346,456 335,462Z",
            "M339,427 L354,419 353,501 344,511 334,500Z",
            "M335,572 L348,567 351,606 337,601Z",
            "M334,529 L346,526 347,558 334,563Z",
            "M373,704 L391,718 397,741 377,728Z",
            "M344,613 L357,625 365,652 353,640Z",
            "M335,536 L351,526 354,612 346,622 335,607Z",
            "M378,270 Q378,205 408,181 L407,277 396,271Z",
            "M378,290 L405,283 401,341 373,365Z",
            "M417,169 Q484,152 559,147 L557,214 Q516,214 516,249 L510,501 368,500 373,378 Q408,362 409,342Z",
            "M565,148 Q654,140 680,157 Q715,173 718,223 Q731,368 721,491 L596,498 601,238 Q598,214 563,214Z",
            "M529,244 Q532,228 557,228 Q587,227 590,240 L585,357 Q584,370 554,368 Q526,369 526,357Z",
            "M531,447 Q531,436 544,436 L571,436 Q579,437 576,490 L530,494Z",
            "M529,511 L575,511 574,557 Q573,569 532,564Z");

        internal readonly DrawingGroup Drawing = new DrawingGroup();
        readonly DrawingGroup original, effects = new DrawingGroup();
        readonly bool top, small;
        readonly Color tint;
        readonly double unit;

        internal PressSurface(DrawingGroup shell, bool overhead, bool compact, Color accent)
        {
            original = shell;
            top = overhead;
            small = compact;
            unit = top ? 1 : 1.76;
            tint = Luma(accent) < .22 ? Mix(accent, Colors.White, .43) : accent;
            Drawing.Children.Add(original);
            Drawing.Children.Add(effects);
        }
        Brush Glow(double opacity)
        {
            return new SolidColorBrush(Color.FromArgb((byte)(255 * opacity), tint.R, tint.G, tint.B));
        }
        internal void Draw(ButtonMotion state)
        {
            using (var dc = effects.Open())
            {
                var shapes = top ? topKeys : sideKeys;
                for (int key = 0; key < 16; key++)
                {
                    double depth = state.Depth[key];
                    if (depth <= 0 || (small && key >= 3 && key < 9)) continue;
                    int i = small && key < 3 ? SmallAnchors[key] : key;
                    Geometry shape = shapes[i];
                    Rect r = shape.Bounds;
                    bool main = i == 11 || i == 12;
                    bool thumb = i < 9;
                    // The front travels farther than the back of the hinged
                    // primary keys. Thumb switches retract towards the chassis.
                    var transform = Matrix.Identity;
                    double travel = depth * unit;
                    if (main)
                        transform.ScaleAt(1, 1 - .019 * depth, r.Left, r.Bottom);
                    else
                        transform.ScaleAt(1 - .038 * depth, 1 - .045 * depth, r.Left + r.Width / 2, r.Top + r.Height / 2);
                    transform.Translate(thumb ? 2.8 * travel : top ? 0 : -1.1 * travel,
                                        (main ? .6 : thumb ? 1 : 2.4) * travel);
                    dc.PushClip(shape);
                    dc.DrawRectangle(Brushes.Black, null, r);
                    dc.PushTransform(new MatrixTransform(transform));
                    dc.PushClip(shape);
                    dc.DrawDrawing(original);
                    var shine = new LinearGradientBrush(Color.FromArgb(main ? (byte)84 : (byte)138, tint.R, tint.G, tint.B),
                        Color.FromArgb(11, tint.R, tint.G, tint.B), new Point(0,0), new Point(.18,1));
                    if (main) shine.GradientStops.Add(new GradientStop(Color.FromArgb(26, tint.R, tint.G, tint.B), .46));
                    dc.PushOpacity(depth);
                    dc.DrawRectangle(shine, null, r);
                    dc.DrawGeometry(null, new Pen(Glow(.94), (main ? 4.4 : 5.5) * unit) { LineJoin = PenLineJoin.Round }, shape);
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                }
                if (state.WheelLight > 0)
                    DrawTread(dc, state.Angle, state.WheelLight, state.Depth[13]);
            }
        }

        // Project evenly spaced ribs on the visible half of the cylinder.
        // Foreshortening at the ends and the camber in side view follow the tyre.
        Point Tire(double theta, double across)
        {
            double v = Math.Sin(theta), z = Math.Cos(theta);
            if (top)
                return new Point(557 - 2.6 * v + across * (17 + 3 * z), 298 + 68 * v + across * .5);
            double left = 944 + 25 * v + 21 * z, right = 992 + 24 * v + 36 * z;
            return new Point((left + right + across * (right - left)) / 2, 486 + 113 * v - 3 * across);
        }
        void DrawTread(DrawingContext dc, double angle, double amount, double depth)
        {
            dc.PushClip((top ? topKeys : sideKeys)[13]);
            dc.PushTransform(new TranslateTransform(top ? 0 : -depth * unit, 2.4 * depth * unit));
            dc.PushOpacity(amount);
            const double step = Math.PI / 35;
            var rubber = new Pen(B("#0C1012"), unit * 6);
            var rib = new Pen(B("#475157"), unit * 1.6);
            var trace = new Pen(Glow(.95), unit * 3.7);
            var edge = new Pen(Glow(.45), unit * 1.65);
            // Leave both illuminated side rails exposed.
            for (int i = -49; i <= 49; i++)
            {
                double a = i * step + angle % (step * 14);
                if (Math.Abs(a) > Math.PI / 2) continue;
                dc.DrawLine(rubber, Tire(a, -.95), Tire(a, .95));
            }
            for (int i = -49; i <= 49; i++)
            {
                double a = i * step + angle % (step * 14);
                if (Math.Abs(a) > Math.PI / 2) continue;
                var line = i % 14 == 0 ? trace : (i + 1) % 14 == 0 ? edge : rib;
                dc.DrawLine(line, Tire(a, -.91), Tire(a, .91));
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
    }
}
