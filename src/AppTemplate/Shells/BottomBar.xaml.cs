using AppTemplate.Core.ViewModels;
using AppTemplate.Services.Localization;
using Microsoft.UI.Xaml.Automation;
#if HAS_UNO
using Windows.UI.ViewManagement;
#endif

namespace AppTemplate.Shells;

/// <summary>
/// The app's navigation on phones: up to five sections side by side, with "More" for the rest.
/// </summary>
public sealed partial class BottomBar : UserControl
{
    private readonly Dictionary<SectionButton, List<SectionItem>> _buttons = [];

    public BottomBar()
    {
        InitializeComponent();
#if HAS_UNO
        Loaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing += OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding += OnKeyboardChanged;

            // It may have closed while nobody listened.
            MakeWayFor(InputPane.GetForCurrentView());
        };
        Unloaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing -= OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding -= OnKeyboardChanged;
        };
#endif
    }

    /// <summary>Call it in the shell's constructor.</summary>
    /// <param name="choose">Called with the section somebody chose, also if it's open already. Opens it by default.</param>
    public void Initialize(SectionsViewModel sections, Action<SectionItem>? choose = null)
    {
        choose ??= sections.Choose;
        foreach (var section in sections.BottomBarItems)
        {
            var button = AddButton(section.Title, section.Glyph, section.AutomationId, [section]);
            button.Click += (_, _) => choose(section);
        }

        if (sections.MoreItems.Count > 0)
        {
            var button = AddButton(Localizer.Instance["More"], "\uE712", "MoreItem", sections.MoreItems);
            button.Flyout = CreateMoreMenu(sections, choose);
        }

        // Screen readers say "2 of 5".
        foreach (var button in _buttons.Keys)
        {
            AutomationProperties.SetPositionInSet(button, Grid.GetColumn(button) + 1);
            AutomationProperties.SetSizeOfSet(button, _buttons.Count);
        }

        sections.PropertyChanged += (_, _) => UpdateSelection(sections.Selected);
        UpdateSelection(sections.Selected);
    }

    private SectionButton AddButton(string title, string glyph, string automationId, List<SectionItem> sections)
    {
        SectionButton button = new(title, glyph);
        AutomationProperties.SetAutomationId(button, automationId);
        Grid.SetColumn(button, Buttons.ColumnDefinitions.Count);
        Buttons.ColumnDefinitions.Add(new());
        Buttons.Children.Add(button);
        _buttons.Add(button, sections);
        return button;
    }

    private static MenuFlyout CreateMoreMenu(SectionsViewModel sections, Action<SectionItem> choose)
    {
        MenuFlyout menu = new();
        foreach (var section in sections.MoreItems)
        {
            MenuFlyoutItem item = new()
            {
                Text = section.Title,
                Icon = new FontIcon { Glyph = section.Glyph },
                // 44, plus the margins inside
                MinHeight = 48,
            };
            AutomationProperties.SetAutomationId(item, section.AutomationId);
            item.Click += (_, _) => choose(section);
            menu.Items.Add(item);
        }

        return menu;
    }

    private void UpdateSelection(SectionItem? selected)
    {
        foreach (var (button, sections) in _buttons)
        {
            button.IsSelected = selected is not null && sections.Contains(selected);
        }
    }

#if HAS_UNO
    // The on-screen keyboard leaves little room for the page, so the bar makes way. With a hardware keyboard, Android
    // reports its navigation bar as one too, hence the minimum height.
    private void MakeWayFor(InputPane keyboard)
        => Buttons.Visibility = keyboard.OccludedRect.Height > 120 ? Visibility.Collapsed : Visibility.Visible;

    private void OnKeyboardChanged(InputPane sender, InputPaneVisibilityEventArgs args) => MakeWayFor(sender);
#endif
}
