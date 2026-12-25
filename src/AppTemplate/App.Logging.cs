using AppTemplate.Services.Logging;
using Serilog;
using Serilog.Extensions.Logging;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace AppTemplate;

/// <summary>The file log and the crash handlers. See docs/logging.md.</summary>
public partial class App
{
    private static string _logFolder = "";
    private static Serilog.Core.Logger _fileLogger = null!;
    private ILogger _bootstrapLogger = null!;

    /// <summary>The host's pipeline once it's up, the bootstrap file logger until then.</summary>
    private ILogger Log
    {
        get
        {
            try
            {
                return Host?.Services.GetService<ILogger<App>>() ?? _bootstrapLogger;
            }
            catch (ObjectDisposedException)
            {
                return _bootstrapLogger;
            }
        }
    }

    // Runs before the host exists, so startup crashes are recorded too.
    private void StartFileLogging()
    {
        _logFolder = ResolveLogFolder();
        _fileLogger = CreateFileLogger(_logFolder);
        _bootstrapLogger = new SerilogLoggerFactory(_fileLogger).CreateLogger<App>();

        // No path here: it often contains the user's account name, and this file gets shared.
        _bootstrapLogger.LogInformation("Starting");

        RegisterGlobalExceptionHandlers();
    }

    // Nothing is marked handled: the goal is diagnosis, not hiding faults.
    private void RegisterGlobalExceptionHandlers()
    {
        UnhandledException += (_, e) =>
            Log.LogCritical(e.Exception, "Unhandled UI exception: {Message}", e.Message);

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.LogCritical(
                e.ExceptionObject as Exception,
                "Unhandled exception (terminating: {IsTerminating})",
                e.IsTerminating);

        TaskScheduler.UnobservedTaskException += (_, e) =>
            Log.LogError(e.Exception, "Unobserved task exception");

#if __ANDROID__
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            Log.LogCritical(e.Exception, "Unhandled Android exception");
#endif
    }

    private static string ResolveLogFolder()
    {
        string? appData = null;
        try
        {
            appData = LogPaths.ChooseAppDataPath(
                OperatingSystem.IsBrowser(),
                OperatingSystem.IsTvOS(),
                () => Windows.Storage.ApplicationData.Current.LocalFolder.Path,
                () => Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path,
                Path.GetTempPath);
        }
        catch (Exception)
        {
            // No app data folder on this head; fall back below.
        }

        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Path.Combine(Path.GetTempPath(), "AppTemplate");
        }

        var folder = LogPaths.GetFolder(appData);
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception)
        {
            // The app just runs without a log file.
        }

        return folder;
    }

    private static Serilog.Core.Logger CreateFileLogger(string logFolder) =>
        new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Enrich.FromLogContext()
            .WriteTo.File(
                LogPaths.GetFilePath(logFolder),
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
                rollingInterval: RollingInterval.Infinite,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: LogPaths.FileSizeLimitBytes,
                retainedFileCountLimit: LogPaths.RetainedFileCountLimit)
            .CreateLogger();
}
