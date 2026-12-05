using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ServerDesk.Core.Models;
using ServerDesk.Core.Services;
using ServerDesk.Localization;
using ServerDesk.Wpf.Localization;

namespace ServerDesk.Wpf;

public partial class DevicesView : UserControl
{
    private readonly DeviceService _deviceService;
    private IReadOnlyList<Device> _devices = Array.Empty<Device>();
    private Guid? _editingId;
    private FormSnapshot _originalForm = new("", "", "22", "");
    private bool _isBusy;
    private bool _isNavigating;
    private bool _suppressSelectionChanged;

    private sealed record FormSnapshot(
        string Name,
        string Host,
        string Port,
        string Username);

    public event EventHandler? OpenSessionsRequested;
    public event EventHandler? LanguageChangeRequested;
    public event EventHandler? InterfaceModeChangeRequested;

    public Device? SelectedDevice =>
        _devices.FirstOrDefault(device => device.Id == _editingId);

    public DevicesView(DeviceService deviceService)
    {
        InitializeComponent();

        _deviceService = deviceService;
        RememberFormState();
        Loaded += LoadDevices;
    }

    private FormSnapshot GetFormSnapshot()
    {
        return new FormSnapshot(
            NameField.Text,
            HostField.Text,
            PortField.Text,
            UsernameField.Text);
    }

    private void RememberFormState()
    {
        _originalForm = GetFormSnapshot();
    }

    private void RestoreForm()
    {
        NameField.Text = _originalForm.Name;
        HostField.Text = _originalForm.Host;
        PortField.Text = _originalForm.Port;
        UsernameField.Text = _originalForm.Username;
    }

    public async Task<bool> ConfirmLeaveAsync()
    {
        if (_isBusy || _isNavigating)
            return false;

        if (GetFormSnapshot() == _originalForm)
            return true;

        _isNavigating = true;

        try
        {
            var dialog = new UnsavedChangesDialog
            {
                Owner = Window.GetWindow(this)
            };

            dialog.ShowDialog();

            if (dialog.Choice == UnsavedChangesChoice.Save)
                return await SaveDeviceAsync();

            if (dialog.Choice == UnsavedChangesChoice.Discard)
            {
                RestoreForm();
                return true;
            }

            return false;
        }
        finally
        {
            _isNavigating = false;
        }
    }

    private void InterfaceModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy && !_isNavigating)
            InterfaceModeChangeRequested?.Invoke(this, EventArgs.Empty);
    }
    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy && !_isNavigating)
            LanguageChangeRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void LoadDevices(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadDevices;
        _isBusy = true;
        IsEnabled = false;

        try
        {
            await ReloadDevicesAsync(null);

            SelectDevice(_devices.FirstOrDefault());

            TranslationSource.SetStatus(Status, "DeviceCount", _devices.Count);
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, "ErrorDetails", ex);
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
        }
    }

    private void SetSelectionSilently(Device? device)
    {
        _suppressSelectionChanged = true;

        try
        {
            DeviceList.SelectedItem = device;
        }
        finally
        {
            _suppressSelectionChanged = false;
        }
    }

    private void SelectDevice(Device? device)
    {
        SetSelectionSilently(device);
        _editingId = device?.Id;

        NameField.Text = device?.Name ?? "";
        HostField.Text = device?.Host ?? "";
        PortField.Text = device?.Port.ToString() ?? "22";
        UsernameField.Text = device?.Username ?? "";

        RememberFormState();

        if (device is not null)
            DeviceList.ScrollIntoView(device);
    }

    private async void DeviceList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged)
            return;

        var targetDevice = DeviceList.SelectedItem as Device;

        SetSelectionSilently(SelectedDevice);

        if (_isBusy || _isNavigating || targetDevice?.Id == _editingId)
            return;

        if (!await ConfirmLeaveAsync())
            return;

        Device? device = _devices.FirstOrDefault(
            candidate => candidate.Id == targetDevice?.Id);

        SelectDevice(device);
    }

    private void DeviceField_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;

        if (e.IsRepeat || _isBusy || _isNavigating)
            return;

        if (ReferenceEquals(sender, UsernameField))
        {
            OpenSessionsButton.Focus();
        }
        else if (sender is UIElement field)
        {
            field.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
    }
    private void SearchField_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;

        if (_isBusy || _isNavigating)
            return;

        Guid? matchId = DeviceSearchService.FindNextMatch(
            _devices,
            SearchField.Text,
            _editingId);

        if (matchId is not Guid deviceId)
        {
            TranslationSource.SetStatus(Status, "NoSearchResults", SearchField.Text);
            return;
        }

        Device device = _devices.First(candidate => candidate.Id == deviceId);
        DeviceList.SelectedItem = device;
    }

    private async void OpenSessionsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmLeaveAsync())
            return;

        if (SelectedDevice is null)
        {
            TranslationSource.SetStatus(Status, "SelectOrSaveDevice");
            return;
        }

        OpenSessionsRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void NewButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmLeaveAsync())
            return;

        SelectDevice(null);

        TranslationSource.SetStatus(Status, "NewDeviceHint");
        NameField.Focus();
    }

    private async Task ReloadDevicesAsync(Guid? selectedDeviceId)
    {
        IReadOnlyList<Device> devices = await _deviceService.GetDevicesAsync();

        _suppressSelectionChanged = true;

        try
        {
            _devices = devices;
            DeviceList.ItemsSource = _devices;
        }
        finally
        {
            _suppressSelectionChanged = false;
        }

        SelectDevice(_devices.FirstOrDefault(
            device => device.Id == selectedDeviceId));
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isNavigating)
            await SaveDeviceAsync();
    }

    private async Task<bool> SaveDeviceAsync()
    {
        if (_isBusy)
            return false;

        if (!int.TryParse(PortField.Text, out int port))
        {
            TranslationSource.SetStatus(Status, "PortMustBeNumber");
            PortField.Focus();
            return false;
        }

        _isBusy = true;
        IsEnabled = false;

        try
        {
            Guid deviceId = await _deviceService.SaveDeviceAsync(
                _editingId,
                NameField.Text,
                HostField.Text,
                port,
                UsernameField.Text);

            // Zapamiętanie identyfikatora na wypadek błędu odczytu listy.
            _editingId = deviceId;

            await ReloadDevicesAsync(deviceId);

            TranslationSource.SetStatus(Status, "ChangesSaved");
            return true;
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, "ErrorDetails", ex);
            return false;
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
        }
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _isNavigating)
            return;

        if (SelectedDevice is not Device device)
        {
            TranslationSource.SetStatus(Status, "SelectDeviceFirst");
            return;
        }

        var confirmation = new ConfirmationDialog(
            UiText.Get("Delete"),
            UiText.Format("DeleteDevicePrompt", device.Name),
            UiText.Get("Delete"))
        {
            Owner = Window.GetWindow(this)
        };

        if (confirmation.ShowDialog() != true)
            return;

        _isBusy = true;
        IsEnabled = false;

        try
        {
            bool removed = await _deviceService.RemoveDeviceAsync(device.Id);

            // Usunięty wpis nie może pozostać celem kolejnego zapisu.
            SelectDevice(null);
            await ReloadDevicesAsync(null);

            TranslationSource.SetStatus(
                Status,
                removed ? "DeviceDeleted" : "DeviceAlreadyMissing");
        }
        catch (Exception ex)
        {
            TranslationSource.SetStatus(Status, "ErrorDetails", ex);
        }
        finally
        {
            _isBusy = false;
            IsEnabled = true;
        }
    }
}