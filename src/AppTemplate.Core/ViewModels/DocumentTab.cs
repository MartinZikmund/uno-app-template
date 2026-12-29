using System.ComponentModel;
using Microsoft.UI.Xaml.Navigation;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// An open tab, with a page and a way back of its own. See <see cref="TabsViewModel"/>.
/// </summary>
public sealed partial class DocumentTab : ObservableObject
{
    private const string DocumentGlyph = "\uE8A5";

    private readonly Action<DocumentTab> _close;

    // How many pages are on the way back from each page that was opened for Key, and from the open one. -1 without a page.
    private readonly HashSet<int> _keyDepths = [];
    private int _depth = -1;

    internal DocumentTab(object? key, Action<DocumentTab> close)
    {
        Key = key;
        _close = close;
    }

    /// <summary>The title of the open page, or of its section when the page has none.</summary>
    public string Title => Page?.PageTitle is { Length: > 0 } title ? title : Section?.Title ?? "";

    public string Glyph => Section?.Glyph ?? DocumentGlyph;

    /// <summary>What the tab was opened for, if it should be opened only once.</summary>
    internal object? Key { get; }

    /// <summary>Whether the tab shows a page that was opened for <see cref="Key"/>, and hasn't moved on to another one.</summary>
    internal bool ShowsKeyPage => _keyDepths.Contains(_depth);

    /// <summary>How many times a new page opened in the tab.</summary>
    internal int PagesOpened { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    internal partial ViewModelBase? Page { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Glyph))]
    internal partial SectionItem? Section { get; set; }

    /// <summary>The shell calls this after each navigation in the tab.</summary>
    /// <param name="backStackDepth">How many pages are on the way back now.</param>
    /// <param name="mode">Whether it's a new page, or one that people went back or forward to.</param>
    public void OnNavigated(int backStackDepth, NavigationMode mode)
    {
        var isNew = mode == NavigationMode.New;
        if (backStackDepth != _depth + (mode == NavigationMode.Back ? -1 : 1))
        {
            // The app changed the way back, so there's no telling where those pages are.
            _keyDepths.Clear();
        }
        else if (isNew)
        {
            // It takes the place of the pages that people could go forward to.
            _keyDepths.RemoveWhere(depth => depth >= backStackDepth);
        }

        _depth = backStackDepth;
        PagesOpened += isNew ? 1 : 0;
    }

    /// <summary>The open page is the one for <see cref="Key"/>.</summary>
    internal void AddKeyPage() => _keyDepths.Add(_depth);

    [RelayCommand]
    private void Close() => _close(this);

    // The title can change while another tab is open, so the tab follows its page itself.
    partial void OnPageChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnPagePropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnPagePropertyChanged;
        }
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModelBase.PageTitle))
        {
            OnPropertyChanged(nameof(Title));
        }
    }
}
