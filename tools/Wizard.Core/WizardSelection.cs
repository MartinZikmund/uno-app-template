using System.Text;
using System.Text.RegularExpressions;

namespace MZikmund.UnoApp.Wizard;

/// <summary>
/// The choices made so far. Switching a feature on pulls in what it requires, and switching off a feature
/// that something still needs is refused, so an impossible selection can't be represented.
/// </summary>
public sealed partial class WizardSelection
{
    /// <summary>What a <see cref="WizardProblem"/> is about when it isn't one parameter.</summary>
    public const string NameField = "name";
    public const string PlatformsField = "platforms";

    private const string _displayTextRule = "must start with a letter or digit, then use only letters, digits, spaces and . _ , ( ) ! + -";

    private static readonly HashSet<string> _csharpKeywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long",
        "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void",
        "volatile", "while",
        // Reserved only in some places, and the app's code has such places.
        "await", "nameof", "nint", "nuint",
    ];

    private static readonly HashSet<string> _javaKeywords =
    [
        "abstract", "assert", "boolean", "break", "byte", "case", "catch", "char", "class", "const", "continue", "default", "do",
        "double", "else", "enum", "extends", "false", "final", "finally", "float", "for", "goto", "if", "implements", "import",
        "instanceof", "int", "interface", "long", "native", "new", "null", "package", "private", "protected", "public", "return",
        "short", "static", "strictfp", "super", "switch", "synchronized", "this", "throw", "throws", "transient", "true", "try",
        "void", "volatile", "while",
    ];

    // Namespaces and classes the app and its tests use, which a namespace with the same name hides. Only words somebody
    // might call an app: NavigationView doesn't compile either.
    private static readonly HashSet<string> _namesInCode =
    [
        "Action", "Application", "Assert", "Attribute", "Brush", "Button", "Capture", "Color", "Colors", "Console", "Convert",
        "DateTime", "Debugger", "Directory", "Disposable", "Duration", "Encoding", "Enum", "Environment", "Environments",
        "Exception", "File", "Frame", "Grid", "Guid", "It", "Localizer", "Math", "Microsoft", "Mock", "Page", "Path",
        "Preferences", "Process", "Regex", "Stream", "Style", "System", "Task", "TaskScheduler", "Times", "TimeSpan", "Type",
        "Uri", "Version", "Visibility", "Window", "Windows",
    ];

    // Also used, but fine at the start: Uno.Photos and Android.Photos compile.
    private static readonly HashSet<string> _namesInCodeAfterTheStart = ["Android", "Foundation", "Uno"];

    // Namespaces of the app's own Core project. They only hide the start of its name.
    private static readonly HashSet<string> _coreNamespaces = ["Core", "Data", "Infrastructure", "Models", "Navigation", "Services", "ViewModels"];

    private readonly TemplateManifest _manifest;
    private readonly HashSet<string> _platforms;
    private readonly HashSet<string> _features;
    private readonly Dictionary<string, string> _parameters = new(StringComparer.Ordinal);

    public WizardSelection(TemplateManifest manifest)
    {
        _manifest = manifest;
        _platforms = [.. manifest.Platforms.Select(platform => platform.Id)];
        _features = [.. manifest.Features.Where(feature => feature.DefaultEnabled).Select(feature => feature.Id)];
    }

    public string Name { get; set; } = "";

    public string OutputDirectory { get; set; } = "";

    public IReadOnlySet<string> Platforms => _platforms;

    public IReadOnlySet<string> Features => _features;

    public bool IsEnabled(string feature) => _features.Contains(feature);

    public bool IsPlatformEnabled(string platform) => _platforms.Contains(platform);

    public void SetPlatform(string platform, bool enabled)
    {
        if (_manifest.Platforms.All(p => p.Id != platform))
        {
            throw new ArgumentException($"Unknown platform '{platform}'.", nameof(platform));
        }

        if (enabled)
        {
            _platforms.Add(platform);
        }
        else
        {
            _platforms.Remove(platform);
        }
    }

    public void SetParameter(string id, string value) => _parameters[id] = value;

    public string GetParameter(string id) => _parameters.GetValueOrDefault(id, "");

    /// <summary>Features that are on only because <paramref name="feature"/> or another feature needs them.</summary>
    public IReadOnlyList<string> RequiredBy(string feature) =>
        [.. _manifest.Requires
            .Where(entry => _features.Contains(entry.Key) && entry.Value.Contains(feature))
            .Select(entry => entry.Key)];

    /// <returns><see langword="false"/> when something still requires the feature, which then stays on.</returns>
    public bool SetFeature(string feature, bool enabled)
    {
        if (_manifest.Features.All(f => f.Id != feature))
        {
            throw new ArgumentException($"Unknown feature '{feature}'.", nameof(feature));
        }

        if (enabled)
        {
            _features.Add(feature);
            foreach (var required in _manifest.Requires.GetValueOrDefault(feature, []))
            {
                SetFeature(required, true);
            }

            return true;
        }

        if (RequiredBy(feature).Count > 0)
        {
            return false;
        }

        _features.Remove(feature);
        return true;
    }

    /// <summary>
    /// Replaces the whole feature set at once, so order can't matter. A feature that was left out but is needed by
    /// one that wasn't stays on; those are returned so the caller can say so.
    /// </summary>
    public IReadOnlyList<string> SetFeatures(IEnumerable<string> wanted)
    {
        var requested = wanted.ToList();
        _features.Clear();
        foreach (var feature in requested)
        {
            SetFeature(feature, true);
        }

        return [.. _features.Except(requested).Order(StringComparer.Ordinal)];
    }

    /// <summary>Whether these are exactly the platforms and features the starting point sets.</summary>
    public bool Matches(ManifestStartingPoint point) =>
        _platforms.SetEquals(point.Platforms) && _features.SetEquals(point.Features);

    public void Apply(ManifestStartingPoint point)
    {
        foreach (var platform in _manifest.Platforms)
        {
            SetPlatform(platform.Id, point.Platforms.Contains(platform.Id));
        }

        SetFeatures(point.Features);
    }

    /// <summary>What a parameter becomes when it's left empty, spelled out where that depends on the name.</summary>
    public string DefaultFor(string parameter, string exampleName = "")
    {
        var name = Name.Length > 0 ? Name : exampleName;
        return parameter switch
        {
            "title" => name,
            "appId" => $"com.example.{new string([.. name.Where(char.IsAsciiLetterOrDigit)]).ToLowerInvariant()}",
            _ => _manifest.Parameters.FirstOrDefault(p => p.Id == parameter)?.DefaultValue ?? "",
        };
    }

    public IReadOnlyList<string> Validate() => [.. FindProblems().Select(problem => problem.Message)];

    /// <summary>Everything that would stop the app from being created, each with the choice it's about.</summary>
    public IReadOnlyList<WizardProblem> FindProblems()
    {
        List<WizardProblem> problems = [];

        if (string.IsNullOrWhiteSpace(Name))
        {
            problems.Add(new(NameField, "Enter a project name."));
        }
        else if (!ProjectNamePattern().IsMatch(Name))
        {
            problems.Add(new(NameField, "The project name can use only letters, digits and dots, and each part between the dots must start with a letter."));
        }
        else if (FindBadPart(Name) is { } badPart)
        {
            problems.Add(new(NameField, badPart));
        }
        else if (Name.Equals("AppTemplate", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new(NameField, "Pick a name other than AppTemplate."));
        }

        if (_platforms.Count == 0)
        {
            problems.Add(new(PlatformsField, "Pick at least one platform."));
        }

        var appId = GetParameter("appId");
        if (appId.Length > 0 && !AppIdPattern().IsMatch(appId))
        {
            problems.Add(new("appId", "The application id must look like com.contoso.myapp: lowercase segments separated by dots."));
        }
        else if (IsPlatformEnabled("android"))
        {
            var usedAppId = appId.Length > 0 ? appId : DefaultFor("appId");
            if (usedAppId.Split('.').FirstOrDefault(_javaKeywords.Contains) is { } keyword)
            {
                problems.Add(new("appId", $"The application id {usedAppId} doesn't work for Android, because '{keyword}' is a reserved word in Java. Enter another one."));
            }
        }

        // Both end up in XML, JSON, MSBuild and Android resources, each with its own special characters, unescaped.
        var title = GetParameter("title");
        if (title.Length > 0 && !DisplayTextPattern().IsMatch(title))
        {
            problems.Add(new("title", $"The display name {_displayTextRule}"));
        }

        if (title.Length > 36)
        {
            problems.Add(new("title", "The display name can be at most 36 characters, because Windows limits the Dev name to 40."));
        }
        else if (title.Length == 0 && Name.Length > 36)
        {
            problems.Add(new("title", "The display name defaults to the project name, which is over the 36-character limit Windows sets. Enter a shorter display name."));
        }

        var publisher = GetParameter("publisher");
        if (publisher.Length > 0 && !DisplayTextPattern().IsMatch(publisher))
        {
            problems.Add(new("publisher", $"The publisher {_displayTextRule}"));
        }

        var repo = GetParameter("githubRepo");
        if (repo.Length > 0 && !GitHubRepoPattern().IsMatch(repo))
        {
            problems.Add(new("githubRepo", "The GitHub repository must look like owner/repo."));
        }

        foreach (var parameter in _manifest.Parameters)
        {
            var value = GetParameter(parameter.Id);
            if (value.Length > 0 && parameter.Choices is { } choices && choices.All(choice => choice.Id != value))
            {
                problems.Add(new(parameter.Id, $"The {parameter.DisplayName.ToLowerInvariant()} must be one of: {string.Join(", ", choices.Select(choice => choice.Id))}."));
            }
        }

        return problems;
    }

    /// <summary>
    /// Arguments for <c>dotnet new</c>. Only what differs from the defaults, so a command stays short enough to read.
    /// </summary>
    /// <param name="exampleName">Stands in while there's no name yet, for a command that's only shown.</param>
    public IReadOnlyList<string> ToDotnetNewArguments(string exampleName = "")
    {
        List<string> arguments = ["new", _manifest.ShortName, "-n", Name.Length > 0 ? Name : exampleName];

        if (OutputDirectory.Length > 0)
        {
            arguments.AddRange(["-o", OutputDirectory]);
        }

        foreach (var parameter in _manifest.Parameters)
        {
            var value = GetParameter(parameter.Id);
            if (value.Length > 0 && value != parameter.DefaultValue)
            {
                arguments.AddRange([$"--{parameter.CliName}", value]);
            }
        }

        if (_platforms.Count != _manifest.Platforms.Count)
        {
            foreach (var platform in _manifest.Platforms.Where(p => _platforms.Contains(p.Id)))
            {
                arguments.AddRange(["--platforms", platform.Id]);
            }
        }

        foreach (var feature in _manifest.Features)
        {
            var enabled = _features.Contains(feature.Id);
            if (enabled != feature.DefaultEnabled)
            {
                arguments.AddRange([$"--{feature.CliName}", enabled ? "true" : "false"]);
            }
        }

        return arguments;
    }

    public string ToCommandLine(string exampleName = "")
    {
        StringBuilder command = new("dotnet");
        foreach (var argument in ToDotnetNewArguments(exampleName))
        {
            command.Append(' ').Append(Quote(argument));
        }

        return command.ToString();
    }

    /// <summary>Why an app with this name wouldn't compile. Upper and lower case matter, as they do in C#.</summary>
    private static string? FindBadPart(string name)
    {
        var parts = name.Split('.');
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (i > 0 && part == parts[0])
            {
                return $"The project name can't have '{part}' twice, because the second one hides the first from the app's code.";
            }

            // On its own, Android has an App class where Android's code needs its Android.App namespace.
            var isUsed = _namesInCode.Contains(part)
                || (i == 0 ? _coreNamespaces.Contains(part) || name == "Android" : _namesInCodeAfterTheStart.Contains(part));
            if (isUsed || _csharpKeywords.Contains(part))
            {
                var place = parts.Length == 1 ? $"be '{part}'" : i == 0 ? $"start with '{part}'" : $"have '{part}' as a part";
                var reason = isUsed ? "the app's code already uses that name for something else" : "that's a reserved word in C#";
                return $"The project name can't {place}, because {reason}.";
            }
        }

        return null;
    }

    private static string Quote(string argument) =>
        argument.Length > 0 && SafeArgumentPattern().IsMatch(argument) ? argument : $"\"{argument.Replace("\"", "\\\"")}\"";

    // \z rather than $ throughout: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]*(\.[A-Za-z][A-Za-z0-9]*)*\z")]
    private static partial Regex ProjectNamePattern();

    [GeneratedRegex(@"^[a-z][a-z0-9]*(\.[a-z][a-z0-9]*)+\z")]
    private static partial Regex AppIdPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z")]
    private static partial Regex GitHubRepoPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_./:\\=-]+\z")]
    private static partial Regex SafeArgumentPattern();

    [GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} ._,()!+-]*\z")]
    private static partial Regex DisplayTextPattern();
}

/// <param name="Field">A parameter's id, <see cref="WizardSelection.NameField"/> or <see cref="WizardSelection.PlatformsField"/>.</param>
public sealed record WizardProblem(string Field, string Message);

public sealed record CreateRequest(
    string Name,
    string OutputDirectory,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> Features,
    IReadOnlyDictionary<string, string> Parameters,
    bool InitializeGit);

/// <param name="NextCommands">Open the new app's folder and build it, if the computer can build any platform the app has.</param>
/// <param name="NextNote">What can get in the way of those commands.</param>
/// <param name="Warning">What didn't work, though the app is there.</param>
public sealed record CreateResponse(
    bool Success,
    string Message,
    string? Path,
    IReadOnlyList<string>? NextCommands = null,
    string? NextNote = null,
    string? Warning = null);

/// <param name="CanCreate"><see langword="false"/> in a hosted preview, where nothing can write to the visitor's disk.</param>
public sealed record WizardInfo(string Version, string OutputRoot, bool CanCreate = true);
