using System.Text.Json;

namespace ScreenHub.Core;

/// <summary>Saved devices as JSON, by default under %APPDATA%\ScreenHub.</summary>
public sealed class DeviceStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public DeviceStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenHub", "devices.json");
    }

    public List<RokuDevice> Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new List<RokuDevice>();
            }
            return JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(_path))?.Devices ?? new List<RokuDevice>();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new List<RokuDevice>();
        }
    }

    public StoreState LoadState()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new StoreState();
            }
            var file = JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(_path));
            return new StoreState
            {
                Devices = file?.Devices ?? new List<RokuDevice>(),
                Folders = file?.Folders ?? new List<string>(),
                Groups = file?.Groups ?? new List<TvGroup>(),
                Selected = file?.Selected,
            };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new StoreState();
        }
    }

    public void SaveState(StoreState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var tmp = _path + ".tmp";
        var file = new StoreFile { Devices = state.Devices, Folders = state.Folders, Groups = state.Groups, Selected = state.Selected };
        File.WriteAllText(tmp, JsonSerializer.Serialize(file, Options));
        File.Move(tmp, _path, overwrite: true);
    }

    public string? LoadSelectedLocation()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(_path))?.Selected : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(IEnumerable<RokuDevice> devices, string? selectedLocation)
    {
        var previous = LoadState();
        SaveState(new StoreState { Devices = devices.ToList(), Folders = previous.Folders, Groups = previous.Groups, Selected = selectedLocation });
    }

    /// <summary>Adds or updates a device, matching on UDN, then serial number, then location.</summary>
    public static void Merge(List<RokuDevice> devices, RokuDevice incoming)
    {
        var existing = devices.FirstOrDefault(d =>
            (incoming.Udn is not null && d.Udn == incoming.Udn) ||
            (incoming.SerialNumber is not null && d.SerialNumber == incoming.SerialNumber) ||
            string.Equals(d.Location, incoming.Location, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            devices.Add(incoming);
            return;
        }
        existing.Location = incoming.Location;
        if (!existing.CustomName)
        {
            existing.Name = incoming.Name;
        }
        existing.Udn = incoming.Udn ?? existing.Udn;
        existing.SerialNumber = incoming.SerialNumber ?? existing.SerialNumber;
        existing.ModelName = incoming.ModelName ?? existing.ModelName;
        existing.EthernetMac = incoming.EthernetMac ?? existing.EthernetMac;
        existing.WifiMac = incoming.WifiMac ?? existing.WifiMac;
        existing.IsTv = incoming.IsTv;
        existing.PowerMode = incoming.PowerMode;
        existing.LastSeen = incoming.LastSeen ?? existing.LastSeen;
    }

    private sealed class StoreFile
    {
        public List<RokuDevice> Devices { get; set; } = new();
        public List<string> Folders { get; set; } = new();
        public List<TvGroup> Groups { get; set; } = new();
        public string? Selected { get; set; }
    }
}

public sealed class StoreState
{
    public List<RokuDevice> Devices { get; set; } = new();
    /// <summary>Folders the user created, including empty ones.</summary>
    public List<string> Folders { get; set; } = new();
    public List<TvGroup> Groups { get; set; } = new();
    /// <summary>Id of the selected device or group.</summary>
    public string? Selected { get; set; }

    public IEnumerable<RokuDevice> MembersOf(TvGroup group) =>
        group.DeviceIds.Select(id => Devices.FirstOrDefault(d => d.Id == id)).Where(d => d is not null).Select(d => d!);

    /// <summary>Drops group members whose device was removed.</summary>
    public void PruneGroups()
    {
        var ids = Devices.Select(d => d.Id).ToHashSet();
        foreach (var group in Groups)
        {
            group.DeviceIds.RemoveAll(id => !ids.Contains(id));
        }
    }
}
