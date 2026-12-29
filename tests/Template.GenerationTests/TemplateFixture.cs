using System.Diagnostics;
using System.Text;
using MZikmund.UnoApp.Cli;

namespace Template.GenerationTests;

[TestClass]
public static class TemplateFixture
{
    /// <summary>Tests that run side by side share the hive. Looking for updates would write to it.</summary>
    public const string NoUpdateCheck = "--no-update-check";

    public static string RepoRoot { get; } = FindRepoRoot();

    public static string WorkRoot { get; private set; } = "";

    public static string PackagePath { get; private set; } = "";

    public static string Hive => Path.Combine(WorkRoot, "hive");

    [AssemblyInitialize]
    public static void PackAndInstall(TestContext context)
    {
        // A short path: generated apps get long once Uno's obj folders are involved.
        WorkRoot = Path.Combine(Path.GetTempPath(), "mzu" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(WorkRoot);

        var packageDir = Path.Combine(WorkRoot, "pkg");
        var log = Run("dotnet", ["pack", Path.Combine(RepoRoot, "tools", "TemplatePack", "MZikmund.UnoApp.Templates.csproj"), "-o", packageDir, "-c", "Release"], RepoRoot);

        // Such as a new file that git doesn't track yet, which every generated app is then missing.
        foreach (var warning in log.Split('\n').Where(line => line.Contains(": warning ")))
        {
            context.DisplayMessage(MessageLevel.Warning, warning.Trim());
        }

        PackagePath = Directory.GetFiles(packageDir, "*.nupkg").Single();
        Run("dotnet", ["new", "install", PackagePath, "--debug:custom-hive", Hive], WorkRoot);
    }

    [AssemblyCleanup]
    public static void Cleanup() => Delete(WorkRoot);

    public static void Delete(string folder)
    {
        try
        {
            // Git's objects are read-only, and a plain delete leaves those behind on Windows.
            TemplatePatcher.ForceDelete(folder);
        }
        catch (IOException)
        {
            // Build servers can hold files for a moment. It's only a temp folder.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Deletes the bin and obj folders of every generated app. Each takes about a gigabyte.</summary>
    public static void DeleteBuildOutput(string root)
    {
        var output = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
            .Where(d => Path.GetFileName(d) is "bin" or "obj")
            .ToList();
        foreach (var directory in output.Where(Directory.Exists))
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A build server can hold a file for a moment. The rest of the folder is gone.
            }
        }
    }

    public static GeneratedApp Generate(string scenario, string name, params string[] options)
    {
        var output = Path.Combine(WorkRoot, scenario);
        Run("dotnet", ["new", "mzuno-app", "-n", name, "-o", output, NoUpdateCheck, "--debug:custom-hive", Hive, .. options], WorkRoot);
        return new GeneratedApp(output, name);
    }

    public static string Run(string fileName, IEnumerable<string> arguments, string workingDirectory, IReadOnlyDictionary<string, string>? environment = null, bool ownConsole = false)
    {
        ProcessStartInfo info = new(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = ownConsole,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment[TemplateRunner.HiveRootVariable] = Path.Combine(WorkRoot, "hives");
        info.Environment["GIT_AUTHOR_NAME"] = "Test";
        info.Environment["GIT_AUTHOR_EMAIL"] = "test@example.com";
        info.Environment["GIT_COMMITTER_NAME"] = "Test";
        info.Environment["GIT_COMMITTER_EMAIL"] = "test@example.com";
        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
        {
            info.Environment[key] = value;
        }


        using var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {fileName}.");
        StringBuilder log = new();
        process.OutputDataReceived += (_, e) => { lock (log) { log.AppendLine(e.Data); } };
        process.ErrorDataReceived += (_, e) => { lock (log) { log.AppendLine(e.Data); } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{fileName} {string.Join(' ', arguments)} exited with {process.ExitCode}:\n{Tail(log.ToString())}");
        }

        return log.ToString();
    }

    private static string Tail(string text) => text.Length <= 6000 ? text : text[^6000..];

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".template.config", "template.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Template root not found.");
    }
}

public sealed record GeneratedApp(string Root, string Name)
{
    public string Path(string relative) => System.IO.Path.Combine(Root, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));

    public bool Exists(string relative) => File.Exists(Path(relative)) || Directory.Exists(Path(relative));

    public string Read(string relative) => File.ReadAllText(Path(relative));

    public IEnumerable<string> AllFiles() =>
        Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
            .Select(f => System.IO.Path.GetRelativePath(Root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/bin/") && !f.Contains("/obj/") && !f.StartsWith(".git/"));

    public IEnumerable<string> TextFiles() =>
        AllFiles().Where(f => System.IO.Path.GetExtension(f) is not (".png" or ".ico" or ".ttf" or ".svg" or ".jpg"));
}
