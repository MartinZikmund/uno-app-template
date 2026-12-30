using AppTemplate.Core.Navigation;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Navigation;

[TestClass]
public class BrowserBackTests
{
    [TestMethod]
    public void Update_AfterOpeningPages_HasAnEntryForEachPageToGoBackTo()
    {
        FakeBrowser browser = new();

        browser.OpenPages(3);

        browser.Position.Should().Be(3);
        browser.PagesToGoBackTo.Should().Be(3);
    }

    [TestMethod]
    public void Back_InTheBrowser_GoesBackOnePageEachTimeAndLeavesFromTheFirst()
    {
        FakeBrowser browser = new();
        browser.OpenPages(2);

        browser.PressBack();
        browser.PagesToGoBackTo.Should().Be(1);

        browser.PressBack();
        browser.PagesToGoBackTo.Should().Be(0);
        browser.HasLeftApp.Should().BeFalse();

        browser.PressBack();
        browser.HasLeftApp.Should().BeTrue();
    }

    [TestMethod]
    public void Back_InTheBrowser_AddsNoEntries()
    {
        // Browsers skip an entry that was added without a click, and would leave the app on the next Back.
        FakeBrowser browser = new();
        browser.OpenPages(20);
        var added = browser.Added;

        for (var i = 0; i < 20; i++)
        {
            browser.PressBack();
        }

        browser.Added.Should().Be(added);
        browser.PagesToGoBackTo.Should().Be(0);
        browser.HasLeftApp.Should().BeFalse();
    }

    [TestMethod]
    public void Back_PressedSeveralTimesWhileTheAppIsBusy_GoesBackAsManyPages()
    {
        FakeBrowser browser = new();
        browser.OpenPages(5);

        // The browser only reports where it ended up.
        browser.PressBack(times: 3);

        browser.PagesToGoBackTo.Should().Be(2);
        browser.Position.Should().Be(2);
    }

    [TestMethod]
    [DataRow(3, 3)]
    [DataRow(8, 6)]
    [DataRow(14, 4)]
    [DataRow(14, 9)]
    [DataRow(30, 10)]
    public void Back_PressedAgainBeforeTheAppMovedTheBrowser_GoesBackAsManyPages(int pages, int presses)
    {
        FakeBrowser browser = new();
        browser.OpenPages(pages);

        browser.PressBackFasterThanTheAppMoves(presses);

        browser.PagesToGoBackTo.Should().Be(pages - presses);
        browser.HasLeftApp.Should().BeFalse();
        browser.PressBack(times: Math.Min(pages - presses, 5));
        browser.HasLeftApp.Should().BeFalse();
    }

    [TestMethod]
    public void Back_InTheApp_TakesTheBrowserAlong()
    {
        FakeBrowser browser = new();
        browser.OpenPages(2);

        browser.GoBackInApp();
        browser.Settle();

        browser.Position.Should().Be(1);
        browser.PagesToGoBackTo.Should().Be(1);
    }

    [TestMethod]
    public void Back_InTheBrowserRightAfterBackInTheApp_GoesBackTwoPages()
    {
        FakeBrowser browser = new();
        browser.OpenPages(3);

        browser.GoBackInApp();
        browser.PressBack();

        browser.PagesToGoBackTo.Should().Be(1);
        browser.Position.Should().Be(1);
    }

    [TestMethod]
    public void Back_WhenThePageRefusesToBeLeft_StaysAndWorksAgainLater()
    {
        FakeBrowser browser = new() { PageStays = true };
        browser.OpenPages(1);

        browser.PressBack();
        browser.PressBack();

        browser.HasLeftApp.Should().BeFalse();
        browser.Position.Should().Be(1);
        browser.PagesToGoBackTo.Should().Be(1);

        browser.PageStays = false;
        browser.PressBack();

        browser.PagesToGoBackTo.Should().Be(0);
        browser.HasLeftApp.Should().BeFalse();
    }

    [TestMethod]
    public void Back_PressedSeveralTimesOnAPageThatRefuses_AsksItOnce()
    {
        FakeBrowser browser = new() { PageStays = true };
        browser.OpenPages(3);

        browser.PressBack(times: 3);

        browser.Asked.Should().Be(1);
        browser.PagesToGoBackTo.Should().Be(3);
        browser.Position.Should().Be(3);
    }

