using System.IO.Compression;
using System.Text.Json;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>A working folder can hold signing keys, so the package may only take what git tracks.</summary>
[TestClass]
[DoNotParallelize] // They all pack the same project, so they share its obj folder.
public class PackContentTests
{
    private static readonly string _project = Path.Combine(TemplateFixture.RepoRoot, "tools", "TemplatePack", "MZikmund.UnoApp.Templates.csproj");

    [TestMethod]
    public void Pack_WorkingFolderWithKeys_TakesOnlyWhatGitTracks()
    {
        var folder = CreateFolder("pack-tracked", ".gitignore", "src/App.cs", "src/_headers", "docs/Příručka s mezerou.md", "docs/deleted.md", "tools/tool.cs");
        File.WriteAllText(Path.Combine(folder, ".gitignore"), "fastlane/.env\n__pycache__/\n");
        Git(folder, "init", "--quiet");
        Git(folder, "add", ".");
        File.Delete(Path.Combine(folder, "docs", "deleted.md"));
        AddFiles(folder, "", "fastlane/.env", "scripts/__pycache__/notes.pyc", ".new-dotfile", "upload.keystore", ".claude/worktrees/other/src/App.cs");
        Git(Path.Combine(folder, ".claude", "worktrees", "other"), "init", "--quiet");

        var (files, log) = CollectFiles(folder);

        files.Should().BeEquivalentTo(
            "content/UnoApp/.gitignore",
            "content/UnoApp/src/App.cs",
            "content/UnoApp/src/_headers",
            "content/UnoApp/docs/Příručka s mezerou.md");
        log.Should().Contain("git doesn't track them: .new-dotfile, upload.keystore.");
    }

    /// <summary>Untracking a file changes no timestamp and no version, and NuGet goes by those when it decides whether to pack.</summary>
    [TestMethod]
    public void Pack_FileUntrackedSinceTheLastPack_IsGoneFromThePackage()
    {
        var folder = CreateFolder("pack-again", "key.txt", "src/App.cs");
        AddFiles(folder, "{}", ".template.config/template.json", "template/overlay/.template-state.json");
        Git(folder, "init", "--quiet");
        Git(folder, "add", ".");
        var first = Pack(folder);

        Git(folder, "rm", "--quiet", "--cached", "key.txt");
        var second = Pack(folder);

        first.Should().Contain("content/UnoApp/key.txt");
        second.Should().Contain("content/UnoApp/src/App.cs").And.NotContain("content/UnoApp/key.txt");
    }

    [TestMethod]
    public void Pack_FolderWithoutRepository_FailsAndSaysWhatToDo()
    {
        var folder = CreateFolder("pack-no-repository", "src/App.cs");

        var act = () => CollectFiles(folder);

        act.Should().Throw<InvalidOperationException>().WithMessage("*git init*");
    }

    /// <summary>Runs only the step that picks the files, and returns where each one goes in the package.</summary>
    private static (IReadOnlyList<string> Files, string Log) CollectFiles(string folder)
    {
        var result = folder + ".json";
        var log = TemplateFixture.Run(
            "dotnet",
            [
                "msbuild", _project,
                "-t:CollectTemplateFiles", "-getItem:_TemplateFile", $"-getResultOutputFile:{result}", $"-p:RepoRoot={folder}/",
            ],
            TemplateFixture.WorkRoot);

        using var items = JsonDocument.Parse(File.ReadAllText(result));
        var files = items.RootElement.GetProperty("Items").GetProperty("_TemplateFile").EnumerateArray()
            .Select(item => (item.GetProperty("PackagePath").GetString() + item.GetProperty("Filename").GetString() + item.GetProperty("Extension").GetString()).Replace('\\', '/'))
            .ToList();
        return (files, log);
    }

    private static List<string> Pack(string folder)
    {
        var output = folder + "-package";
        TemplateFixture.Run("dotnet", ["pack", _project, "-c", "Release", "-o", output, $"-p:RepoRoot={folder}/"], TemplateFixture.WorkRoot);

        using var package = ZipFile.OpenRead(Directory.GetFiles(output, "*.nupkg").Single());
        return [.. package.Entries.Select(entry => entry.FullName)];
    }

    private static string CreateFolder(string name, params string[] files)
    {
        var folder = Path.Combine(TemplateFixture.WorkRoot, name);
        AddFiles(folder, "", files);
        return folder;
    }

    private static void AddFiles(string folder, string content, params string[] files)
    {
        foreach (var file in files)
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }

    private static void Git(string folder, params string[] arguments) => TemplateFixture.Run("git", arguments, folder);
}
