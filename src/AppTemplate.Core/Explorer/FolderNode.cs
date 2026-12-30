using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Explorer;

/// <summary>
/// A folder in the tree. It loads what's inside when it's needed for the first time, and then remembers it.
/// </summary>
public sealed partial class FolderNode : ObservableObject
{
    private static readonly TimeSpan _pauseBeforeLoadingAgain = TimeSpan.FromSeconds(0.5);

    private readonly IExplorerSource _source;
    private readonly ILogger _logger;
    private readonly CancellationToken _windowClosed;
    private Task _loading = Task.CompletedTask;
    private bool _isOutdated;

    public FolderNode(ExplorerFolder folder, FolderNode? parent, IExplorerSource source, ILogger logger, CancellationToken windowClosed)
    {
        _source = source;
        _logger = logger;
        _windowClosed = windowClosed;
        Folder = folder;
        Parent = parent;
        Path = parent is null ? [this] : [.. parent.Path, this];
    }

    [ObservableProperty]
    public partial ExplorerFolder Folder { get; private set; }

    /// <summary><see langword="null"/> for the top level.</summary>
    public FolderNode? Parent { get; }

    /// <summary>From the top level to this folder.</summary>
    public List<FolderNode> Path { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(HasFailed), nameof(IsEmpty))]
    public partial FolderState State { get; private set; }

    /// <summary>Everything inside, for the list. Empty after an error.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(IsEmpty), nameof(HasEntries))]
    public partial List<ExplorerEntry> Entries { get; private set; } = [];

    /// <summary>Only the folders inside, for the tree.</summary>
    public List<FolderNode> Folders { get; private set; } = [];

    /// <summary>Not while it loads again: the list then keeps what it has.</summary>
    public bool IsLoading => State == FolderState.Loading && Entries.Count == 0;

    public bool HasFailed => State == FolderState.Failed;

    public bool IsEmpty => State == FolderState.Loaded && Entries.Count == 0;

    public bool HasEntries => Entries.Count > 0;

    /// <summary>Whether the tree has an arrow in front of it. Before it's loaded, there may turn out to be nothing.</summary>
    public bool CanExpand => State == FolderState.Loaded ? Folders.Count > 0 : Folder.HasFolders;

    /// <summary>Whether it was gone when a folder above it was loaded again.</summary>
    public bool IsRemoved => Parent is not null && (Parent.IsRemoved || !Parent.Folders.Contains(this));

    /// <summary>Screen readers say this in the tree.</summary>
    public override string ToString() => Folder.Title;

    /// <summary>Does nothing when it's loaded already, unless <paramref name="again"/> is set. Doesn't throw.</summary>
    public Task LoadAsync(bool again = false)
    {
        if (State == FolderState.Loading)
        {
            // The source may have looked before the change.
            _isOutdated |= again;
        }
        else if (State is FolderState.NotLoaded or FolderState.Failed || (State == FolderState.Loaded && again))
        {
            _loading = LoadEntriesAsync();
        }

        return _loading;
    }

    private async Task LoadEntriesAsync()
    {
        State = FolderState.Loading;
        List<ExplorerEntry>? entries;
        var pause = TimeSpan.Zero;
        do
        {
            entries = null;
            try
            {
                await Task.Delay(pause, _windowClosed);
                _isOutdated = false;
                List<ExplorerEntry> result = [.. await _source.GetEntriesAsync(Parent is null ? null : Folder, _windowClosed)];

                // The shell would fail on it later, when nobody could show the error anymore.
                entries = result.TrueForAll(entry => entry?.Id is not null)
                    ? result
                    : throw new InvalidOperationException("The source returned an entry without an id.");
            }
            catch (OperationCanceledException) when (_windowClosed.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load a folder");
            }

            if (entries is not null)
            {
                // Only the last result decides that a folder is gone. The next one may have it again.
                List<FolderNode> folders = [.. entries.OfType<ExplorerFolder>().DistinctBy(folder => folder.Id).Select(GetNode)];
                Folders = _isOutdated ? [.. Folders.Union(folders)] : folders;
                Entries = entries;
            }

            // Changes that came in meanwhile get one more load for all of them.
            pause = _pauseBeforeLoadingAgain;
        }
        while (_isOutdated);

        if (entries is null)
        {
            Entries = [];
        }

        State = entries is null ? FolderState.Failed : FolderState.Loaded;
    }

    // A folder that was there before keeps its node, and with it what's open in the tree.
    private FolderNode GetNode(ExplorerFolder folder)
    {
        if (Folders.FirstOrDefault(node => node.Folder.Id == folder.Id) is not { } node)
        {
            return new(folder, this, _source, _logger, _windowClosed);
        }

        node.Folder = folder;
        return node;
    }
}

public enum FolderState
{
    NotLoaded,
    Loading,
    Loaded,
    Failed,
}
