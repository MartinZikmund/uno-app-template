using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The app's sections and which one is open. Every shell shows its navigation from here.
/// </summary>
public partial class SectionsViewModel : ObservableObject
{
    private const int MaxBottomBarItems = 5;

    private readonly INavigationService _navigationService;
    private readonly List<SectionItem> _items;

    public SectionsViewModel(IEnumerable<AppSection> sections, INavigationService navigationService, IStringLocalizer localizer)
    {
        _navigationService = navigationService;

        List<SectionItem> items = [.. sections.Select(section => new SectionItem(section, localizer[section.TitleKey]))];
        MenuItems = [.. items.Where(item => !item.IsFooter)];
        FooterItems = [.. items.Where(item => item.IsFooter)];
        _items = [.. MenuItems, .. FooterItems];

        // When they don't all fit, "More" takes the last place.
        var bottomBarCount = _items.Count <= MaxBottomBarItems ? _items.Count : MaxBottomBarItems - 1;
        BottomBarItems = _items[..bottomBarCount];
        MoreItems = _items[bottomBarCount..];
    }

    public List<SectionItem> MenuItems { get; }

    public List<SectionItem> FooterItems { get; }

    /// <summary>The section the app starts in.</summary>
    public SectionItem First => _items[0];

    /// <summary>The sections with a place of their own in the bottom bar.</summary>
    public List<SectionItem> BottomBarItems { get; }

    /// <summary>The sections the bottom bar shows under "More". Empty when all of them fit.</summary>
    public List<SectionItem> MoreItems { get; }

    /// <summary>
    /// The open section, or <see langword="null"/> when the page isn't in <see cref="AppSections"/>. Also reported when a page
    /// refused to be left, so the shell should always show it again, even if it's the same.
    /// </summary>
    [ObservableProperty]
    public partial SectionItem? Selected { get; private set; }

    /// <summary>Opens the app's first page, unless a page is open already.</summary>
    public void OpenFirst()
    {
        if (!_navigationService.HasPage)
        {
            Choose(First);
        }
    }

    /// <summary>
    /// Opens a section. Does nothing when it's open, so a control can report every change of its selection here.
    /// </summary>
    public void Choose(SectionItem item)
    {
        if (item.Section != _navigationService.CurrentSection)
        {
            item.Definition.Open(_navigationService);
            UpdateSelection();

            if (Selected != item)
            {
                // The page refused to be left, but the control that was used may show the other section already.
                OnPropertyChanged(nameof(Selected));
            }
        }
    }

    /// <summary>Selects the section of the page that's open now. The window calls it after every navigation.</summary>
    public void UpdateSelection()
        => Selected = _items.FirstOrDefault(item => item.Section == _navigationService.CurrentSection);
}
