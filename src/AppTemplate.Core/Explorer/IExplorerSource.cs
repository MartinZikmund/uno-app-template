namespace AppTemplate.Core.Explorer;

/// <summary>
/// Where the explorer shell gets its folders and items from, such as a disk or a server. See docs/explorer.md.
/// </summary>
public interface IExplorerSource
{
    /// <summary>
    /// What's in a folder, in the order to show it. Called when somebody opens or expands the folder for the first time, and
    /// again after <see cref="ViewModels.ExplorerViewModel.ReloadAsync"/>. If it throws, people see an error and can try again.
    /// </summary>
    /// <param name="folder"><see langword="null"/> for the top level.</param>
    /// <param name="cancellationToken">Canceled when the window closes.</param>
    Task<List<ExplorerEntry>> GetEntriesAsync(ExplorerFolder? folder, CancellationToken cancellationToken);
}
