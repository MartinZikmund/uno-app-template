using AppTemplate.Core.Explorer;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using Microsoft.Extensions.Logging.Abstractions;
//#if (rating)
using Moq;
//#endif

namespace AppTemplate.Core.Tests.Explorer;

/// <summary>An explorer with folders the test supplies, and pages that open and go back as in the real shell.</summary>
internal sealed class FakeExplorer : IExplorerSource, INavigationService
{
    private readonly List<(Type Page, object? Parameter)> _pages = [];

    public FakeExplorer()
    {
        SectionsViewModel sections = new(
        [
            new(NavigationSection.Folders, "Library", "", navigation => navigation.Navigate<FolderViewModel>()),
            new(NavigationSection.Settings, "Settings", "", navigation => navigation.Navigate<SettingsViewModel>(), IsFooter: true),
        ], this, new FakeStringLocalizer());
        ViewModel = new(
            this,
            sections,
            this,
            //#if (rating)
            Rating.Object,
            //#endif
            NullLogger<ExplorerViewModel>.Instance)
        {
            //#if (rating)
            PauseBeforeRating = TimeSpan.Zero,
            //#endif
        };
        ViewModel.PageDropped += stepsBack => _pages.RemoveAt(_pages.Count - 1 - stepsBack);
    }

    public ExplorerViewModel ViewModel { get; }

    //#if (rating)
    public Mock<IAppRatingService> Rating { get; } = new();

    //#endif
    /// <summary>What's in each folder. The top level has the id "".</summary>
    public Dictionary<string, ExplorerEntry[]> Contents { get; } = [];

    /// <summary>Ids of the folders that were loaded, oldest first.</summary>
    public List<string> Loaded { get; } = [];

    /// <summary>Set it to make loading wait or fail.</summary>
    public Func<Task> BeforeLoading { get; set; } = () => Task.CompletedTask;

    public CancellationToken WindowClosed { get; private set; }

    /// <summary>What each open page got, the current one last. A folder has its id, the top level "".</summary>
    public IEnumerable<string> Pages =>
        _pages.Select(page => page.Parameter is FolderNode folder ? folder.Folder.Id : page.Parameter as string ?? "");

    public bool CanGoBack => _pages.Count > 1;

    public NavigationSection? CurrentSection { get; private set; }

    public bool HasPage => _pages.Count > 0;

    /// <summary>Set it for a page that cancels every navigation, for example because of unsaved changes.</summary>
    public bool PageStays { get; set; }

    /// <summary>How often a page that stays was asked to go.</summary>
    public int TimesAsked { get; private set; }

    /// <summary>Whatever the path, the tree and the list show, in one text, such as "Library/a [x]".</summary>
    public string Shown => ViewModel.Place is { } place
        ? string.Join('/', place.Folder.Path.Select(folder => folder.Folder.Title)) + (place.Item is { } item ? $" [{item.Id}]" : "")
        : "";

    public static ExplorerFolder Folder(string id, bool hasFolders = true) => new(id, id, hasFolders: hasFolders);

    public static ExplorerItem Item(string id) => new(id, id, "", navigation => navigation.Navigate<FakePageViewModel>(id));

    public async Task<List<ExplorerEntry>> GetEntriesAsync(ExplorerFolder? folder, CancellationToken cancellationToken)
    {
        WindowClosed = cancellationToken;
        Loaded.Add(folder?.Id ?? "");
        List<ExplorerEntry> entries = [.. Contents.GetValueOrDefault(folder?.Id ?? "", [])];

        // Like a slow server, which answers with what was there when it was asked.
        await BeforeLoading();
        return entries;
    }

    /// <summary>Opens an entry of the open folder.</summary>
    public void Open(string id) => ViewModel.Open(ViewModel.Place!.Folder.Entries.First(entry => entry.Id == id));

    public void OpenFolders() => Navigate<FolderViewModel>();

    public void OpenSettings() => Navigate<SettingsViewModel>();

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        if (IsKeptByPage())
        {
            return;
        }

        // Like the real service, which takes the section from the page it opens.
        CurrentSection = typeof(TViewModel) == typeof(SettingsViewModel) ? NavigationSection.Settings : NavigationSection.Folders;
        _pages.Add((typeof(TViewModel), parameter));
        ViewModel.PageOpened(isBack: false, typeof(TViewModel) == typeof(FolderViewModel), _pages.Count - 1);
    }

    public bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        // The real one also returns true if the page stays.
        if (IsKeptByPage())
        {
            return true;
        }

        _pages.RemoveAt(_pages.Count - 1);
        var page = _pages[^1].Page;
        CurrentSection = page == typeof(SettingsViewModel) ? NavigationSection.Settings : NavigationSection.Folders;
        ViewModel.PageOpened(isBack: true, page == typeof(FolderViewModel), _pages.Count - 1);
        return true;
    }

    public void ClearBackStack() => _pages.RemoveRange(0, _pages.Count - 1);

    public void Initialize() { }

    private bool IsKeptByPage()
    {
        if (PageStays && ++TimesAsked == 100)
        {
            throw new InvalidOperationException("It would ask the page forever.");
        }

        return PageStays;
    }
}

/// <summary>The page of an item, or one that opens from there.</summary>
internal sealed class FakePageViewModel : ViewModelBase;
