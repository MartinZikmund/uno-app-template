namespace AppTemplate.Services.Rating;

public interface IAppRatingService
{
    /// <summary>Whether there's a store page to open. Hide "Rate this app" when there isn't.</summary>
    bool HasReviewPage { get; }

    /// <summary>
    /// Shows the store's rating prompt, once ever, after a few launches. If the store reports an error, it asks again
    /// in the next run of the app. Call it on the UI thread, when the user has just finished something. Never call it
    /// from a button: the store may show nothing. Doesn't throw.
    /// </summary>
    Task TryPromptForRatingAsync();

    /// <summary>
    /// Opens the store page where the user can write a review. This is what a button should do. Doesn't throw.
    /// </summary>
    Task OpenReviewPageAsync();
}
