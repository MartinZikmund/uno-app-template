using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using MZikmund.UnoApp.Wizard;

namespace MZikmund.UnoApp.Cli;

/// <summary>
/// Runs <c>dotnet new</c> against one template version in a private hive, so nothing changes in the user's own
/// template list and two versions can coexist, which <c>upgrade --patch</c> depends on. One runner stays with one version,
/// so every run needs a new one.
/// </summary>
internal sealed class TemplateRunner
{
    /// <summary>Moves the hives out of the user's profile. The template's tests set it, because every run makes new packages.</summary>
    public const string HiveRootVariable = "MZUNO_APP_HIVES";

    /// <summary>
    /// A hive has one version for good, so newer ones don't matter. Looking for them also writes to the hive, which can stop
    /// another run that is reading it.
    /// </summary>
    private const string NoUpdateCheck = "--no-update-check";

    /// <summary>Written last, so a hive with this file is finished.</summary>
    private const string Marker = ".installed";

    private readonly string _source;
    private readonly string _key;
    private readonly bool _takesNewest;
    private readonly CancellationToken _cancellationToken;
    private string? _hive;

    public TemplateRunner(string source, CancellationToken cancellationToken = default)
    {
        _cancellationToken = cancellationToken;
        if (Directory.Exists(source))
        {
            throw new CliException(
                $"{source} is a folder. Only a packed template knows its version and upgrade notes, so pack it and pass the .nupkg: " +
                "dotnet pack tools/TemplatePack/MZikmund.UnoApp.Templates.csproj -o artifacts");
        }

        source = ResolveWildcard(source);
        _source = source;
        var isFile = File.Exists(source);
        var key = isFile ? $"{Path.GetFullPath(source)}|{File.GetLastWriteTimeUtc(source):O}" : source;
        _key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
        _takesNewest = !isFile && !NamesOneVersion(source);
    }

    /// <summary>What didn't work, though there's a version to use.</summary>
    public string? Warning { get; private set; }

    /// <summary>For a path such as artifacts/*.nupkg, dotnet new would install every match, and one of them would win.</summary>
    private static string ResolveWildcard(string source)
    {
        var folder = Path.GetDirectoryName(source) is { Length: > 0 } parent ? parent : ".";
        if (!source.Contains('*') || !Directory.Exists(folder))
        {
            return source;
        }

        var matches = Directory.GetFiles(folder, Path.GetFileName(source));
        return matches.Length > 1
            ? throw new CliException($"{source} matches several files. Pass one of them: {string.Join(", ", matches.Select(Path.GetFileName))}")
            : matches.FirstOrDefault() ?? source;
    }

    /// <summary>Splits the name like dotnet new, which takes the newest package if there's no version, or one with a *.</summary>
    private static bool NamesOneVersion(string package) =>
        package.Split(["::", "@"], StringSplitOptions.RemoveEmptyEntries) is [_, var version, ..] && !version.Contains('*');

    public static TemplateRunner ForCurrentVersion(string? explicitSource, CancellationToken cancellationToken)
    {
        var source = explicitSource ?? Bundled.TemplatePackage()
            ?? throw new CliException("This build has no bundled template. Pass --template-source <path to .nupkg>.");
        return new TemplateRunner(source, cancellationToken);
    }

    public async Task GenerateAsync(string name, string outputDirectory, IEnumerable<string> optionArguments)
    {
        var hive = await GetHiveAsync();
        await ProcessRunner.RunOrThrowAsync(
            "dotnet",
            ["new", "mzuno-app", "-n", name, "-o", outputDirectory, NoUpdateCheck, "--debug:custom-hive", hive, .. optionArguments]);
    }

    /// <summary>What this version of the template offers. Older ones too, so parsing can't require something new.</summary>
    public async Task<TemplateManifest> ReadManifestAsync()
    {
        var hive = await GetHiveAsync();
        using var archive = ZipFile.OpenRead(PackageIn(hive));
        string Read(string name)
        {
            using StreamReader reader = new(archive.Entries.Single(entry => entry.FullName.EndsWith($".template.config/{name}", StringComparison.Ordinal)).Open());
            return reader.ReadToEnd();
        }

        return TemplateManifest.Parse(Read("template.json"), Read("dotnetcli.host.json"), Read("wizard.json"));
    }

