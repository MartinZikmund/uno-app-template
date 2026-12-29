using System.Diagnostics;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

/// <summary>Runs the command from docs/app-icon.md that renders the Mac icon.</summary>
[TestClass]
[OSCondition(ConditionMode.Exclude, OperatingSystems.Linux)] // Its Svg.Skia package has nothing to draw with there.
public class MacIconCommandTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("mac-icon").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void App_InARepositoryWithCentralPackageManagement_RendersEverySize()
    {
        Write("Directory.Packages.props", "<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></Project>");
        Write("app/build/macos/export-icon.cs", File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "build", "macos", "export-icon.cs")));
        Write("app/icon.svg", """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><circle cx="5" cy="5" r="4"/></svg>""");

        var (exitCode, output) = Run("build/macos/export-icon.cs", "--", "AppIcon", "#FFFFFF", "icon.svg", "0.65");

        exitCode.Should().Be(0, output);
        Directory.GetFiles(Path.Combine(_folder, "app", "AppIcon")).Select(Path.GetFileName).Should().BeEquivalentTo(
            from points in new[] { 16, 32, 128, 256, 512 }
            from scale in new[] { 1, 2 }
            select $"icon{points}x{points}@{scale}x.png");
    }

    private (int ExitCode, string Output) Run(params string[] arguments)
    {
        ProcessStartInfo startInfo = new("dotnet", ["run", "--artifacts-path", Path.Combine(_folder, "artifacts"), .. arguments])
        {
            WorkingDirectory = Path.Combine(_folder, "app"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(startInfo)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    private void Write(string path, string content)
    {
        var file = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
