using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using MZikmund.UnoApp.Cli;
using MZikmund.UnoApp.Wizard;

namespace Template.GenerationTests;

/// <summary>
/// Gives the tool a package name instead of a file. Each test has its own NuGet feed, a folder, and its own hives, because
/// the name is the same everywhere.
/// </summary>
[TestClass]
public class TemplateSourceTests
{
    private const string PackageName = "MZikmund.UnoApp.Templates";
    private const string Warning = "Couldn't get the newest";

    private static readonly string _tool = Path.Combine(AppContext.BaseDirectory, "mzuno-app.dll");

    [TestMethod]
    [DataRow("by-name", PackageName)]
    [DataRow("by-wildcard", $"{PackageName}@0.*")]
    public void New_NewerPackageInTheFeed_TakesTheNewerOne(string scenario, string source)
    {
        Feed feed = new(scenario);
        feed.Publish("0.1.1");
        feed.New("first", source).Version.Should().Be("0.1.1");

        feed.Publish("0.2.0");

        feed.New("second", source).Version.Should().Be("0.2.0");
    }

    [TestMethod]
    public void New_NothingNewInTheFeed_KeepsOneInstallation()
    {
        Feed feed = new("nothing-new");
        feed.Publish("0.1.1");
        feed.New("first", PackageName);

        feed.New("second", PackageName);

        Directory.GetDirectories(feed.Hives).Should().ContainSingle();
    }

    [TestMethod]
    public void New_FeedIsGone_UsesTheInstalledVersionAndSaysSo()
    {
        Feed feed = new("feed-gone");
        feed.Publish("0.1.1");
        feed.New("first", PackageName).Output.Should().NotContain(Warning);
        feed.Remove();

        var (version, output) = feed.New("second", PackageName);

        version.Should().Be("0.1.1");
        output.Should().Contain(Warning).And.Contain($"{PackageName}.0.1.1");
    }

    [TestMethod]
    public void New_VersionGiven_NeedsTheFeedOnlyOnce()
    {
        Feed feed = new("with-version");
        feed.Publish("0.1.1");
        feed.Publish("0.2.0");
        feed.New("first", $"{PackageName}::0.1.1").Version.Should().Be("0.1.1");
        feed.Remove();

        var (version, output) = feed.New("second", $"{PackageName}::0.1.1");

        version.Should().Be("0.1.1");
        output.Should().NotContain(Warning);
    }

    [TestMethod]
    public void New_NewerPackageAndSeveralRunsAtTheSameTime_AllTakeTheNewerOne()
    {
        Feed feed = new("same-time");
        feed.Publish("0.1.1");
        feed.New("first", PackageName);
        feed.Publish("0.2.0");
        var versions = new string[4];

        Parallel.For(0, versions.Length, i => versions[i] = feed.New($"app-{i}", PackageName).Version);

        versions.Should().AllBe("0.2.0");
    }

    [TestMethod]
    public void New_NewestVersionWasWithdrawnBeforeTheFeedIsGone_DoesNotReturnToIt()
    {
        Feed feed = new("withdrawn");
        feed.Publish("0.1.1");
        feed.New("first", PackageName);
        feed.Publish("0.2.0");
        feed.New("second", PackageName).Version.Should().Be("0.2.0");
        feed.Withdraw("0.2.0");
        feed.New("third", PackageName).Version.Should().Be("0.1.1");
        feed.Remove();

        feed.New("fourth", PackageName).Version.Should().Be("0.1.1");
    }

    [TestMethod]
    public void New_OldInstallationsAreDamaged_InstallsAgainAndLeavesThemAlone()
    {
        Feed feed = new("damaged");
        feed.Publish("0.1.1");
        feed.New("first", PackageName);
        File.Delete(InstalledPackage(feed.Hives));
        feed.New("second", PackageName).Version.Should().Be("0.1.1");
        File.WriteAllText(InstalledPackage(feed.Hives), "not a package");

        feed.New("third", PackageName).Version.Should().Be("0.1.1");

        Directory.GetDirectories(feed.Hives).Should().HaveCount(3);

        static string InstalledPackage(string hives) => Directory.GetFiles(hives, "*.nupkg", SearchOption.AllDirectories).Single();
    }

    [TestMethod]
    public void New_WildcardPathWithOneMatch_TakesThatFile()
    {
        Feed feed = new("wildcard-one");
        feed.Publish("0.1.1");

        var (version, output) = feed.New("first", "packages/*.nupkg");

        version.Should().Be("0.1.1");
        output.Should().NotContain("Looking for");
    }

    /// <summary>dotnet new would install them all, and one of them would win.</summary>
    [TestMethod]
    public void Runner_WildcardPathWithSeveralMatches_NamesThem()
    {
        Feed feed = new("wildcard-several");
        feed.Publish("0.1.1");
        feed.Publish("0.2.0");

        var create = () => new TemplateRunner(Path.Combine(feed.Packages, "*.nupkg"));

        create.Should().Throw<CliException>().Which.Message.Should().Contain($"{PackageName}.0.1.1.nupkg").And.Contain($"{PackageName}.0.2.0.nupkg");
    }

