namespace AppTemplate.Core.Navigation;

/// <summary>
/// Lets the browser's own Back go back a page in the app. For that, the browser's history has an entry for each page that
/// the app can go back to. See docs/browser-back.md.
/// </summary>
/// <remarks>
/// Entries are only added when a page opens, never during Back: browsers skip the ones that were added without a click, and
/// the next Back would leave the app.
/// </remarks>
/// <param name="requestBack">Asks the app to go back a page. It may do something else instead, such as close a dialog.</param>
public sealed class BrowserBack(IBrowserHistory history, Action requestBack)
{
    // Browsers keep about 50, and drop what was open before the app for more.
    private const int MaxEntries = 10;

    // After Back, the browser only returns to the later entries when fewer than this are left. Otherwise, it could happen
    // between two quick presses, and neither would count right.
    private const int MinEntries = 5;

    private int _pages;

    // The app's entries count from 0, the one it started with. After a reload, the browser is still at the last one.
    private int _position = history.Position;
    private int _lastEntry = history.Position;

    // The browser only moves later, and reports it then.
    private int? _movingTo;
    private bool _isGoingBack;

    /// <summary>Call it whenever the number of pages that the app can go back to may have changed.</summary>
    public void Update(int pages)
    {
        _pages = pages;
        FollowApp();
    }

    /// <summary>The browser calls it after it moved to another entry, whoever asked for that.</summary>
    public void OnMoved(int position)
    {
        // More than one if people press Back quickly while the app is busy. If the app wanted to move too, nobody knows whether
        // that has happened yet, so go back too little rather than too far.
        var presses = Math.Min(_position, _movingTo ?? _position) - position;
        _movingTo = null;
        _position = position;

        _isGoingBack = true;
        try
        {
            for (; presses > 0; presses--)
            {
                var pages = _pages;
                requestBack();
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
            if (_position > _pages || _position < MinEntries)
            {
                FollowApp();
            }
        }
    }

    private void FollowApp()
    {
        if (_isGoingBack || _movingTo is not null)
        {
            return;
        }

        var target = Math.Min(_pages, MaxEntries);
        if (target != _position && target <= _lastEntry)
        {
            _movingTo = target;
            history.Go(target - _position);
            return;
        }

        while (_position < target)
        {
            history.Add(++_position);
            _lastEntry = _position;
        }
    }
}

/// <summary>The browser's history. The app's entries have numbers from 0, the one it started with.</summary>
public interface IBrowserHistory
{
    int Position { get; }

    /// <summary>Adds an entry after the current one and moves to it.</summary>
    void Add(int position);

    /// <summary>Starts to move, back if it's negative. <see cref="BrowserBack.OnMoved"/> tells when it's done.</summary>
    void Go(int steps);
}
