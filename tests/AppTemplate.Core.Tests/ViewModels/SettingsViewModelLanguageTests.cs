using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Models;
using AppTemplate.Core.Services.Localization;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
//#if (fileLogging)
using AppTemplate.Services;
using AppTemplate.Services.Dialogs;
using AppTemplate.Services.Logging;
//#endif
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MZikmund.Toolkit.WinUI.Services;
//#if (rating)
using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;
//#endif

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class SettingsViewModelLanguageTests
{
    private readonly Mock<IAppPreferences> _preferences = new();
    private readonly LanguageChoice _choice;

    public SettingsViewModelLanguageTests()
    {
        _preferences.SetupProperty(p => p.Language, "cs");
        _choice = FakeLanguages.Choice(_preferences.Object, "en", "cs");
    }

    [TestMethod]
    public void OnNavigatedTo_ShowsTheSavedLanguageWithoutSavingIt()
    {
        var viewModel = CreateViewModel();

        viewModel.OnNavigatedTo(null);

        viewModel.CanChooseLanguage.Should().BeTrue();
        viewModel.LanguageOptions.Should().Contain(viewModel.Language!);
        viewModel.Language!.Tag.Should().Be("cs");
        viewModel.LanguageNeedsRestart.Should().BeFalse();
        _preferences.VerifySet(p => p.Language = It.IsAny<string>(), Times.Never);
    }

    [TestMethod]
    public void Language_Changed_IsSavedAndAsksForARestart()
    {
        var viewModel = CreateViewModel();
        viewModel.OnNavigatedTo(null);
        using var monitor = viewModel.Monitor();

        viewModel.Language = viewModel.LanguageOptions.Single(l => l.Tag == "en");

        _preferences.Object.Language.Should().Be("en");
        viewModel.LanguageNeedsRestart.Should().BeTrue();
        monitor.Should().RaisePropertyChangeFor(v => v.LanguageNeedsRestart);
    }

    [TestMethod]
    public void LanguageNeedsRestart_PageOpenedAgain_StillAsks()
    {
        var first = CreateViewModel();
        first.OnNavigatedTo(null);
        first.Language = first.LanguageOptions[0];

        var second = CreateViewModel();
        second.OnNavigatedTo(null);

        second.LanguageNeedsRestart.Should().BeTrue();
    }

    [TestMethod]
    public void Language_ClearedByTheList_KeepsTheChoice()
    {
        var viewModel = CreateViewModel();
        viewModel.OnNavigatedTo(null);

        viewModel.Language = null;

        _preferences.Object.Language.Should().Be("cs");
    }

    private SettingsViewModel CreateViewModel() =>
        new(
            new FakeStringLocalizer(),
            _preferences.Object,
            Mock.Of<IThemeManager>(),
            Mock.Of<IPreferences>(),
            Mock.Of<IApplication>(),
            NullLogger<SettingsViewModel>.Instance,
            _choice,
            //#if (fileLogging)
            Mock.Of<IFolderLauncher>(),
            new LogFolderProvider("Logs"),
            Mock.Of<IErrorDialogService>(),
            //#endif
            //#if (rating)
            Mock.Of<IAppRatingService>(),
            //#endif
            new RepositoryLinks(null));
}
