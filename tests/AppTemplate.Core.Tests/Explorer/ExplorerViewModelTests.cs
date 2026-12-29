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
        _explorer.Navigate<SampleItemViewModel>("page of x");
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
    public void Open_FolderOfTheOpenItem_GoesBackToIt()
    {
        _explorer.Open("a");
        _explorer.Open("x");
        _explorer.Navigate<SampleItemViewModel>("page of x");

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

        _explorer.Navigate<SampleItemViewModel>("x");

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
