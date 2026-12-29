using System.Globalization;
using AppTemplate.Core.Services.Localization;
using AppTemplate.Services.Settings;
using Moq;
using Uno.Extensions.Localization;

namespace AppTemplate.Core.Tests.Fakes;

internal static class FakeLanguages
{
    /// <summary>The choice in an app that has texts in these languages.</summary>
    public static LanguageChoice Choice(IAppPreferences? preferences = null, params string[] languages)
    {
        CultureInfo[] cultures = [.. languages.Select(CultureInfo.GetCultureInfo)];
        return new(
            preferences ?? Mock.Of<IAppPreferences>(),
            Mock.Of<ILocalizationService>(l => l.SupportedCultures == cultures),
            new FakeStringLocalizer(new Dictionary<string, string> { ["SystemLanguage"] = "System default" }));
    }
}
