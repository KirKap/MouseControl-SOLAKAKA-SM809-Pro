using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

internal partial class Editor
{
    // Shared joint in the 1000×1000 overhead coordinate system. Both installed
    // and detached views use the same drawings, independent of the LED layer.
    const string GripJoint = "M720,228 C731,346 730,465 716,548 C707,608 690,685 706,738 Q711,757 728,764 ";
    const string NarrowEdge = "Q762,660 766,518 C771,355 758,292 720,228 Z";
    const string ShelfEdge = "C793,610 811,459 811,375 C811,305 749,280 720,228 Z";

    static DrawingGroup narrowPanel, narrowShell, shelfShell;
    static DrawingGroup NarrowPanel()
    {
        if (narrowPanel != null)
            return narrowPanel;
        var plate = new DrawingGroup();
        var outline = Geometry.Parse(GripJoint + NarrowEdge);
        using (var g = plate.Open())
        {
            g.PushClip(outline);
            var body = new LinearGradientBrush { StartPoint = new Point(0, .44), EndPoint = new Point(1, .55) };
            body.GradientStops.Add(new GradientStop(Hex("#0E0F10"), 0));
            body.GradientStops.Add(new GradientStop(Hex("#39393B"), .42));
            body.GradientStops.Add(new GradientStop(Hex("#68686A"), .80));
            body.GradientStops.Add(new GradientStop(Hex("#1D1D1F"), 1));
            var bounds = outline.Bounds;
            g.DrawRectangle(body, null, bounds);
            for (int i = 0; i < 9; i++)
            {
                double span = 35 + i * 4.5;
                g.PushTransform(new TranslateTransform(768 - i * i * .24, 402 + i * 34));
                g.PushTransform(new ScaleTransform(span / 70, .75 + i * .055));
                var groove = new LinearGradientBrush(Hex("#00000000"), Hex("#BC000000"), new Point(.25, .05),
                                                     new Point(.9, 1));
                g.DrawGeometry(groove, null, Geometry.Parse("M-70,-21 Q-34,0 4,-7 L4,5 Q-41,4 -70,-21 Z"));
                g.DrawGeometry(Shade("#46FFFFFF", "#00FFFFFF", 66), null,
                               Geometry.Parse("M-70,-21 Q-41,4 4,5 L4,23 Q-45,12 -70,-21 Z"));
                g.Pop();
                g.Pop();
            }
            g.DrawRectangle(Shade("#00000000", "#AB010204", 90), null, bounds);
            g.DrawGeometry(null, new Pen(Shade("#707172", "#111213", 90), 3.5), outline);
            g.DrawGeometry(null, new Pen(B("#101012"), 5), Geometry.Parse(GripJoint));
            g.Pop();
        }
        plate.Freeze();
        narrowPanel = plate;
        return plate;
    }
    static DrawingGroup RightGripShell(bool narrow)
    {
        var cached = narrow ? narrowShell : shelfShell;
        if (cached != null)
            return cached;
        var result = new DrawingGroup();
        using (var g = result.Open())
        {
            if (narrow)
                g.PushClip(Geometry.Parse(GripJoint + "L1000,764 V1000 H0 V0 H720 Z"));
            g.DrawImage(topShell, new Rect(0, 0, 1000, 1000));
            GrilleInterior(g);
            if (narrow)
            {
                g.Pop();
                g.DrawDrawing(NarrowPanel());
            }
        }
        result.Freeze();
        if (narrow)
            narrowShell = result;
        else
            shelfShell = result;
        return result;
    }
    Button GripChoice(bool narrow)
    {
        if (topShell == null)
            MakeLayers(true);
        var preview = new DrawingGroup { Transform = new RotateTransform(-90) };
        using (var g = preview.Open())
        {
            Geometry edge = Geometry.Parse(GripJoint + (narrow ? NarrowEdge : ShelfEdge));
            g.PushClip(edge);
            g.DrawDrawing(RightGripShell(narrow));
            g.Pop();
            g.DrawGeometry(null, new Pen(B("#74777C"), 3), edge);
        }
        var pic =
            new Image { Source = new DrawingImage(preview), Width = 110, Height = 35, Stretch = Stretch.Uniform };
        bool current = narrow == cfg.SlimRight;
        var title = narrow ? L.Pick("Рельефная", "Slim grip") : L.Pick("С упором", "Finger rest");
        var button = Btn(Row(pic, Gap(Text(title, 14, current ? signal : ink, true), 12),
                             Gap(Icon("\uE73E", current ? signal : clear, 13), 9)),
                         () =>
                         {
                             if (cfg.SlimRight == narrow)
                                 return;
                             cfg.SlimRight = narrow;
                             Update();
                         },
                         current ? "sel" : "edge", 56);
        button.BorderBrush = current ? signal : line;
        button.BorderThickness = new Thickness(1);
        button.Padding = new Thickness(3);
        button.ToolTip = L.Pick("Меняет только вид мыши сверху и при прокрутке.",
                                "Changes only the top and scroll views of the mouse.");
        AutomationProperties.SetName(button, title + (current ? L.Pick(", выбрана", ", selected") : ""));
        return button;
    }
    FrameworkElement GripSelector()
    {
        var options = new UniformGrid { Rows = 1 };
        options.Children.Add(Gap(GripChoice(false), 0, 0, 5));
        options.Children.Add(Gap(GripChoice(true), 5));
        return options;
    }
}
