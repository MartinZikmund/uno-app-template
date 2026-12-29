using System.Xml.Linq;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

/// <summary>What keeps the page usable under the parts that float over it.</summary>
[TestClass]
public class CanvasShellTests
{
    private static readonly XNamespace _x = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly XElement _root = XDocument
        .Load(Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate", "Shells", "CanvasShell.xaml"))
        .Root!.Elements().Single(e => e.Name.LocalName == "Grid");

    [TestMethod]
    public void Panels_LetTheMouseThroughToThePage() =>
        _root.DescendantsAndSelf().Where(e => e.Name.LocalName is "Grid" or "StackPanel" && e.Attribute("Background") is not null)
            .Should().BeEmpty("a panel with a background, even a transparent one, takes the mouse, touch and pen");

    [TestMethod]
    public void Page_IsBehindTheFloatingParts_AndBetweenThemForTheTabKey()
    {
        var parts = _root.Elements().Where(e => !e.Name.LocalName.Contains('.')).ToList();
        var page = parts.Single(e => e.Name.LocalName == "Frame");

        ((string?)page.Attribute("Canvas.ZIndex")).Should().Be("-1");
        parts.SkipWhile(e => e != page).Skip(1).Select(e => (string?)e.Attribute(_x + "Name")).Should().Equal("ToolsCard", "DetailsCard");
        parts.TakeWhile(e => e != page).Descendants().Select(e => (string?)e.Attribute(_x + "Name")).Should().Contain("SectionsPanel");
    }

    [TestMethod]
    public void Page_WithoutAnOverlay_StartsBelowTheSections()
    {
        var setters = _root.Descendants().Single(e => (string?)e.Attribute(_x + "Name") == "OrdinaryPage").Descendants()
            .Where(e => e.Name.LocalName == "Setter").ToDictionary(e => (string)e.Attribute("Target")!, e => (string)e.Attribute("Value")!);
        var sections = _root.Elements().Single(e => e.Descendants().Any(part => (string?)part.Attribute(_x + "Name") == "SectionsPanel"));

        int.Parse(setters["PageFrame.(Grid.Row)"]).Should().BeGreaterThan((int)sections.Attribute("Grid.Row")!);
    }
}
