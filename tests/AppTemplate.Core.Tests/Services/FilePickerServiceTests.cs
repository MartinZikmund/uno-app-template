using System.Text;
using AppTemplate.Core.Services;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Windows.Storage.Pickers;

namespace AppTemplate.Core.Tests.Services;

[TestClass]
public class FilePickerServiceTests
{
    private readonly FakeFilePickerPlatform _platform = new();
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task PickFileAsync_UserPicksAFile_ReturnsItsNameAndContent()
    {
        _platform.Picked = [CreateFile("trip.gpx", "<gpx />")];

        var file = await CreateService().PickFileAsync([".gpx"]);

        file!.Name.Should().Be("trip.gpx");
        using StreamReader reader = new(await file.OpenReadAsync());
        (await reader.ReadToEndAsync()).Should().Be("<gpx />");
        _platform.AllowedMultiple.Should().BeFalse();
    }

    [TestMethod]
    public async Task PickFileAsync_UserCancels_ReturnsNull()
    {
        var file = await CreateService().PickFileAsync([".gpx"]);

        file.Should().BeNull();
        _logger.Warnings.Should().BeEmpty("cancelling is normal");
    }

    [TestMethod]
    public async Task PickFilesAsync_UserPicksSeveral_ReturnsAll()
    {
        _platform.Picked = [CreateFile("1.jpg"), CreateFile("2.jpg")];

        var files = await CreateService().PickFilesAsync([".jpg"], PickerLocationId.PicturesLibrary);

        files.Select(file => file.Name).Should().Equal("1.jpg", "2.jpg");
        _platform.AllowedMultiple.Should().BeTrue();
        _platform.StartLocation.Should().Be(PickerLocationId.PicturesLibrary);
    }

    [TestMethod]
    public async Task PickFilesAsync_UserCancels_ReturnsAnEmptyList()
    {
        var files = await CreateService().PickFilesAsync([".jpg"]);

        files.Should().BeEmpty();
    }

    [TestMethod]
    public async Task PickFileAsync_NoExtensions_OffersEveryFile()
    {
        await CreateService().PickFileAsync([]);

        _platform.Extensions.Should().Equal(["*"], "Uno and the older Windows dialogs throw without a file type");
    }

    [TestMethod]
    [DataRow("json")]
    [DataRow("*.json")]
    [DataRow(".")]
    [DataRow("")]
    public async Task AnyDialog_WrongExtension_Throws(string extension)
    {
        var service = CreateService();

        await service.Invoking(s => s.PickFileAsync([extension])).Should().ThrowAsync<ArgumentException>();
        await service.Invoking(s => s.SaveFileAsync("Backup", extension, "Backup", Stream.Null)).Should().ThrowAsync<ArgumentException>();
        _platform.DialogsShown.Should().Be(0);
    }

    [TestMethod]
    public async Task SaveFileAsync_UserPicksAPlace_WritesTheContent()
    {
        using MemoryStream content = new("{}"u8.ToArray());

        var isSaved = await CreateService().SaveFileAsync("Backup", ".json", "App backup", content);

        isSaved.Should().BeTrue();
        _platform.Saved.Should().Be(new SavedFile("Backup", ".json", "App backup", "{}"));
    }

    [TestMethod]
    public async Task SaveFileAsync_UserCancels_ReturnsFalse()
    {
        _platform.CancelsSaving = true;

        var isSaved = await CreateService().SaveFileAsync("Backup", ".json", "App backup", Stream.Null);

        isSaved.Should().BeFalse();
        _logger.Warnings.Should().BeEmpty("cancelling is normal");
    }

    [TestMethod]
    [DataRow("Backup.json", "Backup", DisplayName = "Has the extension already")]
    [DataRow("Backup.JSON", "Backup", DisplayName = "Has the extension in capitals")]
    [DataRow("Version 1.2", "Version 1.2", DisplayName = "Has a dot of its own")]
    [DataRow("Lunch: yes/no?", "Lunch_ yes_no_", DisplayName = "Has characters a file name can't have")]
    [DataRow("Milk\nEggs", "Milk_Eggs", DisplayName = "Has two lines")]
    [DataRow(" Notes... ", "Notes", DisplayName = "Ends with dots and spaces")]
    [DataRow("", "App backup", DisplayName = "Is empty, so the type's name is used")]
    [DataRow("..", "App backup", DisplayName = "Has nothing usable, so the type's name is used")]
    public async Task SaveFileAsync_SuggestedName_BecomesAValidOne(string suggestedName, string expected)
    {
        await CreateService().SaveFileAsync(suggestedName, ".json", "App backup", Stream.Null);

        _platform.Saved!.Name.Should().Be(expected);
    }

    [TestMethod]
    public async Task SaveFileAsync_LongName_LeavesRoomForTheExtension()
    {
        await CreateService().SaveFileAsync(new string('a', 300), ".json", "App backup", Stream.Null);

        _platform.Saved!.Name.Should().Be(new string('a', 250));
    }

    [TestMethod]
    public async Task SaveFileAsync_LongName_DoesNotCutAnEmojiInHalf()
    {
        await CreateService().SaveFileAsync(new string('a', 249) + "🎉🎉", ".json", "App backup", Stream.Null);

        _platform.Saved!.Name.Should().Be(new string('a', 249));
    }

    [TestMethod]
    public async Task SaveFileAsync_LongNameCutAfterAWord_HasNoSpaceAtTheEnd()
    {
        await CreateService().SaveFileAsync(new string('a', 249) + " and more", ".json", "App backup", Stream.Null);

        _platform.Saved!.Name.Should().Be(new string('a', 249));
    }

