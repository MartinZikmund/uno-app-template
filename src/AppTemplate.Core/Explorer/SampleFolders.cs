using AppTemplate.Core.ViewModels;

namespace AppTemplate.Core.Explorer;

/// <summary>
/// Made-up folders, so that a new app has something to show. Replace them with your own <see cref="IExplorerSource"/>.
/// See docs/explorer.md.
/// </summary>
public sealed class SampleFolders(IStringLocalizer localizer) : IExplorerSource
{
    public Task<List<ExplorerEntry>> GetEntriesAsync(ExplorerFolder? folder, CancellationToken cancellationToken)
    {
        List<ExplorerEntry> entries = folder?.Id switch
        {
            null =>
            [
                new ExplorerFolder("trips", localizer["SampleTrips"]),
                new ExplorerFolder("recipes", localizer["SampleRecipes"], hasFolders: false),
                new ExplorerFolder("archive", localizer["SampleArchive"], hasFolders: false),
            ],
            "trips" =>
            [
                new ExplorerFolder("mountains", localizer["SampleMountains"], hasFolders: false),
                Item("packing", localizer["SamplePackingList"]),
                Item("tickets", localizer["SampleTickets"]),
            ],
            "mountains" => [Item("itinerary", localizer["SampleItinerary"]), Item("huts", localizer["SampleHuts"])],
            "recipes" => [Item("pancakes", localizer["SamplePancakes"]), Item("soup", localizer["SampleTomatoSoup"])],
            _ => [],
        };
        return Task.FromResult(entries);
    }

    private static ExplorerItem Item(string id, string title) =>
        new(id, title, "\uE8A5", navigation => navigation.Navigate<SampleItemViewModel>(title));
}
