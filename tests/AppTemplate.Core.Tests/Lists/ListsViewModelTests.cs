using AppTemplate.Core.Lists;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;
//#if (rating)
using Moq;
//#endif
using static AppTemplate.Core.Tests.Lists.FakeLists;

namespace AppTemplate.Core.Tests.Lists;

[TestClass]
public class ListsViewModelTests
{
    private readonly FakeLists _lists = new() { Entries = [Entry("a"), Entry("b"), Entry("c")] };
    private readonly SectionItem _notes = new(new(NavigationSection.Notes, "", "", navigation => navigation.Navigate<SampleNotesViewModel>()), "");

    [TestInitialize]
    public void OpenApp() => _lists.OpenNotes();

    [TestMethod]
    public void Section_OpenedFirst_ShowsItsListAndNoItem()
    {
        _lists.Shown.Should().Be("Notes");
        _lists.List.Rows.Should().HaveCount(3);
        _lists.TimesLoaded.Should().Be(1);
    }

    [TestMethod]
    public void Section_WithoutAList_ShowsNoList()
    {
        _lists.OpenSettings();
        _lists.ViewModel.Place.Should().BeNull();

        _lists.GoBack();
        _lists.Shown.Should().Be("Notes");
        _lists.TimesLoaded.Should().Be(1, "the list is still there");
    }

    [TestMethod]
    public void Open_SeveralItems_BackClosesTheLastOne()
    {
        _lists.Open("a");
        _lists.Open("b");
        _lists.Open("c");
        _lists.Shown.Should().Be("Notes [c]");
        _lists.Pages.Should().Equal("Notes", "c");

        _lists.GoBack();

        _lists.Shown.Should().Be("Notes");
        _lists.CanGoBack.Should().BeFalse();
    }

    [TestMethod]
    public void Open_ItemAfterAPageOfAnotherOne_TakesThePlaceOfBoth()
    {
        _lists.Open("a");
        _lists.Navigate<FakePageViewModel>("page of a");
        _lists.Shown.Should().Be("Notes [a]");

        _lists.Open("b");

        _lists.Pages.Should().Equal("Notes", "b");
    }

    [TestMethod]
    public void Open_ItemOfAnotherVisitToTheSection_StaysInTheWayBack()
    {
        _lists.Open("a");
        _lists.OpenSettings();
        _lists.OpenNotes();
        _lists.Open("b");

        _lists.Pages.Should().Equal("Notes", "a", "Settings", "Notes", "b");
    }

    [TestMethod]
    public void Open_TheOpenItem_DoesNothing()
    {
        _lists.Open("a");
        _lists.Open("a");

        _lists.Pages.Should().Equal("Notes", "a");
    }

    [TestMethod]
    public void Open_TheOpenItemBehindAPageOfIt_GoesBackToTheItem()
    {
        _lists.Open("a");
        _lists.Navigate<FakePageViewModel>("page of a");
        _lists.Navigate<FakePageViewModel>("page of that page");

        _lists.Open("a");

        _lists.Pages.Should().Equal("Notes", "a");
        _lists.Shown.Should().Be("Notes [a]");
    }

    [TestMethod]
    public void Open_TheOpenItemButItsOwnPageIsGone_OpensItAgain()
    {
        _lists.Open("a");
        _lists.Navigate<FakePageViewModel>("page of a");
        _lists.ClearBackStack();

        _lists.Open("a");

        _lists.Pages.Should().Equal("a");
    }

    [TestMethod]
    [DataRow("a", DisplayName = "Back to the item")]
    [DataRow("b", DisplayName = "Another item")]
    public void Open_ThePageStays_AsksItOnlyOnceAndKeepsTheItem(string id)
    {
        _lists.Open("a");
        _lists.Navigate<FakePageViewModel>("unsaved");
        _lists.PageStays = true;

        _lists.Open(id);

        _lists.TimesAsked.Should().Be(1);
        _lists.Pages.Should().Equal("Notes", "a", "unsaved");
        _lists.Shown.Should().Be("Notes [a]");
    }

    [TestMethod]
    public void Open_AfterThePageStayed_OpensTheItem()
    {
        _lists.Open("a");
        _lists.PageStays = true;
        _lists.Open("b");

        _lists.PageStays = false;
        _lists.Navigate<FakePageViewModel>("page of a");
        _lists.Shown.Should().Be("Notes [a]", "the item that didn't open has nothing to do with it");
        _lists.Open("b");

        _lists.Pages.Should().Equal("Notes", "b");
    }

