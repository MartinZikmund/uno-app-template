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
    private readonly Stack<(Type Page, object? Parameter)> _pages = new();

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
        _pages.Reverse().Select(page => page.Parameter is FolderNode folder ? folder.Folder.Id : page.Parameter as string ?? "");

    public bool CanGoBack => _pages.Count > 1;

    public NavigationSection? CurrentSection { get; private set; }

    /// <summary>Whatever the path, the tree and the list show, in one text, such as "Library/a [x]".</summary>
    public string Shown => ViewModel.Place is { } place
        ? string.Join('/', place.Folder.Path.Select(folder => folder.Folder.Title)) + (place.Item is { } item ? $" [{item.Id}]" : "")
        : "";

    public static ExplorerFolder Folder(string id, bool hasFolders = true) => new(id, id, hasFolders: hasFolders);

    public static ExplorerItem Item(string id) => new(id, id, "", navigation => navigation.Navigate<SampleItemViewModel>(id));

    public async Task<List<ExplorerEntry>> GetEntriesAsync(ExplorerFolder? folder, CancellationToken cancellationToken)
    {
        WindowClosed = cancellationToken;
        Loaded.Add(folder?.Id ?? "");
        await BeforeLoading();
        return [.. Contents.GetValueOrDefault(folder?.Id ?? "", [])];
    }

    /// <summary>Opens an entry of the open folder.</summary>
    public void Open(string id) => ViewModel.Open(ViewModel.Place!.Folder.Entries.First(entry => entry.Id == id));

    public void OpenFolders() => Navigate<FolderViewModel>();

    public void OpenSettings() => Navigate<SettingsViewModel>();

    public void Navigate<TViewModel>() => Navigate<TViewModel>(null);

    public void Navigate<TViewModel>(object? parameter)
    {
        // Like the real service, which takes the section from the page it opens.
        CurrentSection = typeof(TViewModel) == typeof(SettingsViewModel) ? NavigationSection.Settings : NavigationSection.Folders;
        var depth = _pages.Count;
        var replaced = ViewModel.PageOpened(isBack: false, typeof(TViewModel) == typeof(FolderViewModel), depth);
        for (var i = 0; i < replaced; i++)
        {
            _pages.Pop();
        }

        _pages.Push((typeof(TViewModel), parameter));
    }

    public bool GoBack()
    {
        if (!CanGoBack)
        {
            return false;
        }

        _pages.Pop();
        var page = _pages.Peek().Page;
        CurrentSection = page == typeof(SettingsViewModel) ? NavigationSection.Settings : NavigationSection.Folders;
        ViewModel.PageOpened(isBack: true, page == typeof(FolderViewModel), _pages.Count - 1);
        return true;
    }

    public void ClearBackStack()
    {
        var current = _pages.Peek();
        _pages.Clear();
        _pages.Push(current);
    }

    public void Initialize() { }
}
