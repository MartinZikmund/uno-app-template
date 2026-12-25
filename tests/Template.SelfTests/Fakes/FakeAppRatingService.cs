using AppTemplate.Services.Rating;

namespace Template.SelfTests.Fakes;

/// <summary>Only here to satisfy the view model's constructor.</summary>
internal sealed class FakeAppRatingService : IAppRatingService
{
    public bool HasReviewPage => false;

    public Task TryPromptForRatingAsync() => Task.CompletedTask;

    public Task OpenReviewPageAsync() => Task.CompletedTask;
}
