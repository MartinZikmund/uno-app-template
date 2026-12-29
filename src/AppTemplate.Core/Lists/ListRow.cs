namespace AppTemplate.Core.Lists;

/// <summary>
/// A row of the list. It's still the same one after a reload, so it keeps the focus and the selection.
/// </summary>
public sealed partial class ListRow(ListEntry entry) : ObservableObject
{
    public string Id { get; } = entry.Id;

    [ObservableProperty]
    public partial ListEntry Entry { get; set; } = entry;

    /// <summary>Screen readers say this.</summary>
    public override string ToString() => Entry.HasText ? $"{Entry.Title}, {Entry.Text}" : Entry.Title;
}
