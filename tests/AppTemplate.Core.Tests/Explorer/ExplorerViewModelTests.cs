using AppTemplate.Core.Explorer;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;
//#if (rating)
using Moq;
//#endif
using static AppTemplate.Core.Tests.Explorer.FakeExplorer;

namespace AppTemplate.Core.Tests.Explorer;

[TestClass]
public class ExplorerViewModelTests
{
    private readonly FakeExplorer _explorer = new()
    {
        Contents =
        {
            [""] = [Folder("a"), Folder("b"), Item("top")],
            ["a"] = [Folder("a1"), Item("x"), Item("y")],
            ["a1"] = [Item("deep")],
        },
    };

    [TestInitialize]
    public void OpenApp() => _explorer.OpenFolders();

    [TestMethod]
    public void Section_OpenedFirst_ShowsTheTopLevel()
    {
        _explorer.Shown.Should().Be("Library");
        _explorer.ViewModel.Root.Entries.Should().HaveCount(3);
        _explorer.Loaded.Should().Equal("");
    }

    [TestMethod]
    public void Back_AfterFolders_ReturnsThroughEachOfThem()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        _explorer.Shown.Should().Be("Library/a/a1");

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library/a");

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library");
    }

    [TestMethod]
    public void Back_AfterAJumpThroughThePath_ReturnsToWhereTheJumpStarted()
    {
        _explorer.Open("a");
        _explorer.Open("a1");

        _explorer.ViewModel.Open(_explorer.ViewModel.Root);
        _explorer.Shown.Should().Be("Library");

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library/a/a1");
    }

    [TestMethod]
    public void Open_SeveralItems_BackReturnsToTheirFolder()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Open("y");
        _explorer.Shown.Should().Be("Library/a [y]");
        _explorer.Pages.Should().Equal("", "a", "y");

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library/a");
    }

    [TestMethod]
    public void Open_ItemAfterAPageOfAnotherOne_TakesThePlaceOfBoth()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("page of x");
        _explorer.Shown.Should().Be("Library/a [x]", "the page belongs to the item it was opened from");

        _explorer.Open("y");

        _explorer.Pages.Should().Equal("", "a", "y");
        _explorer.Shown.Should().Be("Library/a [y]");
    }

    [TestMethod]
    public void Open_ItemOfAnotherVisitToTheFolder_StaysInTheWayBack()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.ViewModel.Open(_explorer.ViewModel.Root);
        _explorer.Open("a");
        _explorer.Open("y");

        _explorer.Pages.Should().Equal("", "a", "x", "", "a", "y");
    }

    [TestMethod]
    public void Open_TheOpenEntry_DoesNothing()
    {
        _explorer.Open("a");
        _explorer.ViewModel.Open(_explorer.ViewModel.Place!.Folder);
        _explorer.Open("x");
        _explorer.Open("x");

        _explorer.Pages.Should().Equal("", "a", "x");
    }

    [TestMethod]
    public void Open_TheOpenItemBehindAPageOfIt_GoesBackToTheItem()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("page of x");
        _explorer.Navigate<FakePageViewModel>("page of that page");

        _explorer.Open("x");

        _explorer.Pages.Should().Equal("", "a", "x");
        _explorer.Shown.Should().Be("Library/a [x]");
    }

    [TestMethod]
    public void Open_TheOpenItemButItsOwnPageIsGone_OpensItAgain()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("page of x");
        _explorer.ClearBackStack();

        _explorer.Open("x");

        _explorer.Pages.Should().Equal("x");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Open_ThePageStays_AsksItOnlyOnce(bool isItem)
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("unsaved");
        _explorer.PageStays = true;

        if (isItem)
        {
            _explorer.Open("x");
        }
        else
        {
            _explorer.ViewModel.Open(_explorer.ViewModel.Place!.Folder);
        }

        _explorer.TimesAsked.Should().Be(1);
        _explorer.Pages.Should().Equal("", "a", "x", "unsaved");
        _explorer.Shown.Should().Be("Library/a [x]");
    }

    [TestMethod]
    public void Open_AfterThePageStayed_GoesBackToTheFolder()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("unsaved");
        var folder = _explorer.ViewModel.Place!.Folder;
        _explorer.PageStays = true;
        _explorer.ViewModel.Open(folder);

        _explorer.PageStays = false;
        _explorer.ViewModel.Open(folder);

        _explorer.Pages.Should().Equal("", "a");
        _explorer.Shown.Should().Be("Library/a");
    }

    [TestMethod]
    public void Open_ItemFailsToOpen_TheNextPageIsNotTakenForIt()
    {
        _explorer.Contents["a"] = [new ExplorerItem("broken", "", "", _ => throw new InvalidOperationException())];
        _explorer.Open("a");
        var open = () => _explorer.Open("broken");
        open.Should().Throw<InvalidOperationException>();

        _explorer.Navigate<FakePageViewModel>("other");

        _explorer.Shown.Should().Be("Library/a");
    }

    [TestMethod]
    public void Open_FolderOfTheOpenItem_GoesBackToIt()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<FakePageViewModel>("page of x");

        _explorer.ViewModel.Open(_explorer.ViewModel.Place!.Folder);

        _explorer.Pages.Should().Equal("", "a");
        _explorer.Shown.Should().Be("Library/a");
        _explorer.ViewModel.Place!.IsPageOpen.Should().BeFalse();
    }

    [TestMethod]
    public void OpenParent_FromAnItem_GoesUpOneLevelAtATime()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        _explorer.Open("deep");

        _explorer.ViewModel.OpenParent();
        _explorer.Shown.Should().Be("Library/a/a1");

        _explorer.ViewModel.OpenParent();
        _explorer.Shown.Should().Be("Library/a");

        _explorer.ViewModel.OpenParent();
        _explorer.ViewModel.OpenParent();
        _explorer.Shown.Should().Be("Library");
        _explorer.Pages.Should().Equal("", "a", "a1", "a", "");
    }

    [TestMethod]
    public void Place_InAnotherSection_IsNothing()
    {
        _explorer.Open("a");

        _explorer.OpenSettings();
        _explorer.ViewModel.Place.Should().BeNull();

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library/a");
    }

    [TestMethod]
    public void Place_ItemPageOpenedFromAnotherSection_ShowsThePage()
    {
        _explorer.OpenSettings();

        _explorer.Navigate<FakePageViewModel>("x");

        _explorer.Shown.Should().Be("Library");
        _explorer.ViewModel.Place!.IsPageOpen.Should().BeTrue("a phone would show the list instead otherwise");
    }

    [TestMethod]
    public void Back_AfterTheWayBackWasCleared_StillFits()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        _explorer.ClearBackStack();
        _explorer.Open("deep");

        _explorer.GoBack();

        _explorer.Shown.Should().Be("Library/a/a1");
        _explorer.CanGoBack.Should().BeFalse();
    }

    [TestMethod]
    public async Task ReloadAsync_OpenItem_StaysOpenAndTheListIsNew()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Contents["a"] = [Item("new"), Item("x")];

        await _explorer.ViewModel.ReloadAsync();

        _explorer.ViewModel.Place!.Folder.Entries.Select(entry => entry.Id).Should().Equal("new", "x");
        _explorer.Shown.Should().Be("Library/a [x]");
    }

    [TestMethod]
    public async Task ReloadAsync_ById_LoadsOnlyFoldersThatWereLoadedBefore()
    {
        _explorer.Open("a");
        _explorer.Loaded.Clear();

        await _explorer.ViewModel.ReloadAsync("a");
        await _explorer.ViewModel.ReloadAsync("a1");
        await _explorer.ViewModel.ReloadAsync("no such folder");

        _explorer.Loaded.Should().Equal("a");
    }

    [TestMethod]
    public async Task ReloadAsync_OpenFolderIsGone_OpensTheOneAbove()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        _explorer.Contents[""] = [Folder("b")];

        await _explorer.ViewModel.ReloadAsync("");

        _explorer.Shown.Should().Be("Library");
        _explorer.Pages.Should().Equal([""], "Back would lead to the same page or to one that's gone");
    }

    [TestMethod]
    public async Task ReloadAsync_OpenFolderIsMissingOnlyForAMoment_StaysOpen()
    {
        _explorer.Open("a");
        TaskCompletionSource source = new();
        _explorer.BeforeLoading = () => source.Task;

        _explorer.Contents[""] = [Folder("b")];
        var removed = _explorer.ViewModel.ReloadAsync("");
        _explorer.Contents[""] = [Folder("a"), Folder("b")];
        var added = _explorer.ViewModel.ReloadAsync("");
        source.SetResult();
        await Task.WhenAll(removed, added);

        _explorer.Shown.Should().Be("Library/a");
        _explorer.Pages.Should().Equal("", "a");
        _explorer.ViewModel.Place!.Folder.Should().BeSameAs(_explorer.ViewModel.Root.Folders[0]);
    }

    [TestMethod]
    public async Task ReloadAsync_FoldersInTheWayBackAreGone_BackLeavesThemOut()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        _explorer.Open("deep");
        _explorer.ViewModel.Open(_explorer.ViewModel.Root);
        _explorer.Open("b");
        _explorer.Contents[""] = [Folder("b")];

        await _explorer.ViewModel.ReloadAsync("");

        _explorer.Pages.Should().Equal("", "b");
    }

    [TestMethod]
    public async Task ReloadAsync_FolderIsGoneWhileAnotherSectionIsOpen_BackLeavesItOut()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.OpenSettings();
        _explorer.Contents[""] = [Folder("b")];

        await _explorer.ViewModel.ReloadAsync("");
        _explorer.ViewModel.Place.Should().BeNull("Settings stays open");

        _explorer.GoBack();
        _explorer.Shown.Should().Be("Library");
        _explorer.CanGoBack.Should().BeFalse();
    }

    [TestMethod]
    public async Task ReloadAsync_OpenFolderIsGoneButThePageStays_BackLeavesItOutLater()
    {
        _explorer.Open("a");
        _explorer.Contents[""] = [Folder("b")];
        _explorer.PageStays = true;

        await _explorer.ViewModel.ReloadAsync("");
        _explorer.Shown.Should().Be("Library/a");
        _explorer.TimesAsked.Should().Be(1);

        await Task.WhenAll(_explorer.ViewModel.ReloadAsync(""), _explorer.ViewModel.ReloadAsync("b"), _explorer.ViewModel.ReloadAsync(""));
        _explorer.TimesAsked.Should().Be(1, "it has already said no");

        _explorer.PageStays = false;
        _explorer.OpenSettings();
        _explorer.Pages.Should().Equal("", "");
    }

    [TestMethod]
    public async Task ReloadAsync_FolderIsGoneAfterTheWayBackWasCleared_LeavesTheOpenPage()
    {
        _explorer.Open("a");
        _explorer.ViewModel.Open(_explorer.ViewModel.Root);
        _explorer.Open("b");
        _explorer.ClearBackStack();
        _explorer.Contents[""] = [Folder("b")];

        await _explorer.ViewModel.ReloadAsync("");

        _explorer.Pages.Should().Equal("b");
        _explorer.Shown.Should().Be("Library/b");
    }

    [TestMethod]
    public async Task Open_EntryOfAnOpenFolderThatIsGone_OpensTheOneAbove()
    {
        var isOpened = false;
        _explorer.Contents["a"] = [new ExplorerItem("x", "x", "", _ => isOpened = true)];
        _explorer.Open("a");
        _explorer.Contents[""] = [Folder("b")];
        _explorer.PageStays = true;
        await _explorer.ViewModel.ReloadAsync("");
        _explorer.PageStays = false;

        _explorer.Open("x");

        isOpened.Should().BeFalse();
        _explorer.Pages.Should().Equal("");
        _explorer.Shown.Should().Be("Library");
    }

    [TestMethod]
    public void Open_ItemAfterAnotherFolderOpened_DoesNothing()
    {
        // The shell opens a row a moment after the click.
        _explorer.Open("a");
        var item = _explorer.ViewModel.Place!.Folder.Entries.First(entry => entry.Id == "x");
        _explorer.ViewModel.Open(_explorer.ViewModel.Root.Folders[1]);

        _explorer.ViewModel.Open(item);

        _explorer.Pages.Should().Equal("", "a", "b");
        _explorer.Shown.Should().Be("Library/b");
    }

    [TestMethod]
    public async Task Open_ItemAfterItsFolderLoadedAgain_OpensIt()
    {
        _explorer.Open("a");
        var item = _explorer.ViewModel.Place!.Folder.Entries.First(entry => entry.Id == "x");
        _explorer.Contents["a"] = [Item("new"), Item("x")];
        await _explorer.ViewModel.ReloadAsync();

        _explorer.ViewModel.Open(item);

        _explorer.Shown.Should().Be("Library/a [x]");
    }

    [TestMethod]
    public async Task Place_PageOpensFromAFolderThatIsGone_StaysOpen()
    {
        _explorer.Open("a");
        _explorer.Contents[""] = [Folder("b")];
        _explorer.PageStays = true;
        await _explorer.ViewModel.ReloadAsync("");
        _explorer.PageStays = false;

        _explorer.Navigate<FakePageViewModel>("editor");

        _explorer.Pages.Should().Equal(["", "editor"], "going on right away would skip the page's OnNavigatedTo");
    }

    [TestMethod]
    public async Task ReloadAsync_FolderIsGoneAfterAnError_BackLeavesItOut()
    {
        _explorer.Open("a");
        _explorer.ViewModel.Open(_explorer.ViewModel.Root.Folders[1]);
        _explorer.BeforeLoading = () => throw new IOException("offline");
        await _explorer.ViewModel.ReloadAsync("");
        _explorer.Pages.Should().Equal(["", "a", "b"], "nobody knows yet whether they are gone");

        _explorer.BeforeLoading = () => Task.CompletedTask;
        _explorer.Contents[""] = [Folder("b")];
        await _explorer.ViewModel.ReloadAsync("");

        _explorer.Pages.Should().Equal("", "b");
    }

    [TestMethod]
    public async Task Open_FolderThatIsGone_OpensTheOneAbove()
    {
        _explorer.Open("a");
        _explorer.Open("a1");
        var gone = _explorer.ViewModel.Place!.Folder;
        _explorer.ViewModel.Open(_explorer.ViewModel.Root.Folders[1]);
        _explorer.Contents["a"] = [];
        await _explorer.ViewModel.ReloadAsync("a");

        _explorer.ViewModel.Open(gone);

        _explorer.Shown.Should().Be("Library/a");
    }

    [TestMethod]
    public void Dispose_WindowClosed_CancelsLoading()
    {
        _explorer.ViewModel.Dispose();

        _explorer.WindowClosed.IsCancellationRequested.Should().BeTrue();
    }

    [TestMethod]
    public void FolderPage_HasTheTitleOfItsFolder()
    {
        FolderViewModel page = new(_explorer.ViewModel);

        page.OnNavigatedTo(null);
        page.PageTitle.Should().Be("Library");

        page.OnNavigatedTo(_explorer.ViewModel.Root.Folders[0]);
        page.PageTitle.Should().Be("a");
    }

    [TestMethod]
    public async Task FolderPage_FolderGetsAnotherName_ShowsIt()
    {
        FolderViewModel page = new(_explorer.ViewModel);
        page.OnNavigatedTo(_explorer.ViewModel.Root.Folders[0]);
        _explorer.Contents[""] = [new ExplorerFolder("a", "New name")];

        await _explorer.ViewModel.ReloadAsync();

        page.PageTitle.Should().Be("New name");
    }

    //#if (rating)
    [TestMethod]
    public void Back_ToTheTopLevel_AsksForARating()
    {
        _explorer.Open("a");
        _explorer.Open("a1");

        _explorer.GoBack();
        _explorer.Rating.Verify(rating => rating.TryPromptForRatingAsync(), Times.Never);

        _explorer.GoBack();
        _explorer.Rating.Verify(rating => rating.TryPromptForRatingAsync(), Times.Once);
    }
    //#endif
}
