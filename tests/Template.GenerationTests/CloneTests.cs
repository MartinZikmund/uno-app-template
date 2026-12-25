using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// Only packing knows the template's version and its upgrade notes. An app made from the repository folder itself is
/// complete apart from <c>.template-state.json</c>, so whoever makes one has to hear about it.
/// </summary>
[TestClass]
public class CloneTests
{
    private const string Notice = "Pack the template, then create the app again";

    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    [TestMethod]
    public void Clone_SaysToPackFirst_AndDiffersOnlyInTheStateFile()
    {
        var hive = Path.Combine(TemplateFixture.WorkRoot, "clone-hive");
        TemplateFixture.Run("dotnet", ["new", "install", CopyRepository(), "--debug:custom-hive", hive], TemplateFixture.WorkRoot);

        var (fromClone, cloneLog) = Create("from-clone", hive);
        var (fromPackage, packageLog) = Create("from-package", TemplateFixture.Hive);

        cloneLog.Should().Contain(Notice);
        packageLog.Should().NotContain(Notice);
        fromClone.AllFiles().Should().BeEquivalentTo(fromPackage.AllFiles());
        fromClone.AllFiles()
            .Where(f => !File.ReadAllBytes(fromClone.Path(f)).AsSpan().SequenceEqual(File.ReadAllBytes(fromPackage.Path(f))))
            .Should().Equal(".template-state.json");
    }

    [TestMethod]
    public void Tool_FolderAsTemplateSource_SaysToPackFirst()
    {
        var output = Path.Combine(TemplateFixture.WorkRoot, "tool-from-folder");

        var act = () => TemplateFixture.Run(
            "dotnet", [_tool, "new", "ContosoNotes", "-o", output, "--yes", "--no-git", "--template-source", TemplateFixture.RepoRoot], TemplateFixture.WorkRoot);

        act.Should().Throw<InvalidOperationException>().WithMessage("*dotnet pack*");
        Directory.Exists(output).Should().BeFalse();
    }

    [TestMethod]
    public void Upgrade_UnfilledStateFile_SaysHowToFillItIn()
    {
        var app = Directory.CreateDirectory(Path.Combine(TemplateFixture.WorkRoot, "tool-unfilled")).FullName;
        File.Copy(Path.Combine(TemplateFixture.RepoRoot, "template", "overlay", ".template-state.json"), Path.Combine(app, ".template-state.json"));

        var act = () => TemplateFixture.Run("dotnet", [_tool, "upgrade"], app);

        act.Should().Throw<InvalidOperationException>().WithMessage("*templateVersion*appliedUpgrades*");
    }

    private static (GeneratedApp App, string Log) Create(string scenario, string hive)
    {
        var output = Path.Combine(TemplateFixture.WorkRoot, scenario);
        var log = TemplateFixture.Run("dotnet", ["new", "mzuno-app", "-n", "ContosoNotes", "-o", output, "--debug:custom-hive", hive], TemplateFixture.WorkRoot);
        return (new GeneratedApp(output, "ContosoNotes"), log);
    }

    /// <summary>
    /// What a clone would hold, plus uncommitted work. Not the repository folder itself: the engine also finds the
    /// template in the worktrees inside it, and may pick one of those.
    /// </summary>
    private static string CopyRepository()
    {
        var clone = Path.Combine(TemplateFixture.WorkRoot, "clone");
        var files = TemplateFixture.Run("git", ["-c", "core.quotepath=off", "ls-files", "--cached", "--others", "--exclude-standard"], TemplateFixture.RepoRoot)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(f => File.Exists(Path.Combine(TemplateFixture.RepoRoot, f)));
        foreach (var file in files)
        {
            var target = Path.Combine(clone, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(TemplateFixture.RepoRoot, file), target);
        }

        return clone;
    }
}
