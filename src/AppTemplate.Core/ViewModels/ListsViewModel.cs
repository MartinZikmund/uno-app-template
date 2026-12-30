using AppTemplate.Core.Lists;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The lists of the app's sections in the mail shell, and the open item. See docs/lists.md.
/// </summary>
/// <remarks>
/// An item opens a page, so Back works as everywhere else. Another item takes the place of the open one, or Back would go
/// through all of them.
/// </remarks>
public sealed partial class ListsViewModel : ObservableObject, IDisposable
{
    private readonly INavigationService _navigationService;
    //#if (rating)
    private readonly IAppRatingService _rating;
    private readonly HashSet<SectionList> _seen = [];
    //#endif
    private readonly CancellationTokenSource _windowClosed = new();
    private readonly List<SectionList> _lists;

    // One for each page that Back leads to, oldest first, and the open one at the end.
    private readonly List<OpenPage> _pages = [];
    private ListPlace? _opening;

    public ListsViewModel(
        IEnumerable<IListSource> sources,
        INavigationService navigationService,
        //#if (rating)
        IAppRatingService rating,
        //#endif
        ILogger<ListsViewModel> logger)
    {
        _navigationService = navigationService;
        //#if (rating)
        _rating = rating;
        //#endif
        _lists = [.. sources.Select(source => new SectionList(source, logger, _windowClosed.Token))];
    }

    /// <summary>Back must not lead to the page before the open one anymore.</summary>
    public event Action? PageDropped;

    /// <summary><see langword="null"/> while a section without a list is open.</summary>
    [ObservableProperty]
    public partial ListPlace? Place { get; private set; }

    /// <summary>Opens an item of the shown list.</summary>
    public void Open(ListRow row)
    {
        // The shell opens a row a moment after the click. By then, another section may be open, or the row gone.
        if (Place is not { List: var list } || !list.Rows.Contains(row))
        {
            return;
        }

        // A page that opened from the item. Then it's just a few steps back, unless the app has cleared the way back.
        while (_navigationService.CanGoBack && !IsOpen() && IsOfItem(Place) && _pages is [.., { Place: var previous }, _] && IsOfItem(previous))
        {
            if (!_navigationService.GoBack())
            {
                // The page stays, for example because of unsaved changes.
                return;
            }
        }

        if (!IsOpen())
        {
            OpenInPlaceOfItem(new(list, row.Id, IsPageOpen: true), row.Entry.Open);
        }

        bool IsOpen() => _pages is [.., { IsOwn: true, Place: var place }] && IsOfItem(place);

        bool IsOfItem(ListPlace? place) => place?.List == list && place.ItemId == row.Id;
    }

    /// <summary>
    /// Opens the section's own page in place of an item's. <see cref="SectionsViewModel"/> does nothing then, because the
    /// section is open already.
    /// </summary>
    public void CloseItem(SectionItem section)
    {
        if (Place is { IsPageOpen: true, List: var list } && list.Section == section.Section)
        {
            OpenInPlaceOfItem(new(list, ItemId: null, IsPageOpen: false), section.Definition.Open);
        }
    }

    /// <summary>
    /// Loads a list again. Call it on the UI thread after your app added, changed or removed something in there. The open item
    /// stays open, also if it's gone.
    /// </summary>
    /// <param name="section"><see langword="null"/> for the open section.</param>
    public async Task ReloadAsync(NavigationSection? section = null)
    {
        var list = section is null ? Place?.List : _lists.Find(list => list.Section == section);

        // One that isn't loaded yet gets the change anyway when somebody opens it.
        if (list is not null and not { State: ListState.NotLoaded })
        {
            await list.LoadAsync(again: true);
        }
    }

    /// <summary>
    /// The shell calls it after every navigation.
    /// </summary>
    /// <param name="isSectionPage">Whether it's the page that's next to a list while no item is open.</param>
    /// <param name="backStackDepth">How many pages Back leads to.</param>
    public void PageOpened(bool isBack, bool isSectionPage, int backStackDepth)
    {
        if (isBack)
        {
            _pages.RemoveRange(Math.Min(backStackDepth + 1, _pages.Count), Math.Max(0, _pages.Count - backStackDepth - 1));
        }
        else
        {
            // The app may have cleared the way back.
            _pages.RemoveRange(0, Math.Max(0, _pages.Count - backStackDepth));

            _pages.Add(_opening is null ? GetOtherPage(isSectionPage) : new(_opening, IsOwn: true));
            while (_opening is not null && _pages is [.., { Place: { IsPageOpen: true } last }, _] && last.List == _opening.List)
            {
                DropPageBefore();
            }
        }

        _opening = null;
        Place = _pages.LastOrDefault()?.Place;
        //#if (rating)
        if (Place is { IsPageOpen: false } && !_seen.Add(Place.List))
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

    partial void OnPlaceChanged(ListPlace? oldValue, ListPlace? newValue)
    {
        if (newValue is not null && newValue.List != oldValue?.List)
        {
            _ = newValue.List.LoadAsync();
        }
    }

    // Not opened from the list: a section, or a page that another page opened.
    private OpenPage GetOtherPage(bool isSectionPage)
    {
        if (_lists.Find(list => list.Section == _navigationService.CurrentSection) is not { } list)
        {
            return new(Place: null, IsOwn: false);
        }

        var previous = _pages.LastOrDefault()?.Place;
        return isSectionPage
            ? new(new(list, ItemId: null, IsPageOpen: false), IsOwn: true)
            : new(new(list, previous?.List == list ? previous.ItemId : null, IsPageOpen: true), IsOwn: false);
    }

    // Back then doesn't lead to the item that was open. If its page refuses to be left, nothing changes.
    private void OpenInPlaceOfItem(ListPlace place, Action<INavigationService> open)
    {
        _opening = place;
        try
        {
            open(_navigationService);
        }
        finally
        {
            _opening = null;
        }
    }

    private void DropPageBefore()
    {
        _pages.RemoveAt(_pages.Count - 2);
        PageDropped?.Invoke();
        if (_pages.Count == 1)
        {
            // Android's own Back only notices it this way.
            _navigationService.ClearBackStack();
        }
    }

    //#if (rating)
    /// <summary>How long the user has to stay in the list before the store's rating prompt.</summary>
    public TimeSpan PauseBeforeRating { get; init; } = TimeSpan.FromSeconds(2);

    // The app starts here and not on the main page, so coming back here is the pause to ask in. See docs/app-rating.md.
    private async Task AskForRatingAsync(ListPlace place)
    {
        await Task.Delay(PauseBeforeRating);
        if (Place == place)
        {
            await _rating.TryPromptForRatingAsync();
        }
    }

    //#endif
    /// <param name="Place"><see langword="null"/> for a page of a section without a list.</param>
    /// <param name="IsOwn">Whether the section or the item itself opened it, and not another page.</param>
    private sealed record OpenPage(ListPlace? Place, bool IsOwn);
}