    [TestMethod]
    public void Back_WhenTheAppThrows_GetsBackInStepAndLetsTheExceptionOut()
    {
        FakeBrowser browser = new() { Throws = true };
        browser.OpenPages(1);

        var back = () => browser.PressBack();
        back.Should().Throw<InvalidOperationException>();
        browser.Settle();

        browser.PagesToGoBackTo.Should().Be(1);
        browser.Position.Should().Be(1);

        browser.Throws = false;
        browser.PressBack();

        browser.HasLeftApp.Should().BeFalse();
        browser.PagesToGoBackTo.Should().Be(0);
    }

    [TestMethod]
    public void Forward_InTheBrowser_StaysOnThePage()
    {
        FakeBrowser browser = new();
        browser.OpenPages(2);
        browser.PressBack();

        browser.PressForward();

        browser.PagesToGoBackTo.Should().Be(1);
        browser.Position.Should().Be(1);
    }

    [TestMethod]
    public void Update_WhenTheWayBackIsCleared_NextBackLeavesTheApp()
    {
        FakeBrowser browser = new();
        browser.OpenPages(3);

        browser.Show(pagesToGoBackTo: 0);
        browser.Settle();
        browser.Position.Should().Be(0);

        browser.PressBack();
        browser.HasLeftApp.Should().BeTrue();
    }

    [TestMethod]
    public void Update_WhenAnotherTabIsShown_FollowsItsWayBack()
    {
        FakeBrowser browser = new();
        browser.OpenPages(3);

        browser.Show(pagesToGoBackTo: 0);
        browser.Show(pagesToGoBackTo: 2);
        browser.Settle();

        browser.Position.Should().Be(2);
    }

    [TestMethod]
    public void Back_LandsBeforeTheMoveToAnotherTab_GoesBackOnePageInThere()
    {
        FakeBrowser browser = new();
        browser.OpenPages(3);
        browser.Show(pagesToGoBackTo: 1);

        browser.Press(-1);
        browser.Settle();

        browser.HasLeftApp.Should().BeFalse();
        browser.PagesToGoBackTo.Should().Be(0);
        browser.Position.Should().Be(0);
    }

    [TestMethod]
    public void Forward_PressedAgainBeforeTheAppMovedTheBrowser_StaysOnThePage()
    {
        FakeBrowser browser = new();
        browser.OpenPages(4);
        browser.PressBack(times: 3);

        browser.Press(1);
        browser.Press(1);
        browser.Settle();

        browser.HasLeftApp.Should().BeFalse();
        browser.PagesToGoBackTo.Should().Be(1);
        browser.Position.Should().Be(1);
    }

    [TestMethod]
    public void Back_CancelsTheMoveOfTheApp_EndsInStep()
    {
        FakeBrowser browser = new() { PageStays = true };
        browser.OpenPages(3);
        browser.Press(-1);

        browser.PressInsteadOfTheAppsMove(-1);
        browser.Settle();

        browser.PagesToGoBackTo.Should().Be(3);
        browser.Position.Should().Be(3);
    }

    [TestMethod]
    public void Back_TogetherWithTheMoveOfTheApp_EndsInStepWithoutAReport()
    {
        // The browser goes forward for the app and back for the user, so it stays where it is and says nothing.
        FakeBrowser browser = new() { PageStays = true };
        browser.OpenPages(1);
        browser.Press(-1);

        browser.PressTogetherWithTheAppsMove(-1);
        browser.Settle();

        browser.HasLeftApp.Should().BeFalse();
        browser.Position.Should().Be(1);
    }

    [TestMethod]
    public void Update_WhenALaterEntryIsGone_AddsItWithTheNextPage()
    {
        // A script on the page can add one without telling anybody, and the browser drops all later ones. The app can't tell that
        // from a press that cancelled its move, and adding an entry after a press would do harm.
        FakeBrowser browser = new();
        browser.OpenPages(2);
        browser.PressBack();
        browser.DropLaterEntries();

        browser.Show(pagesToGoBackTo: 2);
        browser.Settle();
        browser.OpenPages(1);

        browser.Position.Should().Be(3);
    }

    [TestMethod]
    public void Update_WhenTheBrowserDoesNotMove_GivesUpAndTriesAgainNextTime()
    {
        FakeBrowser browser = new() { IgnoresTheApp = true };
        browser.OpenPages(3);
        browser.Show(pagesToGoBackTo: 1);
        browser.Settle();
        browser.Position.Should().Be(3);

        browser.IgnoresTheApp = false;
        browser.OpenPages(1);
        browser.Settle();

        browser.Position.Should().Be(2);
    }

