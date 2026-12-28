namespace AppTemplate.Core.Services;

/// <summary>What the share sheet gets.</summary>
public sealed record ShareContent(string Title, string Text, Uri? Link)
{
    /// <summary>Whether the text is nothing more than the link's own address.</summary>
    public bool TextRepeatsLink => Link is not null && (Text == Link.OriginalString || Text == Link.AbsoluteUri);
}
