using System.Diagnostics;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

/// <summary>
/// Runs <c>smoke_windows.ps1</c> against a pretend <c>winapp</c>, one broken app at a time. A smoke test that can't fail
/// is worth nothing, and the real one only runs after a merge.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SmokeWindowsScriptTests
{
    // The app is a ping that runs for a minute, and `winapp ui` answers from the variables.
    private const string _pretendApp = """
        param([string] $Scenario, [string] $Script, [string] $Folder, [string] $Options)

        $env:LOCALAPPDATA = $Folder
        $global:scenario = $Scenario
        $global:calls = Join-Path $Folder 'calls.txt'
        $global:saved = $global:shown = 'System default'
        $global:searches = 0

        function global:Write-AppLog([datetime] $Time, [string] $Line) {
            Add-Content "$env:LOCALAPPDATA/Packages/Pretend_1/LocalState/Logs/app.log" "$($Time.ToString('yyyy-MM-dd HH:mm:ss.fff zzz')) $Line"
        }

        # The ping has no window to close and can't choose its exit code, so this does both for it.
        function global:Get-Process {
            Microsoft.PowerShell.Management\Get-Process @args | Add-Member -Force -PassThru ScriptMethod CloseMainWindow {
                if ($global:scenario -eq 'HangsWhileClosing') { return $true }
                if ($global:scenario -eq 'NoWindowToClose') { return $false }
                if ($global:scenario -eq 'LogsAnErrorWhileClosing') { Write-AppLog (Get-Date) '[ERR] Pretend.App: Saving failed' }
                $this | Add-Member -Force NoteProperty ExitCode ($global:scenario -like '*Crash*Closing' ? 0xC000027B : 0)
                # This one ends a while after the script has asked for its windows.
                if ($global:scenario -eq 'SlowCrashWhileClosing') { $global:crashed = $true; return $true }
                Stop-Process -InputObject $this -Force
                $global:scenario -ne 'CrashesBeforeClosing'
            }
        }

        function global:winapp {
            $global:LASTEXITCODE = 0
            Add-Content $global:calls "$args"
            switch -Wildcard ("$args") {
                'run *' {
                    $global:process = Start-Process ping.exe -ArgumentList '-n', '60', '127.0.0.1' -WindowStyle Hidden -PassThru
                    $global:shown = $global:saved
                    $global:selected = $false
                    $global:broken = "$args" -like '*smoke-broken*'
                    if ($global:scenario -eq 'LogsAnError') { Write-AppLog (Get-Date) '[ERR] Pretend.MainPage: Reading the notes failed' }
                    if ($global:scenario -eq 'LoggedAnErrorYesterday') { Write-AppLog (Get-Date).AddDays(-1) '[ERR] Pretend.MainPage: Old' }
                    return @{ AUMID = 'Pretend_1!App'; ProcessId = $global:process.Id } | ConvertTo-Json
                }
                'ui invoke SettingsItem *' {
                    if ($global:scenario -eq 'CrashInSettings') { Stop-Process -InputObject $global:process -Force }
                    # UI Automation takes the exception, so the app carries on. The item stays selected, so a click does nothing.
                    $global:selected = $true
                    if ($global:scenario -eq 'SettingsThrow') { $global:LASTEXITCODE = 1 }
                }
                'ui click SettingsItem *' {
                    if ($global:selected) { return }
                    $global:crashed = $true
                    Write-AppLog (Get-Date) '[FTL] Pretend.App: Cannot find a Resource with the Name/Key Nope'
                    Stop-Process -InputObject $global:process -Force
                }
                # The real one finds no app window this way, only a left NavigationView's pane, which calls itself a window.
                'ui wait-for --type Window *' { $global:LASTEXITCODE = 1 }
                'ui inspect *' {
                    if ($global:scenario -eq 'CrashAtStart') {
                        Stop-Process -InputObject $global:process -Force
                        return '{ "windows": [] }'
                    }
                    if ($global:scenario -eq 'StartupFails' -or ($global:broken -and $global:scenario -ne 'NoMessage')) {
                        # Somebody closes the message.
                        $null = Start-ThreadJob { Start-Sleep 3; Stop-Process -Id $args[0] -Force } -ArgumentList $global:process.Id
                        return '{ "windows": [ { "elements": [ { "className": "#32770", "children": [
                            { "type": "Button", "name": "OK" }, { "type": "Text", "name": "Pretend couldn\u0027t start.\r\n\r\nDisk full" } ] } ] } ] }'
                    }
                    # A crashed app has no window, but stays around while Windows writes the crash report.
                    if ($global:crashed -or ($global:scenario -like '*CrashInSettings' -and (Select-String 'ui invoke SettingsItem' $global:calls -Quiet))) {
                        if ($global:scenario -like 'Slow*') {
                            $null = Start-ThreadJob { Start-Sleep 3; Stop-Process -Id $args[0] -Force } -ArgumentList $global:process.Id
                        }
                        return '{ "windows": [] }'
                    }
                    return '{ "windows": [ {} ] }'
                }
                'ui wait-for ThemeComboBox *' {
                    if ($global:scenario -eq 'NoThemeBox') { $global:LASTEXITCODE = 1 }
                    # By now the script has read the log once since it opened Settings.
                    if ($global:scenario -eq 'LogsAnErrorLater') { Write-AppLog (Get-Date) '[ERR] Pretend.SettingsPage: Loading the prices failed' }
                    return '{ "element": { "selector": "box" } }'
                }
                'ui search *' {
                    # The drop-down opens a moment later, and winapp fails when it finds nothing.
                    $global:searches++
                    if ($global:searches -lt 3 -or $global:scenario -eq 'NoChoices') { $global:LASTEXITCODE = 1; return '{ "matches": [] }' }
                    return '{ "matches": [ { "name": "System default", "selector": "default" }, { "name": "Dark", "selector": "dark" } ] }'
                }
                'ui invoke dark *' {
                    if ($global:scenario -eq 'ThemeLogsAnError') { Write-AppLog (Get-Date) '[ERR] Pretend.SettingsPage: Saving the theme failed' }
                    if ($global:scenario -eq 'ThemeThrows') { $global:LASTEXITCODE = 1; return }
                    if ($global:scenario -ne 'ThemeIgnored') { $global:shown = 'Dark' }
                    if ($global:scenario -ne 'ThemeNotSaved') { $global:saved = $global:shown }
                }
                'ui wait-for box --value *' {
                    if ($args[4] -ne $global:shown) { $global:LASTEXITCODE = 1 }
                }
                'ui get-value *' { return @{ text = $global:shown } | ConvertTo-Json }
            }
            '{}'
        }

        Invoke-Expression "& '$Script' -Layout '$Folder' -Manifest '$Folder/AppxManifest.xml' -Output '$Folder/out' $Options"
        exit $LASTEXITCODE
        """;

    private string _folder = "";

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Directory.CreateTempSubdirectory("smoke").FullName;
        File.WriteAllText(Path.Combine(_folder, "pretend.ps1"), _pretendApp);
        File.WriteAllText(
            Path.Combine(_folder, "AppxManifest.xml"),
            """<Package><Dependencies /><Applications><Application Executable="Pretend.exe" /></Applications></Package>""");
        File.WriteAllText(Path.Combine(_folder, "Uno.Extensions.Hosting.WinUI.dll"), "");
        var logs = Directory.CreateDirectory(Path.Combine(_folder, "Packages", "Pretend_1", "LocalState", "Logs")).FullName;
        File.WriteAllText(Path.Combine(logs, "app.log"), "");
    }

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Healthy_Passes()
    {
        var (exitCode, output) = Run("Healthy");

        exitCode.Should().Be(0, output);
        output.Should().NotContain("::warning");
        Calls().Count(call => call.StartsWith("run ", StringComparison.Ordinal)).Should().Be(3, "the theme has to survive a restart, and then a start has to fail");
    }

    [TestMethod]
    [DataRow("CrashAtStart", "Start the app: the app exited with code 0x")]
    [DataRow("StartupFails", "Start the app: the app shows a message: Pretend couldn't start. Disk full")]
    [DataRow("CrashInSettings", "Open Settings: the app exited with code 0x")]
    [DataRow("SlowCrashInSettings", "Open Settings: the app exited with code 0x")]
    [DataRow("SettingsThrow", "Open Settings: the app exited with code 0xFFFFFFFF: ")]
    [DataRow("LogsAnError", "Start the app: the app logged an error: ")]
    [DataRow("NoChoices", "Change the theme: 'ThemeComboBox' opened, but its choices can't be found")]
    [DataRow("ThemeThrows", "Change the theme: picking 'Dark' failed")]
    [DataRow("ThemeIgnored", "Change the theme: picked 'Dark', but the setting shows 'System default'")]
    [DataRow("ThemeLogsAnError", "Change the theme: the app logged an error: ")]
    [DataRow("LogsAnErrorLater", "Change the theme: the app logged an error: ")]
    [DataRow("LogsAnErrorWhileClosing", "Restart the app: the app logged an error: ")]
    [DataRow("CrashesWhileClosing", "Restart the app: the app exited with code 0xC000027B")]
    [DataRow("ThemeNotSaved", "Check that the theme was kept: picked 'Dark' before the restart, but it wasn't kept: the setting shows 'System default'")]
    [DataRow("NoMessage", "Break the start: the app shows no message, or starts without Uno.Extensions.Hosting.WinUI.dll")]
    public void BrokenApp_FailsAndNamesTheStep(string scenario, string message)
    {
        var (exitCode, output) = Run(scenario);

        exitCode.Should().Be(1, output);
        output.Should().Contain($"::error title=Smoke test::{message}");
    }

    [TestMethod]
    public void NoThemeBox_SaysWhatToChange()
    {
        var (exitCode, output) = Run("NoThemeBox");

        exitCode.Should().Be(1, output);
        output.Should().Contain("ThemeComboBox").And.Contain("-ThemeBox").And.Contain("_build-windows.yml");
    }

    [TestMethod]
    public void NoThemeBox_ThemeSkipped_Passes()
    {
        var (exitCode, output) = Run("NoThemeBox", "-ThemeBox ''");

        exitCode.Should().Be(0, output);
    }

    [TestMethod]
    public void StartOnly_StopsOnceSettingsAreOpen()
    {
        var (exitCode, output) = Run("Healthy", "-StartOnly");

        exitCode.Should().Be(0, output);
        Calls().Should().ContainSingle(call => call.StartsWith("run ", StringComparison.Ordinal), "nothing restarts the app");
        Calls().Should().Contain(call => call.StartsWith("ui wait-for ThemeComboBox ", StringComparison.Ordinal), "Settings have to be there");
        Calls().Should().NotContain(call => call.StartsWith("ui invoke dark ", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("LogsAnErrorLater", "Open Settings: the app logged an error: ", "Loading the prices failed")]
    [DataRow("LogsAnErrorWhileClosing", "Close the app: the app logged an error: ", "Saving failed")]
    public void StartOnly_ErrorAfterSettingsOpened_Fails(string scenario, string message, string logged)
    {
        var (exitCode, output) = Run(scenario, "-StartOnly");

        exitCode.Should().Be(1, output);
        output.Should().MatchRegex($"::error title=Smoke test::{message}.*{logged}");
        File.ReadAllText(Path.Combine(_folder, "out", "app.log")).Should().Contain(logged, "the artifact has the log");
    }

    [TestMethod]
    [DataRow("CrashesWhileClosing")]
    [DataRow("SlowCrashWhileClosing")]
    [DataRow("CrashesBeforeClosing")]
    public void StartOnly_CrashesWhileClosing_Fails(string scenario)
    {
        var (exitCode, output) = Run(scenario, "-StartOnly");

        exitCode.Should().Be(1, output);
        output.Should().Contain("::error title=Smoke test::Close the app: the app exited with code 0xC000027B");
    }

    [TestMethod]
    [DataRow("HangsWhileClosing", "the app was still running after it was asked to close, so it was ended by force")]
    [DataRow("NoWindowToClose", "the app had no window that could be closed, so it was ended by force")]
    public void StartOnly_DoesNotClose_PassesWithAWarning(string scenario, string message)
    {
        var (exitCode, output) = Run(scenario, "-StartOnly");

        exitCode.Should().Be(0, output);
        output.Should().Contain($"::warning title=Smoke test::Close the app: {message}");
    }

    [TestMethod]
    public void StartOnly_NoThemeBox_FailsAndNamesItsWorkflow()
    {
        var (exitCode, output) = Run("NoThemeBox", "-StartOnly");

        exitCode.Should().Be(1, output);
        output.Should().Contain("Open Settings: nothing with the AutomationId 'ThemeComboBox'").And.Contain("workflows/ci.yml");
    }

    [TestMethod]
    [DataRow("LogsAnError", "-StartOnly -IgnoreErrors 'Reading the \\w+ failed'")]
    [DataRow("LoggedAnErrorYesterday", "-StartOnly")]
    public void LoggedErrorThatDoesNotCount_Passes(string scenario, string options)
    {
        var (exitCode, output) = Run(scenario, options);

        exitCode.Should().Be(0, output);
    }

    [TestMethod]
    public void AppArguments_ReachTheApp()
    {
        Run("Healthy", "-StartOnly -AppArguments '--shell=TopShell'");

        Calls().Should().Contain(call => call.StartsWith("run ", StringComparison.Ordinal) && call.EndsWith(" --shell=TopShell", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Failure_PrintsTheEndOfTheLog()
    {
        var (_, output) = Run("SettingsThrow", "-StartOnly");

        output.Should().MatchRegex("::error .*Cannot find a Resource with the Name/Key Nope", "the reason belongs into the error too");
        output[output.IndexOf("The end of the app's app.log:", StringComparison.Ordinal)..].Should().Contain("Cannot find a Resource with the Name/Key Nope");
    }

    [TestMethod]
    public void Failure_KeepsTheLogAndRemovesTheApp()
    {
        Run("NoThemeBox");

        File.Exists(Path.Combine(_folder, "out", "app.log")).Should().BeTrue();
        File.Exists(Path.Combine(_folder, "out", "failure-elements.txt")).Should().BeTrue();
        Calls().Should().Contain(call => call.StartsWith("ui screenshot ", StringComparison.Ordinal));
        Calls()[^1].Should().StartWith("unregister ");
    }

    private static string ScriptPath => Path.Combine(WizardTestData.RepoRoot, ".github", "scripts", "smoke_windows.ps1");

    private string[] Calls() => File.ReadAllLines(Path.Combine(_folder, "calls.txt"));

    /// <param name="options">More parameters for the script, written as in PowerShell.</param>
    private (int ExitCode, string Output) Run(string scenario, string options = "")
    {
        ProcessStartInfo info = new("pwsh") { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var argument in new[]
        {
            "-NoProfile", "-File", Path.Combine(_folder, "pretend.ps1"),
            "-Scenario", scenario, "-Script", ScriptPath, "-Folder", _folder, "-Options", options,
        })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
