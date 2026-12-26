using GameModeTurbo.Core.Platform;

namespace GameModeTurbo.Tests;

public class PowerPlanParserTests
{
    [Fact]
    public void ParseListOutput_SpanishLocaleWithDuplicates_ParsesAndDeduplicatesCorrectly()
    {
        const string output = """
            Combinaciones de energía existentes (* activas)
            ------------------------------------------------
            GUID de plan de energía: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)
            GUID de plan de energía: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto rendimiento) *
            GUID de plan de energía: a1841308-3541-4fab-bc81-f71556f20b4a  (Economizador)
            GUID de plan de energía: efe4886c-bbe6-4c23-ba1b-01399bfbca30  (Bitsum Highest Performance)
            GUID de plan de energía: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto rendimiento)
            """;

        var plans = PowerPlanParser.ParseListOutput(output);

        Assert.Equal(4, plans.Count);
        var highPerf = Assert.Single(plans, p => p.Guid == "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        Assert.Equal("Alto rendimiento", highPerf.Name);
        Assert.True(highPerf.IsActive);

        Assert.Contains(plans, p => p.Name == "Bitsum Highest Performance" && !p.IsActive);
        Assert.Contains(plans, p => p.Name == "Equilibrado" && !p.IsActive);
    }

    [Fact]
    public void ParseListOutput_EnglishLocale_ParsesCorrectly()
    {
        const string output = """
            Existing Power Schemes (* Active)
            -----------------------------------
            Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced) *
            Power Scheme GUID: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (High performance)
            """;

        var plans = PowerPlanParser.ParseListOutput(output);

        Assert.Equal(2, plans.Count);
        Assert.Contains(plans, p => p.Name == "Balanced" && p.IsActive);
        Assert.Contains(plans, p => p.Name == "High performance" && !p.IsActive);
    }

    [Fact]
    public void ParseActiveSchemeOutput_ReturnsActivePlan()
    {
        const string output = "GUID de plan de energía: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto rendimiento)";

        var plan = PowerPlanParser.ParseActiveSchemeOutput(output);

        Assert.NotNull(plan);
        Assert.Equal("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", plan.Guid);
        Assert.Equal("Alto rendimiento", plan.Name);
        Assert.True(plan.IsActive);
    }

    [Theory]
    [InlineData("381b4222-f694-41f0-9685-ff5bb260df2e", true)]
    [InlineData("8C5E7FDA-E8BF-4A96-9A85-A6E23A8C635C", true)]
    [InlineData("not-a-guid", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidGuid_ValidatesExpectedFormats(string? value, bool expected)
    {
        Assert.Equal(expected, PowerPlanParser.IsValidGuid(value));
    }
}
