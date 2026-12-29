using AwesomeAssertions;
using MZikmund.UnoApp.Wizard;

namespace Template.SelfTests.Wizard;

[TestClass]
public class WizardSelectionTests
{
    private static WizardSelection NewSelection(string name = "Contoso") => new(WizardTestData.RealManifest()) { Name = name };

    [TestMethod]
    public void Defaults_EverythingOn_CommandStaysMinimal()
    {
        var selection = NewSelection();

        selection.ToCommandLine().Should().Be("dotnet new mzuno-app -n Contoso");
        selection.Validate().Should().BeEmpty();
    }

    [TestMethod]
    public void SetFeature_On_PullsInRequirements()
    {
        var selection = NewSelection();
        selection.SetFeature("fileLogging", false);
        selection.SetFeature("dialogs", false);

        selection.SetFeature("fileLogging", true);

        selection.IsEnabled("dialogs").Should().BeTrue();
    }

    [TestMethod]
    public void SetFeature_OffWhileRequired_IsRefused()
    {
        var selection = NewSelection();

        selection.SetFeature("dialogs", false).Should().BeFalse();

        selection.IsEnabled("dialogs").Should().BeTrue();
        selection.RequiredBy("dialogs").Should().BeEquivalentTo("fileLogging");
    }

    [TestMethod]
    public void SetFeature_OffOnceNothingRequiresIt_Succeeds()
    {
        var selection = NewSelection();
        selection.SetFeature("fileLogging", false);

        selection.SetFeature("dialogs", false).Should().BeTrue();

        selection.IsEnabled("dialogs").Should().BeFalse();
    }

