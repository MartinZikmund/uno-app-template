using System.Globalization;

namespace MZikmund.UnoApp.WizardUi.Models;

public enum StepKind
{
    App,
    Shell,
    Platforms,
    Features,
    Details,
    Finish,
}

public sealed partial class StepItem(StepKind kind, string title, string glyph) : ObservableObject
{
    public StepKind Kind => kind;

    public string Title => title;

    public string Glyph => glyph;

    public string AutomationId => $"Step_{kind}";

    public string AutomationName => NeedsAttention ? $"{title}, needs a fix" : title;

    public double AttentionOpacity => NeedsAttention ? 1 : 0;

    /// <summary>Something here still has to be fixed. Only set once the step was left, not while it's being filled in.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutomationName), nameof(AttentionOpacity))]
    public partial bool NeedsAttention { get; set; }
}

/// <summary>One of several cards of which exactly one is chosen.</summary>
public abstract class CardItem(Action<CardItem> choose) : ObservableObject
{
    private bool _isSelected;

    public abstract string Title { get; }

    public abstract string Description { get; }

    public abstract string AutomationId { get; }

    public abstract string AutomationName { get; }

    // What a radio button binds to: it only ever asks to be chosen, its neighbours follow from that.
    public bool? IsSelected
    {
        get => _isSelected;
        set
        {
            if (value == true && !_isSelected)
            {
                choose(this);
            }
        }
    }

    public void Select(bool isSelected)
    {
        if (isSelected != _isSelected)
        {
            _isSelected = isSelected;
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}

/// <summary>A small picture of a choice, with the name of it for a tooltip.</summary>
/// <param name="Platform">The platform to draw, if it's one.</param>
/// <param name="Glyph">Otherwise a character of the symbol font.</param>
public sealed record Picture(string Name, string? Platform = null, string? Glyph = null)
{
    /// <summary>Stands in for the icon of a feature that has none in wizard.json.</summary>
    public const string NeutralGlyph = "\uE74C";

    public static Picture Of(ManifestChoice platform) => new(platform.DisplayName, Platform: platform.Id);

    public static Picture Of(ManifestFeature feature) =>
        new(feature.DisplayName, Glyph: feature.Icon.Length > 0 ? feature.Icon : NeutralGlyph);
}

/// <summary>A ready-made set of platforms and features, or the user's own once it's none of the ready-made ones.</summary>
public sealed class StartingPointItem(ManifestStartingPoint point, TemplateManifest manifest, Action<CardItem> choose) : CardItem(choose)
{
    public const string OwnMixId = "own";

    public ManifestStartingPoint Point { get; private set; } = point;

    public IReadOnlyList<Picture> Pictures =>
        [.. manifest.Platforms.Where(platform => Point.Platforms.Contains(platform.Id)).Select(Picture.Of)];

    public int FeatureCount => manifest.Features.Count();

    public override string Title => Point.Title;

    public override string Description => Point.Description;

    public string Counts => $"{Counted(Point.Platforms.Count, "platform")}, {Point.Features.Count} of {Counted(FeatureCount, "feature")}";

    public override string AutomationId => $"StartingPoint_{Point.Id}";

    public override string AutomationName => $"{Title}, {Counts}";

    public void Update(ManifestStartingPoint point)
    {
        Point = point;
        OnPropertyChanged(nameof(Point));
        OnPropertyChanged(nameof(Pictures));
        OnPropertyChanged(nameof(Counts));
        OnPropertyChanged(nameof(AutomationName));
    }

    internal static string Counted(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";
}

/// <summary>A shell to choose. Its id picks the drawing.</summary>
public sealed class ShellItem(ManifestChoice choice, bool isDefault, Action<CardItem> choose) : CardItem(choose)
{
    public string Id => choice.Id;

    public override string Title => isDefault ? $"{choice.DisplayName} (default)" : choice.DisplayName;

    public override string Description => choice.Description;

    public string Name => choice.DisplayName;

    public bool IsDefault => isDefault;

    public override string AutomationId => $"Shell_{choice.Id}";

    public override string AutomationName => Title;
}

/// <summary>A check box for something the app can have. It writes to the shared <see cref="WizardSelection"/>.</summary>
public abstract class OptionItem(string id, string title, string description, Action changed) : ObservableObject
{
    public string Id => id;

    public string Title => title;

    public string Description => description;

    public abstract string AutomationId { get; }

    /// <summary>Why it can't be switched off right now, or empty.</summary>
    public virtual string Note => "";

    public bool CanChange => Note.Length == 0;

    public string HelpText => Note.Length == 0 ? description : $"{description} {Note}.";

    // Nullable, because that's what a check box binds to.
    public bool? IsOn
    {
        get => Read();
        set
        {
            if (value is { } on && on != Read())
            {
                Write(on);
                changed();
            }
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(CanChange));
        OnPropertyChanged(nameof(HelpText));
    }

    protected abstract bool Read();

    protected abstract void Write(bool on);
}

public sealed class PlatformItem(ManifestChoice choice, WizardSelection selection, Action changed)
    : OptionItem(choice.Id, choice.DisplayName, choice.Description, changed)
{
    public override string AutomationId => $"Platform_{Id}";

    protected override bool Read() => selection.IsPlatformEnabled(Id);

    protected override void Write(bool on) => selection.SetPlatform(Id, on);
}

public sealed class FeatureItem(ManifestFeature feature, WizardSelection selection, Func<string, string> neededBy, Action changed)
    : OptionItem(feature.Id, feature.DisplayName, feature.Description, changed)
{
    public string Glyph { get; } = Picture.Of(feature).Glyph!;

    public override string AutomationId => $"Feature_{Id}";

    public override string Note => neededBy(Id);

    protected override bool Read() => selection.IsEnabled(Id);

    protected override void Write(bool on) => selection.SetFeature(Id, on);
}

/// <summary>A group of features with one check box for all of them.</summary>
public sealed partial class FeatureGroupItem(ManifestGroup group, IReadOnlyList<FeatureItem> features, Action<FeatureGroupItem, bool> setAll) : ObservableObject
{
    public string Title => group.Title;

    public string Description => group.Description;

    public string Glyph => group.Icon;

    public IReadOnlyList<FeatureItem> Features => features;

    public string AutomationId => $"FeatureGroup_{group.Id}";

    public string AutomationName => $"All of {group.Title}, {Counts}";

    public string Counts => $"{OnCount} of {features.Count}";

    /// <summary><see langword="null"/> while only some of them are on.</summary>
    public bool? IsAllOn => OnCount == features.Count ? true : OnCount == 0 ? false : null;

    private int OnCount => features.Count(feature => feature.IsOn == true);

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsAllOn));
        OnPropertyChanged(nameof(Counts));
        OnPropertyChanged(nameof(AutomationName));
    }

