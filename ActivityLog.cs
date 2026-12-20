using Serilog;
using System;
using System.Collections.Generic;
using System.IO;

namespace BatteryPlug;

internal enum LogKind { Info, Check, Switch, Error }

internal sealed class LogEntry
{
    public DateTime Time;
    public LogKind Kind;
    public int? Battery;
    public bool? PlugOn;
    public string Action = "";

    public string BatteryText => Battery is int b ? $"{b}%" : "-";
    public string PlugText => PlugOn is bool on ? (on ? "ON" : "OFF") : "-";
}

internal sealed class ActivityLog : IDisposable
{
    private const int MaxInMemory = 100;
    private readonly List<LogEntry> _entries = new List<LogEntry>();

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatteryPlug", "logs");

    public IReadOnlyList<LogEntry> Entries => _entries;

    public void Configure(int keepDays)
    {
        Log.CloseAndFlush();
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(
                Path.Combine(Folder, "log-.txt"),
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 5_000_000,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: null,
                retainedFileTimeLimit: TimeSpan.FromDays(keepDays),
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    public LogEntry Add(LogKind kind, string action, int? battery = null, bool? plugOn = null, Exception? error = null)
    {
        var entry = new LogEntry { Time = DateTime.Now, Kind = kind, Battery = battery, PlugOn = plugOn, Action = action };
        _entries.Insert(0, entry);
        if (_entries.Count > MaxInMemory) _entries.RemoveAt(_entries.Count - 1);

        const string template = "Battery {Battery:l} | Plug {Plug:l} | {Action:l}";
        if (kind == LogKind.Error) Log.Error(error, template, entry.BatteryText, entry.PlugText, action);
        else Log.Information(template, entry.BatteryText, entry.PlugText, action);
        return entry;
    }

    public void Dispose() => Log.CloseAndFlush();
}
