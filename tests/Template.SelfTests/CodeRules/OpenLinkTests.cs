using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.CodeRules;

/// <summary>No test can run the app project, so this one reads its code.</summary>
[TestClass]
public class OpenLinkTests
{
    [TestMethod]
    public void OpenLink_DesktopHeadOnWindows_IgnoresFalse()
    {
        var app = File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate", "App.xaml.cs"));

        app.Should().MatchRegex(
            @"LaunchUriAsync\(link\);\s+#if __DESKTOP__\s[^#]*opened \|= OperatingSystem\.IsWindows\(\);",
            "Uno returns false there when a running browser takes the link, and the user would get an error for a page that opened");
    }
}
