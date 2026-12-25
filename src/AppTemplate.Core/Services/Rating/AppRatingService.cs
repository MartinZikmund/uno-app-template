using AppTemplate.Services.Settings;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Services.Rating;

public sealed class AppRatingService(
    IAppPreferences preferences,
    IStoreReview store,
    ILogger<AppRatingService> logger) : IAppRatingService
{
    private const int MinLaunchCount = 5;

    public bool HasReviewPage => store.ReviewPage is not null;

    public async Task TryPromptForRatingAsync()
    {
        try
        {
            if (!preferences.OfferUserRating || preferences.LaunchCount < MinLaunchCount || !store.CanPrompt)
            {
                return;
            }

            // Saved first, so neither a crash nor a second window can ask twice.
            preferences.OfferUserRating = false;
            if (!await store.PromptAsync())
            {
                logger.LogWarning("The store reported an error instead of its rating prompt");
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not show the store's rating prompt");
        }
    }

    public async Task OpenReviewPageAsync()
    {
        if (store.ReviewPage is not { } page)
        {
            return;
        }

        if (await store.OpenAsync(page))
        {
            // They're rating on their own, so don't ask later.
            preferences.OfferUserRating = false;
        }
        else
        {
            logger.LogWarning("Could not open the store's review page");
        }
    }
}
