using System.Net;
using Xunit;

namespace EcpRemote.Core.Tests;

public class EcpClientTests
{
    private const string Location = "http://10.0.0.5:8060/";

    private const string DeviceInfoXml = """
        <?xml version="1.0" encoding="UTF-8" ?>
        <device-info>
          <udn>29380007-0800-1025-80a4-d83134a3d8a5</udn>
          <serial-number>X01900ABCDEF</serial-number>
          <vendor-name>Roku</vendor-name>
          <model-name>7000X</model-name>
          <friendly-model-name>Roku TV</friendly-model-name>
          <wifi-mac>d8:31:34:a3:d8:a5</wifi-mac>
          <ethernet-mac>d8:31:34:a3:d8:a6</ethernet-mac>
          <user-device-name>Conference Room</user-device-name>
          <friendly-device-name>Conference Room</friendly-device-name>
          <is-tv>true</is-tv>
          <power-mode>PowerOn</power-mode>
          <supports-find-remote>false</supports-find-remote>
        </device-info>
        """;

    [Fact]
    public async Task SendKeyPostsToKeypressEndpoint()
    {
        var handler = FakeHandler.Status(HttpStatusCode.OK);
        var client = new EcpClient(new HttpClient(handler));

        var result = await client.SendKeyAsync(Location, RemoteKey.Home);

        Assert.Equal(KeypressResult.Sent, result);
        Assert.Equal((HttpMethod.Post, "http://10.0.0.5:8060/keypress/Home"), handler.Requests.Single());
    }

    [Fact]
    public async Task ForbiddenMeansControlBlocked()
    {
        var client = new EcpClient(new HttpClient(FakeHandler.Status(HttpStatusCode.Forbidden)));
        Assert.Equal(KeypressResult.ControlBlockedByDevice, await client.SendKeyAsync(Location, RemoteKey.Up));
    }

    [Fact]
    public async Task UnreachableDeviceFails()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("refused"));
        var client = new EcpClient(new HttpClient(handler));
        Assert.Equal(KeypressResult.Failed, await client.SendKeyAsync(Location, RemoteKey.Up));
    }

    [Fact]
    public async Task TypeTextSendsLiteralsInOrder()
    {
        var handler = FakeHandler.Status(HttpStatusCode.OK);
        var client = new EcpClient(new HttpClient(handler));

        await client.TypeTextAsync(Location, "a &");

        Assert.Equal(
            new[] { "keypress/Lit_a", "keypress/Lit_%20", "keypress/Lit_%26" },
            handler.Requests.Select(r => r.Url.Replace(Location, "")));
    }

    [Fact]
    public async Task LaunchPostsToLaunchEndpoint()
    {
        var handler = FakeHandler.Status(HttpStatusCode.NoContent);
        var client = new EcpClient(new HttpClient(handler));

        Assert.Equal(KeypressResult.Sent, await client.LaunchAppAsync(Location, "12"));
        Assert.Equal("http://10.0.0.5:8060/launch/12", handler.Requests.Single().Url);
    }

    [Fact]
    public async Task ProbeBuildsDeviceFromDeviceInfo()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(DeviceInfoXml) });
        var client = new EcpClient(new HttpClient(handler));

        var device = await client.ProbeAsync("10.0.0.5");

        Assert.NotNull(device);
        Assert.Equal(Location, device!.Location);
        Assert.Equal("Conference Room", device.Name);
        Assert.Equal("X01900ABCDEF", device.SerialNumber);
        Assert.True(device.IsTv);
        Assert.Equal(new[] { "d8:31:34:a3:d8:a6", "d8:31:34:a3:d8:a5" }, device.Macs);
        Assert.Equal("http://10.0.0.5:8060/query/device-info", handler.Requests.Single().Url);
    }

    [Fact]
    public async Task ProbeReturnsNullForNonRoku()
    {
        var client = new EcpClient(new HttpClient(FakeHandler.Status(HttpStatusCode.NotFound)));
        Assert.Null(await client.ProbeAsync("10.0.0.9"));
    }

    [Fact]
    public async Task PowerFallsBackToWakeOnLanWhenUnreachable()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("timeout"));
        var client = new EcpClient(new HttpClient(handler));
        var device = new RokuDevice { Location = Location, WifiMac = "d8:31:34:a3:d8:a5" };

        Assert.Equal(KeypressResult.Sent, await client.TogglePowerAsync(device));
        Assert.Equal("http://10.0.0.5:8060/keypress/Power", handler.Requests.Single().Url);
    }

    [Fact]
    public async Task PowerDoesNotWakeWhenDeviceRefuses()
    {
        var client = new EcpClient(new HttpClient(FakeHandler.Status(HttpStatusCode.Forbidden)));
        var device = new RokuDevice { Location = Location, WifiMac = "d8:31:34:a3:d8:a5" };

        Assert.Equal(KeypressResult.ControlBlockedByDevice, await client.TogglePowerAsync(device));
    }
}
