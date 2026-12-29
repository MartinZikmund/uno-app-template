using System.Xml.Linq;
using AppTemplate.Core.Infrastructure;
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
    public void PageHost_WithoutTitleBar_HasARowForBackAndTheDevBadge()
    {
        var row = Parse("Shells/PageHost.xaml").Descendants().Single(e => e.Name.LocalName == "Grid" && e.Attribute("Visibility") != null);

        row.Elements().Select(e => e.Name.LocalName).Should().Equal("Button", "DevChannelBadge");
        File.ReadAllText(Path.Combine(_folder, "Shells", "PageHost.xaml.cs"))
            .Should().Contain("!WindowShell.HasTitleBar && (canGoBack || AppEnvironment.IsDevChannel)");
    }

    [TestMethod]
    [DynamicData(nameof(Shells))]
    public void Shell_KeepsItsPagesInOnePageHost(string shell) =>
        Parse($"Shells/{shell}.xaml").Descendants().Where(e => e.Name.LocalName is "PageHost" or "Frame")
            // TabsShell creates a frame for each tab in code.
            .Should().HaveCount(shell == "TabsShell" ? 0 : 1, "a second frame would lose the page and the way back when the window is resized");

    [TestMethod]
    [DynamicData(nameof(Shells))]
    public void Shell_UsesTheSharedWindowWidths(string shell) =>
        GetParts(shell).SelectMany(part => Parse($"{part}.xaml").Descendants()).Where(e => e.Name.LocalName == "AdaptiveTrigger")
            .Select(e => (string)e.Attribute("MinWindowWidth")!)
            .Should().NotBeEmpty().And.OnlyContain(width => width == "0" || width.EndsWith("WindowWidth}"));

    // Windows ignores them anywhere else, and Uno doesn't: https://github.com/unoplatform/uno/issues/11265
    [TestMethod]
    [DynamicData(nameof(Shells))]
    public void Shell_ChangesItsLayoutFromTheRootElement(string shell) =>
        GetParts(shell).SelectMany(part => Parse($"{part}.xaml").Descendants()).Where(e => e.Name.LocalName == "VisualStateManager.VisualStateGroups")
            .Should().OnlyContain(groups => groups.Parent!.Parent == groups.Document!.Root);

    [TestMethod]
    [DynamicData(nameof(Shells))]
    public void Shell_NamesItsSectionsForUiTests(string shell)
    {
        // The Windows smoke test invokes "SettingsItem", at whatever width the runner's screen allows. The bottom bar has
        // one too, but only in narrow windows.
        var files = string.Concat(GetParts(shell).SelectMany(part => new[] { $"{part}.xaml", $"{part}.xaml.cs" })
            .Select(file => File.ReadAllText(Path.Combine(_folder, file))));

        files.Should().MatchRegex(@"\.ShowSections\(|""SettingsItem""|\{x:Bind AutomationId\}|section\.AutomationId|\$""\{command\.Id\}Item""");
    }

    // Apps may choose other sizes, so this isn't in their tests.
    [TestMethod]
    public void Window_CanShowThePhoneLayoutAndStartsWithTheWideOne()
    {
        ((double)WindowSizing.MinimumWidth).Should().BeLessThan(GetWindowWidth("MediumWindowWidth"));
        ((double)WindowSizing.DefaultWidth).Should().BeGreaterThanOrEqualTo(GetWindowWidth("WideWindowWidth"));
    }

    [TestMethod]
    public void DevBadge_InANarrowWindow_LeavesOutTheWorktree()
    {
        // The title bar doesn't shorten its texts, so the badge ended up over the window's minimize button.
        var narrow = Parse("Controls/DevChannelBadge.xaml").Descendants().Single(e => (string?)e.Attribute(_x + "Name") == "Narrow");

        narrow.Descendants().Attributes("Target").Select(target => target.Value)
            .Should().BeEquivalentTo("FullLabel.Visibility", "ShortLabel.Visibility");
    }

    public static IEnumerable<object[]> Shells =>
        Directory.EnumerateFiles(Path.Combine(_folder, "Shells"), "*Shell.xaml").Select(file => new object[] { Path.GetFileNameWithoutExtension(file) });

    // The tiles are a page, not a part around it.
    private static string[] GetParts(string shell) =>
        shell == "TilesShell" ? ["Shells/TilesShell", "Views/StartView"] : [$"Shells/{shell}"];

    private static double GetWindowWidth(string key) =>
        (double)Parse("Resources/Styles.xaml").Descendants().Single(e => (string?)e.Attribute(_x + "Key") == key);

    private static XDocument Parse(string file) => XDocument.Load(Path.Combine(_folder, file));
}
