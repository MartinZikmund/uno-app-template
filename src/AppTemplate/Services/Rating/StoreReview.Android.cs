using Android.Gms.Extensions;
using Google.Android.Play.Core.Review;

namespace AppTemplate.Services.Rating;

internal sealed partial class StoreReview
{
    // Google Play can only rate what it installed.
    private readonly bool _isFromGooglePlay = GetInstaller() == "com.android.vending";

    private bool HasPrompt => _isFromGooglePlay;

    public Uri? ReviewPage =>
        _isFromGooglePlay ? StoreReviewPage.ForGooglePlay(Android.App.Application.Context.PackageName!) : null;

    public async Task<bool> PromptAsync()
    {
        if (Uno.UI.ContextHelper.Current is not Android.App.Activity activity)
        {
            return false;
        }

        // Both calls throw when Google Play can't handle the request.
        var manager = ReviewManagerFactory.Create(activity);
        var review = await manager.RequestReviewFlow().AsAsync<ReviewInfo>();
        await manager.LaunchReviewFlow(activity, review).AsAsync();
        return true;
    }

    private static string? GetInstaller()
    {
        var context = Android.App.Application.Context;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            return context.PackageManager?.GetInstallSourceInfo(context.PackageName!).InstallingPackageName;
        }

#pragma warning disable CS0618, CA1422 // The replacement needs Android 11.
        return context.PackageManager?.GetInstallerPackageName(context.PackageName!);
#pragma warning restore CS0618, CA1422
    }
}
