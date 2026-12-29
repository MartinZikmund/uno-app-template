using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Models;
//#if (languagePicker)
using AppTemplate.Core.Tests.Fakes;
//#endif
using AppTemplate.Core.ViewModels;
using AppTemplate.Services;
using AppTemplate.Services.Dialogs;
using AppTemplate.Services.Logging;
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using AwesomeAssertions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MZikmund.Toolkit.WinUI.Services;
//#if (rating)
using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;
//#endif

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class SettingsViewModelLogsTests
{
    private const string LogFolder = "/data/Logs";

    private readonly Mock<IFolderLauncher> _launcher = new();
    private readonly Mock<IErrorDialogService> _errorDialog = new();

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CanOpenLogsFolder_FollowsLauncherSupport(bool isSupported)
    {
        _launcher.Setup(l => l.IsSupported).Returns(isSupported);

        CreateViewModel().CanOpenLogsFolder.Should().Be(isSupported);
    }

    [TestMethod]
    public async Task OpenLogsFolderCommand_WhenLaunchSucceeds_OpensTheLogFolderWithoutAnError()
    {
        _launcher.Setup(l => l.OpenAsync(LogFolder)).ReturnsAsync(true);

        await CreateViewModel().OpenLogsFolderCommand.ExecuteAsync(null);

        _launcher.Verify(l => l.OpenAsync(LogFolder), Times.Once);
        _errorDialog.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task OpenLogsFolderCommand_WhenLaunchFails_ShowsAnErrorAndLeavesThePathToTheDialog()
    {
        _launcher.Setup(l => l.OpenAsync(LogFolder)).ReturnsAsync(false);

        await CreateViewModel().OpenLogsFolderCommand.ExecuteAsync(null);

        _errorDialog.Verify(d => d.ShowAsync("OpenLogsFolder", "OpenLogsFolderFailed", null), Times.Once);
    }

    private SettingsViewModel CreateViewModel()
    {
        Mock<IStringLocalizer> localizer = new();
        localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string name) => new LocalizedString(name, name));

        return new SettingsViewModel(
            localizer.Object,
            Mock.Of<IAppPreferences>(),
            Mock.Of<IThemeManager>(),
            Mock.Of<IPreferences>(),
            Mock.Of<IApplication>(),
            NullLogger<SettingsViewModel>.Instance,
            //#if (languagePicker)
            FakeLanguages.Choice(),
            //#endif
            _launcher.Object,
            new LogFolderProvider(LogFolder),
            _errorDialog.Object,
            //#if (rating)
            Mock.Of<IAppRatingService>(),
            //#endif
            new RepositoryLinks(null));
    }
}