    [TestMethod]
    public void Fragment_WhenItChanges_StaysOnThePageAndBackTakesItAwayFirst()
    {
        FakeBrowser browser = new();
        browser.OpenPages(3);

        browser.ChangeFragment();
        browser.Settle();
        browser.PagesToGoBackTo.Should().Be(3);

        // As on any website. The browser has an entry more, and it's the one for the fragment.
        browser.PressBack();
        browser.PagesToGoBackTo.Should().Be(3);

        browser.PressBack();
        browser.PagesToGoBackTo.Should().Be(2);
        browser.Position.Should().Be(2);
    }

    [TestMethod]
    public void Fragment_ThenAnotherPage_BackInTheAppGoesBackOnePageEachTime()
    {
        FakeBrowser browser = new();
        browser.OpenPages(2);
        browser.ChangeFragment();
        browser.OpenPages(1);

        for (var pages = 2; pages >= 0; pages--)
        {
            browser.GoBackInApp();
            browser.Settle();

            browser.PagesToGoBackTo.Should().Be(pages);
            browser.Position.Should().Be(pages);
        }

        browser.HasLeftApp.Should().BeFalse();
    }

    [TestMethod]
    public void Fragment_DeepInTheApp_BackAddsNoEntries()
    {
        // The fragment has dropped the later entries. The fake checks that they only come back with the next page.
        FakeBrowser browser = new();
        browser.OpenPages(14);
        browser.PressBack(times: 6);
        browser.ChangeFragment();

        browser.PressBack();
        browser.PressBack();
        browser.PagesToGoBackTo.Should().Be(7);

        browser.OpenPages(1);
        browser.Settle();
        browser.Position.Should().Be(8);
    }

    [TestMethod]
    public void Update_WhilePagesOpenRightAfterBackInTheApp_HasAnEntryForEach()
    {
        FakeBrowser browser = new();
        browser.OpenPages(1);

        browser.GoBackInApp();
        browser.OpenPages(3);
        browser.Settle();

        browser.Position.Should().Be(3);
    }

    [TestMethod]
    public void Fragment_TakenAwayByBack_AddsNoEntriesUntilAPageOpens()
    {
        // The page opens while the app moves the browser, so its entry is still missing.
        FakeBrowser browser = new();
        browser.OpenPages(8);
        browser.GoBackInApp();
        browser.Show(pagesToGoBackTo: 12);
        browser.Settle();
        browser.ChangeFragment();
        browser.PressBack();
        var added = browser.Added;

        browser.Show(pagesToGoBackTo: 9);
        browser.Settle();

        browser.Added.Should().Be(added);
    }

    [TestMethod]
    public void Back_AfterAPageOpenedWhileTheBrowserWasMoving_AddsNoEntries()
    {
        FakeBrowser browser = new();
        browser.OpenPages(2);
        browser.GoBackInApp();
        browser.OpenPages(3);
        var added = browser.Added;

        // Two steps at once, so one of them is a press.
        browser.PressBack();

        browser.Added.Should().Be(added);
        browser.HasLeftApp.Should().BeFalse();
        browser.PagesToGoBackTo.Should().Be(3);
    }

    [TestMethod]
    public void Back_CancelsTwoMovesOfTheAppInARow_TriesEachOneAgain()
    {
        FakeBrowser browser = new() { PageStays = true };
        browser.OpenPages(2);
        browser.Press(-1);
        browser.PressTogetherWithTheAppsMove(-1);
        browser.GoBackInApp();
        browser.Settle();

        browser.OpenPages(1);
        browser.PressTogetherWithTheAppsMove(-1);
        browser.Settle();

        browser.Position.Should().Be(2);
    }

    [TestMethod]
    public void Fragment_OnTheFirstPage_BackTakesItAwayAndThenLeaves()
    {
        FakeBrowser browser = new();
        browser.ChangeFragment();

        browser.PressBack();
        browser.HasLeftApp.Should().BeFalse();

        browser.PressBack();
        browser.HasLeftApp.Should().BeTrue();
    }

