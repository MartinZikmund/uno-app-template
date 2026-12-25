using System.Xml.Linq;
using AwesomeAssertions;
using Template.SelfTests.Wizard;

namespace Template.SelfTests.Packaging;

[TestClass]
public class ExportComplianceTests
{
    // The template only uses the encryption the system provides. An app that brings its own changes this, so apps don't get this test.
    [TestMethod]
    [DataRow("iOS")]
    [DataRow("tvOS")]
    [DataRow("Desktop/macOS")]
    public void InfoPlist_EveryAppleHead_DeclaresNoNonExemptEncryption(string head)
    {
        var dict = XDocument.Load(Path.Combine(WizardTestData.RepoRoot, "src", "AppTemplate", "Platforms", head, "Info.plist")).Root!.Element("dict")!;

        var key = dict.Elements("key").SingleOrDefault(key => key.Value == "ITSAppUsesNonExemptEncryption");

        key.Should().NotBeNull("App Store Connect asks on every upload without it");
        ((XElement)key!.NextNode!).Name.LocalName.Should().Be("false");
    }
}
