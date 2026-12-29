using System.Windows.Input;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Core.Commands;

/// <summary>
/// Something people can do in the app, with everything a menu or a button needs to show it.
/// </summary>
public sealed class AppCommand
{
    private readonly Func<ViewModelBase?, ICommand?> _find;

    /// <param name="id">A name in English, so that UI tests find the command in every language.</param>
    /// <param name="glyph">An icon from Segoe Fluent Icons. Only the bars show it, so a command that's just in a menu needs none.</param>
    public AppCommand(string id, string title, ICommand command, string glyph = "", Shortcut? shortcut = null)
        : this(id, title, _ => command, glyph, shortcut)
    {
    }

    private AppCommand(string id, string title, Func<ViewModelBase?, ICommand?> find, string glyph, Shortcut? shortcut)
    {
        _find = find;
        Id = id;
        Title = title;
        Glyph = glyph;
        Shortcut = shortcut;
        Command = find(null);
    }

    public string Id { get; }

    public string Title { get; }

    public string Glyph { get; }

    public Shortcut? Shortcut { get; }

    /// <summary>What it runs, or <see langword="null"/> while the page it belongs to isn't open.</summary>
    public ICommand? Command { get; private set; }

    /// <summary>The section it opens. The menu marks it while it's the open one.</summary>
    public SectionItem? Section { get; init; }

    /// <summary>
    /// A command of one page. It's in the menus and bars only while that page is open.
    /// </summary>
    /// <typeparam name="TPage">The page's view model, or an interface that several of them have.</typeparam>
    public static AppCommand ForPage<TPage>(string id, string title, Func<TPage, ICommand> find, string glyph = "", Shortcut? shortcut = null)
        where TPage : class
        => new(id, title, page => page is TPage typedPage ? find(typedPage) : null, glyph, shortcut);

    /// <summary>Takes the command from the open page. Returns whether that changed anything.</summary>
    internal bool Follow(ViewModelBase? page)
    {
        var command = _find(page);
        var isChanged = command != Command;
        Command = command;
        return isChanged;
    }
}
