using AppTemplate.Core.Explorer;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The folders in the explorer shell, and where the user is in them. See docs/explorer.md.
/// </summary>
/// <remarks>
/// Every folder and item opens a page, so Back works as everywhere else: it returns to what was open before, also after
/// a jump through the path. Another item from the same folder takes the place of the open one, or Back would go through
/// all of them.
/// </remarks>
public sealed partial class ExplorerViewModel : ObservableObject, IDisposable
{
    private readonly INavigationService _navigationService;
    //#if (rating)
    private readonly IAppRatingService _rating;
    //#endif
    private readonly CancellationTokenSource _windowClosed = new();

    // One for each page that Back leads to, oldest first, and the open one at the end. Null for a page of another section.
    private readonly List<ExplorerPlace?> _places = [];
    private ExplorerPlace? _opening;

    public ExplorerViewModel(
        IExplorerSource source,
        SectionsViewModel sections,
        INavigationService navigationService,
        //#if (rating)
        IAppRatingService rating,
        //#endif
        ILogger<ExplorerViewModel> logger)
    {
        _navigationService = navigationService;
        //#if (rating)
        _rating = rating;
        //#endif
        Section = sections.MenuItems.Concat(sections.FooterItems).First(section => section.Section == NavigationSection.Folders);
        Root = new(new ExplorerFolder("", Section.Title, Section.Glyph), parent: null, source, logger, _windowClosed.Token);
    }

    /// <summary>The section the folders belong to.</summary>
    public SectionItem Section { get; }

    /// <summary>The top level.</summary>
    public FolderNode Root { get; }

    /// <summary><see langword="null"/> while another section is open.</summary>
    [ObservableProperty]
    public partial ExplorerPlace? Place { get; private set; }

    /// <summary>Opens an entry of the open folder.</summary>
    public void Open(ExplorerEntry entry)
    {
        if (Place is not { } place)
        {
            return;
        }

        if (entry is ExplorerItem item)
        {
            if (item.Id != place.Item?.Id)
            {
                Navigate(new(place.Folder, item, IsPageOpen: true), item.Open);
            }
        }
        else if (place.Folder.Folders.FirstOrDefault(folder => folder.Folder.Id == entry.Id) is { } folder)
        {
            Open(folder);
        }
    }

    /// <summary>Opens a folder from anywhere, such as from the tree.</summary>
    public void Open(FolderNode folder)
    {
        // An item of this folder is open, so the folder itself is just one step back.
        while (Place is { IsPageOpen: true } && Place.Folder == folder && _places is [.., { } previous, _] && previous.Folder == folder)
        {
            if (!_navigationService.GoBack())
            {
                break;
            }
        }

        if (Place is not { IsPageOpen: false } || Place.Folder != folder)
        {
            Navigate(new(folder, Item: null, IsPageOpen: false), navigation => navigation.Navigate<FolderViewModel>(folder));
        }
    }

    /// <summary>One level up: from an item to its folder, from a folder to the one it's in.</summary>
    public void OpenParent()
    {
        if (Place is { } place && (place.IsPageOpen ? place.Folder : place.Folder.Parent) is { } parent)
        {
            Open(parent);
        }
    }

    /// <summary>
    /// Loads a folder again. Call it after your app added, changed or removed something in there. If that was the open folder,
    /// the one it was in opens.
    /// </summary>
    /// <param name="folderId"><see langword="null"/> for the open folder, "" for the top level.</param>
    public async Task ReloadAsync(string? folderId = null)
    {
        var folder = folderId is null ? Place?.Folder : Find(Root, folderId);

        // One that isn't loaded yet gets the change anyway when somebody opens it.
        if (folder is not null and not { State: FolderState.NotLoaded })
        {
            await folder.LoadAsync(again: true);
            if (Place is { Folder.IsRemoved: true } place)
            {
                Open(place.Folder.Path.Last(other => !other.IsRemoved));
            }
        }
    }

    /// <summary>
    /// The shell calls it after every navigation.
    /// </summary>
    /// <param name="isFolderPage">Whether it's the page of <see cref="FolderViewModel"/>.</param>
    /// <param name="backStackDepth">How many pages Back leads to.</param>
    /// <returns>How many of those pages to drop, starting with the last one, because this page takes their place.</returns>
    public int PageOpened(bool isBack, bool isFolderPage, int backStackDepth)
    {
        var replaced = 0;
        if (isBack)
        {
            _places.RemoveRange(Math.Min(backStackDepth + 1, _places.Count), Math.Max(0, _places.Count - backStackDepth - 1));
        }
        else
        {
            // The app may have cleared the way back.
            _places.RemoveRange(0, Math.Max(0, _places.Count - backStackDepth));

            var place = _opening ?? GetPlaceOfOtherPage(isFolderPage);
            while (_opening?.Item is not null && _places is [.., { IsPageOpen: true } last] && last.Folder == place?.Folder)
            {
                _places.RemoveAt(_places.Count - 1);
                replaced++;
            }

            _places.Add(place);
        }

        _opening = null;
        Place = _places.LastOrDefault();
        //#if (rating)
        if (isBack && Place is { IsPageOpen: false } && Place.Folder == Root)
        {
            _ = AskForRatingAsync(Place);
        }

        //#endif
        return replaced;
    }

    public void Dispose()
    {
        _windowClosed.Cancel();
        _windowClosed.Dispose();
    }

    partial void OnPlaceChanged(ExplorerPlace? value) => _ = value?.Folder.LoadAsync();

    private static FolderNode? Find(FolderNode folder, string id) =>
        folder.Folder.Id == id ? folder : folder.Folders.Select(inner => Find(inner, id)).FirstOrDefault(found => found is not null);

    private void Navigate(ExplorerPlace place, Action<INavigationService> open)
    {
        _opening = place;
        open(_navigationService);
        _opening = null;
    }

    // Not opened from the folders: a section, or a page that an item's page opened.
    private ExplorerPlace? GetPlaceOfOtherPage(bool isFolderPage)
    {
        if (isFolderPage)
        {
            return new(Root, Item: null, IsPageOpen: false);
        }

        if (_navigationService.CurrentSection != NavigationSection.Folders)
        {
            return null;
        }

        var previous = _places.LastOrDefault();
        return new(previous?.Folder ?? Root, previous?.Item, IsPageOpen: true);
    }

    //#if (rating)
    /// <summary>How long the user has to stay at the top level before the store's rating prompt.</summary>
    public TimeSpan PauseBeforeRating { get; init; } = TimeSpan.FromSeconds(2);

    // The app starts here and not on the main page, so coming back here is the pause to ask in. See docs/app-rating.md.
    private async Task AskForRatingAsync(ExplorerPlace place)
    {
        await Task.Delay(PauseBeforeRating);
        if (Place == place)
        {
            await _rating.TryPromptForRatingAsync();
        }
    }
    //#endif
}
