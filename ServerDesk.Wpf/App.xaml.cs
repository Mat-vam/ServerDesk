using System.Windows;
using ServerDesk.Bootstrap;
using ServerDesk.Localization;
using ServerDesk.Wpf.Localization;

namespace ServerDesk.Wpf;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var services = new ServerDeskServices();

            TranslationSource.Instance.SetLanguage(
                await services.Settings.GetLanguageAsync());

            var startup = await InterfaceStartup.StartPreferredAsync(
                services.Settings,
                "wpf",
                e.Args);

            if (startup.Redirected)
            {
                Shutdown();
                return;
            }

            var window = new MainWindow(services);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();

            if (startup.Error is not null)
            {
                MessageBox.Show(
                    window,
                    ErrorText.Get(startup.Error),
                    UiText.Get("ErrorTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ErrorText.Get(ex),
                UiText.Get("ErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }
}