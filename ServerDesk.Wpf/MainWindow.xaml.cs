using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using ServerDesk.Bootstrap;
using ServerDesk.Localization;
using ServerDesk.Wpf.Localization;

namespace ServerDesk.Wpf;

public partial class MainWindow : Window
{
    private readonly DevicesView _devicesView;
    private readonly ScreenManagerView _screenManagerView;
    private readonly ScreenConsoleView _screenConsoleView;
    private readonly ServerDeskServices _services;
    private bool _confirmingClose;
    private bool _closeApproved;

    public MainWindow(ServerDeskServices services)
    {
        InitializeComponent();

        _services = services;
        _devicesView = new DevicesView(_services.Devices);
        _screenManagerView = new ScreenManagerView(
            _services.Screens,
            _services.SshSettings);
        _screenConsoleView = new ScreenConsoleView(_services.Console);

        _devicesView.OpenSessionsRequested += ShowSessions;
        _screenManagerView.BackRequested += ShowDevices;
        _screenManagerView.OpenConsoleRequested += ShowConsole;
        _screenConsoleView.BackRequested += ShowSessions;

        ShowView(_devicesView);

        _devicesView.LanguageChangeRequested += ChangeLanguage;
        _devicesView.InterfaceModeChangeRequested += ChangeInterfaceMode;
        Loaded += LoadLanguage;
        Closing += Window_Closing;
    }

    private async void LoadLanguage(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadLanguage;
        IsEnabled = false;

        try
        {
            string language = await _services.Settings.GetLanguageAsync();

            TranslationSource.Instance.SetLanguage(language);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                ErrorText.Get(ex),
                UiText.Get("ErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private async void ChangeInterfaceMode(object? sender, EventArgs e)
    {
        IsEnabled = false;

        try
        {
            string currentMode =
                await _services.Settings.GetInterfaceModeAsync() ?? "wpf";

            var dialog = new InterfaceModeDialog(currentMode)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
                return;

            await _services.Settings.SetInterfaceModeAsync(dialog.SelectedMode);

            MessageBox.Show(
                this,
                UiText.Format(
                    "InterfaceModeSavedRestart",
                    dialog.SelectedMode.ToUpperInvariant()),
                UiText.Get("InterfaceModeTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                ErrorText.Get(ex),
                UiText.Get("ErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsEnabled = true;
        }
    }
    private async void ChangeLanguage(object? sender, EventArgs e)
    {
        IsEnabled = false;

        try
        {
            string language = UiText.Language == "pl" ? "en" : "pl";

            await _services.Settings.SetLanguageAsync(language);

            TranslationSource.Instance.SetLanguage(language);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                ErrorText.Get(ex),
                UiText.Get("ErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsEnabled = true;
        }
    }
    private void ShowView(UserControl view)
    {
        if (ReferenceEquals(ViewHost.Content, view))
            return;

        ViewHost.Content = view;

        if (SystemParameters.ClientAreaAnimation)
        {
            var animation = new DoubleAnimation(
                0.9,
                1,
                TimeSpan.FromMilliseconds(130))
            {
                FillBehavior = FillBehavior.Stop
            };

            ViewHost.BeginAnimation(OpacityProperty, animation);
        }
    }
    private void ShowDevices(object? sender, EventArgs e)
    {
        ShowView(_devicesView);
    }

    private void ShowSessions(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _devicesView))
        {
            var device = _devicesView.SelectedDevice;

            if (device is null)
                return;

            _screenManagerView.SetDevice(device);
        }

        ShowView(_screenManagerView);
    }

    private async void ShowConsole(object? sender, EventArgs e)
    {
        try
        {
            var context = _screenManagerView.GetConsoleContext();

            ShowView(_screenConsoleView);

            await _screenConsoleView.OpenSessionAsync(
                context.Device,
                context.Session,
                context.Connection);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                UiText.Format("ConsoleOpenFailed", ErrorText.Get(ex)),
                UiText.Get("ErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closeApproved)
            return;

        e.Cancel = true;

        if (_confirmingClose)
            return;

        if (!IsEnabled ||
            ViewHost.Content is UIElement view && !view.IsEnabled)
        {
            return;
        }

        _confirmingClose = true;

        try
        {
            if (!await _devicesView.ConfirmLeaveAsync())
                return;

            _closeApproved = true;
            _ = Dispatcher.BeginInvoke(new Action(Close));
        }
        finally
        {
            _confirmingClose = false;
        }
    }
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        if (ViewHost.Content is UIElement view && !view.IsEnabled)
        {
            e.Handled = true;
            return;
        }
        if (ReferenceEquals(ViewHost.Content, _screenConsoleView))
        {
            ShowSessions(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (ReferenceEquals(ViewHost.Content, _screenManagerView))
        {
            ShowDevices(this, EventArgs.Empty);
            e.Handled = true;
        }
    }
}