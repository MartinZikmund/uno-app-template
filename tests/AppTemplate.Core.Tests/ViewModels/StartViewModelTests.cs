using AppTemplate.Core.Navigation;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class StartViewModelTests
{
    private const NavigationSection Reports = (NavigationSection)100;

    private readonly FakeNavigationService _navigation = new();
    private readonly SectionsViewModel _sections;
    private readonly StartViewModel _start;

    public StartViewModelTests()
    {
        _sections = new(
            [Section(NavigationSection.Start), Section(NavigationSection.Main), Section(Reports), Section(NavigationSection.Settings, isFooter: true)],
            _navigation,
            new FakeStringLocalizer());
        _start = new(_sections);
    }

    [TestMethod]
    public void Tiles_AreTheSectionsWithoutTheStartPageAndSettings()
    {
        _start.Tiles.Select(tile => tile.Section).Should().Equal(NavigationSection.Main, Reports);
        _start.Buttons.Select(button => button.Section).Should().Equal(NavigationSection.Settings);
    }

    [TestMethod]
    public void AppSections_StartWithTheTiles() => AppSections.All[0].Section.Should().Be(NavigationSection.Start);

    [TestMethod]
    public void Open_Tile_OpensItsPage()
    {
        _start.LastOpened.Should().BeNull();

        _start.OpenCommand.Execute(_start.Tiles[1]);

        _navigation.CurrentSection.Should().Be(Reports);
        _start.LastOpened.Should().Be(_start.Tiles[1], "the focus returns there");
    }

    [TestMethod]
    public void Open_Settings_IsRememberedToo()
    {
        _start.OpenCommand.Execute(_start.Buttons[0]);

        _start.LastOpened.Should().Be(_start.Buttons[0]);
    }

    private AppSection Section(NavigationSection section, bool isFooter = false) => new(
        section,
        $"{section}",
        "",
        _ =>
        {
            _navigation.HasPage = true;
            _navigation.CurrentSection = section;
        },
        isFooter);
}
