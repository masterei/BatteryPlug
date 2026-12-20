using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BatteryPlug;

[DesignerCategory("Code")]
internal sealed class Card : Panel
{
    public Card(string title = "")
    {
        BackColor = Theme.Surface;
        DoubleBuffered = true;
        if (title == "") return;
        AccessibleName = title;
        Controls.Add(new Label
        {
            Text = title, AutoSize = true, Location = new Point(14, 6),
            Font = new Font("Segoe UI Semibold", 9.5f)
        });
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.FillRounded(e.Graphics, ClientRectangle, 8 * scale, Theme.Surface, Theme.Border, scale);
    }
}

[DesignerCategory("Code")]
internal sealed class ModernButton : Button
{
    private readonly bool _primary;
    private bool _hover;
    private bool _pressed;

    public ModernButton(string text, bool primary = false)
    {
        Text = text;
        _primary = primary;
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; base.OnMouseUp(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        Color fill, border, text;
        if (!Enabled) (fill, border, text) = (Theme.Hover, Theme.Border, Theme.Disabled);
        else if (_primary)
        {
            fill = _pressed ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
            (border, text) = (fill, Color.White);
        }
        else
        {
            fill = _pressed ? Theme.Pressed : _hover ? Theme.Hover : Theme.Surface;
            (border, text) = (Theme.ButtonBorder, Theme.Text);
        }

        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.FillRounded(g, ClientRectangle, 6 * scale, fill, border, scale);
        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(_primary ? Color.White : Theme.AccentText, scale);
            using var ring = Theme.Rounded(RectangleF.Inflate(ClientRectangle, -4 * scale, -4 * scale), 4 * scale);
            g.DrawPath(pen, ring);
        }

        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, flags);
    }
}

[DesignerCategory("Code")]
internal sealed class ToggleSwitch : CheckBox
{
    public ToggleSwitch(string text)
    {
        Text = text;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f, width = 32 * scale, height = 18 * scale, gap = 3 * scale;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = new RectangleF(scale, (Height - height) / 2, width, height);
        using (var path = Theme.Rounded(track, height / 2))
        using (var brush = new SolidBrush(Checked ? Theme.Accent : Theme.SwitchOff))
            g.FillPath(brush, path);
        float knob = height - gap * 2;
        g.FillEllipse(Brushes.White, Checked ? track.Right - gap - knob : track.X + gap, track.Y + gap, knob, knob);

        int left = (int)(width + 6 * scale);
        var area = new Rectangle(left, 0, Width - left, Height);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.Left;
        if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(g, Text, Font, area, Enabled ? Theme.Text : Theme.Disabled, flags);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, area);
    }
}

[DesignerCategory("Code")]
internal sealed class InputFrame : Panel
{
    private readonly Control _input;

    public InputFrame(Control input)
    {
        _input = input;
        DoubleBuffered = true;
        Cursor = Cursors.IBeam;
        if (input is TextBoxBase text) text.BorderStyle = BorderStyle.None;
        if (input is NumericUpDown number)
        {
            number.BorderStyle = BorderStyle.None;
            number.Controls[0].Paint += PaintArrows;
            number.Controls[0].Cursor = Cursors.Hand;
        }
        Controls.Add(input);
        input.Enter += (_, _) => Invalidate();
        input.Leave += (_, _) => Invalidate();
    }

    protected override void OnClick(EventArgs e) { base.OnClick(e); _input.Focus(); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int left = LogicalToDeviceUnits(8), right = LogicalToDeviceUnits(_input is NumericUpDown ? 4 : 8);
        int textHeight = _input is NumericUpDown ? ((TextBoxBase)_input.Controls[1]).PreferredHeight : _input.Height;
        _input.SetBounds(left, (Height - textHeight) / 2, Width - left - right, _input.Height);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.FillRounded(e.Graphics, ClientRectangle, 5 * scale, Theme.Input,
            _input.ContainsFocus ? Theme.AccentText : Theme.ButtonBorder, scale);
    }

    private void PaintArrows(object? sender, PaintEventArgs e)
    {
        var area = ((Control)sender!).ClientRectangle;
        float scale = ((Control)sender).DeviceDpi / 96f, x = area.Width / 2f;
        float middle = Height / 2f - _input.Top, gap = area.Height * 0.23f;
        e.Graphics.Clear(Theme.Input);
        Theme.DrawChevron(e.Graphics, x, middle - gap, 3 * scale, up: true);
        Theme.DrawChevron(e.Graphics, x, middle + gap, 3 * scale, up: false);
    }
}

[DesignerCategory("Code")]
internal sealed class ModernCombo : ComboBox
{
    public ModernCombo(params string[] items)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = LogicalToDeviceUnits(18);
        Cursor = Cursors.Hand;
        Items.AddRange(items);
    }

    protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.FillRounded(g, ClientRectangle, 5 * scale, Theme.Input, Focused ? Theme.AccentText : Theme.ButtonBorder, scale);
        int left = LogicalToDeviceUnits(6), arrow = LogicalToDeviceUnits(20);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(left, 0, Width - left - arrow, Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        Theme.DrawChevron(g, Width - arrow / 2f - scale, Height / 2f, 4 * scale, up: false);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var brush = new SolidBrush(selected ? Theme.Selection : Theme.Input);
        e.Graphics.FillRectangle(brush, e.Bounds);
        var area = e.Bounds;
        area.X += LogicalToDeviceUnits(5);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, area, Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

[DesignerCategory("Code")]
internal sealed class ModernTabs : TabControl
{
    private int _hover = -1;

    public ModernTabs()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(LogicalToDeviceUnits(102), LogicalToDeviceUnits(32));
    }

    public override Rectangle DisplayRectangle
    {
        get
        {
            int header = ItemSize.Height + LogicalToDeviceUnits(4);
            return new Rectangle(0, header, Width, Math.Max(0, Height - header));
        }
    }

    protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHover(-1); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = -1;
        for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) index = i;
        SetHover(index);
    }

    private void SetHover(int index)
    {
        if (_hover == index) return;
        _hover = index;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        var g = e.Graphics;
        g.Clear(Theme.Surface);
        using (var line = new Pen(Theme.Border, scale))
            g.DrawLine(line, 0, DisplayRectangle.Top - scale, Width, DisplayRectangle.Top - scale);

        for (int i = 0; i < TabCount; i++)
        {
            var tab = GetTabRect(i);
            bool selected = i == SelectedIndex;
            TextRenderer.DrawText(g, TabPages[i].Text, Font, tab,
                selected ? Theme.AccentText : i == _hover ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (!selected) continue;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Theme.AccentText);
            using var bar = Theme.Rounded(new RectangleF(
                tab.X + 16 * scale, DisplayRectangle.Top - 4 * scale, tab.Width - 32 * scale, 3 * scale), 1.5f * scale);
            g.FillPath(brush, bar);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(tab, -6, -6));
        }
    }
}

internal sealed class FlatStripRenderer : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Theme.Surface);

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
    }
}
