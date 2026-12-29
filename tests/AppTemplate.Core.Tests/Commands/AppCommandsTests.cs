using AppTemplate.Core.Commands;
//#if (useDialogs)
using AppTemplate.Core.Infrastructure;
//#endif
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
//#if (useDialogs)
using AppTemplate.Services.Dialogs;
//#endif
//#if (rating)
using AppTemplate.Services.Rating;
//#endif
using AwesomeAssertions;
using Moq;

namespace AppTemplate.Core.Tests.Commands;

[TestClass]
public class AppCommandsTests
{
    private readonly FakeNavigationService _navigation = new();
    private readonly SectionsViewModel _sections;
    private readonly WindowShellViewModel _window;
    private readonly AppCommands _commands;
    //#if (useDialogs)
    private readonly Mock<IDialogService> _dialogs = new();
    //#endif

    public AppCommandsTests()
    {
        FakeStringLocalizer localizer = new(new Dictionary<string, string>
        {
            ["ApplicationName"] = "My App",
            ["VersionFormat"] = "Version {0}",
        });
        _sections = new(AppSections.All, _navigation, localizer);
        _window = new(
            _navigation,
            //#if (rating)
            Mock.Of<IAppRatingService>(),
            //#endif
            localizer);
        _commands = new(
            _sections,
            _window,
            //#if (useDialogs)
            Mock.Of<IApplication>(application => application.AppVersion == "1.2.3"),
            _dialogs.Object,
            //#endif
            localizer);
    }

    private List<AppCommand> InMenus => [.. _commands.Menus.SelectMany(menu => menu.Groups).SelectMany(group => group)];

    [TestMethod]
    public void Menus_OpenEverySection()
    {
        foreach (var section in AppSections.All)
        {
            _navigation.Navigated.Clear();

            InMenus.Single(command => command.Id == $"{section.Section}").Command!.Execute(null);

            _navigation.Navigated.Should().ContainSingle($"{section.Section} opens its page");
        }
    }

    [TestMethod]
    public void Bars_HaveOnlyCommandsOfTheMenus()
    {
        InMenus.Should().Contain(_commands.Bar, "a phone's bar has no room for all of them");
        InMenus.Should().Contain(_commands.BarEnd);
    }

    [TestMethod]
    public void Commands_HaveTheirOwnIdsAndShortcuts()
    {
        // Pages are never open at the same time, so two of them can have the same.
        var always = InMenus.Where(command => command.Command is not null).ToList();
        var ofPages = InMenus.Except(always).ToList();

        always.Select(command => command.Id).Should().OnlyHaveUniqueItems()
            .And.NotIntersectWith(ofPages.Select(command => command.Id));
        always.Select(command => command.Shortcut).OfType<Shortcut>().Should().OnlyHaveUniqueItems()
            .And.NotIntersectWith(ofPages.Select(command => command.Shortcut).OfType<Shortcut>());
    }

    [TestMethod]
    public void Back_HasTheShortcutOfTheSystem() =>
        InMenus.Single(command => command.Id == "Back").Shortcut.Should().Be(Shortcut.Back());

    [TestMethod]
    public void Settings_IsAlwaysInTheRow() =>
        _commands.BarEnd.Should().Contain(command => command.Id == "Settings", "UI tests start with its button, SettingsItem");

    [TestMethod]
    public void Back_IsEnabledOnlyWhenThereIsAPageToGoBackTo()
    {
        var back = InMenus.Single(command => command.Id == "Back").Command!;
        var changes = 0;
        back.CanExecuteChanged += (_, _) => changes++;
        back.CanExecute(null).Should().BeFalse();

        _navigation.CanGoBack = true;
        _window.NotifyCanGoBackChanged();

        back.CanExecute(null).Should().BeTrue();
        changes.Should().Be(1);
    }

    [TestMethod]
    public void Exit_ClosesTheWindow()
    {
        Mock<IClosableWindow> window = new();
        _commands.Window = window.Object;

        var exit = InMenus.SingleOrDefault(command => command.Id == "Exit");

        (exit is not null).Should().Be(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "macOS has Quit in its own menu");
        exit?.Command!.Execute(null);
        window.Verify(w => w.Close(), exit is null ? Times.Never() : Times.Once());
    }
    //#if (useDialogs)

    [TestMethod]
    public void About_ShowsNameAndVersion()
    {
        InMenus.Single(command => command.Id == "About").Command!.Execute(null);

        _dialogs.Verify(dialogs => dialogs.ShowAsync("My App", It.Is<string>(text => text.EndsWith("Version 1.2.3"))), Times.Once);
    }
    //#endif
}
