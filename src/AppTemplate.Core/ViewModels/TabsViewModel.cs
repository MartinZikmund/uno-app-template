using System.Collections.ObjectModel;
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The open tabs. A view model that opens something in a tab of its own gets this injected. See docs/document-tabs.md.
/// </summary>
public partial class TabsViewModel : ObservableObject
{
    private readonly SectionsViewModel _sections;
    private readonly INavigationService _navigationService;
    private readonly WindowShellViewModel _window;

    public TabsViewModel(SectionsViewModel sections, INavigationService navigationService, WindowShellViewModel window)
    {
        _sections = sections;
        _navigationService = navigationService;
        _window = window;

        // Navigation always happens in the active tab.
        _window.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WindowShellViewModel.CurrentPage))
            {
                Active.Page = _window.CurrentPage;
            }
        };
        _sections.PropertyChanged += (_, _) => Active.Section = _sections.Selected;

        // Empty until the window opens the app's first page in it.
        Active = Add(key: null);
    }

    /// <summary>In the order on the screen. Dragging a tab changes it.</summary>
    public ObservableCollection<DocumentTab> Tabs { get; } = [];

    [ObservableProperty]
    public partial DocumentTab Active { get; private set; }

    /// <summary>Every section, for a menu.</summary>
    public IEnumerable<SectionItem> Sections => _sections.MenuItems.Concat(_sections.FooterItems);

    /// <summary>The sections with a button of their own, such as Settings.</summary>
    public IEnumerable<SectionItem> FooterSections => _sections.FooterItems;

    /// <summary>Whether a menu has anything to add to the new tab button and the buttons of the footer sections.</summary>
    public bool NeedsMenu => _sections.MenuItems.Count > 1;

    public ITabsView? View { get; set; }

    /// <summary>Opens the app's first section in a new tab.</summary>
    [RelayCommand]
    public void NewTab() => Open(_sections.First.Definition.Open);

    /// <summary>
    /// Opens a page in a new tab. If that fails, the tab before it is open again, and the exception goes on to the caller.
    /// </summary>
    /// <param name="open">Navigates to the page. If it doesn't, there's no new tab.</param>
    /// <param name="key">
    /// What the page shows, such as a file's path. If a tab with an equal key is open, it's used instead. When that one has
    /// moved on to another page, this one opens there again, with a way back.
    /// </param>
    public void Open(Action<INavigationService> open, object? key = null)
    {
        var existing = key is null ? null : Tabs.FirstOrDefault(tab => key.Equals(tab.Key));
        if (existing is { ShowsKeyPage: true })
        {
            Activate(existing);
            return;
        }

        //#if (rating)
        _window.SkipNextRating = existing is null;
        //#endif
        var previous = Active;
        var tab = existing ?? Add(key);
        var pagesBefore = tab.PagesOpened;
        Active = tab;
        try
        {
            open(_navigationService);
        }
        catch
        {
            GoBackToPrevious();
            throw;
        }

        if (tab.PagesOpened > pagesBefore)
        {
            tab.AddKeyPage();
        }
        else if (existing is null)
        {
            GoBackToPrevious();
        }

        // If nothing opened in a tab that was there before, its page refused to be left. It may ask about unsaved changes, so
        // people should see it.
        void GoBackToPrevious()
        {
            //#if (rating)
            _window.SkipNextRating = tab != previous;
            //#endif
            Active = previous;
            if (existing is null)
            {
                Remove(tab);
            }
        }
    }

    /// <summary>Opens the first section in a new tab, and every other one in the tab that has it already, if there is one.</summary>
    public void OpenSection(SectionItem section)
    {
        if (section == _sections.First)
        {
            NewTab();
            return;
        }

        Open(section.Definition.Open, key: section.Section);
    }

    public void Activate(DocumentTab tab)
    {
        // A tab that is being dragged isn't in the list for a moment.
        if (Tabs.Contains(tab))
        {
            Active = tab;
        }
    }

    /// <summary>Switches to the tab at a place in the row, which starts at 0. Does nothing when there are fewer.</summary>
    public void ActivateAt(int index)
    {
        if (index >= 0 && index < Tabs.Count)
        {
            Active = Tabs[index];
        }
    }

    /// <summary>Switches to the tab <paramref name="step"/> places further, and starts over at the end.</summary>
    public void ActivateNext(int step = 1) =>
        ActivateAt((Tabs.IndexOf(Active) + step + Tabs.Count) % Tabs.Count);

    /// <summary>
    /// Every way to close a tab ends up here. The last one closes the window, or makes way for a new tab where an app can't
    /// close its window.
    /// </summary>
    public void Close(DocumentTab tab)
    {
        var index = Tabs.IndexOf(tab);
        if (index < 0)
        {
            return;
        }

        if (Tabs.Count == 1)
        {
            if (View?.TryCloseWindow() == true)
            {
                return;
            }

            NewTab();
            if (Tabs.Count == 1)
            {
                // Nothing opened in it, so this one has to stay.
                return;
            }
        }

        if (tab == Active)
        {
            //#if (rating)
            // People often close several tabs in a row.
            _window.SkipNextRating = true;
            //#endif
            ActivateAt(index < Tabs.Count - 1 ? index + 1 : index - 1);
        }

        Remove(tab);
    }

    // A page can open another tab in its OnNavigatedTo, before the window knows the page. So its own tab gets it here.
    partial void OnActiveChanging(DocumentTab value)
    {
        if (Active is { Page: null } tab)
        {
            tab.Page = View?.GetPage(tab);
        }
    }

    partial void OnActiveChanged(DocumentTab value) => _window.ShowPage(value.Page);

    private DocumentTab Add(object? key)
    {
        DocumentTab tab = new(key, Close);
        Tabs.Add(tab);
        return tab;
    }

    private void Remove(DocumentTab tab)
    {
        Tabs.Remove(tab);
        tab.Page = null;
        View?.RemovePages(tab);
    }
}

/// <summary>What <see cref="TabsViewModel"/> needs from the shell that shows it.</summary>
public interface ITabsView
{
    /// <summary>Returns <see langword="false"/> where an app can't close its window, such as on phones.</summary>
    bool TryCloseWindow();

    /// <summary>The page that the tab's frame shows, or <see langword="null"/> without one.</summary>
    ViewModelBase? GetPage(DocumentTab tab);

    /// <summary>Lets go of a closed tab's pages.</summary>
    void RemovePages(DocumentTab tab);
}
