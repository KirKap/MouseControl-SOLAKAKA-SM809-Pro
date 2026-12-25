using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// All times are in milliseconds. A short tap must still reach full travel
// even when the down and up messages arrive between two rendered frames.
internal sealed class ButtonMotion
{
    readonly double[] pressed = new double[18], returning = new double[18], origin = new double[18];
    readonly bool[] touched = new bool[18];
    internal readonly double[] Depth = new double[18];
    internal double Angle, WheelLight;
    double startAngle, targetAngle, scrollTime;
    bool rolling;

    internal void Press(int id, bool down, double now)
    {
        if (down)
        {
            if (touched[id] && double.IsPositiveInfinity(returning[id])) return;
            origin[id] = Math.Max(.22, Depth[id]);
            touched[id] = true;
            pressed[id] = now;
            returning[id] = double.PositiveInfinity;
        }
        else if (touched[id] && double.IsPositiveInfinity(returning[id]))
            returning[id] = Math.Max(now, pressed[id] + 72);
    }
    internal void Pulse(int id, double now)
    {
        Press(id, true, now);
        Press(id, false, now);
    }
    internal void Wheel(int delta, double now)
    {
        if (delta == 0) return;
        Sample(now);
        // A fast reversal cancels the untravelled distance in the old direction.
        if (Math.Sign(targetAngle - Angle) == Math.Sign(delta)) targetAngle = Angle;
        startAngle = Angle;
        targetAngle = Angle + Math.Max(-2.4, Math.Min(2.4, targetAngle - Angle - delta * .68 / 120));
        scrollTime = now;
        rolling = true;
        Pulse(delta > 0 ? 16 : 17, now);
    }
    static double Ease(double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        return 1 - (1 - t) * (1 - t) * (1 - t);
    }
    internal bool Sample(double now)
    {
        bool moving = false;
        for (int i = 0; i < Depth.Length; i++)
        {
            if (!touched[i]) continue;
            double t = now - pressed[i], release = now - returning[i];
            Depth[i] = (origin[i] + (1 - origin[i]) * Ease(t / 54)) * (1 - Ease(release / 176));
            if (release >= 176) touched[i] = false;
            else if (t < 54 || !double.IsPositiveInfinity(returning[i])) moving = true;
        }
        if (rolling)
        {
            double elapsed = now - scrollTime;
            Angle = startAngle + (targetAngle - startAngle) * Ease(elapsed / 242);
            WheelLight = 1 - Ease((elapsed - 122) / 200);
            rolling = elapsed < 322;
            moving |= rolling;
            if (!rolling) Angle = targetAngle = 0;
        }
        return moving;
    }

    // Windows exposes the assigned action. Do not guess between identical
    // assignments, hidden positions or a macro and its individual steps.
    internal static int Find(Profile p, byte action, byte value, byte code)
    {
        int found = -1;
        for (int i = 0; i < (p.Full ? 18 : 16); i++)
        {
            if (i >= p.SideCount && i < 9) continue;
            int position = p.SmallPanel && i < 3 ? p.SmallSlots[i] - 1 : i;
            var bytes = p.Binding(position);
            if (bytes[0] != action || bytes[1] != value || bytes[2] != code) continue;
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }
    internal static int DpiChange(Profile p, int oldLevel, int level)
    {
        if (oldLevel == level || oldLevel < 1 || level < 1 || oldLevel > p.Dpi.Length || level > p.Dpi.Length)
            return -1;
        int found = -1;
        for (int i = 0; i < (p.Full ? 18 : 16); i++)
        {
            if (i >= p.SideCount && i < 9) continue;
            string action = p.Assignment(i);
            if (!(action == "DPI +" && level == oldLevel + 1 ||
                  action == "DPI −" && level == oldLevel - 1 ||
                  action == "Следующий DPI" && level == oldLevel % p.Dpi.Length + 1)) continue;
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }
}

internal partial class Editor
{
    ButtonMotion motion = new ButtonMotion();
    readonly List<PressSurface> pressLayers = new List<PressSurface>();
    Dictionary<int, Button> pressPins;
    readonly Stopwatch inputTime = Stopwatch.StartNew();
    bool motionTicking;
    void RefreshMotion()
    {
        foreach (var layer in pressLayers) layer.Draw(motion);
        if (pressPins == null) return;
        foreach (var entry in pressPins)
        {
            double depth = motion.Depth[entry.Key];
            var pin = entry.Value;
            if (depth == 0)
            {
                if (pin.Effect == null) continue;
                pin.RenderTransform = Transform.Identity;
                pin.Effect = null;
                if (entry.Key != selected)
                {
                    pin.Background = B("#252B31");
                    pin.Foreground = B("#F8FAFD");
                }
                continue;
            }
            pin.RenderTransformOrigin = new Point(.5, .5);
            Color glow = ((SolidColorBrush)accent).Color;
            pin.Effect = new System.Windows.Media.Effects.DropShadowEffect {
                ShadowDepth = 0, BlurRadius = 11, Color = glow, Opacity = depth * .92 };
            if (entry.Key != selected)
            {
                Color fill = Mix(Hex("#252B31"), glow, depth);
                pin.Background = Paint(fill);
                pin.Foreground = Contrast(fill, Colors.Black) > Contrast(fill, Colors.White) ? B("#090D10") : B("#F8FAFD");
            }
            double scale = 1 - depth * .14;
            double y = entry.Key == 16 ? -4 : entry.Key == 17 ? 4 : 1.5;
            pin.RenderTransform = new MatrixTransform(scale, 0, 0, scale, 0, y * depth);
        }
    }
    void RunMotion()
    {
        bool animate = motion.Sample(inputTime.Elapsed.TotalMilliseconds);
        RefreshMotion();
        if (animate == motionTicking || test) return;
        motionTicking = animate;
        if (animate) CompositionTarget.Rendering += MotionTick;
        else CompositionTarget.Rendering -= MotionTick;
    }
    void MotionTick(object sender, EventArgs args) { RunMotion(); }
    void ResetMotion()
    {
        if (motionTicking) CompositionTarget.Rendering -= MotionTick;
        motionTicking = false;
        motion = new ButtonMotion();
        RefreshMotion();
    }
    DrawingGroup WithPressSurface(DrawingGroup body, bool top)
    {
        var layer = new PressSurface(body, top, P.SmallPanel, ((SolidColorBrush)accent).Color);
        pressLayers.Add(layer);
        layer.Draw(motion);
        return layer.Drawing;
    }
}
