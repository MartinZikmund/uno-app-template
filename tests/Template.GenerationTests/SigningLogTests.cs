using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// The build and Apple's tools print who signs. <c>signing_check.py</c> hides that from the rest of its job's log, and
/// <c>test_signing_check.py</c> tests what it hides.
/// </summary>
[TestClass]
public partial class SigningLogTests
{
    [TestMethod]
    public void EveryJobThatSigns_HidesWhoSignsFirst()
    {
        var signing = Directory.GetFiles(Path.Combine(TemplateFixture.RepoRoot, ".github", "workflows"), "*.yml")
            .SelectMany(file => JobStart().Split(File.ReadAllText(file).ReplaceLineEndings("\n")).Select(job => (File: Path.GetFileName(file), Job: job)))
            .Where(job => Signing().IsMatch(job.Job))
            .ToList();
        signing.Select(job => job.File).Should().Contain(["_build-ios.yml", "_build-tvos.yml", "_build-macos.yml"], "the pattern has to keep finding them");

        signing.Where(job => !HidesFirst(job.Job)).Select(job => job.File).Should().BeEmpty();
    }

    /// <summary>The template has no such job, but an app that follows the docs has.</summary>
    [TestMethod]
    [DataRow("docs/release-pipeline.md")]
    [DataRow("docs/upgrades/2026-12-30-apple-names-in-the-log.md")]
    public void AnotherJobThatSigns_PassesWithTheStepInTheDocs(string page)
    {
        var step = HidingStep().Match(File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, page)).ReplaceLineEndings("\n")).Value;
        const string import = "      - run: security import app.p12\n";

        HidesFirst(step + import).Should().BeTrue();
        HidesFirst(import + step).Should().BeFalse();
    }

    /// <summary>Hiding the names would be enough for the test above, but not for these.</summary>
    [TestMethod]
    [DataRow("ios", "iOS")]
    [DataRow("tvos", "tvOS")]
    [DataRow("macos", "macOS")]
    public void TheAppsOwnBuild_GetsTheFullCheck(string workflow, string platform)
        => File.ReadAllText(Path.Combine(TemplateFixture.RepoRoot, ".github", "workflows", $"_build-{workflow}.yml"))
            .Should().Contain($"signing_check.py --platform {platform} --channel ").And.NotContain("--only-hide-names");

    /// <summary>
    /// This lists each key with its label, which can be a name too. One with "č" or "ž" in it comes out as hex and octal
    /// codes, and GitHub doesn't recognise those.
    /// </summary>
    [TestMethod]
    public void KeysInTheKeychain_AreNotListed()
        => new[] { ".github", "build" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(TemplateFixture.RepoRoot, folder), "*", SearchOption.AllDirectories))
            .SelectMany(File.ReadLines)
            .Where(line => line.Contains("security set-key-partition-list"))
            .Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith(" > /dev/null", StringComparison.Ordinal));

    private static bool HidesFirst(string job)
    {
        var hides = job.IndexOf("python3 .github/scripts/signing_check.py", StringComparison.Ordinal);
        return hides >= 0 && hides < Signing().Match(job).Index;
    }

    [GeneratedRegex("""\n  (?=[\w-]+:\n)""")]
    private static partial Regex JobStart();

    [GeneratedRegex("""- name: Hide the names in the signing files\n(.+\n)+?.*signing_check\.py --only-hide-names --bundle-id \S+\n""")]
    private static partial Regex HidingStep();

    [GeneratedRegex("""uses: Apple-Actions/import-codesign-certs|security import |notarytool | CodesignKey: """)]
    private static partial Regex Signing();
}
