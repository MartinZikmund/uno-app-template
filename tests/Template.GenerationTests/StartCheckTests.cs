using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Pull requests start the Windows app, in every app that has it and CI, also in one that packages nothing.</summary>
[TestClass]
public class StartCheckTests
{
    private const string _script = ".github/scripts/smoke_windows.ps1";

    [TestMethod]
    [DataRow("default", new string[0])]
    [DataRow("nopackaging", new[] { "--platforms", "windows", "--packaging", "false" })]
    public void Windows_StartsTheAppWithItsOneShell(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"startcheck-{scenario}", "ContosoNotes", options);

        var ci = app.Read(".github/workflows/ci.yml");
        ci.Should().Contain("smoke_windows.ps1 -StartOnly").And.Contain("'src/ContosoNotes/bin/Release/");
        ci.Should().NotContain("--shell", "only this repository has more than one shell");
        app.Exists(_script).Should().BeTrue();
    }

    [TestMethod]
    public void NoWindows_StartsNothing()
    {
        var app = TemplateFixture.Generate("startcheck-nowindows", "App1", "--platforms", "desktop");

        app.Read(".github/workflows/ci.yml").Should().NotContain("smoke").And.NotContain("WinAppCli");
        app.Exists(_script).Should().BeFalse();
    }
}
