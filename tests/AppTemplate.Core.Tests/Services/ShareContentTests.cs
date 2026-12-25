using AppTemplate.Core.Services;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services;

[TestClass]
public class ShareContentTests
{
    [TestMethod]
    [DataRow("https://platform.uno", "https://platform.uno", true, DisplayName = "Same address")]
    [DataRow("https://platform.uno/", "https://platform.uno", true, DisplayName = "Same address, written with a slash")]
    [DataRow("Look: https://platform.uno", "https://platform.uno", false, DisplayName = "Message that has the address")]
    [DataRow("https://platform.uno/#docs", "https://platform.uno/#blog", false, DisplayName = "Another part of the page")]
    [DataRow("https://platform.uno", null, false, DisplayName = "No link")]
    public void TextRepeatsLink_OnlyForTheLinksOwnAddress(string text, string? link, bool expected)
    {
        ShareContent content = new("Uno Platform", text, link is null ? null : new Uri(link));

        content.TextRepeatsLink.Should().Be(expected);
    }
}
