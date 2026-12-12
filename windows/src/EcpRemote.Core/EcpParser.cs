using System.Xml.Linq;

namespace EcpRemote.Core;

public static class EcpParser
{
    public static DeviceInfo ParseDeviceInfo(string xml)
    {
        var root = XDocument.Parse(xml).Root ?? throw new FormatException("Empty device-info document");
        string? S(string name) => root.Element(name)?.Value.Trim();
        bool B(string name) => string.Equals(S(name), "true", StringComparison.OrdinalIgnoreCase);

        return new DeviceInfo
        {
            Udn = S("udn"),
            SerialNumber = S("serial-number"),
            FriendlyDeviceName = S("friendly-device-name"),
            UserDeviceName = S("user-device-name"),
            DefaultDeviceName = S("default-device-name"),
            ModelName = S("model-name"),
            FriendlyModelName = S("friendly-model-name"),
            EthernetMac = S("ethernet-mac"),
            WifiMac = S("wifi-mac"),
            PowerMode = S("power-mode"),
            IsTv = B("is-tv"),
            SupportsFindRemote = B("supports-find-remote"),
            SupportsWakeOnWlan = B("supports-wake-on-wlan"),
        };
    }

    public static IReadOnlyList<RokuApp> ParseApps(string xml)
    {
        var root = XDocument.Parse(xml).Root;
        if (root is null)
        {
            return Array.Empty<RokuApp>();
        }
        return root.Elements("app")
            .Select(e => new RokuApp(
                e.Attribute("id")?.Value ?? "",
                e.Value.Trim(),
                e.Attribute("type")?.Value,
                e.Attribute("version")?.Value))
            .Where(a => a.Id.Length > 0)
            .ToList();
    }

    /// <summary>Parses the headers of an SSDP response, keyed by upper-cased header name.</summary>
    public static IReadOnlyDictionary<string, string> ParseSsdpHeaders(string response)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in response.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }
            headers[line[..colon].Trim().ToUpperInvariant()] = line[(colon + 1)..].Trim();
        }
        return headers;
    }
}
