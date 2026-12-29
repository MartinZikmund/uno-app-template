namespace AppTemplate.Core.Commands;

/// <summary>
/// A menu such as "File".
/// </summary>
/// <param name="id">A name in English, so that UI tests find the menu in every language.</param>
/// <param name="groups">The commands. A line separates one group from the next.</param>
public sealed class AppMenu(string id, string title, params List<List<AppCommand>> groups)
{
    public string Id => id;

    public string Title => title;

    public List<List<AppCommand>> Groups => groups;

    /// <summary>The menu without the commands of pages that aren't open, and without the groups that leaves empty.</summary>
    internal AppMenu WithoutMissing() =>
        new(Id, Title, [.. Groups.Select(group => group.Where(command => command.Command is not null).ToList()).Where(group => group.Count > 0)]);
}
