using AppTemplate.Core.ViewModels;

namespace AppTemplate.Core.Navigation;

/// <summary>
/// The app's navigation, in the order users see it. The app starts in the first section.
/// </summary>
public static class AppSections
{
    public static IReadOnlyList<AppSection> All { get; } = new List<AppSection>
    {
        //#if (tilesShell)
        // The page with the tiles. It has to be first, so that the app starts there and every way back ends there.
        new(NavigationSection.Start, "ApplicationName", "\uE71D", navigation => navigation.Navigate<StartViewModel>()),
        //#endif
        //#if (explorerShell)
        // The folders. Without this line, the explorer shell has nothing to show.
        new(NavigationSection.Folders, "SampleFolders", "\uE8B7", navigation => navigation.Navigate<FolderViewModel>()),
        //#endif
        new(NavigationSection.Main, "Home", "\uE80F", navigation => navigation.Navigate<MainViewModel>()),
        new(NavigationSection.Settings, "Settings", "\uE713", navigation => navigation.Navigate<SettingsViewModel>(), IsFooter: true),
    };
}
