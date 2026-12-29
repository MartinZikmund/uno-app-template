using AppTemplate.Core.Explorer;
using AppTemplate.Core.Tests.Fakes;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Explorer;

[TestClass]
public class SampleFoldersTests
{
    [TestMethod]
    public async Task GetEntriesAsync_AllFolders_EveryIdIsThereOnce()
    {
        SampleFolders sample = new(new FakeStringLocalizer());
        List<string> ids = [];

        await Collect(null);

        ids.Should().HaveCountGreaterThan(5).And.OnlyHaveUniqueItems();

        async Task Collect(ExplorerFolder? folder)
        {
            foreach (var entry in await sample.GetEntriesAsync(folder, CancellationToken.None))
            {
                ids.Add(entry.Id);
                if (entry is ExplorerFolder inner)
                {
                    await Collect(inner);
                }
            }
        }
    }
}
