using AppTemplate.Core.ViewModels;
using Microsoft.UI.Xaml.Automation;

namespace AppTemplate.Shells;

/// <summary>
/// Shows the app's sections in a <see cref="NavigationView"/>.
/// </summary>
public static class NavigationViewSections
{
    /// <summary>Call it in the shell's constructor.</summary>
    /// <param name="showFooterTitles">Whether sections at the end, such as Settings, have a title or only an icon.</param>
    // Not MenuItemsSource with a template: WinUI then selects the wrong item after PaneDisplayMode changes.
    public static void ShowSections(this NavigationView view, SectionsViewModel sections, bool showFooterTitles = true)
    {
        Dictionary<SectionItem, NavigationViewItem> items = [];
        foreach (var section in sections.MenuItems.Concat(sections.FooterItems))
        {
            var item = CreateItem(section, !section.IsFooter || showFooterTitles);
            items.Add(section, item);
            (section.IsFooter ? view.FooterMenuItems : view.MenuItems).Add(item);
        }

        view.SelectionChanged += (_, args) =>
        {
            if (args.SelectedItem is NavigationViewItem { Tag: SectionItem section })
            {
                sections.Choose(section);
            }
        };

        // Queued, because the page may have refused to be left while NavigationView is still selecting the other section. On
        // Uno, setting it back right then loses the mark beside the item.
        sections.PropertyChanged += (_, _) => view.DispatcherQueue.TryEnqueue(UpdateSelection);
        UpdateSelection();

        void UpdateSelection() => view.SelectedItem = sections.Selected is { } selected ? items[selected] : null;
    }

    private static NavigationViewItem CreateItem(SectionItem section, bool showTitle)
    {
        NavigationViewItem item = new() { Tag = section };
        AutomationProperties.SetAutomationId(item, section.AutomationId);
        AutomationProperties.SetName(item, section.Title);
        FontIcon icon = new() { Glyph = section.Glyph, FontSize = 16 };
        if (showTitle)
        {
            item.Icon = icon;
            item.Content = section.Title;
#if WINDOWS
            // When a hidden pane comes back, WinUI can leave its items laid out for an open one, which cuts the icons off.
            // Setting the icon again corrects that.
            item.Loaded += (_, _) =>
            {
                item.Icon = null;
                item.Icon = icon;
            };
#endif
        }
        else
        {
            // Not as its Icon: an item with nothing else is too small for touch. 44, plus the margins inside.
            item.Content = icon;
            item.MinWidth = 52;
            ToolTipService.SetToolTip(item, section.Title);
        }

        return item;
    }
}
