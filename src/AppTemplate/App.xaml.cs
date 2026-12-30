//#if (menuShell)
using AppTemplate.Core.Commands;
//#endif
//#if (explorerShell)
using AppTemplate.Core.Explorer;
//#endif
using AppTemplate.Core.Infrastructure;
//#if (mailShell)
using AppTemplate.Core.Lists;
//#endif
using AppTemplate.Core.Models;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
//#if (sqlite)
#if !__TVOS__
using AppTemplate.Core.Services.Data;
#endif
//#endif
//#if (languagePicker)
using AppTemplate.Core.Services.Localization;
//#endif
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Models;
using Microsoft.Extensions.Options;
//#if (useDialogs)
using AppTemplate.Services.Dialogs;
//#endif
//#if (fileLogging)
using AppTemplate.Services.Logging;
//#endif
using AppTemplate.Services.Navigation;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
//#if (secretStore)
using AppTemplate.Services.Secrets;
//#endif
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using AppTemplate.Shells;
using Uno.Resizetizer;

namespace AppTemplate;

public partial class App : Application, IApplication
{
    public static new App Current => (App)Application.Current;

    public IServiceProvider Services => Host!.Services;

    public string AppVersion
    {
        get
        {
            var version = Windows.ApplicationModel.Package.Current.Id.Version;
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public string? PrivacyPolicyUrl => Services.GetRequiredService<IOptions<AppConfig>>().Value.PrivacyPolicyUrl;

    //#if (worktreeIdentity)
    public string? WorktreeName =>
        string.IsNullOrEmpty(AppEnvironment.WorktreeName) ? null : AppEnvironment.WorktreeName;

    //#endif
    public async Task<bool> OpenLinkAsync(Uri link)
    {
        var opened = await Windows.System.Launcher.LaunchUriAsync(link);
#if __DESKTOP__
        // On Windows, Uno also returns false when a browser that's already running takes the link.
        opened |= OperatingSystem.IsWindows();
#endif
        return opened;
    }

    public App()
    {
        try
        {
            //#if (fileLogging)
            StartFileLogging();
            //#endif
            //#if (languagePicker)
            ApplyChosenLanguage();
            //#endif
            this.InitializeComponent();
        }
        catch (Exception ex)
        {
            HandleStartupFailure(ex);
            throw;
        }
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            await LaunchAsync(args);
        }
        catch (Exception ex)
        {
            HandleStartupFailure(ex);
        }
    }

    private async Task LaunchAsync(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            .Configure(host => host
#if DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(ConfigureLogging, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                .UseLocalization()
                .UseDefaultServiceProvider((context, options) =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                })
                //#if (http)
                .UseHttp((context, services) =>
                {
#if DEBUG
                    services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif
                })
                //#endif
                .ConfigureServices(RegisterServices)
            );

        MainWindow = builder.Window;

#if DEBUG
        MainWindow.UseStudio();
#endif
        MainWindow.SetWindowIcon();

        Host = builder.Build();
        IoC.SetProvider(Host.Services);

        //#if (languagePicker)
        // Forgets a chosen language that the app no longer has, also if nobody opens Settings
        Host.Services.GetRequiredService<LanguageChoice>();

        //#endif
        // Run app lifecycle updates
        var appPreferences = Host.Services.GetRequiredService<IAppPreferences>();
        var appUpdater = Host.Services.GetRequiredService<IAppUpdater>();
        await appUpdater.EnsureAppUpToDateAsync();
        appPreferences.LaunchCount++;

        // Create WindowShell as root content
        if (MainWindow.Content is not WindowShell)
        {
            var shell = new WindowShell(Host.Services, MainWindow);
            MainWindow.Content = shell;
        }

        MainWindow.Activate();
    }

    private static void RegisterServices(HostBuilderContext context, IServiceCollection services)
    {
        // Singleton services
        services.AddSingleton<IApplication>(sp => Current);
        services.AddSingleton(sp => new RepositoryLinks(sp.GetRequiredService<IOptions<AppConfig>>().Value.RepositoryUrl));
        services.AddSingleton<MZikmund.Toolkit.WinUI.Services.IPreferences, Preferences>();
        services.AddSingleton<IAppPreferences, AppPreferences>();
        //#if (languagePicker)
        services.AddSingleton<LanguageChoice>();
        //#endif
        //#if (displayRequest)
        services.AddSingleton<IDisplayWakeLock, DisplayWakeLock>();
        services.AddSingleton<IDisplayRequestManager, DisplayRequestManager>();
        //#endif
        services.AddSingleton<IAppUpdater, Infrastructure.AppUpdater>();
        //#if (sqlite)
        // Web apps on one domain share this folder, so the file is named after the app. Keep the name after release.
#if !__TVOS__
        services.AddSingleton<IDataService>(_ => new SqliteDataService(
            Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "AppTemplate.db")));
        services.AddSingleton<IBackupService, BackupService>();
#endif
        //#endif
        //#if (secretStore)
        services.AddSingleton(SecretStores.Create);
        //#endif
        //#if (fileLogging)
        services.AddSingleton<ILogFolderProvider>(new LogFolderProvider(_logFolder));
        services.AddSingleton<IFolderLauncher, FolderLauncher>();
        //#endif
        //#if (rating)
        services.AddScoped<IStoreReview, StoreReview>();
        services.AddScoped<IAppRatingService, AppRatingService>();
        //#endif

