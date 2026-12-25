using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
public static class IconBuilder
{
    [STAThread]
    public static void Main()
    {
        var v = new DrawingVisual();
        var mint = new SolidColorBrush(Color.FromRgb(103, 237, 172));
        using (var c = v.RenderOpen())
        {
            c.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(24, 28, 32)), null, new Rect(4, 4, 248, 248), 56,
                                   56);
            c.DrawRoundedRectangle(null, new Pen(mint, 15), new Rect(68, 37, 120, 182), 59, 59);
            c.DrawRoundedRectangle(mint, null, new Rect(118, 64, 20, 47), 10, 10);
            c.DrawEllipse(mint, null, new Point(128, 168), 10, 10);
        }
        var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
        using (var stream = File.Create("artifacts/Mouse.ico")) using (var bw = new BinaryWriter(stream))
        {
            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            foreach (int size in sizes)
            {
                var bmp =
                    new RenderTargetBitmap(size, size, size * 96d / 256, size * 96d / 256, PixelFormats.Pbgra32);
                bmp.Render(v);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bmp));
                using (var ms = new MemoryStream())
                {
                    png.Save(ms);
                    bw.Write((byte)size);
                    bw.Write((byte)size);
                    bw.Write((short)0);
                    bw.Write((short)1);
                    bw.Write((short)32);
                    bw.Write((int)ms.Length);
                    bw.Write(offset);
                    var position = stream.Position;
                    stream.Position = offset;
                    bw.Write(ms.ToArray());
                    offset += (int)ms.Length;
                    stream.Position = position;
                }
            }
        }
    }
}
