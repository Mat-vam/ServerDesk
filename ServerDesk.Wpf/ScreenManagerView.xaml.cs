using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ServerDesk.Core.Models;
using ServerDesk.Core.Services;
using ServerDesk.Localization;
using ServerDesk.Wpf.Localization;

namespace ServerDesk.Wpf;

public partial class ScreenManagerView : UserControl
{
    private readonly ScreenManagerService _screenManager;
    private readonly SshSettingsService _sshSettings;

    private ScreenConnectionService? _connectionService;
    private bool _isBusy;

    private Device? _device;

    public event EventHandler? BackRequested;
    public event EventHandler? OpenConsoleRequested;

    public ScreenManagerView(
        ScreenManagerService screenManager,
        SshSettingsService sshSettings)
    {
        InitializeComponent();

        _screenManager = screenManager;
        _sshSettings = sshSettings;

        KeyPathField.TextChanged += ConnectionDataChanged;
        FingerprintField.TextChanged += ConnectionDataChanged;
        PassphraseField.PasswordChanged += ConnectionDataChanged;
        RememberPassphraseCheckBox.Checked += ConnectionDataChanged;
        RememberPassphraseCheckBox.Unchecked += ConnectionDataChanged;

        SessionList.SelectionChanged += SessionList_SelectionChanged;
    }

    public void SetDevice(Device device)
    {
        _device = device;
        SessionNameField.Clear();
        _connectionService = null;
        SessionList.ItemsSource = null;

        DeviceSummary.Text =
            $"{device.Name} — {device.Username}@{device.Host}:{device.Port}";

        var connectionService = _screenManager.CreateConnectionService(
            device,
            _sshSettings);

        var settings = connectionService.GetInitialSettings();

        KeyPathField.Text = settings.PrivateKeyPath;
        FingerprintField.Text = settings.HostFingerprint;
        RememberPassphraseCheckBox.IsChecked = settings.RememberPassphrase;
        PassphraseField.Password = "";

        _connectionService = connectionService;

        try
        {
            PassphraseField.Password =
                connectionService.LoadSavedPassphrase() ?? "";

            TranslationSource.SetStatus(Status, "ConnectHint");
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, "PassphraseLoadFailed", ex);
        }