        // Per-window scoped services
        services.AddScoped<IThemeManager, ThemeManager>();
        services.AddScoped<WindowShellProvider>();
        services.AddScoped<IWindowShellProvider>(sp => sp.GetRequiredService<WindowShellProvider>());
        services.AddScoped<IXamlRootProvider>(sp => sp.GetRequiredService<WindowShellProvider>());
        services.AddScoped<IFrameProvider, FrameProvider>();
        //#if (useDialogs)
        services.AddScoped<IDialogCoordinator, DialogCoordinator>();
        services.AddScoped<IDialogService, DialogService>();
        services.AddScoped<IConfirmationDialogService, ConfirmationDialogService>();
        //#if (fileLogging)
        services.AddScoped<IErrorDialogService, ErrorDialogService>();
        //#endif
        //#endif
        //#if (launcher)
        services.AddScoped<ILauncherService, LauncherService>();
        //#endif
        //#if (share)
        services.AddScoped<IShareService, ShareService>();
        //#endif
        //#if (filePicker)
        services.AddScoped<IFilePickerPlatform, FilePickerPlatform>();
        services.AddScoped<IFilePickerService, FilePickerService>();
        //#endif
        services.AddScoped<INavigationService>(sp =>
        {
            var service = new NavigationService(sp.GetRequiredService<IFrameProvider>());
            service.RegisterView(typeof(Views.MainView), typeof(MainViewModel));
            service.RegisterView(typeof(Views.SettingsView), typeof(SettingsViewModel));
            //#if (explorerShell)
            service.RegisterView(typeof(Views.FolderView), typeof(FolderViewModel));
            service.RegisterView(typeof(Views.SampleItemView), typeof(SampleItemViewModel));
            //#endif
            //#if (mailShell)
            service.RegisterView(typeof(Views.SampleNotesView), typeof(SampleNotesViewModel));
            service.RegisterView(typeof(Views.SampleNoteView), typeof(SampleNoteViewModel));
            //#endif
            //#if (tilesShell)
            service.RegisterView(typeof(Views.StartView), typeof(StartViewModel));
            //#endif
            return service;
        });

        // The navigation around the pages. See docs/shells.md.
        //#if (leftShell)
        services.AddScoped<IShell, LeftShell>();
        //#endif
        //#if (topShell)
        services.AddScoped<IShell, TopShell>();
        //#endif
        //#if (storeShell)
        services.AddScoped<IShell, StoreShell>();
        //#endif
        //#if (tabsShell)
        services.AddScoped<IShell, TabsShell>();
        services.AddScoped<TabsViewModel>();
        //#endif
        //#if (menuShell)
        services.AddScoped<IShell, MenuShell>();
        services.AddScoped<AppCommands>();
        services.AddScoped<MenuViewModel>();
        //#endif
        //#if (singleShell)
        services.AddScoped<IShell, SingleShell>();
        //#endif
        //#if (explorerShell)
        services.AddScoped<IShell, ExplorerShell>();
        services.AddScoped<ExplorerViewModel>();
        services.AddScoped<IExplorerSource, SampleFolders>();
        //#endif
        //#if (canvasShell)
        services.AddScoped<IShell, CanvasShell>();
        //#endif
        //#if (mailShell)
        services.AddScoped<IShell, MailShell>();
        services.AddScoped<ListsViewModel>();
        services.AddScoped<IListSource, SampleNotes>();
        //#endif
        //#if (tilesShell)
        services.AddScoped<IShell, TilesShell>();
        services.AddScoped<StartViewModel>();
        //#endif
        //#if (false)
        RepositoryShells.KeepChosen(services);
        //#endif

        // Scoped ViewModels
        services.AddScoped<WindowShellViewModel>();
        services.AddScoped(sp => new SectionsViewModel(
            AppSections.All,
            sp.GetRequiredService<INavigationService>(),
            sp.GetRequiredService<IStringLocalizer>()));
        //#if (false)
        RepositoryShells.LeaveOutSectionsOfOtherShells(services);
        //#endif

        // Transient ViewModels (new instance per navigation)
        services.AddTransient<MainViewModel>();
        services.AddTransient<SettingsViewModel>();
        //#if (explorerShell)
        services.AddTransient<FolderViewModel>();
        services.AddTransient<SampleItemViewModel>();
        //#endif
        //#if (mailShell)
        services.AddTransient<SampleNotesViewModel>();
        services.AddTransient<SampleNoteViewModel>();
        //#endif
    }

    private static void ConfigureLogging(HostBuilderContext context, ILoggingBuilder logBuilder)
    {
        logBuilder
            .SetMinimumLevel(
                context.HostingEnvironment.IsDevelopment() ?
                    LogLevel.Information :
                    LogLevel.Warning)
            .CoreLogLevel(LogLevel.Warning);
        //#if (fileLogging)
        logBuilder.AddFileLog(_fileLogger);
        //#endif
    }
}
