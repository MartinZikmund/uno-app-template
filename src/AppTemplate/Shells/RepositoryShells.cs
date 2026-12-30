using AppTemplate.Core.Navigation;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml.Automation;
using Windows.Storage;

namespace AppTemplate.Shells;

/// <summary>
/// Only in the template's repository, which has every shell while an app has one. Dev builds choose theirs in Settings.
/// </summary>
internal static class RepositoryShells
{
    private const string SettingKey = "RepositoryShell";
    private const string Option = "--shell=";

    public static IReadOnlyList<string> Names { get; private set; } = [];

    /// <summary>Used from the next start on.</summary>
    public static string? Chosen
    {
        get => ApplicationData.Current.LocalSettings.Values[SettingKey] as string;
        set => ApplicationData.Current.LocalSettings.Values[SettingKey] = value;
    }

    /// <summary>
    /// Leaves one of the registered shells: the one from the command line, which CI uses, the chosen one, or the first.
    /// </summary>
    public static void KeepChosen(IServiceCollection services)
    {
        var shells = services.Where(service => service.ServiceType == typeof(IShell)).ToList();
        Names = shells.Select(shell => shell.ImplementationType!.Name).ToList();

        var requested = Environment.GetCommandLineArgs().FirstOrDefault(argument => argument.StartsWith(Option, StringComparison.Ordinal))?[Option.Length..];
        if (requested is not null && !Names.Contains(requested))
        {
            throw new InvalidOperationException($"There is no shell called {requested}.");
        }

        var name = requested ?? Chosen;
        var kept = shells.Find(shell => AppEnvironment.IsDevChannel && shell.ImplementationType!.Name == name) ?? shells[0];
        foreach (var other in shells.Where(shell => shell != kept))
        {
            services.Remove(other);
        }
    }

    /// <summary>The folders, the notes and the start page each belong to one shell.</summary>
    public static void LeaveOutSectionsOfOtherShells(IServiceCollection services)
    {
        var shell = services.Single(service => service.ServiceType == typeof(IShell)).ImplementationType;
        services.AddScoped(sp => new SectionsViewModel(
            AppSections.All.Where(section => section.Section switch
            {
                NavigationSection.Folders => shell == typeof(ExplorerShell),
                NavigationSection.Notes => shell == typeof(MailShell),
                NavigationSection.Start => shell == typeof(TilesShell),
                _ => true,
            }),
            sp.GetRequiredService<INavigationService>(),
            sp.GetRequiredService<IStringLocalizer>()));
    }
}

public sealed partial class RepositoryShellCard : SettingsCard
{
    public RepositoryShellCard()
    {
        Header = "Shell";
        Description = "Only in the template's repository. Restart to see it.";
        HeaderIcon = new FontIcon { Glyph = "\uE737" };
        Visibility = AppEnvironment.IsDevChannel ? Visibility.Visible : Visibility.Collapsed;

        ComboBox shells = new()
        {
            ItemsSource = RepositoryShells.Names,
            SelectedItem = RepositoryShells.Chosen ?? RepositoryShells.Names[0],
        };
        AutomationProperties.SetAutomationId(shells, "ShellComboBox");
        shells.SelectionChanged += (_, _) => RepositoryShells.Chosen = (string)shells.SelectedItem;
        Content = shells;
    }
}
