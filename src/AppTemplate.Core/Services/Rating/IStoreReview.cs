namespace AppTemplate.Services.Rating;

/// <summary>What the store this copy of the app came from offers for ratings.</summary>
public interface IStoreReview
{
    /// <summary>
    /// Whether the store's own rating prompt can appear right now. <see langword="false"/> in copies that didn't come
    /// from the store, and while the window isn't visible.
    /// </summary>
    bool CanPrompt { get; }

    /// <summary>The page where people review the app, or <see langword="null"/> without a store or a store id.</summary>
    Uri? ReviewPage { get; }

    /// <summary>
    /// Returns <see langword="false"/> when the store reports an error. <see langword="true"/> doesn't mean that
    /// anything appeared: Apple and Google don't say.
    /// </summary>
    Task<bool> PromptAsync();

    Task<bool> OpenAsync(Uri page);
}
