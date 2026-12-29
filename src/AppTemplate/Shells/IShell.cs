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
    /// What to show in the middle of the title bar, such as a search box. Heads without a title bar show it above the shell.
    /// </summary>
    UIElement? TitleBarContent => null;

    /// <summary>
    /// What to show at the end of the title bar, such as a Settings button. A long app name is shortened to make room for it,
    /// but not next to <see cref="TitleBarContent"/>. Heads without a title bar don't use it, so there the shell has to show
    /// the same itself.
    /// </summary>
    UIElement? TitleBarEnd => null;
}
