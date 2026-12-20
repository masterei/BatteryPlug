using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BatteryPlug;

internal static class AppIcons
{
    private static readonly Color Green = Color.FromArgb(34, 160, 80);
    private static readonly Color Gray = Color.FromArgb(125, 130, 138);
    private static readonly Color Red = Color.FromArgb(210, 50, 45);
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

    public static readonly Icon App = CreateIcon(Green, new Size(48, 48));
    public static readonly Icon On = CreateIcon(Green, SystemInformation.SmallIconSize);
    public static readonly Icon Off = CreateIcon(Gray, SystemInformation.SmallIconSize);
    public static readonly Icon Error = CreateIcon(Red, SystemInformation.SmallIconSize);

    public static readonly Image OnCircle = CreateCircle(Green);
    public static readonly Image OffCircle = CreateCircle(Gray);
    public static readonly Image ErrorCircle = CreateCircle(Red);

    public static void WriteAppIcon(Stream output) => WriteIcon(output, Green);

    public static Bitmap DrawLogo(int size) => DrawLogo(Green, size);

    private static Icon CreateIcon(Color color, Size preferredSize)
    {
        using var stream = new MemoryStream();
        WriteIcon(stream, color);
        stream.Position = 0;
        return new Icon(stream, preferredSize);
    }

    private static void WriteIcon(Stream output, Color color)
    {
        var images = Sizes.Select(size => EncodePng(color, size)).ToArray();
        using var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)images.Length);

        int offset = 6 + 16 * images.Length;
        for (int i = 0; i < images.Length; i++)
        {
            byte dimension = (byte)(Sizes[i] % 256);
            writer.Write(dimension);
            writer.Write(dimension);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        foreach (byte[] image in images) writer.Write(image);
    }

    private static byte[] EncodePng(Color color, int size)
    {
        using var bitmap = DrawLogo(color, size);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static Bitmap DrawLogo(Color color, int size)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        using var fill = new SolidBrush(color);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(size / 32f, size / 32f);

        FillRounded(g, fill, new RectangleF(12, 0, 8, 6), 1.5f);
        FillRounded(g, fill, new RectangleF(6, 3, 20, 29), 4);

        FillRounded(g, Brushes.White, new RectangleF(11, 8, 3, 7), 0.5f);
        FillRounded(g, Brushes.White, new RectangleF(18, 8, 3, 7), 0.5f);
        g.FillRectangle(Brushes.White, 10, 14, 12, 3);
        g.FillPie(Brushes.White, 10, 10.5f, 12, 11, 0, 180);
        g.FillRectangle(Brushes.White, 15, 21, 2, 5);
        return bitmap;
    }

    private static void FillRounded(Graphics g, Brush brush, RectangleF area, float radius)
    {
        using var path = Theme.Rounded(area, radius);
        g.FillPath(brush, path);
    }

    private static Image CreateCircle(Color color)
    {
        var bitmap = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bitmap);
        using var fill = new SolidBrush(color);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillEllipse(fill, 4, 4, 8, 8);
        return bitmap;
    }
}
