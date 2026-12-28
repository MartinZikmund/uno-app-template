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
using Microsoft.Extensions.Logging;
using Moq;
using MZikmund.Toolkit.WinUI.Services;
//#if (rating)
using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;
//#endif

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class SettingsViewModelLinksTests
{
    private const string Repository = "https://github.com/contoso/notes";

    private readonly Mock<IApplication> _application = new();
    private readonly RecordingLogger _logger = new();
    //#if (fileLogging)
    private readonly Mock<IErrorDialogService> _errorDialog = new();
    //#endif

    [TestMethod]
    public async Task LinkCommands_LinkOpens_OpenTheirPageAndReportNothing()
    {
        List<Uri> opened = [];
        _application.Setup(a => a.OpenLinkAsync(Capture.In(opened))).ReturnsAsync(true);
        var viewModel = CreateViewModel(Repository);

        await viewModel.ReportProblemCommand.ExecuteAsync(null);
        await viewModel.OpenSourceCodeCommand.ExecuteAsync(null);

        opened.Should().Equal(new Uri($"{Repository}/issues/new"), new Uri(Repository));
        _logger.Entries.Should().BeEmpty();
        //#if (fileLogging)
        _errorDialog.VerifyNoOtherCalls();
        //#endif
    }

    [TestMethod]
    public async Task ReportProblemCommand_LauncherThrows_LogsTheExceptionAndDoesNotThrow()
    {
        InvalidOperationException error = new();
        _application.Setup(a => a.OpenLinkAsync(It.IsAny<Uri>())).ThrowsAsync(error);

        await CreateViewModel(Repository).Invoking(v => v.ReportProblemCommand.ExecuteAsync(null)).Should().NotThrowAsync();

        _logger.Entries.Should().Equal((LogLevel.Warning, error));
        //#if (fileLogging)
        VerifyTheAddressIsShown($"{Repository}/issues/new");
        //#endif
    }

    [TestMethod]
    public async Task OpenSourceCodeCommand_NothingOpens_LogsIt()
    {
        _application.Setup(a => a.OpenLinkAsync(It.IsAny<Uri>())).ReturnsAsync(false);

        await CreateViewModel(Repository).OpenSourceCodeCommand.ExecuteAsync(null);

        _logger.Entries.Should().Equal((LogLevel.Warning, null));
        //#if (fileLogging)
        VerifyTheAddressIsShown(Repository);
        //#endif
    }

    [TestMethod]
    public async Task LinkCommands_NoRepository_DoNothing()
    {
        var viewModel = CreateViewModel(repositoryUrl: null);

        await viewModel.ReportProblemCommand.ExecuteAsync(null);
        await viewModel.OpenSourceCodeCommand.ExecuteAsync(null);

        _application.VerifyNoOtherCalls();
        _logger.Entries.Should().BeEmpty();
    }

    //#if (fileLogging)
    private void VerifyTheAddressIsShown(string address) =>
        _errorDialog.Verify(d => d.ShowAsync("OpenLinkFailed", $"Open {address}", null), Times.Once);

    //#endif
    private SettingsViewModel CreateViewModel(string? repositoryUrl) =>
        new(
            new FakeStringLocalizer(new Dictionary<string, string> { ["OpenLinkFailedFormat"] = "Open {0}" }),
            Mock.Of<IAppPreferences>(),
            Mock.Of<IThemeManager>(),
            Mock.Of<IPreferences>(),
            _application.Object,
            _logger,
            //#if (fileLogging)
            Mock.Of<IFolderLauncher>(),
            new LogFolderProvider("Logs"),
            _errorDialog.Object,
            //#endif
            //#if (rating)
            Mock.Of<IAppRatingService>(),
            //#endif
            new RepositoryLinks(repositoryUrl));

    private sealed class RecordingLogger : ILogger<SettingsViewModel>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception));
    }
}
