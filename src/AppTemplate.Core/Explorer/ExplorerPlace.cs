namespace AppTemplate.Core.Explorer;

/// <summary>
/// Where somebody is in the folders. The tree, the path and the list all show the same one.
/// </summary>
/// <param name="Folder">The open folder.</param>
/// <param name="Item">The open item in it, if any.</param>
/// <param name="IsPageOpen">
/// Whether an item's page is open, or one that opened from there. A phone then shows it instead of the list.
/// </param>
public sealed record ExplorerPlace(FolderNode Folder, ExplorerItem? Item, bool IsPageOpen);
