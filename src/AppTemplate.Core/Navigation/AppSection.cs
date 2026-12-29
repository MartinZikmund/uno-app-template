using AppTemplate.Core.Services;

namespace AppTemplate.Core.Navigation;

/// <summary>
/// One place in the app's navigation. See <see cref="AppSections"/>.
/// </summary>
/// <param name="Section">Stays selected while a page with the same <see cref="NavigationInfoAttribute"/> is open.</param>
/// <param name="TitleKey">Key of the title in Resources.resw.</param>
/// <param name="Glyph">Icon from Segoe Fluent Icons.</param>
/// <param name="Open">Opens the section's page.</param>
/// <param name="IsFooter">Whether it belongs at the end, away from the others, like Settings.</param>
public sealed record AppSection(
    NavigationSection Section,
    string TitleKey,
    string Glyph,
    Action<INavigationService> Open,
    bool IsFooter = false);
