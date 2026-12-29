using System.Text.Json;
using System.Text.Json.Serialization;

namespace MZikmund.UnoApp.Wizard;

/// <summary>What the wizard can offer: read from the template's own config, so there is one source of truth.</summary>
public sealed record TemplateManifest(
    string ShortName,
    IReadOnlyList<ManifestChoice> Platforms,
    IReadOnlyList<ManifestParameter> Parameters,
    IReadOnlyList<ManifestGroup> Groups,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Requires,
    IReadOnlyList<ManifestStartingPoint> StartingPoints)
{
    public IEnumerable<ManifestFeature> Features => Groups.SelectMany(group => group.Features);

    public ManifestFeature? FindFeature(string id) =>
        Features.FirstOrDefault(feature => string.Equals(feature.Id, id, StringComparison.OrdinalIgnoreCase)
            || string.Equals(feature.CliName, id, StringComparison.OrdinalIgnoreCase));

    public static TemplateManifest Parse(string templateJson, string cliHostJson, string wizardJson)
    {
        JsonDocumentOptions options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var template = JsonDocument.Parse(templateJson, options);
        using var cliHost = JsonDocument.Parse(cliHostJson, options);
        using var wizard = JsonDocument.Parse(wizardJson, options);

        var symbols = template.RootElement.GetProperty("symbols");
        var cliNames = cliHost.RootElement.GetProperty("symbolInfo");

        var platforms = Choices(symbols.GetProperty("platforms"));

        List<ManifestParameter> parameters = [];
        foreach (var symbol in symbols.EnumerateObject())
        {
            if (symbol.Value.GetProperty("type").GetString() != "parameter" || symbol.Name == "platforms")
            {
                continue;
            }

            var datatype = symbol.Value.TryGetProperty("datatype", out var type) ? type.GetString() : "string";
            if (datatype == "bool")
            {
                continue;
            }

            // Better a failing test than an option nobody can find: the wizards only have controls for these.
            if (datatype is not ("string" or "choice")
                || (symbol.Value.TryGetProperty("allowMultipleValues", out var multiple) && multiple.GetBoolean()))
            {
                throw new InvalidDataException($"template.json defines '{symbol.Name}' in a way the wizards can't show. Use a text, a single choice or a bool.");
            }

            parameters.Add(new ManifestParameter(
                symbol.Name,
                CliName(cliNames, symbol.Name),
                symbol.Value.GetProperty("displayName").GetString()!,
                symbol.Value.GetProperty("description").GetString()!,
                symbol.Value.GetProperty("defaultValue").GetString()!,
                datatype == "choice" ? Choices(symbol.Value) : null));
        }

        var icons = wizard.RootElement.TryGetProperty("icons", out var list) ? list : default;
        List<ManifestGroup> groups = [];
        foreach (var group in wizard.RootElement.GetProperty("groups").EnumerateArray())
        {
            List<ManifestFeature> features = [];
            foreach (var id in group.GetProperty("features").EnumerateArray().Select(e => e.GetString()!))
            {
                if (!symbols.TryGetProperty(id, out var symbol))
                {
                    throw new InvalidDataException($"wizard.json lists '{id}', which template.json doesn't define.");
                }

                features.Add(new ManifestFeature(
                    id,
                    CliName(cliNames, id),
                    symbol.GetProperty("displayName").GetString()!,
                    symbol.GetProperty("description").GetString()!,
                    string.Equals(symbol.GetProperty("defaultValue").GetString(), "true", StringComparison.OrdinalIgnoreCase),
                    icons.ValueKind == JsonValueKind.Object && icons.TryGetProperty(id, out var icon) ? icon.GetString()! : ""));
            }

            groups.Add(new ManifestGroup(
                group.GetProperty("id").GetString()!,
                group.GetProperty("title").GetString()!,
                group.GetProperty("description").GetString()!,
                group.GetProperty("icon").GetString()!,
                features));
        }

        Dictionary<string, IReadOnlyList<string>> requires = [];
        foreach (var entry in wizard.RootElement.GetProperty("requires").EnumerateObject())
        {
            requires[entry.Name] = [.. entry.Value.EnumerateArray().Select(e => e.GetString()!)];
        }

        var listed = groups.SelectMany(group => group.Features).Select(feature => feature.Id).ToHashSet();
        foreach (var symbol in symbols.EnumerateObject())
        {
            if (symbol.Value.GetProperty("type").GetString() == "parameter"
                && symbol.Value.TryGetProperty("datatype", out var datatype)
                && datatype.GetString() == "bool"
                && !listed.Contains(symbol.Name))
            {
                throw new InvalidDataException($"template.json defines the feature '{symbol.Name}', but wizard.json doesn't list it.");
            }
        }

        List<ManifestStartingPoint> startingPoints = [];
        if (wizard.RootElement.TryGetProperty("startingPoints", out var points))
        {
            var features = groups.SelectMany(group => group.Features).ToList();
            startingPoints.AddRange(points.EnumerateArray().Select(point => StartingPoint(point, platforms, features)));
        }

        return new TemplateManifest(template.RootElement.GetProperty("shortName").GetString()!, platforms, parameters, groups, requires, startingPoints);
    }

    private static ManifestStartingPoint StartingPoint(JsonElement point, List<ManifestChoice> platforms, List<ManifestFeature> features)
    {
        var id = point.GetProperty("id").GetString()!;

        List<string>? Ids(string property, IEnumerable<string> known)
        {
            if (!point.TryGetProperty(property, out var list))
            {
                return null;
            }

            List<string> ids = [.. list.EnumerateArray().Select(e => e.GetString()!)];
            return ids.Except(known).FirstOrDefault() is { } unknown
                ? throw new InvalidDataException($"The starting point '{id}' in wizard.json lists '{unknown}', which template.json doesn't define.")
                : ids;
        }

        var featureIds = features.Select(feature => feature.Id).ToList();
        var chosen = Ids("features", featureIds) ?? [.. features.Where(feature => feature.DefaultEnabled).Select(feature => feature.Id)];
        return new ManifestStartingPoint(
            id,
            point.GetProperty("title").GetString()!,
            point.GetProperty("description").GetString()!,
            Ids("platforms", platforms.Select(platform => platform.Id)) ?? [.. platforms.Select(platform => platform.Id)],
            [.. chosen.Except(Ids("without", featureIds) ?? [])]);
    }

    private static List<ManifestChoice> Choices(JsonElement symbol) =>
        [.. symbol.GetProperty("choices").EnumerateArray().Select(choice => new ManifestChoice(
            choice.GetProperty("choice").GetString()!,
            choice.GetProperty("displayName").GetString()!,
            choice.GetProperty("description").GetString()!))];

    private static string CliName(JsonElement cliNames, string symbol) =>
        cliNames.TryGetProperty(symbol, out var info) ? info.GetProperty("longName").GetString()! : symbol;
}

