using System.Text.Json;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Packing takes files from the folder, not from git, so what git ignores has to be left out there too.</summary>
[TestClass]
public class PackContentTests
{
    [TestMethod]
    public void Pack_AfterThePythonTestsRan_LeavesTheirCacheOut()
    {
        var repository = Path.Combine(TemplateFixture.WorkRoot, "python-cache");
        var cache = Directory.CreateDirectory(Path.Combine(repository, ".github", "scripts", "__pycache__")).FullName;
        File.WriteAllText(Path.Combine(cache, "release_notes.cpython-313.pyc"), "");
        File.WriteAllText(Path.Combine(repository, ".github", "scripts", "release_notes.py"), "");

        var output = TemplateFixture.Run(
            "dotnet",
            ["msbuild", Path.Combine(TemplateFixture.RepoRoot, "tools", "TemplatePack", "MZikmund.UnoApp.Templates.csproj"), "-getItem:_TemplateFile", $"-p:RepoRoot={repository}/"],
            TemplateFixture.WorkRoot);

        using var items = JsonDocument.Parse(output);
        items.RootElement.GetProperty("Items").GetProperty("_TemplateFile").EnumerateArray()
            .Select(item => item.GetProperty("Filename").GetString() + item.GetProperty("Extension").GetString())
            .Should().Equal("release_notes.py");
    }
}
