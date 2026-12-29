using System.Diagnostics;
using AwesomeAssertions;
using MZikmund.UnoApp.Cli;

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

    [TestMethod]
    public void Tool_EndedDuringItsFirstInstallation_WorksTheNextTime()
    {
        var hives = Path.Combine(TemplateFixture.WorkRoot, "hives-ended");
        ProcessStartInfo info = new("dotnet", NewArguments("tool-ended", TemplateFixture.PackagePath));
        info.Environment[TemplateRunner.HiveRootVariable] = hives;
        using (var tool = Process.Start(info)!)
        {
            SpinWait.SpinUntil(() => tool.HasExited || InstallationStarted(), TimeSpan.FromMinutes(1));

            // Only the tool. The dotnet new it started goes on installing.
            tool.Kill();
        }

        var run = () => New("tool-after-ended", TemplateFixture.PackagePath, hives);

        run.Should().NotThrow();

        bool InstallationStarted() => Directory.Exists(hives) && Directory.EnumerateDirectories(hives, "packages", SearchOption.AllDirectories).Any();
    }

    [TestMethod]
    public void Tool_CannotCreateItsHive_NamesTheFolderWithoutAStackTrace()
    {
        var hives = Path.Combine(TemplateFixture.PackagePath, "not-a-folder");

        var run = () => New("tool-no-hive", TemplateFixture.PackagePath, hives);

        run.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain(hives).And.NotContain("   at ");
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

    private static void New(string folder, string package, string? hives = null) => TemplateFixture.Run(
        "dotnet",
        NewArguments(folder, package),
        TemplateFixture.WorkRoot,
        hives is null ? null : new Dictionary<string, string> { [TemplateRunner.HiveRootVariable] = hives });

    private static string[] NewArguments(string folder, string package) =>
        [_tool, "new", "ContosoNotes", "-o", Path.Combine(TemplateFixture.WorkRoot, folder), "--yes", "--no-git", "--platforms", "desktop", "--template-source", package];
}
