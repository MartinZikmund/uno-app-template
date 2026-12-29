using AppTemplate.Core.Navigation;
using AppTemplate.Core.Tests.Fakes;
//#if (rating)
using AppTemplate.Core.Tests.Services.Rating;
//#endif
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Navigation;

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class TabsViewModelTests
{
    private const NavigationSection Home = (NavigationSection)0;
    private const NavigationSection Other = (NavigationSection)1000;

    private readonly FakeNavigationService _navigation = new();
    private readonly FakeStringLocalizer _localizer = new();
    //#if (rating)
    private readonly FakeAppRatingService _rating = new();
    //#endif
    private readonly FakeTabsView _view = new();
    private readonly Dictionary<DocumentTab, List<object>> _pages = [];
    private readonly SectionsViewModel _sections;
    private readonly WindowShellViewModel _window;
    private TabsViewModel _tabs;

    public TabsViewModelTests()
    {
        _sections = new(
            [
                new(Home, "Home", "home", _ => Show(Home)),
                new(Other, "Other", "other", _ => Show(Other), IsFooter: true),
            ],
            _navigation,
            _localizer);
        _window = new(
            _navigation,
            //#if (rating)
            _rating,
            //#endif
            _localizer)
        {
            //#if (rating)
            PauseBeforeRating = TimeSpan.Zero,
            //#endif
        };
        _tabs = new(_sections, _navigation, _window) { View = _view };
        _tabs.PropertyChanged += (_, _) => UpdateSection();
        _sections.OpenFirst();
    }

    [TestMethod]
    public void Active_AtStartup_IsTheOnlyTabAndHasTheFirstSection()
    {
        _tabs.Tabs.Should().Equal(_tabs.Active);
        _tabs.Active.Title.Should().Be("Home");
        _tabs.Active.Glyph.Should().Be("home");
    }

    [TestMethod]
    public void NewTab_Always_OpensTheFirstSectionInATabAtTheEnd()
    {
        var first = _tabs.Active;

        _tabs.NewTab();

        _tabs.Tabs.Should().Equal(first, _tabs.Active);
        _tabs.Active.Should().NotBe(first);
        _tabs.Active.Title.Should().Be("Home");
    }

    [TestMethod]
    public void Open_SameKeyTwice_GoesBackToTheFirstTab()
    {
        OpenDocument("a.txt");
        var tab = _tabs.Active;
        _tabs.NewTab();

        // Equal, but not the same object
        OpenDocument(string.Concat("a", ".txt"));

        _tabs.Active.Should().Be(tab);
        _tabs.Tabs.Should().HaveCount(3);
        OpenPages.Should().Equal("a.txt");
    }

    [TestMethod]
    public void Open_ItsTabShowsAnotherPage_OpensThereAgain()
    {
        OpenDocument("a.txt");
        var tab = _tabs.Active;
        Show("b.txt");
        _tabs.NewTab();

        OpenDocument("a.txt");

        _tabs.Active.Should().Be(tab);
        OpenPages.Should().Equal("a.txt", "b.txt", "a.txt");
        _tabs.Tabs.Should().HaveCount(3);
    }

    [TestMethod]
    public void Open_ItsTabWentBackToIt_OnlySwitchesThere()
    {
        OpenDocument("a.txt");
        Show("b.txt");
        GoBack();
        _tabs.NewTab();

        OpenDocument("a.txt");

        OpenPages.Should().Equal("a.txt");
    }

    [TestMethod]
    public void Open_ItsTabWentBackToTheFirstOfTwo_OnlySwitchesThere()
    {
        OpenDocument("a.txt");
        Show("b.txt");
        OpenDocument("a.txt");
        GoBack();
        GoBack();

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("a.txt");
    }

    [TestMethod]
    public void Open_ItsTabWentBackAndForwardToIt_OnlySwitchesThere()
    {
        ShowInItsTab("list", "a.txt");
        GoBack();
        GoForward("a.txt");

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("list", "a.txt");
    }

    [TestMethod]
    public void Open_ItsTabShowsAnotherPageInItsPlace_OpensThereAgain()
    {
        ShowInItsTab("list", "a.txt");
        GoBack();
        Show("b.txt");

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("list", "b.txt", "a.txt");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void Open_ItsTabClearedTheWayBack_OpensThereAgain(int length)
    {
        OpenDocument("a.txt");
        for (var i = 1; i < length; i++)
        {
            Show($"{i}.txt");
        }

        Show("b.txt");
        OpenPages.RemoveRange(0, length);
        Show("c.txt");
        GoBack();

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("b.txt", "a.txt");
    }

    [TestMethod]
    public void Open_ItsTabClearedTheWayBackAndWentForward_OpensThereAgain()
    {
        OpenDocument("a.txt");
        Show("1.txt");
        Show("b.txt");
        Show("c.txt");
        GoBack();
        OpenPages.RemoveRange(0, 2);
        GoForward("c.txt");
        GoBack();

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("b.txt", "a.txt");
    }

    // Such as two new notes, which have no name to pass to their page yet
    [TestMethod]
    public void Open_ItsTabShowsAnEqualPage_OpensThereAgain()
    {
        _tabs.Open(_ => Show("new note"), key: "draft");
        Show("new note");

        _tabs.Open(_ => Show("new note"), key: "draft");

        OpenPages.Should().HaveCount(3);
    }

    [TestMethod]
    public void Open_PageInItsTabStays_ShowsThatPageAndTriesAgainNextTime()
    {
        OpenDocument("a.txt");
        var tab = _tabs.Active;
        Show("unsaved.txt");
        _tabs.NewTab();

        _tabs.Open(_ => { }, key: "a.txt");

        _tabs.Active.Should().Be(tab);
        OpenPages.Should().Equal("a.txt", "unsaved.txt");

        ReopenFromAnotherTab();

        OpenPages.Should().Equal("a.txt", "unsaved.txt", "a.txt");
    }

    [TestMethod]
    [DataRow("a.txt")]
    [DataRow(null)]
    public void Open_NothingOpens_LeavesNoTabBehind(string? key)
    {
        var tabs = OpenThree();
        _tabs.ActivateAt(0);

        _tabs.Open(_ => { }, key);

        _tabs.Tabs.Should().Equal(tabs);
        _tabs.Active.Should().Be(tabs[0]);
        _view.Removed.Should().ContainSingle();
    }

    [TestMethod]
    public void Open_Fails_RemovesItsTabAndGoesBack()
    {
        var tabs = OpenThree();
        _tabs.ActivateAt(0);

        ShouldFail(() => _tabs.Open(_ => throw new InvalidOperationException("No such page"), key: "a.txt"));

        _tabs.Tabs.Should().Equal(tabs);
        _tabs.Active.Should().Be(tabs[0]);
        _view.Removed.Should().ContainSingle();
    }

    [TestMethod]
    public void Open_FailedBefore_TriesAgain()
    {
        ShouldFail(() => _tabs.Open(_ => throw new InvalidOperationException("No such page"), key: "a.txt"));

        OpenDocument("a.txt");

        _tabs.Tabs.Should().HaveCount(2);
        OpenPages.Should().Equal("a.txt");
    }

    [TestMethod]
    public void Open_FailsInTheTabItHad_KeepsThatTabAndTriesAgain()
    {
        var first = _tabs.Active;
        OpenDocument("a.txt");
        var tab = _tabs.Active;
        Show("b.txt");
        _tabs.Activate(first);

        ShouldFail(() => _tabs.Open(_ => FailAfterNavigating(), key: "a.txt"));

        _tabs.Active.Should().Be(first);
        _tabs.Tabs.Should().Equal(first, tab);

        OpenDocument("a.txt");
        OpenPages.Should().Equal("a.txt", "b.txt", "a.txt", "a.txt");

        void FailAfterNavigating()
        {
            Show("a.txt");
            throw new InvalidOperationException("The page doesn't load");
        }
    }

    // Such as a first page that opens the documents from last time
    [TestMethod]
    public void Open_WhileAPageIsOpening_KeepsTheTitleOfItsTab()
    {
        PageViewModel page = new() { PageTitle = "List" };
        _tabs.Open(_ =>
        {
            Show(Other);
            // The frame has the page, but the window doesn't know it before its OnNavigatedTo is done.
            _view.Pages[_tabs.Active] = page;
            OpenDocument("a.txt");
        });
        var list = _tabs.Tabs[1];

        list.Title.Should().Be("List");
        list.Glyph.Should().Be("other");

        _tabs.Activate(list);

        _window.Title.Should().Be("List");
    }

    [TestMethod]
    public void Open_WithoutKey_AlwaysOpensATab()
    {
        _tabs.Open(_ => Show("a.txt"));
        _tabs.Open(_ => Show("a.txt"));

        _tabs.Tabs.Should().HaveCount(3);
    }

    [TestMethod]
    public void OpenSection_First_AlwaysOpensATab()
    {
        _tabs.OpenSection(_sections.MenuItems[0]);

        _tabs.Tabs.Should().HaveCount(2);
    }

    [TestMethod]
    public void OpenSection_Other_OpensOneTab()
    {
        var other = _sections.FooterItems[0];
        _tabs.OpenSection(other);
        var tab = _tabs.Active;
        _tabs.ActivateAt(0);

        _tabs.OpenSection(other);

        _tabs.Active.Should().Be(tab);
        _tabs.Tabs.Should().HaveCount(2);
        tab.Title.Should().Be("Other");
    }

    [TestMethod]
    public void OpenSection_ItsTabShowsAnotherSection_OpensTheSectionThere()
    {
        var other = _sections.FooterItems[0];
        _tabs.OpenSection(other);
        Show(Home);

        _tabs.OpenSection(other);

        _navigation.CurrentSection.Should().Be(Other);
        _tabs.Tabs.Should().HaveCount(2);
    }

    [TestMethod]
    public void NewTab_OnlyFooterSections_OpensTheFirstOne()
    {
        SectionsViewModel sections = new([new(Other, "Other", "other", _ => Show(Other), IsFooter: true)], _navigation, _localizer);
        _tabs = new(sections, _navigation, _window);

        _tabs.NewTab();
        _tabs.OpenSection(sections.FooterItems[0]);

        _tabs.Tabs.Should().HaveCount(3);
        _navigation.CurrentSection.Should().Be(Other);
    }

    [TestMethod]
    public void Close_ActiveTab_ActivatesTheNextOne()
    {
        var tabs = OpenThree();
        _tabs.Activate(tabs[1]);

        _tabs.Close(tabs[1]);

        _tabs.Tabs.Should().Equal(tabs[0], tabs[2]);
        _tabs.Active.Should().Be(tabs[2]);
        _view.Removed.Should().Equal(tabs[1]);
    }

    [TestMethod]
    public void Close_ActiveTabAtTheEnd_ActivatesTheOneBefore()
    {
        var tabs = OpenThree();

        _tabs.Close(tabs[2]);

        _tabs.Active.Should().Be(tabs[1]);
    }

    [TestMethod]
    public void Close_AnotherTab_KeepsTheActiveOne()
    {
        var tabs = OpenThree();

        tabs[0].CloseCommand.Execute(null);

        _tabs.Tabs.Should().Equal(tabs[1], tabs[2]);
        _tabs.Active.Should().Be(tabs[2]);
    }

    [TestMethod]
    public void Close_SameTabTwice_DoesNothing()
    {
        var tabs = OpenThree();

        _tabs.Close(tabs[0]);
        _tabs.Close(tabs[0]);

        _tabs.Tabs.Should().HaveCount(2);
    }

    [TestMethod]
    public void Close_LastTab_ClosesTheWindow()
    {
        var tab = _tabs.Active;
        _view.CanCloseWindow = true;

        _tabs.Close(tab);

        _view.WindowsClosed.Should().Be(1);

        // The page can still ask the user to stay.
        _tabs.Tabs.Should().Equal(tab);
    }

    [TestMethod]
    public void Close_LastTabWhereTheWindowStays_MakesWayForANewOne()
    {
        var tab = _tabs.Active;

        _tabs.Close(tab);

        _tabs.Tabs.Should().Equal(_tabs.Active);
        _tabs.Active.Should().NotBe(tab);
        _tabs.Active.Title.Should().Be("Home");
    }

    [TestMethod]
    public void Close_LastTabAndNoNewOneOpens_KeepsIt()
    {
        SectionsViewModel sections = new([new(Home, "Home", "home", _ => { })], _navigation, _localizer);
        _tabs = new(sections, _navigation, _window) { View = _view };
        var tab = _tabs.Active;

        _tabs.Close(tab);

        _tabs.Tabs.Should().Equal(tab);
        _tabs.Active.Should().Be(tab);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(-1, 1)]
    public void ActivateNext_AtTheEnd_StartsOver(int step, int expected)
    {
        var tabs = OpenThree();

        _tabs.ActivateNext(step);

        _tabs.Active.Should().Be(tabs[expected]);
    }

    [TestMethod]
    public void ActivateNext_AfterMovingTabs_FollowsTheirNewOrder()
    {
        var tabs = OpenThree();
        _tabs.Tabs.Move(2, 0);

        _tabs.ActivateNext();

        _tabs.Active.Should().Be(tabs[0]);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(3)]
    public void ActivateAt_NoSuchTab_KeepsTheActiveOne(int index)
    {
        var tabs = OpenThree();

        _tabs.ActivateAt(index);

        _tabs.Active.Should().Be(tabs[2]);
    }

    [TestMethod]
    public void Title_OfAPageInTheBackground_KeepsFollowingIt()
    {
        PageViewModel page = new() { PageTitle = "a.txt" };
        _window.ShowPage(page);
        var tab = _tabs.Active;
        tab.Title.Should().Be("a.txt");
        _tabs.NewTab();

        page.PageTitle = "b.txt";

        tab.Title.Should().Be("b.txt");
        _tabs.Active.Title.Should().Be("Home");
    }

    [TestMethod]
    public void Active_Changed_ShowsItsPageInTheWindow()
    {
        _window.ShowPage(new PageViewModel { PageTitle = "a.txt" });
        _tabs.NewTab();
        _window.Title.Should().BeEmpty();

        _tabs.ActivateAt(0);

        _window.Title.Should().Be("a.txt");
    }

    //#if (rating)
    [TestMethod]
    public void Activate_BackToTheMainPage_AsksForARating()
    {
        OpenMainAndAnotherPage();

        _tabs.ActivateAt(0);

        _rating.Prompts.Should().Be(1);
    }

    [TestMethod]
    public void Close_BackToTheMainPage_DoesNotAskForARating()
    {
        OpenMainAndAnotherPage();

        _tabs.Close(_tabs.Active);

        _tabs.Active.Should().Be(_tabs.Tabs[0]);
        _rating.Prompts.Should().Be(0);
    }

    [TestMethod]
    public void NewTab_WithTheMainPage_DoesNotAskForARating()
    {
        OpenMainAndAnotherPage();

        _tabs.NewTab();
        _window.ShowPage(new MainViewModel(_localizer));

        _rating.Prompts.Should().Be(0);
    }

    [TestMethod]
    public void Open_FailsOnTheMainPage_DoesNotAskForARating()
    {
        OpenMainAndAnotherPage();
        _tabs.ActivateAt(0);
        var before = _rating.Prompts;

        ShouldFail(() => _tabs.Open(_ => throw new InvalidOperationException("No such page")));

        _rating.Prompts.Should().Be(before);
    }

    // Such as a first page that opens the document from last time, which is gone
    [TestMethod]
    public void Open_FailsWhileTheMainPageIsOpening_DoesNotAskForARating()
    {
        OpenMainAndAnotherPage();
        MainViewModel page = new(_localizer);

        _tabs.Open(_ =>
        {
            Show(Home);
            _view.Pages[_tabs.Active] = page;
            ShouldFail(() => _tabs.Open(_ => throw new InvalidOperationException("No such page")));
            // The window gets the page once its OnNavigatedTo is done.
            _window.ShowPage(page);
        });

        _rating.Prompts.Should().Be(0);
    }

    [TestMethod]
    public async Task Close_WhileTheRatingPromptWaits_DoesNotAskForARating()
    {
        WindowShellViewModel window = new(_navigation, _rating, _localizer) { PauseBeforeRating = TimeSpan.FromMilliseconds(50) };
        _tabs = new(_sections, _navigation, window);
        window.ShowPage(new MainViewModel(_localizer));
        _tabs.NewTab();
        window.ShowPage(new PageViewModel());

        _tabs.ActivateAt(0);
        _tabs.ActivateAt(1);
        _tabs.Close(_tabs.Active);
        await Task.Delay(500);

        _rating.Prompts.Should().Be(0);
    }

    private void OpenMainAndAnotherPage()
    {
        _window.ShowPage(new MainViewModel(_localizer));
        _tabs.NewTab();
        _window.ShowPage(new PageViewModel());
    }

    //#endif
    private DocumentTab[] OpenThree()
    {
        _tabs.NewTab();
        _tabs.NewTab();
        return [.. _tabs.Tabs];
    }

    private static void ShouldFail(Action open) => open.Should().Throw<InvalidOperationException>();

    private void OpenDocument(string name) => _tabs.Open(_ => Show(name), key: name);

    private void ShowInItsTab(string first, string document)
    {
        _tabs.Open(_ =>
        {
            Show(first);
            Show(document);
        }, key: document);
    }

    private void ReopenFromAnotherTab()
    {
        _tabs.NewTab();
        OpenDocument("a.txt");
    }

    // The way back in the active tab, and the open page at its end
    private List<object> OpenPages
    {
        get
        {
            if (!_pages.TryGetValue(_tabs.Active, out var pages))
            {
                _pages.Add(_tabs.Active, pages = []);
            }

            return pages;
        }
    }

    // What a frame, the shell and the window do together when a page opens
    private void Show(object page)
    {
        OpenPages.Add(page);
        _tabs.Active.OnNavigated(OpenPages.Count - 1, NavigationMode.New);
        UpdateSection();
    }

    private void GoBack()
    {
        OpenPages.RemoveAt(OpenPages.Count - 1);
        _tabs.Active.OnNavigated(OpenPages.Count - 1, NavigationMode.Back);
        UpdateSection();
    }

    private void GoForward(object page)
    {
        OpenPages.Add(page);
        _tabs.Active.OnNavigated(OpenPages.Count - 1, NavigationMode.Forward);
        UpdateSection();
    }

    // What the window does after a navigation and after another tab became active
    private void UpdateSection()
    {
        _navigation.CurrentSection = OpenPages.OfType<NavigationSection?>().LastOrDefault();
        _sections.UpdateSelection();
    }

    private sealed class FakeTabsView : ITabsView
    {
        public bool CanCloseWindow { get; set; }

        public int WindowsClosed { get; private set; }

        public List<DocumentTab> Removed { get; } = [];

        /// <summary>What the frame of a tab shows.</summary>
        public Dictionary<DocumentTab, ViewModelBase> Pages { get; } = [];

        public bool TryCloseWindow()
        {
            if (CanCloseWindow)
            {
                WindowsClosed++;
            }

            return CanCloseWindow;
        }

        public ViewModelBase? GetPage(DocumentTab tab) => Pages.GetValueOrDefault(tab);

        public void RemovePages(DocumentTab tab) => Removed.Add(tab);
    }

    private sealed class PageViewModel : ViewModelBase
    {
    }
}
