using System.IO.Compression;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using MZikmund.UnoApp.Cli;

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

    private sealed class Feed
    {
        private readonly string _root;
        private readonly string _packages;

        public Feed(string scenario)
        {
            _root = Path.Combine(TemplateFixture.WorkRoot, $"feed-{scenario}");
            _packages = Path.Combine(_root, "packages");
            Directory.CreateDirectory(_packages);
            File.WriteAllText(
                Path.Combine(_root, "nuget.config"),
                """<configuration><packageSources><clear /><add key="feed" value="packages" /></packageSources></configuration>""");
        }

        public string Hives => Path.Combine(_root, "hives");

        /// <summary>Adds the real package under another version.</summary>
        public void Publish(string version)
        {
            var package = Path.Combine(_packages, $"{PackageName}.{version}.nupkg");
            File.Copy(TemplateFixture.PackagePath, package);
            using var archive = ZipFile.Open(package, ZipArchiveMode.Update);
            Edit(archive, $"{PackageName}.nuspec", "(?<=<version>)[^<]+", version);
            Edit(archive, "content/UnoApp/template/overlay/.template-state.json", """(?<="templateVersion": ")[^"]+""", version);
        }

        public void Remove() => Directory.Delete(_packages, recursive: true);

        /// <returns>The version of the template that the app is from, and what the tool said.</returns>
        public (string Version, string Output) New(string name, string source)
        {
            GeneratedApp app = new(Path.Combine(_root, name), "ContosoNotes");
            var output = TemplateFixture.Run(
                "dotnet",
                [_tool, "new", app.Name, "-o", app.Root, "--yes", "--no-git", "--platforms", "desktop", "--template-source", source],
                _root,
                new Dictionary<string, string> { [TemplateRunner.HiveRootVariable] = Hives });
            return (Regex.Match(app.Read(".template-state.json"), """(?<="templateVersion": ")[^"]+""").Value, output);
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
}
