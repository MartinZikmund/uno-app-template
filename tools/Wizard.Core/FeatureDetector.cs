namespace MZikmund.UnoApp.Wizard;

/// <summary>
/// Works out what an app has from its files. For apps copied from the template before the state file existed:
/// a starting point the owner reviews, not a guarantee.
/// </summary>
public static class FeatureDetector
{
    private static readonly (string Id, string PathFragment)[] _platforms =
    [
        ("android", "/Platforms/Android/"),
        ("ios", "/Platforms/iOS/"),
        ("tvos", "/Platforms/tvOS/"),
        ("windows", "/Platforms/Windows/"),
        ("desktop", "/Platforms/Desktop/"),
        ("wasm", "/Platforms/WebAssembly/"),
    ];

    private static readonly (string Id, string PathFragment)[] _features =
    [
        ("http", "/Services/Http/"),
        ("secretStore", "/Services/Secrets/"),
        ("dialogs", "/Services/Dialogs/"),
        ("launcher", "/Services/LauncherService.cs"),
        ("rating", "/Services/Rating/"),
        ("share", "/Services/ShareService.cs"),
        ("filePicker", "/Services/IFilePickerPlatform.cs"),
        ("displayRequest", "/Services/DisplayRequestManager.cs"),
        ("fileLogging", "/App.Logging.cs"),
        ("czech", "/Strings/cs/"),
        ("languagePicker", "/App.Language.cs"),
        ("devAssets", "/DevAssets.targets"),
        ("worktreeIdentity", "/WorktreeIdentity.props"),
        ("xamlStyler", "/Settings.XamlStyler"),
        ("tests", "/tests/"),
        ("ci", "/.github/workflows/ci.yml"),
        ("packaging", "/.github/workflows/release.yml"),
        // Apps copied before the multi-store pipeline have one of these instead.
        ("packaging", "/.github/workflows/tag-release.yml"),
        ("packaging", "/.github/workflows/package-"),
        ("macAppStore", "/Platforms/Desktop/macOS/Entitlements.plist"),
        ("agents", "/AGENTS.md"),
        ("specKit", "/.specify/"),
        ("community", "/.github/ISSUE_TEMPLATE/"),
    ];

    public static Dictionary<string, string> Detect(IEnumerable<string> repositoryFiles, Func<string, string?> readFile)
    {
        var rooted = repositoryFiles.Select(file => "/" + file.Replace('\\', '/')).ToList();
        bool Has(string fragment) => rooted.Any(file => file.Contains(fragment, StringComparison.OrdinalIgnoreCase));

        Dictionary<string, string> options = new(StringComparer.Ordinal)
        {
            ["platforms"] = string.Join('|', _platforms.Where(platform => Has(platform.PathFragment)).Select(platform => platform.Id)),
        };

        foreach (var feature in _features.GroupBy(feature => feature.Id))
        {
            options[feature.Key] = feature.Any(candidate => Has(candidate.PathFragment)) ? "True" : "False";
        }

        var packages = rooted.FirstOrDefault(file => file.EndsWith("/Directory.Packages.props", StringComparison.OrdinalIgnoreCase));
        var hasSqlite = packages is not null && (readFile(packages[1..])?.Contains("sqlite", StringComparison.OrdinalIgnoreCase) ?? false);
        options["sqlite"] = hasSqlite ? "True" : "False";

        return options;
    }

    /// <summary>
    /// The shell the app has, or <see langword="null"/> when it's from before the choice or the app's own.
    /// Goes by the file's name: <c>store-bar</c> is <c>StoreBarShell.xaml</c>.
    /// </summary>
    public static string? DetectShell(IEnumerable<string> repositoryFiles, TemplateManifest manifest)
    {
        var rooted = repositoryFiles.Select(file => "/" + file.Replace('\\', '/')).ToList();
        bool Has(ManifestChoice shell) =>
            rooted.Any(file => file.EndsWith($"/Shells/{shell.Id.Replace("-", "")}Shell.xaml", StringComparison.OrdinalIgnoreCase));

        return manifest.Parameters.FirstOrDefault(parameter => parameter.Id == "shell")?.Choices?.FirstOrDefault(Has)?.Id;
    }
}
