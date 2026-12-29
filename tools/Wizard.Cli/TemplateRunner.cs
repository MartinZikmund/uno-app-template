using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using MZikmund.UnoApp.Wizard;

namespace MZikmund.UnoApp.Cli;

/// <summary>
/// Runs <c>dotnet new</c> against one template version in a private hive, so nothing changes in the user's own
/// template list and two versions can coexist, which <c>upgrade --patch</c> depends on.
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

    private readonly string _source;
    private readonly string _key;

    public TemplateRunner(string source)
    {
        if (Directory.Exists(source))
        {
            throw new CliException(
                $"{source} is a folder. Only a packed template knows its version and upgrade notes, so pack it and pass the .nupkg: " +
                "dotnet pack tools/TemplatePack/MZikmund.UnoApp.Templates.csproj -o artifacts");
        }

        _source = source;
        var key = File.Exists(source) ? $"{Path.GetFullPath(source)}|{File.GetLastWriteTimeUtc(source):O}" : source;
        _key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
    }

    public static TemplateRunner ForCurrentVersion(string? explicitSource)
    {
        var source = explicitSource ?? Bundled.TemplatePackage()
            ?? throw new CliException("This build has no bundled template. Pass --template-source <path to .nupkg>.");
        return new TemplateRunner(source);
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

        // dotnet new keeps the package it installed in the hive.
        var package = Directory.GetFiles(Path.Combine(hive, "packages"), "*.nupkg").Single();
        using var archive = ZipFile.OpenRead(package);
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

    /// <summary>
    /// Every installation gets a folder of its own, and other runs only use it once its marker is there. So runs can start at the
    /// same time, and one that was ended halfway breaks nothing. Moving a finished hive into place wouldn't work, because
    /// dotnet new writes absolute paths into it.
    /// </summary>
    private async Task<string> GetHiveAsync()
    {
        const string marker = ".installed";
        var root = HiveRoot();
        if (Directory.Exists(root) &&
            Directory.EnumerateDirectories(root, $"{_key}-*").FirstOrDefault(folder => File.Exists(Path.Combine(folder, marker))) is { } installed)
        {
            return installed;
        }

        var hive = Path.Combine(root, $"{_key}-{Guid.NewGuid().ToString("N")[..8]}");
        var result = await ProcessRunner.RunAsync("dotnet", ["new", "install", _source, "--force", "--debug:custom-hive", hive]);
        if (!result.Succeeded)
        {
            TemplatePatcher.TryDelete(hive);
            throw new CliException(
                $"Could not install the template from {_source} into {hive}. If that version was never published, " +
                $"pass its package with --from-source <path to .nupkg>.\n{result.Output}");
        }

        await File.WriteAllTextAsync(Path.Combine(hive, marker), _source);
        return hive;
    }
}
