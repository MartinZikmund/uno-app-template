using System.Globalization;
using Uno.Extensions.Localization;

namespace Template.SelfTests.Fakes;

internal sealed class FakeLocalizationService : ILocalizationService
{
    public CultureInfo[] SupportedCultures { get; } = [new("en")];

    public CultureInfo CurrentCulture => SupportedCultures[0];

    public Task SetCurrentCultureAsync(CultureInfo newCulture) => Task.CompletedTask;
}
