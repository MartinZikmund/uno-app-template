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
        private int _entries;
        private readonly Queue<int> _moves = [];

        public FakeBrowser(int position = 0)
        {
            Position = position;
            _entries = position;
            _back = new(this, OnBackRequested);
        }

        public int Position { get; private set; }

        public int PagesToGoBackTo { get; private set; }

        public int Added { get; private set; }

        public int Asked { get; private set; }

        public bool PageStays { get; set; }

        public bool HasLeftApp => Position < 0;

        public void Add(int position)
        {
            position.Should().Be(Position + 1);
            _entries = Position = position;
            Added++;
        }

        // Only starts it, as in a browser.
        public void Go(int steps) => _moves.Enqueue(steps);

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
            PagesToGoBackTo = pagesToGoBackTo;
            _back.Update(pagesToGoBackTo);
        }

        /// <summary>Several presses are one move here, as in a browser with a busy app.</summary>
        public void PressBack(int times = 1)
        {
            // Whatever the app started comes first.
            Go(_moves.Sum() - times);
            while (_moves.Count > 1)
            {
                _moves.Dequeue();
            }

            Settle();
        }

        /// <summary>Whatever the app starts in between comes last.</summary>
        public void PressBackFasterThanTheAppMoves(int times)
        {
            for (var i = 0; i < times; i++)
            {
                Move(-1);
            }

            Settle();
        }

        public void PressForward()
        {
            Go(1);
            Settle();
        }

        public void Settle()
        {
            var moves = 0;
            while (_moves.TryDequeue(out var steps))
            {
                Move(steps);
                (++moves).Should().BeLessThan(50, "it has to end");
            }
        }

        private void Move(int steps)
        {
            // Browsers do nothing if there's no such entry.
            if (HasLeftApp || Position + steps > _entries)
            {
                return;
            }

            Position += steps;
            if (!HasLeftApp)
            {
                _back.OnMoved(Position);
            }
        }

        private void OnBackRequested()
        {
            Asked++;
            if (!PageStays && PagesToGoBackTo > 0)
            {
                GoBackInApp();
            }
        }
    }
}
