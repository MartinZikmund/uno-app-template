using AppTemplate.Core.Explorer;
using AwesomeAssertions;
using static AppTemplate.Core.Tests.Explorer.FakeExplorer;

namespace AppTemplate.Core.Tests.Explorer;

[TestClass]
public class FolderNodeTests
{
    private readonly FakeExplorer _explorer = new() { Contents = { [""] = [Folder("a"), Item("x"), Folder("empty", hasFolders: false)] } };

    private FolderNode Root => _explorer.ViewModel.Root;

    [TestMethod]
    public async Task LoadAsync_Twice_LoadsOnce()
    {
        await Root.LoadAsync();
        await Root.LoadAsync();

        _explorer.Loaded.Should().Equal("");
        Root.Entries.Should().HaveCount(3);
        Root.Folders.Select(folder => folder.Folder.Id).Should().Equal("a", "empty");
    }

    [TestMethod]
    public async Task LoadAsync_WhileLoading_WaitsForTheSameResult()
    {
        TaskCompletionSource source = new();
        _explorer.BeforeLoading = () => source.Task;

        var first = Root.LoadAsync();
        var second = Root.LoadAsync(again: true);
        Root.IsLoading.Should().BeTrue();

        source.SetResult();
        await Task.WhenAll(first, second);

        _explorer.Loaded.Should().ContainSingle();
        Root.HasEntries.Should().BeTrue();
        Root.IsLoading.Should().BeFalse();
    }

    [TestMethod]
    public async Task LoadAsync_SourceFails_CanBeTriedAgain()
    {
        _explorer.BeforeLoading = () => throw new IOException("offline");

        await Root.LoadAsync();
        Root.HasFailed.Should().BeTrue();
        Root.IsEmpty.Should().BeFalse("that would say that there's nothing in it");

        _explorer.BeforeLoading = () => Task.CompletedTask;
        await Root.LoadAsync();
        Root.HasFailed.Should().BeFalse();
        Root.HasEntries.Should().BeTrue();
    }

    [TestMethod]
    public async Task LoadAsync_AgainAndItFails_ShowsTheErrorInsteadOfTheOldList()
    {
        await Root.LoadAsync();
        var folder = Root.Folders[0];
        _explorer.BeforeLoading = () => throw new IOException("offline");

        await Root.LoadAsync(again: true);

        Root.HasFailed.Should().BeTrue();
        Root.HasEntries.Should().BeFalse();
        Root.Folders.Should().Contain(folder, "the tree can still show it");
    }

    [TestMethod]
    public async Task LoadAsync_Again_KeepsTheListUntilTheNewOneIsThere()
    {
        await Root.LoadAsync();
        TaskCompletionSource source = new();
        _explorer.BeforeLoading = () => source.Task;

        var loading = Root.LoadAsync(again: true);

        Root.HasEntries.Should().BeTrue();
        Root.IsLoading.Should().BeFalse();
        source.SetResult();
        await loading;
    }

    [TestMethod]
    public async Task LoadAsync_Again_KeepsTheNodesOfFoldersThatAreStillThere()
    {
        await Root.LoadAsync();
        var folder = Root.Folders[0];
        _explorer.Contents[""] = [Folder("new"), new ExplorerFolder("a", "New name")];

        await Root.LoadAsync(again: true);

        Root.Folders[1].Should().BeSameAs(folder, "the tree would close it otherwise");
        folder.Folder.Title.Should().Be("New name");
    }

    [TestMethod]
    public async Task CanExpand_FollowsTheSourceUntilTheFolderIsLoaded()
    {
        await Root.LoadAsync();

        Root.Folders[1].CanExpand.Should().BeFalse("the source said that there are no folders in it");
        Root.Folders[0].CanExpand.Should().BeTrue();

        await Root.Folders[0].LoadAsync();
        Root.Folders[0].CanExpand.Should().BeFalse("there are none");
        Root.Folders[0].IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    public async Task SampleFolders_EveryIdIsThereOnce()
    {
        SampleFolders sample = new(new Fakes.FakeStringLocalizer());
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
