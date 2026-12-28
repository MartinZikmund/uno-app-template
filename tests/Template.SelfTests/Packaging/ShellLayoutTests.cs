using System.Xml.Linq;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

/// <summary>
/// On heads without a WinUI TitleBar, the shell must keep its own chrome off the page.
/// </summary>
[TestClass]
public class ShellLayoutTests
{
    private static readonly XNamespace _notWin = "http://uno.ui/not_win";

    private static readonly XDocument _shell = XDocument.Load(
        Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate", "WindowShell.xaml"));

    [TestMethod]
    public void DevBadge_WithoutTitleBar_SharesTheRowOfTheBackAndMenuButtons()
    {
        var badge = _shell.Descendants(_notWin + "Border").Single();
        var code = File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate", "WindowShell.xaml.cs"));

        // The badge is centered in a row as high as the space the page leaves free for the buttons.
        badge.Attribute("Grid.RowSpan").Should().NotBeNull("the title bar's row is empty on these heads");
        code.Should().Contain($"ButtonsRowHeight = {(string?)badge.Attribute("Height")};");
        code.Should().Contain("AppEnvironment.IsDevChannel", "the page must also leave that row free when only the badge is in it");
    }

    [TestMethod]
    public void NavView_WithoutTitleBar_MakesRoomForItsButtons()
    {
        var navView = _shell.Descendants().Single(e => e.Name.LocalName == "NavigationView");

        navView.Attribute(_notWin + "DisplayModeChanged").Should().NotBeNull(
            "in minimal mode the back and menu buttons sit on top of the page");
    }
}
