using System.IO.Compression;
using System.Text;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Every app replaces the template's icon, so a template with a new one must leave the app's own alone.</summary>
[TestClass]
public class PatchPictureTests
{
    private const string _icon = "Assets/Icons/icon_foreground.svg";
    private const string _splash = "Assets/Splash/splash_screen.svg";
    private const string _macIcon = "Platforms/Desktop/macOS/AppIcon/icon512x512@2x.png";

    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    private static readonly byte[] _templatesNewSvg = Encoding.UTF8.GetBytes("<svg viewBox=\"0 0 8 8\">\n  <path d=\"M0 0H8V8Z\"/>\n</svg>\n");

    // Any bytes do, as long as git sees a binary file.
    private static readonly byte[] _templatesNewPng = [0x89, 0x50, 0x4E, 0x47, 0, 1, 2, 3];

    private static string _next = "";

    [ClassInitialize]
    public static void CreateNextVersion(TestContext _)
    {
        _next = Path.Combine(TemplateFixture.WorkRoot, "pictures-next.nupkg");
        File.Copy(TemplateFixture.PackagePath, _next);
        using var archive = ZipFile.Open(_next, ZipArchiveMode.Update);
        foreach (var (path, content) in new[] { (_icon, _templatesNewSvg), (_splash, _templatesNewSvg), (_macIcon, _templatesNewPng) })
        {
            var name = $"content/UnoApp/src/AppTemplate/{path}";
            (archive.GetEntry(name) ?? throw new FileNotFoundException(name)).Delete();
            using var stream = archive.CreateEntry(name).Open();
            stream.Write(content);
        }
    }

    [TestMethod]
    public void Patch_AppHasItsOwnIcon_KeepsItAndSaysSo()
    {
        var app = CreateApp("pictures-own");
        const string ownSvg = "<svg viewBox=\"0 0 4 4\">\n  <circle r=\"2\"/>\n</svg>\n";
        byte[] ownPng = [0x89, 0x50, 0x4E, 0x47, 0, 9, 9, 9];
        File.WriteAllText(PathOf(app, _icon), ownSvg);
        File.WriteAllText(PathOf(app, _splash), ownSvg);
        File.WriteAllBytes(PathOf(app, _macIcon), ownPng);
        Commit(app);

        var output = Patch(app);

        ReadSvg(app, _icon).Should().Be(ownSvg);
        ReadSvg(app, _splash).Should().Be(ownSvg);
        File.ReadAllBytes(PathOf(app, _macIcon)).Should().Equal(ownPng);
        output.Should().NotContain("conflict");
        output[output.IndexOf("Skipped", StringComparison.Ordinal)..]
            .Should().Contain("icon_foreground.svg").And.Contain("splash_screen.svg").And.Contain("icon512x512@2x.png").And.Contain("yours was kept");
        ChangedFiles(app).Should().Equal(".template-state.json");
    }

    [TestMethod]
    public void Patch_AppStillHasTheTemplatesIcon_GetsTheNewOne()
    {
        var app = CreateApp("pictures-template");

        var output = Patch(app);

        output.Should().Contain("cleanly");
        ReadSvg(app, _icon).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg));
        File.ReadAllBytes(PathOf(app, _macIcon)).Should().Equal(_templatesNewPng);
    }

    [TestMethod]
    public void Patch_AppDeletedThePicture_LeavesItDeleted()
    {
        var app = CreateApp("pictures-deleted");
        File.Delete(PathOf(app, _macIcon));
        Commit(app);

        var output = Patch(app);

        File.Exists(PathOf(app, _macIcon)).Should().BeFalse("the app removed it on purpose");
        output.Should().NotContain("conflict").And.Contain("Skipped").And.Contain("icon512x512@2x.png");
        ReadSvg(app, _icon).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg), "the other pictures still arrive");
    }

    private static GeneratedApp CreateApp(string scenario)
    {
        var path = Path.Combine(TemplateFixture.WorkRoot, scenario);
        TemplateFixture.Run(
            "dotnet",
            [_tool, "new", "ContosoNotes", "-o", path, "--yes", "--platforms", "desktop", "--template-source", TemplateFixture.PackagePath],
            TemplateFixture.WorkRoot);
        return new GeneratedApp(path, "ContosoNotes");
    }

    private static string PathOf(GeneratedApp app, string file) => app.Path($"src/ContosoNotes/{file}");

    // Git may write a text file back with the line endings of the platform.
    private static string ReadSvg(GeneratedApp app, string file) => File.ReadAllText(PathOf(app, file)).ReplaceLineEndings("\n");

    private static void Commit(GeneratedApp app)
    {
        TemplateFixture.Run("git", ["add", "-A"], app.Root);
        TemplateFixture.Run("git", ["-c", "user.name=T", "-c", "user.email=t@example.com", "commit", "-q", "-m", "app change"], app.Root);
    }

    private static string Patch(GeneratedApp app) =>
        TemplateFixture.Run("dotnet", [_tool, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", _next], app.Root);

    private static IEnumerable<string> ChangedFiles(GeneratedApp app) =>
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', 2)[1].Trim());
}
