using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using AwesomeAssertions;
using MZikmund.UnoApp.Wizard;
using MZikmund.UnoApp.WizardUi;
using MZikmund.UnoApp.WizardUi.Models;

namespace Template.SelfTests.Wizard;

[TestClass]
public class WizardViewModelTests
{
    /// <summary>
    /// Reads template.json itself rather than the parsed manifest, so an option that gets lost on the way fails here.
    /// </summary>
    [TestMethod]
    public void EveryTemplateOption_ShowsUpInTheWizard()
    {
        var wizard = Load();

        foreach (var option in TemplateOptions())
        {
            var shown = option switch
            {
                { Name: "platforms" } => wizard.PlatformItems.Select(item => item.Id).SequenceEqual(ChoicesOf(option)),
                { Name: "shell" } => wizard.Shells.Select(item => item.Id).SequenceEqual(ChoicesOf(option)),
                _ when option.Value.GetProperty("datatype").GetString() == "bool" =>
                    wizard.FeatureGroups.Count(group => group.Features.Any(item => item.Id == option.Name)) == 1,
                _ => wizard.Details.Count(item => item.Id == option.Name && item.Choices.Select(choice => choice.Id).SequenceEqual(ChoicesOf(option))) == 1,
            };

            shown.Should().BeTrue($"people have to find '{option.Name}' in the visual wizard. See \"Adding a feature\" in docs/template-authoring.md");
        }
    }

    [TestMethod]
    [DataRow("shell", "ShellDrawing", "Adding a shell")]
    [DataRow("platforms", "PlatformDrawing", "Adding a platform")]
    public void EveryShellAndPlatform_HasADrawing(string option, string drawing, string section)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var drawings = XDocument.Load(Path.Combine(WizardTestData.RepoRoot, "tools", "Wizard.Ui", "Themes", $"{drawing}s.xaml"))
            .Root!.Elements()
            .Select(element => element.Attribute(x + "Key")?.Value)
            .ToList();

