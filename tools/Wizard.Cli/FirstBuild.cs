using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace MZikmund.UnoApp.Cli;

/// <summary>The command that builds a new app for the first time, ready to run as it is.</summary>
internal static class FirstBuild
{
    // What needs the least besides the .NET SDK comes first. A platform the computer can't build isn't in its list.
    private static readonly string[] _onWindows = ["desktop", "windows", "browserwasm", "android"];
    private static readonly string[] _onMac = ["desktop", "browserwasm", "ios", "android", "tvos"];
    private static readonly string[] _onLinux = ["desktop", "browserwasm", "android"];

    /// <returns><see langword="null"/> when this computer can't build any platform the app has.</returns>
    public static string? CommandFor(string directory, string name)
    {
        var project = Path.Combine(directory, "src", name, $"{name}.csproj");
        if (!File.Exists(project))
        {
            return null;
        }

        var computer = OperatingSystem.IsWindows() ? OSPlatform.Windows : OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
        return PickFramework(XDocument.Load(project), computer) is { } framework
            ? $"dotnet build \"{project}\" -f {framework}"
            : null;
    }

    /// <summary>Reads the frameworks from the project, so the command follows along when the template moves to another .NET.</summary>
    public static string? PickFramework(XDocument project, OSPlatform computer)
    {
        var frameworks = project.Descendants("TargetFrameworks")
            .SelectMany(element => element.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToList();
        var platforms = computer == OSPlatform.Windows ? _onWindows : computer == OSPlatform.OSX ? _onMac : _onLinux;

        // The Windows one has a version behind it: net11.0-windows10.0.26100.
        return platforms
            .Select(platform => frameworks.FirstOrDefault(framework => framework.Contains($"-{platform}", StringComparison.Ordinal)))
            .FirstOrDefault(framework => framework is not null);
    }
}
