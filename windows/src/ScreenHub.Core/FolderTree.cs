namespace ScreenHub.Core;

public sealed class FolderNode
{
    public FolderNode(string name, string path)
    {
        Name = name;
        Path = path;
    }

    public string Name { get; }
    /// <summary>Full folder path, empty for the root.</summary>
    public string Path { get; }
    public List<FolderNode> Folders { get; } = new();
    public List<RokuDevice> Devices { get; } = new();

    public int DeviceCount => Devices.Count + Folders.Sum(f => f.DeviceCount);

    /// <summary>Child folders first, then devices, each sorted by name.</summary>
    public IEnumerable<object> Children => Folders.Cast<object>().Concat(Devices);
}

public static class FolderTree
{
    /// <summary>
    /// Builds a tree from each device's <see cref="RokuDevice.Folder"/> path. Empty folders listed in
    /// <paramref name="extraFolders"/> are kept so a folder can exist before anything is moved into it.
    /// </summary>
    public static FolderNode Build(IEnumerable<RokuDevice> devices, IEnumerable<string>? extraFolders = null, string? filter = null)
    {
        var root = new FolderNode("", "");
        var hasFilter = !string.IsNullOrWhiteSpace(filter);

        if (!hasFilter)
        {
            foreach (var folder in extraFolders ?? Enumerable.Empty<string>())
            {
                Ensure(root, RokuDevice.NormalizeFolder(folder));
            }
        }

        foreach (var device in devices)
        {
            var folder = RokuDevice.NormalizeFolder(device.Folder);
            if (hasFilter && !Matches(device, folder, filter!))
            {
                continue;
            }
            Ensure(root, folder).Devices.Add(device);
        }

        Sort(root);
        return root;
    }

    public static IEnumerable<string> AllFolderPaths(FolderNode node)
    {
        foreach (var child in node.Folders)
        {
            yield return child.Path;
            foreach (var path in AllFolderPaths(child))
            {
                yield return path;
            }
        }
    }

    private static bool Matches(RokuDevice device, string folder, string filter) =>
        device.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
        folder.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
        device.Location.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private static FolderNode Ensure(FolderNode root, string path)
    {
        var node = root;
        if (path.Length == 0)
        {
            return node;
        }
        var soFar = "";
        foreach (var part in path.Split('/'))
        {
            soFar = soFar.Length == 0 ? part : soFar + "/" + part;
            var next = node.Folders.FirstOrDefault(f => string.Equals(f.Name, part, StringComparison.OrdinalIgnoreCase));
            if (next is null)
            {
                next = new FolderNode(part, soFar);
                node.Folders.Add(next);
            }
            node = next;
        }
        return node;
    }

    private static void Sort(FolderNode node)
    {
        node.Folders.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        node.Devices.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        foreach (var child in node.Folders)
        {
            Sort(child);
        }
    }
}
