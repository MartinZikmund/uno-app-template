using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class FilePickerTests
{
    private const string _webScript = "src/App1/Platforms/WebAssembly/WasmScripts/FilePicker.js";
    private const string _windowsDialogs = "src/App1/Platforms/Windows/FilePickerPlatform.cs";

    [TestMethod]
    public void FilePickerOn_HasEveryPlatformsPart()
    {
        var app = TemplateFixture.Generate("picker-on", "App1");

        app.Exists("src/App1/Services/FilePickerPlatform.cs").Should().BeTrue();
        app.Exists(_windowsDialogs).Should().BeTrue();
        app.Exists(_webScript).Should().BeTrue();
        app.Read("src/App1/App1.csproj").Should().Contain("FilePicker.js", "Uno.Sdk doesn't pick it up by itself");
    }

    [TestMethod]
    public void FilePickerOff_LeavesNothingBehind()
    {
        var app = TemplateFixture.Generate("picker-leftovers", "App1", "--file-picker", "false");

        foreach (var file in new[] { "src/App1/App1.csproj", "src/App1/App.xaml.cs", "docs/README.md", "docs/tvos.md" })
        {
            app.Read(file).Should().NotContainAny(["FilePicker", "file-picker"], file);
        }

        app.AllFiles().Should().NotContain(file => file.Contains("FilePicker") || file.Contains("PickedFile") || file.EndsWith("user-files.md"));
    }

    [TestMethod]
    public void WebAndWindowsOff_LeaveTheirPartsOut()
    {
        var app = TemplateFixture.Generate("picker-android", "App1", "--platforms", "android");

        app.Exists("src/App1/Services/FilePickerPlatform.cs").Should().BeTrue();
        app.Exists(_windowsDialogs).Should().BeFalse();
        app.Exists(_webScript).Should().BeFalse();
        app.Read("src/App1/App1.csproj").Should().NotContain("FilePicker.js");
    }
}
