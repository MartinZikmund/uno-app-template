using System.Collections.ObjectModel;
using MZikmund.UnoApp.WizardUi.Models;

namespace MZikmund.UnoApp.WizardUi;

/// <summary>Wraps <see cref="WizardSelection"/> for the view: the steps and their rows, the live command and the create call.</summary>
public sealed partial class WizardViewModel : ObservableObject
{
    /// <summary>Stands in for the name in commands and placeholders until there is one.</summary>
    public const string ExampleName = "MyApp";

    private const string _shellParameter = "shell";

    private readonly IWizardApi _api;
    private TemplateManifest? _manifest;
    private WizardSelection? _selection;
    private StartingPointItem? _ownMix;
    private string? _requestedField;

    public WizardViewModel(IWizardApi api)
    {
        _api = api;
        IsLoading = true;
        InitializeGit = true;
        OutputDirectory = "";
        Name = "";
        NameProblem = "";
        CommandLine = "";
        PlatformsText = "";
        FeaturesText = "";
        PlatformPictures = [];
        FeaturePictures = [];
        Preview = new("", "", "");
        Summary = "";
        Overview = [];
        Problems = [];
        NextSteps = "";
        CommandHint = "";
    }

    public WizardSelection Selection => _selection ?? throw new InvalidOperationException("The manifest isn't loaded yet.");

    public string Version { get; private set; } = "";

    /// <summary>A hosted preview: every choice works and the command is real, but nothing can create the app.</summary>
    public bool IsPreview { get; private set; }

    public bool CanCreateHere => !IsPreview;

    public string InstallCommand => "dotnet new install MZikmund.UnoApp.Templates";

    public string WizardCommand => "dotnet tool install -g MZikmund.UnoApp.Cli\nmzuno-app wizard";

    public IReadOnlyList<StepItem> Steps { get; private set; } = [];

    /// <summary>The last one is the user's own mix, once there is one.</summary>
    public ObservableCollection<StartingPointItem> StartingPoints { get; } = [];

    public IReadOnlyList<ShellItem> Shells { get; private set; } = [];

    public IReadOnlyList<PlatformItem> PlatformItems { get; private set; } = [];

    public IReadOnlyList<FeatureGroupItem> FeatureGroups { get; private set; } = [];

