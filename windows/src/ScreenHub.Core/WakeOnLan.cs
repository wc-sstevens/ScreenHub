using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ScreenHub.Core;

public static class WakeOnLan
{
    public static byte[] BuildMagicPacket(string mac)
    {
        var parts = mac.Split(':', '-');
        if (parts.Length != 6)
        {
            throw new FormatException($"Invalid MAC address '{mac}'");
        }
        var macBytes = parts.Select(p => byte.Parse(p, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        var packet = new byte[6 + 16 * 6];
        for (var i = 0; i < 6; i++)
        {
            packet[i] = 0xFF;
        }
        for (var i = 0; i < 16; i++)
        {
            Buffer.BlockCopy(macBytes, 0, packet, 6 + i * 6, 6);
        }
        return packet;
    }

    /// <summary>
    /// Broadcasts the magic packet to UDP port 9 from every up IPv4 interface. On a PC with
    /// several adapters (VPN, Hyper-V), the default route alone often misses the TV's LAN.
    /// </summary>
    public static async Task SendAsync(string mac, CancellationToken ct = default)
    {
        byte[] packet;
        try
        {
            packet = BuildMagicPacket(mac);
        }
        catch (FormatException)
        {
            return;
        }

        var sources = LocalIPv4Addresses().ToList();
        if (sources.Count == 0)
        {
            sources.Add(IPAddress.Any);
        }
        foreach (var source in sources)
        {
            try
            {
                using var udp = new UdpClient(new IPEndPoint(source, 0)) { EnableBroadcast = true };
                await udp.SendAsync(packet, new IPEndPoint(IPAddress.Broadcast, 9), ct);
            }
            catch (SocketException)
            {
            }
        }
    }

    internal static IEnumerable<IPAddress> LocalIPv4Addresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork);
}
