using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Models;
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

namespace AppTemplate.Core.Tests.Services.Rating;

[TestClass]
public class SettingsViewModelRatingTests
{
    private readonly FakeAppRatingService _rating = new();

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CanRateApp_FollowsTheReviewPage(bool hasReviewPage)
    {
        _rating.HasReviewPage = hasReviewPage;

        CreateViewModel().CanRateApp.Should().Be(hasReviewPage);
    }

    [TestMethod]
    public async Task RateAppCommand_OpensThePageAndNeverThePrompt()
    {
        await CreateViewModel().RateAppCommand.ExecuteAsync(null);

        _rating.OpenedPages.Should().Be(1);
        _rating.Prompts.Should().Be(0);
    }

    private SettingsViewModel CreateViewModel() =>
        new(
            new FakeStringLocalizer(),
            Mock.Of<IAppPreferences>(),
            Mock.Of<IThemeManager>(),
            Mock.Of<IPreferences>(),
            Mock.Of<IApplication>(),
            NullLogger<SettingsViewModel>.Instance,
            //#if (languagePicker)
            FakeLanguages.Choice(),
            //#endif
            //#if (fileLogging)
            Mock.Of<IFolderLauncher>(),
            new LogFolderProvider("Logs"),
            Mock.Of<IErrorDialogService>(),
            //#endif
            _rating,
            new RepositoryLinks(null));
}
