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
        var second = Root.LoadAsync();
        Root.IsLoading.Should().BeTrue();

        source.SetResult();
        await Task.WhenAll(first, second);

        _explorer.Loaded.Should().ContainSingle();
        Root.HasEntries.Should().BeTrue();
        Root.IsLoading.Should().BeFalse();
    }

    [TestMethod]
    public async Task LoadAsync_AgainWhileLoading_LoadsOnceMoreForTheChange()
    {
        TaskCompletionSource source = new();
        _explorer.BeforeLoading = () => source.Task;
        var first = Root.LoadAsync();

        _explorer.Contents[""] = [Item("new")];
        var second = Root.LoadAsync(again: true);
        var third = Root.LoadAsync(again: true);
        source.SetResult();
        await Task.WhenAll(first, second, third);

        _explorer.Loaded.Should().Equal("", "");
        Root.Entries.Select(entry => entry.Id).Should().Equal("new");
        Root.State.Should().Be(FolderState.Loaded);
    }

    [TestMethod]
    public async Task LoadAsync_AgainWhileLoading_ShowsTheFirstResultMeanwhile()
    {
        TaskCompletionSource first = new();
        TaskCompletionSource second = new();
        _explorer.BeforeLoading = () => first.Task;
        var loading = Root.LoadAsync();
        _ = Root.LoadAsync(again: true);

        _explorer.BeforeLoading = () => second.Task;
        first.SetResult();

        Root.HasEntries.Should().BeTrue();
        Root.IsLoading.Should().BeFalse();
        loading.IsCompleted.Should().BeFalse("the change isn't in there yet");
        second.SetResult();
        await loading;
    }

    [TestMethod]
    public async Task LoadAsync_FolderIsGoneAndMoreChangesCome_KeepsItsNodeUntilTheLastResult()
    {
        await Root.LoadAsync();
        var folder = Root.Folders[0];
        TaskCompletionSource first = new();
        TaskCompletionSource second = new();
        _explorer.Contents[""] = [Folder("new")];
        _explorer.BeforeLoading = () => first.Task;
        var loading = Root.LoadAsync(again: true);
        _ = Root.LoadAsync(again: true);

        _explorer.BeforeLoading = () => second.Task;
        first.SetResult();

        Root.Entries.Select(entry => entry.Id).Should().Equal("new");
        Root.Folders.Select(node => node.Folder.Id).Should().Equal("a", "empty", "new");
        folder.IsRemoved.Should().BeFalse("the next result may have it again");

        second.SetResult();
        await loading;
        Root.Folders.Select(node => node.Folder.Id).Should().Equal("new");
        folder.IsRemoved.Should().BeTrue();
    }

    [TestMethod]
    public void LoadAsync_SourceReportsAChangeWhileItLoads_DoesNotLoadWithoutAPause()
    {
        _explorer.BeforeLoading = () =>
        {
            if (_explorer.Loaded.Count < 100)
            {
                _ = Root.LoadAsync(again: true);
            }

            return Task.CompletedTask;
        };

        _ = Root.LoadAsync();

        _explorer.Loaded.Should().ContainSingle();
        Root.HasEntries.Should().BeTrue();
        _explorer.ViewModel.Dispose();
    }

    [TestMethod]
    public async Task LoadAsync_AgainWhileLoadingFails_ShowsWhatTheLastTryGets()
    {
        TaskCompletionSource source = new();
        _explorer.BeforeLoading = () => source.Task;
        var first = Root.LoadAsync();
        var second = Root.LoadAsync(again: true);

        _explorer.BeforeLoading = () => Task.CompletedTask;
        source.SetException(new IOException("offline"));
        await Task.WhenAll(first, second);

        Root.HasFailed.Should().BeFalse();
        Root.HasEntries.Should().BeTrue();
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
    [DataRow(true)]
    [DataRow(false)]
    public async Task LoadAsync_EntryIsMissingOrHasNoId_CanBeTriedAgain(bool isMissing)
    {
        var good = _explorer.Contents[""];
        _explorer.Contents[""] = [.. good, isMissing ? null! : Item(null!)];

        await Root.LoadAsync();
        Root.HasFailed.Should().BeTrue();
        Root.HasEntries.Should().BeFalse();

        _explorer.Contents[""] = good;
        await Root.LoadAsync();
        Root.HasFailed.Should().BeFalse();
        Root.HasEntries.Should().BeTrue();
    }

    [TestMethod]
    public async Task LoadAsync_TwoFoldersWithTheSameId_AreOneInTheTree()
    {
        _explorer.Contents[""] = [Folder("a"), Folder("a"), Folder("b")];

        await Root.LoadAsync();
        Root.Folders.Select(folder => folder.Folder.Id).Should().Equal("a", "b");

        await Root.LoadAsync(again: true);
        Root.Folders.Select(folder => folder.Folder.Id).Should().Equal("a", "b");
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
}
