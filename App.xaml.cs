using System.Diagnostics;
using System.Windows;

namespace XoneUncrownedKings;

public static class CrashLog
{
    public static void Write(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(Logger.DataDir);
            File.AppendAllText(Path.Combine(Logger.DataDir, "crash.log"), $"[{DateTime.Now:u}] {ex}\r\n\r\n");
        }
        catch { }
    }
}

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            CrashLog.Write(e.Exception);
            Logger.Error("Unexpected error: " + e.Exception.Message);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => CrashLog.Write(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { CrashLog.Write(e.Exception); e.SetObserved(); };
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SplashWindow? splash = null;
        try
        {
            bool quiet = e.Args.Contains("--minimized");   // started at sign-in: no splash
            if (!quiet && AppState.Current.ShowSplash)
            {
                splash = new SplashWindow();
                splash.Show();
            }

            await RunLoadSteps(splash);

            var window = new MainWindow();
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();

            if (splash != null) await splash.CloseAsync();
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex);
            try { splash?.Close(); } catch { }
            MessageBox.Show(
                "XONE UNCROWNED KINGS could not start.\n\n" + ex.GetType().Name + ": " + ex.Message +
                (ex.InnerException != null ? "\n\nInner: " + ex.InnerException.Message : "") +
                "\n\nDetails were saved to:\n" + Path.Combine(Logger.DataDir, "crash.log"),
                "XONE UNCROWNED KINGS - startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <summary>Does the real start-up work off the UI thread while the splash animates.</summary>
    static async Task RunLoadSteps(SplashWindow? splash)
    {
        var steps = new (string Key, Action Work)[]
        {
            ("splash_1", () => { _ = AppState.Current; _ = Loc.I; }),
            ("splash_2", () => { _ = Sys.CpuName(); _ = Sys.IsAdmin(); }),
            ("splash_3", () => { _ = Catalog.All.Count(); }),
            ("splash_4", () => { _ = GameManager.Games.Count; _ = Boost.Apps.Count; }),
            ("splash_5", () =>
            {
                try { using var c = new PerformanceCounter("Processor", "% Processor Time", "_Total"); c.NextValue(); }
                catch { }
            }),
        };

        for (int i = 0; i < steps.Length; i++)
        {
            splash?.SetProgress((double)i / steps.Length, Loc.T(steps[i].Key));
            var work = steps[i].Work;
            var task = Task.Run(work);
            if (splash != null) await Task.WhenAll(task, Task.Delay(380));
            else await task;
        }

        splash?.SetProgress(1.0, Loc.T("splash_6"));
        if (splash != null) await Task.Delay(560);
    }
}