public sealed record ManifestChoice(string Id, string DisplayName, string Description);

/// <param name="Choices">What to pick from, starting with the default, or <see langword="null"/> for free text.</param>
public sealed record ManifestParameter(string Id, string CliName, string DisplayName, string Description, string DefaultValue, IReadOnlyList<ManifestChoice>? Choices = null);

/// <param name="Icon">A character of the symbol font, or empty for a feature without one in wizard.json.</param>
public sealed record ManifestFeature(string Id, string CliName, string DisplayName, string Description, bool DefaultEnabled, string Icon = "");

public sealed record ManifestGroup(string Id, string Title, string Description, string Icon, IReadOnlyList<ManifestFeature> Features);

/// <summary>A ready-made set of platforms and features. It leaves the name, the shell and the other details alone.</summary>
public sealed record ManifestStartingPoint(string Id, string Title, string Description, IReadOnlyList<string> Platforms, IReadOnlyList<string> Features);

[JsonSerializable(typeof(TemplateManifest))]
[JsonSerializable(typeof(CreateRequest))]
[JsonSerializable(typeof(CreateResponse))]
[JsonSerializable(typeof(TemplateState))]
[JsonSerializable(typeof(WizardInfo))]
[JsonSerializable(typeof(IReadOnlyList<UpgradeNote>))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
public sealed partial class WizardJsonContext : JsonSerializerContext;
