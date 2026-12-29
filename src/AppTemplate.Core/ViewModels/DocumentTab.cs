using System.ComponentModel;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// An open tab, with a page and a way back of its own. See <see cref="TabsViewModel"/>.
/// </summary>
public sealed partial class DocumentTab : ObservableObject
{
    private const string DocumentGlyph = "\uE8A5";

    private readonly Action<DocumentTab> _close;

    internal DocumentTab(object? key, Action<DocumentTab> close)
    {
        Key = key;
        _close = close;
    }

    /// <summary>The title of the open page, or of its section when the page has none.</summary>
    public string Title => Page?.PageTitle is { Length: > 0 } title ? title : Section?.Title ?? "";

    public string Glyph => Section?.Glyph ?? DocumentGlyph;

    /// <summary>Which page the tab shows: its type and its parameter. The shell sets it after each navigation.</summary>
    public object? Location { get; set; }

    /// <summary>What the tab was opened for, if it should be opened only once.</summary>
    internal object? Key { get; }

    /// <summary>The <see cref="Location"/> of the page that <see cref="Key"/> stands for.</summary>
    internal object? KeyLocation { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    internal partial ViewModelBase? Page { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Glyph))]
    internal partial SectionItem? Section { get; set; }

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
