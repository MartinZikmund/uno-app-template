using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// The tool keeps a hive for every template package it sees. These tests make new packages on every run, so their hives
/// have to go away with the rest of the test files instead of piling up in the developer's profile.
/// </summary>
[TestClass]
public class HiveTests
{
    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    [TestMethod]
    public void Tool_RunByTheseTests_KeepsItsHiveInTheirTempFolder()
    {
        var package = Path.Combine(TemplateFixture.WorkRoot, "hive-probe.nupkg");
        File.Copy(TemplateFixture.PackagePath, package);

        TemplateFixture.Run(
            "dotnet",
            [_tool, "new", "ContosoNotes", "-o", Path.Combine(TemplateFixture.WorkRoot, "tool-hive"), "--yes", "--no-git", "--platforms", "desktop", "--template-source", package],
            TemplateFixture.WorkRoot);

        var sources = Directory.EnumerateFiles(TemplateFixture.WorkRoot, ".installed", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 })
            .Select(File.ReadAllText);
        sources.Should().Contain(package);
    }
}
