using SingularityShipBuilder.Core.Hulls;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class HullDefinitionTests
{
    [Fact]
    public void CatamaranAcceptsTwoHullsAndDerivesPrincipalAspectRatio()
    {
        var hull = HullDefinition.Create("Autonomous electric catamaran",
            HullArrangement.Catamaran, 2, 21.3m, 9.1m, 1.4m);

        var analysis = HullDefinitionAnalyzer.Analyze(hull);

        Assert.True(analysis.IsValid);
        Assert.Equal(21.3m / 9.1m, analysis.LengthToBeamRatio);
    }

    [Theory]
    [InlineData(HullArrangement.Monohull, 2)]
    [InlineData(HullArrangement.Catamaran, 1)]
    [InlineData(HullArrangement.Trimaran, 2)]
    [InlineData(HullArrangement.Multihull, 1)]
    public void ArrangementAndHullCountMustAgree(HullArrangement arrangement, int count)
    {
        var hull = HullDefinition.Create("Invalid arrangement", arrangement, count, 6m, 2m);

        var analysis = HullDefinitionAnalyzer.Analyze(hull);

        Assert.Contains(analysis.Issues, issue => issue.Code == "hull.count.incompatible");
    }

    [Fact]
    public void PrincipalDimensionsMustBePositiveAndDraftCannotBeNegative()
    {
        var hull = HullDefinition.Create("Bad dimensions", HullArrangement.Monohull,
            1, 0m, -2m, -0.5m);

        var analysis = HullDefinitionAnalyzer.Analyze(hull);

        Assert.Contains(analysis.Issues, issue => issue.Code == "hull.length.invalid");
        Assert.Contains(analysis.Issues, issue => issue.Code == "hull.beam.invalid");
        Assert.Contains(analysis.Issues, issue => issue.Code == "hull.draft.invalid");
        Assert.Null(analysis.LengthToBeamRatio);
    }

    [Fact]
    public void RevisingHullCreatesANewRevision()
    {
        var original = HullDefinition.Create("Day sailor", HullArrangement.Monohull,
            1, 6.1m, 2.1m, 0.8m);
        var revised = original.Revise(HullArrangement.Monohull, 1, 6.4m, 2.2m, 0.85m, null);

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(6.4m, revised.LengthOverallMeters);
    }
}
