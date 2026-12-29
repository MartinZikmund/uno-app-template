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
    /// Whether the shell reaches every edge of the window, also behind the title bar and a phone's notch. It then keeps
    /// its own parts clear of them.
    /// </summary>
    bool FillsWindow => false;

    /// <summary>
    /// Tells a shell that <see cref="FillsWindow"/> how much the title bar covers. Zero in full screen, and without one.
    /// </summary>
    void OnTitleBarHeightChanged(double height)
    {
    }
}
