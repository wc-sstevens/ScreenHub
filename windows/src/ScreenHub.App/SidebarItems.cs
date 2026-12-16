using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ScreenHub.Core;

namespace ScreenHub.App;

public sealed record SectionLabel(string Text);

public sealed class GroupItem : INotifyPropertyChanged
{
    public GroupItem(TvGroup group, IReadOnlyList<RokuDevice> members)
    {
        Group = group;
        Members = members;
        foreach (var member in members)
        {
            member.PropertyChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public TvGroup Group { get; }
    public IReadOnlyList<RokuDevice> Members { get; }
    public string Name => Group.Name;
    public int OnlineCount => Members.Count(m => m.IsOnline == true);

    public bool? IsOnline => Members.Count == 0 || Members.All(m => m.IsOnline is null)
        ? null
        : OnlineCount > 0;

    public string Subtitle => Members.Count == 1 ? "1 TV" : $"{Members.Count} TVs, {OnlineCount} online";
}

/// <summary>Green for online, grey for offline or unknown.</summary>
public sealed class OnlineBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true
            ? (Brush)Application.Current.Resources["Online"]
            : (Brush)Application.Current.Resources["Offline"];

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
