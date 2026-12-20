using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace BatteryPlug;

public sealed class AppSettings
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "BatteryPlug";

    public int TurnOnBelow { get; set; } = 30;
    public int TurnOffAbove { get; set; } = 80;
    public int IntervalMinutes { get; set; } = 3;
    public string Host { get; set; } = "";
    public string Email { get; set; } = "";

    public string PlugMac { get; set; } = "";
    public string PlugMacHost { get; set; } = "";

    public string EncryptedPassword { get; set; } = "";

    public bool AutomaticMode { get; set; } = true;
    public bool HideToTrayOnClose { get; set; } = true;
    public ThemeMode Appearance { get; set; } = ThemeMode.System;
    public int KeepLogDays { get; set; } = 14;

    public bool? StartWithWindows { get; set; }

    public int AlertMinutes { get; set; } = 5;

    [XmlIgnore]
    public string ExpectedMac => PlugMacHost == Host ? PlugMac : "";

    [XmlIgnore]
    public bool IsComplete => Host != "" && Email != "" && EncryptedPassword != "";

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BatteryPlug", "settings.xml");

    public static AppSettings Load()
    {
        try
        {
            using var stream = File.OpenRead(FilePath);
            var s = (AppSettings)new XmlSerializer(typeof(AppSettings)).Deserialize(stream)!;
            s.TurnOnBelow = Clamp(s.TurnOnBelow, 5, 95);
            s.TurnOffAbove = Clamp(s.TurnOffAbove, 10, 99);
            s.IntervalMinutes = Clamp(s.IntervalMinutes, 1, 60);
            s.KeepLogDays = Clamp(s.KeepLogDays, 1, 365);
            s.AlertMinutes = Clamp(s.AlertMinutes, 1, 60);
            return s.TurnOnBelow < s.TurnOffAbove ? s : new AppSettings();
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        using var stream = File.Create(FilePath);
        new XmlSerializer(typeof(AppSettings)).Serialize(stream, this);
    }

    public string GetPassword()
    {
        if (EncryptedPassword == "") return "";
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                Convert.FromBase64String(EncryptedPassword), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return "";
        }
    }

    public void SetPassword(string password) =>
        EncryptedPassword = password == "" ? "" : Convert.ToBase64String(ProtectedData.Protect(
            Encoding.UTF8.GetBytes(password), null, DataProtectionScope.CurrentUser));

    public static bool GetStartWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunName) is not null;
    }

    private static string StartupCommand => $"\"{Application.ExecutablePath}\" {Program.TrayArgument}";

    public string? SyncStartWithWindows()
    {
        string? current;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            current = key?.GetValue(RunName)?.ToString();

        StartWithWindows ??= current is not null;

        if (StartWithWindows == true)
        {
            if (string.Equals(current, StartupCommand, StringComparison.OrdinalIgnoreCase)) return null;
            SetStartWithWindows(true);
            return current is null ? "Windows startup entry restored" : "Windows startup entry updated to this location";
        }

        if (current is null) return null;
        SetStartWithWindows(false);
        return "Windows startup entry removed to match settings";
    }

    public static void SetStartWithWindows(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(RunName, StartupCommand);
        else key.DeleteValue(RunName, throwOnMissingValue: false);
    }

    private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
}
