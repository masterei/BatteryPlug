using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BatteryPlug;

[System.ComponentModel.DesignerCategory("Code")]
internal sealed class BatteryView : Control
{
    private static readonly Color GreenTop = Color.FromArgb(92, 205, 130);
    private static readonly Color GreenBottom = Color.FromArgb(34, 160, 80);
    private static readonly Color RedTop = Color.FromArgb(240, 115, 105);
    private static readonly Color RedBottom = Color.FromArgb(210, 50, 45);

    private int? _percent;
    private bool _low;
    private bool _plugOn;

    public BatteryView()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        AccessibleRole = AccessibleRole.ProgressBar;
        AccessibleName = "Battery";
    }

    public void SetState(int? percent, bool low, bool plugOn)
    {
        if (percent == _percent && low == _low && plugOn == _plugOn) return;
        (_percent, _low, _plugOn) = (percent, low, plugOn);
        AccessibleDescription = percent is int p ? $"{p}%" : "Unknown";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float unit = Height / 34f, line = 2f * unit, capWidth = 5f * unit, inset = 4f * unit;
        var body = new RectangleF(line / 2, line / 2, Width - capWidth - line * 1.5f, Height - line);
        var inner = RectangleF.Inflate(body, -inset, -inset);

        using (var brush = new SolidBrush(Theme.BatteryOutline))
        using (var cap = Theme.Rounded(new RectangleF(body.Right + line, Height * 0.3f, capWidth - line / 2, Height * 0.4f), 2f * unit))
            g.FillPath(brush, cap);
        using (var pen = new Pen(Theme.BatteryOutline, line))
        using (var shell = Theme.Rounded(body, 8f * unit))
            g.DrawPath(pen, shell);

        using var track = Theme.Rounded(inner, 5f * unit);
        using (var brush = new SolidBrush(Theme.BatteryEmpty)) g.FillPath(brush, track);

        if (_percent is > 0 and int percent)
        {
            var clip = g.Save();
            g.SetClip(track, CombineMode.Intersect);
            using var brush = new LinearGradientBrush(
                RectangleF.Inflate(inner, 1, 1), _low ? RedTop : GreenTop, _low ? RedBottom : GreenBottom, 90f);
            g.FillRectangle(brush, inner.X, inner.Y, inner.Width * Math.Min(percent, 100) / 100f, inner.Height);
            g.Restore(clip);
        }

        if (_plugOn) DrawBolt(g, body, unit);
    }

    private static void DrawBolt(Graphics g, RectangleF body, float unit)
    {
        float x = body.X + body.Width / 2, y = body.Y + body.Height / 2;
        PointF At(float dx, float dy) => new PointF(x + dx * unit, y + dy * unit);
        var points = new[] { At(2, -11), At(-7, 2), At(-1, 2), At(-2, 11), At(7, -2), At(1, -2) };
        using var pen = new Pen(Color.FromArgb(70, 76, 84), 2.5f * unit) { LineJoin = LineJoin.Round };
        g.DrawPolygon(pen, points);
        g.FillPolygon(Brushes.White, points);
    }
}
