using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.CodeRules;

/// <summary>No test can run the app project, so these read its code.</summary>
[TestClass]
public class OpenLinkTests
{
    private static readonly string _source = Path.Combine(WizardTestData.RepoRoot, "src");

    [TestMethod]
    public void OpenLink_DesktopHeadOnWindows_IgnoresFalse()
    {
        var app = File.ReadAllText(Path.Combine(_source, "AppTemplate", "App.xaml.cs"));

        app.Should().MatchRegex(
            @"LaunchUriAsync\(link\);\s+#if __DESKTOP__\s[^#]*opened \|= OperatingSystem\.IsWindows\(\);",
            "Uno returns false there when a running browser takes the link, and the user would get an error for a page that opened");
    }

    [TestMethod]
    public void LaunchUri_InTheApp_IsCalledInOnePlace()
    {
        var callers = Directory.EnumerateFiles(_source, "*.cs", SearchOption.AllDirectories)
            .Select(file => (File: file, Path: Path.GetRelativePath(_source, file).Replace('\\', '/')))
            .Where(f => !f.Path.Contains("/bin/") && !f.Path.Contains("/obj/"))
            .Where(f => File.ReadAllText(f.File).Contains("Launcher.LaunchUriAsync("))
            .Select(f => f.Path);

        // The store's review page stays separate: the Desktop head on Windows has none.
        callers.Should().BeEquivalentTo(
            ["AppTemplate/App.xaml.cs", "AppTemplate/Services/Rating/StoreReview.cs"],
            "only IApplication.OpenLinkAsync knows when the launcher's answer can't be trusted");
    }
}
