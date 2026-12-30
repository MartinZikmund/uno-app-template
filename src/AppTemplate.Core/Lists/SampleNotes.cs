using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;

namespace AppTemplate.Core.Lists;

/// <summary>
/// Made-up notes, so that a new app has something to show. Replace them with your own <see cref="IListSource"/>.
/// See docs/lists.md.
/// </summary>
public sealed class SampleNotes(IStringLocalizer localizer) : IListSource
{
    public NavigationSection Section => NavigationSection.Notes;

    public Task<List<ListEntry>> GetEntriesAsync(CancellationToken cancellationToken) => Task.FromResult<List<ListEntry>>(
    [
        Note("trip", localizer["SampleNoteTrip"], localizer["SampleNoteTripText"]),
        Note("garden", localizer["SampleNoteGarden"], localizer["SampleNoteGardenText"]),
        Note("books", localizer["SampleNoteBooks"], localizer["SampleNoteBooksText"]),
        Note("gifts", localizer["SampleNoteGifts"], localizer["SampleNoteGiftsText"]),
        Note("pancakes", localizer["SampleNotePancakes"], localizer["SampleNotePancakesText"]),
    ]);

    private static ListEntry Note(string id, string title, string text) =>
        new(id, title, text, navigation => navigation.Navigate<SampleNoteViewModel>(title));
}
