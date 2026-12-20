using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BatteryPlug;

[System.ComponentModel.DesignerCategory("Code")]
internal sealed partial class MainForm : Form
{
    private const int FailuresBeforeAlert = 2;
    private const string TimeFormat = "hh:mm:ss tt";

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly ActivityLog _log = new ActivityLog();
    private readonly CancellationTokenSource _quitting = new CancellationTokenSource();
    private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 1000 };

    private DateTime _nextCheck = DateTime.Now;
    private DateTime _nextAlert = DateTime.MinValue;
    private DateTime _applyLogDaysAt = DateTime.MaxValue;
    private DateTime _gridDay;
    private int _failuresInRow;
    private bool _startInTray;
    private bool _quitRequested;
    private bool _askingToSave;
    private bool _busy;
    private bool _plugOn;
    private StatusColor _connectionColor;
    private bool _trayHintShown;
    private bool _restoring;

    public MainForm(bool startInTray)
    {
        _startInTray = startInTray;
        Theme.Set(Theme.IsDarkWanted(_settings.Appearance));
        BuildLayout();
        _log.Configure(_settings.KeepLogDays);

        ShowSettings();
        _autoBox.Checked = _settings.AutomaticMode;
        _filterBox.SelectedIndex = 0;
        _lastCheckLabel.Text = "-";
        _lastActionLabel.Text = "-";
        ShowPlugState(null);
        SetConnection(!_settings.IsComplete ? "Not set up yet"
            : Battery.IsMissing() ? "Not checked yet" : "Connecting...", StatusColor.Off);
        if (!_settings.IsComplete) _tabs.SelectedTab = _settingsTab;

        WireEvents();
        AddLog(LogKind.Info, "App started");
        SyncStartup();
        RefreshStatus();
        _timer.Start();
    }

    private void SyncStartup()
    {
        try
        {
            if (_settings.SyncStartWithWindows() is string change) AddLog(LogKind.Info, change);
        }
        catch (Exception ex)
        {
            AddLog(LogKind.Error, "Error: could not update the Windows startup entry", error: ex);
        }
    }

    private void WireEvents()
    {
        _timer.Tick += async (_, _) =>
        {
            UpdateTheme();
            if (DateTime.Now >= _applyLogDaysAt)
            {
                _applyLogDaysAt = DateTime.MaxValue;
                _log.Configure(_settings.KeepLogDays);
            }
            if (DateTime.Today != _gridDay) ReloadGrid();
            RefreshStatus();
            AlertIfDisconnected();
            if (_settings.IsComplete && !_busy && DateTime.Now >= _nextCheck && !Battery.IsMissing()) await CheckAsync();
        };

        _autoBox.CheckedChanged += (_, _) =>
        {
            _settings.AutomaticMode = _autoBox.Checked;
            TrySaveSettings();
            AddLog(LogKind.Info, _autoBox.Checked ? "Automatic mode on" : "Automatic mode off");
            if (_autoBox.Checked) _nextCheck = DateTime.Now;
            RefreshStatus();
        };
        _checkButton.Click += async (_, _) => await CheckAsync();
        _onButton.Click += async (_, _) => await SwitchManuallyAsync(true);
        _offButton.Click += async (_, _) => await SwitchManuallyAsync(false);

        _startupBox.CheckedChanged += (_, _) => ChangeStartWithWindows();
        _closeToTrayBox.CheckedChanged += (_, _) => ChangeAppSetting(
            _settings.HideToTrayOnClose != _closeToTrayBox.Checked,
            () => _settings.HideToTrayOnClose = _closeToTrayBox.Checked);
        _alertBox.ValueChanged += (_, _) => ChangeAppSetting(
            _settings.AlertMinutes != (int)_alertBox.Value,
            () => _settings.AlertMinutes = (int)_alertBox.Value);
        _keepLogsBox.ValueChanged += (_, _) => ChangeAppSetting(
            _settings.KeepLogDays != (int)_keepLogsBox.Value,
            () =>
            {
                _settings.KeepLogDays = (int)_keepLogsBox.Value;
                _applyLogDaysAt = DateTime.Now.AddSeconds(3);
            });
        _themeBox.SelectedIndexChanged += (_, _) => ChangeAppSetting(
            _settings.Appearance != (ThemeMode)_themeBox.SelectedIndex,
            () =>
            {
                _settings.Appearance = (ThemeMode)_themeBox.SelectedIndex;
                UpdateTheme();
            });
        _saveButton.Click += (_, _) => { if (SaveSettings()) _tabs.SelectedTab = _statusTab; };
        _tabs.Deselecting += (_, e) =>
        {
            if (e.TabPage == _settingsTab && HasUnsavedSettings()) e.Cancel = !ResolveUnsavedSettings();
        };
        _cancelButton.Click += (_, _) => ShowSettings();
        _findButton.Click += async (_, _) => await FindPlugAsync();
        _testButton.Click += async (_, _) => await TestConnectionAsync();

        _filterBox.SelectedIndexChanged += (_, _) => ReloadGrid();
        _openFolderButton.Click += (_, _) => OpenLogFolder();
        _githubLink.LinkClicked += (_, _) => OpenGitHub();

        _trayMenu.Opening += (_, _) => _showHideItem.Text = Visible ? "Hide" : "Show";
        _showHideItem.Click += (_, _) => ToggleWindow();
        _quitItem.Click += (_, _) => Quit();
        _quitButton.Click += (_, _) => Quit();
        _tray.DoubleClick += (_, _) => ToggleWindow();
        _tray.BalloonTipClicked += (_, _) => ShowWindow();
        Resize += (_, _) => { if (WindowState == FormWindowState.Minimized && !_restoring) HideToTray(); };
    }

    private Task CheckAsync() => RunPlugJobAsync(async token =>
    {
        int? battery = Battery.GetPercent();
        string host = _settings.Host, email = _settings.Email, mac = _settings.ExpectedMac;
        string password = _settings.GetPassword();
        var state = await PlugClient.GetStateAsync(host, email, password, mac, token);
        bool isOn = state.IsOn;
        RememberPlug(host, state.Mac);
        ShowPlugState(isOn);

        bool? target = null;
        if (_settings.AutomaticMode && battery is int level)
        {
            if (level < _settings.TurnOnBelow && !isOn) target = true;
            else if (level > _settings.TurnOffAbove && isOn) target = false;
        }

        if (target is bool on)
        {
            await PlugClient.SetStateAsync(host, email, password, state.Mac, on, token);
            ShowPlugState(on);
            AddLog(LogKind.Switch, on ? "Turned ON (battery low)" : "Turned OFF (battery charged)", battery, on);
        }
        else
        {
            string result = battery is not null ? "Checked, no change"
                : Battery.IsMissing() ? "Checked, no battery found" : "Battery level unavailable";
            AddLog(LogKind.Check, result, battery, isOn);
        }
    });

    private Task SwitchManuallyAsync(bool on) => RunPlugJobAsync(async token =>
    {
        string host = _settings.Host;
        var state = await PlugClient.SetStateAsync(
            host, _settings.Email, _settings.GetPassword(), _settings.ExpectedMac, on, token);
        RememberPlug(host, state.Mac);
        ShowPlugState(on);
        AddLog(LogKind.Switch, on ? "Turned ON by you" : "Turned OFF by you", Battery.GetPercent(), on);
    });

    private async Task RunPlugJobAsync(Func<CancellationToken, Task> job)
    {
        if (_busy || !_settings.IsComplete) return;
        _busy = true;
        RefreshStatus();
        try
        {
            try { await job(_quitting.Token); }
            catch (Exception) when (!_quitting.IsCancellationRequested)
            {
                if (!await TryRecoverAddressAsync()) throw;
                await job(_quitting.Token);
            }
            SetConnection("Connected", StatusColor.On);
            _failuresInRow = 0;
            _nextAlert = DateTime.MinValue;
        }
        catch (Exception) when (_quitting.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            ShowPlugState(null);
            SetConnection("Can't reach the plug", StatusColor.Error);
            _tray.Icon = AppIcons.Error;
            _showHideItem.Image = AppIcons.ErrorCircle;
            _failuresInRow++;
            AddLog(LogKind.Error, "Error: " + ex.Message, Battery.GetPercent(), null, ex);
        }
        finally { _busy = false; }

        _lastCheckLabel.Text = DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture);
        _nextCheck = DateTime.Now.AddMinutes(_failuresInRow == 1 ? 1 : _settings.IntervalMinutes);
        RefreshStatus();
    }

    private void RememberPlug(string host, string mac)
    {
        if (mac == "" || _settings.Host != host || _settings.ExpectedMac == mac) return;
        _settings.PlugMac = mac;
        _settings.PlugMacHost = host;
        SaveInBackground();
    }

    private async Task<bool> TryRecoverAddressAsync()
    {
        string host = _settings.Host, mac = _settings.ExpectedMac;
        if (mac == "" || !IPAddress.TryParse(host, out _)) return false;

        SetConnection("Looking for the plug...", StatusColor.Off);
        var plug = (await PlugFinder.FindAsync(_quitting.Token)).FirstOrDefault(p => p.Mac == mac);
        if (plug is null || plug.Ip == host || _settings.Host != host) return false;

        _settings.Host = _settings.PlugMacHost = plug.Ip;
        if (_hostBox.Text.Trim() == host) _hostBox.Text = plug.Ip;
        SaveInBackground();
        AddLog(LogKind.Info, $"Plug found at new address {plug.Ip}");
        return true;
    }

    private void SaveInBackground()
    {
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddLog(LogKind.Error, "Error: could not save settings", error: ex);
        }
    }

    private void RefreshStatus()
    {
        int? battery = Battery.GetPercent();
        bool noBattery = Battery.IsMissing();
        _batteryView.SetState(battery, low: battery < _settings.TurnOnBelow, _plugOn);
        _batteryLabel.Font = battery is null ? Font : _percentFont;
        _batteryLabel.Text = battery is int b ? $"{b}%" : noBattery ? "No battery found" : "Unknown";

        bool ready = _settings.IsComplete && !_busy;
        _checkButton.Enabled = ready;
        _onButton.Enabled = _offButton.Enabled = ready && !_settings.AutomaticMode;

        if (!_settings.IsComplete) _nextCheckLabel.Text = "Fill in the Settings tab first";
        else if (_busy) _nextCheckLabel.Text = "Checking now...";
        else if (noBattery) _nextCheckLabel.Text = "Off, no battery found on this PC";
        else
        {
            double seconds = Math.Max(0, Math.Ceiling((_nextCheck - DateTime.Now).TotalSeconds));
            _nextCheckLabel.Text = "in " + TimeSpan.FromSeconds(seconds).ToString(@"m\:ss");
        }

        _modeLabel.Text = _settings.AutomaticMode
            ? $"Auto: on below {_settings.TurnOnBelow}%, off above {_settings.TurnOffAbove}%"
            : "Manual mode";
        _tray.Text = $"Battery Plug - {_batteryLabel.Text}, plug {_plugLabel.Text.TrimStart('\u25CF', ' ')}";
    }

    private void ShowPlugState(bool? isOn)
    {
        _plugOn = isOn == true;
        _plugLabel.Text = "\u25CF " + (isOn is bool on ? (on ? "ON" : "OFF") : "Unknown");
        _plugLabel.ForeColor = Theme.For(_plugOn ? StatusColor.On : StatusColor.Off);
        _tray.Icon = isOn == true ? AppIcons.On : AppIcons.Off;
        _showHideItem.Image = isOn == true ? AppIcons.OnCircle : AppIcons.OffCircle;
    }

    private void UpdateTheme()
    {
        bool dark = Theme.IsDarkWanted(_settings.Appearance);
        if (dark == Theme.IsDark) return;
        Theme.Set(dark);
        ApplyColors();
        Theme.SetTitleBar(Handle);
        _plugLabel.ForeColor = Theme.For(_plugOn ? StatusColor.On : StatusColor.Off);
        _connectionLabel.ForeColor = Theme.For(_connectionColor);
        ReloadGrid();
        Invalidate(invalidateChildren: true);
    }

    private void SetConnection(string text, StatusColor color)
    {
        _connectionLabel.Text = "\u25CF " + text;
        _connectionColor = color;
        _connectionLabel.ForeColor = Theme.For(color);
    }

    private void ShowSettings()
    {
        _onBelowBox.Value = _settings.TurnOnBelow;
        _offAboveBox.Value = _settings.TurnOffAbove;
        _intervalBox.Value = _settings.IntervalMinutes;
        _hostBox.Text = _settings.Host;
        _emailBox.Text = _settings.Email;
        _passwordBox.Text = _settings.GetPassword();
        _closeToTrayBox.Checked = _settings.HideToTrayOnClose;
        _keepLogsBox.Value = _settings.KeepLogDays;
        _themeBox.SelectedIndex = (int)_settings.Appearance;
        _alertBox.Value = _settings.AlertMinutes;
        _startupBox.Checked = _settings.StartWithWindows ?? AppSettings.GetStartWithWindows();
    }

    private bool HasUnsavedSettings() =>
        _onBelowBox.Value != _settings.TurnOnBelow
        || _offAboveBox.Value != _settings.TurnOffAbove
        || _intervalBox.Value != _settings.IntervalMinutes
        || _hostBox.Text.Trim() != _settings.Host
        || _emailBox.Text.Trim() != _settings.Email
        || _passwordBox.Text != _settings.GetPassword();

    private bool ResolveUnsavedSettings()
    {
        if (_askingToSave) return false;
        _askingToSave = true;
        try { return AskToSaveSettings(); }
        finally { _askingToSave = false; }
    }

    private bool AskToSaveSettings()
    {
        var save = new TaskDialogButton("Save");
        var discard = new TaskDialogButton("Discard");
        var keepEditing = new TaskDialogButton("Keep editing");
        var choice = TaskDialog.ShowDialog(this, new TaskDialogPage
        {
            Caption = Text,
            Heading = "Save your changes?",
            Text = "You changed the settings but have not saved them yet.",
            Icon = TaskDialogIcon.Warning,
            Buttons = { save, discard, keepEditing },
            DefaultButton = save,
            AllowCancel = true
        });
        if (choice == save) return SaveSettings();
        if (choice != discard) return false;
        ShowSettings();
        return true;
    }

    private void ChangeAppSetting(bool changed, Action apply)
    {
        if (!changed) return;
        apply();
        TrySaveSettings();
    }

    private void ChangeStartWithWindows()
    {
        bool enabled = _startupBox.Checked;
        if (_settings.StartWithWindows == enabled) return;
        try { AppSettings.SetStartWithWindows(enabled); }
        catch (Exception ex)
        {
            _settings.StartWithWindows = !enabled;
            _startupBox.Checked = !enabled;
            Warn("\"Start with Windows\" could not be changed: " + ex.Message);
            return;
        }
        _settings.StartWithWindows = enabled;
        TrySaveSettings();
    }

    private bool PlugFieldsFilled()
    {
        if (_hostBox.Text.Trim() != "" && _emailBox.Text.Trim() != "" && _passwordBox.Text != "") return true;
        Warn("Enter the plug's IP address, your Tapo email and your password.");
        return false;
    }

    private bool SaveSettings()
    {
        if (_onBelowBox.Value >= _offAboveBox.Value)
        {
            Warn("\"Turn on below\" must be lower than \"Turn off above\".");
            return false;
        }
        if (!PlugFieldsFilled()) return false;

        _settings.TurnOnBelow = (int)_onBelowBox.Value;
        _settings.TurnOffAbove = (int)_offAboveBox.Value;
        _settings.IntervalMinutes = (int)_intervalBox.Value;
        _settings.Host = _hostBox.Text.Trim();
        _settings.Email = _emailBox.Text.Trim();

        try
        {
            _settings.SetPassword(_passwordBox.Text);
        }
        catch (Exception ex)
        {
            Warn("The password could not be saved: " + ex.Message);
            return false;
        }
        if (!TrySaveSettings()) return false;

        AddLog(LogKind.Info, "Settings saved");
        _nextCheck = DateTime.Now;
        if (Battery.IsMissing()) SetConnection("Not checked yet", StatusColor.Off);
        RefreshStatus();
        return true;
    }

    private bool TrySaveSettings()
    {
        try
        {
            _settings.Save();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddLog(LogKind.Error, "Error: could not save settings", error: ex);
            Warn("Settings could not be saved: " + ex.Message);
            return false;
        }
    }

    private async Task FindPlugAsync()
    {
        _findButton.Enabled = false;
        _findButton.Text = "Finding...";
        try
        {
            var plugs = await PlugFinder.FindAsync(_quitting.Token);
            if (plugs.Count == 1) _hostBox.Text = plugs[0].Ip;
            else if (plugs.Count > 1) ShowFoundPlugs(plugs);
            else Warn("No Tapo plug was found.\n\nCheck that the plug is on and on the same network as this PC. " +
                "You can also type the IP address shown in the Tapo app.");
        }
        catch (Exception) when (_quitting.IsCancellationRequested) { return; }
        catch (Exception ex) { Warn("Could not search the network: " + ex.Message); }
        _findButton.Text = "F&ind";
        _findButton.Enabled = true;
    }

    private void ShowFoundPlugs(IReadOnlyList<FoundPlug> plugs)
    {
        _foundMenu.Items.Clear();
        foreach (var plug in plugs)
            _foundMenu.Items.Add($"{plug.Model}   {plug.Ip}   (ID ends in {plug.Mac[^4..]})", null,
                (_, _) => _hostBox.Text = plug.Ip);
        _foundMenu.Show(_findButton, new Point(0, _findButton.Height));
    }

    private async Task TestConnectionAsync()
    {
        if (!PlugFieldsFilled()) return;
        _testButton.Enabled = false;
        try
        {
            var state = await PlugClient.GetStateAsync(
                _hostBox.Text.Trim(), _emailBox.Text.Trim(), _passwordBox.Text, expectedMac: "", _quitting.Token);
            MessageBox.Show(this, $"Connected. The plug is {(state.IsOn ? "ON" : "OFF")}.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception) when (_quitting.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            AddLog(LogKind.Error, "Test failed: " + ex.Message, error: ex);
            MessageBox.Show(this, "Could not connect to the plug.\n\n" + ex.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        _testButton.Enabled = true;
    }

    private void Warn(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void AddLog(LogKind kind, string action, int? battery = null, bool? plugOn = null, Exception? error = null)
    {
        var entry = _log.Add(kind, action, battery, plugOn, error);
        if (kind == LogKind.Switch)
        {
            string time = entry.Time.ToString(TimeFormat, CultureInfo.InvariantCulture);
            _lastActionLabel.Text = $"{time}  {action} at {entry.BatteryText}";
        }
        if (!MatchesFilter(entry)) return;
        if (_grid.Rows.Count == 0 || !Equals(_grid.Rows[0].Tag, entry.Time.Date)) InsertDayHeading(0, entry.Time.Date);
        InsertRow(1, entry);
        while (_grid.Rows[_grid.Rows.Count - 1].Tag is not LogEntry oldest || !_log.Entries.Contains(oldest))
            _grid.Rows.RemoveAt(_grid.Rows.Count - 1);
    }

    private void ReloadGrid()
    {
        _gridDay = DateTime.Today;
        _grid.Rows.Clear();
        DateTime? day = null;
        foreach (var entry in _log.Entries)
        {
            if (!MatchesFilter(entry)) continue;
            if (entry.Time.Date != day)
            {
                day = entry.Time.Date;
                InsertDayHeading(_grid.Rows.Count, entry.Time.Date);
            }
            InsertRow(_grid.Rows.Count, entry);
        }
    }

    private void InsertDayHeading(int index, DateTime day)
    {
        string text = day == DateTime.Today ? "Today"
            : day == DateTime.Today.AddDays(-1) ? "Yesterday"
            : day.ToString("MM/dd/yy", CultureInfo.InvariantCulture);
        _grid.Rows.Insert(index, text, "", "", "");
        var row = _grid.Rows[index];
        row.Tag = day;
        row.DefaultCellStyle.Font = _dayFont;
        row.DefaultCellStyle.ForeColor = row.DefaultCellStyle.SelectionForeColor = Theme.Muted;
        row.DefaultCellStyle.BackColor = row.DefaultCellStyle.SelectionBackColor = Theme.Background;
    }

    private bool MatchesFilter(LogEntry entry) => _filterBox.SelectedIndex switch
    {
        1 => entry.Kind == LogKind.Switch,
        2 => entry.Kind == LogKind.Error,
        _ => true
    };

    private void InsertRow(int index, LogEntry entry)
    {
        string time = entry.Time.ToString(TimeFormat, CultureInfo.InvariantCulture);
        _grid.Rows.Insert(index, time, entry.BatteryText, entry.PlugText, entry.Action);
        var row = _grid.Rows[index];
        row.Tag = entry;
        row.Cells[3].ToolTipText = entry.Action;
        if (entry.Kind == LogKind.Error) row.DefaultCellStyle.ForeColor = Theme.For(StatusColor.Error);
        else if (entry.Kind == LogKind.Switch) row.DefaultCellStyle.ForeColor = Theme.For(StatusColor.On);
    }

    private void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(ActivityLog.Folder);
            Process.Start(new ProcessStartInfo(ActivityLog.Folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Warn("Could not open the log folder: " + ex.Message); }
    }

    private void OpenGitHub()
    {
        try { Process.Start(new ProcessStartInfo(AboutInfo.GitHubUrl) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Warn("Could not open the link: " + ex.Message); }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.SetTitleBar(Handle);
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_startInTray && value)
        {
            _startInTray = false;
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    private void AlertIfDisconnected()
    {
        if (_failuresInRow < FailuresBeforeAlert || Visible || DateTime.Now < _nextAlert) return;
        _nextAlert = DateTime.Now.AddMinutes(_settings.AlertMinutes);
        _tray.ShowBalloonTip(5000, "Can't reach the plug",
            "Check that the plug is powered and on your network. Click here to open Battery Plug.", ToolTipIcon.Warning);
    }

    private void ToggleWindow()
    {
        if (Visible) HideToTray();
        else ShowWindow();
    }

    private void ShowWindow()
    {
        _restoring = true;
        Show();
        WindowState = FormWindowState.Normal;
        _restoring = false;
        Activate();
    }

    private void HideToTray()
    {
        Hide();
        if (_failuresInRow >= FailuresBeforeAlert) _nextAlert = DateTime.Now.AddMinutes(_settings.AlertMinutes);
        if (_trayHintShown) return;
        _trayHintShown = true;
        _tray.ShowBalloonTip(3000, "Battery Plug is still running",
            "Double-click this icon to open it, or right-click to quit.", ToolTipIcon.Info);
    }

    private void Quit()
    {
        _quitRequested = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_quitRequested && e.CloseReason == CloseReason.UserClosing && _settings.HideToTrayOnClose)
        {
            e.Cancel = true;
            HideToTray();
        }
        else if (e.CloseReason == CloseReason.UserClosing && HasUnsavedSettings())
        {
            if (!Visible || WindowState == FormWindowState.Minimized) ShowWindow();
            e.Cancel = !ResolveUnsavedSettings();
        }
        if (e.Cancel) _quitRequested = false;
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _quitting.Cancel();
        _tray.Visible = false;
        _log.Add(LogKind.Info, "App closed");
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _tray.Dispose();
            _trayMenu.Dispose();
            _foundMenu.Dispose();
            _toolTip.Dispose();
            _percentFont.Dispose();
            _gridFont.Dispose();
            _dayFont.Dispose();
            _log.Dispose();
        }
        base.Dispose(disposing);
    }
}
