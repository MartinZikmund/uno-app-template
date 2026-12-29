using AppTemplate.Core.Navigation;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class SectionsViewModelTests
{
    private readonly FakeNavigationService _navigation = new();

    [TestMethod]
    public void Items_FooterSections_AreSeparateFromTheMenu()
    {
        var sections = Create(menuCount: 2);

        sections.MenuItems.Select(item => item.Title).Should().Equal("Title 0", "Title 1");
        sections.FooterItems.Select(item => item.Title).Should().Equal("Preferences");
    }

    [TestMethod]
    public void Items_Title_IsLocalized()
    {
        SectionsViewModel sections = new(
            [new(NavigationSection.Main, "Home", "", _ => { })],
            _navigation,
            new FakeStringLocalizer(new Dictionary<string, string> { ["Home"] = "Domů" }));

        sections.MenuItems.Single().Title.Should().Be("Domů");
    }

    [TestMethod]
    public void OpenFirst_NothingOpen_OpensTheFirstSectionOnce()
    {
        var sections = Create(menuCount: 2);

        sections.OpenFirst();
        sections.OpenFirst();

        _navigation.CurrentSection.Should().Be((NavigationSection)0);
        _navigation.Navigated.Should().ContainSingle();
    }

    [TestMethod]
    public void OpenFirst_PageWithoutASectionIsOpen_LeavesItOpen()
    {
        var sections = Create(menuCount: 2);
        _navigation.Navigate<ViewModelBase>();
        _navigation.Navigated.Clear();

        sections.OpenFirst();

        _navigation.Navigated.Should().BeEmpty();
    }

    [TestMethod]
    public void Choose_OtherSection_NavigatesOnceAndSelectsIt()
    {
        var sections = Create(menuCount: 2);
        sections.OpenFirst();
        _navigation.Navigated.Clear();

        sections.Choose(sections.MenuItems[1]);

        // The control that shows the selection reports it back.
        sections.Choose(sections.Selected!);

        _navigation.Navigated.Should().ContainSingle();
        sections.Selected.Should().Be(sections.MenuItems[1]);
    }

    [TestMethod]
    public void Choose_OpenPageStays_ReportsItsSectionAgain()
    {
        var sections = Create(menuCount: 2);
        sections.OpenFirst();
        var first = sections.Selected;

        // The control has selected the other one already, so it has to hear that it should go back.
        List<SectionItem?> reported = [];
        sections.PropertyChanged += (_, _) => reported.Add(sections.Selected);
        _navigation.PageStays = true;
        sections.Choose(sections.MenuItems[1]);

        reported.Should().Equal(first);
    }

    [TestMethod]
    public void Choose_AfterThePageStayed_OpensTheSection()
    {
        var sections = Create(menuCount: 2);
        sections.OpenFirst();
        _navigation.PageStays = true;
        sections.Choose(sections.MenuItems[1]);

        _navigation.PageStays = false;
        sections.Choose(sections.MenuItems[1]);

        sections.Selected.Should().Be(sections.MenuItems[1]);
    }

    [TestMethod]
    public void UpdateSelection_AfterBack_MovesTheSelectionWithoutNavigating()
    {
        var sections = Create(menuCount: 2);
        sections.OpenFirst();
        sections.Choose(sections.FooterItems[0]);
        _navigation.Navigated.Clear();

        _navigation.CurrentSection = sections.MenuItems[0].Section;
        sections.UpdateSelection();
        sections.Choose(sections.Selected!);

        sections.Selected.Should().Be(sections.MenuItems[0]);
        _navigation.Navigated.Should().BeEmpty();
    }

    [TestMethod]
    public void UpdateSelection_SectionNotInTheList_SelectsNothing()
    {
        var sections = Create(menuCount: 2);
        sections.OpenFirst();

        _navigation.CurrentSection = (NavigationSection)50;
        sections.UpdateSelection();

        sections.Selected.Should().BeNull();
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    public void BottomBar_UpToFiveSections_ShowsThemAllWithoutMore(int menuCount)
    {
        var sections = Create(menuCount);

        sections.BottomBarItems.Should().Equal([.. sections.MenuItems, .. sections.FooterItems]);
        sections.MoreItems.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(8)]
    public void BottomBar_MoreThanFiveSections_KeepsTheFifthPlaceForMore(int menuCount)
    {
        var sections = Create(menuCount);

        sections.BottomBarItems.Should().Equal(sections.MenuItems.Take(4));
        sections.MoreItems.Should().Equal([.. sections.MenuItems.Skip(4), .. sections.FooterItems]);
    }

    // Sections 0, 1, ... in the menu and "Preferences" at the bottom.
    private SectionsViewModel Create(int menuCount)
    {
        IEnumerable<AppSection> menu = Enumerable.Range(0, menuCount).Select(i => Section(i, $"Title {i}"));
        return new([.. menu, Section(99, "Preferences") with { IsFooter = true }], _navigation, new FakeStringLocalizer());
    }

    private static AppSection Section(int id, string title) => new((NavigationSection)id, title, "", navigation =>
    {
        // Like the real service, which takes the section from the page that's open.
        var fake = (FakeNavigationService)navigation;
        if (!fake.PageStays)
        {
            fake.CurrentSection = (NavigationSection)id;
            fake.Navigate<ViewModelBase>();
        }
    });
}
