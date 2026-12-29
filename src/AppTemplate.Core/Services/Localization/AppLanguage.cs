namespace AppTemplate.Core.Services.Localization;

/// <summary>A language to choose in Settings.</summary>
/// <param name="Tag">Such as "cs", or empty for the system's language.</param>
/// <param name="Name">In the language itself, so that people find theirs in an app they can't read.</param>
public sealed record AppLanguage(string Tag, string Name)
{
    // What the list shows and screen readers say
    public override string ToString() => Name;
}
