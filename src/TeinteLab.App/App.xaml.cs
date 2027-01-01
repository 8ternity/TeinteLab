using Microsoft.UI.Xaml;

namespace TeinteLab.App;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        UnhandledException += (_, e) => LogCrash("Application.UnhandledException", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogCrash("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            LogCrash("TaskScheduler.UnobservedTaskException", e.Exception);

        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Elevated helper mode: the main (unelevated) instance relaunches this
        // executable with "runas" to install and associate a profile in the
        // system-wide scope, or to remove one. No window is shown; the exit code and a small
        // status file report the outcome.
        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine.Length >= 6
            && string.Equals(commandLine[1], "--apply-profile", StringComparison.Ordinal))
        {
            Environment.Exit(ProfileBootstrap.Apply(
                commandLine[2],
                commandLine[3],
                commandLine[4],
                commandLine[5]));
            return;
        }

        if (commandLine.Length >= 4
            && string.Equals(commandLine[1], "--remove-profile", StringComparison.Ordinal))
        {
            Environment.Exit(ProfileBootstrap.Remove(commandLine[2], commandLine[3]));
            return;
        }

        try
        {
            _window = new MainWindow();
            _window.Activate();
        }
        catch (Exception ex)
        {
            LogCrash("OnLaunched", ex);
            throw;
        }
    }

    private static void LogCrash(string origin, Exception? ex)
    {
        try
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TeinteLab-crash.log");
            System.IO.File.AppendAllText(path, $"[{DateTime.Now:O}] {origin}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw.
        }
    }
}
