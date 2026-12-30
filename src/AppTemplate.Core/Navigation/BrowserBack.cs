namespace AppTemplate.Core.Navigation;

/// <summary>
/// Lets the browser's own Back go back a page in the app. For that, the browser's history has an entry for each page that
/// the app can go back to. See docs/browser-back.md.
/// </summary>
/// <remarks>
/// Entries are only added when a page opens, never during Back: browsers skip the ones that were added without a click, and
/// the next Back would leave the app.
/// </remarks>
public sealed class BrowserBack
{
    // Browsers keep about 50, and drop what was open before the app for more.
    private const int MaxEntries = 10;

    // After Back, the browser only returns to the later entries when fewer than this are left. That way, it moves less often
    // while people press Back quickly.
    private const int MinEntries = 5;

    private readonly IBrowserHistory _history;
    private readonly Action _requestBack;

    private int _pages;

    // The app's entries count from 0, the one it started with. After a reload, the browser is still at the last one.
    private int _position;
    private int _lastEntry;

    // Where the browser will be once it has done what the app asked for. That's later, and people can press Back before it. The
    // sum of both is the same in any order, also if the browser reports them as one, so this counts presses right.
    private int _expected;

    // A press can end up right where the app's own move back was meant to, so only OnSettled tells that it's done. Another one
    // before that could leave the app.
    private bool _hasMovedBack;
    private int _failedMoves;
    private bool _isGoingBack;

    // Whether a page has opened since the last press, as far as anyone can tell.
    private bool _mayAdd;

    /// <param name="requestBack">Asks the app to go back a page. It may do something else instead, such as close a dialog.</param>
    public BrowserBack(IBrowserHistory history, Action requestBack)
    {
        _history = history;
        _requestBack = requestBack;
        if (history.Position is null)
        {
            history.SetPosition(0);
        }

        _position = _expected = _lastEntry = history.Position ?? 0;
    }

    private bool IsMoving => _position != _expected;

    /// <summary>Call it whenever the number of pages that the app can go back to may have changed.</summary>
    public void Update(int pages)
    {
        _mayAdd |= pages > _pages && !_isGoingBack;
        _pages = pages;
        FollowApp();
    }

    /// <summary>The browser calls it after it moved to another entry, whoever asked for that.</summary>
    public void OnMoved()
    {
        if (_history.Position is not { } position)
        {
            // Not an entry of the app's, such as after the #fragment of the address changed. It belongs to the open page, so Back
            // takes it away first. The browser has dropped the later ones. A number that's too high could make the app go back
            // further than it has entries.
            position = _lastEntry = Math.Min(_position, _expected);
            _history.SetPosition(position);
        }

        // More than one if people press Back quickly while the app is busy.
        var presses = Math.Max(0, Math.Min(_position, _expected) - position);
        _mayAdd &= IsMoving && position == _expected;
        _expected = IsMoving ? _expected - presses : position;
        _position = position;
        _lastEntry = Math.Max(_lastEntry, position);
        _failedMoves = 0;
        try
        {
            GoBack(presses);
        }
        finally
        {
            // Also if the app throws. The browser would stay behind it, and the next Back could leave.
            FollowAppAfterBack();
        }
    }

    /// <summary>The browser calls it when it hasn't moved for a while after <see cref="IBrowserHistory.Go"/>.</summary>
    public void OnSettled()
    {
        // Usually nothing is left to do. But the browser forgets a move if people press Back or Forward at the same time, and it
        // does nothing if the entry is gone. So try once more. After that, wait for the next page.
        var missing = _expected - _position;
        _expected = _position;
        _hasMovedBack = false;
        _mayAdd &= missing == 0;
        if (missing == 0 || ++_failedMoves < 2)
        {
            FollowAppAfterBack();
        }
        else if (missing > 0)
        {
            _lastEntry = _position;
        }

        if (missing == 0 || !IsMoving)
        {
            _failedMoves = 0;
        }
    }

    private void GoBack(int presses)
    {
        _isGoingBack = true;
        try
        {
            for (; presses > 0; presses--)
            {
                var pages = _pages;
                _requestBack();
                if (_pages >= pages)
                {
                    // It closed a dialog, or the page refused to be left. Don't ask it again.
                    break;
                }
            }
        }
        finally
        {
            _isGoingBack = false;
        }
    }

    private void FollowAppAfterBack()
    {
        if (_position > _pages || _position < MinEntries)
        {
            FollowApp();
        }
    }

    private void FollowApp()
    {
        // OnMoved or OnSettled come back here.
        if (_isGoingBack || IsMoving)
        {
            return;
        }

        var target = Math.Min(_pages, _mayAdd ? MaxEntries : Math.Min(_lastEntry, MaxEntries));
        if (target < _position && _hasMovedBack)
        {
            return;
        }

        if (target != _position && target <= _lastEntry)
        {
            _hasMovedBack |= target < _position;
            _expected = target;
            _history.Go(target - _position);
            return;
        }

        while (_position < target)
        {
            _history.Add(++_position);
            _expected = _lastEntry = _position;
        }
    }
}

/// <summary>The browser's history. The app's entries have numbers from 0, the one it started with.</summary>
public interface IBrowserHistory
{
    /// <summary>The number of the current entry, or <see langword="null"/> if it has none.</summary>
    int? Position { get; }

    /// <summary>Gives the current entry a number. Its address stays.</summary>
    void SetPosition(int position);

    /// <summary>Adds an entry after the current one and moves to it.</summary>
    void Add(int position);

    /// <summary>
    /// Starts to move, back if it's negative. <see cref="BrowserBack.OnMoved"/> tells where it got to, and
    /// <see cref="BrowserBack.OnSettled"/> when nothing more comes.
    /// </summary>
    void Go(int steps);
}
