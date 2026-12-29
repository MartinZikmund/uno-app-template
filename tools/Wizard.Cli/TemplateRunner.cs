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
    private readonly string _hive;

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
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
        _hive = Path.Combine(HiveRoot(), hash);
    }

    public static TemplateRunner ForCurrentVersion(string? explicitSource)
    {
        var source = explicitSource ?? Bundled.TemplatePackage()
            ?? throw new CliException("This build has no bundled template. Pass --template-source <path to .nupkg>.");
        return new TemplateRunner(source);
    }

    public async Task GenerateAsync(string name, string outputDirectory, IEnumerable<string> optionArguments)
    {
        await EnsureInstalledAsync();
        await ProcessRunner.RunOrThrowAsync(
            "dotnet",
            ["new", "mzuno-app", "-n", name, "-o", outputDirectory, NoUpdateCheck, "--debug:custom-hive", _hive, .. optionArguments]);
    }

    /// <summary>What this version of the template offers. Older ones too, so parsing can't require something new.</summary>
    public async Task<TemplateManifest> ReadManifestAsync()
    {
        await EnsureInstalledAsync();

        // dotnet new keeps the package it installed in the hive.
        var package = Directory.GetFiles(Path.Combine(_hive, "packages"), "*.nupkg").Single();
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
        await EnsureInstalledAsync();
        await ProcessRunner.RunOrThrowAsync("dotnet", [.. newArguments, NoUpdateCheck, "--debug:custom-hive", _hive]);
    }

    private static string HiveRoot() =>
        Environment.GetEnvironmentVariable(HiveRootVariable) is { Length: > 0 } root
            ? root
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mzuno-app", "hives");

    private async Task EnsureInstalledAsync()
    {
        var marker = Path.Combine(_hive, ".installed");
        if (File.Exists(marker))
        {
            return;
        }

        Directory.CreateDirectory(_hive);

        // Two installations at once would list the template twice, and dotnet new fails on that from then on.
        await using var turn = await WaitForTurnAsync(Path.Combine(_hive, ".installing"));
        if (File.Exists(marker))
        {
            return;
        }

        var result = await ProcessRunner.RunAsync("dotnet", ["new", "install", _source, "--force", "--debug:custom-hive", _hive]);
        if (!result.Succeeded)
        {
            throw new CliException(
                $"Could not install the template from {_source}. If that version was never published, " +
                $"pass its package with --from-source <path to .nupkg>.\n{result.Output}");
        }

        await File.WriteAllTextAsync(marker, _source);
    }

    /// <summary>Only one process at a time can have the file open like this, and it closes even when the process gets killed.</summary>
    private static async Task<FileStream> WaitForTurnAsync(string file)
    {
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (true)
        {
            try
            {
                return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(100);
            }
        }
    }
}
