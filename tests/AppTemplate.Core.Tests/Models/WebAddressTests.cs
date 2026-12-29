using AppTemplate.Core.Models;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Models;

[TestClass]
public class WebAddressTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("not a url")]
    [DataRow("contoso.com/privacy")]
    [DataRow("/privacy")]
    [DataRow("ftp://contoso.com/privacy")]
    [DataRow("mailto:privacy@contoso.com")]
    public void Parse_TextIsNotAWebAddress_ReturnsNull(string? text) =>
        WebAddress.Parse(text).Should().BeNull();

    [TestMethod]
    [DataRow("https://contoso.com/privacy", "https://contoso.com/privacy")]
    [DataRow("http://contoso.com/privacy/?lang=en#data", "http://contoso.com/privacy/?lang=en#data")]
    [DataRow("  https://contoso.com/privacy/  ", "https://contoso.com/privacy/")]
    public void Parse_WebAddress_KeepsIt(string text, string expected) =>
        WebAddress.Parse(text)!.AbsoluteUri.Should().Be(expected);
}
