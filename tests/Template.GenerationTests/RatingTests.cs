using AwesomeAssertions;

namespace Template.GenerationTests;

[TestClass]
public class RatingTests
{
    [TestMethod]
    public void RatingOn_NeedsNeitherDialogsNorLauncher()
    {
        var app = TemplateFixture.Generate("rating-alone", "App1", "--dialogs", "false", "--launcher", "false", "--file-logging", "false");

        app.Exists("src/App1/Services/Rating/StoreReview.cs").Should().BeTrue();
        app.Exists("src/App1/Services/Dialogs").Should().BeFalse();
        app.Exists("src/App1/Services/LauncherService.cs").Should().BeFalse();
    }

    [TestMethod]
    public void RatingOff_LeavesNothingBehind()
    {
        var app = TemplateFixture.Generate("rating-leftovers", "App1", "--rating", "false");

        string[] sharedFiles =
        [
            "src/Directory.Packages.props",
            "src/App1/App1.csproj",
            "src/App1/App.xaml.cs",
            "src/App1/appsettings.json",
            "src/App1/Models/AppConfig.cs",
            "src/App1/Strings/cs/Resources.resw",
            "src/App1/Strings/en/Resources.resw",
            "src/App1/Views/SettingsView.xaml",
            "src/App1.Core/ViewModels/SettingsViewModel.cs",
            "src/App1.Core/ViewModels/WindowShellViewModel.cs",
            "docs/README.md",
            "docs/tvos.md",
            "docs/app-store-publishing.md",
        ];
        foreach (var file in sharedFiles)
        {
            app.Read(file).Should().NotContainAny(["Rating;", "RatingService", "RateApp", "StoreId", "Play.Review", "app-rating"], file);
        }

        app.AllFiles().Should().NotContain(file => file.Contains("/Services/Rating/") || file.EndsWith("app-rating.md"));
    }

    [TestMethod]
    public void AndroidOff_LeavesGooglePlayOut()
    {
        var app = TemplateFixture.Generate("rating-no-android", "App1", "--platforms", "windows");

        app.Exists("src/App1/Services/Rating/StoreReview.Android.cs").Should().BeFalse();
        app.Read("src/App1/App1.csproj").Should().NotContain("Play.Review");
        app.Read("src/Directory.Packages.props").Should().NotContain("Play.Review");
    }

    [TestMethod]
    public void Default_HasNoPlaceholderStoreIds()
    {
        var app = TemplateFixture.Generate("rating-ids", "App1");

        app.Read("src/App1/appsettings.json").Should().Contain("\"AppStoreId\": \"\"").And.Contain("\"MicrosoftStoreId\": \"\"");
    }
}
