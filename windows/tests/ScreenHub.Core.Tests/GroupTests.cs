using System.Net;
using Xunit;

namespace ScreenHub.Core.Tests;

public class GroupTests
{
    private static RokuDevice D(int n) => new() { Name = $"TV {n}", Location = $"http://10.0.0.{n}:8060/" };

    [Fact]
    public async Task SendsKeyToEveryMember()
    {
        var handler = FakeHandler.Status(HttpStatusCode.OK);
        var group = new GroupController(new EcpClient(new HttpClient(handler)));

        var result = await group.SendKeyAsync(new[] { D(1), D(2), D(3), D(4) }, RemoteKey.Home);

        Assert.True(result.AllSent);
        Assert.Equal(
            new[] { 1, 2, 3, 4 }.Select(n => $"http://10.0.0.{n}:8060/keypress/Home"),
            handler.Requests.Select(r => r.Url).OrderBy(u => u));
    }

    [Fact]
    public async Task PowerIsExplicitForGroups()
    {
        var handler = FakeHandler.Status(HttpStatusCode.OK);
        var group = new GroupController(new EcpClient(new HttpClient(handler)));

        await group.SendKeyAsync(new[] { D(1), D(2) }, RemoteKey.Power);
        await group.PowerOffAsync(new[] { D(1), D(2) });

        var keys = handler.Requests.Select(r => r.Url[(r.Url.LastIndexOf('/') + 1)..]).ToList();
        Assert.Equal(new[] { "PowerOn", "PowerOn", "PowerOff", "PowerOff" }, keys);
    }

    [Fact]
    public async Task ReportsWhichMembersFailed()
    {
        var handler = new FakeHandler(r => r.RequestUri!.Host == "10.0.0.2"
            ? new HttpResponseMessage(HttpStatusCode.Forbidden)
            : new HttpResponseMessage(HttpStatusCode.OK));
        var group = new GroupController(new EcpClient(new HttpClient(handler)));

        var result = await group.SendKeyAsync(new[] { D(1), D(2), D(3) }, RemoteKey.Up);

        Assert.Equal(2, result.Sent);
        Assert.Equal("TV 2", result.Failed.Single().Name);
    }

    [Fact]
    public async Task CommonAppsAreTheIntersection()
    {
        var handler = new FakeHandler(r => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(r.RequestUri!.Host == "10.0.0.1"
                ? "<apps><app id=\"12\">Netflix</app><app id=\"837\">YouTube</app><app id=\"2285\">Hulu</app></apps>"
                : "<apps><app id=\"2285\">Hulu</app><app id=\"12\">Netflix</app></apps>"),
        });
        var group = new GroupController(new EcpClient(new HttpClient(handler)));

        var apps = await group.CommonAppsAsync(new[] { D(1), D(2) });

        Assert.Equal(new[] { "Netflix", "Hulu" }, apps.Select(a => a.Name));
    }

    [Fact]
    public void StoreKeepsGroupsAndPrunesRemovedDevices()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var a = D(1);
            var b = D(2);
            var state = new StoreState { Devices = { a, b }, Groups = { new TvGroup { Name = "Video wall", DeviceIds = { a.Id, b.Id } } } };
            state.Devices.Remove(b);
            state.PruneGroups();
            new DeviceStore(path).SaveState(state);

            var loaded = new DeviceStore(path).LoadState();

            var group = loaded.Groups.Single();
            Assert.Equal("Video wall", group.Name);
            Assert.Equal(new[] { a.Id }, group.DeviceIds);
            Assert.Equal(a.Id, loaded.MembersOf(group).Single().Id);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MergeKeepsDeviceId()
    {
        var devices = new List<RokuDevice> { new() { Id = "keep", SerialNumber = "S1", Location = "http://10.0.0.1:8060/" } };
        DeviceStore.Merge(devices, new RokuDevice { SerialNumber = "S1", Location = "http://10.0.0.9:8060/" });
        Assert.Equal("keep", devices.Single().Id);
    }
}
