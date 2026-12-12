using System.Windows;

namespace EcpRemote.App;

public partial class PromptWindow : Window
{
    private PromptWindow(string title, string message, string initial, IEnumerable<string>? suggestions)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        if (suggestions is not null)
        {
            InputBox.ItemsSource = suggestions.ToList();
        }
        InputBox.Text = initial;
        Loaded += (_, _) => InputBox.Focus();
    }

    public static string? Ask(Window owner, string title, string message, string initial = "", IEnumerable<string>? suggestions = null)
    {
        var prompt = new PromptWindow(title, message, initial, suggestions) { Owner = owner };
        return prompt.ShowDialog() == true ? prompt.InputBox.Text.Trim() : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
