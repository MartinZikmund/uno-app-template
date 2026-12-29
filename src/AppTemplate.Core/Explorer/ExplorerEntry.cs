using AppTemplate.Core.Services;

namespace AppTemplate.Core.Explorer;

/// <summary>
/// A line in the list: an <see cref="ExplorerFolder"/> or an <see cref="ExplorerItem"/>.
/// </summary>
/// <param name="id">Unique among everything in the folders, and the same after a reload.</param>
/// <param name="title">In the user's language.</param>
/// <param name="glyph">Icon from Segoe Fluent Icons.</param>
public abstract class ExplorerEntry(string id, string title, string glyph)
{
    public string Id => id;

    public string Title => title;

    public string Glyph => glyph;
}

/// <summary>
/// Something with other folders and items in it.
/// </summary>
/// <param name="hasFolders">
/// Pass <see langword="false"/> if you know that there are no folders inside. The tree then has no arrow in front of it.
/// </param>
public class ExplorerFolder(string id, string title, string glyph = "\uE8B7", bool hasFolders = true) : ExplorerEntry(id, title, glyph)
{
    public bool HasFolders => hasFolders;
}

/// <summary>
/// Something that opens a page.
/// </summary>
/// <param name="open">Opens the page, such as <c>navigation => navigation.Navigate&lt;NoteViewModel&gt;(id)</c>.</param>
public class ExplorerItem(string id, string title, string glyph, Action<INavigationService> open) : ExplorerEntry(id, title, glyph)
{
    public Action<INavigationService> Open => open;
}
