using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BatteryPlug;

internal enum StatusColor { On, Off, Error }

public enum ThemeMode { System, Light, Dark }

internal static class Theme
{
    private const int DwmUseImmersiveDarkMode = 20;

    public static bool IsDark { get; private set; }

    public static Color Background => Pick(0xF3F5F8, 0x1B1E23);
    public static Color Surface => Pick(0xFFFFFF, 0x262A30);
    public static Color Input => Pick(0xFFFFFF, 0x30353C);
    public static Color Border => Pick(0xDEE2E8, 0x3A4048);
    public static Color ButtonBorder => Pick(0xC8CED6, 0x4D555F);
    public static Color Text => Pick(0x1F2933, 0xE8EBEF);
    public static Color Muted => Pick(0x626C78, 0xA3ACB7);
    public static Color Accent => Pick(0x18803E, 0x1F8A47);
    public static Color AccentHover => Pick(0x136C34, 0x259C52);
    public static Color AccentPressed => Pick(0x0E582A, 0x18703A);
    public static Color AccentText => Pick(0x18803E, 0x5FD08A);
    public static Color Selection => Pick(0xE2F3E8, 0x27432F);
    public static Color Hover => Pick(0xECEFF3, 0x31363D);
    public static Color Pressed => Pick(0xDEE2E8, 0x3C424A);
    public static Color Disabled => Pick(0x969EA8, 0x757E89);
    public static Color SwitchOff => Pick(0x969EA8, 0x5C6570);
    public static Color BatteryOutline => Pick(0x5F646C, 0xB4BBC4);
    public static Color BatteryEmpty => Pick(0xE8EAED, 0x3A4048);

    public static Color For(StatusColor status) => status switch
    {
        StatusColor.On => AccentText,
        StatusColor.Error => Pick(0xBE2823, 0xFF8A80),
        _ => Pick(0x5F646C, 0xA3ACB7)
    };

    public static bool IsDarkWanted(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => false,
        ThemeMode.Dark => true,
        _ => WindowsUsesDark()
    };

    public static bool WindowsUsesDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch (Exception) { return false; }
    }

    public static void Set(bool dark)
    {
        IsDark = dark;
        Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
    }

    public static void SetTitleBar(IntPtr window)
    {
        int dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(window, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
    }

    public static void DrawChevron(Graphics g, float x, float y, float size, bool up)
    {
        float tip = up ? -size / 2 : size / 2;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Muted, size * 0.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[] { new PointF(x - size, y - tip), new PointF(x, y + tip), new PointF(x + size, y - tip) });
    }

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF r, float radius, Color fill, Color border, float line)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        r.Inflate(-line, -line);
        using var path = Rounded(r, radius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, line);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }

    private static Color Pick(int light, int dark) => Color.FromArgb(unchecked((int)0xFF000000) | (IsDark ? dark : light));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
