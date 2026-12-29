using System.Text;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Runs the app's own XAML formatting check, with the real XAML Styler.</summary>
[TestClass]
public class XamlFormattingTests
{
    private const string _badlyFormatted = "<Page   xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Grid/></Page>";

    /// <summary>Apps have the same tools. Once those are restored, tests that run side by side don't write to the user's tool cache.</summary>
    [ClassInitialize]
    public static void RestoreTools(TestContext _) => TemplateFixture.Run("dotnet", ["tool", "restore"], TemplateFixture.RepoRoot);

    [TestMethod]
    [DataRow("default", new string[0])]
    [DataRow("desktop", new[] { "--platforms", "desktop" })]
    [DataRow("mobile", new[] { "--platforms", "android", "--platforms", "ios" })]
    [DataRow("bare", new[]
    {
        "--http", "false", "--sqlite", "false", "--secret-store", "false", "--dialogs", "false", "--launcher", "false", "--rating", "false", "--share", "false",
        "--file-picker", "false", "--display-request", "false", "--file-logging", "false", "--language-picker", "false", "--dev-assets", "false", "--worktree-identity", "false",
    })]
    public void NewApp_IsFormatted(string scenario, string[] options)
    {
        var app = TemplateFixture.Generate($"xaml-{scenario}", "App1", options);

        Check(app).Should().MatchRegex(@"(\d+) of \1 files pass");
    }

    [TestMethod]
    public void Check_LeavesOutBuildOutputAndNamesABadFile()
    {
        var app = TemplateFixture.Generate("xaml-output", "App1", "--platforms", "desktop");
        foreach (var output in new[] { "src/App1/obj/Debug/net11.0-windows10.0.26100/Views/MainView.xaml", "src/App1/bin/Debug/Themes/Generic.xaml" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(app.Path(output))!);
            File.WriteAllText(app.Path(output), _badlyFormatted);
        }

        Check(app).Should().MatchRegex(@"(\d+) of \1 files pass");

        File.WriteAllText(app.Path("src/App1/Views/BadView.xaml"), _badlyFormatted);
        var check = () => Check(app);

        check.Should().Throw<InvalidOperationException>().WithMessage("*exited with 1:*BadView.xaml*FAIL*");
        app.Read("src/App1/Views/BadView.xaml").Should().Be(_badlyFormatted, "a check changes nothing");
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void LineEndings_AreAcceptedAndKept(string lineEnding)
    {
        var app = TemplateFixture.Generate($"xaml-eol{lineEnding.Length}", "App1", "--platforms", "desktop");
        var files = app.TextFiles().Where(f => f.EndsWith(".xaml")).ToDictionary(f => f, f => app.Read(f).ReplaceLineEndings(lineEnding));
        foreach (var (file, text) in files)
        {
            File.WriteAllText(app.Path(file), text);
        }

        Check(app).Should().Contain($"{files.Count} of {files.Count} files pass");

        // Like the XAML Style Check workflow, which formats and then looks for changes.
        var bad = app.Path("src/App1/Views/BadView.xaml");
        File.WriteAllText(bad, _badlyFormatted + lineEnding, Encoding.UTF8);
        TemplateFixture.Run("pwsh", ["-NoProfile", "build/format-xaml.ps1"], app.Root);

        files.Should().OnlyContain(f => app.Read(f.Key) == f.Value, "they were formatted already");
        var formatted = File.ReadAllText(bad);
        formatted.Should().Contain($"<Grid />{lineEnding}").And.Be(formatted.ReplaceLineEndings(lineEnding));
        File.ReadAllBytes(bad).Should().StartWith(Encoding.UTF8.Preamble.ToArray(), "it had a BOM before");
        app.Exists("artifacts/xaml").Should().BeFalse();
    }

    [TestMethod]
    public void EmptyFiles_AreNamedAndStayAsTheyAre()
    {
        var app = TemplateFixture.Generate("xaml-empty", "App1", "--platforms", "desktop");
        var file = app.Path("src/App1/Views/EmptyView.xaml");
        foreach (var content in new[] { [], Encoding.UTF8.Preamble.ToArray() })
        {
            foreach (var options in new string[][] { ["-Check"], [] })
            {
                File.WriteAllBytes(file, content);
                var run = () => TemplateFixture.Run("pwsh", ["-NoProfile", "build/format-xaml.ps1", .. options], app.Root);

                // The name is on stdout and the error on stderr, so either can come first.
                run.Should().Throw<InvalidOperationException>().WithMessage("*EmptyView.xaml*").WithMessage("*Root element is missing*");
                File.ReadAllBytes(file).Should().Equal(content);
            }
        }
    }

    [TestMethod]
    public void XamlStylerOff_LeavesNoTraceOfTheFormatter()
    {
        var app = TemplateFixture.Generate("xaml-off", "App1", "--xaml-styler", "false");

        app.Exists("build/format-xaml.ps1").Should().BeFalse();
        app.TextFiles().Where(f => f != "build/check.ps1" && app.Read(f).Contains("format-xaml")).Should().BeEmpty();
    }

    private static string Check(GeneratedApp app) => TemplateFixture.Run("pwsh", ["-NoProfile", "build/format-xaml.ps1", "-Check"], app.Root);
}
