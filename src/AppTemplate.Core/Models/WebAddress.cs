namespace AppTemplate.Core.Models;

/// <summary>Reads the web addresses people type into <c>appsettings.json</c>.</summary>
public static class WebAddress
{
    /// <summary>Returns <see langword="null"/> when the text is empty or not an http(s) address.</summary>
    public static Uri? Parse(string? text) =>
        Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
}