        UpdateButtons();
    }

    private ScreenConnectionData ReadConnectionData()
    {
        return new ScreenConnectionData(
            KeyPathField.Text,
            PassphraseField.Password,
            FingerprintField.Text,
            RememberPassphraseCheckBox.IsChecked == true);
    }

    private void UpdateButtons()
    {
        bool ready =
            _connectionService?.IsReady(ReadConnectionData()) == true;

        bool sessionSelected = SessionList.SelectedItem is ScreenSession;

        ConnectButton.IsEnabled = !_isBusy && _connectionService is not null;
        RefreshButton.IsEnabled = !_isBusy && ready;
        CreateSessionButton.IsEnabled = !_isBusy && ready;

        TerminateSessionButton.IsEnabled =
            !_isBusy && ready && sessionSelected;

        OpenConsoleButton.IsEnabled =
            !_isBusy && ready && sessionSelected;
    }

    private void ConnectionDataChanged(object sender, RoutedEventArgs e)
    {
        if (_connectionService is null || _isBusy)
            return;

        bool ready = _connectionService.IsReady(ReadConnectionData());

        if (!ready)
        {
            SessionList.ItemsSource = null;
            TranslationSource.SetStatus(Status, "ConnectionSettingsChanged");
        }

        UpdateButtons();
    }

    private void SessionList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateButtons();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadSessionsAsync(connect: true);
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadSessionsAsync(connect: false);
    }

    private async Task LoadSessionsAsync(bool connect)
    {
        if (_isBusy || _connectionService is null)
            return;

        var connectionService = _connectionService;
        ScreenConnectionData connection = ReadConnectionData();

        string? selectedSessionId =
            (SessionList.SelectedItem as ScreenSession)?.Id;

        _isBusy = true;
        IsEnabled = false;

        TranslationSource.SetStatus(
            Status,
            connect ? "CheckingSshAccess" : "RefreshingSessions");

        try
        {
            var sessions = await Task.Run(() =>
                connect
                    ? connectionService.ConnectAsync(connection)
                    : connectionService.RefreshAsync(connection));

            SessionList.ItemsSource = sessions;

            foreach (ScreenSession session in sessions)
            {
                if (session.Id == selectedSessionId)
                {
                    SessionList.SelectedItem = session;
                    break;
                }
            }

            TranslationSource.SetStatus(Status, connect ? "SshAccessVerified" : "SessionsRefreshed", sessions.Count);
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, connect ? "ConnectionFailed" : "SessionsRefreshFailed", ex);
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
            UpdateButtons();
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = UiText.Get("PrivateKeyLabel"),
            Filter = "*.*|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            KeyPathField.Text = dialog.FileName;
    }

    private async void ForgetPassphraseButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_isBusy || _connectionService is null)
            return;

        _isBusy = true;
        IsEnabled = false;

        try
        {
            await _connectionService.ForgetPassphraseAsync();

            PassphraseField.Password = "";
            RememberPassphraseCheckBox.IsChecked = false;
            SessionList.ItemsSource = null;

            TranslationSource.SetStatus(Status, "PassphraseForgotten");
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, "PassphraseDeleteFailed", ex);
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
            UpdateButtons();
        }
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy)
            BackRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OpenConsoleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _connectionService is null)
            return;

        if (!_connectionService.IsReady(ReadConnectionData()))
        {
            TranslationSource.SetStatus(Status, "ConnectionNotVerified");
            UpdateButtons();
            return;
        }

        if (SessionList.SelectedItem is not ScreenSession)
        {
            TranslationSource.SetStatus(Status, "SelectSessionFirst");
            return;
        }

        OpenConsoleRequested?.Invoke(this, EventArgs.Empty);
    }
    public (Device Device, ScreenSession Session, ScreenConnectionData Connection) GetConsoleContext()
    {
        if (_device is null || _connectionService is null)
            throw new InvalidOperationException(UiText.Get("SelectDeviceFirst"));

        if (SessionList.SelectedItem is not ScreenSession session)
            throw new InvalidOperationException(UiText.Get("SelectSessionFirst"));

        ScreenConnectionData connection =
            _connectionService.GetVerifiedConnection(ReadConnectionData());

        return (_device, session, connection);
    }
    private async void SessionNameField_PreviewKeyDown(
        object sender,
        KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;

        if (e.IsRepeat || _isBusy)
            return;

        await ChangeSessionAsync(
            create: true,
            sessionValue: SessionNameField.Text);
    }
    private async void CreateSessionButton_Click(object sender, RoutedEventArgs e)
    {
        await ChangeSessionAsync(
            create: true,
            sessionValue: SessionNameField.Text);
    }
    private async void TerminateSessionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _connectionService is null)
            return;

        if (SessionList.SelectedItem is not ScreenSession session)
        {
            TranslationSource.SetStatus(Status, "SelectSessionFirst");
            return;
        }

        string message = UiText.Format("SessionLabel", session.Id)
            + Environment.NewLine
            + Environment.NewLine
            + UiText.Get("TerminateSessionWarning");

        var confirmation = new ConfirmationDialog(
            UiText.Get("TerminateSessionTitle"),
            message,
            UiText.Get("TerminateSessionAction"))
        {
            Owner = Window.GetWindow(this)
        };

        if (confirmation.ShowDialog() != true)
            return;

        await ChangeSessionAsync(
            create: false,
            sessionValue: session.Id);
    }
    private async Task ChangeSessionAsync(bool create, string sessionValue)
    {
        if (_isBusy || _connectionService is null)
            return;

        var connectionService = _connectionService;
        ScreenConnectionData connection = ReadConnectionData();

        if (!connectionService.IsReady(connection))
        {
            TranslationSource.SetStatus(Status, "ConnectionNotVerified");
            UpdateButtons();
            return;
        }

        string? selectedSessionId =
            (SessionList.SelectedItem as ScreenSession)?.Id;

        var existingSessionIds =
            (SessionList.ItemsSource as IEnumerable<ScreenSession>
                ?? Array.Empty<ScreenSession>())
            .Select(session => session.Id)
            .ToHashSet();

        bool focusCreatedSession = false;

        _isBusy = true;
        IsEnabled = false;

        if (create)
            TranslationSource.SetStatus(Status, "CreatingSession");
        else
            TranslationSource.SetStatus(Status, "TerminatingSession", sessionValue);

        try
        {
            ScreenSessionsResult result = await Task.Run(() =>
                create
                    ? connectionService.CreateSessionAsync(
                        connection,
                        sessionValue)
                    : connectionService.TerminateSessionAsync(
                        connection,
                        sessionValue));

            if (create)
                SessionNameField.Clear();

            SessionList.ItemsSource = result.Sessions;

            if (result.Sessions is not null)
            {
                ScreenSession? selectedSession = create
                    ? result.Sessions.FirstOrDefault(session =>
                        session.Name == sessionValue.Trim() &&
                        !existingSessionIds.Contains(session.Id))
                    : result.Sessions.FirstOrDefault(session =>
                        session.Id == selectedSessionId);

                SessionList.SelectedItem = selectedSession;

                if (selectedSession is not null)
                {
                    SessionList.ScrollIntoView(selectedSession);
                    focusCreatedSession = create;
                }
            }

            if (result.RefreshError is not null)
            {
                TranslationSource.SetStatus(
                    Status,
                    create ? "CreationRefreshFailed" : "TerminationRefreshFailed",
                    result.RefreshError);
            }
            else if (result.SessionStillListed)
            {
                TranslationSource.SetStatus(Status, "TerminationPending");
            }
            else
            {
                TranslationSource.SetStatus(
                    Status,
                    create ? "SessionCreated" : "SessionTerminated",
                    sessionValue);
            }
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(
                Status,
                create ? "SessionCreationFailed" : "SessionOperationFailed",
                ex);
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
            UpdateButtons();

            if (focusCreatedSession)
                SessionList.Focus();
        }
    }
}