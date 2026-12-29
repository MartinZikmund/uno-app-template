using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>The scripts behind <c>_build-windows.yml</c> and <c>ci.yml</c> have to reach the apps that run them, and only those.</summary>
[TestClass]
public class WindowsChecksTests
{
    private const string _smokeTest = ".github/scripts/smoke_windows.ps1";

    private static readonly string[] _scripts =
    [
        ".github/scripts/check_windows_bundle.py",
        ".github/scripts/test_check_windows_bundle.py",
        _smokeTest,
    ];

    [TestMethod]
    [DataRow("windows", new[] { "--platforms", "windows" }, true)]
    [DataRow("nowindows", new[] { "--platforms", "desktop" }, false)]
    [DataRow("noautomation", new[] { "--platforms", "windows", "--packaging", "false", "--ci", "false" }, false)]
    public void Scripts_ComeWithTheWindowsPipeline(string scenario, string[] options, bool expected)
    {
        var app = TemplateFixture.Generate($"wincheck-{scenario}", "App1", options);

        foreach (var script in _scripts)
        {
            app.Exists(script).Should().Be(expected, script);
        }
    }

    [TestMethod]
    [DataRow("default", new string[0])]
    [DataRow("nopackaging", new[] { "--platforms", "windows", "--packaging", "false" })]
    public void PullRequests_StartTheAppWithItsOneShell(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"wincheck-start-{scenario}", "ContosoNotes", options);

        var ci = app.Read(".github/workflows/ci.yml");
        ci.Should().Contain("smoke_windows.ps1 -StartOnly").And.Contain("'src/ContosoNotes/bin/Release/");
        ci.Should().NotContain("--shell", "only this repository has more than one shell");
        app.Exists(_smokeTest).Should().BeTrue();
    }

    [TestMethod]
    public void PullRequests_WithoutWindows_StartNothing()
    {
        var app = TemplateFixture.Generate("wincheck-start-nowindows", "App1", "--platforms", "desktop");

        app.Read(".github/workflows/ci.yml").Should().NotContain("smoke").And.NotContain("WinAppCli");
    }

    [TestMethod]
    public void BundleCheck_RunsForEveryChannel()
    {
        var app = TemplateFixture.Generate("wincheck-workflow", "ContosoNotes", "--platforms", "windows");

        app.Read(".github/workflows/_build-windows.yml").Should().MatchRegex(
            @"- name: Verify the produced bundle\r?\n +run: python \.github/scripts/check_windows_bundle\.py");
    }

    [TestMethod]
    [DataRow("default", new string[0])]
    [DataRow("bare", new[]
    {
        "--platforms", "windows", "--file-logging", "false", "--rating", "false", "--dialogs", "false", "--sqlite", "false",
        "--worktree-identity", "false", "--dev-assets", "false", "--czech", "false",
    })]
    public void SmokeTest_FindsTheThemeSettingInEveryApp(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"wincheck-id-{scenario}", "Contoso.Notes", options);

        app.Read(".github/scripts/smoke_windows.ps1").Should().Contain("$ThemeBox = 'ThemeComboBox'");
        app.Read("src/Contoso.Notes/Views/SettingsView.xaml").Should().Contain("AutomationProperties.AutomationId=\"ThemeComboBox\"");
    }
}
