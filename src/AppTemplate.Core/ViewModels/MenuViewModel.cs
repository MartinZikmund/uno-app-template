using AppTemplate.Core.Commands;

namespace AppTemplate.Core.ViewModels;

/// <summary>
/// The menus and bars as they are for the open page. They come from <see cref="AppCommands"/>.
/// </summary>
public sealed partial class MenuViewModel : ObservableObject
{
    private const int MaxPhoneBarCommands = 5;

    private readonly List<AppMenu> _menus;
    private readonly List<AppCommand> _bar;
    private readonly List<AppCommand> _barEnd;
    private readonly List<AppCommand> _commands;

    public MenuViewModel(AppCommands commands, WindowShellViewModel window)
        : this(commands.Menus, commands.Bar, commands.BarEnd, window)
    {
    }

    public MenuViewModel(List<AppMenu> menus, List<AppCommand> bar, List<AppCommand> barEnd, WindowShellViewModel window)
    {
        _menus = menus;
        _bar = bar;
        _barEnd = barEnd;
        _commands = [.. menus.SelectMany(menu => menu.Groups).SelectMany(group => group).Concat(bar).Concat(barEnd).Distinct()];

        Follow(window.CurrentPage);
        window.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WindowShellViewModel.CurrentPage) && Follow(window.CurrentPage))
            {
                OnPropertyChanged(string.Empty);
            }
        };
    }

    public List<AppMenu> Menus => [.. _menus.Select(menu => menu.WithoutMissing()).Where(menu => menu.Groups.Count > 0)];

    /// <summary>The commands in the row below the menus.</summary>
    public List<AppCommand> Bar => Present(_bar);

    /// <summary>The commands at the other end of that row.</summary>
    public List<AppCommand> BarEnd => Present(_barEnd);

    /// <summary>The commands at the bottom of a phone, as many as fit. The others are in the menus.</summary>
    public List<AppCommand> PhoneBar => [.. Bar.Take(MaxPhoneBarCommands - BarEnd.Count), .. BarEnd];

    /// <summary>The shortcuts of all commands, also of pages that aren't open.</summary>
    public List<Shortcut> Shortcuts => [.. _commands.Select(command => command.Shortcut).OfType<Shortcut>().Distinct()];

    /// <summary>Runs the command with this shortcut, unless it's disabled or its page isn't open.</summary>
    public bool TryRun(Shortcut shortcut)
    {
        // Pages can have the same shortcut for different things.
        var command = _commands.Find(command => command.Shortcut == shortcut && command.Command is not null)?.Command;
        if (command?.CanExecute(null) != true)
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private static List<AppCommand> Present(List<AppCommand> commands) => [.. commands.Where(command => command.Command is not null)];

    // Every command has to follow, so no Any here: it stops at the first change.
    private bool Follow(ViewModelBase? page) => _commands.Count(command => command.Follow(page)) > 0;
}
