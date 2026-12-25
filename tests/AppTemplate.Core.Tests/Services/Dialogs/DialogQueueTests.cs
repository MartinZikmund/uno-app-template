using AppTemplate.Services.Dialogs;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Controls;

namespace AppTemplate.Core.Tests.Services.Dialogs;

[TestClass]
public sealed class DialogQueueTests
{
    private readonly DialogQueue _queue = new();
    private readonly List<string> _opened = [];

    [TestMethod]
    public async Task ShowAsync_WhileAnotherDialogIsOpen_WaitsForItToClose()
    {
        FakeDialog first = new("first");
        FakeDialog second = new("second");
        var firstAnswer = Show(first);
        var secondAnswer = Show(second);

        _opened.Should().Equal("first");

        first.Close(ContentDialogResult.Primary);
        _opened.Should().Equal("first", "second");

        second.Close(ContentDialogResult.Secondary);
        (await firstAnswer).Should().Be(ContentDialogResult.Primary);
        (await secondAnswer).Should().Be(ContentDialogResult.Secondary);
    }

    [TestMethod]
    public void ShowAsync_FirstDialogCloses_AnswersWithoutWaitingForTheQueue()
    {
        FakeDialog first = new("first");
        var firstAnswer = Show(first);
        var secondAnswer = Show(new("second"));

        first.Close(ContentDialogResult.Primary);

        firstAnswer.IsCompletedSuccessfully.Should().BeTrue();
        secondAnswer.IsCompleted.Should().BeFalse();
    }

    [TestMethod]
    public async Task ShowAsync_DialogFails_OnlyItsOwnCallerSeesTheError()
    {
        FakeDialog broken = new("broken");
        FakeDialog next = new("next");
        var brokenAnswer = Show(broken);
        var nextAnswer = Show(next);

        broken.Fail(new InvalidOperationException("Another dialog is open."));
        next.Close(ContentDialogResult.Primary);

        await FluentActions.Awaiting(() => brokenAnswer).Should().ThrowAsync<InvalidOperationException>();
        (await nextAnswer).Should().Be(ContentDialogResult.Primary);
    }

    [TestMethod]
    public async Task ShowAsync_DialogFailsToOpen_LaterDialogsStillOpen()
    {
        var brokenAnswer = _queue.ShowAsync(() => throw new InvalidOperationException("No window."));
        FakeDialog next = new("next");
        var nextAnswer = Show(next);

        next.Close(ContentDialogResult.Primary);

        await FluentActions.Awaiting(() => brokenAnswer).Should().ThrowAsync<InvalidOperationException>();
        (await nextAnswer).Should().Be(ContentDialogResult.Primary);
    }

    private Task<ContentDialogResult> Show(FakeDialog dialog) => _queue.ShowAsync(() =>
    {
        _opened.Add(dialog.Name);
        return dialog.Closed;
    });

    private sealed class FakeDialog(string name)
    {
        private readonly TaskCompletionSource<ContentDialogResult> _closed = new();

        public string Name { get; } = name;

        public Task<ContentDialogResult> Closed => _closed.Task;

        public void Close(ContentDialogResult result) => _closed.SetResult(result);

        public void Fail(Exception exception) => _closed.SetException(exception);
    }
}
