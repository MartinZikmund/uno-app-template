using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// The tool keeps a hive for every template package it sees. These tests make new packages on every run, so their hives
/// have to go away with the rest of the test files instead of piling up in the developer's profile.
/// </summary>
[TestClass]
[DoNotParallelize] // It reads the hives of the other tests.
public class HiveTests
{
    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    [TestMethod]
    public void Tool_RunByTheseTests_KeepsItsHiveInTheirTempFolder()
    {
        var package = CopyPackage("hive-probe.nupkg");

        New("tool-hive", package);

        var sources = Directory.EnumerateFiles(TemplateFixture.WorkRoot, ".installed", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 })
            .Select(File.ReadAllText);
        sources.Should().Contain(package);
    }

    [TestMethod]
    public void Tool_FirstRunsAtTheSameTime_AllMakeTheirApp()
    {
        var package = CopyPackage("hive-same-time.nupkg");

        var run = () => Parallel.For(0, 4, i => New($"tool-same-time-{i}", package));

        run.Should().NotThrow();
    }

    /// <summary>The other tests run side by side with the same hives, and one that writes to a hive can stop another that reads it.</summary>
    [TestMethod]
    public void InstalledTemplate_MakingAnApp_ChangesNothingInItsHive()
    {
        New("tool-first", TemplateFixture.PackagePath);
        var before = Files();

        New("tool-second", TemplateFixture.PackagePath);
        TemplateFixture.Generate("hive-direct", "ContosoNotes");

        Files().Should().Equal(before);

        static List<string> Files() =>
        [
            .. new[] { TemplateFixture.Hive, Path.Combine(TemplateFixture.WorkRoot, "hives") }
                .SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
                .Select(file => $"{file.FullName} {file.LastWriteTimeUtc:O}").Order(),
        ];
    }

    private static string CopyPackage(string name)
    {
        var package = Path.Combine(TemplateFixture.WorkRoot, name);
        File.Copy(TemplateFixture.PackagePath, package);
        return package;
    }

    private static void New(string folder, string package) => TemplateFixture.Run(
        "dotnet",
        [_tool, "new", "ContosoNotes", "-o", Path.Combine(TemplateFixture.WorkRoot, folder), "--yes", "--no-git", "--platforms", "desktop", "--template-source", package],
        TemplateFixture.WorkRoot);
}
