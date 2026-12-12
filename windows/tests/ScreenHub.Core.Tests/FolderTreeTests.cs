using Xunit;

namespace ScreenHub.Core.Tests;

public class FolderTreeTests
{
    private static RokuDevice D(string name, string folder) => new() { Name = name, Folder = folder, Location = $"http://{name}:8060/" };

    [Fact]
    public void GroupsDevicesIntoNestedFolders()
    {
        var root = FolderTree.Build(new[]
        {
            D("Lobby", "Courthouse"),
            D("Courtroom 2", "Courthouse/Floor 2"),
            D("Break Room", "annex"),
            D("Spare", ""),
        });

        Assert.Equal(new[] { "annex", "Courthouse" }, root.Folders.Select(f => f.Name));
        Assert.Equal("Spare", root.Devices.Single().Name);
        var courthouse = root.Folders[1];
        Assert.Equal(2, courthouse.DeviceCount);
        Assert.Equal("Courthouse/Floor 2", courthouse.Folders.Single().Path);
    }

    [Fact]
    public void FolderNamesMatchCaseInsensitively()
    {
        var root = FolderTree.Build(new[] { D("A", "Annex"), D("B", "annex ") });
        Assert.Equal(2, root.Folders.Single().Devices.Count);
    }

    [Fact]
    public void KeepsEmptyFoldersAndListsPaths()
    {
        var root = FolderTree.Build(Array.Empty<RokuDevice>(), new[] { "Jail/Pod A", "Annex" });
        Assert.Equal(new[] { "Annex", "Jail", "Jail/Pod A" }, FolderTree.AllFolderPaths(root));
    }

    [Fact]
    public void FilterMatchesDeviceOrFolderName()
    {
        var devices = new[] { D("Lobby", "Courthouse"), D("Lobby", "Annex"), D("Kitchen", "Annex") };

        Assert.Equal(2, FolderTree.Build(devices, filter: "lobby").DeviceCount);
        Assert.Equal(2, FolderTree.Build(devices, filter: "annex").DeviceCount);
    }

    [Theory]
    [InlineData(" Courthouse / Floor 2 ", "Courthouse/Floor 2")]
    [InlineData("a\\b//c", "a/b/c")]
    [InlineData(null, "")]
    public void NormalizesFolderPaths(string? input, string expected)
    {
        Assert.Equal(expected, RokuDevice.NormalizeFolder(input));
    }
}

public class FolderOpsTests
{
    private static StoreState State() => new()
    {
        Devices = new List<RokuDevice>
        {
            new() { Name = "Lobby", Folder = "Courthouse" },
            new() { Name = "Room 2", Folder = "Courthouse/Floor 2" },
            new() { Name = "Kitchen", Folder = "Courthouse Annex" },
        },
        Folders = new List<string> { "Courthouse/Floor 3" },
    };

    [Fact]
    public void RenameMovesSubtreeOnly()
    {
        var state = State();
        FolderOps.Rename(state, "Courthouse", "Main/Courthouse");

        Assert.Equal(new[] { "Main/Courthouse", "Main/Courthouse/Floor 2", "Courthouse Annex" }, state.Devices.Select(d => d.Folder));
        Assert.Equal(new[] { "Main/Courthouse/Floor 3" }, state.Folders);
    }

    [Fact]
    public void DeleteMovesContentsToParent()
    {
        var state = State();
        FolderOps.Delete(state, "Courthouse");

        Assert.Equal(new[] { "", "Floor 2", "Courthouse Annex" }, state.Devices.Select(d => d.Folder));
        Assert.Equal(new[] { "Floor 3" }, state.Folders);
    }

    [Fact]
    public void MergeKeepsCustomNameAndFolder()
    {
        var devices = new List<RokuDevice> { new() { Name = "Jury Room", CustomName = true, Folder = "Courthouse", SerialNumber = "S1" } };
        DeviceStore.Merge(devices, new RokuDevice { Name = "Roku TV", SerialNumber = "S1", Location = "http://10.0.0.8:8060/" });

        Assert.Equal("Jury Room", devices[0].Name);
        Assert.Equal("Courthouse", devices[0].Folder);
        Assert.Equal("http://10.0.0.8:8060/", devices[0].Location);
    }
}
