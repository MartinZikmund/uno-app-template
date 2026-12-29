using AppTemplate.Core.Navigation;

namespace AppTemplate.Core.Lists;

/// <summary>
/// Where the list of a section comes from, such as a database or a server. Register one for each section that has a list.
/// See docs/lists.md.
/// </summary>
public interface IListSource
{
    /// <summary>The section that has this list next to its pages.</summary>
    NavigationSection Section { get; }

    /// <summary>
    /// What's in the list, in the order to show it. Called when somebody opens the section for the first time, and again after
    /// <see cref="ViewModels.ListsViewModel.ReloadAsync"/>. If it throws, people see an error and can try again.
    /// </summary>
    /// <param name="cancellationToken">Canceled when the window closes.</param>
    Task<List<ListEntry>> GetEntriesAsync(CancellationToken cancellationToken);
}
