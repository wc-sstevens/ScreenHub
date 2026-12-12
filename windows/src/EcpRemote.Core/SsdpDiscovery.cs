using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EcpRemote.Core;

/// <summary>SSDP M-SEARCH for <c>roku:ecp</c>, a port of SSDPDiscovery.swift.</summary>
public static class SsdpDiscovery
{
    private static readonly IPEndPoint MulticastEndpoint = new(IPAddress.Parse("239.255.255.250"), 1900);

    public const string SearchMessage =
        "M-SEARCH * HTTP/1.1\r\n" +
        "Host: 239.255.255.250:1900\r\n" +
        "Man: \"ssdp:discover\"\r\n" +
        "MX: 2\r\n" +
        "ST: roku:ecp\r\n\r\n";

    /// <summary>Returns the distinct ECP locations that answer within <paramref name="duration"/>.</summary>
    public static async Task<IReadOnlyList<string>> SearchAsync(TimeSpan duration, CancellationToken ct = default)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(duration);

        var sources = WakeOnLan.LocalIPv4Addresses().ToList();
        if (sources.Count == 0)
        {
            sources.Add(IPAddress.Any);
        }

        var tasks = sources.Select(source => SearchFromAsync(source, found, cts.Token)).ToList();
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
        lock (found)
        {
            return found.ToList();
        }
    }

    private static async Task SearchFromAsync(IPAddress source, HashSet<string> found, CancellationToken ct)
    {
        UdpClient udp;
        try
        {
            udp = new UdpClient(new IPEndPoint(source, 0));
            udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 2);
        }
        catch (SocketException)
        {
            return;
        }

        using (udp)
        {
            var payload = Encoding.ASCII.GetBytes(SearchMessage);
            var sender = Task.Run(async () =>
            {
                // UDP is lossy and Rokus sometimes miss the first search, so repeat a few times.
                for (var i = 0; i < 3 && !ct.IsCancellationRequested; i++)
                {
                    try
                    {
                        await udp.SendAsync(payload, MulticastEndpoint, ct);
                        await Task.Delay(TimeSpan.FromMilliseconds(700), ct);
                    }
                    catch (Exception e) when (e is SocketException or OperationCanceledException)
                    {
                        return;
                    }
                }
            }, CancellationToken.None);

            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult result;
                try
                {
                    result = await udp.ReceiveAsync(ct);
                }
                catch (Exception e) when (e is SocketException or OperationCanceledException or ObjectDisposedException)
                {
                    break;
                }
                var headers = EcpParser.ParseSsdpHeaders(Encoding.UTF8.GetString(result.Buffer));
                if (headers.TryGetValue("LOCATION", out var location) && location.Length > 0)
                {
                    lock (found)
                    {
                        found.Add(location.EndsWith('/') ? location : location + "/");
                    }
                }
            }
            await sender;
        }
    }
}
