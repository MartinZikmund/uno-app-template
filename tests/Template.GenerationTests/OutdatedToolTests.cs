using System.IO.Compression;
using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>The merge rules are in the tool, so one that's older than the template it's given may not know them all.</summary>
[TestClass]
public class OutdatedToolTests
{
    private const string Warning = "older than the template";

    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    [TestMethod]
    public void Patch_TemplateIsNewerThanTheTool_WarnsOnceAndStillMerges()
    {
        var (output, app, version) = Patch("outdated-tool", newerBy: 1);

        output.Split(Warning).Should().HaveCount(2, "it says so once");
        output.Should().Contain($"dotnet tool update -g MZikmund.UnoApp.Cli --version {version}");
        output.IndexOf(Warning, StringComparison.Ordinal).Should().BeLessThan(output.IndexOf("Merged", StringComparison.Ordinal));
        app.Read(".editorconfig").Should().Contain("# from the next template");
    }

    /// <summary>The tool only knows its number, such as 0.1.5-dev. A package built from the same commit also has the commit in it.</summary>
    [TestMethod]
    public void Patch_TemplateHasTheToolsVersion_DoesNotWarn()
    {
        var (output, app, _) = Patch("matching-tool", newerBy: 0);

        output.Should().Contain("cleanly").And.NotContain(Warning).And.NotContain("dotnet tool update");
        app.Read(".editorconfig").Should().Contain("# from the next template");
    }

    private static (string Output, GeneratedApp App, string Version) Patch(string scenario, int newerBy)
    {
        GeneratedApp app = new(Path.Combine(TemplateFixture.WorkRoot, scenario), "ContosoNotes");
        TemplateFixture.Run(
            "dotnet",
            [_tool, "new", app.Name, "-o", app.Root, "--yes", "--platforms", "desktop", "--template-source", TemplateFixture.PackagePath],
            TemplateFixture.WorkRoot);

        var next = Path.Combine(TemplateFixture.WorkRoot, $"{scenario}-next.nupkg");
        File.Copy(TemplateFixture.PackagePath, next);
        var version = "";
        using (var archive = ZipFile.Open(next, ZipArchiveMode.Update))
        {
            Edit(archive, ".editorconfig", text => text + "\n# from the next template\n");
            Edit(archive, "template/overlay/.template-state.json", text => Regex.Replace(
                text,
                """(?<="templateVersion": "\d+\.\d+\.)(\d+)([^"]*)""",
                match => $"{int.Parse(match.Groups[1].Value) + newerBy}{match.Groups[2].Value}"));
            version = Regex.Match(Read(archive, "template/overlay/.template-state.json"), """(?<="templateVersion": ")[^"]+""").Value;
        }

        var output = TemplateFixture.Run(
            "dotnet", [_tool, "upgrade", "--patch", "--from-source", TemplateFixture.PackagePath, "--template-source", next], app.Root);
        return (output, app, version);
    }

    private static string Read(ZipArchive archive, string path)
    {
        using StreamReader reader = new(archive.GetEntry($"content/UnoApp/{path}")!.Open());
        return reader.ReadToEnd();
    }

    private static void Edit(ZipArchive archive, string path, Func<string, string> edit)
    {
        var text = Read(archive, path);
        archive.GetEntry($"content/UnoApp/{path}")!.Delete();
        using StreamWriter writer = new(archive.CreateEntry($"content/UnoApp/{path}").Open());
        writer.Write(edit(text));
    }
}
