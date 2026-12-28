using AwesomeAssertions;

namespace Template.GenerationTests;

/// <summary>Git marks its objects read-only, which stops a plain recursive delete on Windows.</summary>
[TestClass]
public class CleanupTests
{
    [TestMethod]
    public void Delete_FolderWithACommit_LeavesNothingBehind()
    {
        var folder = Directory.CreateDirectory(Path.Combine(TemplateFixture.WorkRoot, "cleanup")).FullName;
        File.WriteAllText(Path.Combine(folder, "file.txt"), "content");
        TemplateFixture.Run("git", ["init", "-q"], folder);
        TemplateFixture.Run("git", ["add", "-A"], folder);
        TemplateFixture.Run("git", ["commit", "-q", "-m", "commit"], folder);

        TemplateFixture.Delete(folder);

        Directory.Exists(folder).Should().BeFalse();
    }
}
