using AppTemplate.Services.Rating;

namespace AppTemplate.Core.Tests.Services.Rating;

internal sealed class FakeAppRatingService : IAppRatingService
{
    public int Prompts { get; private set; }

    public bool HasReviewPage { get; set; }

    public int OpenedPages { get; private set; }

    public Task TryPromptForRatingAsync()
    {
        Prompts++;
        return Task.CompletedTask;
    }

    public Task OpenReviewPageAsync()
    {
        OpenedPages++;
        return Task.CompletedTask;
    }
}