        drawings.Should().Contain($"{drawing}.other", "it stands in for one without a drawing");
        foreach (var choice in ChoicesOf(TemplateOptions().Single(candidate => candidate.Name == option)))
        {
            drawings.Should().Contain($"{drawing}.{choice}", $"the wizard shows a picture of it. See \"{section}\" in docs/template-authoring.md");
        }
    }

    [TestMethod]
    public void EveryListInTheSteps_LetsTabReachAllOfIt()
    {
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var lists = Directory.GetFiles(Path.Combine(WizardTestData.RepoRoot, "tools", "Wizard.Ui", "Steps"), "*.xaml")
            .SelectMany(file => XDocument.Load(file).Descendants(xaml + "ItemsRepeater"))
            .ToList();

        lists.Should().NotBeEmpty();
        lists.Should().OnlyContain(
            list => (string?)list.Attribute("TabFocusNavigation") == "Local",
            "an ItemsRepeater is a single stop for Tab otherwise, so people who don't try the arrow keys only get to its first item");
    }

    [TestMethod]
    public void EveryFeature_HasAnIconOfItsOwn()
    {
        var manifest = WizardTestData.RealManifest();
        var characters = SymbolFont.ReadCharacters();
        var icons = manifest.Features.Select(feature => (feature.Id, feature.Icon))
            .Concat(manifest.Groups.Select(group => (group.Id, group.Icon)))
            .Append((Id: "the neutral one", Icon: Picture.NeutralGlyph))
            .ToList();

        foreach (var (id, icon) in icons)
        {
            icon.Should().HaveLength(1, $"the wizard shows an icon for '{id}'. See \"Adding a feature\" in docs/template-authoring.md");
            characters.Contains(icon[0]).Should().BeTrue($"a browser shows an empty box for '{id}' if its font doesn't have the icon");
        }

        icons.Select(icon => icon.Icon).Should().OnlyHaveUniqueItems("people recognize what they picked by them");
    }

    [TestMethod]
    public void AFeatureWithoutAnIcon_GetsTheNeutralOne()
    {
        ManifestFeature feature = new("new", "new", "New", "New.", true);

        Picture.Of(feature).Glyph.Should().Be(Picture.NeutralGlyph);
    }

    [TestMethod]
    public void Steps_CoverWhatTheTemplateHas()
    {
        Load().Steps.Select(step => step.Kind).Should().Equal(
            StepKind.App, StepKind.Shell, StepKind.Platforms, StepKind.Features, StepKind.Details, StepKind.Finish);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LoadAsync_StartsWithTheDefaults(bool canCreate)
    {
        WizardViewModel wizard = new(new FakeApi { Info = new("1.0", canCreate ? @"C:\Apps" : "", canCreate) });

        await wizard.LoadAsync();

        wizard.LoadError.Should().BeNull();
        wizard.IsPreview.Should().Be(!canCreate);
        wizard.SelectedStep.Should().Be(wizard.Steps[0]);
        wizard.SelectedShell!.IsDefault.Should().BeTrue();
        wizard.StartingPoints.Where(item => item.IsSelected == true).Should().Equal(wizard.StartingPoints[0]);
        wizard.CommandLine.Should().Be("dotnet new mzuno-app -n MyApp");
        wizard.IsValid.Should().BeFalse("MyApp is only an example");
    }

    [TestMethod]
    public async Task LoadAsync_ServerStaysSilent_ShowsAnError()
    {
        WizardViewModel wizard = new(SlowApi(answerAfter: Timeout.InfiniteTimeSpan));

        await wizard.LoadAsync().WaitAsync(TimeSpan.FromSeconds(30));

        wizard.LoadError.Should().Contain("No answer after");
        wizard.IsLoading.Should().BeFalse("the page offers to try again");
    }

    [TestMethod]
    public async Task Create_TakesLongerThanLoadingMay_StillGetsTheAnswer()
    {
        var api = SlowApi(answerAfter: TimeSpan.FromSeconds(1));

        var response = await api.CreateAsync(new CreateRequest("Contoso", "", [], [], new Dictionary<string, string>(), InitializeGit: false));

        response.Success.Should().BeTrue();
    }

    [TestMethod]
    public void ChangingAFeature_MakesItYourOwnMix()
    {
        var wizard = Load();

        Feature(wizard, "rating").IsOn = false;

        wizard.StartingPoints[^1].Point.Id.Should().Be(StartingPointItem.OwnMixId);
        wizard.StartingPoints.Where(item => item.IsSelected == true).Should().Equal(wizard.StartingPoints[^1]);
    }

    [TestMethod]
    public void TryingAStartingPoint_KeepsYourOwnMix()
    {
        var wizard = Load();
        Feature(wizard, "rating").IsOn = false;
        wizard.PlatformItems[0].IsOn = false;
        wizard.Name = "Contoso";
        var command = wizard.CommandLine;

        wizard.StartingPoints.Single(item => item.Point.Id == "minimal").IsSelected = true;
        wizard.CommandLine.Should().NotBe(command);
        wizard.StartingPoints.Single(item => item.Point.Id == StartingPointItem.OwnMixId).IsSelected = true;

        wizard.CommandLine.Should().Be(command);
    }

    [TestMethod]
    public void AStartingPoint_LeavesTheNameTheShellAndTheDetailsAlone()
    {
        var wizard = Load();
        wizard.Name = "Contoso";
        wizard.Shells[1].IsSelected = true;
        wizard.Details.Single(item => item.Id == "publisher").Value = "Contoso Ltd";

        wizard.StartingPoints.Single(item => item.Point.Id == "windows").IsSelected = true;

        wizard.CommandLine.Should().StartWith($"dotnet new mzuno-app -n Contoso --shell {wizard.Shells[1].Id} ").And.Contain("--publisher \"Contoso Ltd\"");
    }

    [TestMethod]
    public void AFeatureSomethingNeeds_CantBeSwitchedOffAndSaysWhy()
    {
        var wizard = Load();

        Feature(wizard, "dialogs").CanChange.Should().BeFalse();
        Feature(wizard, "dialogs").Note.Should().Be("Needed by File logging");

        Feature(wizard, "fileLogging").IsOn = false;

        Feature(wizard, "dialogs").CanChange.Should().BeTrue();
    }

    [TestMethod]
    public void ToggleAll_GoesFromSomeToAllToNone()
    {
        var wizard = Load();
        var group = wizard.FeatureGroups[0];
        group.IsAllOn.Should().BeTrue();

        group.Features[0].IsOn = false;
        group.IsAllOn.Should().BeNull();

        group.ToggleAllCommand.Execute(null);
        group.IsAllOn.Should().BeTrue();

        group.ToggleAllCommand.Execute(null);
        group.IsAllOn.Should().BeFalse();
    }

    [TestMethod]
    public void LeavingAStep_MarksItUntilItsFixed()
    {
        var wizard = Load();
        var app = wizard.SelectedStep!;
        app.NeedsAttention.Should().BeFalse("nobody had a chance to fill it in yet");

        wizard.NextCommand.Execute(null);
        app.NeedsAttention.Should().BeTrue();

        wizard.Name = "Contoso";
        app.NeedsAttention.Should().BeFalse();
    }

    [TestMethod]
    public void NamesThatDoNotCompile_ShowWhyNextToTheField()
    {
        var wizard = Load();
        var appId = wizard.Details.Single(item => item.Id == "appId");

        wizard.Name = "contoso.new";
        wizard.NameProblem.Should().Contain("reserved word in C#");
        appId.Problem.Should().BeEmpty();

        wizard.Name = "Switch";
        wizard.NameProblem.Should().BeEmpty();
        appId.Problem.Should().Contain("com.example.switch");
        wizard.IsValid.Should().BeFalse();

        wizard.PlatformItems.Single(item => item.Id == "android").IsOn = false;
        appId.Problem.Should().BeEmpty("only Android builds use Java");
        wizard.IsValid.Should().BeTrue();
    }

    [TestMethod]
    public void Problems_OpenTheStepThatFixesThem()
    {
        var wizard = Load();
        wizard.Name = "Contoso";
        wizard.Details.Single(item => item.Id == "appId").Value = "Nope";
        wizard.SelectedStep = wizard.Steps[^1];

        wizard.Problems.Should().ContainSingle().Which.OpenCommand.Execute(null);

        wizard.SelectedStep.Kind.Should().Be(StepKind.Details);
        wizard.RequestedField.Should().Be(wizard.Details.Single(item => item.Id == "appId").AutomationId, "that's the field to focus");

        wizard.BackCommand.Execute(null);
        wizard.RequestedField.Should().BeNull();

        wizard.Name = "";
        wizard.SelectedStep = wizard.Steps[^1];
        wizard.Problems[0].OpenCommand.Execute(null);

        wizard.SelectedStep.Kind.Should().Be(StepKind.App);
        wizard.RequestedField.Should().Be("NameTextBox");
    }

    [TestMethod]
    public void TheOverview_ShowsThePicturesOfTheChoices()
    {
        var wizard = Load();
        wizard.StartingPoints.Single(item => item.Point.Id == "mobile").IsSelected = true;
        Feature(wizard, "rating").IsOn = false;

        wizard.PlatformPictures.Should().Equal(new Picture("Android", Platform: "android"), new Picture("iOS", Platform: "ios"));
        var share = Feature(wizard, "share");
        wizard.FeaturePictures.Should().Contain(new Picture(share.Title, Glyph: share.Glyph));
        wizard.FeaturePictures.Select(picture => picture.Name).Should().NotContain(Feature(wizard, "rating").Title);
        wizard.Overview.Single(item => item.Title == "Platforms").Pictures.Should().Equal(wizard.PlatformPictures);
        wizard.Overview.Single(item => item.Title == "Features").Pictures.Should().Equal(wizard.FeaturePictures);
        wizard.Overview.Single(item => item.Title == "App shell").Shell.Should().Be(wizard.SelectedShell!.Id);
    }

    [TestMethod]
    public void ThePreview_FollowsTheDetails()
    {
        var wizard = Load();
        wizard.Name = "contoso";
        wizard.Preview.Should().Be(new AppPreview("contoso", wizard.Preview.Publisher, "com.example.contoso"));
        wizard.Preview.Initial.Should().Be("C");

        wizard.Details.Single(item => item.Id == "title").Value = "Photos";
        wizard.Details.Single(item => item.Id == "publisher").Value = "Contoso Ltd.";

        wizard.Preview.Should().Be(new AppPreview("Photos", "Contoso Ltd.", "com.example.contoso"));
    }

    [TestMethod]
    public void TheOverview_NamesTheShorterListOfFeatures()
    {
        var wizard = Load();
        var count = wizard.FeatureGroups.Sum(group => group.Features.Count);
        Features(wizard).Should().Be($"All {count}");

        Feature(wizard, "rating").IsOn = false;
        Features(wizard).Should().Be($"{count - 1} of {count}. All except {Feature(wizard, "rating").Title}.");

        wizard.Selection.SetFeatures(["tests"]);
        Feature(wizard, "czech").IsOn = true;
        Features(wizard).Should().Be($"2 of {count}. Only {Feature(wizard, "czech").Title}, {Feature(wizard, "tests").Title}.");

        wizard.Selection.SetFeatures([]);
        wizard.Name = "Contoso";
        Features(wizard).Should().Be($"0 of {count}");

        static string Features(WizardViewModel wizard) => wizard.Overview.Single(item => item.Title == "Features").Text;
    }

    [TestMethod]
    public async Task Create_SendsEveryChoice()
    {
        FakeApi api = new() { Info = new("1.0", @"C:\Apps", true) };
        WizardViewModel wizard = new(api);
        await wizard.LoadAsync();
        wizard.Name = "Contoso";
        wizard.Shells[1].IsSelected = true;
        Feature(wizard, "rating").IsOn = false;
        wizard.InitializeGit = false;

        await wizard.CreateCommand.ExecuteAsync(null);

        var request = api.Created!;
        request.Name.Should().Be("Contoso");
        request.Parameters.Should().Contain("shell", wizard.Shells[1].Id);
        request.Features.Should().NotContain("rating");
        request.InitializeGit.Should().BeFalse();
        wizard.IsCreated.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("cd app;dotnet workload restore;dotnet build", "It may ask.")]
    [DataRow("cd app", null)]
    public async Task Create_SaysWhatToRunNext(string commands, string? note)
    {
        var nextCommands = commands.Split(';');
        FakeApi api = new()
        {
            Info = new("1.0", @"C:\Apps", true),
            Response = new(true, "Created", @"C:\Apps\Contoso", nextCommands, note),
        };
        WizardViewModel wizard = new(api);
        await wizard.LoadAsync();
        wizard.Name = "Contoso";

        await wizard.CreateCommand.ExecuteAsync(null);

        wizard.NextSteps.Split('\n').Should().Equal(nextCommands, "they already start in the app's folder");
        wizard.NextNote.Should().Be(note);
    }

    [TestMethod]
    [DataRow("There's no first commit.")]
    [DataRow(null)]
    public async Task Create_ShowsWhatDidNotWork(string? warning)
    {
        FakeApi api = new() { Info = new("1.0", @"C:\Apps", true), Response = new(true, "Created", @"C:\Apps\Contoso", Warning: warning) };
        WizardViewModel wizard = new(api);
        await wizard.LoadAsync();
        wizard.Name = "Contoso";

        await wizard.CreateCommand.ExecuteAsync(null);

        wizard.IsCreated.Should().BeTrue("the app is there all the same");
        wizard.CreateWarning.Should().Be(warning);
    }

    [TestMethod]
    public async Task Create_InAPreview_IsOff()
    {
        WizardViewModel wizard = new(new FakeApi());
        await wizard.LoadAsync();

        wizard.Name = "Contoso";

        wizard.IsValid.Should().BeTrue();
        wizard.CreateCommand.CanExecute(null).Should().BeFalse();
    }

    private static WizardViewModel Load()
    {
        WizardViewModel wizard = new(new FakeApi());
        wizard.Initialize(WizardTestData.RealManifest(), new WizardInfo("1.0", "", false));
        return wizard;
    }

    private static FeatureItem Feature(WizardViewModel wizard, string id) =>
        wizard.FeatureGroups.SelectMany(group => group.Features).Single(item => item.Id == id);

    private static List<JsonProperty> TemplateOptions()
    {
        JsonDocumentOptions options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var template = JsonDocument.Parse(WizardTestData.ReadConfig("template.json"), options);
        return [.. template.RootElement.GetProperty("symbols").EnumerateObject().Where(symbol => symbol.Value.GetProperty("type").GetString() == "parameter")];
    }

    private static IEnumerable<string> ChoicesOf(JsonProperty option) =>
        option.Value.TryGetProperty("choices", out var choices) ? choices.EnumerateArray().Select(choice => choice.GetProperty("choice").GetString()!) : [];

    /// <summary>The real API with a short limit for loading, and a server that takes its time.</summary>
    private static WizardApi SlowApi(TimeSpan answerAfter)
    {
        HttpClient client = new(new SlowServer(answerAfter)) { BaseAddress = new Uri("http://localhost/"), Timeout = Timeout.InfiniteTimeSpan };
        return new WizardApi(client, loadTimeout: TimeSpan.FromMilliseconds(100));
    }

    private sealed class SlowServer(TimeSpan answerAfter) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(answerAfter, cancellationToken);
            return new HttpResponseMessage { Content = JsonContent.Create(new CreateResponse(true, "Created", null), WizardJsonContext.Default.CreateResponse) };
        }
    }

    private sealed class FakeApi : IWizardApi
    {
        public WizardInfo Info { get; init; } = new("1.0", "", false);

        public CreateResponse Response { get; init; } = new(true, "Created", @"C:\Apps\Contoso");

        public CreateRequest? Created { get; private set; }

        public Task<TemplateManifest> GetManifestAsync() => Task.FromResult(WizardTestData.RealManifest());

        public Task<WizardInfo> GetInfoAsync() => Task.FromResult(Info);

        public Task<CreateResponse> CreateAsync(CreateRequest request)
        {
            Created = request;
            return Task.FromResult(Response);
        }
    }
}
