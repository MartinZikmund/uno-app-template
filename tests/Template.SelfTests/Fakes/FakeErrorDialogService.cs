using AppTemplate.Services.Dialogs;

namespace Template.SelfTests.Fakes;

/// <summary>Only here to satisfy the view model's constructor.</summary>
internal sealed class FakeErrorDialogService : IErrorDialogService
{
    public Task ShowAsync(string title, string message, Exception? exception = null) => Task.CompletedTask;
}
