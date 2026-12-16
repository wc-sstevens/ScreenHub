using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ScreenHub.Core;

public enum KeypressResult
{
    Sent,
    /// <summary>The device answered 403: "Control by mobile apps" is limited or off in its settings.</summary>
    ControlBlockedByDevice,
    Failed,
}

public sealed record RokuApp(string Id, string Name, string? Type, string? Version);

public sealed class RokuDevice : INotifyPropertyChanged
{
    private bool? _isOnline;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Null until the first reachability check finishes.</summary>
    [JsonIgnore]
    public bool? IsOnline
    {
        get => _isOnline;
        set
        {
            if (_isOnline != value)
            {
                _isOnline = value;
                OnPropertyChanged();
            }
        }
    }

    [JsonIgnore]
    public string Host => Uri.TryCreate(Location, UriKind.Absolute, out var uri) ? uri.Host : Location;

    public void NotifyChanged() => OnPropertyChanged(string.Empty);

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Stable id used by groups, since a device's address can change.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Base ECP URL with a trailing slash, for example <c>http://192.168.1.20:8060/</c>.</summary>
    public string Location { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>True once the user renames the device, so scans stop overwriting the name.</summary>
    public bool CustomName { get; set; }
    public string? Udn { get; set; }
    public string? SerialNumber { get; set; }
    public string? ModelName { get; set; }
    public string? EthernetMac { get; set; }
    public string? WifiMac { get; set; }
    public bool IsTv { get; set; }
    public string? PowerMode { get; set; }
    public DateTimeOffset? LastSeen { get; set; }

    /// <summary>
    /// Folder path for grouping, with "/" between levels, for example "Courthouse/Floor 2".
    /// Empty means the device sits at the top level.
    /// </summary>
    public string Folder { get; set; } = "";

    public static string NormalizeFolder(string? folder) =>
        string.Join('/', (folder ?? "").Split('/', '\\').Select(p => p.Trim()).Where(p => p.Length > 0));

    public IEnumerable<string> Macs =>
        new[] { EthernetMac, WifiMac }.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!);

    public override string ToString() => string.IsNullOrEmpty(Name) ? Location : Name;

    public static string NormalizeLocation(string location)
    {
        var trimmed = location.Trim();
        if (!trimmed.Contains("://"))
        {
            trimmed = "http://" + trimmed;
        }
        var uri = new UriBuilder(trimmed);
        if (uri.Port is -1 or 80 && !trimmed.Contains(":80", StringComparison.Ordinal))
        {
            uri.Port = 8060;
        }
        uri.Path = "/";
        return uri.Uri.ToString();
    }
}

/// <summary>TVs controlled together, for example the screens of a video wall.</summary>
public sealed class TvGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public List<string> DeviceIds { get; set; } = new();

    public override string ToString() => Name;
}

public sealed record DeviceInfo
{
    public string? Udn { get; init; }
    public string? SerialNumber { get; init; }
    public string? FriendlyDeviceName { get; init; }
    public string? UserDeviceName { get; init; }
    public string? DefaultDeviceName { get; init; }
    public string? ModelName { get; init; }
    public string? FriendlyModelName { get; init; }
    public string? EthernetMac { get; init; }
    public string? WifiMac { get; init; }
    public string? PowerMode { get; init; }
    public bool IsTv { get; init; }
    public bool SupportsFindRemote { get; init; }
    public bool SupportsWakeOnWlan { get; init; }

    public string DisplayName =>
        FirstNonEmpty(UserDeviceName, FriendlyDeviceName, DefaultDeviceName, FriendlyModelName, ModelName) ?? "Roku device";

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
