using System.Collections.ObjectModel;
using AppTemplate.Core.Navigation;
using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Lists;

/// <summary>
/// The list of a section. It loads when it's needed for the first time, and then remembers what's in it.
/// </summary>
public sealed partial class SectionList(IListSource source, ILogger logger, CancellationToken windowClosed) : ObservableObject
{
    // With more, it's faster to show the whole list again.
    private const int MaxChanges = 50;

    private static readonly TimeSpan _pauseBeforeLoadingAgain = TimeSpan.FromSeconds(0.5);

    private Task _loading = Task.CompletedTask;
    private bool _isOutdated;

    public NavigationSection Section => source.Section;

    /// <summary>
    /// Reported before and after every change, also if it's still the same collection.
    /// </summary>
    public ObservableCollection<ListRow> Rows { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(HasFailed), nameof(IsEmpty))]
    public partial ListState State { get; private set; }

    public bool HasRows => Rows.Count > 0;

    /// <summary>Not while it loads again: the rows then stay until the new ones are there.</summary>
    public bool IsLoading => State == ListState.Loading && !HasRows;

    /// <summary>The rows from before are still there, if any.</summary>
    public bool HasFailed => State == ListState.Failed;

    public bool IsEmpty => State == ListState.Loaded && !HasRows;

    /// <summary>Does nothing when it's loaded already, unless <paramref name="again"/> is set. Doesn't throw.</summary>
    public Task LoadAsync(bool again = false)
    {
        if (State == ListState.Loading)
        {
            // The source may have looked before the change.
            _isOutdated |= again;
        }
        else if (State != ListState.Loaded || again)
        {
            _loading = LoadEntriesAsync();
        }

        return _loading;
    }

    private async Task LoadEntriesAsync()
    {
        State = ListState.Loading;
        bool isShown;
        var pause = TimeSpan.Zero;
        do
        {
            isShown = false;
            try
            {
                await Task.Delay(pause, windowClosed);
                _isOutdated = false;
                var entries = await source.GetEntriesAsync(windowClosed);
                if (!windowClosed.IsCancellationRequested)
                {
                    Show(entries);
                    isShown = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !windowClosed.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not load the list of {Section}", Section);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (windowClosed.IsCancellationRequested)
            {
                // The source didn't notice.
                return;
            }

            // Changes that came in meanwhile get one more load for all of them.
            pause = _pauseBeforeLoadingAgain;
        }
        while (_isOutdated);

        State = isShown ? ListState.Loaded : ListState.Failed;
    }

    private void Show(List<ListEntry> entries)
    {
        OnPropertyChanging(nameof(Rows));
        try
        {
            var known = Rows.ToDictionary(row => row.Id);
            List<ListRow> rows = [];
            foreach (var entry in entries.DistinctBy(entry => entry.Id))
            {
                if (known.TryGetValue(entry.Id, out var row))
                {
                    row.Entry = entry;
                }

                rows.Add(row ?? new(entry));
            }

            if (!TryChangeTo(rows))
            {
                Rows = new(rows);
            }
        }
        finally
        {
            // Also if an entry has no id, or the shell would ignore every selection from then on.
            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(IsLoading));
        }
    }

    // Row by row, so that the list stays scrolled to the same place, and the others keep the focus and the selection.
    private bool TryChangeTo(List<ListRow> rows)
    {
        var changes = 0;
        HashSet<ListRow> kept = [.. rows];
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!kept.Contains(Rows[i]))
            {
                if (++changes > MaxChanges)
                {
                    return false;
                }

                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < rows.Count; i++)
        {
            if (i < Rows.Count && Rows[i] == rows[i])
            {
                continue;
            }

            if (++changes > MaxChanges)
            {
                return false;
            }

            if (i + 1 < Rows.Count && Rows[i + 1] == rows[i])
            {
                // This one moves down. It comes back when it's its turn.
                Rows.RemoveAt(i);
                continue;
            }

            // Not Move: the arrow keys in WinUI's list would go to the wrong row afterwards.
            Rows.Remove(rows[i]);
            Rows.Insert(i, rows[i]);
        }

        return true;
    }
}

public enum ListState
{
    NotLoaded,
    Loading,
    Loaded,
    Failed,
}
