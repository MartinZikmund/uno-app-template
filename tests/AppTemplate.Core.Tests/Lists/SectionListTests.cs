using System.Collections.Specialized;
using AppTemplate.Core.Lists;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static AppTemplate.Core.Tests.Lists.FakeLists;

namespace AppTemplate.Core.Tests.Lists;

[TestClass]
public class SectionListTests
{
    private readonly FakeLists _lists = new() { Entries = [Entry("a"), Entry("b"), Entry("c")] };
    private readonly SectionList _list;

    public SectionListTests() => _list = new(_lists, NullLogger.Instance, CancellationToken.None);

    private IEnumerable<string> Shown => _list.Rows.Select(row => row.Id);

    [TestMethod]
    public async Task LoadAsync_Twice_LoadsOnce()
    {
        await _list.LoadAsync();
        await _list.LoadAsync();

        _lists.TimesLoaded.Should().Be(1);
        Shown.Should().Equal("a", "b", "c");
    }

    [TestMethod]
    public async Task LoadAsync_WhileLoading_WaitsForTheSameResult()
    {
        TaskCompletionSource source = new();
        _lists.BeforeLoading = () => source.Task;

        var first = _list.LoadAsync();
        var second = _list.LoadAsync();
        _list.IsLoading.Should().BeTrue();

        source.SetResult();
        await Task.WhenAll(first, second);

        _lists.TimesLoaded.Should().Be(1);
        _list.IsLoading.Should().BeFalse();
    }

    [TestMethod]
    public async Task LoadAsync_AgainWhileLoading_LoadsOnceMoreAndEndsWithTheNewest()
    {
        TaskCompletionSource source = new();
        _lists.BeforeLoading = () => source.Task;
        var first = _list.LoadAsync();

        _lists.Entries = [Entry("new")];
        var second = _list.LoadAsync(again: true);
        var third = _list.LoadAsync(again: true);
        source.SetResult();
        await Task.WhenAll(first, second, third);

        _lists.TimesLoaded.Should().Be(2);
        Shown.Should().Equal("new");
        _list.State.Should().Be(ListState.Loaded);
    }

    [TestMethod]
    public async Task LoadAsync_AgainWhileLoading_ShowsTheFirstResultMeanwhile()
    {
        TaskCompletionSource first = new();
        TaskCompletionSource second = new();
        _lists.BeforeLoading = () => first.Task;
        var loading = _list.LoadAsync();
        _ = _list.LoadAsync(again: true);
        var wasLoading = true;
        _list.PropertyChanged += (_, e) => wasLoading = e.PropertyName == nameof(_list.IsLoading) ? _list.IsLoading : wasLoading;

        _lists.BeforeLoading = () => second.Task;
        first.SetResult();

        Shown.Should().Equal("a", "b", "c");
        wasLoading.Should().BeFalse("the progress ring has to go once there are rows");
        loading.IsCompleted.Should().BeFalse("the change isn't in there yet");
        second.SetResult();
        await loading;
    }

    [TestMethod]
    public async Task LoadAsync_SourceReportsAChangeWhileItLoads_DoesNotLoadWithoutAPause()
    {
        using CancellationTokenSource windowClosed = new();
        SectionList list = new(_lists, NullLogger.Instance, windowClosed.Token);
        _lists.BeforeLoading = () =>
        {
            if (_lists.TimesLoaded < 100)
            {
                _ = list.LoadAsync(again: true);
            }

            return Task.CompletedTask;
        };

        var loading = list.LoadAsync();

        _lists.TimesLoaded.Should().Be(1);
        await windowClosed.CancelAsync();
        await loading;
    }

    [TestMethod]
    public async Task LoadAsync_SourceFails_CanBeTriedAgain()
    {
        _lists.BeforeLoading = () => throw new IOException("offline");

        await _list.LoadAsync();
        _list.HasFailed.Should().BeTrue();
        _list.IsEmpty.Should().BeFalse("that would say that there's nothing in it");

        _lists.BeforeLoading = () => Task.CompletedTask;
        await _list.LoadAsync();
        _list.HasFailed.Should().BeFalse();
        Shown.Should().Equal("a", "b", "c");
    }

    [TestMethod]
    public async Task LoadAsync_AgainAndItFails_KeepsTheRows()
    {
        await _list.LoadAsync();
        _lists.BeforeLoading = () => throw new IOException("offline");

        await _list.LoadAsync(again: true);

        _list.HasFailed.Should().BeTrue();
        Shown.Should().Equal(["a", "b", "c"], "somebody may be reading them, and they were right a moment ago");
    }

    [TestMethod]
    public async Task LoadAsync_EntryWithoutAnId_FailsAndCanBeTriedAgain()
    {
        RecordingLogger logger = new();
        SectionList list = new(_lists, logger, CancellationToken.None);
        _lists.Entries = [Entry("a"), Entry(null!)];

        await list.LoadAsync();

        list.HasFailed.Should().BeTrue();
        list.IsLoading.Should().BeFalse();
        logger.Entries.Should().ContainSingle().Which.Should().Match<(LogLevel Level, Exception? Exception)>(
            entry => entry.Level == LogLevel.Warning && entry.Exception is ArgumentNullException);

        _lists.Entries = [Entry("a"), Entry("b")];
        await list.LoadAsync();
        list.State.Should().Be(ListState.Loaded);
        list.Rows.Select(row => row.Id).Should().Equal("a", "b");
    }

