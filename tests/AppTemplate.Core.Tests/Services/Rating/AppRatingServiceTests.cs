using AppTemplate.Services.Rating;
using AppTemplate.Services.Settings;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AppTemplate.Core.Tests.Services.Rating;

[TestClass]
public class AppRatingServiceTests
{
    private readonly FakeStoreReview _store = new();
    private readonly IAppPreferences _preferences = Mock.Of<IAppPreferences>(p => p.LaunchCount == 5 && p.OfferUserRating);
    private readonly AppRatingService _service;

    public AppRatingServiceTests() => _service = new(_preferences, _store, NullLogger<AppRatingService>.Instance);

    [TestMethod]
    [DataRow(4, 0)]
    [DataRow(5, 1)]
    [DataRow(6, 1)]
    public async Task TryPromptForRatingAsync_ByLaunchCount_AsksFromTheFifth(int launchCount, int expectedPrompts)
    {
        _preferences.LaunchCount = launchCount;

        await _service.TryPromptForRatingAsync();

        _store.Prompts.Should().Be(expectedPrompts);
    }

    [TestMethod]
    public async Task TryPromptForRatingAsync_AskedBefore_DoesNotAskAgain()
    {
        await _service.TryPromptForRatingAsync();
        await _service.TryPromptForRatingAsync();

        _store.Prompts.Should().Be(1);
        _preferences.OfferUserRating.Should().BeFalse();
    }

    [TestMethod]
    public async Task TryPromptForRatingAsync_WhilePromptIsOpen_DoesNotAskAgain()
    {
        TaskCompletionSource<bool> open = new();
        _store.PromptResult = open.Task;

        var first = _service.TryPromptForRatingAsync();
        await _service.TryPromptForRatingAsync();
        open.SetResult(true);
        await first;

        _store.Prompts.Should().Be(1);
    }

    [TestMethod]
    public async Task TryPromptForRatingAsync_NotFromAStore_KeepsTheOfferForLater()
    {
        _store.CanPrompt = false;

        await _service.TryPromptForRatingAsync();

        _store.Prompts.Should().Be(0);
        _preferences.OfferUserRating.Should().BeTrue();
    }

    [TestMethod]
    public async Task TryPromptForRatingAsync_StoreThrows_DoesNotThrowOrAskAgain()
    {
        _store.PromptResult = Task.FromException<bool>(new InvalidOperationException());

        await _service.Invoking(s => s.TryPromptForRatingAsync()).Should().NotThrowAsync();

        _preferences.OfferUserRating.Should().BeFalse();
    }

    [TestMethod]
    public async Task TryPromptForRatingAsync_StoreCheckThrows_DoesNotThrow()
    {
        Mock<IStoreReview> store = new();
        store.SetupGet(s => s.CanPrompt).Throws<InvalidOperationException>();
        AppRatingService service = new(_preferences, store.Object, NullLogger<AppRatingService>.Instance);

        await service.Invoking(s => s.TryPromptForRatingAsync()).Should().NotThrowAsync();

        store.Verify(s => s.PromptAsync(), Times.Never);
    }

    [TestMethod]
    public async Task OpenReviewPageAsync_Opened_StopsTheAppFromAsking()
    {
        _store.ReviewPage = new("https://example.com/review");

        await _service.OpenReviewPageAsync();
        await _service.TryPromptForRatingAsync();

        _store.OpenedPages.Should().Equal(_store.ReviewPage);
        _store.Prompts.Should().Be(0);
    }

    [TestMethod]
    public async Task OpenReviewPageAsync_CouldNotOpen_KeepsTheOffer()
    {
        _store.ReviewPage = new("https://example.com/review");
        _store.CanOpenPage = false;

        await _service.OpenReviewPageAsync();

        _preferences.OfferUserRating.Should().BeTrue();
    }

    [TestMethod]
    public async Task OpenReviewPageAsync_NoPage_OpensNothing()
    {
        await _service.OpenReviewPageAsync();

        _service.HasReviewPage.Should().BeFalse();
        _store.OpenedPages.Should().BeEmpty();
    }

    private sealed class FakeStoreReview : IStoreReview
    {
        public bool CanPrompt { get; set; } = true;

        public int Prompts { get; private set; }

        public Task<bool> PromptResult { get; set; } = Task.FromResult(true);

        public Uri? ReviewPage { get; set; }

        public bool CanOpenPage { get; set; } = true;

        public List<Uri> OpenedPages { get; } = [];

        public Task<bool> PromptAsync()
        {
            Prompts++;
            return PromptResult;
        }

        public Task<bool> OpenAsync(Uri page)
        {
            OpenedPages.Add(page);
            return Task.FromResult(CanOpenPage);
        }
    }
}
