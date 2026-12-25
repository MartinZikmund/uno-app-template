using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class SharingTests
{
    private static readonly string[] _files =
        ["IShareService", "ShareService", "ISharePlatform", "SharePlatform", "ShareContent", "ShareResult", "ShareContentTests", "ShareServiceTests", "sharing"];

    [TestMethod]
    public void ShareOn_AddsItsFilesAndPage()
    {
        var app = TemplateFixture.Generate("share-on", "App1");

        app.AllFiles().Select(Path.GetFileNameWithoutExtension).Should().Contain(_files);
        app.Read("docs/README.md").Should().Contain("sharing.md");
        app.Read("docs/tvos.md").Should().Contain("sharing.md");
    }

    [TestMethod]
    public void ShareOff_DropsItsFilesAndPage()
    {
        var app = TemplateFixture.Generate("share-off", "App1", "--share", "false");

        app.AllFiles().Select(Path.GetFileNameWithoutExtension).Should().NotContain(_files);
        app.Read("docs/README.md").Should().NotContain("sharing.md");
        app.Read("docs/tvos.md").Should().NotContain("sharing.md");
        app.Read("src/App1/App.xaml.cs").Should().NotContain("ISharePlatform");
    }
}
