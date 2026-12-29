//#if (useDialogs)
using AppTemplate.Core.Infrastructure;
//#endif
using AppTemplate.Core.ViewModels;
//#if (useDialogs)
using AppTemplate.Services.Dialogs;
//#endif
using Windows.System;

namespace AppTemplate.Core.Commands;

/// <summary>
/// Everything people can do in the app, listed once. The menus, the row of commands, the bar on phones and the shortcuts
/// all come from here. See docs/menu-commands.md.
/// </summary>
public sealed partial class AppCommands
{
    private readonly WindowShellViewModel _window;
    //#if (useDialogs)
    private readonly IApplication _application;
    private readonly IDialogService _dialogs;
    private readonly IStringLocalizer _localizer;
    //#endif

    public AppCommands(
        SectionsViewModel sections,
        WindowShellViewModel window,
        //#if (useDialogs)
        IApplication application,
        IDialogService dialogs,
        //#endif
        IStringLocalizer localizer)
    {
        _window = window;
        _window.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WindowShellViewModel.CanGoBack))
            {
                GoBackCommand.NotifyCanExecuteChanged();
            }
        };
        //#if (useDialogs)
        _application = application;
        _dialogs = dialogs;
        _localizer = localizer;

        AppCommand about = new("About", localizer["About"], ShowAboutCommand, "\uE946");
        //#endif

        AppCommand back = new("Back", localizer["Back"], GoBackCommand, shortcut: new(VirtualKey.Left, VirtualKeyModifiers.Menu));
        List<AppCommand> exit = [];
        if (HasExit)
        {
            exit.Add(new("Exit", localizer["Exit"], ExitCommand));
        }

        // Settings, usually
        List<AppCommand> footerSections = [.. sections.FooterItems.Select(section => Open(section))];

        Menus =
        [
            new("File", localizer["FileMenu"], footerSections, exit),
            new("Go", localizer["GoMenu"], [back], [.. sections.MenuItems.Select(section => Open(section, isMarked: true))]),
            //#if (useDialogs)
            new("Help", localizer["HelpMenu"], [about]),
            //#endif
        ];

        Bar =
        [
            //#if (useDialogs)
            about,
            //#endif
        ];

        BarEnd = footerSections;

        AppCommand Open(SectionItem section, bool isMarked = false) =>
            new(
                $"{section.Section}",
                section.Title,
                new RelayCommand(() => sections.Choose(section)),
                section.Glyph,
                section.Section == Navigation.NavigationSection.Settings ? Shortcut.Ctrl(Shortcut.Comma) : null)
            {
                Section = isMarked ? section : null,
            };
    }

    public List<AppMenu> Menus { get; }

    /// <summary>The most used ones, in the row below the menus and at the bottom of a phone. Each is in a menu too.</summary>
    public List<AppCommand> Bar { get; }

    /// <summary>The ones at the other end of the row.</summary>
    public List<AppCommand> BarEnd { get; }

    /// <summary>Set by the shell.</summary>
    public IClosableWindow? Window { get; set; }

    // Phones and the web have no windows to close, and macOS has Quit in its own menu.
    private static bool HasExit => OperatingSystem.IsWindows() || OperatingSystem.IsLinux();

    private bool CanGoBack => _window.CanGoBack;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoBack() => _window.GoBack();

    // Not IApplication.Exit, which would skip handlers of the window's Closed event.
    [RelayCommand]
    private void Exit() => Window?.Close();
    //#if (useDialogs)

    [RelayCommand]
    private Task ShowAboutAsync() =>
        _dialogs.ShowAsync(
            _localizer["ApplicationName"],
            $"{_localizer["AboutAppDescription"]}\n\n{_localizer["VersionFormat", _application.AppVersion]}");
    //#endif
}
