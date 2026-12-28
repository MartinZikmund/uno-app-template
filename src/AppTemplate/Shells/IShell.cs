namespace AppTemplate.Shells;

/// <summary>
/// The navigation around the pages, such as a pane on the left. <see cref="WindowShell"/> puts the registered one under
/// the title bar. See docs/shells.md.
/// </summary>
public interface IShell
{
    /// <summary>
    /// Where pages open. Must stay the same frame at every window width, or a resize would lose the page and the way back.
    /// </summary>
    Frame RootFrame { get; }

    /// <summary>
    /// Raise it after <see cref="RootFrame"/> became another frame. Only for shells that have several, such as one for each tab.
    /// </summary>
    event EventHandler? RootFrameChanged
    {
        add { }
        remove { }
    }

    /// <summary>
    /// Whether the title bar has the names of the app and the page. Turn it off if the shell shows the page's name there itself.
    /// </summary>
    bool ShowsTitle => true;

    /// <summary>
    /// What to show in the middle of the title bar, such as a search box. Heads without a title bar show it above the shell.
    /// </summary>
    UIElement? TitleBarContent => null;
}
