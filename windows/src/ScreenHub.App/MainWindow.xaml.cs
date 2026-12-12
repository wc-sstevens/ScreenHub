using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenHub.Core;

namespace ScreenHub.App;

public partial class MainWindow : Window
{
    private readonly EcpClient _client = new();
    private readonly DeviceStore _store = new();
    private readonly StoreState _state;
    private RokuDevice? _selected;
    private object? _menuTarget;
    private CancellationTokenSource? _appsLoad;

    private static readonly Dictionary<Key, string> KeyMap = new()
    {
        [Key.Up] = RemoteKey.Up,
        [Key.Down] = RemoteKey.Down,
        [Key.Left] = RemoteKey.Left,
        [Key.Right] = RemoteKey.Right,
        [Key.Enter] = RemoteKey.Select,
        [Key.Escape] = RemoteKey.Back,
        [Key.Back] = RemoteKey.Back,
        [Key.H] = RemoteKey.Home,
        [Key.P] = RemoteKey.Power,
        [Key.Space] = RemoteKey.PlayPause,
        [Key.OemComma] = RemoteKey.Rewind,
        [Key.OemPeriod] = RemoteKey.FastForward,
        [Key.OemMinus] = RemoteKey.VolumeDown,
        [Key.Subtract] = RemoteKey.VolumeDown,
        [Key.OemPlus] = RemoteKey.VolumeUp,
        [Key.Add] = RemoteKey.VolumeUp,
        [Key.M] = RemoteKey.VolumeMute,
        [Key.Multiply] = RemoteKey.Info,
    };

    public MainWindow()
    {
        InitializeComponent();
        _state = _store.LoadState();
        RefreshTree();
        var selected = _state.Devices.FirstOrDefault(d => d.Location == _state.Selected) ?? _state.Devices.FirstOrDefault();
        if (selected is not null)
        {
            SelectDevice(selected);
        }
        Loaded += async (_, _) =>
        {
            if (_state.Devices.Count == 0)
            {
                await ScanAsync();
            }
        };
    }

    private void Save()
    {
        _state.Selected = _selected?.Location;
        try
        {
            _store.SaveState(_state);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            SetStatus($"Could not save devices: {e.Message}");
        }
    }

    private void RefreshTree()
    {
        var root = FolderTree.Build(_state.Devices, _state.Folders, SearchBox.Text);
        DeviceTree.ItemsSource = root.Children.ToList();
    }

    private void SetStatus(string text) => StatusText.Text = text;

    private void SelectDevice(RokuDevice device)
    {
        _selected = device;
        DeviceTitle.Text = device.Name;
        var folder = string.IsNullOrEmpty(device.Folder) ? "" : $"{device.Folder}  ·  ";
        DeviceSubtitle.Text = $"{folder}{device.ModelName ?? "Roku"}  ·  {device.Location}";
        RemotePanel.IsEnabled = true;
        InputsPanel.Visibility = device.IsTv ? Visibility.Visible : Visibility.Collapsed;
        Save();
        _ = LoadAppsAsync(device);
    }

