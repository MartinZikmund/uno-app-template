namespace AppTemplate.Core.Commands;

/// <summary>
/// The letters that open menus and choose their items after Alt.
/// </summary>
public static class AccessKeys
{
    /// <summary>
    /// Gives every title the first of its letters that no other has yet, or an empty text when there's none. Letters with
    /// accents are left out, because not every keyboard has them.
    /// </summary>
    public static List<string> Pick(IEnumerable<string> titles)
    {
        HashSet<char> used = [];
        return [.. titles.Select(title =>
            title.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).FirstOrDefault(used.Add) is var key && key != default ? $"{key}" : "")];
    }
}
