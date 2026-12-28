using System.Diagnostics;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.LocalCheck;

/// <summary>
/// Runs <c>build/check.ps1</c> against a pretend <c>dotnet</c>, one broken step at a time. The generation tests run it
/// against a real app.
/// </summary>
[TestClass]
public class CheckScriptTests
{
    private const string MissingWorkload = "x.targets(38,5): error NETSDK1147: To build this project, the following workloads must be installed: tvos";

    // Calls that match Broken fail with Message.
    private const string _pretendDotnet = """
        param([string] $Platforms, [string] $Broken, [string] $Message, [switch] $Full, [switch] $Fix)

        $global:pretend = @{ Platforms = $Platforms; Broken = $Broken; Message = $Message; Calls = "$PSScriptRoot/calls.txt" }
        function global:dotnet {
            Add-Content $global:pretend.Calls "$args"
            $global:LASTEXITCODE = 0
            if ("$args" -like 'msbuild *Windows.Tests*') {
                return '{ "Properties": { "TargetFramework": "", "TargetFrameworks": "net11.0;net11.0-windows10.0.26100" } }'
            }
            if ("$args" -like 'msbuild *tests*') { return '{ "Properties": { "TargetFramework": "net11.0", "TargetFrameworks": "" } }' }
            if ("$args" -like 'msbuild *') {
                return @{ Properties = @{ TargetFramework = ''; TargetFrameworks = $global:pretend.Platforms } } | ConvertTo-Json
            }
            if ($global:pretend.Broken -and "$args" -match $global:pretend.Broken) {
                $global:LASTEXITCODE = 1
                if ($global:pretend.Message) { return $global:pretend.Message }
            }
            elseif ("$args" -like 'xstyler *') { Get-ChildItem -Recurse -Filter *.xaml | Set-Content -Value '<Styled />' }
        }

        & "$PSScriptRoot/build/check.ps1" -Full:$Full -Fix:$Fix
        exit $LASTEXITCODE
        """;

    private string _app = "";