    private async Task LoadAppsAsync(RokuDevice device)
    {
        _appsLoad?.Cancel();
        var cts = _appsLoad = new CancellationTokenSource();
        AppsList.ItemsSource = null;
        try
        {
            var apps = await _client.GetAppsAsync(device.Location, cts.Token);
            var tiles = new List<AppTile>();
            foreach (var app in apps.Where(a => a.Type != "tvin" && a.Type != "menu"))
            {
                var icon = await _client.GetAppIconAsync(device.Location, app.Id, cts.Token);
                tiles.Add(new AppTile(app.Id, app.Name, icon));
                if (cts.IsCancellationRequested)
                {
                    return;
                }
                AppsList.ItemsSource = tiles.ToList();
            }
            SetStatus($"Connected to {device.Name}");
        }
        catch (EcpException e) when (e.ControlBlocked)
        {
            SetStatus($"{device.Name} limits control by apps. Set Settings > System > Advanced system settings > Control by mobile apps to Permissive on the TV to list apps.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or EcpException or System.Xml.XmlException)
        {
            if (!cts.IsCancellationRequested)
            {
                SetStatus($"{device.Name} is not responding. It may be off or on another network.");
            }
        }
    }

    private async Task SendKeyAsync(string key)
    {
        if (_selected is null)
        {
            return;
        }
        var result = key == RemoteKey.Power
            ? await _client.TogglePowerAsync(_selected)
            : await _client.SendKeyAsync(_selected.Location, key);
        ReportResult(result, key);
    }

    private void ReportResult(KeypressResult result, string what)
    {
        SetStatus(result switch
        {
            KeypressResult.Sent => $"Sent {what} to {_selected?.Name}",
            KeypressResult.ControlBlockedByDevice =>
                $"{_selected?.Name} refused the command. On the TV, set Control by mobile apps to Permissive.",
            _ => $"Could not reach {_selected?.Name}.",
        });
    }

    private async void Key_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key })
        {
            await SendKeyAsync(key);
        }
    }

    private async void App_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || sender is not Button { Tag: string appId })
        {
            return;
        }
        var result = await _client.LaunchAppAsync(_selected.Location, appId);
        var name = (AppsList.ItemsSource as IEnumerable<AppTile>)?.FirstOrDefault(a => a.Id == appId)?.Name ?? appId;
        ReportResult(result, name);
    }

    private async void SendText_Click(object sender, RoutedEventArgs e) => await SendTextAsync();

    private async void TextEntry_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SendTextAsync();
        }
    }

    private async Task SendTextAsync()
    {
        if (_selected is null || TextEntry.Text.Length == 0)
        {
            return;
        }
        var text = TextEntry.Text;
        var result = await _client.TypeTextAsync(_selected.Location, text);
        if (result == KeypressResult.Sent)
        {
            TextEntry.Clear();
        }
        ReportResult(result, $"\"{text}\"");
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox || Keyboard.Modifiers != ModifierKeys.None || _selected is null)
        {
            return;
        }
        if (KeyMap.TryGetValue(e.Key, out var key))
        {
            e.Handled = true;
            await SendKeyAsync(key);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshTree();

    private void DeviceTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is RokuDevice device && device != _selected)
        {
            SelectDevice(device);
        }
    }

    private void DeviceTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source is not null and not TreeViewItem)
        {
            source = VisualTreeHelper.GetParent(source);
        }
        _menuTarget = (source as TreeViewItem)?.DataContext;
    }

    private void TreeMenu_Opened(object sender, RoutedEventArgs e)
    {
        var isDevice = _menuTarget is RokuDevice;
        var isFolder = _menuTarget is FolderNode;
        MenuMove.Visibility = MenuRenameDevice.Visibility = MenuRemoveDevice.Visibility =
            isDevice ? Visibility.Visible : Visibility.Collapsed;
        MenuNewSubfolder.Visibility = MenuRenameFolder.Visibility = MenuDeleteFolder.Visibility =
            isFolder ? Visibility.Visible : Visibility.Collapsed;
        if (!isDevice && !isFolder)
        {
            TreeMenu.IsOpen = false;
        }
    }

    private IEnumerable<string> KnownFolders() =>
        FolderTree.AllFolderPaths(FolderTree.Build(_state.Devices, _state.Folders));

    private void MoveToFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not RokuDevice device)
        {
            return;
        }
        var answer = PromptWindow.Ask(this, "Move to folder",
            "Folder for this TV. Use / for subfolders, for example Courthouse/Floor 2. Leave empty for the top level.",
            device.Folder, KnownFolders());
        if (answer is null)
        {
            return;
        }
        device.Folder = RokuDevice.NormalizeFolder(answer);
        Save();
        RefreshTree();
        if (device == _selected)
        {
            SelectDevice(device);
        }
    }

    private void RenameDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not RokuDevice device)
        {
            return;
        }
        var answer = PromptWindow.Ask(this, "Rename device", "Name shown in this app:", device.Name);
        if (string.IsNullOrWhiteSpace(answer))
        {
            return;
        }
        device.Name = answer;
        device.CustomName = true;
        Save();
        RefreshTree();
        if (device == _selected)
        {
            DeviceTitle.Text = device.Name;
        }
    }

    private void RemoveDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not RokuDevice device)
        {
            return;
        }
        if (MessageBox.Show(this, $"Remove {device.Name}? A network scan can add it again.", "Remove device",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
        {
            return;
        }
        _state.Devices.Remove(device);
        if (device == _selected)
        {
            _selected = null;
            RemotePanel.IsEnabled = false;
            DeviceTitle.Text = "No device selected";
            DeviceSubtitle.Text = "";
            AppsList.ItemsSource = null;
        }
        Save();
        RefreshTree();
    }

    private void NewFolder_Click(object sender, RoutedEventArgs e) => CreateFolder("");

    private void NewSubfolder_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is FolderNode folder)
        {
            CreateFolder(folder.Path + "/");
        }
    }

    private void CreateFolder(string prefix)
    {
        var answer = PromptWindow.Ask(this, "New folder", "Folder name. Use / for subfolders, for example Annex/Floor 1.", prefix);
        var path = RokuDevice.NormalizeFolder(answer);
        if (path.Length == 0)
        {
            return;
        }
        if (!_state.Folders.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            _state.Folders.Add(path);
        }
        Save();
        RefreshTree();
    }

    private void RenameFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not FolderNode folder)
        {
            return;
        }
        var answer = PromptWindow.Ask(this, "Rename folder", "New path for this folder and everything in it:", folder.Path);
        var newPath = RokuDevice.NormalizeFolder(answer);
        if (answer is null || newPath.Length == 0)
        {
            return;
        }
        FolderOps.Rename(_state, folder.Path, newPath);
        Save();
        RefreshTree();
    }

    private void DeleteFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not FolderNode folder)
        {
            return;
        }
        FolderOps.Delete(_state, folder.Path);
        Save();
        RefreshTree();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async Task ScanAsync()
    {
        ScanButton.IsEnabled = false;
        SetStatus("Scanning the network for Roku devices...");
        try
        {
            var locations = await SsdpDiscovery.SearchAsync(TimeSpan.FromSeconds(4));
            var probes = await Task.WhenAll(locations.Select(l => _client.ProbeAsync(l)));
            var found = probes.Where(d => d is not null).Select(d => d!).ToList();
            foreach (var device in found)
            {
                DeviceStore.Merge(_state.Devices, device);
            }
            Save();
            RefreshTree();
            SetStatus(found.Count == 0
                ? "No devices answered. Make sure this PC is on the same network as the TVs, or add one by IP."
                : $"Found {found.Count} device(s).");
            if (_selected is null && _state.Devices.Count > 0)
            {
                SelectDevice(_state.Devices[0]);
            }
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private async void AddByIp_Click(object sender, RoutedEventArgs e)
    {
        var answer = PromptWindow.Ask(this, "Add by IP", "IP address or host name of the Roku (port 8060 is assumed):");
        if (string.IsNullOrWhiteSpace(answer))
        {
            return;
        }
        SetStatus($"Checking {answer}...");
        var device = await _client.ProbeAsync(answer);
        if (device is null)
        {
            SetStatus($"Nothing at {answer} answered as a Roku. Check the address and that the TV is on.");
            return;
        }
        DeviceStore.Merge(_state.Devices, device);
        Save();
        RefreshTree();
        SelectDevice(_state.Devices.First(d => d.Location == device.Location));
    }
}
