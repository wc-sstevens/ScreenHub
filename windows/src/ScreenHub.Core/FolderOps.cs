namespace ScreenHub.Core;

public static class FolderOps
{
    /// <summary>Moves a folder and everything under it to <paramref name="newPath"/>.</summary>
    public static void Rename(StoreState state, string oldPath, string newPath)
    {
        oldPath = RokuDevice.NormalizeFolder(oldPath);
        newPath = RokuDevice.NormalizeFolder(newPath);
        if (oldPath.Length == 0)
        {
            return;
        }
        foreach (var device in state.Devices)
        {
            device.Folder = Reparent(RokuDevice.NormalizeFolder(device.Folder), oldPath, newPath);
        }
        state.Folders = state.Folders
            .Select(f => Reparent(RokuDevice.NormalizeFolder(f), oldPath, newPath))
            .Where(f => f.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Removes a folder. Its TVs and subfolders move up to the folder's parent.</summary>
    public static void Delete(StoreState state, string path)
    {
        path = RokuDevice.NormalizeFolder(path);
        var slash = path.LastIndexOf('/');
        var parent = slash < 0 ? "" : path[..slash];
        foreach (var device in state.Devices)
        {
            device.Folder = Reparent(RokuDevice.NormalizeFolder(device.Folder), path, parent);
        }
        state.Folders = state.Folders
            .Select(RokuDevice.NormalizeFolder)
            .Where(f => !string.Equals(f, path, StringComparison.OrdinalIgnoreCase))
            .Select(f => Reparent(f, path, parent))
            .Where(f => f.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Reparent(string folder, string oldPath, string newPath)
    {
        if (string.Equals(folder, oldPath, StringComparison.OrdinalIgnoreCase))
        {
            return newPath;
        }
        if (folder.StartsWith(oldPath + "/", StringComparison.OrdinalIgnoreCase))
        {
            var rest = folder[(oldPath.Length + 1)..];
            return newPath.Length == 0 ? rest : newPath + "/" + rest;
        }
        return folder;
    }
}
