using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace AppTemplate.Services.Http;

/// <summary>Describes a failed API call for the log, leaving out anything that could be a secret.</summary>
public static class HttpLogFormatter
{
    private const string Hidden = "***";

    // Only these show their value, so a secret header nobody thought of stays hidden. Add your own if it's safe to share.
    private static readonly HashSet<string> _safeHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Accept",
        "Accept-Encoding",
        "Accept-Language",
        "Cache-Control",
        "Content-Length",
        "Content-Type",
        "Transfer-Encoding",
        "User-Agent",
    };

    /// <remarks>Never touches the body: it can hold passwords, and some bodies can only be read once.</remarks>
    public static string DescribeFailure(HttpRequestMessage request, HttpStatusCode status)
    {
        StringBuilder text = new($"{request.Method} {DescribeAddress(request.RequestUri)} failed with {(int)status}");
        AppendHeaders(text, request.Headers);
        if (request.Content is not null)
        {
            AppendHeaders(text, request.Content.Headers);
        }

        return text.ToString();
    }

    // Drops the user name, password and fragment, and hides the query like .NET's own HTTP logging does.
    private static string DescribeAddress(Uri? address)
    {
        if (address is not { IsAbsoluteUri: true })
        {
            return "(no full address)";
        }

        var path = address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
        return address.Query.Length > 0 ? $"{path}?{Hidden}" : path;
    }

    private static void AppendHeaders(StringBuilder text, HttpHeaders headers)
    {
        // NonValidated, because enumerating the headers directly rewrites their values.
        foreach (var (name, values) in headers.NonValidated)
        {
            text.AppendLine().Append($"{name}: {(_safeHeaders.Contains(name) ? values.ToString() : Hidden)}");
        }
    }
}