    [TestMethod]
    public void AnyOrder_NeverLeavesEarlyOrGoesBackTooFar_AndEndsInStep()
    {
        for (var seed = 0; seed < 3000; seed++)
        {
            Random random = new(seed);
            FakeBrowser browser = new();
            List<string> steps = [];
            var presses = 0;

            for (var i = 0; i < 40; i++)
            {
                steps.Add(DoSomething(browser, random, ref presses));
                var because = $"of seed {seed}: {string.Join(", ", steps)}";

                browser.HasLeftApp.Should().BeFalse(because);
                if (!browser.HasFragmentFromAMove)
                {
                    browser.Asked.Should().BeLessThanOrEqualTo(presses, because);
                }

                if (!browser.IsMoving)
                {
                    // It doesn't need more than a few entries, see BrowserBack.
                    var needed = browser.HasFragmentFromAMove ? 0 : browser.MayLackEntries ? Math.Min(browser.LastEntry, 5) : 5;
                    browser.Position.Should().BeInRange(Math.Min(needed, browser.PagesToGoBackTo), Math.Min(browser.PagesToGoBackTo, 10), because);
                }
            }
        }
    }

    private static string DoSomething(FakeBrowser browser, Random random, ref int presses)
    {
        switch (random.Next(12))
        {
            case 0 or 1:
                browser.OpenPages(1);
                return "open";
            case 2 when browser.PagesToGoBackTo > 0:
                browser.GoBackInApp();
                return "back in the app";
            case 3:
                var pages = random.Next(14);
                browser.Show(pages);
                return $"tab with {pages}";
            case 4:
                browser.PageStays = !browser.PageStays;
                return $"stays: {browser.PageStays}";
            case 5:
                browser.IsDialogOpen = true;
                return "dialog";
            case 6 when random.Next(3) == 0:
                browser.ChangeFragment();
                return "fragment";
            case 7:
                browser.Press(1);
                return "forward";
            case 8 when browser.CanPressBack:
                presses++;
                browser.PressTogetherWithTheAppsMove(-1);
                return "back together";
            case 9 when browser.CanPressBack:
                presses++;
                browser.PressInsteadOfTheAppsMove(-1);
                return "back instead";
            case 10 or 11 when browser.CanPressBack:
                presses++;
                browser.Press(-1);
                return "back";
            default:
                browser.Settle();
                return "settle";
        }
    }

    [TestMethod]
    public void Update_WithoutAClickAfterBack_UsesTheEntryThatIsStillThere()
    {
        // Such as a page that opens another one by itself.
        FakeBrowser browser = new();
        browser.OpenPages(1);
        browser.PressBack();

        browser.Show(pagesToGoBackTo: 1);
        browser.Settle();

        browser.Added.Should().Be(1);
        browser.Position.Should().Be(1);
    }

    [TestMethod]
    public void Update_AfterAReload_GoesToTheEntryOfTheFirstPage()
    {
        // The browser keeps its place, but the app starts again.
        FakeBrowser browser = new(position: 3);

        browser.Show(pagesToGoBackTo: 0);
        browser.Settle();

        browser.Position.Should().Be(0);
    }

    [TestMethod]
    public void Update_WithALongWayBack_AddsOnlyAFewEntries()
    {
        FakeBrowser browser = new();

        browser.OpenPages(60);

        // Browsers keep about 50, and drop the pages from before the app for more.
        browser.Position.Should().Be(10);
    }

    /// <summary>The browser, and an app that goes back one page when it's asked to.</summary>
    private sealed class FakeBrowser : IBrowserHistory
    {
        private readonly BrowserBack _back;
        private readonly List<int?> _entries;

        // What the app started and the browser hasn't done yet.
        private readonly Queue<int> _moves = [];
        private int _index;
        private bool _isSettled = true;

        // Browsers skip all entries of the app if it adds one after Back or Forward, before the next click.
        private bool _hasClicked;

        public FakeBrowser(int? position = null)
        {
            _entries = position is null ? [null] : [.. Enumerable.Range(0, position.Value + 1).Select(number => (int?)number)];
            _index = _entries.Count - 1;
            _back = new(this, OnBackRequested);
        }

        public int? Position => HasLeftApp ? null : _entries[_index];

        public int PagesToGoBackTo { get; private set; }

        public int Added { get; private set; }

        public int Asked { get; private set; }

        public bool PageStays { get; set; }

        public bool IsDialogOpen { get; set; }

        /// <summary>Such as a handler of BackRequested, or a page's OnNavigatingFrom.</summary>
        public bool Throws { get; set; }

        public bool IgnoresTheApp { get; set; }

        public bool HasLeftApp => _index < 0;

        public bool IsMoving => !_isSettled;

        /// <summary>
        /// Whether a #fragment changed in the few milliseconds of the app's own move. That move can look like a press then, so
        /// the app may go back too many pages, but it must not leave.
        /// </summary>
        public bool HasFragmentFromAMove { get; private set; }