    [TestInitialize]
    public void CreateApp()
    {
        _app = Directory.CreateTempSubdirectory("check").FullName;
        Write("pretend.ps1", _pretendDotnet);
        Write("Settings.XamlStyler", "{}");
        Write("src/AppTemplate/Views/MainView.xaml", "<Page />");
        Write("src/AppTemplate/obj/Debug/Views/MainView.xaml", "<Page />");
        Write("src/AppTemplate/bin/Debug/Themes/Generic.xaml", "<Page />");
        Write("tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj", "<Project />");
        foreach (var script in new[] { "check.ps1", "format-xaml.ps1" })
        {
            Write($"build/{script}", File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "build", script)));
        }
    }

    [TestCleanup]
    public void DeleteApp() => Directory.Delete(_app, recursive: true);

    [TestMethod]
    public void Quick_AllPass_SaysWhatItLeftOut()
    {
        var (exitCode, output) = Run("net11.0-android;net11.0-desktop");

        exitCode.Should().Be(0, output);
        output.Should().Contain("All quick checks passed").And.Contain("Only built with -Full: net11.0-android");
        Calls().Should().Contain(call => call.StartsWith("test") && call.EndsWith("AppTemplate.Core.Tests.csproj -f net11.0 --no-restore"))
            .And.Contain("build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop --no-restore");
        Calls().Where(call => call.StartsWith("restore")).Should().HaveCount(2, "the solution doesn't have every test project")
            .And.OnlyContain(call => call.Contains(".csproj ") && call.EndsWith("EnableWindowsTargeting=true"), "Windows platforms can be restored anywhere");
    }

    [TestMethod]
    public void Quick_NeitherWindowsNorDesktop_BuildsTheFirstPlatform()
    {
        var (exitCode, output) = Run("net11.0-android;net11.0-browserwasm");

        exitCode.Should().Be(0, output);
        output.Should().Contain("Build net11.0-android ... ok").And.NotContain("Build net11.0-browserwasm");
    }

    [TestMethod]
    [DataRow("xstyler", "XAML formatting")]
    [DataRow("^test", "Test AppTemplate.Core.Tests")]
    [DataRow("^build .* net11.0-desktop", "Build net11.0-desktop")]
    [DataRow("^build .* net11.0-android", "Build net11.0-android")]
    public void OneStepFails_NamesItAndRunsTheRest(string broken, string name)
    {
        var (exitCode, output) = Run("net11.0-android;net11.0-desktop", broken, "Program.cs(1,1): error CS1002: ; expected", "-Full");

        exitCode.Should().Be(1, output);
        output.Should().MatchRegex($@"{name} \.\.\. FAILED").And.MatchRegex($@"(?m)^FAILED in \d+ s: {name}\r?$").And.Contain("CS1002");
        output.Should().Contain("Build net11.0-desktop ... ").And.Contain("Build net11.0-android ... ");
    }

    [TestMethod]
    public void FailureWithoutOutput_IsReported()
    {
        var (exitCode, output) = Run("net11.0-desktop", "^build");

        exitCode.Should().Be(1, output);
        output.Should().MatchRegex(@"(?m)^FAILED in \d+ s: Build net11.0-desktop\r?$");
    }

    [TestMethod]
    [DataRow("FAIL", "FAIL: A.xaml")]
    [DataRow("Unhandled exception. System.Xml.XmlException: Line 7", "Unhandled exception. System.Xml.XmlException: Line 7: A.xaml")]
    public void BadXaml_NamesTheFile(string result, string expected)
    {
        var (exitCode, output) = Run("net11.0-desktop", "xstyler", $"Checking: B.xaml\r\n  PASS\r\nChecking: A.xaml\r\n  {result}\r\n");

        exitCode.Should().Be(1, output);
        output.Should().Contain(expected).And.NotContain("B.xaml");
    }

    [TestMethod]
    public void ColoredTestOutput_NamesTheFailedTest()
    {
        // The test runner uses colors on CI, even in a file.
        var (exitCode, output) = Run("net11.0-desktop", "^test", "\e[31mfailed\e[m Broken_Fails \e[90m(5ms)\e[m\n  at Broken_Fails()");

        exitCode.Should().Be(1, output);
        output.Should().Contain("    failed Broken_Fails (5ms)").And.NotContain("at Broken_Fails()");
    }

    [TestMethod]
    public void HelperLibraryUnderTests_IsNoFailure()
    {
        Write("tests/TestHelpers/TestHelpers.csproj", "<Project />");

        var (exitCode, output) = Run("net11.0-desktop", "^test .*TestHelpers", "No test projects were found.");

        exitCode.Should().Be(0, output);
        output.Should().Contain("Test TestHelpers ... not a test project").And.Contain("Test AppTemplate.Core.Tests ... ok");
    }

    [TestMethod]
    public void PlatformsOfAnotherSystem_AreSkippedInTestsAndBuilds()
    {
        Write("tests/Windows.Tests/Windows.Tests.csproj", "<Project />");
        var script = File.ReadAllText(Path.Combine(_app, "build/check.ps1"));
        Write("build/check.ps1", script.Replace("$IsWindows", "$false").Replace("$IsLinux", "$true"));

        var (exitCode, output) = Run("net11.0-ios;net11.0-windows10.0.26100;net11.0-desktop", options: "-Full");

        exitCode.Should().Be(2, output);
        output.Should().Contain("Test Windows.Tests net11.0-windows10.0.26100 ... skipped, it needs Windows")
            .And.Contain("Test Windows.Tests net11.0 ... ok")
            .And.Contain("Build net11.0-windows10.0.26100 ... skipped, it needs Windows")
            .And.Contain("Publish trimmed Windows release ... skipped, it needs Windows")
            .And.Contain("Build net11.0-ios ... skipped, it needs a Mac or Windows")
            .And.Contain("Build net11.0-desktop ... ok");
        Calls().Should().NotContain(call => call.Contains("-f net11.0-windows") || call.Contains("-f net11.0-ios"));
    }

    [TestMethod]
    public void MissingWorkload_SkipsOnlyThatPlatform()
    {
        var (exitCode, output) = Run("net11.0-tvos;net11.0-desktop", "^restore|net11.0-tvos", MissingWorkload, "-Full");

        exitCode.Should().Be(2, output);
        output.Should().Contain("Build net11.0-tvos ... skipped").And.Contain("must be installed: tvos").And.Contain("Build net11.0-desktop ... ok");
        output.Should().NotContain("checks passed");
        Calls().Should().Contain("build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop -p:TargetFrameworks=net11.0-desktop");
    }

    [TestMethod]
    public void ProjectThatCannotRestore_ChangesNothingForTheOthers()
    {
        var (exitCode, output) = Run("net11.0-desktop", @"^restore .*Core\.Tests", MissingWorkload);

        exitCode.Should().Be(0, output);
        Calls().Should().Contain(call => call.EndsWith("AppTemplate.Core.Tests.csproj -f net11.0 -p:TargetFrameworks=net11.0"))
            .And.Contain("build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop --no-restore");
    }

    [TestMethod]
    [DataRow("error UNOWA0001: Native WebAssembly assets were detected, but the wasm-tools workload could not be located.")]
    [DataRow("error XA5300: The Android SDK directory could not be found.")]
    [DataRow("error XA5207: Could not find android.jar for API level 37.0.")]
    public void MissingTool_IsSkippedAndNamed(string message)
    {
        var (exitCode, output) = Run("net11.0-android", "^build", $"x.targets(85,5): {message}");

        exitCode.Should().Be(2, output);
        output.Should().Contain(message);
    }

    [TestMethod]
    public void MissingWorkloadNextToAnotherError_Fails()
    {
        var (exitCode, output) = Run("net11.0-tvos", "^build", $"{MissingWorkload}\nProgram.cs(1,1): error CS1002: ; expected");

        exitCode.Should().Be(1, output);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Full_OnWindows_PublishesATrimmedReleaseAndDeletesIt()
    {
        var (exitCode, output) = Run("net11.0-windows10.0.26100;net11.0-desktop", options: "-Full");

        exitCode.Should().Be(0, output);
        Calls().Should().ContainSingle(call => call.StartsWith("publish")).Which.Should().Contain("-c Release").And.Contain("-r win-x64");
    }

    [TestMethod]
    public void Formatting_LeavesOutBinAndObj_AndOnlyFixesWhenAsked()
    {
        Run("net11.0-desktop");
        var check = Calls().Single(call => call.StartsWith("xstyler"));
        File.ReadAllText(Path.Combine(_app, "src/AppTemplate/Views/MainView.xaml")).Should().Be("<Page />", "a check writes nothing back");
        File.Delete(Path.Combine(_app, "calls.txt"));
        Run("net11.0-desktop", options: "-Fix");
        var fix = Calls().Single(call => call.StartsWith("xstyler"));
        File.ReadAllText(Path.Combine(_app, "src/AppTemplate/Views/MainView.xaml")).Should().StartWith("<Styled />");

        check.Replace('\\', '/').Should().EndWith("/Settings.XamlStyler -f ./src/AppTemplate/Views/MainView.xaml --passive");
        fix.Replace('\\', '/').Should().EndWith("/Settings.XamlStyler -f ./src/AppTemplate/Views/MainView.xaml");
    }

    private void Write(string file, string text)
    {
        var path = Path.Combine(_app, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private string[] Calls() => File.ReadAllLines(Path.Combine(_app, "calls.txt"));

    private (int ExitCode, string Output) Run(string platforms, string broken = "", string message = "", params string[] options)
    {
        ProcessStartInfo info = new("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in (string[])["-NoProfile", "-File", Path.Combine(_app, "pretend.ps1"), "-Platforms", platforms, "-Broken", broken, "-Message", message, .. options])
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd() + error.Result;
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
