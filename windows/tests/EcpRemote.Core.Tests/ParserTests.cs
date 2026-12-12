using Xunit;

namespace EcpRemote.Core.Tests;

public class ParserTests
{
    [Fact]
    public void ParsesApps()
    {
        const string xml = """
            <apps>
              <app id="12" type="appl" version="5.1.0">Netflix</app>
              <app id="tvinput.hdmi1" type="tvin" version="1.0.0">HDMI 1</app>
              <app id="" type="appl">Broken</app>
            </apps>
            """;

        var apps = EcpParser.ParseApps(xml);

        Assert.Equal(2, apps.Count);
        Assert.Equal(new RokuApp("12", "Netflix", "appl", "5.1.0"), apps[0]);
        Assert.Equal("tvin", apps[1].Type);
    }

    [Fact]
    public void ParsesSsdpResponse()
    {
        const string response =
            "HTTP/1.1 200 OK\r\nCache-Control: max-age=3600\r\nST: roku:ecp\r\n" +
            "LOCATION: http://192.168.1.134:8060/\r\nUSN: uuid:roku:ecp:P0A070000007\r\n\r\n";

        var headers = EcpParser.ParseSsdpHeaders(response);

        Assert.Equal("http://192.168.1.134:8060/", headers["LOCATION"]);
        Assert.Equal("uuid:roku:ecp:P0A070000007", headers["usn"]);
    }

    [Fact]
    public void DisplayNameFallsBack()
    {
        var info = EcpParser.ParseDeviceInfo("<device-info><model-name>3930X</model-name></device-info>");
        Assert.Equal("3930X", info.DisplayName);
    }

    [Theory]
    [InlineData("192.168.1.80", "http://192.168.1.80:8060/")]
    [InlineData("192.168.1.80:8060", "http://192.168.1.80:8060/")]
    [InlineData("http://192.168.1.80:8060/query/apps", "http://192.168.1.80:8060/")]
    [InlineData(" roku.local ", "http://roku.local:8060/")]
    public void NormalizesLocations(string input, string expected)
    {
        Assert.Equal(expected, RokuDevice.NormalizeLocation(input));
    }

    [Fact]
    public void BuildsMagicPacket()
    {
        var packet = WakeOnLan.BuildMagicPacket("d8:31:34:a3:d8:a5");

        Assert.Equal(102, packet.Length);
        Assert.All(packet.Take(6), b => Assert.Equal(0xFF, b));
        Assert.Equal(new byte[] { 0xd8, 0x31, 0x34, 0xa3, 0xd8, 0xa5 }, packet.Skip(96));
    }

    [Fact]
    public void LiteralKeysAreUrlEncoded()
    {
        Assert.Equal("Lit_a", RemoteKey.Literal('a'));
        Assert.Equal("Lit_%2F", RemoteKey.Literal('/'));
        Assert.Equal("Lit_%C3%A9", RemoteKey.Literal('é'));
    }

    [Fact]
    public void StoreRoundTripsAndMergesBySerial()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new DeviceStore(path);
            var devices = new List<RokuDevice> { new() { Location = "http://10.0.0.5:8060/", Name = "Old", SerialNumber = "S1" } };
            DeviceStore.Merge(devices, new RokuDevice { Location = "http://10.0.0.7:8060/", Name = "Lobby", SerialNumber = "S1" });
            store.Save(devices, devices[0].Location);

            var loaded = store.Load();

            Assert.Single(loaded);
            Assert.Equal("Lobby", loaded[0].Name);
            Assert.Equal("http://10.0.0.7:8060/", loaded[0].Location);
            Assert.Equal("http://10.0.0.7:8060/", store.LoadSelectedLocation());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