    [TestMethod]
    public async Task Open_ItemFailsToOpen_TheNextPageIsNotTakenForIt()
    {
        _lists.Entries = [new("broken", "", "", _ => throw new InvalidOperationException())];
        await _lists.ViewModel.ReloadAsync();
        var open = () => _lists.Open("broken");
        open.Should().Throw<InvalidOperationException>();

        _lists.OpenSettings();

        _lists.ViewModel.Place.Should().BeNull();
    }

    [TestMethod]
    public void Open_WhileAnotherSectionIsOpen_DoesNothing()
    {
        var row = _lists.List.Rows[0];
        _lists.OpenSettings();

        _lists.ViewModel.Open(row);

        _lists.Pages.Should().Equal("Notes", "Settings");
    }

    [TestMethod]
    public void Open_WhileTheListOfAnotherSectionIsOpen_DoesNothing()
    {
        var row = _lists.List.Rows[0];
        _lists.OpenMain();

        _lists.ViewModel.Open(row);

        _lists.Pages.Should().Equal("Notes", "Main");
        _lists.Shown.Should().Be("Main", "the shell opens a row a moment after the click, and the other section came in between");
    }

    [TestMethod]
    public async Task Open_ItemIsGoneFromTheList_DoesNothing()
    {
        var row = _lists.List.Rows[0];
        _lists.Entries = [Entry("b")];
        await _lists.ViewModel.ReloadAsync();

        _lists.ViewModel.Open(row);

        _lists.Pages.Should().Equal("Notes");
    }

    [TestMethod]
    public void CloseItem_ItemWithoutAWayBack_OpensTheSectionsOwnPage()
    {
        FakeLists lists = new();
        lists.Navigate<FakePageViewModel>("from a notification");
        lists.CanGoBack.Should().BeFalse();

        lists.ViewModel.CloseItem(_notes);

        lists.Shown.Should().Be("Notes");
        lists.Pages.Should().Equal(["Notes"], "Back would open the closed item again");
        lists.CanGoBack.Should().BeFalse();
        lists.TimesCleared.Should().Be(1, "Android's own Back only notices it this way");
    }

    [TestMethod]
    public void CloseItem_ItemWithoutAWayBackStays_KeepsItUntilItGoes()
    {
        FakeLists lists = new();
        lists.Navigate<FakePageViewModel>("from a notification");

        lists.PageStays = true;
        lists.ViewModel.CloseItem(_notes);
        lists.TimesAsked.Should().Be(1);
        lists.Pages.Should().Equal("from a notification");
        lists.Shown.Should().Be("Notes []");

        lists.PageStays = false;
        lists.Navigate<FakePageViewModel>("page of it");
        lists.Pages.Should().Equal(["from a notification", "page of it"], "the section that didn't open has nothing to do with it");

        lists.ViewModel.CloseItem(_notes);
        lists.Pages.Should().Equal("Notes");
    }

    [TestMethod]
    public void CloseItem_AnotherSectionWasOpenBefore_BackLeadsThere()
    {
        FakeLists lists = new();
        lists.OpenSettings();
        lists.Navigate<FakePageViewModel>("from a notification");

        lists.ViewModel.CloseItem(_notes);

        lists.Pages.Should().Equal("Settings", "Notes");
        lists.TimesCleared.Should().Be(0);
    }

    [TestMethod]
    public void CloseItem_ThePageStays_AsksItOnlyOnceAndKeepsTheItem()
    {
        _lists.Open("a");
        _lists.PageStays = true;

        _lists.ViewModel.CloseItem(_notes);

        _lists.TimesAsked.Should().Be(1);
        _lists.Shown.Should().Be("Notes [a]");
    }

    [TestMethod]
    public void CloseItem_NoItemOfTheSectionIsOpen_DoesNothing()
    {
        _lists.ViewModel.CloseItem(_notes);
        _lists.Pages.Should().Equal(["Notes"], "the section's own page is open already");

        _lists.OpenMain();
        _lists.Open("main");
        _lists.ViewModel.CloseItem(_notes);
        _lists.Pages.Should().Equal(["Notes", "Main", "main"], "the item belongs to another section");

        _lists.OpenSettings();
        _lists.ViewModel.CloseItem(_notes);
        _lists.Pages.Should().Equal("Notes", "Main", "main", "Settings");
    }

