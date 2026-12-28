namespace AppTemplate.Services.Rating;

/// <summary>
/// Builds the address of each store's review page. A missing or malformed id gives <see langword="null"/>, which hides
/// the link instead of opening a broken one.
/// </summary>
public static class StoreReviewPage
{
    /// <param name="appStoreId">The numeric Apple ID from App Store Connect.</param>
    public static Uri? ForAppStore(string? appStoreId) =>
        appStoreId?.Trim() is { Length: > 0 } id && id.All(char.IsAsciiDigit)
            ? new($"https://apps.apple.com/app/id{id}?action=write-review")
            : null;

    /// <param name="productId">The 12-character Store ID from Partner Center.</param>
    public static Uri? ForMicrosoftStore(string? productId) =>
        productId?.Trim() is { Length: 12 } id && id.All(char.IsAsciiLetterOrDigit)
            ? new($"ms-windows-store://review/?ProductId={id}")
            : null;

    public static Uri ForGooglePlay(string packageName) =>
        new($"https://play.google.com/store/apps/details?id={packageName}");
}
