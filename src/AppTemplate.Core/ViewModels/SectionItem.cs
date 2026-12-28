using AppTemplate.Core.Navigation;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// An <see cref="AppSection"/> with its title in the user's language.
/// </summary>
public sealed partial class SectionItem(AppSection section, string title)
{
    public NavigationSection Section => section.Section;

    public string Title => title;

    public string Glyph => section.Glyph;

    public bool IsFooter => section.IsFooter;

    /// <summary>Lets UI tests find the item, such as "SettingsItem", in every shell and language.</summary>
    public string AutomationId => $"{Section}Item";

    internal AppSection Definition => section;
}
