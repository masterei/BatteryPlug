using System.Reflection;

namespace BatteryPlug;

internal static class AboutInfo
{
    public const string Description =
        "Keeps your laptop battery healthy by turning your Tapo smart plug on and off for you.";
    public const string Author = "Rei Junior";
    public const string GitHubUrl = "https://github.com/masterei/BatteryPlug";
    public const string License = "MIT License";

    public static string Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "Unknown";
}
