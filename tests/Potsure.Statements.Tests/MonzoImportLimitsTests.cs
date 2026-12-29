using Potsure.Statements;

namespace Potsure.Statements.Tests;

public sealed class MonzoImportLimitsTests
{
    [Fact]
    public void ValidateDataRowCount_RejectsWhenOverCap()
    {
        string? message = MonzoImportValidator.ValidateDataRowCount(MonzoImportLimits.MaxDataRowsPerFile + 1);
        Assert.NotNull(message);
        Assert.Contains("50", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateDataRowCount_AcceptsAtCap()
    {
        string? message = MonzoImportValidator.ValidateDataRowCount(MonzoImportLimits.MaxDataRowsPerFile);
        Assert.Null(message);
    }
}
