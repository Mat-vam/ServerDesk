using ServerDesk.Bootstrap;
using ServerDesk.Localization;
using ServerDesk.TUI.Views;
using Terminal.Gui.App;
using Terminal.Gui.Views;

var services = new ServerDeskServices();

UiText.SetLanguage(await services.Settings.GetLanguageAsync());

var startup = await InterfaceStartup.StartPreferredAsync(
    services.Settings,
    "tui",
    args);

if (startup.Redirected)
    return;

var devices = await services.Devices.GetDevicesAsync();

using IApplication app = Application.Create().Init();

using var window = new MainWindow(
    app,
    services.Devices,
    devices,
    services.Screens,
    services.Console,
    services.SshSettings,
    services.Settings);

Exception? startupError = startup.Error;

window.IsRunningChanged += (_, e) =>
{
    if (e.Value != true || startupError is null)
        return;

    Exception error = startupError;
    startupError = null;

    MessageBox.Query(
        app,
        UiText.Get("ErrorTitle"),
        ErrorText.Get(error),
        UiText.Get("OK"));
};

app.Run(window);