        /// <summary>
        /// Whether entries can be missing until the next page opens: after a #fragment, or if a page opened while the browser
        /// was still moving.
        /// </summary>
        public bool MayLackEntries { get; private set; }

        /// <summary>The highest number that the browser could go forward to.</summary>
        public int LastEntry => _entries.Skip(_index).Max() ?? 0;

        /// <summary>Without the steps forward, because the browser skips those if their entries are gone by then.</summary>
        public int StepsBackToCome => -_moves.Where(steps => steps < 0).Sum();

        /// <summary>
        /// Whether Back stays in the app. Not on the first entry while the app moves away from it, where nothing can help, and
        /// not if people press it more often than there are pages.
        /// </summary>
        public bool CanPressBack => _index - StepsBackToCome > 0;

        public void SetPosition(int position) => _entries[_index] = position;

        public void Add(int position)
        {
            position.Should().Be(Position + 1);
            _hasClicked.Should().BeTrue("the browser would skip all entries of the app, and the next Back would leave it");
            DropLaterEntries();
            _entries.Add(position);
            _index++;
            Added++;
        }

        // Only starts it, as in a browser.
        public void Go(int steps)
        {
            _moves.Enqueue(steps);
            _isSettled = false;
        }

        public void OpenPages(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Show(PagesToGoBackTo + 1);
            }
        }

        public void GoBackInApp() => Show(PagesToGoBackTo - 1);

        public void Show(int pagesToGoBackTo)
        {
            if (pagesToGoBackTo > PagesToGoBackTo)
            {
                _hasClicked = true;
                MayLackEntries = IsMoving;
            }

            PagesToGoBackTo = pagesToGoBackTo;
            _back.Update(pagesToGoBackTo);
        }

        /// <summary>Several presses are one move here, as in a browser with a busy app.</summary>
        public void PressBack(int times = 1)
        {
            PressTogetherWithTheAppsMove(-times);
            Settle();
        }

        /// <summary>Whatever the app starts in between comes last.</summary>
        public void PressBackFasterThanTheAppMoves(int times)
        {
            for (var i = 0; i < times; i++)
            {
                Press(-1);
            }

            Settle();
        }

        public void PressForward()
        {
            Press(1);
            Settle();
        }

        /// <summary>Lands before what the app has started, and gets a report of its own.</summary>
        public void Press(int steps)
        {
            // Forward does nothing on the last entry. And while the app moves the browser itself, it can't always tell a press
            // from that.
            _hasClicked &= IsMoving || _index + steps >= _entries.Count;
            Move(steps);
        }

        /// <summary>The browser adds it to what the app has started, and reports only where it ends up.</summary>
        public void PressTogetherWithTheAppsMove(int steps)
        {
            steps += _moves.Sum();
            _moves.Clear();
            Press(steps);
        }

        /// <summary>The browser forgets what the app has started.</summary>
        public void PressInsteadOfTheAppsMove(int steps)
        {
            _moves.Clear();
            Press(steps);
        }

        public void ChangeFragment()
        {
            HasFragmentFromAMove |= IsMoving;
            MayLackEntries = true;
            DropLaterEntries();
            _entries.Add(null);
            _index++;
            _back.OnMoved();
        }

        public void DropLaterEntries() => _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);

        /// <summary>As in the app, <see cref="BrowserBack.OnSettled"/> only comes after the app has moved the browser.</summary>
        public void Settle()
        {
            var moves = 0;
            while (!_isSettled)
            {
                while (_moves.TryDequeue(out var steps))
                {
                    (++moves).Should().BeLessThan(50, "it has to end");
                    Move(IgnoresTheApp ? 0 : steps);
                }

                _isSettled = true;
                if (!HasLeftApp)
                {
                    _back.OnSettled();
                }
            }
        }

        private void Move(int steps)
        {
            // Browsers do nothing if there's no such entry.
            if (steps == 0 || HasLeftApp || _index + steps >= _entries.Count)
            {
                return;
            }

            _index = Math.Max(-1, _index + steps);
            if (!HasLeftApp)
            {
                _back.OnMoved();
            }
        }

        private void OnBackRequested()
        {
            Asked++;
            if (Throws)
            {
                throw new InvalidOperationException();
            }

            if (IsDialogOpen)
            {
                IsDialogOpen = false;
            }
            else if (!PageStays && PagesToGoBackTo > 0)
            {
                GoBackInApp();
            }
        }
    }
}