    /// <summary>Every parameter that isn't the shell, which has a step of its own.</summary>
    public IReadOnlyList<ParameterItem> Details { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded))]
    public partial string? LoadError { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string NameProblem { get; set; }

    [ObservableProperty]
    public partial string OutputDirectory { get; set; }

    [ObservableProperty]
    public partial bool? InitializeGit { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAppStep), nameof(IsShellStep), nameof(IsPlatformsStep), nameof(IsFeaturesStep), nameof(IsDetailsStep), nameof(IsFinishStep))]
    [NotifyPropertyChangedFor(nameof(StepNumber), nameof(StepPosition), nameof(CanGoNext))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand), nameof(NextCommand))]
    public partial StepItem? SelectedStep { get; set; }

    [ObservableProperty]
    public partial ShellItem? SelectedShell { get; set; }

    /// <summary>The automation id of the field somebody came to this step to fix, or <see langword="null"/>.</summary>
    public string? RequestedField { get; private set; }

    [ObservableProperty]
    public partial string CommandLine { get; set; }

    /// <summary>Why the command can't be used yet, or empty.</summary>
    [ObservableProperty]
    public partial string CommandHint { get; set; }

    [ObservableProperty]
    public partial string PlatformsText { get; set; }

    [ObservableProperty]
    public partial string FeaturesText { get; set; }

    /// <summary>The chosen platforms.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Picture> PlatformPictures { get; set; }

    /// <summary>The chosen features.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Picture> FeaturePictures { get; set; }

    [ObservableProperty]
    public partial AppPreview Preview { get; set; }

    /// <summary>All choices in one line, for windows without room for the overview next to the steps.</summary>
    [ObservableProperty]
    public partial string Summary { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<OverviewItem> Overview { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial IReadOnlyList<OverviewItem> Problems { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsCreated { get; set; }

    [ObservableProperty]
    public partial string NextSteps { get; set; }

    [ObservableProperty]
    public partial string? NextNote { get; set; }

    /// <summary>What didn't work, though the app is there.</summary>
    [ObservableProperty]
    public partial string? CreateWarning { get; set; }

    [ObservableProperty]
    public partial string? CreateError { get; set; }

    public bool IsLoaded => !IsLoading && LoadError is null;

    public bool IsAppStep => SelectedStep?.Kind == StepKind.App;

    public bool IsShellStep => SelectedStep?.Kind == StepKind.Shell;

    public bool IsPlatformsStep => SelectedStep?.Kind == StepKind.Platforms;

    public bool IsFeaturesStep => SelectedStep?.Kind == StepKind.Features;

    public bool IsDetailsStep => SelectedStep?.Kind == StepKind.Details;

    public bool IsFinishStep => SelectedStep?.Kind == StepKind.Finish;

    public bool IsValid => Problems.Count == 0;

    public bool CanGoBack => StepNumber > 1;

    public bool CanGoNext => StepNumber > 0 && StepNumber < Steps.Count;

    /// <summary>Counted from 1, as people read it.</summary>
    public int StepNumber => SelectedStep is null ? 0 : Steps.TakeWhile(step => step != SelectedStep).Count() + 1;

    public string StepPosition => $"Step {StepNumber} of {Steps.Count}";

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        LoadError = null;
        try
        {
            var manifest = await _api.GetManifestAsync();
            var info = await _api.GetInfoAsync();
            Initialize(manifest, info);
        }
        catch (Exception exception)
        {
            LoadError = $"Couldn't load the template from the wizard server: {exception.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void Initialize(TemplateManifest manifest, WizardInfo info)
    {
        WizardSelection selection = new(manifest);

        // Nothing refreshes until everything is in place.
        _selection = null;
        _manifest = manifest;
        _ownMix = null;
        Version = info.Version;
        IsPreview = !info.CanCreate;
        OutputDirectory = info.OutputRoot;

        StartingPoints.Clear();
        foreach (var point in manifest.StartingPoints)
        {
            StartingPoints.Add(new StartingPointItem(point, manifest, ApplyStartingPoint));
        }

        var shell = manifest.Parameters.FirstOrDefault(parameter => parameter is { Id: _shellParameter, Choices: not null });
        Shells = [.. (shell?.Choices ?? []).Select(choice => new ShellItem(choice, choice.Id == shell!.DefaultValue, ChooseShell))];
        PlatformItems = [.. manifest.Platforms.Select(platform => new PlatformItem(platform, selection, Refresh))];
        FeatureGroups =
        [
            .. manifest.Groups.Select(group => new FeatureGroupItem(
                group,
                [.. group.Features.Select(feature => new FeatureItem(feature, selection, NeededByNote, Refresh))],
                SetGroup)),
        ];
        Details =
        [
            .. manifest.Parameters
                .Where(parameter => parameter != shell)
                .Select(parameter => new ParameterItem(parameter, selection, Refresh, ProblemFor, id => selection.DefaultFor(id, ExampleName))),
        ];

        List<StepItem> steps = [new(StepKind.App, "Your app", "\uE70F")];
        if (Shells.Count > 0)
        {
            steps.Add(new(StepKind.Shell, "App shell", "\uE8A1"));
        }

        steps.Add(new(StepKind.Platforms, "Platforms", "\uE977"));
        steps.Add(new(StepKind.Features, "Features", "\uE71D"));
        if (Details.Count > 0)
        {
            steps.Add(new(StepKind.Details, "Details", "\uE946"));
        }

        steps.Add(new(StepKind.Finish, "Finish", "\uE73E"));
        Steps = steps;
        _selection = selection;
        Refresh();
        foreach (var property in (string[])[nameof(Version), nameof(IsPreview), nameof(CanCreateHere), nameof(Steps), nameof(StepPosition),
            nameof(CanGoNext), nameof(Shells), nameof(PlatformItems), nameof(FeatureGroups), nameof(Details)])
        {
            OnPropertyChanged(property);
        }

        SelectedStep = steps[0];
    }

    partial void OnNameChanged(string value) => Refresh();

    partial void OnOutputDirectoryChanged(string value) => Refresh();

    partial void OnSelectedStepChanged(StepItem? oldValue, StepItem? newValue)
    {
        RequestedField = _requestedField;
        _requestedField = null;
        if (oldValue is not null)
        {
            oldValue.NeedsAttention = HasProblem(oldValue);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => SelectedStep = Steps[StepNumber - 2];

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => SelectedStep = Steps[StepNumber];

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        var selection = Selection;
        IsBusy = true;
        IsCreated = false;
        CreateError = null;
        try
        {
            Dictionary<string, string> parameters = [];
            foreach (var parameter in _manifest!.Parameters)
            {
                if (selection.GetParameter(parameter.Id) is { Length: > 0 } value)
                {
                    parameters[parameter.Id] = value;
                }
            }

            CreateRequest request = new(selection.Name, OutputDirectory, [.. selection.Platforms], [.. selection.Features], parameters, InitializeGit == true);
            var response = await _api.CreateAsync(request);
            if (response.Success)
            {
                NextSteps = string.Join('\n', [$"cd \"{response.Path}\"", .. response.NextCommands ?? []]);
                NextNote = response.NextNote;
                CreateWarning = response.Warning;
                IsCreated = true;
            }
            else
            {
                CreateError = response.Message;
            }
        }
        catch (Exception exception)
        {
            CreateError = $"The request failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCreate() => !IsPreview && IsValid && !IsBusy;

    private void ApplyStartingPoint(CardItem item)
    {
        Selection.Apply(((StartingPointItem)item).Point);
        Refresh();
    }

    private void ChooseShell(CardItem item)
    {
        Selection.SetParameter(_shellParameter, ((ShellItem)item).Id);
        Refresh();
    }

    // What another group needs stays on, and its note says why.
    private void SetGroup(FeatureGroupItem group, bool on)
    {
        var ids = group.Features.Select(feature => feature.Id);
        Selection.SetFeatures(on ? [.. Selection.Features.Union(ids)] : [.. Selection.Features.Except(ids)]);
        Refresh();
    }

    private string NeededByNote(string feature)
    {
        var names = Selection.RequiredBy(feature)
            .Select(id => _manifest!.FindFeature(id)?.DisplayName ?? id)
            .ToList();
        return names.Count == 0 ? "" : $"Needed by {string.Join(", ", names)}";
    }

    private string ProblemFor(string field) =>
        Selection.FindProblems().FirstOrDefault(problem => problem.Field == field)?.Message ?? "";

    private bool HasProblem(StepItem step) => Selection.FindProblems().Any(problem => StepFor(problem.Field) == step);

    private StepItem StepFor(string field)
    {
        var kind = field switch
        {
            WizardSelection.NameField => StepKind.App,
            WizardSelection.PlatformsField => StepKind.Platforms,
            _shellParameter => StepKind.Shell,
            _ => StepKind.Details,
        };
        return Steps.FirstOrDefault(step => step.Kind == kind) ?? Steps[0];
    }

    private void Open(StepItem step) => SelectedStep = step;

    private void Fix(string field)
    {
        _requestedField = field == WizardSelection.NameField ? "NameTextBox" : Details.FirstOrDefault(detail => detail.Id == field)?.AutomationId;
        SelectedStep = StepFor(field);
    }

    private void Refresh()
    {
        if (_selection is null || _manifest is null)
        {
            return;
        }

        _selection.Name = Name.Trim();
        _selection.OutputDirectory = _selection.Name.Length == 0 || OutputDirectory.Length == 0
            ? ""
            : Combine(OutputDirectory, _selection.Name);

        foreach (var item in PlatformItems)
        {
            item.Refresh();
        }

        foreach (var group in FeatureGroups)
        {
            foreach (var item in group.Features)
            {
                item.Refresh();
            }

            group.Refresh();
        }

        foreach (var item in Details)
        {
            item.Refresh();
        }

        RefreshStartingPoints();
        RefreshShell();

        // An empty name isn't a mistake while somebody is still on the first step.
        NameProblem = Name.Length == 0 ? "" : ProblemFor(WizardSelection.NameField);
        CommandLine = _selection.ToCommandLine(ExampleName);

        var features = _manifest.Features.ToList();
        var picked = features.Where(feature => _selection.IsEnabled(feature.Id)).ToList();
        var platforms = _manifest.Platforms.Where(platform => _selection.IsPlatformEnabled(platform.Id)).ToList();
        PlatformPictures = [.. platforms.Select(Picture.Of)];
        FeaturePictures = [.. picked.Select(Picture.Of)];
        PlatformsText = platforms.Count == 0 ? "None yet" : string.Join(", ", platforms.Select(platform => platform.DisplayName));
        FeaturesText = picked.Count == features.Count ? $"All {features.Count}" : $"{picked.Count} of {features.Count}";

        // Non-breaking spaces, so a narrow window only breaks it after a dot.
        Summary = string.Join(
            "\u00A0\u00A0\u00B7  ",
            new[]
            {
                _selection.Name.Length > 0 ? _selection.Name : null,
                SelectedShell?.Name,
                StartingPointItem.Counted(_selection.Platforms.Count, "platform"),
                StartingPointItem.Counted(_selection.Features.Count, "feature"),
            }.OfType<string>().Select(part => part.Replace(' ', '\u00A0')));

        Preview = new(DetailOf("title"), DetailOf("publisher"), DetailOf("appId"));
        List<OverviewItem> overview = [.. BuildOverview(picked, [.. features.Except(picked)])];
        if (!overview.Select(item => item.Text).SequenceEqual(Overview.Select(item => item.Text)))
        {
            Overview = overview;
        }

        Problems = [.. _selection.FindProblems().Select(problem => new OverviewItem("", problem.Message, StepFor(problem.Field), _ => Fix(problem.Field)))];
        CommandHint = Problems.Count == 0 ? ""
            : _selection.Name.Length == 0 ? $"{ExampleName} is only an example. Name your app to get your own command."
            : Problems[0].Text;
        foreach (var step in Steps)
        {
            step.NeedsAttention = step.NeedsAttention && HasProblem(step);
        }
    }

    private IEnumerable<OverviewItem> BuildOverview(List<ManifestFeature> picked, List<ManifestFeature> leftOut)
    {
        foreach (var step in Steps)
        {
            switch (step.Kind)
            {
                case StepKind.App:
                    yield return new("Name", Selection.Name.Length > 0 ? Selection.Name : "Not set yet", step, Open);
                    break;
                case StepKind.Shell:
                    yield return new(step.Title, SelectedShell?.Name ?? "", step, Open) { Shell = SelectedShell?.Id };
                    break;
                case StepKind.Platforms:
                    yield return new(step.Title, PlatformsText, step, Open) { Pictures = PlatformPictures };
                    break;
                case StepKind.Features:
                    yield return new(step.Title, FeaturesText + ShorterList(picked, leftOut), step, Open) { Pictures = FeaturePictures };
                    break;
                case StepKind.Details:
                    yield return new(step.Title, string.Join("\n", Details.Select(item => $"{item.Title}: {item.Result}")), step, Open);
                    break;
            }
        }
    }

    private string DetailOf(string id) => Details.FirstOrDefault(item => item.Id == id)?.Result ?? "";

    private static string ShorterList(List<ManifestFeature> picked, List<ManifestFeature> leftOut)
    {
        if (picked.Count == 0 || leftOut.Count == 0)
        {
            return "";
        }

        var (words, features) = picked.Count <= leftOut.Count ? ("Only", picked) : ("All except", leftOut);
        return $". {words} {string.Join(", ", features.Select(feature => feature.DisplayName))}.";
    }

    // Whatever somebody ticks themselves becomes a card of its own. It stays when they try a ready-made one, so
    // choosing it again brings everything back.
    private void RefreshStartingPoints()
    {
        var match = StartingPoints.FirstOrDefault(item => item != _ownMix && Selection.Matches(item.Point));
        if (match is null && StartingPoints.Count > 0)
        {
            ManifestStartingPoint mix = new(
                StartingPointItem.OwnMixId,
                "Your own mix",
                "What you ticked yourself. It stays here if you try another one.",
                [.. Selection.Platforms],
                [.. Selection.Features]);
            if (_ownMix is null)
            {
                _ownMix = new StartingPointItem(mix, _manifest!, ApplyStartingPoint);
                StartingPoints.Add(_ownMix);
            }
            else
            {
                _ownMix.Update(mix);
            }

            match = _ownMix;
        }

        foreach (var item in StartingPoints)
        {
            item.Select(item == match);
        }
    }

    private void RefreshShell()
    {
        var chosen = Selection.GetParameter(_shellParameter);
        SelectedShell = Shells.FirstOrDefault(item => item.Id == chosen) ?? Shells.FirstOrDefault(item => item.IsDefault) ?? Shells.FirstOrDefault();
        foreach (var item in Shells)
        {
            item.Select(item == SelectedShell);
        }
    }

    // Plain string work: the browser build has no use for the host's path rules.
    private static string Combine(string root, string name)
    {
        var separator = root.Contains('\\') ? '\\' : '/';
        return root.TrimEnd('\\', '/') + separator + name;
    }
}
