using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BatteryPlug;

internal sealed record FoundPlug(string Mac, string Model, string Ip);

internal static class PlugFinder
{
    private const int Port = 20002;
    private const int HeaderLength = 16;
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(3);
    private static readonly byte[] Query = Convert.FromHexString("020000010000000000000000463cb5d3");

    public static async Task<IReadOnlyList<FoundPlug>> FindAsync(CancellationToken token)
    {
        var addresses =
            from network in NetworkInterface.GetAllNetworkInterfaces()
            where network.OperationalStatus == OperationalStatus.Up
                && network.NetworkInterfaceType != NetworkInterfaceType.Loopback
            from address in network.GetIPProperties().UnicastAddresses
            where address.Address.AddressFamily == AddressFamily.InterNetwork
            select SearchAsync(address.Address, GetBroadcast(address.Address, address.IPv4Mask), Port, token);

        var results = await Task.WhenAll(addresses);
        return results.SelectMany(plugs => plugs).DistinctBy(plug => plug.Mac).OrderBy(plug => plug.Ip).ToList();
    }

    internal static async Task<List<FoundPlug>> SearchAsync(
        IPAddress local, IPAddress target, int port, CancellationToken token)
    {
        var found = new List<FoundPlug>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(Duration);
        try
        {
            using var udp = new UdpClient(new IPEndPoint(local, 0)) { EnableBroadcast = true };
            for (int i = 0; i < 3; i++)
                await udp.SendAsync(Query, new IPEndPoint(target, port), timeout.Token);

            while (true)
            {
                try
                {
                    var reply = await udp.ReceiveAsync(timeout.Token);
                    if (Parse(reply.Buffer, reply.RemoteEndPoint.Address) is FoundPlug plug) found.Add(plug);
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset)
                {
                }
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (SocketException) { }
        return found;
    }

    private static FoundPlug? Parse(byte[] reply, IPAddress sender)
    {
        if (reply.Length <= HeaderLength) return null;
        try
        {
            using var json = JsonDocument.Parse(reply.AsMemory(HeaderLength));
            var result = json.RootElement.GetProperty("result");
            string type = result.GetProperty("device_type").GetString() ?? "";
            string mac = NormalizeMac(result.GetProperty("mac").GetString());
            if (!type.StartsWith("SMART.TAPOPLUG", StringComparison.OrdinalIgnoreCase) || mac == "") return null;
            return new FoundPlug(mac, result.GetProperty("device_model").GetString() ?? "Tapo plug", sender.ToString());
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string NormalizeMac(string? mac) =>
        (mac ?? "").Replace("-", "").Replace(":", "").ToUpperInvariant();

    private static IPAddress GetBroadcast(IPAddress address, IPAddress mask)
    {
        byte[] bytes = address.GetAddressBytes(), maskBytes = mask.GetAddressBytes();
        for (int i = 0; i < bytes.Length; i++) bytes[i] |= (byte)~maskBytes[i];
        return new IPAddress(bytes);
    }
}
