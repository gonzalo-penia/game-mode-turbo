using System.IO;
using System.Windows;
using System.Windows.Threading;
using GameModeTurbo.Core.Engine;
using GameModeTurbo.Core.Persistence;

namespace GameModeTurbo.UI;

public partial class App : Application
{
    private bool _isHeadlessCheck;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var isSmokeTest = e.Args.Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase));
        var isDryRunCheck = e.Args.Any(a => string.Equals(a, "--dry-run-check", StringComparison.OrdinalIgnoreCase));
        _isHeadlessCheck = isSmokeTest || isDryRunCheck;

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        try
        {
            if (isDryRunCheck)
            {
                var baseDirectory = AppContext.BaseDirectory;
                var configStore = new JsonConfigStore(Path.Combine(baseDirectory, "config.json"));
                var config = configStore.Load();
                var engine = TurboEngine.CreateDefault(baseDirectory);
                var result = engine.SimulateAsync(config).GetAwaiter().GetResult();
                Shutdown(result.Success ? 0 : 1);
                return;
            }

            var mainWindow = new MainWindow();

            if (isSmokeTest)
            {
                var timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(10)
                };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    Shutdown(0);
                };

                mainWindow.ContentRendered += (_, _) =>
                {
                    timer.Stop();
                    Shutdown(0);
                };

                timer.Start();
            }

            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            HandleFatalException(ex, "Error al iniciar GameModeTurbo");
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleFatalException(e.Exception, "Error no controlado en la interfaz");
        e.Handled = true;
        Shutdown(1);
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            HandleFatalException(ex, "Error fatal de ejecución");
        }
    }

    private void HandleFatalException(Exception ex, string context)
    {
        var logPath = TryWriteCrashLog(context, ex);
        var message = $"{context}: {ex.Message}" + (logPath is not null ? $"{Environment.NewLine}{Environment.NewLine}Registro guardado en:{Environment.NewLine}{logPath}" : string.Empty);

        if (_isHeadlessCheck)
        {
            Console.Error.WriteLine(message);
            Console.Error.WriteLine(ex.ToString());
            return;
        }

        MessageBox.Show(
            message,
            "GameModeTurbo — Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static string? TryWriteCrashLog(string context, Exception ex)
    {
        try
        {
            var logsDir = Path.Combine(AppContext.BaseDirectory, "logs");
            Directory.CreateDirectory(logsDir);
            var filePath = Path.Combine(logsDir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            var content = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}{Environment.NewLine}{ex}{Environment.NewLine}";
            File.WriteAllText(filePath, content);
            return filePath;
        }
        catch
        {
            return null;
        }
    }
}
