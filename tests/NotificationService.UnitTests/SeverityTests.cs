using NotificationService.Domain;
using Xunit;

namespace NotificationService.UnitTests;

public class SeverityTests
{
    [Theory]
    [InlineData("trace", Severity.Trace)]
    [InlineData("Debug", Severity.Debug)]
    [InlineData("info", Severity.Info)]
    [InlineData("WARNING", Severity.Warning)]
    [InlineData("Error", Severity.Error)]
    [InlineData("cRiTiCaL", Severity.Critical)]
    [InlineData("  warning  ", Severity.Warning)]
    public void TryParse_valid_names_are_case_insensitive(string input, Severity expected)
    {
        Assert.True(SeverityParser.TryParse(input, out var severity));
        Assert.Equal(expected, severity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("warn")]        // not one of the defined names
    [InlineData("informational")]
    [InlineData("banana")]
    [InlineData("3")]           // numeric input must be rejected
    [InlineData("2,3")]
    public void TryParse_invalid_or_missing_returns_false(string? input)
    {
        Assert.False(SeverityParser.TryParse(input, out _));
    }

    [Fact]
    public void Ordinal_comparisons_hold()
    {
        Assert.True(Severity.Warning >= Severity.Warning);
        Assert.True(Severity.Error > Severity.Warning);
        Assert.True(Severity.Critical > Severity.Error);
        Assert.True(Severity.Info < Severity.Warning);
        Assert.True(Severity.Trace < Severity.Debug);
        Assert.True(Severity.Debug < Severity.Info);
    }

    [Theory]
    [InlineData(Severity.Warning, true)]
    [InlineData(Severity.Error, true)]
    [InlineData(Severity.Critical, true)]
    [InlineData(Severity.Info, false)]
    [InlineData(Severity.Debug, false)]
    [InlineData(Severity.Trace, false)]
    public void Warning_or_higher_triggers_forwarding(Severity severity, bool shouldForward)
    {
        Assert.Equal(shouldForward, severity >= Severity.Warning);
    }
}