using AppTemplate.Core.Navigation;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The page with the tiles, one for each of the app's sections. A window keeps one, so that it knows which tile was used last.
/// </summary>
public partial class StartViewModel(SectionsViewModel sections) : ViewModelBase
{
    public List<SectionItem> Tiles { get; } = [.. sections.MenuItems.Where(item => item.Section != NavigationSection.Start)];

    /// <summary>What isn't a place to go to in the app, such as Settings. Small buttons, away from the tiles.</summary>
    public List<SectionItem> Buttons => sections.FooterItems;

    /// <summary>What people opened last. It gets the focus when they come back.</summary>
    public SectionItem? LastOpened { get; private set; }

    [RelayCommand]
    private void Open(SectionItem item)
    {
        LastOpened = item;
        sections.Choose(item);
    }
}