    public async Task RunRawAsync(IEnumerable<string> newArguments)
    {
        var hive = await GetHiveAsync();
        await ProcessRunner.RunOrThrowAsync("dotnet", [.. newArguments, NoUpdateCheck, "--debug:custom-hive", hive]);
    }

    private static string HiveRoot() =>
        Environment.GetEnvironmentVariable(HiveRootVariable) is { Length: > 0 } root
            ? root
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mzuno-app", "hives");

    /// <summary>dotnet new keeps the package it installed in the hive.</summary>
    private static string PackageIn(string hive) => Directory.GetFiles(Path.Combine(hive, "packages"), "*.nupkg").Single();

    /// <summary>Not only the version, because a local feed can get a new package with an old number.</summary>
    private static bool HaveSamePackage(string hive, string other) =>
        File.ReadAllBytes(PackageIn(hive)).AsSpan().SequenceEqual(File.ReadAllBytes(PackageIn(other)));

    /// <summary>Something else may have deleted or damaged the package since it was installed.</summary>
    private static bool HasReadablePackage(string hive)
    {
        try
        {
            using var package = ZipFile.OpenRead(PackageIn(hive));
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The one the feed confirmed last comes first. A package name without a version has one for every version it ever got.</summary>
    private List<string> InstalledHives() => Directory.Exists(HiveRoot())
        ? [.. Directory.EnumerateDirectories(HiveRoot(), $"{_key}-*")
            .Where(folder => File.Exists(Path.Combine(folder, Marker)) && HasReadablePackage(folder))
            .OrderByDescending(folder => File.GetLastWriteTimeUtc(Path.Combine(folder, Marker)))]
        : [];

    private async Task<string> GetHiveAsync() => _hive ??= await FindHiveAsync();

    /// <summary>
    /// Every installation gets a folder of its own, and other runs only use it once its marker is there. So runs can start at the
    /// same time, and one that was ended halfway breaks nothing. Moving a finished hive into place wouldn't work, because
    /// dotnet new writes absolute paths into it.
    /// </summary>
    private async Task<string> FindHiveAsync()
    {
        var installed = InstalledHives();
        if (installed.Count > 0 && !_takesNewest)
        {
            return installed[0];
        }

        if (_takesNewest)
        {
            // It can take minutes on a network that swallows requests.
            Console.WriteLine($"Looking for the newest {_source}");
        }

        var hive = Path.Combine(HiveRoot(), $"{_key}-{Guid.NewGuid().ToString("N")[..8]}");
        var result = await ProcessRunner.RunAsync("dotnet", ["new", "install", _source, "--force", "--debug:custom-hive", hive]);
        if (_cancellationToken.IsCancellationRequested)
        {
            // Ctrl+C ends dotnet new too, and that isn't a feed that can't be reached.
            TemplatePatcher.TryDelete(hive);
            throw new CliException("Stopped.");
        }

        if (!result.Succeeded)
        {
            TemplatePatcher.TryDelete(hive);
            if (installed.Count > 0)
            {
                Warning =
                    $"Couldn't get the newest {_source}, so this uses {Path.GetFileNameWithoutExtension(PackageIn(installed[0]))} " +
                    $"from an earlier run.\n{result.Output}";
                Console.WriteLine(Warning);
                return installed[0];
            }

            throw new CliException(
                $"Could not install the template from {_source} into {hive}. If that version was never published, " +
                $"pass its package with --from-source <path to .nupkg>.\n{result.Output}");
        }

        // Asked again, because another run may have installed the same one by now.
        if (_takesNewest && InstalledHives().FirstOrDefault(other => HaveSamePackage(hive, other)) is { } same)
        {
            TemplatePatcher.TryDelete(hive);
            File.SetLastWriteTimeUtc(Path.Combine(same, Marker), DateTime.UtcNow);
            return same;
        }

        await File.WriteAllTextAsync(Path.Combine(hive, Marker), _source);
        return hive;
    }
}
