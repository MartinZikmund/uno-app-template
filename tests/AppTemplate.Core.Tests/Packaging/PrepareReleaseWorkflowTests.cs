using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Packaging;

[TestClass]
public class PrepareReleaseWorkflowTests
{
    // nbgv needs a git name and email even for --what-if, and a GitHub runner has neither.
    [TestMethod]
    public void Cut_SetsTheGitIdentityBeforeItRunsNbgv()
    {
        var lines = File.ReadAllLines(Path.Combine(FindRepoRoot(), ".github", "workflows", "prepare-release.yml"))
            .Select(line => line.Trim())
            .ToList();

        var firstCut = lines.FindIndex(line => line.StartsWith("dotnet nbgv prepare-release", StringComparison.Ordinal));

        firstCut.Should().BePositive();
        lines.FindIndex(line => line.StartsWith("git config user.name", StringComparison.Ordinal)).Should().BeInRange(0, firstCut);
        lines.FindIndex(line => line.StartsWith("git config user.email", StringComparison.Ordinal)).Should().BeInRange(0, firstCut);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root (version.json) not found.");
    }
}
