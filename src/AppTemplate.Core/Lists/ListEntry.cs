using AppTemplate.Core.Services;

namespace AppTemplate.Core.Lists;

/// <summary>
/// One item in the list of a section. To show more than two lines of text, derive from it, as docs/lists.md describes.
/// </summary>
/// <param name="id">Unique in the list, and the same after a reload.</param>
/// <param name="title">In the user's language.</param>
/// <param name="text">The line below the title, such as the first words of a note. Empty for none.</param>
/// <param name="open">Opens the page, such as <c>navigation => navigation.Navigate&lt;NoteViewModel&gt;(id)</c>.</param>
public class ListEntry(string id, string title, string text, Action<INavigationService> open)
{
    public string Id => id;

    public string Title => title;

    public string Text => text;

    public bool HasText => text.Length > 0;

    public Action<INavigationService> Open => open;
}
