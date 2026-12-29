using System.Text.RegularExpressions;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.CodeRules;

/// <summary>New apps start with this code, so it has to follow .claude/rules/error-handling.md itself.</summary>
[TestClass]
public partial class AsyncVoidTests
{
    [TestMethod]
    public void AsyncVoidCode_InTheApp_StartsWithTry()
    {
        var source = Path.Combine(WizardTestData.RepoRoot, "src");
        var handlers =
            (from file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
             let path = Path.GetRelativePath(source, file).Replace('\\', '/')
             where !path.Contains("/bin/") && !path.Contains("/obj/")
             from handler in AsyncVoid().Matches(File.ReadAllText(file))
             select (Path: path, Code: handler.Groups["code"].Value, HasTry: handler.Groups["try"].Success)).ToList();

        handlers.Should().NotBeEmpty("this test would otherwise check nothing");
        handlers.Where(h => !h.HasTry).Select(h => $"{h.Path}: {h.Code}")
            .Should().Equal([], "an exception in there has no caller, so the code must catch and log it");
    }

    // Methods, and lambdas for an event or the dispatcher. Those are async void too.
    [GeneratedRegex(@"(?<code>\basync\s+(\w+\s+)*void\s+\w+\(|(\+=|TryEnqueue\([^()]*)\s*async\b[^=]*=>)[^{=;]*(?<try>\{\s*try\b)?")]
    private static partial Regex AsyncVoid();
}
