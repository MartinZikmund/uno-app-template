using System.Net;
using System.Text;
using AppTemplate.Services.Http;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Http;

[TestClass]
public class HttpLogFormatterTests
{
    [TestMethod]
    [DataRow("Authorization")]
    [DataRow("Proxy-Authorization")]
    [DataRow("Cookie")]
    [DataRow("Set-Cookie")]
    [DataRow("X-Api-Key")]
    [DataRow("X-Header-Nobody-Listed")]
    [DataRow("aUTHORIZATION")]
    public void DescribeFailure_HeaderNotKnownToBeSafe_ShowsOnlyItsName(string name)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "https://api.example.com/items");
        request.Headers.TryAddWithoutValidation(name, "secret").Should().BeTrue();

        var text = Describe(request);

        text.Should().ContainEquivalentOf($"{name}: ***").And.NotContain("secret");
    }

    [TestMethod]
    public void DescribeFailure_HiddenHeaderWithSeveralValues_HidesAllOfThem()
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "https://api.example.com/items");
        request.Headers.Add("X-Header-Nobody-Listed", ["secret-1", "secret-2"]);

        Describe(request).Should().NotContain("secret");
    }

    [TestMethod]
    public void DescribeFailure_HiddenContentHeader_ShowsOnlyItsName()
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "https://api.example.com/items") { Content = new StringContent("") };
        request.Content.Headers.Add("X-Upload-Signature", "secret");

        Describe(request).Should().Contain("X-Upload-Signature: ***").And.NotContain("secret");
    }

    [TestMethod]
    [DataRow("Accept")]
    [DataRow("aCCEPT")]
    public void DescribeFailure_SafeHeader_ShowsAllItsValues(string name)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "https://api.example.com/items");
        request.Headers.Add(name, ["application/json", "text/plain"]);

        Describe(request).Should().Contain("Accept: application/json, text/plain");
    }

    [TestMethod]
    [DataRow("https://api.example.com/items", "https://api.example.com/items")]
    [DataRow("http://localhost:7071/api/items", "http://localhost:7071/api/items")]
    [DataRow("https://api.example.com/items?access_token=secret&page=2", "https://api.example.com/items?***")]
    [DataRow("https://api.example.com/items?secret", "https://api.example.com/items?***")]
    [DataRow("https://api.example.com/callback#access_token=secret", "https://api.example.com/callback")]
    [DataRow("https://user:secret@api.example.com/items", "https://api.example.com/items")]
    public void DescribeFailure_Address_IsShownWithoutItsSecrets(string address, string expected)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, address);

        Describe(request).Should().Be($"GET {expected} failed with 401");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("items?access_token=secret")]
    public void DescribeFailure_NoFullAddress_StillDescribesTheCall(string? address)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, address);

        Describe(request).Should().StartWith("GET ").And.EndWith("failed with 401").And.NotContain("secret");
    }

    [TestMethod]
    public void DescribeFailure_Body_ShowsItsTypeAndSizeOnly()
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "https://api.example.com/sign-in")
        {
            Content = new StringContent("{\"password\":\"secret\"}", Encoding.UTF8, "application/json"),
        };
        request.Content.Headers.ContentLength = 21;

        Describe(request).Should()
            .Contain("Content-Type: application/json; charset=utf-8")
            .And.Contain("Content-Length: 21")
            .And.NotContain("secret");
    }

    [TestMethod]
    public void DescribeFailure_BodyThatCanBeReadOnce_IsLeftAlone()
    {
        // A failed upload used to end in "The stream was already consumed" instead of the server's answer.
        using HttpRequestMessage request = new(HttpMethod.Post, "https://api.example.com/upload") { Content = new SentContent() };

        var describe = () => Describe(request);

        describe.Should().NotThrow();
    }

    [TestMethod]
    public void DescribeFailure_Request_KeepsItsHeadersAsTheyWere()
    {
        // Reading HttpHeaders the usual way parses the values and rewrites them.
        const string raw = "text/html;q=0.5,text/plain";
        using HttpRequestMessage request = new(HttpMethod.Get, "https://api.example.com/items");
        request.Headers.TryAddWithoutValidation("Accept", raw);

        Describe(request);

        request.Headers.NonValidated["Accept"].ToString().Should().Be(raw);
    }

    private static string Describe(HttpRequestMessage request) =>
        HttpLogFormatter.DescribeFailure(request, HttpStatusCode.Unauthorized);

    private sealed class SentContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new InvalidOperationException("The stream was already consumed. It cannot be read again.");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
