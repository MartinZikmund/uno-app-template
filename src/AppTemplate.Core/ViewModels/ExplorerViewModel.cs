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

    // One for each page that Back leads to, oldest first, and the open one at the end.
    private readonly List<OpenPage> _pages = [];
    private ExplorerPlace? _opening;

    // Whether the open page was asked to leave because its folder is gone. If it stays, it isn't asked again.
    private bool _isAskedToLeave;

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

    /// <summary>
    /// Back must not lead to a page anymore. The number says how many steps back it is, 1 for the last one.
    /// </summary>
    public event Action<int>? PageDropped;

    /// <summary>The section the folders belong to.</summary>
    public SectionItem Section { get; }

    /// <summary>The top level.</summary>
    public FolderNode Root { get; }

    /// <summary><see langword="null"/> while another section is open.</summary>
    [ObservableProperty]
    public partial ExplorerPlace? Place { get; private set; }

    /// <summary>Opens an entry of the open folder. Does nothing if it isn't in there.</summary>
    public void Open(ExplorerEntry entry)
    {
        if (Place is not { } place)
        {
            return;
        }

        if (place.Folder.IsRemoved)
        {
            // Its entries are only still there because the page didn't leave. They are gone too.
            Open(place.Folder);
        }
        else if (entry is ExplorerItem item)
        {
            // The shell opens a row a moment after the click. By then, another folder may be open, or the item gone.
            if (place.Folder.Entries.Exists(other => other.Id == item.Id))
            {
                Open(new(place.Folder, item, IsPageOpen: true), item.Open);
            }
        }
        else if (place.Folder.Folders.FirstOrDefault(folder => folder.Folder.Id == entry.Id) is { } folder)
        {
            Open(folder);
        }
    }

    /// <summary>Opens a folder from anywhere, such as from the tree. If it's gone, the one it was in opens.</summary>
    public void Open(FolderNode folder)
    {
        folder = folder.Path.Last(other => !other.IsRemoved);
        Open(new(folder, Item: null, IsPageOpen: false), navigation => navigation.Navigate<FolderViewModel>(folder));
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
        if (folder is null or { State: FolderState.NotLoaded })
        {
            return;
        }

        await folder.LoadAsync(again: true);
        if (!_navigationService.CanGoBack && _pages.Count > 1)
        {
            // The app has cleared the way back.
            _pages.RemoveRange(0, _pages.Count - 1);
        }

        DropPagesOfGoneFolders();
        if (Place is { Folder.IsRemoved: true } place && !_isAskedToLeave)
        {
            _isAskedToLeave = true;
            Open(place.Folder);
        }
    }

    /// <summary>
    /// The shell calls it after every navigation.
    /// </summary>
    /// <param name="isFolderPage">Whether it's the page of <see cref="FolderViewModel"/>.</param>
    /// <param name="backStackDepth">How many pages Back leads to.</param>
    public void PageOpened(bool isBack, bool isFolderPage, int backStackDepth)
    {
        if (isBack)
        {
            _pages.RemoveRange(Math.Min(backStackDepth + 1, _pages.Count), Math.Max(0, _pages.Count - backStackDepth - 1));
        }
        else
        {
            // The app may have cleared the way back.
            _pages.RemoveRange(0, Math.Max(0, _pages.Count - backStackDepth));

            _pages.Add(_opening is null ? GetOtherPage(isFolderPage) : new(_opening, IsOwn: true));
            while (_opening?.Item is not null && _pages is [.., { Place: { IsPageOpen: true } last }, _] && last.Folder == _opening.Folder)
            {
                DropPage(_pages.Count - 2);
            }
        }

        _opening = null;
        _isAskedToLeave = false;
        DropPagesOfGoneFolders();
        Place = _pages.LastOrDefault()?.Place;
        //#if (rating)
        if (isBack && Place is { IsPageOpen: false } && Place.Folder == Root)
        {
            _ = AskForRatingAsync(Place);
        }

        //#endif
    }

    public void Dispose()
    {
        _windowClosed.Cancel();
        _windowClosed.Dispose();
    }

    partial void OnPlaceChanged(ExplorerPlace? value)
    {
        if (value is not null)
        {
            _ = value.Folder.LoadAsync();
        }
    }

    private static FolderNode? Find(FolderNode folder, string id) =>
        folder.Folder.Id == id ? folder : folder.Folders.Select(inner => Find(inner, id)).FirstOrDefault(found => found is not null);

    private void Open(ExplorerPlace target, Action<INavigationService> open)
    {
        // An item of the folder is open, or a page that opened from the item. Then it's just a few steps back, unless the app
        // has cleared the way back.
        while (_navigationService.CanGoBack && !IsOpen() && Contains(Place) && _pages is [.., { Place: var previous }, _] && Contains(previous))
        {
            if (!_navigationService.GoBack())
            {
                // The page stays, for example because of unsaved changes.
                return;
            }
        }

        if (!IsOpen())
        {
            _opening = target;
            try
            {
                open(_navigationService);
            }
            finally
            {
                _opening = null;
            }
        }

        bool IsOpen() => _pages is [.., { IsOwn: true, Place: { } place }] && place.Folder == target.Folder && place.Item?.Id == target.Item?.Id;

        bool Contains(ExplorerPlace? place) =>
            place?.Folder == target.Folder && (target.Item is null || place.Item?.Id == target.Item.Id);
    }

    // Not opened from the folders: a section, or a page that an item's page opened.
    private OpenPage GetOtherPage(bool isFolderPage)
    {
        if (isFolderPage)
        {
            return new(new(Root, Item: null, IsPageOpen: false), IsOwn: true);
        }

        if (_navigationService.CurrentSection != NavigationSection.Folders)
        {
            return new(Place: null, IsOwn: false);
        }

        var previous = _pages.LastOrDefault()?.Place;
        return new(new(previous?.Folder ?? Root, previous?.Item, IsPageOpen: true), IsOwn: false);
    }

    private void DropPagesOfGoneFolders()
    {
        for (var i = _pages.Count - 2; i >= 0; i--)
        {
            // Without the pages between them, the same folder may be there twice in a row.
            if (_pages[i].Place is { } place && (place.Folder.IsRemoved || (!place.IsPageOpen && place == _pages[i + 1].Place)))
            {
                DropPage(i);
            }
        }
    }

    private void DropPage(int index)
    {
        _pages.RemoveAt(index);
        PageDropped?.Invoke(_pages.Count - index);
        if (_pages.Count == 1)
        {
            // Android's own Back only notices it this way.
            _navigationService.ClearBackStack();
        }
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
    /// <param name="Place"><see langword="null"/> for a page of another section.</param>
    /// <param name="IsOwn">Whether the folder or the item itself opened it, and not another page.</param>
    private sealed record OpenPage(ExplorerPlace? Place, bool IsOwn);
}
