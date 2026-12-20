using System;
using System.Drawing;
using System.Windows.Forms;

namespace BatteryPlug;

internal sealed partial class MainForm
{
    private const string MutedTag = "muted";

    private readonly TabControl _tabs = new ModernTabs { Dock = DockStyle.Fill };
    private readonly TabPage _statusTab = new TabPage("Status");
    private readonly TabPage _settingsTab = new TabPage("Settings");
    private readonly TabPage _logTab = new TabPage("Activity Log");
    private readonly TabPage _aboutTab = new TabPage("About");

    private readonly BatteryView _batteryView = new BatteryView();
    private readonly Label _batteryLabel = new Label();
    private readonly Font _percentFont = new Font("Segoe UI Semibold", 14f);
    private readonly Label _plugLabel = new Label();
    private readonly Label _lastCheckLabel = new Label();
    private readonly Label _nextCheckLabel = new Label();
    private readonly Label _lastActionLabel = new Label();
    private readonly CheckBox _autoBox = new ToggleSwitch("&Automatic mode");
    private readonly Button _onButton = new ModernButton("Turn o&n");
    private readonly Button _offButton = new ModernButton("Turn o&ff");
    private readonly Button _checkButton = new ModernButton("&Check now", primary: true);
    private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = 10000 };
    private readonly Button _quitButton = new ModernButton("&Quit");

    private readonly NumericUpDown _onBelowBox = new NumericUpDown { Minimum = 5, Maximum = 95 };
    private readonly NumericUpDown _offAboveBox = new NumericUpDown { Minimum = 10, Maximum = 99 };
    private readonly NumericUpDown _intervalBox = new NumericUpDown { Minimum = 1, Maximum = 60 };
    private readonly TextBox _hostBox = new TextBox();
    private readonly TextBox _emailBox = new TextBox();
    private readonly TextBox _passwordBox = new TextBox { UseSystemPasswordChar = true };
    private readonly Button _findButton = new ModernButton("F&ind");
    private readonly Button _testButton = new ModernButton("&Test");
    private readonly CheckBox _startupBox = new ToggleSwitch("Start with &Windows");
    private readonly CheckBox _closeToTrayBox = new ToggleSwitch("&Hide to tray when closed");
    private readonly NumericUpDown _keepLogsBox = new NumericUpDown { Minimum = 1, Maximum = 365 };
    private readonly NumericUpDown _alertBox = new NumericUpDown { Minimum = 1, Maximum = 60 };
    private readonly ComboBox _themeBox = new ModernCombo("Windows setting", "Light", "Dark");
    private readonly Button _cancelButton = new ModernButton("Cancel");
    private readonly Button _saveButton = new ModernButton("&Save", primary: true);

    private readonly ComboBox _filterBox = new ModernCombo("All", "On/Off only", "Errors only");
    private readonly Button _openFolderButton = new ModernButton("Open log folder");
    private readonly DataGridView _grid = new DataGridView();
    private readonly Font _gridFont = new Font("Segoe UI", 8.25f);
    private readonly Font _dayFont = new Font("Segoe UI Semibold", 8.25f);

    private readonly LinkLabel _githubLink = new LinkLabel { Text = AboutInfo.GitHubUrl, AutoEllipsis = true };

    private readonly StatusStrip _statusStrip = new StatusStrip { SizingGrip = false, Renderer = new FlatStripRenderer() };
    private readonly ToolStripStatusLabel _connectionLabel =
        new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _modeLabel = new ToolStripStatusLabel();

    private readonly NotifyIcon _tray = new NotifyIcon();
    private readonly ContextMenuStrip _foundMenu = new ContextMenuStrip { ShowImageMargin = false };
    private readonly ContextMenuStrip _trayMenu = new ContextMenuStrip();
    private readonly ToolStripMenuItem _showHideItem = new ToolStripMenuItem("Hide", AppIcons.OffCircle);
    private readonly ToolStripMenuItem _quitItem = new ToolStripMenuItem("Quit");

    private void BuildLayout()
    {
        SuspendLayout();
        Text = "Battery Plug";
        Icon = AppIcons.App;
        Font = new Font("Segoe UI", 9f);
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 421);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        BuildStatusTab();
        BuildSettingsTab();
        BuildLogTab();
        BuildAboutTab();
        _tabs.TabPages.AddRange(new[] { _statusTab, _settingsTab, _logTab, _aboutTab });

        _statusStrip.Items.AddRange(new ToolStripItem[] { _connectionLabel, _modeLabel });
        Controls.Add(_tabs);
        Controls.Add(_statusStrip);

        _trayMenu.Items.AddRange(new ToolStripItem[] { _showHideItem, new ToolStripSeparator(), _quitItem });
        _tray.ContextMenuStrip = _trayMenu;
        _tray.Icon = AppIcons.Off;
        _tray.Text = "Battery Plug";
        _tray.Visible = true;

        ApplyColors();
        ResumeLayout(performLayout: true);
    }

    private void ApplyColors()
    {
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        foreach (TabPage page in _tabs.TabPages)
        {
            page.BackColor = Theme.Background;
            page.ForeColor = Theme.Text;
            ApplyColors(page);
        }
        _githubLink.LinkColor = Theme.AccentText;
        _githubLink.ActiveLinkColor = Theme.Text;
        _statusStrip.BackColor = Theme.Surface;
        _statusStrip.ForeColor = _modeLabel.ForeColor = Theme.Text;

        _grid.BackgroundColor = Theme.Surface;
        _grid.GridColor = Theme.Border;
        var cells = _grid.DefaultCellStyle;
        cells.BackColor = Theme.Surface;
        cells.ForeColor = cells.SelectionForeColor = Theme.Text;
        cells.SelectionBackColor = Theme.Selection;
        var header = _grid.ColumnHeadersDefaultCellStyle;
        header.BackColor = header.SelectionBackColor = Theme.Hover;
        header.ForeColor = header.SelectionForeColor = Theme.Muted;
    }

    private static void ApplyColors(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is Card) control.BackColor = Theme.Surface;
            else if (control is InputFrame) control.BackColor = Theme.Input;
            else if (control is TextBox or NumericUpDown or ComboBox)
            {
                control.BackColor = Theme.Input;
                control.ForeColor = Theme.Text;
                continue;
            }
            else if (control is Label && Equals(control.Tag, MutedTag)) control.ForeColor = Theme.Muted;
            ApplyColors(control);
        }
    }

    private void BuildStatusTab()
    {
        var page = _statusTab;

        var battery = new Card();
        Place(page, battery, 12, 8, 396, 76);
        Place(battery, _batteryView, 16, 14, 150, 26);
        Place(battery, _batteryLabel, 174, 12, 130, 30);
        Caption(battery, "Plug", 14, 49);
        Place(battery, _plugLabel, 48, 47, 330, 20);
        _plugLabel.Font = new Font("Segoe UI Semibold", 9f);

        var details = new Card();
        Place(page, details, 12, 92, 396, 86);
        Caption(details, "Last check", 14, 11);
        Place(details, _lastCheckLabel, 92, 9, 290, 20);
        Caption(details, "Next check", 14, 35);
        Place(details, _nextCheckLabel, 92, 33, 290, 20);
        Caption(details, "Last action", 14, 59);
        Place(details, _lastActionLabel, 92, 57, 290, 20);

        var control = new Card();
        Place(page, control, 12, 186, 396, 84);
        Place(control, _autoBox, 14, 9, 300, 24);
        Place(control, _onButton, 14, 42, 116, 29);
        Place(control, _offButton, 140, 42, 116, 29);
        Place(control, _checkButton, 266, 42, 116, 29);

        Place(page, _quitButton, 324, 324, 84, 29);
        _toolTip.SetToolTip(_checkButton,
            "Check the battery and plug now instead of waiting.\nIn Automatic mode, this can turn the plug on or off.");
        _lastActionLabel.AutoEllipsis = true;
        foreach (var label in new[] { _batteryLabel, _plugLabel, _lastCheckLabel, _nextCheckLabel, _lastActionLabel })
            label.TextAlign = ContentAlignment.MiddleLeft;
    }

    private void BuildSettingsTab()
    {
        var charging = new Card("Charging");
        Place(_settingsTab, charging, 12, 8, 396, 90);
        Caption(charging, "Turn on below", 14, 32);
        Input(charging, _onBelowBox, "Turn on below (%)", 100, 28, 56);
        Caption(charging, "%", 160, 32);
        Caption(charging, "Turn off above", 200, 32);
        Input(charging, _offAboveBox, "Turn off above (%)", 306, 28, 50);
        Caption(charging, "%", 360, 32);
        Caption(charging, "Check every", 14, 61);
        Input(charging, _intervalBox, "Check every (minutes)", 100, 57, 56);
        Caption(charging, "min", 160, 61);

        var plug = new Card("Plug");
        Place(_settingsTab, plug, 12, 104, 396, 119);
        Caption(plug, "IP address", 14, 32);
        Input(plug, _hostBox, "IP address", 100, 28, 206);
        Place(plug, _findButton, 314, 27, 70, 26);
        Caption(plug, "Tapo email", 14, 61);
        Input(plug, _emailBox, "Tapo email", 100, 57, 206);
        Caption(plug, "Password", 14, 90);
        Input(plug, _passwordBox, "Password", 100, 86, 206);
        Place(plug, _testButton, 314, 85, 70, 26);

        Place(_settingsTab, _cancelButton, 232, 229, 84, 28);
        Place(_settingsTab, _saveButton, 324, 229, 84, 28);

        var app = new Card("App");
        Place(_settingsTab, app, 12, 264, 396, 90);
        Caption(app, "Theme", 200, 10);
        Input(app, _themeBox, "Theme", 258, 6, 126);
        Place(app, _startupBox, 14, 32, 180, 24);
        Place(app, _closeToTrayBox, 200, 32, 186, 24);
        _toolTip.SetToolTip(_startupBox, "The app opens hidden in the tray.");
        _toolTip.SetToolTip(_closeToTrayBox, "The X button keeps the app running in the tray.");
        Caption(app, "Keep logs for", 14, 62);
        Input(app, _keepLogsBox, "Keep logs for (days)", 100, 58, 56);
        Caption(app, "days", 160, 62);
        Caption(app, "Repeat alert every", 200, 62);
        Input(app, _alertBox, "Repeat alert every (minutes)", 306, 58, 50);
        Caption(app, "min", 360, 62);
    }

    private void BuildLogTab()
    {
        Caption(_logTab, "Show", 12, 14);
        Place(_logTab, _filterBox, 50, 10, 120, 24);
        Place(_logTab, _openFolderButton, 298, 8, 110, 28);
        Place(_logTab, _grid, 12, 44, 396, 309);

        _grid.Font = _gridFont;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.DefaultCellStyle.Padding = new Padding(4, 0, 0, 0);
        _grid.RowTemplate.Height = LogicalToDeviceUnits(25);
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = LogicalToDeviceUnits(28);
        _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 0, 0);
        _grid.Columns.Add("time", "Time");
        _grid.Columns.Add("battery", "Battery");
        _grid.Columns.Add("plug", "Plug");
        _grid.Columns.Add("action", "Action");
        _grid.Columns[0].Width = LogicalToDeviceUnits(84);
        _grid.Columns[1].Width = LogicalToDeviceUnits(56);
        _grid.Columns[2].Width = LogicalToDeviceUnits(44);
        _grid.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        foreach (DataGridViewColumn column in _grid.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
    }

    private void BuildAboutTab()
    {
        var card = new Card();
        Place(_aboutTab, card, 12, 8, 396, 208);
        Place(card, new PictureBox { Image = AppIcons.DrawLogo(64), SizeMode = PictureBoxSizeMode.Zoom }, 14, 14, 28, 28);
        Place(card, new Label { Text = Text, Font = new Font("Segoe UI Semibold", 13f) }, 48, 15, 330, 28);
        Place(card, new Label { Text = AboutInfo.Description }, 14, 52, 368, 36);
        Caption(card, "Version", 14, 98);
        Place(card, new Label { Text = AboutInfo.Version }, 92, 98, 290, 20);
        Caption(card, "Author", 14, 123);
        Place(card, new Label { Text = AboutInfo.Author }, 92, 123, 290, 20);
        Caption(card, "GitHub", 14, 148);
        Place(card, _githubLink, 92, 148, 290, 20);
        Caption(card, "License", 14, 173);
        Place(card, new Label { Text = AboutInfo.License }, 92, 173, 290, 20);
    }

    private static void Caption(Control parent, string text, int x, int y) =>
        parent.Controls.Add(new Label
        {
            Text = text, AutoSize = true, Location = new Point(x, y), Tag = MutedTag
        });

    private static void Input(Control parent, Control input, string name, int x, int y, int width)
    {
        input.AccessibleName = name;
        Place(parent, input is ComboBox ? input : new InputFrame(input), x, y, width, 24);
    }

    private static void Place(Control parent, Control control, int x, int y, int width, int height)
    {
        control.SetBounds(x, y, width, height);
        parent.Controls.Add(control);
    }
}