    // From "some" it goes to all of them, and from there to none.
    [RelayCommand]
    private void ToggleAll() => setAll(this, IsAllOn != true);
}

/// <summary>Everything the template asks for that isn't a platform, a feature or the shell: a text or one of a few choices.</summary>
public sealed class ParameterItem(ManifestParameter parameter, WizardSelection selection, Action changed, Func<string, string> problemFor, Func<string, string> defaultFor)
    : ObservableObject
{
    public string Id => parameter.Id;

    public string Title => parameter.DisplayName;

    public string Description => parameter.Description;

    /// <summary>What the app gets when the field stays empty.</summary>
    public string Placeholder => defaultFor(parameter.Id);

    public string AutomationId => $"Parameter_{parameter.Id}";

    public IReadOnlyList<ManifestChoice> Choices => parameter.Choices ?? [];

    public bool HasChoices => Choices.Count > 0;

    public ManifestChoice? SelectedChoice
    {
        get => Choices.FirstOrDefault(choice => choice.Id == Value) ?? Choices.FirstOrDefault(choice => choice.Id == parameter.DefaultValue);
        set
        {
            if (value is not null)
            {
                Value = value.Id;
            }
        }
    }

    public string Problem => problemFor(parameter.Id);

    public string Value
    {
        get => selection.GetParameter(parameter.Id);
        set
        {
            if (value != Value)
            {
                selection.SetParameter(parameter.Id, value);
                changed();
            }
        }
    }

    /// <summary>What the app ends up with, for the overview.</summary>
    public string Result => HasChoices ? SelectedChoice?.DisplayName ?? "" : Value.Length > 0 ? Value : Placeholder;

    public void Refresh()
    {
        OnPropertyChanged(nameof(Problem));
        OnPropertyChanged(nameof(Placeholder));
    }
}

/// <summary>What people see of the app before they open it.</summary>
public sealed record AppPreview(string Name, string Publisher, string AppId)
{
    public string Initial => Name.Length > 0 ? StringInfo.GetNextTextElement(Name).ToUpperInvariant() : "";
}

/// <summary>A line on the last step: what was chosen, or what's wrong, and the step that changes it.</summary>
public sealed class OverviewItem(string title, string text, StepItem step, Action<StepItem> open)
{
    public string Title => title;

    public string Text => text;

    public string Glyph => step.Glyph;

    /// <summary>The shell, if that's what the line is about.</summary>
    public string? Shell { get; init; }

    public IReadOnlyList<Picture> Pictures { get; init; } = [];

    public string AutomationId => $"Change_{step.Kind}";

    public string ChangeName => $"Change {title.ToLowerInvariant()}";

    public string FixName => $"Fix it under {step.Title}";

    public IRelayCommand OpenCommand { get; } = new RelayCommand(() => open(step));
}
