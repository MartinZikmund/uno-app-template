using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class LanguagePickerTests
{
    [TestMethod]
    public void LanguagePickerOff_LeavesNothingBehind()
    {
        var app = TemplateFixture.Generate("language-leftovers", "App1", "--language-picker", "false");

        string[] sharedFiles =
        [
            "src/App1/App1.csproj",
            "src/App1/App.xaml.cs",
            "src/App1/Services/Settings/AppPreferences.cs",
            "src/App1/Strings/cs/Resources.resw",
            "src/App1/Strings/en/Resources.resw",
            "src/App1/Views/SettingsView.xaml",
            "src/App1.Core/Services/Settings/IAppPreferences.cs",
            "src/App1.Core/ViewModels/SettingsViewModel.cs",
            "tests/App1.Core.Tests/Services/Data/FakeAppPreferences.cs",
            "docs/README.md",
            "docs/localization.md",
            "docs/web-first-load.md",
        ];
        foreach (var file in sharedFiles)
        {
            app.Read(file).Should().NotContainAny(
                ["LanguageChoice", "ApplyChosenLanguage", "string Language", "\"Language\"", "SystemLanguage", "LanguageNeedsRestart", "LoadAllGlobalizationData", "language-picker"],
                file);
        }

        app.AllFiles().Should().NotContain(file =>
            file.EndsWith("App.Language.cs") || file.EndsWith("AppLanguage.cs") || file.Contains("LanguageChoice") || file.EndsWith("FakeLanguages.cs") ||
            file.EndsWith("SettingsViewModelLanguageTests.cs") || file.EndsWith("language-picker.md"));
    }

    [TestMethod]
    public void LanguagePickerOn_LoadsTheCultureDataOfEveryLanguageOnTheWeb()
    {
        var app = TemplateFixture.Generate("language-web", "App1", "--platforms", "wasm");

        app.Read("src/App1/App1.csproj").ReplaceLineEndings("\n").Should().Contain(
            """
                <PropertyGroup Condition="'$(IsBrowserWasm)' == 'true'">
                    <BlazorWebAssemblyLoadAllGlobalizationData>true</BlazorWebAssemblyLoadAllGlobalizationData>
                </PropertyGroup>
            """.ReplaceLineEndings("\n"));
        app.Read("docs/language-picker.md").Should().Contain("web-first-load.md");
    }

    [TestMethod]
    public void WithoutTheWeb_SaysNothingAboutIt()
    {
        var app = TemplateFixture.Generate("language-no-web", "App1", "--platforms", "windows");

        app.Read("src/App1/App1.csproj").Should().NotContain("LoadAllGlobalizationData");
        app.Read("docs/language-picker.md").Should().NotContain("web-first-load.md");
    }

    [TestMethod]
    public void WithOneLanguage_StaysReadyForTheNext()
    {
        var app = TemplateFixture.Generate("language-single", "App1", "--czech", "false");

        app.Exists("src/App1/App.Language.cs").Should().BeTrue();
        app.Read("src/App1/Views/SettingsView.xaml").Should().Contain("LanguageComboBox").And.Contain("ViewModel.CanChooseLanguage");
    }
}
