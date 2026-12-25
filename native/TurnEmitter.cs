using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

internal partial class Editor
{
    // The illuminated mark sits below the shell. As the camera turns, it
    // appears one honeycomb column further across. Project it through the
    // apertures on a separate pass, keeping the original lights at rest.
    sealed class TurnEmitter
    {
        readonly Brush light;
        readonly DrawingGroup sideMark = new DrawingGroup(), topMark = new DrawingGroup();
        readonly TranslateTransform offset = new TranslateTransform();
        readonly DrawingGroup moving = new DrawingGroup();
        internal TurnEmitter(Brush light) { this.light = light; }

        internal Brush ShellLight(bool top)
        {
            int size = top ? 1000 : 1600;
            var rect = new Rect(0, 0, size, size);
            var patch = new RectangleGeometry(top ? new Rect(513, 730, 86, 75) : new Rect(862, 1264, 120, 136));
            var outside = new GeometryGroup { FillRule = FillRule.EvenOdd };
            outside.Children.Add(new RectangleGeometry(rect));
            outside.Children.Add(patch);
            var mark = top ? topMark : sideMark;
            var field = new GeometryDrawing(light, null, new RectangleGeometry(rect));
            mark.ClipGeometry = patch;
            mark.Children.Add(field);
            var all = new DrawingGroup();
            all.Children.Add(new GeometryDrawing(light, null, outside));
            // Occlude the residual colour of the stationary LED inside its light mask.
            all.Children.Add(new GeometryDrawing(Brushes.Black, null, patch));
            all.Children.Add(mark);
            return new DrawingBrush(all) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = rect };
        }

        internal GeometryModel3D Layer(MeshGeometry3D mesh)
        {
            // Interior edges of the individual cells in the overhead UV map.
            var openings = Geometry.Parse(
                "M475,730 H490 L498,743 490,756 H475 L468,743 Z M546,728 H562 L571,741 563,754 H547 L539,741 Z " +
                "M510,747 H526 L535,760 527,773 H511 L503,760 Z M581,745 H597 L606,758 598,771 H582 L574,758 Z " +
                "M477,766 H493 L501,779 493,792 H477 L469,779 Z M548,765 H564 L572,778 564,791 H548 L540,778 Z " +
                "M513,784 H529 L537,797 529,810 H513 L505,797 Z M583,782 H599 L607,795 599,808 H583 L575,795 Z");
            var bars = Geometry.Parse("M0,0 L35,57 H29 L3,16 V51 H-3 V16 L-29,57 H-35 Z " +
                                      "M-7,30 V42 L-16,57 H-23 Z M7,30 V42 L16,57 H23 Z");
            var sign = new DrawingGroup { Transform = offset };
            sign.Children.Add(new GeometryDrawing(light, null, bars));
            moving.ClipGeometry = openings;
            moving.Children.Add(sign);
            var rect = new Rect(0, 0, 1000, 1000);
            var pass = new DrawingGroup();
            pass.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(rect)));
            pass.Children.Add(moving);
            var brush = new DrawingBrush(pass) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = rect };
            return new GeometryModel3D(mesh, new DiffuseMaterial(brush)) { Transform =
                                                                               new TranslateTransform3D(0, 0, .06) };
        }
        internal void Rotate(double yaw)
        {
            double travel = Ramp(.12, .88, yaw);
            offset.X = 483 + 72 * travel;
            offset.Y = 744 - 5 * travel;
            double visibility = Ramp(.04, .25, yaw) * (1 - Ramp(.75, .96, yaw));
            // Compensate for compositing the two translucent passes over black.
            moving.Opacity = visibility * (2 - visibility);
            sideMark.Opacity = topMark.Opacity = 1 - visibility * visibility;
        }
    }
}