    [TestMethod]
    public async Task LoadAsync_AgainWithAnEntryWithoutAnId_KeepsTheRowsAndReportsThemAsChanged()
    {
        await _list.LoadAsync();
        List<string> reports = [];
        _list.PropertyChanging += (_, e) => reports.Add($"{e.PropertyName} will change");
        _list.PropertyChanged += (_, e) => reports.Add($"{e.PropertyName} changed");

        _lists.Entries = [Entry("a"), Entry(null!)];
        await _list.LoadAsync(again: true);

        _list.HasFailed.Should().BeTrue();
        Shown.Should().Equal("a", "b", "c");
        reports.Where(report => report.StartsWith("Rows")).Should().Equal(["Rows will change", "Rows changed"], "the shell ignores the selection in between");
    }

    [TestMethod]
    public async Task LoadAsync_WindowClosesMeanwhile_ShowsNothingAnymore()
    {
        using CancellationTokenSource windowClosed = new();
        SectionList list = new(_lists, NullLogger.Instance, windowClosed.Token);
        TaskCompletionSource source = new();
        _lists.BeforeLoading = () => source.Task;
        var loading = list.LoadAsync();

        await windowClosed.CancelAsync();
        source.SetResult();
        await loading;

        list.Rows.Should().BeEmpty();
    }

    [TestMethod]
    public async Task LoadAsync_NothingInTheList_IsEmpty()
    {
        _lists.Entries = [];
        _list.IsEmpty.Should().BeFalse("nobody knows yet");

        await _list.LoadAsync();

        _list.IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("a", "b", "c", DisplayName = "The same")]
    [DataRow("new", "a", "b", "c", DisplayName = "One more at the top")]
    [DataRow("a", "new", "b", "c", "new2", DisplayName = "Two more")]
    [DataRow("a", "c", DisplayName = "One less")]
    [DataRow("c", "a", "b", DisplayName = "The last one moves up")]
    [DataRow("b", "c", "a", DisplayName = "The first one moves down")]
    [DataRow("c", "b", "a", DisplayName = "The other way round")]
    [DataRow("new", "c", "a", DisplayName = "Everything at once")]
    [DataRow("new", DisplayName = "Something else")]
    [DataRow(DisplayName = "Nothing")]
    public async Task LoadAsync_ListHasChanged_KeepsTheRowsThatAreStillThere(params string[] ids)
    {
        await _list.LoadAsync();
        var before = _list.Rows.ToDictionary(row => row.Id);

        _lists.Entries = [.. ids.Select(id => Entry(id, "new title"))];
        await _list.LoadAsync(again: true);

        Shown.Should().Equal(ids);
        _list.Rows.Should().OnlyContain(row => row.Entry.Title == "new title");
        _list.Rows.Where(row => before.ContainsKey(row.Id)).Should().OnlyContain(row => row == before[row.Id], "a new row would lose the focus");
    }

    [TestMethod]
    [DataRow("a", "b", "c", 0, DisplayName = "The same")]
    [DataRow("a", "c", "b", 2, DisplayName = "Two change places")]
    [DataRow("b", "c", "a", 2, DisplayName = "The first one moves down")]
    [DataRow("c", "a", "b", 2, DisplayName = "The last one moves up")]
    public async Task LoadAsync_OneRowMoves_LeavesTheOthersWhereTheyAre(string first, string second, string third, int changes)
    {
        await _list.LoadAsync();
        List<NotifyCollectionChangedAction> actions = [];
        _list.Rows.CollectionChanged += (_, e) => actions.Add(e.Action);

        _lists.Entries = [Entry(first), Entry(second), Entry(third)];
        await _list.LoadAsync(again: true);

        // Not Move, which confuses the arrow keys in WinUI's list.
        actions.Should().HaveCount(changes).And.OnlyContain(action => action == NotifyCollectionChangedAction.Add || action == NotifyCollectionChangedAction.Remove);
    }

    [TestMethod]
    public async Task LoadAsync_ManyChanges_ReplacesTheListAtOnce()
    {
        _lists.Entries = [.. Enumerable.Range(0, 1000).Select(i => Entry(i.ToString()))];
        await _list.LoadAsync();
        var (rows, row) = (_list.Rows, _list.Rows[999]);

        _lists.Entries = [.. _lists.Entries.Reverse()];
        await _list.LoadAsync(again: true);

        _list.Rows.Should().NotBeSameAs(rows).And.HaveCount(1000);
        _list.Rows[0].Should().BeSameAs(row);
    }

    [TestMethod]
    public async Task LoadAsync_TheSameIdTwice_ShowsTheFirst()
    {
        _lists.Entries = [Entry("a", "first"), Entry("a", "second"), Entry("b")];

        await _list.LoadAsync();
        await _list.LoadAsync(again: true);

        Shown.Should().Equal("a", "b");
        _list.Rows[0].Entry.Title.Should().Be("first");
    }

    [TestMethod]
    public async Task LoadAsync_ListHasChanged_ReportsItBeforeAndAfter()
    {
        await _list.LoadAsync();
        List<string> reports = [];
        _list.PropertyChanging += (_, e) => reports.Add($"{e.PropertyName} will change from {_list.Rows.Count}");
        _list.PropertyChanged += (_, e) => reports.Add($"{e.PropertyName} changed to {_list.Rows.Count}");

        _lists.Entries = [Entry("a")];
        await _list.LoadAsync(again: true);

        reports.Where(report => report.StartsWith("Rows")).Should().Equal(["Rows will change from 3", "Rows changed to 1"], "the shell has to know which changes of the selection come from here");
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception));
    }
}
