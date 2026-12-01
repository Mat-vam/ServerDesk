using System.Windows;

namespace ServerDesk.Wpf;

public enum UnsavedChangesChoice
{
    Cancel,
    Discard,
    Save
}

public partial class UnsavedChangesDialog : Window
{
    public UnsavedChangesChoice Choice { get; private set; }

    public UnsavedChangesDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => CancelButton.Focus();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void DiscardButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = UnsavedChangesChoice.Discard;
        DialogResult = true;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Choice = UnsavedChangesChoice.Save;
        DialogResult = true;
    }
}