    /// <summary>Ctrl+C ends the installation as well. That once counted as a feed that can't be reached, and the tool went on.</summary>
    [TestMethod]
    [DoNotParallelize] // It sets a variable for the whole process.
    public async Task Runner_CancelledWhileInstalling_StopsAndLeavesNothing()
    {
        Feed feed = new("cancelled");
        feed.Publish("0.1.1");
        TemplateRunner runner = new(Path.Combine(feed.Packages, $"{PackageName}.0.1.1.nupkg"), new CancellationToken(canceled: true));
        Environment.SetEnvironmentVariable(TemplateRunner.HiveRootVariable, feed.Hives);
        try
        {
            await runner.Invoking(r => r.ReadManifestAsync()).Should().ThrowAsync<CliException>().WithMessage("Stopped.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(TemplateRunner.HiveRootVariable, null);
        }

        Directory.GetDirectories(feed.Hives).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Wizard_FeedIsBackForTheNextApp_TakesTheNewerOne()
    {
        Feed feed = new("wizard");
        feed.Publish("0.1.1");
        feed.New("first", PackageName);
        feed.Withdraw("0.1.1");
        await using var wizard = await feed.StartWizardAsync(PackageName);

        var (oldVersion, warning) = await wizard.CreateAsync("Contoso");
        feed.Publish("0.2.0");
        var (newVersion, noWarning) = await wizard.CreateAsync("Fabrikam");

        oldVersion.Should().Be("0.1.1");
        newVersion.Should().Be("0.2.0");
        warning.Should().Contain(Warning);
        noWarning.Should().BeNull();
    }

    private static string VersionOf(GeneratedApp app) => Regex.Match(app.Read(".template-state.json"), """(?<="templateVersion": ")[^"]+""").Value;

    private sealed class Feed
    {
        private readonly string _root;

        public Feed(string scenario)
        {
            _root = Path.Combine(TemplateFixture.WorkRoot, $"feed-{scenario}");
            Directory.CreateDirectory(Packages);
            File.WriteAllText(
                Path.Combine(_root, "nuget.config"),
                """<configuration><packageSources><clear /><add key="feed" value="packages" /></packageSources></configuration>""");
        }

        public string Packages => Path.Combine(_root, "packages");

        public string Hives => Path.Combine(_root, "hives");

        /// <summary>Adds the real package under another version.</summary>
        public void Publish(string version)
        {
            var package = Path.Combine(Packages, $"{PackageName}.{version}.nupkg");
            File.Copy(TemplateFixture.PackagePath, package);
            using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
            Edit(archive, $"{PackageName}.nuspec", "(?<=<version>)[^<]+", version);
            Edit(archive, "content/UnoApp/template/overlay/.template-state.json", """(?<="templateVersion": ")[^"]+""", version);
        }

        public void Withdraw(string version) => File.Delete(Path.Combine(Packages, $"{PackageName}.{version}.nupkg"));

        public void Remove() => Directory.Delete(Packages, recursive: true);

        /// <returns>The version of the template that the app is from, and what the tool said.</returns>
        public (string Version, string Output) New(string name, string source)
        {
            GeneratedApp app = new(Path.Combine(_root, name), "ContosoNotes");
            var output = TemplateFixture.Run(
                "dotnet",
                [_tool, "new", app.Name, "-o", app.Root, "--yes", "--no-git", "--platforms", "desktop", "--template-source", source],
                _root,
                new Dictionary<string, string> { [TemplateRunner.HiveRootVariable] = Hives });
            return (VersionOf(app), output);
        }

        public async Task<Wizard> StartWizardAsync(string source)
        {
            var ui = Directory.CreateDirectory(Path.Combine(_root, "ui")).FullName;
            File.WriteAllText(Path.Combine(ui, "index.html"), "");
            ProcessStartInfo info = new("dotnet", [_tool, "wizard", "--no-browser", "--ui-root", ui, "--output-root", _root, "--template-source", source])
            {
                WorkingDirectory = _root,
                RedirectStandardOutput = true,
            };
            info.Environment[TemplateRunner.HiveRootVariable] = Hives;
            var process = Process.Start(info)!;
            Wizard wizard = new(process, _root);
            try
            {
                await wizard.OpenAsync();
                return wizard;
            }
            catch
            {
                await wizard.DisposeAsync();
                throw;
            }
        }

        private static void Edit(ZipArchive archive, string path, string pattern, string replacement)
        {
            var entry = archive.GetEntry(path)!;
            string text;
            using (StreamReader reader = new(entry.Open()))
            {
                text = reader.ReadToEnd();
            }

            entry.Delete();
            using StreamWriter writer = new(archive.CreateEntry(path).Open());
            writer.Write(Regex.Replace(text, pattern, replacement));
        }
    }

    /// <summary>The visual wizard's server, used the way its page does.</summary>
    private sealed class Wizard(Process process, string outputRoot) : IAsyncDisposable
    {
        private readonly HttpClient _client = new() { Timeout = TimeSpan.FromMinutes(10) };

        /// <summary>The address has a key in it, and the answer is the cookie that the API wants.</summary>
        public async Task OpenAsync()
        {
            var firstLine = await process.StandardOutput.ReadLineAsync() ?? throw new InvalidOperationException("The wizard didn't start.");
            Uri address = new(firstLine.Split(' ')[^1]);

            // A full pipe would stop the wizard.
            _ = process.StandardOutput.ReadToEndAsync();
            _client.BaseAddress = address;
            (await _client.GetAsync(address)).EnsureSuccessStatusCode();
        }

        public async Task<(string Version, string? Warning)> CreateAsync(string name)
        {
            CreateRequest request = new(name, "", ["desktop"], [], new Dictionary<string, string>(), InitializeGit: false);
            var answer = await _client.PostAsJsonAsync("/api/create", request, WizardJsonContext.Default.CreateRequest);
            var response = (await answer.Content.ReadFromJsonAsync(WizardJsonContext.Default.CreateResponse))!;
            response.Success.Should().BeTrue(response.Message);
            return (VersionOf(new GeneratedApp(Path.Combine(outputRoot, name), name)), response.Warning);
        }

        public async ValueTask DisposeAsync()
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            process.Dispose();
            _client.Dispose();
        }
    }
}
