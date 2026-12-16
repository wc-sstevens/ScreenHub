namespace ScreenHub.Core;

public sealed record GroupResult(IReadOnlyList<(RokuDevice Device, KeypressResult Result)> Results)
{
    public int Sent => Results.Count(r => r.Result == KeypressResult.Sent);
    public IEnumerable<RokuDevice> Failed => Results.Where(r => r.Result != KeypressResult.Sent).Select(r => r.Device);
    public bool AllSent => Results.Count > 0 && Sent == Results.Count;
}

/// <summary>Sends one command to every TV in a group at the same time.</summary>
public sealed class GroupController
{
    private readonly EcpClient _client;

    public GroupController(EcpClient client) => _client = client;

    public Task<GroupResult> SendKeyAsync(IEnumerable<RokuDevice> devices, string key, CancellationToken ct = default) =>
        key switch
        {
            // A toggle would flip TVs that are already out of step, so groups always use explicit power.
            RemoteKey.Power or RemoteKey.PowerOn => PowerOnAsync(devices, ct),
            RemoteKey.PowerOff => PowerOffAsync(devices, ct),
            _ => RunAsync(devices, d => _client.SendKeyAsync(d.Location, key, ct: ct)),
        };

    public Task<GroupResult> PowerOnAsync(IEnumerable<RokuDevice> devices, CancellationToken ct = default) =>
        RunAsync(devices, d => _client.PowerOnAsync(d, ct));

    public Task<GroupResult> PowerOffAsync(IEnumerable<RokuDevice> devices, CancellationToken ct = default) =>
        RunAsync(devices, d => _client.PowerOffAsync(d, ct));

    public Task<GroupResult> LaunchAppAsync(IEnumerable<RokuDevice> devices, string appId, CancellationToken ct = default) =>
        RunAsync(devices, d => _client.LaunchAppAsync(d.Location, appId, ct));

    public Task<GroupResult> TypeTextAsync(IEnumerable<RokuDevice> devices, string text, CancellationToken ct = default) =>
        RunAsync(devices, d => _client.TypeTextAsync(d.Location, text, ct));

    /// <summary>Apps installed on every member, in the first member's order.</summary>
    public async Task<IReadOnlyList<RokuApp>> CommonAppsAsync(IEnumerable<RokuDevice> devices, CancellationToken ct = default)
    {
        var lists = await Task.WhenAll(devices.Select(async d =>
        {
            try
            {
                return await _client.GetAppsAsync(d.Location, ct);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or EcpException or System.Xml.XmlException)
            {
                return null;
            }
        }));
        var answered = lists.Where(l => l is not null).Select(l => l!).ToList();
        if (answered.Count == 0)
        {
            return Array.Empty<RokuApp>();
        }
        var common = answered.Skip(1).Aggregate(
            answered[0].Select(a => a.Id).ToHashSet(),
            (ids, list) => { ids.IntersectWith(list.Select(a => a.Id)); return ids; });
        return answered[0].Where(a => common.Contains(a.Id)).ToList();
    }

    private static async Task<GroupResult> RunAsync(IEnumerable<RokuDevice> devices, Func<RokuDevice, Task<KeypressResult>> action)
    {
        var members = devices.ToList();
        var results = await Task.WhenAll(members.Select(async d =>
        {
            try
            {
                return (d, await action(d));
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                return (d, KeypressResult.Failed);
            }
        }));
        return new GroupResult(results);
    }
}
