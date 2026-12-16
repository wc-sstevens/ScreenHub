using System.Net;

namespace ScreenHub.Core;

/// <summary>Plain HTTP ECP client, a port of StatelessDeviceAPI.swift and DeviceApi.swift.</summary>
public sealed class EcpClient
{
    private readonly HttpClient _http;

    public EcpClient(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
    }

    public async Task<KeypressResult> SendKeyAsync(string location, string key, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        return await PostAsync($"{Base(location)}keypress/{key}", timeout ?? TimeSpan.FromSeconds(3), ct);
    }

    /// <summary>
    /// Power falls back to Wake-on-LAN when the device does not answer, since a Roku TV in
    /// deep standby stops serving ECP. A 403 means the device is awake and refusing control.
    /// </summary>
    public async Task<KeypressResult> TogglePowerAsync(RokuDevice device, CancellationToken ct = default)
    {
        var result = await SendKeyAsync(device.Location, RemoteKey.Power, TimeSpan.FromSeconds(1.1), ct);
        if (result != KeypressResult.Failed)
        {
            return result;
        }
        var macs = device.Macs.ToList();
        if (macs.Count == 0)
        {
            return KeypressResult.Failed;
        }
        foreach (var mac in macs)
        {
            await WakeOnLan.SendAsync(mac, ct);
        }
        return KeypressResult.Sent;
    }

    /// <summary>
    /// Explicit power on, so a group of TVs never ends up half on and half off the way a
    /// toggle can. A TV in deep standby does not answer, so fall back to Wake-on-LAN.
    /// </summary>
    public async Task<KeypressResult> PowerOnAsync(RokuDevice device, CancellationToken ct = default)
    {
        var result = await SendKeyAsync(device.Location, RemoteKey.PowerOn, TimeSpan.FromSeconds(1.5), ct);
        if (result != KeypressResult.Failed)
        {
            return result;
        }
        var macs = device.Macs.ToList();
        foreach (var mac in macs)
        {
            await WakeOnLan.SendAsync(mac, ct);
        }
        return macs.Count == 0 ? KeypressResult.Failed : KeypressResult.Sent;
    }

    public Task<KeypressResult> PowerOffAsync(RokuDevice device, CancellationToken ct = default) =>
        SendKeyAsync(device.Location, RemoteKey.PowerOff, TimeSpan.FromSeconds(2), ct);

    /// <summary>True when the device answers device-info, used for the online dot.</summary>
    public async Task<bool> IsOnlineAsync(string location, CancellationToken ct = default)
    {
        using var cts = Timeout(TimeSpan.FromSeconds(1.5), ct);
        try
        {
            using var response = await _http.GetAsync($"{Base(location)}query/device-info", HttpCompletionOption.ResponseHeadersRead, cts.Token);
            return response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Forbidden;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    public async Task<KeypressResult> TypeTextAsync(string location, string text, CancellationToken ct = default)
    {
        foreach (var c in text)
        {
            var result = await SendKeyAsync(location, RemoteKey.Literal(c), ct: ct);
            if (result != KeypressResult.Sent)
            {
                return result;
            }
        }
        return KeypressResult.Sent;
    }

    public Task<KeypressResult> LaunchAppAsync(string location, string appId, CancellationToken ct = default) =>
        PostAsync($"{Base(location)}launch/{Uri.EscapeDataString(appId)}", TimeSpan.FromSeconds(3), ct);

    public async Task<DeviceInfo> GetDeviceInfoAsync(string location, CancellationToken ct = default)
    {
        var xml = await GetStringAsync($"{Base(location)}query/device-info", TimeSpan.FromSeconds(2), ct);
        return EcpParser.ParseDeviceInfo(xml);
    }

    public async Task<IReadOnlyList<RokuApp>> GetAppsAsync(string location, CancellationToken ct = default)
    {
        var xml = await GetStringAsync($"{Base(location)}query/apps", TimeSpan.FromSeconds(4), ct);
        return EcpParser.ParseApps(xml);
    }

    public async Task<byte[]?> GetAppIconAsync(string location, string appId, CancellationToken ct = default)
    {
        using var cts = Timeout(TimeSpan.FromSeconds(4), ct);
        try
        {
            using var response = await _http.GetAsync($"{Base(location)}query/icon/{Uri.EscapeDataString(appId)}", cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }
            // Some apps answer with an empty image/* body when they have no icon.
            var bytes = await response.Content.ReadAsByteArrayAsync(cts.Token);
            return bytes.Length == 0 ? null : bytes;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Queries device-info and returns a device record, or null if nothing ECP answers.</summary>
    public async Task<RokuDevice?> ProbeAsync(string location, CancellationToken ct = default)
    {
        try
        {
            var normalized = RokuDevice.NormalizeLocation(location);
            var info = await GetDeviceInfoAsync(normalized, ct);
            return new RokuDevice
            {
                Location = normalized,
                Name = info.DisplayName,
                Udn = info.Udn,
                SerialNumber = info.SerialNumber,
                ModelName = info.FriendlyModelName ?? info.ModelName,
                EthernetMac = info.EthernetMac,
                WifiMac = info.WifiMac,
                IsTv = info.IsTv,
                PowerMode = info.PowerMode,
                LastSeen = DateTimeOffset.Now,
            };
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or EcpException or FormatException or System.Xml.XmlException or UriFormatException)
        {
            return null;
        }
    }

    private async Task<KeypressResult> PostAsync(string url, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = Timeout(timeout, ct);
        try
        {
            using var response = await _http.PostAsync(url, content: null, cts.Token);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return KeypressResult.ControlBlockedByDevice;
            }
            return response.IsSuccessStatusCode ? KeypressResult.Sent : KeypressResult.Failed;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            if (ct.IsCancellationRequested)
            {
                throw;
            }
            return KeypressResult.Failed;
        }
    }

    private async Task<string> GetStringAsync(string url, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = Timeout(timeout, ct);
        using var response = await _http.GetAsync(url, cts.Token);
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new EcpException(url, (int)response.StatusCode, controlBlocked: true);
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new EcpException(url, (int)response.StatusCode, controlBlocked: false);
        }
        return await response.Content.ReadAsStringAsync(cts.Token);
    }

    private static CancellationTokenSource Timeout(TimeSpan timeout, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        return cts;
    }

    private static string Base(string location) => location.EndsWith('/') ? location : location + "/";
}

public sealed class EcpException : Exception
{
    public EcpException(string endpoint, int statusCode, bool controlBlocked)
        : base(controlBlocked
            ? $"The device refused {endpoint}. Allow control by mobile apps in the Roku's settings."
            : $"{endpoint} answered HTTP {statusCode}")
    {
        Endpoint = endpoint;
        StatusCode = statusCode;
        ControlBlocked = controlBlocked;
    }

    public string Endpoint { get; }
    public int StatusCode { get; }
    public bool ControlBlocked { get; }
}
