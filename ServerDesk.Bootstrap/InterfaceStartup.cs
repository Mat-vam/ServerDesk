using System.Diagnostics;
using System.Reflection;
using ServerDesk.Core.Errors;
using ServerDesk.Core.Services;

namespace ServerDesk.Bootstrap;

public static class InterfaceStartup
{
    private const string SelectedInterfaceArgument = "--serverdesk-selected-interface";

    public static async Task<(bool Redirected, Exception? Error)> StartPreferredAsync(
        AppSettingsService settings,
        string currentMode,
        IReadOnlyList<string> arguments)
    {
        if (arguments.Contains(SelectedInterfaceArgument))
            return (false, null);

        string? preferredMode = await settings.GetInterfaceModeAsync();

        if (preferredMode is null || preferredMode == currentMode)
            return (false, null);

        try
        {
            string? executable = FindExecutable(preferredMode);

            if (executable is null)
                throw new AppException(AppErrorCode.InterfaceLaunchFailed);

            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = Path.GetDirectoryName(executable)!,
                UseShellExecute = true
            };

            startInfo.ArgumentList.Add(SelectedInterfaceArgument);

            using var process = Process.Start(startInfo);

            if (process is null)
                throw new AppException(AppErrorCode.InterfaceLaunchFailed);

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex is AppException
                ? ex
                : new AppException(
                    AppErrorCode.InterfaceLaunchFailed,
                    ex.Message,
                    ex));
        }
    }

    private static string? FindExecutable(string mode)
    {
        string projectName = mode == "wpf" ? "ServerDesk.Wpf" : "ServerDesk.TUI";
        string executableName = projectName + ".exe";

        // Wspólny katalog obu opublikowanych interfejsów.
        string localPath = Path.Combine(AppContext.BaseDirectory, executableName);

        if (File.Exists(localPath))
            return localPath;

        // Katalogi wynikowe projektów uruchamianych z Visual Studio.
        string configuration = Assembly.GetEntryAssembly()?
            .GetCustomAttribute<AssemblyConfigurationAttribute>()?
            .Configuration ?? "Debug";

        string framework = mode == "wpf" ? "net10.0-windows" : "net10.0";

        for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            string projectPath = Path.Combine(
                directory.FullName,
                projectName,
                projectName + ".csproj");

            if (!File.Exists(projectPath))
                continue;

            string outputPath = Path.Combine(
                directory.FullName,
                projectName,
                "bin",
                configuration,
                framework,
                executableName);

            if (File.Exists(outputPath))
                return outputPath;
        }

        return null;
    }
}