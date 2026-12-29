using AwesomeAssertions;
using MZikmund.UnoApp.Wizard;

namespace Template.SelfTests.Wizard;

[TestClass]
public class ManifestTests
{
    [TestMethod]
    public void Parse_RealTemplateConfig_ExposesPlatformsAndFeatures()
    {
        var manifest = WizardTestData.RealManifest();

        manifest.ShortName.Should().Be("mzuno-app");
        manifest.Platforms.Select(p => p.Id).Should().BeEquivalentTo("android", "ios", "tvos", "windows", "desktop", "wasm");
        manifest.FindFeature("rating")!.CliName.Should().Be("rating");
        manifest.FindFeature("displayRequest")!.CliName.Should().Be("display-request");
        manifest.FindFeature("display-request")!.Id.Should().Be("displayRequest");
        manifest.Parameters.Select(p => p.CliName).Should().BeEquivalentTo("title", "app-id", "publisher", "github-repo", "shell");
    }

    [TestMethod]
    public void Parse_RealTemplateConfig_OffersTheShellsWithTheDefaultFirst()
    {
        var parameters = WizardTestData.RealManifest().Parameters;

        var shell = parameters.Single(p => p.Id == "shell");
        shell.Choices!.Select(choice => choice.Id).Should().StartWith(["left", "top"]);
        shell.DefaultValue.Should().Be("left", "the wizards highlight the first choice");
        parameters.Where(p => p.Id != "shell").Should().OnlyContain(p => p.Choices == null);
    }

    [TestMethod]
    public void Parse_FeatureMissingFromWizardJson_Throws()
    {
        var parse = () => TemplateManifest.Parse(
            """{ "shortName": "x", "symbols": { "platforms": { "type": "parameter", "datatype": "choice", "choices": [] }, "orphan": { "type": "parameter", "datatype": "bool", "defaultValue": "true", "displayName": "O", "description": "O" } } }""",
            """{ "symbolInfo": {} }""",
            """{ "groups": [], "requires": {} }""");

        parse.Should().Throw<InvalidDataException>().WithMessage("*orphan*");
    }

    [TestMethod]
    public void Parse_WizardJsonListsUnknownFeature_Throws()
    {
        var parse = () => TemplateManifest.Parse(
            """{ "shortName": "x", "symbols": { "platforms": { "type": "parameter", "datatype": "choice", "choices": [] } } }""",
            """{ "symbolInfo": {} }""",
            """{ "groups": [ { "id": "g", "title": "G", "description": "D", "icon": "x", "features": [ "ghost" ] } ], "requires": {} }""");

        parse.Should().Throw<InvalidDataException>().WithMessage("*ghost*");
    }

    [TestMethod]
    [DataRow("""{ "groups": [ { "id": "g", "title": "G", "description": "D", "icon": "x", "features": [ "a" ] } ], "requires": {} }""", "")]
    [DataRow("""{ "groups": [ { "id": "g", "title": "G", "description": "D", "icon": "x", "features": [ "a" ] } ], "icons": { "a": "y" }, "requires": {} }""", "y")]
    public void Parse_FeatureIcon_IsOptional(string wizard, string expected)
    {
        var manifest = TemplateManifest.Parse(
            """{ "shortName": "x", "symbols": { "platforms": { "type": "parameter", "datatype": "choice", "choices": [] }, "a": { "type": "parameter", "datatype": "bool", "defaultValue": "true", "displayName": "A", "description": "A" } } }""",
            """{ "symbolInfo": {} }""",
            wizard);

        manifest.FindFeature("a")!.Icon.Should().Be(expected);
    }

    [TestMethod]
    public void RealConfig_EveryFeatureHasACliNameAndAnIdeEntry()
    {
        var manifest = WizardTestData.RealManifest();
        var ideHost = WizardTestData.ReadConfig("ide.host.json");

        foreach (var feature in manifest.Features)
        {
            ideHost.Should().Contain($"\"{feature.Id}\"", "the Visual Studio dialog lists every feature");
            feature.CliName.Should().MatchRegex("^[a-z][a-z-]*$");
        }
    }

