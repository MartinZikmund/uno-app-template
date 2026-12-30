using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>An app gets the shell it chose, and nothing of the others. A new shell adds a line to <see cref="_shells"/>.</summary>
[TestClass]
public class ShellTests
{
    private static readonly Dictionary<string, string> _shells = new()
    {
        ["left"] = "LeftShell",
        ["top"] = "TopShell",
        ["store"] = "StoreShell",
        ["tabs"] = "TabsShell",
        ["menu"] = "MenuShell",
        ["single"] = "SingleShell",
        ["explorer"] = "ExplorerShell",
        ["canvas"] = "CanvasShell",
        ["mail"] = "MailShell",
        ["tiles"] = "TilesShell",
    };

    public static IEnumerable<object[]> Choices => _shells.Keys.Select(choice => new object[] { choice });

    [TestMethod]
    [DynamicData(nameof(Choices))]
    public void Shell_ComesWithoutTheOthers(string choice)
    {
        var app = TemplateFixture.Generate($"shell-{choice}", "App1", "--shell", choice);

        ShellFiles(app).Should().Equal(_shells[choice]);
        app.Read("src/App1/App.xaml.cs").Should().Contain($"services.AddScoped<IShell, {_shells[choice]}>();");
        app.Read(".template-state.json").Should().Contain($"\"shell\": \"{choice}\"");
        app.Exists("src/App1.Core/Infrastructure/Keyboard.cs").Should().Be(choice is "tabs" or "menu" or "explorer" or "mail", "the others don't listen for keys themselves");

        // docs/shells.md compares them all, so an app can switch later.
        foreach (var file in app.TextFiles().Where(file => !file.EndsWith("shells.md", StringComparison.Ordinal)))
        {
            foreach (var other in _shells.Where(shell => shell.Key != choice).Select(shell => shell.Value).Append("RepositoryShell"))
            {
                app.Read(file).Should().NotContainEquivalentOf(other, $"{file} belongs to an app with {_shells[choice]}");
            }
        }
    }

    [TestMethod]
    [DataRow("desktop", true)]
    [DataRow("windows", false)]
    public void TabsShell_ChangesTheMenuOfMacOSOnlyOnDesktop(string platform, bool expected) =>
        TemplateFixture.Generate($"shell-tabs-{platform}", "App1", "--shell", "tabs", "--platforms", platform)
            .Exists("src/App1/Shells/TabsShell.Mac.cs").Should().Be(expected);

    [TestMethod]
    public void Shell_NotChosen_IsTheLeftOne() =>
        ShellFiles(TemplateFixture.Generate("shell-default", "App1")).Should().Equal("LeftShell");

    [TestMethod]
    [DynamicData(nameof(Choices))]
    [TestCategory("Build")]
    [DoNotParallelize]
    public void Shell_WithEveryOptionOff_BuildsAndItsTestsPass(string choice)
    {
        var app = TemplateFixture.Generate(
            $"b-shell-{choice}", "Contoso", "--platforms", "desktop", "--shell", choice,
            "--http", "false", "--sqlite", "false", "--secret-store", "false", "--dialogs", "false", "--launcher", "false", "--rating", "false",
            "--share", "false", "--file-picker", "false", "--display-request", "false", "--file-logging", "false", "--czech", "false", "--language-picker", "false", "--dev-assets", "false",
            "--worktree-identity", "false", "--xaml-styler", "false", "--ci", "false",
            "--packaging", "false", "--agents", "false", "--spec-kit", "false", "--community", "false");
        try
        {
            TemplateFixture.Run("dotnet", ["build", app.Path("src/Contoso/Contoso.csproj"), "-f", "net11.0-desktop", "-v", "q", "-nologo"], app.Root);

            // A shell can bring tests that expect something an option removes.
            TemplateFixture.Run("dotnet", ["test", app.Path("tests/Contoso.Core.Tests/Contoso.Core.Tests.csproj")], app.Root);
        }
        finally
        {
            TemplateFixture.DeleteBuildOutput(app.Root);
        }
    }

    private static IEnumerable<string> ShellFiles(GeneratedApp app) =>
        Directory.EnumerateFiles(app.Path("src/App1/Shells"), "*Shell.xaml").Select(file => Path.GetFileNameWithoutExtension(file));
}
