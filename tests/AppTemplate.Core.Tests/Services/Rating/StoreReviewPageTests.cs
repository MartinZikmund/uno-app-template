using AppTemplate.Services.Rating;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Services.Rating;

[TestClass]
public class StoreReviewPageTests
{
    [TestMethod]
    [DataRow("1234567890")]
    [DataRow(" 1234567890 ")]
    public void ForAppStore_AppId_OpensTheReviewForm(string appStoreId) =>
        StoreReviewPage.ForAppStore(appStoreId)!.AbsoluteUri.Should().Be("https://apps.apple.com/app/id1234567890?action=write-review");

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("REPLACE_WITH_STORE_ID")]
    [DataRow("com.contoso.app")]
    [DataRow("12345?x=1")]
    public void ForAppStore_NotAnAppId_HasNoPage(string? appStoreId) =>
        StoreReviewPage.ForAppStore(appStoreId).Should().BeNull();

    [TestMethod]
    public void ForMicrosoftStore_ProductId_OpensTheReviewForm() =>
        StoreReviewPage.ForMicrosoftStore("9ABCDEFGH123")!.OriginalString.Should().Be("ms-windows-store://review/?ProductId=9ABCDEFGH123");

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("REPLACE_WITH_STORE_ID")]
    [DataRow("9ABCDEFGH123&x=1")]
    public void ForMicrosoftStore_NotAProductId_HasNoPage(string? productId) =>
        StoreReviewPage.ForMicrosoftStore(productId).Should().BeNull();

    [TestMethod]
    public void ForGooglePlay_PackageName_OpensTheListing() =>
        StoreReviewPage.ForGooglePlay("com.contoso.app").AbsoluteUri.Should().Be("https://play.google.com/store/apps/details?id=com.contoso.app");
}
