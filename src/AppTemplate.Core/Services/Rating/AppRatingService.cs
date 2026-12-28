using AppTemplate.Services.Settings;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Services.Rating;

public sealed class AppRatingService(
    IAppPreferences preferences,
    IStoreReview store,
    ILogger<AppRatingService> logger) : IAppRatingService
{
    private const int MinLaunchCount = 5;

    private bool _askedInThisRun;
    private bool _openedReviewPage;

    public bool HasReviewPage => store.ReviewPage is not null;

    public async Task TryPromptForRatingAsync()
    {
        try
        {
            if (_askedInThisRun
                || !preferences.OfferUserRating
                || preferences.LaunchCount < MinLaunchCount
                || !store.CanPrompt)
            {
                return;
            }

            _askedInThisRun = true;

            // Saved first, so neither a crash nor a second window can ask twice.
            preferences.OfferUserRating = false;
            if (!await TryPromptAsync() && !_openedReviewPage)
            {
                // The user may just be offline, so ask again in the next run.
                preferences.OfferUserRating = true;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not check whether to ask for a rating");
        }
    }

    public async Task OpenReviewPageAsync()
    {
        if (store.ReviewPage is not { } page)
        {
            return;
        }

        try
        {
            if (await store.OpenAsync(page))
            {
                // They're rating on their own, so don't ask later.
                _openedReviewPage = true;
                preferences.OfferUserRating = false;
            }
            else
            {
                logger.LogWarning("Could not open the store's review page");
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not open the store's review page");
        }
    }

    private async Task<bool> TryPromptAsync()
    {
        try
        {
            if (await store.PromptAsync())
            {
                return true;
            }

            logger.LogWarning("The store reported an error instead of its rating prompt");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not show the store's rating prompt");
        }

        return false;
    }
}
