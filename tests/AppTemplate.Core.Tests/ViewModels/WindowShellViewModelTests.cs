using System.Runtime.CompilerServices;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using AwesomeAssertions;
//#if (rating)
using Moq;
//#endif

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class WindowShellViewModelTests
{
    private const string AppName = "My App";

    private readonly FakeStringLocalizer _localizer = new(new Dictionary<string, string>
    {
        ["ApplicationName"] = AppName,
    });

    private readonly WindowShellViewModel _shell;

    public WindowShellViewModelTests() => _shell = new(
        new FakeNavigationService(),
        //#if (rating)
        Mock.Of<IAppRatingService>(),
        //#endif
        _localizer);

    [TestMethod]
    public void WindowTitle_BeforeAnyPage_IsAppName()
    {
        _shell.Title.Should().BeEmpty();
        _shell.WindowTitle.Should().Be(AppName);
    }

    [TestMethod]
    public void ShowPage_PageWithTitle_ShowsPageAndAppName()
    {
        _shell.ShowPage(new TestPageViewModel { PageTitle = "Settings" });

        _shell.Title.Should().Be("Settings");
        _shell.WindowTitle.Should().Be($"Settings - {AppName}");
    }

    [TestMethod]
    public void ShowPage_FirstPage_DoesNotRepeatAppName()
    {
        _shell.ShowPage(new MainViewModel(_localizer));

        _shell.Title.Should().Be("Home");
        _shell.WindowTitle.Should().Be($"Home - {AppName}");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void ShowPage_PageWithoutTitle_ClearsPreviousTitle(string? pageTitle)
    {
        _shell.ShowPage(new TestPageViewModel { PageTitle = "Settings" });

        _shell.ShowPage(new TestPageViewModel { PageTitle = pageTitle });

        _shell.Title.Should().BeEmpty();
        _shell.WindowTitle.Should().Be(AppName);
    }

    [TestMethod]
    public void CurrentPage_IsTheOpenPageUntilItsLeft()
    {
        TestPageViewModel page = new();
        List<ViewModelBase?> pages = [];
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WindowShellViewModel.CurrentPage))
            {
                pages.Add(_shell.CurrentPage);
            }
        };

        _shell.ShowPage(page);
        _shell.LeavePage(new TestPageViewModel());
        _shell.LeavePage(page);

        pages.Should().Equal(page, null);
        _shell.CurrentPage.Should().BeNull();
    }

    [TestMethod]
    public void LeavePage_CurrentPage_ClearsTitle()
    {
        TestPageViewModel page = new() { PageTitle = "Settings" };
        _shell.ShowPage(page);

        _shell.LeavePage(page);

        _shell.Title.Should().BeEmpty();
        _shell.WindowTitle.Should().Be(AppName);
    }

    [TestMethod]
    public void LeavePage_OtherPage_KeepsCurrentTitle()
    {
        _shell.ShowPage(new TestPageViewModel { PageTitle = "Settings" });

        _shell.LeavePage(new TestPageViewModel { PageTitle = "Nested" });

        _shell.Title.Should().Be("Settings");
    }

    [TestMethod]
    public void PageTitle_ChangesWhilePageIsShown_IsFollowed()
    {
        TestPageViewModel page = new();
        _shell.ShowPage(page);
        List<string?> changes = [];
        _shell.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        page.PageTitle = "Invoice 42";

        _shell.Title.Should().Be("Invoice 42");
        _shell.WindowTitle.Should().Be($"Invoice 42 - {AppName}");
        changes.Should().BeEquivalentTo([nameof(WindowShellViewModel.Title), nameof(WindowShellViewModel.WindowTitle)]);
    }

    [TestMethod]
    public void PageTitle_ChangesAfterLeavingPage_IsIgnored()
    {
        TestPageViewModel oldPage = new() { PageTitle = "Old" };
        _shell.ShowPage(oldPage);
        _shell.ShowPage(new TestPageViewModel { PageTitle = "Current" });

        oldPage.PageTitle = "Changed too late";

        _shell.Title.Should().Be("Current");
    }

    [TestMethod]
    public void LeavePage_DoesNotKeepPageAlive()
    {
        var oldPage = ShowAndLeavePage();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        oldPage.IsAlive.Should().BeFalse();
    }

    // Not inlined, so the test method itself holds no reference to the page.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference ShowAndLeavePage()
    {
        TestPageViewModel page = new() { PageTitle = "Old" };
        _shell.ShowPage(page);
        _shell.LeavePage(page);
        return new(page);
    }

    private sealed class TestPageViewModel : ViewModelBase
    {
    }
}
