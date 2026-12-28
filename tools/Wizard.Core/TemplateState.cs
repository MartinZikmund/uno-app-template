using System.Text.Json;
using System.Text.Json.Serialization;

namespace MZikmund.UnoApp.Wizard;

/// <summary>The contents of an app's <c>.template-state.json</c>.</summary>
public sealed record TemplateState(
    string Template,
    string TemplateVersion,
    string? UpgradesUrl,
    string Name,
    IReadOnlyDictionary<string, string> Options,
    IReadOnlyList<string> AppliedUpgrades)
{
    public const string FileName = ".template-state.json";

    public const string TemplatePackageId = "MZikmund.UnoApp.Templates";

    public const string DefaultUpgradesUrl = "https://github.com/MartinZikmund/uno-app-template/tree/main/docs/upgrades";

    public static TemplateState Parse(string json) =>
        JsonSerializer.Deserialize(json, WizardJsonContext.Default.TemplateState)
        ?? throw new InvalidDataException($"{FileName} is empty.");

    public string ToJson() => JsonSerializer.Serialize(this, WizardJsonContext.Default.TemplateState) + Environment.NewLine;

    /// <summary>Compares the numeric part only. Prerelease suffixes here are commit hashes, which have no order.</summary>
    public static bool IsOlder(string version, string other) =>
        System.Version.TryParse(version.Split('-')[0], out var left)
        && System.Version.TryParse(other.Split('-')[0], out var right)
        && left < right;

    /// <summary>False for an app made from a clone of the template: packing is what replaces the placeholders.</summary>
    public bool IsFilledIn() => TemplateVersion != "__TEMPLATE_VERSION__";

    public bool HasOption(string option) =>
        Options.TryGetValue(option, out var value) && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Read from <see cref="Options"/>, which is where the file keeps them.</summary>
    [JsonIgnore]
    public IReadOnlySet<string> Platforms =>
        Options.TryGetValue("platforms", out var value)
            ? value.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();

    public TemplateState MarkApplied(IEnumerable<string> ids) =>
        this with { AppliedUpgrades = [.. AppliedUpgrades.Union(ids).Order(StringComparer.Ordinal)] };

    /// <summary>
    /// The choices in this file that the template doesn't have, one message each: a typo, or something it no longer offers.
    /// <see cref="ToDotnetNewOptionArguments"/> would leave them out, and the app would be upgraded as if it had the default.
    /// </summary>
    public IReadOnlyList<string> Validate(TemplateManifest manifest)
    {
        List<string> problems = [];
        foreach (var platform in Platforms.Where(platform => !Offers(manifest.Platforms, platform)).Order(StringComparer.Ordinal))
        {
            problems.Add($"The template doesn't have '{platform}', which {FileName} lists under platforms. Choose from {Names(manifest.Platforms)}.");
        }

        foreach (var parameter in manifest.Parameters)
        {
            if (parameter.Choices is { } choices && Options.TryGetValue(parameter.Id, out var value) && value.Length > 0 && !Offers(choices, value))
            {
                problems.Add(
                    $"The template doesn't have '{value}', which {FileName} has as {parameter.Id}. Choose from {Names(choices)}. " +
                    "If the app has something of its own there, take the closest one.");
            }
        }

        return problems;
    }

    /// <summary>
    /// Arguments that regenerate this app's options with <c>dotnet new</c>, in the manifest's vocabulary. What the manifest
    /// doesn't know came from a different template version, and <c>dotnet new</c> would refuse it.
    /// </summary>
    public IReadOnlyList<string> ToDotnetNewOptionArguments(TemplateManifest manifest)
    {
        List<string> arguments = [];
        foreach (var platform in Platforms.Where(platform => Offers(manifest.Platforms, platform)).Order(StringComparer.Ordinal))
        {
            arguments.AddRange(["--platforms", platform]);
        }

        foreach (var option in Options)
        {
            if (option.Key == "platforms")
            {
                continue;
            }

            var feature = manifest.FindFeature(option.Key);
            if (feature is not null)
            {
                arguments.AddRange([$"--{feature.CliName}", option.Value.ToLowerInvariant()]);
            }
            else if (manifest.Parameters.FirstOrDefault(p => p.Id == option.Key) is { } parameter
                && option.Value.Length > 0
                && (parameter.Choices is null || Offers(parameter.Choices, option.Value)))
            {
                arguments.AddRange([$"--{parameter.CliName}", option.Value]);
            }
        }

        return arguments;
    }

    private static bool Offers(IReadOnlyList<ManifestChoice> choices, string value) =>
        choices.Any(choice => string.Equals(choice.Id, value, StringComparison.OrdinalIgnoreCase));

    private static string Names(IReadOnlyList<ManifestChoice> choices) => string.Join(", ", choices.Select(choice => choice.Id));
}
