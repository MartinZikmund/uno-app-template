using AppTemplate.Services.Settings;
using Microsoft.UI.Xaml;

namespace AppTemplate.Core.Tests.Services.Data;

internal sealed class FakeAppPreferences : IAppPreferences
{
    public int DataVersion { get; set; }

    public bool FirstStart { get; set; }

    public int LaunchCount { get; set; }

    //#if (rating)
    public bool OfferUserRating { get; set; }

    //#endif
    public ElementTheme Theme { get; set; } = ElementTheme.Default;
    //#if (languagePicker)

    public string Language { get; set; } = "";
    //#endif
    //#if (mailShell)

    public double ListWidth { get; set; }
    //#endif
}
