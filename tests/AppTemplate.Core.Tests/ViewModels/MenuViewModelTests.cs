using System.Windows.Input;
using AppTemplate.Core.Commands;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
//#if (rating)
using Moq;
//#endif
using Windows.System;

namespace AppTemplate.Core.Tests.ViewModels;

[TestClass]
public class MenuViewModelTests
{
    private static readonly Shortcut _ctrlS = Shortcut.Ctrl(VirtualKey.S);
    private static readonly AppCommand _about = Command("About");
    private static readonly AppCommand _settings = Command("Settings");

    private readonly WindowShellViewModel _window = new(
        new FakeNavigationService(),
        //#if (rating)
        Mock.Of<IAppRatingService>(),
        //#endif
        new FakeStringLocalizer());

    private readonly AppCommand _save = AppCommand.ForPage<EditorViewModel>("Save", "Save", page => page.SaveCommand, shortcut: _ctrlS);
    private readonly AppCommand _undo = AppCommand.ForPage<ICanUndo>("Undo", "Undo", page => page.UndoCommand);

    [TestMethod]
    public void PageCommands_PageIsNotOpen_LeaveNoEmptyMenusAndNoGaps()
    {
        var menu = CreateMenu();

        _window.ShowPage(new OtherViewModel());

        Describe(menu).Should().Be("File: Settings | Help: About");
        menu.Bar.Should().Equal(_about);
        menu.PhoneBar.Should().Equal(_about, _settings);
    }

    [TestMethod]
    public void PageCommands_PageOpens_AreShown()
    {
        var menu = CreateMenu();
        var changes = CountChanges(menu);

        _window.ShowPage(new EditorViewModel());

        changes().Should().Be(1);
        Describe(menu).Should().Be("File: Save - Settings | Edit: Undo | Help: About");
        menu.Bar.Should().Equal(_save, _undo, _about);
    }

    [TestMethod]
    public void PageCommands_AnotherPageOpens_AreGone()
    {
        var menu = CreateMenu();
        _window.ShowPage(new EditorViewModel());
        var changes = CountChanges(menu);

        _window.ShowPage(new OtherViewModel());

        changes().Should().Be(1);
        Describe(menu).Should().Be("File: Settings | Help: About");
    }

    [TestMethod]
    public void PageCommands_SamePageOpensAgain_RunOnTheNewOne()
    {
        var menu = CreateMenu();
        _window.ShowPage(new EditorViewModel());
        var changes = CountChanges(menu);
        EditorViewModel page = new();

        _window.ShowPage(page);
        menu.TryRun(_ctrlS).Should().BeTrue();

        changes().Should().Be(1, "buttons have to take the new page's commands");
        page.Saved.Should().Be(1);
    }

    [TestMethod]
    public void Menus_PagesWithoutCommands_StayTheSame()
    {
        var menu = CreateMenu();
        var changes = CountChanges(menu);

        _window.ShowPage(new OtherViewModel());
        _window.ShowPage(new OtherViewModel());

        changes().Should().Be(0);
    }

    [TestMethod]
    public void TryRun_DisabledOrMissing_DoesNothing()
    {
        var menu = CreateMenu();
        menu.TryRun(_ctrlS).Should().BeFalse("its page isn't open");

        EditorViewModel page = new() { CanSave = false };
        _window.ShowPage(page);

        menu.TryRun(_ctrlS).Should().BeFalse("it's disabled");
        page.Saved.Should().Be(0);
    }

    [TestMethod]
    public void TryRun_TwoPagesShareAShortcut_RunsTheOpenOnes()
    {
        MenuViewModel menu = new([new("File", "File", [Page<OtherViewModel>("Other"), _save])], [], [], _window);
        EditorViewModel page = new();
        _window.ShowPage(page);

        menu.Shortcuts.Should().Equal(_ctrlS);
        menu.TryRun(_ctrlS).Should().BeTrue();
        page.Saved.Should().Be(1);

        static AppCommand Page<TPage>(string id) where TPage : class =>
            AppCommand.ForPage<TPage>(id, id, _ => throw new InvalidOperationException("its page isn't open"), shortcut: _ctrlS);
    }

    [TestMethod]
    public void PhoneBar_MoreThanFit_KeepsTheEnd()
    {
        List<AppCommand> many = [.. Enumerable.Range(1, 9).Select(number => Command($"{number}"))];

        MenuViewModel menu = new([], many, [_settings], _window);

        menu.PhoneBar.Should().Equal([.. many.Take(4), _settings]);
        menu.Bar.Should().Equal(many);
    }

    private static AppCommand Command(string id) => new(id, id, new RelayCommand(() => { }));

    private static string Describe(MenuViewModel menu) =>
        string.Join(" | ", menu.Menus.Select(m =>
            $"{m.Title}: {string.Join(" - ", m.Groups.Select(group => string.Join(", ", group.Select(command => command.Title))))}"));

    private static Func<int> CountChanges(MenuViewModel menu)
    {
        var count = 0;
        menu.PropertyChanged += (_, _) => count++;
        return () => count;
    }

    private MenuViewModel CreateMenu() => new(
        [
            new("File", "File", [_save], [_settings]),
            new("Edit", "Edit", [_undo]),
            new("Help", "Help", [_about]),
        ],
        [_save, _undo, _about],
        [_settings],
        _window);

    private interface ICanUndo
    {
        ICommand UndoCommand { get; }
    }

    private sealed class EditorViewModel : ViewModelBase, ICanUndo
    {
        public EditorViewModel() => SaveCommand = new RelayCommand(() => Saved++, () => CanSave);

        public bool CanSave { get; init; } = true;

        public int Saved { get; private set; }

        public ICommand SaveCommand { get; }

        public ICommand UndoCommand { get; } = new RelayCommand(() => { });
    }

    private sealed class OtherViewModel : ViewModelBase;
}
