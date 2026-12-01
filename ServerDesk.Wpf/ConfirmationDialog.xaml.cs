using System.Windows;
using ServerDesk.Localization;

namespace ServerDesk.Wpf;

public partial class ConfirmationDialog : Window
{
    public ConfirmationDialog(string title, string message, string confirmText)
    {
        InitializeComponent();

        Title = title;
        Message.Text = message;
        CancelButton.Content = UiText.Get("Cancel");
        ConfirmButton.Content = confirmText;

        Loaded += (_, _) => CancelButton.Focus();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}