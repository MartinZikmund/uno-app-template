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
    public void DevBadge_WithoutTitleBar_HasARowOfItsOwn()
    {
        var badge = _shell.Descendants(_notWin + "Border").Single();
        var navView = _shell.Descendants().Single(e => e.Name.LocalName == "NavigationView");

        badge.Attribute("Grid.RowSpan").Should().BeNull("a badge that spans rows floats over the page");
        ((string?)badge.Attribute("Grid.Row") ?? "0").Should().NotBe((string?)navView.Attribute("Grid.Row"));
    }

    [TestMethod]
    public void NavView_WithoutTitleBar_MakesRoomForItsButtons()
    {
        var navView = _shell.Descendants().Single(e => e.Name.LocalName == "NavigationView");

        navView.Attribute(_notWin + "DisplayModeChanged").Should().NotBeNull(
            "in minimal mode the back and menu buttons sit on top of the page");
    }
}