    [TestMethod]
    public void RealConfig_EveryRequirementIsAKnownFeature()
    {
        var manifest = WizardTestData.RealManifest();

        foreach (var (feature, requirements) in manifest.Requires)
        {
            manifest.FindFeature(feature).Should().NotBeNull();
            requirements.Should().OnlyContain(requirement => manifest.FindFeature(requirement) != null);
        }
    }

    [TestMethod]
    public void RealConfig_ShellIsInTheIdeDialogAndTheStateFile()
    {
        WizardTestData.ReadConfig("ide.host.json").Should().Contain("\"shell\"");
        File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "template", "overlay", ".template-state.json"))
            .Should().Contain("\"shell\": \"__opt_shell__\"");
    }

    [TestMethod]
    public void RealConfig_StateFileRecordsEveryFeature()
    {
        var manifest = WizardTestData.RealManifest();
        var state = File.ReadAllText(Path.Combine(WizardTestData.RepoRoot, "template", "overlay", ".template-state.json"));

        foreach (var feature in manifest.Features)
        {
            state.Should().Contain($"\"{feature.Id}\": \"__opt_{feature.Id}__\"");
        }
    }

    [TestMethod]
    [DataRow("""{ "type": "parameter", "datatype": "int", "defaultValue": "3", "displayName": "O", "description": "O" }""")]
    [DataRow("""{ "type": "parameter", "datatype": "choice", "allowMultipleValues": true, "choices": [], "defaultValue": "", "displayName": "O", "description": "O" }""")]
    public void Parse_OptionTheWizardsHaveNoControlFor_Throws(string symbol)
    {
        var parse = () => TemplateManifest.Parse(
            $$"""{ "shortName": "x", "symbols": { "platforms": { "type": "parameter", "datatype": "choice", "choices": [] }, "odd": {{symbol}} } }""",
            """{ "symbolInfo": {} }""",
            """{ "groups": [], "requires": {} }""");

        parse.Should().Throw<InvalidDataException>().WithMessage("*odd*");
    }

    [TestMethod]
    [DataRow("platforms")]
    [DataRow("features")]
    [DataRow("without")]
    public void Parse_StartingPointListsAnUnknownId_Throws(string property)
    {
        var parse = () => TemplateManifest.Parse(
            """{ "shortName": "x", "symbols": { "platforms": { "type": "parameter", "datatype": "choice", "choices": [] } } }""",
            """{ "symbolInfo": {} }""",
            $$"""{ "groups": [], "requires": {}, "startingPoints": [ { "id": "s", "title": "S", "description": "S", "{{property}}": [ "ghost" ] } ] }""");

        parse.Should().Throw<InvalidDataException>().WithMessage("*'s'*ghost*");
    }

    [TestMethod]
    public void RealConfig_FirstStartingPointIsWhatTheTemplateDefaultsTo()
    {
        var manifest = WizardTestData.RealManifest();

        new WizardSelection(manifest).Matches(manifest.StartingPoints[0]).Should().BeTrue("the wizard starts with it chosen");
        manifest.StartingPoints.Select(point => point.Id).Should().OnlyHaveUniqueItems().And.NotContain("own", "that's the user's own mix");
    }

    [TestMethod]
    public void RealConfig_StartingPointsKeepWhatTheirFeaturesNeed()
    {
        var manifest = WizardTestData.RealManifest();

        foreach (var point in manifest.StartingPoints)
        {
            WizardSelection selection = new(manifest);
            selection.Apply(point);

            selection.Matches(point).Should().BeTrue($"'{point.Id}' leaves out something that one of its features needs");
        }
    }

    [TestMethod]
    public void RealConfig_MacAppStoreOnlyComesWithDesktop()
    {
        foreach (var point in WizardTestData.RealManifest().StartingPoints.Where(point => !point.Platforms.Contains("desktop")))
        {
            point.Features.Should().NotContain("macAppStore", $"'{point.Id}' has no Desktop platform to package");
        }
    }
}
