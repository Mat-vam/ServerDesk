using System.Windows;

namespace ServerDesk.Wpf;

public partial class InterfaceModeDialog : Window
{
    public string SelectedMode => TextMode.IsChecked == true ? "tui" : "wpf";

    public InterfaceModeDialog(string currentMode)
    {
        InitializeComponent();

        TextMode.IsChecked = currentMode == "tui";
        GraphicMode.IsChecked = currentMode == "wpf";

        Loaded += (_, _) => CancelButton.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}