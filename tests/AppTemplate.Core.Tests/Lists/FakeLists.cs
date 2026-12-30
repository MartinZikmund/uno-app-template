using AppTemplate.Core.Lists;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
using AppTemplate.Core.ViewModels;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using Microsoft.Extensions.Logging.Abstractions;
//#if (rating)
using Moq;
//#endif

namespace AppTemplate.Core.Tests.Lists;

/// <summary>
/// Notes with a list the test supplies, and pages that open and go back as in the real shell. The main page has a list with
/// one row, Settings has none.
/// </summary>
internal sealed class FakeLists : IListSource, INavigationService
{
    private readonly List<(Type Page, object? Parameter)> _pages = [];

    public FakeLists()
    {
        ViewModel = new(
            [this, new MainSource()],
            this,
            //#if (rating)
            Rating.Object,
            //#endif
            NullLogger<ListsViewModel>.Instance)
        {
            //#if (rating)
            PauseBeforeRating = TimeSpan.Zero,
            //#endif
        };
        ViewModel.PageDropped += () => _pages.RemoveAt(_pages.Count - 2);
    }

    public ListsViewModel ViewModel { get; }

    public SectionList List => ViewModel.Place!.List;

    //#if (rating)
    public Mock<IAppRatingService> Rating { get; } = new();

    //#endif
    public ListEntry[] Entries { get; set; } = [];

    public int TimesLoaded { get; private set; }

    /// <summary>Set it to make loading wait or fail.</summary>
    public Func<Task> BeforeLoading { get; set; } = () => Task.CompletedTask;

    public CancellationToken WindowClosed { get; private set; }

    public NavigationSection Section => NavigationSection.Notes;

    /// <summary>What each open page got, the current one last. A section's own page has the section's name.</summary>
    public IEnumerable<string> Pages => _pages.Select(page => page.Parameter as string ?? GetSection(page.Page).ToString());

    public bool CanGoBack => _pages.Count > 1;

    public NavigationSection? CurrentSection => _pages is [.., var (page, _)] ? GetSection(page) : null;

    public bool HasPage => _pages.Count > 0;

    /// <summary>Set it for a page that cancels every navigation, for example because of unsaved changes.</summary>
    public bool PageStays { get; set; }

    /// <summary>How often a page that stays was asked to go.</summary>
    public int TimesAsked { get; private set; }

    public int TimesCleared { get; private set; }

    /// <summary>What the shell shows, in one text: "Notes", or "Notes [a]" with an open item.</summary>
    public string Shown => ViewModel.Place is not { } place ? ""
        : place.IsPageOpen ? $"{place.List.Section} [{place.ItemId}]"
        : place.List.Section.ToString();

    public static ListEntry Entry(string id, string? title = null) => new(id, title ?? id, "", navigation => navigation.Navigate<FakePageViewModel>(id));

    public async Task<List<ListEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        WindowClosed = cancellationToken;
        TimesLoaded++;
        List<ListEntry> entries = [.. Entries];

        // Like a slow server, which answers with what was there when it was asked.
        await BeforeLoading();
        return entries;
    }

    /// <summary>Opens a row of the shown list.</summary>
    public void Open(string id) => ViewModel.Open(List.Rows.First(row => row.Id == id));

    public void OpenNotes() => Navigate<SampleNotesViewModel>();

    public void OpenMain() => Navigate<MainViewModel>();

    public void OpenSettings() => Navigate<SettingsViewModel>();

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        if (IsKeptByPage())
        {
            return;
        }

        _pages.Add((typeof(TViewModel), parameter));
        ViewModel.PageOpened(isBack: false, IsSectionPage(typeof(TViewModel)), _pages.Count - 1);
    }

    public bool GoBack()
    {
        // Like the real service, which also returns false if the page stays.
        if (!CanGoBack || IsKeptByPage())
        {
            return false;
        }

        _pages.RemoveAt(_pages.Count - 1);
        ViewModel.PageOpened(isBack: true, IsSectionPage(_pages[^1].Page), _pages.Count - 1);
        return true;
    }

    public void ClearBackStack()
    {
        TimesCleared++;
        _pages.RemoveRange(0, _pages.Count - 1);
    }

    public void Initialize() { }

    private static NavigationSection GetSection(Type page) =>
        page == typeof(SettingsViewModel) ? NavigationSection.Settings :
        page == typeof(MainViewModel) ? NavigationSection.Main :
        NavigationSection.Notes;

    private static bool IsSectionPage(Type page) => page != typeof(FakePageViewModel);

    private bool IsKeptByPage()
    {
        if (PageStays && ++TimesAsked == 100)
        {
            throw new InvalidOperationException("It would ask the page forever.");
        }

        return PageStays;
    }

    private sealed class MainSource : IListSource
    {
        public NavigationSection Section => NavigationSection.Main;

        public Task<List<ListEntry>> GetEntriesAsync(CancellationToken cancellationToken) => Task.FromResult<List<ListEntry>>([Entry("main")]);
    }
}

/// <summary>The page of an item, or one that opens from there.</summary>
internal sealed class FakePageViewModel : ViewModelBase;
