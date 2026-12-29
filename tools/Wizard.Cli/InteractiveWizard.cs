using MZikmund.UnoApp.Wizard;
using Spectre.Console;

namespace MZikmund.UnoApp.Cli;

/// <summary>The terminal wizard: asks only for what wasn't already passed on the command line.</summary>
internal static class InteractiveWizard
{
    public static bool Run(IAnsiConsole console, TemplateManifest manifest, WizardSelection selection, bool askFeatures, bool askPlatforms)
    {
        console.Write(new Rule("[bold]New Uno app[/]").LeftJustified());

        if (ProblemWith(selection, WizardSelection.NameField) is { } nameProblem)
        {
            if (selection.Name.Length > 0)
            {
                console.MarkupLineInterpolated($"[red]{nameProblem}[/]");
            }

            selection.Name = console.Prompt(new TextPrompt<string>("Project [green]name[/]:")
                .Validate(name =>
                {
                    selection.Name = name;
                    return Check(selection, WizardSelection.NameField);
                }));
        }

        // Before the details, because the platforms decide which application ids work.
        if (askPlatforms)
        {
            MultiSelectionPrompt<ManifestChoice> prompt = new MultiSelectionPrompt<ManifestChoice>()
                .Title("Which [green]platforms[/]?")
                .Required()
                .InstructionsText("[grey](space to toggle, enter to accept)[/]")
                .UseConverter(platform => $"{Markup.Escape(platform.DisplayName)} [grey]{Markup.Escape(platform.Description)}[/]")
                .AddChoices(manifest.Platforms);
            foreach (var platform in manifest.Platforms.Where(p => selection.IsPlatformEnabled(p.Id)))
            {
                prompt.Select(platform);
            }

            var platforms = console.Prompt(prompt);
            foreach (var platform in manifest.Platforms)
            {
                selection.SetPlatform(platform.Id, platforms.Contains(platform));
            }
        }

        foreach (var parameter in manifest.Parameters)
        {
            if (selection.GetParameter(parameter.Id).Length > 0)
            {
                if (ProblemWith(selection, parameter.Id) is not { } passedProblem)
                {
                    continue;
                }

                console.MarkupLineInterpolated($"[red]{passedProblem}[/]");
                selection.SetParameter(parameter.Id, "");
            }

            if (parameter.Choices is { } choices)
            {
                selection.SetParameter(parameter.Id, console.Prompt(new SelectionPrompt<ManifestChoice>()
                    .Title($"Which [green]{Markup.Escape(parameter.DisplayName.ToLowerInvariant())}[/]?")
                    .UseConverter(choice => $"{Markup.Escape(choice.DisplayName)} [grey]{Markup.Escape(choice.Description)}[/]")
                    .AddChoices(choices)).Id);
                continue;
            }

            var fallback = parameter.DefaultValue.Length > 0 ? parameter.DefaultValue : DefaultFor(parameter.Id, selection.Name);
            var prompt = new TextPrompt<string>($"{Markup.Escape(parameter.DisplayName)}:")
                .Validate(text =>
                {
                    selection.SetParameter(parameter.Id, text);
                    return Check(selection, parameter.Id);
                });

            // Enter takes the default without validating it.
            if (ProblemWith(selection, parameter.Id) is { } defaultProblem)
            {
                console.MarkupLineInterpolated($"[red]{defaultProblem}[/]");
            }
            else
            {
                prompt.DefaultValue(fallback);
            }

            var value = console.Prompt(prompt);
            selection.SetParameter(parameter.Id, value == fallback && parameter.DefaultValue.Length == 0 ? "" : value);
        }

        if (askFeatures)
        {
            // Flat on purpose: Spectre's group rows show as unticked over ticked children, and space on one toggles them all.
            var groupOf = manifest.Groups.SelectMany(group => group.Features.Select(feature => (feature.Id, group.Title))).ToDictionary();
            MultiSelectionPrompt<ManifestFeature> prompt = new MultiSelectionPrompt<ManifestFeature>()
                .Title("Which [green]features[/]?")
                .PageSize(24)
                .NotRequired()
                .InstructionsText("[grey](space to toggle, enter to accept)[/]")
                .UseConverter(feature => $"{Markup.Escape(feature.DisplayName)} [grey]({Markup.Escape(groupOf[feature.Id])}) {Markup.Escape(feature.Description)}[/]")
                .AddChoices(manifest.Features);
            foreach (var feature in manifest.Features.Where(f => selection.IsEnabled(f.Id)))
            {
                prompt.Select(feature);
            }

            var chosen = console.Prompt(prompt).Select(f => f.Id).ToList();
            foreach (var kept in selection.SetFeatures(chosen))
            {
                var by = string.Join(", ", selection.RequiredBy(kept));
                console.MarkupLineInterpolated($"[yellow]Keeping {kept}[/] because {by} needs it.");
            }
        }

        console.WriteLine();
        console.MarkupLine("[grey]Equivalent command:[/]");
        console.WriteLine(selection.ToCommandLine());
        console.WriteLine();
        return console.Confirm("Create the app?");
    }

    /// <summary>Leaves out problems with other answers, because this prompt can't fix those.</summary>
    private static string? ProblemWith(WizardSelection selection, string field) =>
        selection.FindProblems().FirstOrDefault(problem => problem.Field == field)?.Message;

    private static ValidationResult Check(WizardSelection selection, string field) =>
        ProblemWith(selection, field) is { } problem ? ValidationResult.Error($"[red]{Markup.Escape(problem)}[/]") : ValidationResult.Success();

    private static string DefaultFor(string parameter, string name) => parameter switch
    {
        "title" => name,
        "appId" => $"com.example.{new string([.. name.Where(char.IsLetterOrDigit)]).ToLowerInvariant()}",
        _ => "",
    };
}
