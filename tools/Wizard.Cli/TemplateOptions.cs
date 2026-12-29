using System.CommandLine;
using MZikmund.UnoApp.Wizard;
using Spectre.Console;

namespace MZikmund.UnoApp.Cli;

/// <summary>The template's own options on the command line. All of it comes from the manifest, so nothing can be forgotten here.</summary>
internal static class TemplateOptions
{
    /// <summary>One option for each parameter, by the parameter's id.</summary>
    public static IReadOnlyDictionary<string, Option<string?>> ForNew(TemplateManifest manifest) =>
        manifest.Parameters.ToDictionary(
            parameter => parameter.Id,
            parameter => new Option<string?>($"--{parameter.CliName}")
            {
                Description = parameter.Choices is { } choices
                    ? $"{parameter.Description} One of: {string.Join(", ", choices.Select(choice => choice.Id))}."
                    : parameter.Description,
            });

    public static void WriteList(IAnsiConsole console, TemplateManifest manifest)
    {
        Table table = new();
        table.AddColumn("Option").AddColumn("What you get");

        AddSection(table, "Platforms", "--platforms", manifest.Platforms.Select(platform => (platform.Id, platform.Description)));
        foreach (var parameter in manifest.Parameters.Where(parameter => parameter.Choices is not null))
        {
            AddSection(table, parameter.DisplayName, $"--{parameter.CliName}", parameter.Choices!.Select(choice => (choice.Id, choice.Description)));
        }

        foreach (var group in manifest.Groups)
        {
            AddSection(table, group.Title, "--with, --without", group.Features.Select(feature => (feature.CliName, feature.Description)));
        }

        AddSection(table, "Details", null, manifest.Parameters
            .Where(parameter => parameter.Choices is null)
            .Select(parameter => ($"--{parameter.CliName}", parameter.Description)));
        console.Write(table);
    }

    private static void AddSection(Table table, string title, string? option, IEnumerable<(string Name, string Description)> rows)
    {
        var suffix = option is null ? "" : $" ({option})";
        table.AddRow(new Markup($"[bold]{Markup.Escape(title)}[/]{Markup.Escape(suffix)}"), new Text(""));
        foreach (var (name, description) in rows)
        {
            table.AddRow(new Text(name), new Text(description));
        }
    }
}
