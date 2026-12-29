using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace MZikmund.UnoApp.Cli;

/// <summary>What builds a new app for the first time, ready to run as it is.</summary>
/// <param name="Commands">Only opens the app's folder when this computer can't build any platform the app has.</param>
/// <param name="Note">What can get in the way of the commands, if anything.</param>
internal sealed record FirstBuild(IReadOnlyList<string> Commands, string? Note)
{
    // What needs the least besides the .NET SDK comes first. A platform the computer can't build isn't in its list.
    private static readonly string[] _onWindows = ["desktop", "windows", "browserwasm", "android"];
    private static readonly string[] _onMac = ["desktop", "browserwasm", "ios", "android", "tvos"];
    private static readonly string[] _onLinux = ["desktop", "browserwasm", "android"];

    // A restore looks at every platform the app has, so these need their workload to build any of them.
    private static readonly string[] _withWorkload = ["android", "ios", "tvos"];

    public static FirstBuild For(string directory, string name)
    {
        var project = Path.Combine(directory, ProjectOf(name));
        var frameworks = File.Exists(project) ? ReadFrameworks(XDocument.Load(project)) : [];
        var computer = OperatingSystem.IsWindows() ? OSPlatform.Windows : OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
        return For(directory, name, frameworks, computer);
    }

    public static FirstBuild For(string directory, string name, IReadOnlyList<string> frameworks, OSPlatform computer)
    {
        // The app's global.json picks the SDK that gets the workloads, but only for commands that run in its folder.
        // A backslash at the end would escape the quote in Bash.
        var open = $"cd \"{Path.TrimEndingDirectorySeparator(directory)}\"";

        var platforms = computer == OSPlatform.Windows ? _onWindows : computer == OSPlatform.OSX ? _onMac : _onLinux;
        var framework = platforms.Select(platform => Find(frameworks, platform)).FirstOrDefault(found => found is not null);
        if (framework is null)
        {
            return new([open], null);
        }

        List<string> workloads = [];
        if (_withWorkload.Any(platform => Find(frameworks, platform) is not null))
        {
            workloads.Add($"dotnet workload restore src/{name}.slnx");
        }

        // Only the build for the web asks for this one, so a restore leaves it out.
        if (framework.EndsWith("-browserwasm", StringComparison.Ordinal))
        {
            workloads.Add("dotnet workload install wasm-tools");
        }

        var note = computer == OSPlatform.Windows
            ? "Windows may ask for administrator rights to install the workloads."
            : "If .NET is installed for all users, put sudo in front of dotnet workload.";
        return new([open, .. workloads, $"dotnet build {ProjectOf(name)} -f {framework}"], workloads.Count > 0 ? note : null);
    }

    /// <summary>The project has them, so the commands follow along when the template moves to another .NET.</summary>
    public static IReadOnlyList<string> ReadFrameworks(XDocument project) =>
        [.. project.Descendants("TargetFrameworks")
            .SelectMany(element => element.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))];

    private static string ProjectOf(string name) => $"src/{name}/{name}.csproj";

    // The Windows one has a version behind it: net11.0-windows10.0.26100.
    private static string? Find(IReadOnlyList<string> frameworks, string platform) =>
        frameworks.FirstOrDefault(framework => framework.Contains($"-{platform}", StringComparison.Ordinal));
}