    [TestMethod]
    public async Task AnyDialog_WhileAnotherOneIsOpen_CountsAsCancelled()
    {
        TaskCompletionSource userDecides = new();
        _platform.UserDecides = userDecides.Task;
        _platform.Picked = [CreateFile("trip.gpx")];
        var service = CreateService();

        var first = service.PickFileAsync([".gpx"]);
        var second = service.PickFileAsync([".gpx"]);
        var save = service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);
        userDecides.SetResult();

        (await second).Should().BeNull();
        (await save).Should().BeFalse();
        (await first)!.Name.Should().Be("trip.gpx");
        _platform.DialogsShown.Should().Be(1);
    }

    [TestMethod]
    public async Task AnyDialog_WhileTheSaveDialogIsOpen_CountsAsCancelled()
    {
        TaskCompletionSource userDecides = new();
        _platform.UserDecides = userDecides.Task;
        _platform.Picked = [CreateFile("trip.gpx")];
        var service = CreateService();

        var save = service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);
        var second = service.PickFileAsync([".gpx"]);
        userDecides.SetResult();

        (await second).Should().BeNull();
        (await save).Should().BeTrue();
        _platform.DialogsShown.Should().Be(1);
    }

    [TestMethod]
    public async Task PickFileAsync_WhileAFileIsStillBeingWritten_Opens()
    {
        TaskCompletionSource written = new();
        _platform.Written = written.Task;
        _platform.Picked = [CreateFile("trip.gpx")];
        var service = CreateService();

        var save = service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);
        var file = await service.PickFileAsync([".gpx"]);

        file.Should().NotBeNull();
        save.IsCompleted.Should().BeFalse();
        written.SetResult();
        (await save).Should().BeTrue();
    }

    [TestMethod]
    public async Task SaveFileAsync_WhileAFileIsStillBeingWritten_ReturnsFalseAndWarns()
    {
        TaskCompletionSource written = new();
        _platform.Written = written.Task;
        var service = CreateService();

        var first = service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);
        var second = service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);
        written.SetResult();

        (await second).Should().BeFalse();
        (await first).Should().BeTrue();
        _platform.DialogsShown.Should().Be(1);
        _logger.Warnings.Should().ContainSingle();
    }

    [TestMethod]
    public async Task SaveFileAsync_AfterWritingFailed_SavesAgain()
    {
        var service = CreateService();
        _platform.Written = Task.FromException(new IOException());
        await service.Invoking(s => s.SaveFileAsync("Backup", ".json", "App backup", Stream.Null)).Should().ThrowAsync<IOException>();

        _platform.Written = Task.CompletedTask;
        var saved = await service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null);

        saved.Should().BeTrue();
    }

    [TestMethod]
    public async Task PickFileAsync_AfterTheDialogFailed_OpensAgain()
    {
        var service = CreateService();
        _platform.Error = new InvalidOperationException();
        await service.Invoking(s => s.PickFileAsync([".gpx"])).Should().ThrowAsync<InvalidOperationException>();

        _platform.Error = null;
        await service.PickFileAsync([".gpx"]);

        _platform.DialogsShown.Should().Be(2);
    }

    [TestMethod]
    public async Task AnyDialog_NotSupportedHere_DoesNothingAndWarns()
    {
        _platform.CanOpen = false;
        _platform.CanSave = false;
        var service = CreateService();

        service.CanOpen.Should().BeFalse();
        service.CanSave.Should().BeFalse();
        (await service.PickFileAsync([".gpx"])).Should().BeNull();
        (await service.SaveFileAsync("Backup", ".json", "App backup", Stream.Null)).Should().BeFalse();

        _platform.DialogsShown.Should().Be(0);
        _logger.Warnings.Should().HaveCount(2);
    }

    private IFilePickerService CreateService() => new FilePickerService(_platform, _logger);

    private static PickedFile CreateFile(string name, string content = "") =>
        new(name, () => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(content))));

    private sealed record SavedFile(string Name, string Extension, string TypeName, string Content);

    private sealed class FakeFilePickerPlatform : IFilePickerPlatform
    {
        public bool CanOpen { get; set; } = true;

        public bool CanSave { get; set; } = true;

        public IReadOnlyList<PickedFile> Picked { get; set; } = [];

        public bool CancelsSaving { get; set; }

        public Exception? Error { get; set; }

        public Task UserDecides { get; set; } = Task.CompletedTask;

        public Task Written { get; set; } = Task.CompletedTask;

        public int DialogsShown { get; private set; }

        public string[]? Extensions { get; private set; }

        public PickerLocationId? StartLocation { get; private set; }

        public bool? AllowedMultiple { get; private set; }

        public SavedFile? Saved { get; private set; }

        public async Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple)
        {
            (Extensions, StartLocation, AllowedMultiple) = (extensions, startLocation, allowMultiple);
            await ShowDialogAsync();
            return Picked;
        }

        public async Task<Func<Stream, Task>?> PickSaveFileAsync(string name, string extension, string typeName)
        {
            await ShowDialogAsync();
            if (CancelsSaving)
            {
                return null;
            }

            return async content =>
            {
                await Written;
                using StreamReader reader = new(content);
                Saved = new(name, extension, typeName, await reader.ReadToEndAsync());
            };
        }

        private async Task ShowDialogAsync()
        {
            DialogsShown++;
            if (Error is not null)
            {
                throw Error;
            }

            await UserDecides;
        }
    }

    private sealed class RecordingLogger : ILogger<FilePickerService>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
