using AppTemplate.Core.ViewModels;

namespace AppTemplate.Core.Navigation;

/// <summary>
/// The app's navigation, in the order users see it. The app starts in the first section.
/// </summary>
public static class AppSections
{
    public static IReadOnlyList<AppSection> All { get; } = new List<AppSection>
    {
        //#if (explorerShell)
        // The folders. Without this line, the explorer shell has nothing to show.
        new(NavigationSection.Folders, "SampleFolders", "\uE8B7", navigation => navigation.Navigate<FolderViewModel>()),
        //#endif
        new(NavigationSection.Main, "Home", "\uE80F", navigation => navigation.Navigate<MainViewModel>()),
        new(NavigationSection.Settings, "Settings", "\uE713", navigation => navigation.Navigate<SettingsViewModel>(), IsFooter: true),
    };
}
