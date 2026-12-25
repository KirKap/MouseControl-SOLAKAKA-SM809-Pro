using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

internal partial class Editor
{
    // The three visible switches occupy these positions on the product drawing.
    // Their positions on screen do not depend on the profile's HID mapping.
    static readonly int[] SmallAnchors = { 0, 3, 8 };
    static readonly string[] SmallNames = { "Вертикальная", "Передняя", "Задняя" };
    const string PlatePath = "M 597,610 Q 630,567 653,604 C 723,718 771,924 794,1037 " +
                             "Q 798,1067 773,1080 Q 826,1366 666,1499 L 628,1530 L 308,1468 " +
                             "L 308,630 L 587,577 Z";

    static LinearGradientBrush Shade(string start, string end, double angle = 0)
    {
        return new LinearGradientBrush(Hex(start), Hex(end), angle);
    }
    static DrawingGroup compactSurface;
    static DrawingGroup CompactSurface()
    {
        if (compactSurface != null)
            return compactSurface;
        var layer = new DrawingGroup();
        var grip = Geometry.Parse(
            "F0 " + PlatePath +
            " M 516,714 Q 603,603 625,614 Q 644,620 650,691 Q 655,713 552,815 Q 529,838 525,808 Z" +
            " M 648,744 Q 660,692 694,705 Q 706,717 730,845 Q 733,864 680,901 Q 666,894 648,744 Z" +
            " M 687,943 Q 694,885 731,894 Q 743,900 767,1040 Q 771,1066 722,1104 Q 707,1106 687,943 Z");
        using (var dc = layer.Open())
        {
            // Both panels use the same moulded rest, grooves, rim and reflection
            // from the main surface. Only the six unused switch wells need an insert.
            var insert = new Rect(478, 716, 294, 660);
            var falloff = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            falloff.GradientStops.Add(new GradientStop(Hex("#828282"), 0));
            falloff.GradientStops.Add(new GradientStop(Hex("#777777"), .14));
            falloff.GradientStops.Add(new GradientStop(Hex("#434345"), .46));
            falloff.GradientStops.Add(new GradientStop(Hex("#151517"), .83));
            falloff.GradientStops.Add(new GradientStop(Hex("#0B0B0D"), 1));
            var sideBlend = new LinearGradientBrush(Colors.Transparent, Colors.Black, new Point(493, 865),
                                                    new Point(522, 860)) { MappingMode = BrushMappingMode.Absolute };
            var ends = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            ends.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            ends.GradientStops.Add(new GradientStop(Colors.Black, .054));
            ends.GradientStops.Add(new GradientStop(Colors.Black, .91));
            ends.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            var edge = new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(.86, 0), new Point(1, 0));
            dc.PushClip(grip);
            dc.PushOpacityMask(sideBlend);
            dc.PushOpacityMask(ends);
            dc.PushOpacityMask(edge);
            dc.DrawRectangle(falloff, null, insert);
            dc.DrawRectangle(Shade("#00000000", "#42000000", 90), null, insert);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.Pop();
            // The small plate has plain keys without the large plate's numbered legends.
            dc.DrawGeometry(Shade("#343537", "#141416", 15), null,
                            Geometry.Parse("M556,676 L600,632 L628,688 L585,728Z"));
            for (int i = 0; i < 5; i++)
                dc.DrawLine(new Pen(B("#141415"), 3), new Point(560 + i * 9, 673 - i * 9),
                            new Point(584 + i * 9, 723 - i * 9));
            dc.DrawGeometry(
                Shade("#191A1C", "#070709", 15), null,
                Geometry.Parse("M643,753 L658,727 L675,807 L657,821 Z M683,942 L697,916 L713,995 L695,1008 Z"));
        }
        layer.Freeze();
        return compactSurface = layer;
    }
    DrawingGroup SideDrawing(bool small, Brush illumination = null)
    {
        var rect = new Rect(0, 0, 1600, 1600);
        var body = new DrawingGroup();
        body.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(rect)));
        var parts = new DrawingGroup { ClipGeometry = Silhouette() };
        parts.Children.Add(new ImageDrawing(Shell, rect));
        var lighting = new DrawingGroup { OpacityMask = new ImageBrush(Mask) };
        lighting.Children.Add(new GeometryDrawing(illumination ?? ZoneLight(false,LogoLight()), null, new RectangleGeometry(rect)));
        parts.Children.Add(lighting);
        if (small)
            parts.Children.Add(CompactSurface());
        body.Children.Add(parts);
        return body;
    }

    // Reference points for the light pipes and the separate actuator wells.
    // The front well is beside its window, the remaining eight are below.
    static readonly int[,] Sockets = { { 639, 778, 666, 764 },   { 624, 952, 628, 994 },   { 672, 858, 676, 904 },
                                       { 720, 818, 725, 860 },   { 649, 1098, 653, 1137 }, { 702, 984, 705, 1028 },
                                       { 673, 1230, 676, 1269 }, { 740, 1104, 743, 1143 }, { 762, 970, 759, 1013 } };

    static void SwitchBed(DrawingContext dc, Brush illumination)
    {
        var pipes = new GeometryGroup();
        for (int i = 0; i < 9; i++)
        {
            var recess = new RectangleGeometry(new Rect(Sockets[i, 2] - 12, Sockets[i, 3] - 19, 24, 38), 6, 6);
            var lens = new RectangleGeometry(new Rect(Sockets[i, 0] - 10, Sockets[i, 1] - 16, 20, 32), 3, 3);
            // Match the rake of the switches to the slope of the deck.
            var tilt = new Matrix(1, -.26, .106, 1, 0, 0);
            foreach (var g in new[] { recess, lens })
            {
                var c = g.Rect;
                double x = c.Left + c.Width / 2, y = c.Top + c.Height / 2;
                tilt.OffsetX = -.106 * y;
                tilt.OffsetY = .26 * x;
                g.Transform = new MatrixTransform(tilt);
            }
            dc.DrawGeometry(Shade("#040406", "#111114", 58), new Pen(Shade("#242427", "#77777A", 70), 1.6), recess);
            dc.DrawGeometry(B("#202124"), new Pen(Shade("#2B2C2E", "#777779", 90), 2), lens);
            pipes.Children.Add(lens);
        }
        // Sample the very same full-size light brush as the wheel. This keeps
        // gradients and animated effects in phase and leaves mechanical wells black.
        dc.PushOpacity(.08);
        dc.DrawGeometry(null, new Pen(illumination, 7), pipes);
        dc.Pop();
        dc.PushClip(pipes);
        dc.PushOpacity(.8);
        dc.DrawRectangle(illumination, null, new Rect(0, 0, 1600, 1600));
        dc.Pop();
        foreach (Geometry pipe in pipes.Children)
        {
            var shine = Shade("#4B000000", "#0C000000", 25);
            shine.GradientStops.Add(new GradientStop(Hex("#19FFFFFF"), .38));
            dc.DrawGeometry(shine, null, pipe);
        }
        dc.Pop();
    }

    DrawingGroup OpenChassis()
    {
        var light = Illumination();
        var shell = SideDrawing(false);
        shell.ClipGeometry =
            Geometry.Combine(Silhouette(), Geometry.Parse(PlatePath), GeometryCombineMode.Exclude, null);
        var body = new DrawingGroup();
        using (var dc = body.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 1600, 1600));
            // Outer moulding, recess, and the recessed lower attachment ledge.
            dc.DrawGeometry(Shade("#4F5053", "#18191B", 22), null,
                            Geometry.Parse("M597,610 L598,570 L646,582 L650,667 L565,695 Z"));
            var rim = Geometry.Parse("M630,583 C566,639 534,775 471,876 Q470,1160 570,1432 Q585,1478 666,1499 Q800,1393 812,1122 L821,1000 L704,588 Z");
            var plastic = Shade("#202124", "#070709", 16);
            plastic.GradientStops.Add(new GradientStop(Hex("#4A4B4D"), .26));
            plastic.GradientStops.Add(new GradientStop(Hex("#191A1E"), .6));
            dc.DrawGeometry(plastic, new Pen(B("#121215"), 4), rim);
            dc.DrawGeometry(Shade("#616164", "#17181A", 60), null,
                            Geometry.Parse("M475,879 C542,764 568,639 632,584 L650,608 L501,925 Z"));
            dc.DrawGeometry(Shade("#5A5A5D", "#25262A", 45), null,
                            Geometry.Parse("M566,1392 L690,1352 L666,1493 Q611,1480 575,1431 Z"));
            dc.DrawGeometry(Shade("#777779", "#323336", 48), null,
                            Geometry.Parse("M579,1433 L659,1410 L666,1492 Q610,1474 579,1433 Z"));
            dc.DrawGeometry(Shade("#111216", "#37383D", 145), null,
                            Geometry.Parse("M656,1372 L711,1348 L681,1470 L667,1491 Z"));
            var cavity = Geometry.Parse("M494,912 Q562,769 642,606 Q684,636 701,694 Q749,791 790,1027 Q797,1062 770,1075 L768,1135 Q744,1235 689,1355 L597,1388 Q581,1394 577,1376 Q506,1162 494,912 Z");
            dc.DrawGeometry(Shade("#18181B", "#020204", 16), new Pen(Shade("#77777A", "#121316", 12), 6), cavity);
            dc.PushClip(cavity);
            // Deep side wall, inset grey contact carrier, upper shelf and alignment lugs.
            var carrier = Geometry.Parse("M606,672 Q681,603 747,800 L820,1026 L784,1156 L690,1360 L606,1383 Q553,1117 541,942 L561,849 L593,829 Z");
            var face = new LinearGradientBrush(Hex("#060608"), Hex("#626367"), new Point(.08, 0), new Point(1, .09));
            face.GradientStops.Add(new GradientStop(Hex("#1B1C20"), .088));
            face.GradientStops.Add(new GradientStop(Hex("#555558"), .26));
            face.GradientStops.Add(new GradientStop(Hex("#5A5A5E"), .72));
            dc.DrawGeometry(face, null, carrier);
            dc.DrawGeometry(
                new LinearGradientBrush(Hex("#D5000000"), Hex("#00000000"), new Point(0, 0), new Point(.16, .34)),
                null, carrier);
            dc.DrawGeometry(Shade("#050509", "#242429", 10), new Pen(B("#0B0C0E"), 4),
                            Geometry.Parse("M499,901 L554,772 L600,846 L654,850 L602,914 L548,921 Z"));
            dc.DrawGeometry(Shade("#77777A", "#17181A", 48), null,
                            Geometry.Parse("M549,767 L598,834 L658,841 L652,847 L595,842 L552,781 Z"));
            dc.DrawGeometry(Shade("#A2A2A4", "#0A0B0E", 5), null,
                            Geometry.Parse("M530,825 L542,831 L557,920 L547,923 Z"));
            dc.DrawGeometry(B("#101013"), null, Geometry.Parse("M677,710 L689,718 L701,750 L678,743 Z"));
            SwitchBed(dc, light);
            foreach (var c in new[] { new Point(661, 688), new Point(722, 1214), new Point(563, 943),
                                      new Point(573, 1078), new Point(580, 1124), new Point(597, 1305) })
            {
                dc.DrawEllipse(B("#19191C"), new Pen(Shade("#09090B", "#808082", 60), 1.6), c, 4.6, 7.4);
            }
            dc.DrawGeometry(Shade("#2B2C30", "#060609", 82), null,
                            Geometry.Parse("M620,1314 L649,1310 Q678,1327 654,1350 L623,1356 Z"));
            dc.DrawEllipse(B("#07080A"), new Pen(Shade("#67686A", "#111216", 32), 4), new Point(622, 1335), 13, 21);
            dc.Pop();
            dc.DrawGeometry(null, new Pen(Shade("#1D1E20", "#090A0D", 70), 4), cavity);
            dc.DrawDrawing(shell);
        }
        return body;
    }

    // Orthographic 3D shell. Its projection is identical to the assembled mouse
    // when docked. Curvature and a short return at the rim give it depth in flight.
    Model3DGroup RemovablePart(bool small)
    {
        var surface = SideDrawing(small);
        surface.ClipGeometry = Geometry.Parse(PlatePath);
        var brush = new DrawingBrush(surface) { ViewboxUnits = BrushMappingMode.Absolute,
                                                Viewbox = new Rect(340, 570, 476, 940), Stretch = Stretch.Fill };
        var mesh = new MeshGeometry3D();
        const int nx = 24, ny = 24;
        for (int y = 0; y <= ny; y++)
            for (int x = 0; x <= nx; x++)
            {
                double u = (double)x / nx, v = (double)y / ny;
                double depth = 120 * (1 - u) + 78 * Math.Cos((v - .45) * Math.PI) + 30 * Math.Sin(u * Math.PI);
                mesh.Positions.Add(new Point3D(340 + 476 * u - 575, 1040 - 570 - 940 * v, depth));
                mesh.TextureCoordinates.Add(new Point(u, v));
                if (x > 0 && y > 0)
                {
                    int p = y * (nx + 1) + x;
                    foreach (int n in new[] { p - nx - 2, p - 1, p, p - nx - 2, p, p - nx - 1 })
                        mesh.TriangleIndices.Add(n);
                }
            }
        mesh.Freeze();
        var part = new Model3DGroup();
        var backing = new DrawingBrush(new GeometryDrawing(
            B("#151619"), null,
            Geometry.Combine(Geometry.Parse(PlatePath), Silhouette(), GeometryCombineMode.Intersect, null))) {
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = brush.Viewbox, Stretch = Stretch.Fill
        };
        for (int i = 3; i > 0; i--)
            part.Children.Add(new GeometryModel3D(
                mesh, new DiffuseMaterial(backing)) { Transform = new TranslateTransform3D(i * 5, i * 1.5, -i * 9) });
        part.Children.Add(new GeometryModel3D(mesh, new DiffuseMaterial(brush)));
        return part;
    }
}
