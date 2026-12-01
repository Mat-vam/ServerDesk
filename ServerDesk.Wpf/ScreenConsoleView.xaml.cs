using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ServerDesk.Core.Models;
using ServerDesk.Core.Services;
using ServerDesk.Wpf.Localization;

namespace ServerDesk.Wpf;

public partial class ScreenConsoleView : UserControl
{
    private readonly ScreenConsoleService _consoleService;
    private readonly DispatcherTimer _busyIndicatorTimer;

    private Device? _device;
    private ScreenConnectionData? _connection;
    private string _sessionId = "";
    private bool _isBusy;

    public event EventHandler? BackRequested;

    public ScreenConsoleView(ScreenConsoleService consoleService)
    {
        InitializeComponent();

        _consoleService = consoleService;

        _busyIndicatorTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };

        _busyIndicatorTimer.Tick += ShowBusyIndicator;
        Unloaded += (_, _) => HideBusyIndicator();
    }

    private void ShowBusyIndicator(object? sender, EventArgs e)
    {
        _busyIndicatorTimer.Stop();

        if (_isBusy)
            BusyOverlay.Visibility = Visibility.Visible;
    }

    private void HideBusyIndicator()
    {
        _busyIndicatorTimer.Stop();
        BusyOverlay.Visibility = Visibility.Collapsed;
    }
    public async Task OpenSessionAsync(
        Device device,
        ScreenSession session,
        ScreenConnectionData connection)
    {
        _device = device;
        _sessionId = session.Id;
        _connection = connection;

        SessionSummary.Text = $"{device.Name} — {session.Id}";

        ConsoleOutput.Clear();
        CommandField.Clear();

        await ExecuteOperationAsync(sendCommand: false);
    }

    private async void SendButton_Click(object sender, RoutedEventArgs e)
    {
        await ExecuteOperationAsync(sendCommand: true);
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await ExecuteOperationAsync(sendCommand: false);
    }

    private async void CommandField_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;

        if (e.IsRepeat)
            return;

        await ExecuteOperationAsync(sendCommand: true);
    }

    private async Task ExecuteOperationAsync(bool sendCommand)
    {
        if (_isBusy || _device is null || _connection is null)
            return;

        Device device = _device;
        ScreenConnectionData connection = _connection;
        string sessionId = _sessionId;
        string command = CommandField.Text;

        _isBusy = true;
        IsEnabled = false;

        TranslationSource.SetStatus(
            Status,
            sendCommand ? "SendingCommand" : "LoadingConsole");

        TranslationSource.SetStatus(
            BusyMessage,
            sendCommand ? "SendingCommand" : "LoadingConsole");

        _busyIndicatorTimer.Start();

        try
        {
            ConsoleOperationResult result = await Task.Run(() =>
                sendCommand
                    ? _consoleService.SendAndRefreshAsync(
                        device,
                        connection.KeyPath,
                        connection.Passphrase,
                        connection.Fingerprint,
                        sessionId,
                        command)
                    : _consoleService.RefreshAsync(
                        device,
                        connection.KeyPath,
                        connection.Passphrase,
                        connection.Fingerprint,
                        sessionId));

            if (result.CommandSent)
                CommandField.Clear();

            if (result.Output is not null)
            {
                string output = result.Output.TrimEnd();

                ConsoleOutput.Text = string.IsNullOrWhiteSpace(output)
                    ? ""
                    : output;

                ConsoleOutput.CaretIndex = ConsoleOutput.Text.Length;
                ConsoleOutput.ScrollToEnd();
            }

            if (result.RefreshError is not null)
            {
                TranslationSource.SetStatus(
                    Status,
                    "CommandSentRefreshFailed",
                    result.RefreshError);
            }
            else
            {
                TranslationSource.SetStatus(
                    Status,
                    result.CommandSent ? "CommandSentAndRefreshed" : "RefreshedAt",
                    DateTime.Now);
            }
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(
                Status,
                sendCommand ? "ErrorDetails" : "ConsoleOpenFailed",
                ex);
        }
        finally
        {
            HideBusyIndicator();
            _isBusy = false;
            IsEnabled = true;

            CommandField.Focus();
        }
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy)
            BackRequested?.Invoke(this, EventArgs.Empty);
    }
}