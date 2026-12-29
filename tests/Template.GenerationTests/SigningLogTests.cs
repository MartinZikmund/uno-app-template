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
            .Select(job => (job.File, Signs: Signing().Match(job.Job), Hides: job.Job.IndexOf("python3 .github/scripts/signing_check.py", StringComparison.Ordinal)))
            .Where(job => job.Signs.Success)
            .ToList();
        signing.Select(job => job.File).Should().Contain(["_build-ios.yml", "_build-tvos.yml", "_build-macos.yml"], "the pattern has to keep finding them");

        signing.Where(job => job.Hides < 0 || job.Hides > job.Signs.Index).Select(job => job.File).Should().BeEmpty();
    }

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

    [GeneratedRegex("""\n  (?=[\w-]+:\n)""")]
    private static partial Regex JobStart();

    [GeneratedRegex("""uses: Apple-Actions/import-codesign-certs|security import |notarytool | CodesignKey: """)]
    private static partial Regex Signing();
}
