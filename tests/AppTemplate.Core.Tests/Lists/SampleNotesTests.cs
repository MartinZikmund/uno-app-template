using AppTemplate.Core.Lists;
using AppTemplate.Core.Tests.Fakes;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Lists;

[TestClass]
public class SampleNotesTests
{
    [TestMethod]
    public async Task GetEntriesAsync_AllNotes_EveryIdIsThereOnce()
    {
        SampleNotes sample = new(new FakeStringLocalizer());

        var notes = await sample.GetEntriesAsync(CancellationToken.None);

        notes.Select(note => note.Id).Should().HaveCountGreaterThan(3).And.OnlyHaveUniqueItems();
    }
}
