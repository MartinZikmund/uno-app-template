using System.Text.Json;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Compiles generated apps. Slow: each row is a full restore and build of the head.</summary>
[TestClass]
[TestCategory("Build")]
[DoNotParallelize]
public class BuildTests
{
    private const string _desktop = "net11.0-desktop";

    // Harder to get right than a plain name, so the app with everything on and one app per platform have it.
    private const string _dottedName = "Contoso.Photos";

    // Without this, the matrix fills a CI runner's disk.
    [TestCleanup]
    public void DeleteBuildOutput() => TemplateFixture.DeleteBuildOutput(TemplateFixture.WorkRoot);

    private static void Build(GeneratedApp app, string framework)
    {
        var project = app.Path($"src/{app.Name}/{app.Name}.csproj");
        TemplateFixture.Run("dotnet", ["build", project, "-f", framework, "-v", "q", "-nologo"], app.Root);
    }

    private static void GitInit(GeneratedApp app)
    {
        TemplateFixture.Run("git", ["init", "-q"], app.Root);
        TemplateFixture.Run("git", ["add", "-A"], app.Root);
        TemplateFixture.Run("git", ["-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "-q", "-m", "Initial commit"], app.Root);
    }

    [TestMethod]
    public void Default_BuildsAndItsTestsPass()
    {
        var app = TemplateFixture.Generate("b-default", _dottedName);
        GitInit(app);

        Build(app, _desktop);

        var test = TemplateFixture.Run("dotnet", ["test", app.Path($"tests/{app.Name}.Core.Tests/{app.Name}.Core.Tests.csproj")], app.Root);
        test.Should().Contain("succeeded:").And.NotContain("failed: 1");
    }

    [TestMethod]
    [DataRow("nopkg", new[] { "--platforms", "desktop", "--packaging", "false" })]
    [DataRow("desktop", new[] { "--platforms", "desktop" })]
    [DataRow("noci", new[] { "--platforms", "desktop", "--ci", "false", "--packaging", "false" })]
    [DataRow("minimal", new[]
    {
        "--platforms", "desktop",
        "--http", "false", "--sqlite", "false", "--secret-store", "false", "--dialogs", "false", "--launcher", "false", "--rating", "false",
        "--share", "false", "--file-picker", "false", "--display-request", "false", "--file-logging", "false", "--czech", "false", "--language-picker", "false", "--dev-assets", "false",
        "--worktree-identity", "false", "--xaml-styler", "false", "--ci", "false", "--packaging", "false", "--mac-app-store", "false",
        "--agents", "false", "--spec-kit", "false", "--community", "false",
    })]
    public void WithoutThePipeline_TheAppsOwnTestsStillPass(string scenario, string[] options)
    {
        // Several tests read workflow files, which an app may not have.
        var app = TemplateFixture.Generate($"b-tests-{scenario}", "Contoso", options);
        GitInit(app);

        var test = TemplateFixture.Run("dotnet", ["test", app.Path("tests/Contoso.Core.Tests/Contoso.Core.Tests.csproj")], app.Root);

        test.Should().Contain("succeeded:").And.NotContain("failed: 1");
    }

    [TestMethod]
    public void RatingOff_TheAppsOwnTestsStillPass()
    {
        // The storage tests fake IAppPreferences, which changes with the rating feature.
        var app = TemplateFixture.Generate("b-tests-norating", "Contoso", "--platforms", "desktop", "--rating", "false");
        GitInit(app);

        var test = TemplateFixture.Run("dotnet", ["test", app.Path("tests/Contoso.Core.Tests/Contoso.Core.Tests.csproj")], app.Root);

        test.Should().Contain("succeeded:").And.NotContain("failed: 1");
    }

    [TestMethod]
    public void AgentsAndAndroidOff_TheAppsOwnTestsStillPass()
    {
        // Tests that look for an optional file to find the root, or that get excluded with one platform's, show up here.
        var app = TemplateFixture.Generate("b-tests-noagents", "Contoso", "--platforms", "desktop", "--agents", "false", "--spec-kit", "false");
        GitInit(app);

        var test = TemplateFixture.Run("dotnet", ["test", app.Path("tests/Contoso.Core.Tests/Contoso.Core.Tests.csproj")], app.Root);

        test.Should().Contain("succeeded:").And.NotContain("failed: 1");
        app.Exists("tests/Contoso.Core.Tests/Packaging/PackageManifestTests.cs").Should().BeTrue();
        app.Exists("tests/Contoso.Core.Tests/Packaging/AndroidManifestTests.cs").Should().BeFalse();
    }

    [TestMethod]
    public void Default_BuildsWithoutAGitRepository()
    {
        // `dotnet new` alone doesn't create a repository, and that must not be a dead end.
        var app = TemplateFixture.Generate("b-nogit", "Contoso", "--platforms", "desktop");

        Build(app, _desktop);
    }

    [TestMethod]
    [DataRow("http")]
    [DataRow("sqlite")]
    [DataRow("secret-store")]
    [DataRow("share")]
    [DataRow("file-picker")]
    [DataRow("display-request")]
    [DataRow("rating")]
    [DataRow("czech")]
    [DataRow("language-picker")]
    [DataRow("file-logging")]
    [DataRow("dev-assets")]
    [DataRow("worktree-identity")]
    [DataRow("xaml-styler")]
    [DataRow("tests")]
    [DataRow("ci")]
    [DataRow("packaging")]
    [DataRow("mac-app-store")]
    [DataRow("spec-kit")]
    [DataRow("community")]
    public void FeatureOff_Builds(string feature)
    {
        var app = TemplateFixture.Generate($"b-{feature}", "Contoso", "--platforms", "desktop", $"--{feature}", "false");
        GitInit(app);

        Build(app, _desktop);
    }

    [TestMethod]
    public void EverythingOff_Builds()
    {
        var app = TemplateFixture.Generate(
            "b-minimal", "Contoso", "--platforms", "desktop",
            "--http", "false", "--sqlite", "false", "--secret-store", "false", "--dialogs", "false", "--launcher", "false", "--rating", "false",
            "--share", "false", "--file-picker", "false", "--display-request", "false", "--file-logging", "false", "--czech", "false", "--language-picker", "false", "--dev-assets", "false",
            "--worktree-identity", "false", "--xaml-styler", "false", "--tests", "false", "--ci", "false",
            "--packaging", "false", "--agents", "false", "--spec-kit", "false", "--community", "false");
        GitInit(app);

        Build(app, _desktop);
    }

    [TestMethod]
    public void RatingWithoutDialogsOrLauncher_Builds()
    {
        var app = TemplateFixture.Generate(
            "b-rating-only", "Contoso", "--platforms", "desktop", "--dialogs", "false", "--launcher", "false", "--file-logging", "false");
        GitInit(app);

        Build(app, _desktop);
    }

    [TestMethod]
    [DataRow("wasm", "net11.0-browserwasm")]
    [DataRow("windows", "net11.0-windows10.0.26100")]
    [DataRow("android", "net11.0-android")]
    [DataRow("tvos", "net11.0-tvos")]
    public void SinglePlatform_Builds(string platform, string framework)
    {
        var app = TemplateFixture.Generate($"b-only-{platform}", _dottedName, "--platforms", platform);
        GitInit(app);

        Build(app, framework);
    }

    [TestMethod]
    public void DesktopDownload_OpensNoConsoleAndLeavesOutNativeSymbols()
    {
        var app = TemplateFixture.Generate("b-download", "Contoso", "--platforms", "desktop");
        var result = app.Path("publish.json");

        // Resolves what a publish would copy, without compiling the app.
        TemplateFixture.Run(
            "dotnet",
            [
                "msbuild", app.Path("src/Contoso/Contoso.csproj"), "-restore", "-t:ComputeResolvedFilesToPublishList",
                "-p:Configuration=Release", $"-p:TargetFramework={_desktop}", "-p:RuntimeIdentifier=win-x64",
                "-getProperty:OutputType", "-getItem:ResolvedFileToPublish", $"-getResultOutputFile:{result}",
            ],
            app.Root);

        using var json = JsonDocument.Parse(File.ReadAllText(result));
        json.RootElement.GetProperty("Properties").GetProperty("OutputType").GetString()
            .Should().Be("WinExe", "Exe opens a console window next to the app on Windows");

        var files = json.RootElement.GetProperty("Items").GetProperty("ResolvedFileToPublish").EnumerateArray()
            .Select(item => item.GetProperty("RelativePath").GetString())
            .ToList();
        files.Should().Contain(["libSkiaSharp.dll", "libHarfBuzzSharp.dll"], "the app loads them");
        files.Should().Contain("Contoso.pdb", "it puts line numbers in the crash log");
        files.Should().NotContain(["libSkiaSharp.pdb", "libHarfBuzzSharp.pdb"], "they're 124 MB that only a native debugger reads");
    }

    [TestMethod]
    public void WorktreeIdentityOff_WindowsHeadBuilds()
    {
        var app = TemplateFixture.Generate("b-win-nowt", "Contoso", "--platforms", "windows", "--worktree-identity", "false", "--dev-assets", "false");
        GitInit(app);

        Build(app, "net11.0-windows10.0.26100");
    }
}
