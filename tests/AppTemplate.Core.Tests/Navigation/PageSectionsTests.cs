using AppTemplate.Core.Navigation;
using AwesomeAssertions;
using Microsoft.UI.Xaml.Controls;

namespace AppTemplate.Core.Tests.Navigation;

[TestClass]
public partial class PageSectionsTests
{
    [TestMethod]
    public void Find_PageWithASection_IsThatOne()
        => PageSections.Find([typeof(HomePage), typeof(DetailsPage), typeof(SettingsPage)]).Should().Be(NavigationSection.Settings);

    [TestMethod]
    [DataRow(typeof(HomePage), NavigationSection.Main)]
    [DataRow(typeof(SettingsPage), NavigationSection.Settings)]
    public void Find_PageWithoutASection_IsTheOneItWasOpenedFrom(Type from, NavigationSection expected)
        => PageSections.Find([typeof(SettingsPage), typeof(HomePage), from, typeof(DetailsPage), typeof(DetailsPage)]).Should().Be(expected);

    [TestMethod]
    public void Find_NoPageHasASection_IsNone()
    {
        PageSections.Find([]).Should().BeNull();
        PageSections.Find([typeof(DetailsPage)]).Should().BeNull();
    }

    [TestMethod]
    public void GetInfo_AttributeOnABaseClass_Counts()
        => PageSections.GetInfo(typeof(SpecialSettingsPage))!.Section.Should().Be(NavigationSection.Settings);

    [NavigationInfo(NavigationSection.Main)]
    private sealed partial class HomePage : Page;

    [NavigationInfo(NavigationSection.Settings)]
    private partial class SettingsPage : Page;

    private sealed partial class SpecialSettingsPage : SettingsPage;

    private sealed partial class DetailsPage : Page;
}
