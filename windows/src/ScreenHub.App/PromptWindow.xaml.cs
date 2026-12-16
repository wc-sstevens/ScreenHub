using System.Windows;
using System.Windows.Controls;

namespace ScreenHub.App;

public partial class PromptWindow : Window
{
    private PromptWindow(string title, string message, string initial, IEnumerable<string>? suggestions)
    {
        InitializeComponent();
        App.UseDarkTitleBar(this);
        Title = title;
        MessageText.Text = message;
        var list = suggestions?.ToList() ?? new List<string>();
        Suggestions.ItemsSource = list;
        Suggestions.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        InputBox.Text = initial;
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.CaretIndex = InputBox.Text.Length;
        };
    }

    public static string? Ask(Window owner, string title, string message, string initial = "", IEnumerable<string>? suggestions = null)
    {
        var prompt = new PromptWindow(title, message, initial, suggestions) { Owner = owner };
        return prompt.ShowDialog() == true ? prompt.InputBox.Text.Trim() : null;
    }

    private void Suggestion_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value })
        {
            InputBox.Text = value;
            InputBox.Focus();
            InputBox.CaretIndex = value.Length;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
