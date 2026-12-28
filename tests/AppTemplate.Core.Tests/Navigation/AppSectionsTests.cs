using System.Xml.Linq;
using AppTemplate.Core.Navigation;
using AppTemplate.Core.Tests.Fakes;
using AppTemplate.Core.ViewModels;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Navigation;

[TestClass]
public class AppSectionsTests
{
    [TestMethod]
    public void All_ListsEachSectionOnce() =>
        AppSections.All.Select(section => section.Section).Should().OnlyHaveUniqueItems();

    [TestMethod]
    public void All_TitlesExistInEveryLanguage()
    {
        foreach (var file in Directory.GetFiles(StringsFolder(), "*.resw", SearchOption.AllDirectories))
        {
            var keys = XDocument.Load(file).Descendants("data").Select(data => (string?)data.Attribute("name"));

            keys.Should().Contain(AppSections.All.Select(section => section.TitleKey), $"{file} must have every section's title");
        }
    }

    [TestMethod]
    public void All_HasSettingsAtTheBottom()
    {
        FakeNavigationService navigation = new();
        var settings = AppSections.All.Single(section => section.Section == NavigationSection.Settings);

        settings.Open(navigation);

        settings.IsFooter.Should().BeTrue();
        new SectionItem(settings, "Settings").AutomationId.Should().Be("SettingsItem", "UI tests open Settings by it in every shell");
        navigation.Navigated.Should().Equal(typeof(SettingsViewModel));
    }

    private static string StringsFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "version.json")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull();
        return Path.Combine(directory!.FullName, "src", "AppTemplate", "Strings");
    }
}
