using System.Xml.Linq;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

/// <summary>
/// The shell's own buttons and DEV badge must stay off the page on every head.
/// </summary>
[TestClass]
public class ShellLayoutTests
{
    private static readonly XNamespace _x = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string _folder = Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate");

    private static readonly string _xaml = File.ReadAllText(Path.Combine(_folder, "WindowShell.xaml"));

    private static readonly string _code = File.ReadAllText(Path.Combine(_folder, "WindowShell.xaml.cs"));

    [TestMethod]
    public void TitleBar_IsChosenAtRuntime_SoDesktopHeadsGetItToo()
    {
        _xaml.Should().Contain("<TitleBar").And.NotContain("<win:TitleBar", "a win: element is dropped on the desktop head");
        _code.Should().Contain("AppWindowTitleBar.IsCustomizationSupported()").And.NotContain("#if !HAS_UNO");
        File.ReadAllText(Path.Combine(_folder, "Services", "Theming", "ThemeManager.cs"))
            .Should().NotContain("#if !HAS_UNO", "the caption buttons need the theme's colors on the desktop head too");
    }

    [TestMethod]
    public void DevBadge_WithoutTitleBar_SharesTheRowOfTheBackAndMenuButtons()
    {
        var badge = XDocument.Parse(_xaml).Descendants().Single(e => (string?)e.Attribute(_x + "Name") == "PageRowBadge");

        // The badge is centered in a row as high as the space the page leaves free for the buttons.
        badge.Attribute("Grid.RowSpan").Should().NotBeNull("the title bar's row is empty on these heads");
        _code.Should().Contain($"ButtonsRowHeight = {(string?)badge.Attribute("Height")};");
        _code.Should().Contain("AppEnvironment.IsDevChannel", "the page must also leave that row free when only the badge is in it");
    }

    [TestMethod]
    public void NavView_WithoutTitleBar_MakesRoomForItsButtons() =>
        _code.Should().Contain("NavView.DisplayModeChanged +=", "in minimal mode the back and menu buttons sit on top of the page");
}
