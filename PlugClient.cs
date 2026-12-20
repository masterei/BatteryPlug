using System;
using System.Threading;
using System.Threading.Tasks;
using Smdn.TPSmartHomeDevices.Tapo;

namespace BatteryPlug;

internal readonly record struct PlugState(bool IsOn, string Mac);

internal static class PlugClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public static Task<PlugState> GetStateAsync(
        string host, string email, string password, string expectedMac, CancellationToken token) =>
        RunAsync(host, email, password, token, (plug, t) => IdentifyAsync(plug, expectedMac, t));

    public static Task<PlugState> SetStateAsync(
        string host, string email, string password, string expectedMac, bool on, CancellationToken token) =>
        RunAsync(host, email, password, token, async (plug, t) =>
        {
            var state = await IdentifyAsync(plug, expectedMac, t);
            if (on) await plug.TurnOnAsync(t);
            else await plug.TurnOffAsync(t);
            return state with { IsOn = on };
        });

    private static async Task<PlugState> IdentifyAsync(P110M plug, string expectedMac, CancellationToken token)
    {
        var info = await plug.GetDeviceInfoAsync(token);
        string mac = info.MacAddress?.ToString() ?? "";
        if (expectedMac != "" && mac != "" && mac != expectedMac)
            throw new InvalidOperationException("A different plug is using this IP address.");
        return new PlugState(info.IsOn, mac);
    }

    private static async Task<PlugState> RunAsync(
        string host, string email, string password, CancellationToken token,
        Func<P110M, CancellationToken, Task<PlugState>> action)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(Timeout);
        try
        {
            using var plug = new P110M(host, email, password);
            return await action(plug, timeout.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("The plug did not respond.");
        }
    }
}
