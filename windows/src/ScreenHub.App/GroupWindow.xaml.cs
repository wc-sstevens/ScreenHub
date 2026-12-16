using System.Windows;
using ScreenHub.Core;

namespace ScreenHub.App;

public partial class GroupWindow : Window
{
    private readonly List<Choice> _choices;

    private GroupWindow(string name, IEnumerable<RokuDevice> devices, ICollection<string> selectedIds)
    {
        InitializeComponent();
        App.UseDarkTitleBar(this);
        NameBox.Text = name;
        _choices = devices
            .OrderBy(d => d.Folder, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new Choice(d) { IsChecked = selectedIds.Contains(d.Id) })
            .ToList();
        DeviceList.ItemsSource = _choices;
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>Returns the name and member ids, or null when cancelled.</summary>
    public static (string Name, List<string> DeviceIds)? Edit(Window owner, string title, string name,
        IEnumerable<RokuDevice> devices, ICollection<string> selectedIds)
    {
        var window = new GroupWindow(name, devices, selectedIds) { Owner = owner, Title = title };
        if (window.ShowDialog() != true)
        {
            return null;
        }
        return (window.NameBox.Text.Trim(), window._choices.Where(c => c.IsChecked).Select(c => c.Device.Id).ToList());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            NameBox.Focus();
            return;
        }
        DialogResult = true;
    }

    public sealed class Choice
    {
        public Choice(RokuDevice device) => Device = device;
        public RokuDevice Device { get; }
        public bool IsChecked { get; set; }
        public string Detail => string.IsNullOrEmpty(Device.Folder) ? Device.Host : $"{Device.Folder}  ·  {Device.Host}";
    }
}
