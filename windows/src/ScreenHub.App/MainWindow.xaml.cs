using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ScreenHub.Core;

namespace ScreenHub.App;

public partial class MainWindow : Window
{
    private readonly EcpClient _client = new();
    private readonly GroupController _groups;
    private readonly DeviceStore _store = new();
    private readonly StoreState _state;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private readonly HashSet<string> _collapsedFolders = new(StringComparer.OrdinalIgnoreCase);
    private RokuDevice? _selected;
    private TvGroup? _selectedGroup;
    private object? _menuTarget;
    private CancellationTokenSource? _appsLoad;
    private List<AppTile> _tiles = new();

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
        App.UseDarkTitleBar(this);
        _groups = new GroupController(_client);
        _state = _store.LoadState();
        _state.PruneGroups();
        RefreshTree();

        var group = _state.Groups.FirstOrDefault(g => g.Id == _state.Selected);
        var device = _state.Devices.FirstOrDefault(d => d.Id == _state.Selected || d.Location == _state.Selected);
        if (group is not null)
        {
            SelectGroup(group);
        }
        else if ((device ?? _state.Devices.FirstOrDefault()) is { } first)
        {
            SelectDevice(first);
        }

        _statusTimer.Tick += async (_, _) => await RefreshOnlineAsync();
        Loaded += async (_, _) =>
        {
            _statusTimer.Start();
            if (_state.Devices.Count == 0)
            {
                await ScanAsync();
            }
            await RefreshOnlineAsync();
        };
    }

    private void Save()
    {
        _state.Selected = _selectedGroup?.Id ?? _selected?.Id;
        try
        {
            _store.SaveState(_state);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Could not save: {e.Message}");
        }
    }

    private void RefreshTree()
    {
        var items = new List<object>();
        if (_state.Groups.Count > 0)
        {
            items.Add(new SectionLabel("GROUPS"));
            items.AddRange(_state.Groups
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => new GroupItem(g, _state.MembersOf(g).ToList())));
            items.Add(new SectionLabel("TVS"));
        }
        items.AddRange(FolderTree.Build(_state.Devices, _state.Folders, SearchBox.Text).Children);
        DeviceTree.ItemsSource = items;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, RestoreTreeState);
    }

    /// <summary>Re-applies collapsed folders and the selection after the tree is rebuilt.</summary>
    private void RestoreTreeState()
    {
        foreach (var container in AllContainers(DeviceTree))
        {
            switch (container.DataContext)
            {
                case FolderNode folder:
                    container.IsExpanded = !_collapsedFolders.Contains(folder.Path);
                    container.Expanded -= Folder_ExpandedChanged;
                    container.Collapsed -= Folder_ExpandedChanged;
                    container.Expanded += Folder_ExpandedChanged;
                    container.Collapsed += Folder_ExpandedChanged;
                    break;
                case RokuDevice device when device == _selected && _selectedGroup is null:
                    container.IsSelected = true;
                    break;
                case GroupItem item when item.Group == _selectedGroup:
                    container.IsSelected = true;
                    break;
            }
        }
    }

    private void Folder_ExpandedChanged(object sender, RoutedEventArgs e)
    {
        if (sender is TreeViewItem { DataContext: FolderNode folder } item && e.OriginalSource == item)
        {
            if (item.IsExpanded)
            {
                _collapsedFolders.Remove(folder.Path);
            }
            else
            {
                _collapsedFolders.Add(folder.Path);
            }
        }
    }

    private static IEnumerable<TreeViewItem> AllContainers(ItemsControl parent)
    {
        parent.UpdateLayout();
        foreach (var data in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(data) is TreeViewItem item)
            {
                yield return item;
                foreach (var child in AllContainers(item))
                {
                    yield return child;
                }
            }
        }
    }

    private async Task RefreshOnlineAsync()
    {
        await Task.WhenAll(_state.Devices.ToList().Select(async d => d.IsOnline = await _client.IsOnlineAsync(d.Location)));
        UpdateHeader();
    }

    private void ShowStatus(string text)
    {
        StatusText.Text = text;
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.6))));
        Toast.BeginAnimation(OpacityProperty, fade);
    }

    private void UpdateHeader()
    {
        if (_selectedGroup is not null)
        {
            var members = _state.MembersOf(_selectedGroup).ToList();
            var online = members.Count(m => m.IsOnline == true);
            DeviceTitle.Text = _selectedGroup.Name;
            DeviceSubtitle.Text = members.Count == 0
                ? "This group has no TVs. Right-click it to add some."
                : $"{members.Count} TVs, {online} online:  {string.Join(", ", members.Select(m => m.Name))}";
            HeaderDot.Fill = (Brush)FindResource(online > 0 ? "Online" : "Offline");
        }
        else if (_selected is not null)
        {
            DeviceTitle.Text = _selected.Name;
            var folder = string.IsNullOrEmpty(_selected.Folder) ? "" : $"{_selected.Folder}  ·  ";
            DeviceSubtitle.Text = $"{folder}{_selected.ModelName ?? "Roku"}  ·  {_selected.Host}";
            HeaderDot.Fill = (Brush)FindResource(_selected.IsOnline == true ? "Online" : "Offline");
        }
        else
        {
            DeviceTitle.Text = "No TV selected";
            DeviceSubtitle.Text = "Scan the network or add a TV by IP address.";
            HeaderDot.Fill = (Brush)FindResource("Offline");
        }
    }

    private void SelectDevice(RokuDevice device)
    {
        _selected = device;
        _selectedGroup = null;
        RemotePanel.IsEnabled = true;
        PowerButton.Visibility = Visibility.Visible;
        GroupOnButton.Visibility = GroupOffButton.Visibility = Visibility.Collapsed;
        InputsPanel.Visibility = device.IsTv ? Visibility.Visible : Visibility.Collapsed;
        UpdateHeader();
        Save();
        _ = LoadAppsAsync(new[] { device });
    }

    private void SelectGroup(TvGroup group)
    {
        _selectedGroup = group;
        _selected = null;
        var members = _state.MembersOf(group).ToList();
        RemotePanel.IsEnabled = members.Count > 0;
        PowerButton.Visibility = Visibility.Collapsed;
        GroupOnButton.Visibility = GroupOffButton.Visibility = Visibility.Visible;
        InputsPanel.Visibility = members.Any(m => m.IsTv) ? Visibility.Visible : Visibility.Collapsed;
        UpdateHeader();
        Save();
        _ = LoadAppsAsync(members);
    }

    private void ClearSelection()
    {
        _selected = null;
        _selectedGroup = null;
        RemotePanel.IsEnabled = false;
        AppsList.ItemsSource = null;
        UpdateHeader();
    }

    private async Task LoadAppsAsync(IReadOnlyList<RokuDevice> devices)
    {
        _appsLoad?.Cancel();
        var cts = _appsLoad = new CancellationTokenSource();
        AppsList.ItemsSource = null;
        _tiles = new List<AppTile>();
        if (devices.Count == 0)
        {
            return;
        }
        var first = devices[0];
        try
        {
            var apps = devices.Count == 1
                ? await _client.GetAppsAsync(first.Location, cts.Token)
                : await _groups.CommonAppsAsync(devices, cts.Token);
            var visible = apps.Where(a => a.Type != "tvin" && a.Type != "menu").ToList();
            var icons = await Task.WhenAll(visible.Select(a => _client.GetAppIconAsync(first.Location, a.Id, cts.Token)));
            if (cts.IsCancellationRequested)
            {
                return;
            }
            _tiles = visible.Select((a, i) => new AppTile(a.Id, a.Name, icons[i])).ToList();
            AppsList.ItemsSource = _tiles;
        }
        catch (EcpException e) when (e.ControlBlocked)
        {
            ShowStatus($"{first.Name} limits control by apps. On the TV, set Settings > System > Advanced system settings > Control by mobile apps to Permissive.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or EcpException or System.Xml.XmlException)
        {
            if (!cts.IsCancellationRequested)
            {
                ShowStatus($"{first.Name} is not responding. It may be off or on another network.");
            }
        }
    }

    private async Task SendKeyAsync(string key)
    {
        if (_selectedGroup is not null)
        {
            ReportGroup(await _groups.SendKeyAsync(_state.MembersOf(_selectedGroup), key), DescribeKey(key));
        }
        else if (_selected is not null)
        {
            var result = key == RemoteKey.Power
                ? await _client.TogglePowerAsync(_selected)
                : await _client.SendKeyAsync(_selected.Location, key);
            ReportSingle(result, DescribeKey(key));
        }
    }

    private static string DescribeKey(string key) => key switch
    {
        RemoteKey.PowerOn => "Power on",
        RemoteKey.PowerOff => "Power off",
        _ => key,
    };

    private void ReportSingle(KeypressResult result, string what)
    {
        switch (result)
        {
            case KeypressResult.ControlBlockedByDevice:
                ShowStatus($"{_selected?.Name} refused {what}. On the TV, set Control by mobile apps to Permissive.");
                break;
            case KeypressResult.Failed:
                ShowStatus($"Could not reach {_selected?.Name}.");
                break;
        }
    }

    private void ReportGroup(GroupResult result, string what)
    {
        if (result.AllSent)
        {
            if (what.StartsWith("Power", StringComparison.Ordinal))
            {
                ShowStatus($"{what} sent to all {result.Results.Count} TVs");
            }
            return;
        }
        ShowStatus($"{what}: {result.Sent} of {result.Results.Count} TVs. No answer from {string.Join(", ", result.Failed.Select(d => d.Name))}.");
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
        if (sender is not Button { Tag: string appId })
        {
            return;
        }
        var name = _tiles.FirstOrDefault(a => a.Id == appId)?.Name ?? appId;
        if (_selectedGroup is not null)
        {
            ReportGroup(await _groups.LaunchAppAsync(_state.MembersOf(_selectedGroup), appId), name);
        }
        else if (_selected is not null)
        {
            ReportSingle(await _client.LaunchAppAsync(_selected.Location, appId), name);
        }
    }

    private void Keyboard_Click(object sender, RoutedEventArgs e) => ToggleKeyboard();

    private void ToggleKeyboard()
    {
        var show = KeyboardPanel.Visibility != Visibility.Visible;
        KeyboardPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            TextEntry.Focus();
        }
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
        var text = TextEntry.Text;
        if (text.Length == 0)
        {
            return;
        }
        TextEntry.Clear();
        if (_selectedGroup is not null)
        {
            ReportGroup(await _groups.TypeTextAsync(_state.MembersOf(_selectedGroup), text), "Text");
        }
        else if (_selected is not null)
        {
            ReportSingle(await _client.TypeTextAsync(_selected.Location, text), "text");
        }
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox)
        {
            if (e.Key == Key.Escape)
            {
                Keyboard.ClearFocus();
                FocusManager.SetFocusedElement(this, this);
                e.Handled = true;
            }
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None || !RemotePanel.IsEnabled)
        {
            return;
        }
        if (e.Key == Key.K)
        {
            e.Handled = true;
            ToggleKeyboard();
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
        switch (e.NewValue)
        {
            case RokuDevice device when device != _selected || _selectedGroup is not null:
                SelectDevice(device);
                break;
            case GroupItem item when item.Group != _selectedGroup:
                SelectGroup(item.Group);
                break;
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
        var isGroup = _menuTarget is GroupItem;
        Show(isDevice, MenuAddToGroup, MenuMove, MenuRenameDevice, MenuRemoveDevice);
        Show(isFolder, MenuNewSubfolder, MenuRenameFolder, MenuDeleteFolder);
        Show(isGroup, MenuEditGroup, MenuDeleteGroup);
        if (!isDevice && !isFolder && !isGroup)
        {
            TreeMenu.IsOpen = false;
            return;
        }
        if (_menuTarget is RokuDevice device)
        {
            BuildAddToGroupMenu(device);
        }
    }

    private static void Show(bool visible, params UIElement[] elements)
    {
        foreach (var element in elements)
        {
            element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void BuildAddToGroupMenu(RokuDevice device)
    {
        MenuAddToGroup.Items.Clear();
        foreach (var group in _state.Groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new MenuItem { Header = group.Name, IsCheckable = true, IsChecked = group.DeviceIds.Contains(device.Id) };
            item.Click += (_, _) =>
            {
                if (!group.DeviceIds.Remove(device.Id))
                {
                    group.DeviceIds.Add(device.Id);
                }
                AfterGroupChange();
            };
            MenuAddToGroup.Items.Add(item);
        }
        if (_state.Groups.Count > 0)
        {
            MenuAddToGroup.Items.Add(new Separator());
        }
        var create = new MenuItem { Header = "New group with this TV..." };
        create.Click += (_, _) => CreateGroup(new[] { device.Id });
        MenuAddToGroup.Items.Add(create);
    }

    private void AfterGroupChange()
    {
        Save();
        RefreshTree();
        if (_selectedGroup is not null)
        {
            SelectGroup(_selectedGroup);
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
        UpdateHeader();
    }

    private void RenameDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not RokuDevice device)
        {
            return;
        }
        var answer = PromptWindow.Ask(this, "Rename TV", "Name shown in ScreenHub:", device.Name);
        if (string.IsNullOrWhiteSpace(answer))
        {
            return;
        }
        device.Name = answer;
        device.CustomName = true;
        device.NotifyChanged();
        Save();
        RefreshTree();
        UpdateHeader();
    }

    private void RemoveDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not RokuDevice device)
        {
            return;
        }
        if (MessageBox.Show(this, $"Remove {device.Name}? A network scan can add it again.", "Remove TV",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
        {
            return;
        }
        _state.Devices.Remove(device);
        _state.PruneGroups();
        if (device == _selected)
        {
            ClearSelection();
        }
        Save();
        RefreshTree();
        if (_selectedGroup is not null)
        {
            SelectGroup(_selectedGroup);
        }
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        AddMenu.PlacementTarget = AddButton;
        AddMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        AddMenu.IsOpen = true;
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
        UpdateHeader();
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
        UpdateHeader();
    }

    private void NewGroup_Click(object sender, RoutedEventArgs e) => CreateGroup(Array.Empty<string>());

    private void CreateGroup(ICollection<string> initialIds)
    {
        var result = GroupWindow.Edit(this, "New group", "", _state.Devices, initialIds);
        if (result is not { } edited)
        {
            return;
        }
        var group = new TvGroup { Name = edited.Name, DeviceIds = edited.DeviceIds };
        _state.Groups.Add(group);
        SelectGroup(group);
        RefreshTree();
    }

    private void EditGroup_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not GroupItem item)
        {
            return;
        }
        var result = GroupWindow.Edit(this, "Edit group", item.Group.Name, _state.Devices, item.Group.DeviceIds);
        if (result is not { } edited)
        {
            return;
        }
        item.Group.Name = edited.Name;
        item.Group.DeviceIds = edited.DeviceIds;
        AfterGroupChange();
    }

    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        if (_menuTarget is not GroupItem item)
        {
            return;
        }
        _state.Groups.Remove(item.Group);
        if (_selectedGroup == item.Group)
        {
            ClearSelection();
        }
        Save();
        RefreshTree();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async Task ScanAsync()
    {
        ShowStatus("Looking for TVs on the network...");
        var locations = await SsdpDiscovery.SearchAsync(TimeSpan.FromSeconds(4));
        var probes = await Task.WhenAll(locations.Select(l => _client.ProbeAsync(l)));
        var found = probes.Where(d => d is not null).Select(d => d!).ToList();
        foreach (var device in found)
        {
            DeviceStore.Merge(_state.Devices, device);
            device.IsOnline = true;
        }
        foreach (var device in _state.Devices.Where(d => found.Any(f => f.Location == d.Location)))
        {
            device.IsOnline = true;
            device.NotifyChanged();
        }
        Save();
        RefreshTree();
        ShowStatus(found.Count == 0
            ? "No TVs answered. Make sure this PC is on the same network, or add one by IP."
            : $"Found {found.Count} TV(s).");
        if (_selected is null && _selectedGroup is null && _state.Devices.Count > 0)
        {
            SelectDevice(_state.Devices[0]);
        }
    }

    private async void AddByIp_Click(object sender, RoutedEventArgs e)
    {
        var answer = PromptWindow.Ask(this, "Add TV", "IP address or host name of the Roku. Port 8060 is assumed.");
        if (string.IsNullOrWhiteSpace(answer))
        {
            return;
        }
        ShowStatus($"Checking {answer}...");
        var device = await _client.ProbeAsync(answer);
        if (device is null)
        {
            ShowStatus($"Nothing at {answer} answered as a Roku. Check the address and that the TV is on.");
            return;
        }
        DeviceStore.Merge(_state.Devices, device);
        var added = _state.Devices.First(d => d.Location == device.Location);
        added.IsOnline = true;
        Save();
        RefreshTree();
        SelectDevice(added);
    }
}
