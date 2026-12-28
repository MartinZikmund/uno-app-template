using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>
/// A Mac or Linux can't start a script with Windows line endings, which Git for Windows writes unless
/// <c>.gitattributes</c> says otherwise. The tests choose Git's settings, so those of the computer don't matter.
/// </summary>
[TestClass]
public class LineEndingTests
{
    /// <summary>The template is packed on Windows, from files that Git checked out there.</summary>
    [TestMethod]
    public void Checkout_OnWindows_KeepsScriptsRunnable() => CheckScripts(TemplateFixture.RepoRoot, autocrlf: "true");

    [TestMethod]
    [DataRow("true")]
    [DataRow("false")]
    public void Checkout_AppCommittedWithWindowsLineEndings_KeepsScriptsRunnable(string autocrlf)
    {
        var app = TemplateFixture.Generate($"line-endings-{autocrlf}", "App1");
        foreach (var script in Scripts(app.Root))
        {
            File.WriteAllText(app.Path(script), app.Read(script).ReplaceLineEndings("\r\n"));
        }

        TemplateFixture.Run("git", ["init", "--quiet"], app.Root);
        TemplateFixture.Run("git", ["-c", $"core.autocrlf={autocrlf}", "-c", "core.safecrlf=false", "add", "."], app.Root);

        CheckScripts(app.Root, autocrlf);
    }

    /// <summary>Writes the files in Git's index to a new folder, the way a checkout does, and looks at the scripts there.</summary>
    private static void CheckScripts(string repository, string autocrlf)
    {
        var checkout = Path.Combine(TemplateFixture.WorkRoot, "checkout-" + Guid.NewGuid().ToString("N")[..6]);
        TemplateFixture.Run("git", ["-c", $"core.autocrlf={autocrlf}", "checkout-index", "--all", $"--prefix={checkout}/"], repository);

        var scripts = Scripts(checkout);
        scripts.Should().Contain("build/macos/check-launch.sh");
        scripts.Where(script => File.ReadAllBytes(Path.Combine(checkout, script)).Contains((byte)'\r'))
            .Should().Equal([], "a Mac or Linux can't start these, so .gitattributes needs a line for them");
    }

    /// <summary>Every file that starts with <c>#!</c>, whatever its name.</summary>
    private static List<string> Scripts(string folder) =>
    [
        .. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => File.ReadAllBytes(file) is [(byte)'#', (byte)'!', ..])
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/')),
    ];
}
