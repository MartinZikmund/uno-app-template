using AppTemplate.Services.Logging;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Logging;

[TestClass]
public class LogPathsTests
{
    [TestMethod]
    public void GetFolder_WithAppDataPath_ReturnsLogsSubfolder()
    {
        var appData = Path.Combine("data", "app");

        var folder = LogPaths.GetFolder(appData);

        folder.Should().Be(Path.Combine(appData, LogPaths.FolderName));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void GetFolder_WithoutAppDataPath_Throws(string? appData)
    {
        var act = () => LogPaths.GetFolder(appData!);

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void GetFilePath_WithFolder_ReturnsFileInThatFolder()
    {
        var folder = Path.Combine("data", "Logs");

        var file = LogPaths.GetFilePath(folder);

        file.Should().Be(Path.Combine(folder, LogPaths.FileName));
    }

    [TestMethod]
    [DataRow(true, false, "temp")]
    [DataRow(false, true, "cache")]
    [DataRow(false, false, "local")]
    public void ChooseAppDataPath_PicksAFolderTheHeadCanUse(bool isBrowser, bool isTvOS, string expected)
    {
        List<string> asked = [];
        string Folder(string name)
        {
            asked.Add(name);
            return name;
        }

        var path = LogPaths.ChooseAppDataPath(isBrowser, isTvOS, () => Folder("local"), () => Folder("cache"), () => Folder("temp"));

        path.Should().Be(expected);
        asked.Should().Equal(expected);
    }

    [TestMethod]
    public void FileSizeLimit_KeepsTotalLogSizeBounded()
    {
        (LogPaths.FileSizeLimitBytes * LogPaths.RetainedFileCountLimit)
            .Should().BeLessThanOrEqualTo(50L * 1024 * 1024);
    }
}