    [TestMethod]
    public void SetFeature_Unknown_Throws()
    {
        var act = () => NewSelection().SetFeature("nope", true);

        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void SetFeatures_DropsBothARequirementAndItsDependent()
    {
        var selection = NewSelection();
        var wanted = selection.Features.Except(["fileLogging", "dialogs"]).ToList();

        var kept = selection.SetFeatures(wanted);

        kept.Should().BeEmpty();
        selection.IsEnabled("fileLogging").Should().BeFalse();
        selection.IsEnabled("dialogs").Should().BeFalse();
    }

    [TestMethod]
    public void SetFeatures_KeepsAndReportsWhatsStillRequired()
    {
        var selection = NewSelection();
        var wanted = selection.Features.Except(["dialogs"]).ToList();

        var kept = selection.SetFeatures(wanted);

        kept.Should().ContainSingle().Which.Should().Be("dialogs");
        selection.IsEnabled("dialogs").Should().BeTrue();
    }

    [TestMethod]
    public void ToDotnetNewArguments_OnlyDifferencesFromDefaults()
    {
        var selection = NewSelection();
        selection.SetFeature("rating", false);
        selection.SetFeature("displayRequest", false);
        selection.SetPlatform("ios", false);
        selection.SetPlatform("tvos", false);
        selection.SetPlatform("android", false);
        selection.SetPlatform("wasm", false);
        selection.SetParameter("appId", "com.contoso.app");
        selection.SetParameter("title", "Contoso App");

        selection.ToCommandLine().Should().Be(
            "dotnet new mzuno-app -n Contoso --title \"Contoso App\" --app-id com.contoso.app " +
            "--platforms windows --platforms desktop --rating false --display-request false");
    }

    [TestMethod]
    public void ToDotnetNewArguments_ParameterEqualToDefault_IsOmitted()
    {
        var selection = NewSelection();
        selection.SetParameter("publisher", "Your Name");

        selection.ToDotnetNewArguments().Should().NotContain("--publisher");
    }

    [TestMethod]
    public void ToDotnetNewArguments_Shell_IsOmittedOnlyWhenDefault()
    {
        var selection = NewSelection();
        selection.SetParameter("shell", "left");
        selection.ToDotnetNewArguments().Should().NotContain("--shell");

        selection.SetParameter("shell", "top");
        selection.ToDotnetNewArguments().Should().ContainInOrder("--shell", "top");
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow("left", true)]
    [DataRow("top", true)]
    [DataRow("sideways", false)]
    public void Validate_Shell(string shell, bool valid)
    {
        var selection = NewSelection();
        selection.SetParameter("shell", shell);

        selection.Validate().Any(problem => problem.Contains("one of: left, top")).Should().Be(!valid);
    }

    [TestMethod]
    public void ToDotnetNewArguments_IncludesOutputDirectory()
    {
        var selection = NewSelection();
        selection.OutputDirectory = "D:/Apps/Contoso";

        selection.ToDotnetNewArguments().Should().ContainInOrder("-o", "D:/Apps/Contoso");
    }

    [TestMethod]
    [DataRow("", "Enter a project name")]
    [DataRow("1Bad", "must start with a letter")]
    [DataRow("My App", "must start with a letter")]
    [DataRow("../evil", "must start with a letter")]
    [DataRow("Contoso.2048", "each part between the dots must start with a letter")]
    [DataRow("Contoso..Photos", "each part between the dots must start with a letter")]
    [DataRow("Contoso.", "each part between the dots must start with a letter")]
    [DataRow(".Contoso", "each part between the dots must start with a letter")]
    [DataRow("AppTemplate", "other than AppTemplate")]
    [DataRow("contoso.new", "can't have 'new' as a part, because that's a reserved word in C#")]
    [DataRow("new", "can't be 'new', because that's a reserved word in C#")]
    [DataRow("Contoso.Windows", "can't have 'Windows' as a part, because the app's code already uses that name")]
    [DataRow("Contoso.System", "can't have 'System' as a part")]
    [DataRow("Contoso.Uno.Photos", "can't have 'Uno' as a part")]
    [DataRow("Contoso.Microsoft", "can't have 'Microsoft' as a part")]
    [DataRow("Contoso.Android", "can't have 'Android' as a part")]
    [DataRow("Contoso.Foundation", "can't have 'Foundation' as a part")]
    [DataRow("Android", "can't be 'Android'")]
    [DataRow("Windows.Photos", "can't start with 'Windows'")]
    [DataRow("Windows", "can't be 'Windows', because the app's code already uses that name")]
    [DataRow("Contoso.Color", "can't have 'Color' as a part")]
    [DataRow("Task", "can't be 'Task'")]
    [DataRow("Contoso.Contoso", "can't have 'Contoso' twice")]
    [DataRow("Services", "can't be 'Services'")]
    [DataRow("Core.Photos", "can't start with 'Core'")]
    public void Validate_BadName_Reports(string name, string expected)
    {
        NewSelection(name).Validate().Should().Contain(problem => problem.Contains(expected));
    }

    [TestMethod]
    [DataRow("Contoso")]
    [DataRow("Contoso.Notes2")]
    [DataRow("Contoso.New", DisplayName = "C# only reserves the lowercase word")]
    [DataRow("contoso.windows", DisplayName = "Only Windows is a namespace")]
    [DataRow("Contoso.WindowsTools")]
    [DataRow("Contoso.Core")]
    [DataRow("Uno.Photos", DisplayName = "At the start, Uno hides nothing")]
    [DataRow("Android.Photos", DisplayName = "At the start, Android hides nothing")]
    public void Validate_GoodName_Passes(string name)
    {
        NewSelection(name).Validate().Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_NoPlatforms_Reports()
    {
        var selection = NewSelection();
        foreach (var platform in selection.Platforms.ToList())
        {
            selection.SetPlatform(platform, false);
        }

        selection.Validate().Should().Contain(problem => problem.Contains("at least one platform"));
    }

    [TestMethod]
    [DataRow("Com.Contoso", false)]
    [DataRow("contoso", false)]
    [DataRow("com.1contoso", false)]
    [DataRow("com.contoso.app", true)]
    public void Validate_AppId(string appId, bool valid)
    {
        var selection = NewSelection();
        selection.SetParameter("appId", appId);

        selection.Validate().Any(problem => problem.Contains("application id")).Should().Be(!valid);
    }

    [TestMethod]
    [DataRow("Contoso", "com.contoso.new", "com.contoso.new doesn't work for Android, because 'new'")]
    [DataRow("Contoso", "com.package.app", "com.package.app doesn't work for Android, because 'package'")]
    [DataRow("Switch", "", "com.example.switch doesn't work for Android, because 'switch'", DisplayName = "The default comes from the name")]
    public void Validate_JavaKeywordInAppId_ReportsOnlyWithAndroid(string name, string appId, string expected)
    {
        var selection = NewSelection(name);
        selection.SetParameter("appId", appId);

        var problem = selection.FindProblems().Should().ContainSingle().Which;
        problem.Field.Should().Be("appId");
        problem.Message.Should().Contain(expected);

        selection.SetPlatform("android", false);
        selection.Validate().Should().BeEmpty();
    }

    [TestMethod]
    public void Validate_LongTitle_Reports()
    {
        var selection = NewSelection();
        selection.SetParameter("title", new string('x', 37));

        selection.Validate().Should().Contain(problem => problem.Contains("display name"));
    }

    [TestMethod]
    [DataRow("Tom & Jerry")]
    [DataRow("A<B")]
    [DataRow("Say \"hi\"")]
    [DataRow("back\\slash")]
    [DataRow("-o=evil")]
    [DataRow("Tom's App")]
    [DataRow("$(Evil)")]
    [DataRow("semi;colon")]
    [DataRow("line\nbreak")]
    public void Validate_TitleOrPublisherThatBreaksGeneratedFiles_Reports(string value)
    {
        var title = NewSelection();
        title.SetParameter("title", value);
        var publisher = NewSelection();
        publisher.SetParameter("publisher", value);

        title.Validate().Should().Contain(problem => problem.Contains("display name"));
        publisher.Validate().Should().Contain(problem => problem.Contains("publisher"));
    }

    [TestMethod]
    [DataRow("Contoso Notes 2")]
    [DataRow("Contoso, Inc.")]
    [DataRow("Žluťoučký kůň")]
    [DataRow("Notes (Beta)")]
    public void Validate_OrdinaryTitleAndPublisher_Pass(string value)
    {
        var selection = NewSelection();
        selection.SetParameter("title", value);
        selection.SetParameter("publisher", value);

        selection.Validate().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("MyApp\n")]
    public void Validate_TrailingNewlineInName_Reports(string name)
    {
        NewSelection(name).Validate().Should().NotBeEmpty();
    }

    [TestMethod]
    public void Validate_TrailingNewlineInAppIdOrRepo_Reports()
    {
        var selection = NewSelection();
        selection.SetParameter("appId", "com.contoso.app\n");
        selection.SetParameter("githubRepo", "contoso/app\n");

        selection.Validate().Should().HaveCount(2);
    }

    [TestMethod]
    public void Validate_LongNameWithNoTitle_Reports()
    {
        // The title falls back to the name, so the same limit applies to it.
        NewSelection(new string('x', 37)).Validate().Should().Contain(problem => problem.Contains("36"));
    }

    [TestMethod]
    public void Validate_LongNameWithShortTitle_Passes()
    {
        var selection = NewSelection(new string('x', 37));
        selection.SetParameter("title", "Short");

        selection.Validate().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("0.1.5", "0.1.141-ga2a1a3779a", true)]
    [DataRow("0.2.0", "0.1.141-ga2a1a3779a", false)]
    [DataRow("0.1.141-ga2a1a3779a", "0.1.141-gffffffffff", false)]
    [DataRow("unknown", "0.1.1", false)]
    [DataRow("0.1.1", "unknown", false)]
    public void IsOlder_ComparesNumericVersions(string version, string other, bool older)
    {
        TemplateState.IsOlder(version, other).Should().Be(older);
    }

    [TestMethod]
    public void Validate_BadRepo_Reports()
    {
        var selection = NewSelection();
        selection.SetParameter("githubRepo", "not a repo");

        selection.Validate().Should().Contain(problem => problem.Contains("owner/repo"));
    }

    [TestMethod]
    public void Apply_StartingPoint_LeavesEverythingElseAlone()
    {
        var manifest = WizardTestData.RealManifest();
        WizardSelection selection = new(manifest) { Name = "Contoso" };
        selection.SetParameter("shell", "top");

        selection.Apply(manifest.StartingPoints.Single(point => point.Id == "windows"));

        selection.ToCommandLine().Should().Be("dotnet new mzuno-app -n Contoso --shell top --platforms windows --mac-app-store false");
    }

    [TestMethod]
    public void Matches_AfterAChange_IsFalse()
    {
        var manifest = WizardTestData.RealManifest();
        WizardSelection selection = new(manifest);

        selection.SetFeature("rating", false);

        manifest.StartingPoints.Should().NotContain(point => selection.Matches(point));
    }

    [TestMethod]
    public void ToCommandLine_NoName_UsesTheExample() =>
        NewSelection("").ToCommandLine("MyApp").Should().Be("dotnet new mzuno-app -n MyApp");

    [TestMethod]
    public void ToCommandLine_WithAName_IgnoresTheExample() =>
        NewSelection().ToCommandLine("MyApp").Should().Be("dotnet new mzuno-app -n Contoso");

    [TestMethod]
    [DataRow("title", "Contoso.Photos")]
    [DataRow("appId", "com.example.contosophotos")]
    [DataRow("publisher", "Your Name")]
    [DataRow("shell", "left")]
    public void DefaultFor_EmptyParameter_IsWhatTheTemplateUses(string parameter, string expected) =>
        NewSelection("Contoso.Photos").DefaultFor(parameter).Should().Be(expected);

    [TestMethod]
    [DataRow("title", "a|b")]
    [DataRow("appId", "Nope")]
    [DataRow("publisher", "<me>")]
    [DataRow("githubRepo", "nope")]
    [DataRow("shell", "sideways")]
    public void FindProblems_SaysWhichParameterItsAbout(string parameter, string value)
    {
        var selection = NewSelection();
        selection.SetParameter(parameter, value);

        selection.FindProblems().Should().ContainSingle().Which.Field.Should().Be(parameter);
    }

    [TestMethod]
    public void FindProblems_SaysWhenItsTheNameOrThePlatforms()
    {
        var selection = NewSelection("");
        foreach (var platform in WizardTestData.RealManifest().Platforms)
        {
            selection.SetPlatform(platform.Id, false);
        }

        selection.FindProblems().Select(problem => problem.Field).Should().Equal(WizardSelection.NameField, WizardSelection.PlatformsField);
    }
}
