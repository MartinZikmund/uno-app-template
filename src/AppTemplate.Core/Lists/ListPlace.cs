namespace AppTemplate.Core.Lists;

/// <summary>
/// Where somebody is in a section with a list.
/// </summary>
/// <param name="List">The section's list.</param>
/// <param name="ItemId">
/// The open item. <see langword="null"/> if none is, or if its page wasn't opened from the list, so nobody knows which one it is.
/// </param>
/// <param name="IsPageOpen">
/// Whether an item's page is open, or one that opened from there. A phone then shows it instead of the list.
/// </param>
public sealed record ListPlace(SectionList List, string? ItemId, bool IsPageOpen);
