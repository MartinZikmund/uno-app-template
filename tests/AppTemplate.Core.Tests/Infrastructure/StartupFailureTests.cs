using AppTemplate.Core.Infrastructure;
using AwesomeAssertions;

namespace AppTemplate.Core.Tests.Infrastructure;

[TestClass]
public class StartupFailureTests
{
    private static readonly string _gap = Environment.NewLine + Environment.NewLine;

    [TestMethod]
    public void Describe_WithLog_NamesTheAppTheReasonAndTheLog()
    {
        var message = StartupFailure.Describe("Contoso Notes", new InvalidOperationException("Disk full"), @"C:\Logs");

        message.Should().Be(
            "Contoso Notes couldn't start." + _gap + "Disk full" + _gap + "The log has the details:" + Environment.NewLine + @"C:\Logs");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void Describe_WithoutLog_DoesNotMentionOne(string? logFolder)
    {
        var message = StartupFailure.Describe("Contoso Notes", new InvalidOperationException("Disk full"), logFolder);

        message.Should().Be("Contoso Notes couldn't start." + _gap + "Disk full");
    }

    [TestMethod]
    public void Describe_WithoutAppName_StillReadsWell()
    {
        var message = StartupFailure.Describe("", new InvalidOperationException("Disk full"), logFolder: null);

        message.Should().StartWith("The app couldn't start.");
    }

    [TestMethod]
    public void Describe_ExceptionWithoutMessage_LeavesNoGap()
    {
        var message = StartupFailure.Describe("Contoso Notes", new Exception(" "), logFolder: null);

        message.Should().Be("Contoso Notes couldn't start.");
    }

    [TestMethod]
    public void Describe_LongReason_IsCutToFitTheScreen()
    {
        var message = StartupFailure.Describe("App", new Exception(new string('x', 5000)), logFolder: null);

        message.Should().EndWith("x…");
        message.Length.Should().BeLessThan(StartupFailure.MaxReasonLength + 100);
    }
}
