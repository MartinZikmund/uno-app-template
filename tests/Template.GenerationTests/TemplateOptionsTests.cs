using AwesomeAssertions;
using MZikmund.UnoApp.Cli;
using MZikmund.UnoApp.Wizard;
using Spectre.Console.Testing;

namespace Template.GenerationTests;

/// <summary>The tool's command line offers whatever the template has, under names that scripts already use.</summary>
[TestClass]
public class TemplateOptionsTests
{
    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    private static string Tool(params string[] arguments) =>
        TemplateFixture.Run("dotnet", [_tool, .. arguments], TemplateFixture.WorkRoot);

    [TestMethod]
    [DataRow("--title")]
    [DataRow("--app-id")]
    [DataRow("--publisher")]
    [DataRow("--github-repo")]
    [DataRow("--shell")]
    public void New_KeepsTheOptionsPeopleAlreadyUse(string name) =>
        TemplateOptions.ForNew(Bundled.Manifest()).Values.Select(option => option.Name).Should().Contain(name);

    [TestMethod]
    public void New_Help_ShowsEveryParameterAndItsChoices()
    {
        var help = Tool("new", "--help");

        foreach (var parameter in Bundled.Manifest().Parameters)
        {
            help.Should().Contain($"--{parameter.CliName} ");
            foreach (var choice in parameter.Choices ?? [])
            {
                help.Should().Contain(choice.Id);
            }
        }
    }

    [TestMethod]
    public void New_EveryParameter_ReachesTheCommand()
    {
        Dictionary<string, string> values = new() { ["title"] = "Notes", ["appId"] = "com.contoso.notes", ["publisher"] = "Contoso", ["githubRepo"] = "contoso/notes" };
        var manifest = Bundled.Manifest();
        List<string> arguments = [];
        foreach (var parameter in manifest.Parameters)
        {
            // Whatever comes along later needs a value here, unless it's a choice.
            var value = parameter.Choices is { } choices ? choices.First(choice => choice.Id != parameter.DefaultValue).Id : values[parameter.Id];
            arguments.AddRange([$"--{parameter.CliName}", value]);
        }

        var output = Tool(["new", "OptionsProbe", "--yes", "--dry-run", .. arguments]);

        output.Trim().Should().Be($"dotnet new mzuno-app -n OptionsProbe {string.Join(' ', arguments)}");
    }

    [TestMethod]
    public void Features_ListsEverythingPeopleCanPick()
    {
        var manifest = Bundled.Manifest();
        TestConsole console = new();
        console.Profile.Width = 400;

        TemplateOptions.WriteList(console, manifest);

        var listed = console.Lines.Select(line => line.Split('│', StringSplitOptions.TrimEntries).ElementAtOrDefault(1)).ToList();
        listed.Should().Contain(manifest.Platforms.Select(platform => platform.Id))
            .And.Contain(manifest.Features.Select(feature => feature.CliName))
            .And.Contain(manifest.Parameters.SelectMany(parameter => parameter.Choices?.Select(choice => choice.Id) ?? [$"--{parameter.CliName}"]));
    }
}
