using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Rating;

[TestClass]
public class WindowShellRatingTests
{
    private readonly FakeStringLocalizer _localizer = new();
    private readonly FakeAppRatingService _rating = new();

    [TestMethod]
    public void ShowPage_AtStartup_DoesNotAsk()
    {
        var shell = CreateShell();

        shell.ShowPage(Main());
        shell.ShowPage(Main());

        _rating.Prompts.Should().Be(0);
    }

    [TestMethod]
    public void ShowPage_StartedOnAnotherPage_DoesNotAsk()
    {
        var shell = CreateShell();

        shell.ShowPage(new OtherPageViewModel());
        shell.ShowPage(Main());

        _rating.Prompts.Should().Be(0);
    }

    [TestMethod]
    public void ShowPage_BackOnTheMainPage_Asks()
    {
        var shell = CreateShell();

        shell.ShowPage(Main());
        shell.ShowPage(new OtherPageViewModel());
        _rating.Prompts.Should().Be(0);
        shell.ShowPage(Main());

        _rating.Prompts.Should().Be(1);
    }

    //#if (tilesShell)
    [TestMethod]
    public void ShowPage_BackOnTheTiles_Asks()
    {
        var shell = CreateShell();
        StartViewModel tiles = new(new([], new FakeNavigationService(), _localizer));

        shell.ShowPage(tiles);
        shell.ShowPage(Main());
        _rating.Prompts.Should().Be(0);
        shell.ShowPage(tiles);
        shell.ShowPage(Main());

        _rating.Prompts.Should().Be(1, "the page behind a tile isn't what people come back to");
    }

    //#endif
    [TestMethod]
    public async Task ShowPage_LeftTheMainPageRightAway_DoesNotAsk()
    {
        var shell = CreateShell(pause: TimeSpan.FromMilliseconds(50));

        shell.ShowPage(Main());
        shell.ShowPage(new OtherPageViewModel());
        shell.ShowPage(Main());
        shell.ShowPage(new OtherPageViewModel());
        await Task.Delay(250);

        _rating.Prompts.Should().Be(0);
    }

    private WindowShellViewModel CreateShell(TimeSpan pause = default) =>
        new(new FakeNavigationService(), _rating, _localizer) { PauseBeforeRating = pause };

    private MainViewModel Main() => new(_localizer);

    private sealed class OtherPageViewModel : ViewModelBase
    {
    }
}
