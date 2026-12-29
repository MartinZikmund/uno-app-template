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
    private const string _smallMacIcon = "Platforms/Desktop/macOS/AppIcon/icon16x16@1x.png";

    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    private static readonly byte[] _templatesNewSvg = Encoding.UTF8.GetBytes("<svg viewBox=\"0 0 8 8\">\n  <path d=\"M0 0H8V8Z\"/>\n</svg>\n");

    // Any bytes do, as long as git sees a binary file.
    private static readonly byte[] _templatesNewPng = [0x89, 0x50, 0x4E, 0x47, 0, 1, 2, 3];

    private static string _next = "";

    [ClassInitialize]
    public static void CreateNextVersion(TestContext _) => _next = CreatePackage("pictures-next.nupkg");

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

    [TestMethod]
    public void Patch_PicturesAreInGitLfs_ReplacesOnlyTheUntouchedOnes()
    {
        var app = CreateApp("pictures-lfs");
        UseFakeLfs(app);
        const string ownSvg = "<svg viewBox=\"0 0 4 4\">\n  <circle r=\"2\"/>\n</svg>\n";
        File.WriteAllText(PathOf(app, _splash), ownSvg);
        // Git still tracks what's already in there, but "git add" can refuse it.
        File.AppendAllText(app.Path(".gitignore"), "\nAppIcon/\n");
        Commit(app);

        var output = Patch(app, CreatePackage("pictures-lfs-next.nupkg", removed: _smallMacIcon));

        ReadSvg(app, _icon).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg));
        File.ReadAllBytes(PathOf(app, _macIcon)).Should().Equal(_templatesNewPng);
        File.Exists(PathOf(app, _smallMacIcon)).Should().BeFalse("the template removed it, and the app never touched it");
        ReadSvg(app, _splash).Should().Be(ownSvg);
        output.Should().Contain("Merged 3 files").And.NotContain("conflict");
        output[output.IndexOf("Skipped", StringComparison.Ordinal)..].Should().Contain("splash_screen.svg").And.NotContain("icon");
        TemplateFixture.Run("git", ["show", $":src/ContosoNotes/{_macIcon}"], app.Root).Trim()
            .Should().Be(Convert.ToBase64String(_templatesNewPng), "the new picture goes through the filter too");
    }

    /// <summary>An app may render the Mac icons itself. Git has no copy of an ignored file, so a changed one would be lost.</summary>
    [TestMethod]
    public void Patch_GitIgnoresThePictures_LeavesThemAndFinishes()
    {
        var app = CreateApp("pictures-ignored");
        File.AppendAllText(app.Path(".gitignore"), "\nAppIcon/\n");
        TemplateFixture.Run("git", ["rm", "-r", "-q", "--cached", $"src/ContosoNotes/{Path.GetDirectoryName(_macIcon)!.Replace('\\', '/')}"], app.Root);
        Commit(app);
        var before = ReadMacIcons(app);

        var output = Patch(app, CreatePackage("pictures-ignored-next.nupkg", removed: _smallMacIcon));

        ReadMacIcons(app).Should().BeEquivalentTo(before);
        output.Should().Contain("icon512x512@2x.png: the template changed it, but git doesn't track your copy");
        output.Should().Contain("icon16x16@1x.png: the template removed it, but git doesn't track your copy");
        ReadSvg(app, _icon).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg));
        ChangedFiles(app).Should().Contain(".template-state.json");
    }

    /// <summary>Git LFS makes a lockable file read-only until somebody locks it, so someone else may be working on it.</summary>
    [TestMethod]
    public void Patch_PicturesAreReadOnly_LeavesThemAndFinishes()
    {
        var app = CreateApp("pictures-readonly");
        UseFakeLfs(app);
        Commit(app);
        string[] locked = [PathOf(app, _icon), PathOf(app, _macIcon), PathOf(app, _smallMacIcon)];
        var before = locked.Select(File.ReadAllBytes).ToList();
        SetReadOnly(true);
        try
        {
            var output = Patch(app, CreatePackage("pictures-readonly-next.nupkg", removed: _smallMacIcon));

            locked.Select(File.ReadAllBytes).Should().BeEquivalentTo(before, options => options.WithStrictOrdering());
            locked.Should().OnlyContain(file => File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly));
            output.Should().Contain("icon_foreground.svg: the template changed it, but yours is read-only");
            output.Should().Contain("icon512x512@2x.png: the template changed it, but yours is read-only");
            output.Should().Contain("icon16x16@1x.png: the template removed it, but yours is read-only");
            ReadSvg(app, _splash).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg), "the files after the first one still arrive");
            ChangedFiles(app).Should().Contain(".template-state.json");
        }
        finally
        {
            // Or Windows can't delete the test's folder.
            SetReadOnly(false);
        }

        void SetReadOnly(bool value)
        {
            foreach (var file in locked.Where(File.Exists))
            {
                new FileInfo(file).IsReadOnly = value;
            }
        }
    }

    /// <summary>Only Windows stops other programs from writing to an open file.</summary>
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Patch_AnotherProgramHasThePictureOpen_LeavesItAndFinishes()
    {
        var app = CreateApp("pictures-open");
        var before = File.ReadAllBytes(PathOf(app, _icon));
        string output;
        using (File.Open(PathOf(app, _icon), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            output = Patch(app);
        }

        File.ReadAllBytes(PathOf(app, _icon)).Should().Equal(before);
        output.Should().Contain("icon_foreground.svg: the template changed it, but yours can't be written");
        ReadSvg(app, _splash).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg));
        ChangedFiles(app).Should().Contain(".template-state.json").And.NotContain(file => file.EndsWith("icon_foreground.svg"));
    }

    [TestMethod]
    public void Patch_OnlyTheLineEndingsDiffer_GetsTheNewOneWithTheAppsEndings()
    {
        var app = CreateApp("pictures-endings");
        File.WriteAllText(app.Path(".gitattributes"), "* -text\n");
        TemplateFixture.Run("git", ["add", "--renormalize", "."], app.Root);
        var icon = File.ReadAllText(PathOf(app, _icon));
        var otherEnding = icon.Contains("\r\n") ? "\n" : "\r\n";
        File.WriteAllText(PathOf(app, _icon), icon.ReplaceLineEndings(otherEnding));
        Commit(app);

        var output = Patch(app);

        output.Should().NotContain("icon_foreground.svg");
        File.ReadAllText(PathOf(app, _icon)).Should().Be(Encoding.UTF8.GetString(_templatesNewSvg).ReplaceLineEndings(otherEnding));
    }

    private static string CreatePackage(string name, string? removed = null)
    {
        var package = Path.Combine(TemplateFixture.WorkRoot, name);
        File.Copy(TemplateFixture.PackagePath, package);
        using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
        foreach (var (path, content) in new[] { (_icon, _templatesNewSvg), (_splash, _templatesNewSvg), (_macIcon, _templatesNewPng) })
        {
            Delete(path);
            using var stream = archive.CreateEntry(NameOf(path)).Open();
            stream.Write(content);
        }

        if (removed is not null)
        {
            Delete(removed);
        }

        return package;

        string NameOf(string path) => $"content/UnoApp/src/AppTemplate/{path}";

        void Delete(string path) => (archive.GetEntry(NameOf(path)) ?? throw new FileNotFoundException(path)).Delete();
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

    /// <summary>Git LFS keeps a pointer in git and the picture on disk. Any filter that changes the content does the same.</summary>
    private static void UseFakeLfs(GeneratedApp app)
    {
        TemplateFixture.Run("git", ["config", "filter.fakelfs.clean", "base64"], app.Root);
        TemplateFixture.Run("git", ["config", "filter.fakelfs.smudge", "base64 -d"], app.Root);
        File.WriteAllText(app.Path(".gitattributes"), "*.svg filter=fakelfs -text\n*.png filter=fakelfs -text\n");
        TemplateFixture.Run("git", ["add", "--renormalize", "."], app.Root);
    }

    private static Dictionary<string, string> ReadMacIcons(GeneratedApp app) =>
        Directory.GetFiles(Path.GetDirectoryName(PathOf(app, _macIcon))!)
            .ToDictionary(file => Path.GetFileName(file), file => Convert.ToHexString(File.ReadAllBytes(file)));

    private static string PathOf(GeneratedApp app, string file) => app.Path($"src/ContosoNotes/{file}");

    // Git may write a text file back with the line endings of the platform.
    private static string ReadSvg(GeneratedApp app, string file) => File.ReadAllText(PathOf(app, file)).ReplaceLineEndings("\n");

    private static void Commit(GeneratedApp app)
    {
        TemplateFixture.Run("git", ["add", "-A"], app.Root);
        TemplateFixture.Run("git", ["-c", "user.name=T", "-c", "user.email=t@example.com", "commit", "-q", "--allow-empty", "-m", "app change"], app.Root);
    }

    private static string Patch(GeneratedApp app, string? next = null) =>
        TemplateFixture.Run("dotnet", [_tool, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", next ?? _next], app.Root);

    private static IEnumerable<string> ChangedFiles(GeneratedApp app) =>
        TemplateFixture.Run("git", ["status", "--porcelain"], app.Root)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', 2)[1].Trim());
}