    [TestMethod]
    public void Place_ItemPageOpenedFromAnotherSection_ShowsThePage()
    {
        _lists.OpenSettings();

        _lists.Navigate<FakePageViewModel>("x");

        _lists.ViewModel.Place!.IsPageOpen.Should().BeTrue("a phone would show the list instead otherwise");
        _lists.ViewModel.Place.ItemId.Should().BeNull("nobody knows which one it is");
    }

    [TestMethod]
    public void Place_PageOpenedFromTheSectionsOwn_ShowsThePage()
    {
        _lists.Navigate<FakePageViewModel>("new note");

        _lists.Shown.Should().Be("Notes []");

        _lists.GoBack();
        _lists.Shown.Should().Be("Notes");
    }

    [TestMethod]
    public void Back_FromAnotherSection_ShowsTheItemAgain()
    {
        _lists.Open("a");
        _lists.OpenSettings();

        _lists.GoBack();

        _lists.Shown.Should().Be("Notes [a]");
    }

    [TestMethod]
    public void Back_AfterTheWayBackWasCleared_StillFits()
    {
        _lists.Open("a");
        _lists.Navigate<FakePageViewModel>("page of a");
        _lists.ClearBackStack();
        _lists.OpenSettings();

        _lists.GoBack();

        _lists.Shown.Should().Be("Notes [a]");
        _lists.CanGoBack.Should().BeFalse();
    }

    [TestMethod]
    public async Task ReloadAsync_OpenItemIsGone_ItsPageStays()
    {
        _lists.Open("a");
        _lists.Entries = [Entry("b")];

        await _lists.ViewModel.ReloadAsync();

        _lists.List.Rows.Select(row => row.Id).Should().Equal("b");
        _lists.Shown.Should().Be("Notes [a]", "a list of unread messages leaves out the open one, and somebody is reading it");

        _lists.Open("b");
        _lists.Pages.Should().Equal("Notes", "b");
    }

    [TestMethod]
    public async Task ReloadAsync_FromAnotherSection_LoadsTheListThatChanged()
    {
        _lists.OpenSettings();
        _lists.Entries = [Entry("new")];

        await _lists.ViewModel.ReloadAsync();
        _lists.TimesLoaded.Should().Be(1, "Settings has no list");

        await _lists.ViewModel.ReloadAsync(NavigationSection.Notes);
        _lists.GoBack();
        _lists.List.Rows.Select(row => row.Id).Should().Equal("new");
        _lists.TimesLoaded.Should().Be(2);
    }

    [TestMethod]
    public async Task ReloadAsync_SectionNobodyOpenedYet_WaitsForThat()
    {
        FakeLists lists = new();

        await lists.ViewModel.ReloadAsync(NavigationSection.Notes);

        lists.TimesLoaded.Should().Be(0);
    }

    [TestMethod]
    public void Section_OpenedAgainAfterAnError_TriesAgain()
    {
        FakeLists lists = new() { Entries = [Entry("a")], BeforeLoading = () => throw new IOException("offline") };
        lists.OpenNotes();
        lists.List.HasFailed.Should().BeTrue();
        lists.OpenSettings();
        lists.BeforeLoading = () => Task.CompletedTask;

        lists.GoBack();

        lists.List.Rows.Should().ContainSingle();
    }

    [TestMethod]
    public void Dispose_WindowClosed_CancelsLoading()
    {
        _lists.ViewModel.Dispose();

        _lists.WindowClosed.IsCancellationRequested.Should().BeTrue();
    }
    //#if (rating)

    [TestMethod]
    public void Back_ToTheList_AsksForARating()
    {
        _lists.Rating.VerifyNoOtherCalls();
        _lists.Open("a");
        _lists.Rating.VerifyNoOtherCalls();

        _lists.GoBack();

        _lists.Rating.Verify(rating => rating.TryPromptForRatingAsync(), Times.Once);
    }

    [TestMethod]
    public void Section_OpenedAgain_AsksForARating()
    {
        _lists.OpenSettings();

        _lists.OpenNotes();

        _lists.Rating.Verify(rating => rating.TryPromptForRatingAsync(), Times.Once);
    }

    //#endif
}
