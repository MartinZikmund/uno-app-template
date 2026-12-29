using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Navigation;

/// <summary>
/// An app that forgets one of these registrations compiles and starts, and fails only when somebody opens the page.
/// Tests can't use the app project, so these read its code. A new page needs no change here.
/// </summary>
[TestClass]
public partial class PageRegistrationTests
{
    private static readonly string _code = ReadCode(Path.Combine(FindRepoRoot(), "src"));

    [TestMethod]
    public void ViewModels_OfViews_AreServices()
    {
        var viewModels = Find(View());

        viewModels.Should().NotBeEmpty("this test would otherwise check nothing");
        viewModels.Except(Find(Service())).Select(name => $"{name} is missing: services.AddTransient<{name}>();").Should().Equal([]);
    }

    [TestMethod]
    public void ViewModels_PassedToNavigate_HaveAView()
    {
        var viewModels = Find(Navigation());

        viewModels.Should().NotBeEmpty("this test would otherwise check nothing");
        viewModels.Except(Find(Page())).Select(name => $"{name} is missing: service.RegisterView(typeof(...), typeof({name}));").Should().Equal([]);
    }

    [TestMethod]
    public void Views_PassedToRegisterView_BelongToTheirViewModel()
    {
        // A mix-up opens the wrong page, without an error. The view model is in the base class of the view.
        var bases = ViewClass().Matches(_code).ToLookup(match => match.Groups["name"].Value, match => match.Groups["base"].Value);
        var viewModels = View().Matches(_code).ToLookup(match => match.Groups["name"].Value, match => match.Groups["type"].Value);
        var mixedUp =
            from page in Page().Matches(_code)
            let view = page.Groups["view"].Value
            let viewModel = page.Groups["type"].Value
            where !bases[view].SelectMany(name => viewModels[name]).Contains(viewModel)
            select $"{view} is registered with {viewModel}, which isn't its view model";

        mixedUp.Should().Equal([]);
    }

    private static List<string> Find(Regex use) => [.. use.Matches(_code).Select(match => match.Groups["type"].Value).Distinct()];

    private static string ReadCode(string folder)
    {
        var files =
            from file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            let path = Path.GetRelativePath(folder, file).Replace('\\', '/')
            where !path.Contains("/bin/") && !path.Contains("/obj/")
            select Comment().Replace(File.ReadAllText(file), "");

        return string.Join('\n', files);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "version.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root (version.json) not found.");
    }

    [GeneratedRegex(@"//.*")]
    private static partial Regex Comment();

    // class SettingsViewBase : ViewBase<SettingsViewModel>
    [GeneratedRegex(@"\bclass\s+(?<name>\w+)\s*:\s*([\w:]+\.)*ViewBase<([\w:]+\.)*(?<type>\w+)>")]
    private static partial Regex View();

    // class SettingsView : SettingsViewBase
    [GeneratedRegex(@"\bclass\s+(?<name>\w+)\s*:\s*([\w:]+\.)*(?<base>\w+)")]
    private static partial Regex ViewClass();

    // AddTransient<Type>(), AddScoped<Type, Implementation>() and AddSingleton(sp => new Type())
    [GeneratedRegex(@"\b(Try)?Add\w+(<|\((\w+\s*=>\s*)?new\s+)([\w:]+\.)*(?<type>\w+)")]
    private static partial Regex Service();

    [GeneratedRegex(@"\bNavigate<([\w:]+\.)*(?!TViewModel>)(?<type>\w+)>")]
    private static partial Regex Navigation();

    [GeneratedRegex(@"\bRegisterView\(\s*typeof\(([\w:]+\.)*(?<view>\w+)\)\s*,\s*typeof\(([\w:]+\.)*(?<type>\w+)\)")]
    private static partial Regex Page();
}
