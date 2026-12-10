using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralLoadCombinationTests
{
    private static readonly Guid DesignId = Guid.Parse("a14cbb6e-77d1-4f12-b3dd-29b9e03d4a6a");

    private static StructuralModel CreateModel() =>
        StructuralModel.Create(DesignId, 2,
            loadCases:
            [
                new("dead", "Dead load", []),
                new("wave", "Wave load", [])
            ]);

    [Fact]
    public void CombinationResolvesMultipleLoadCasesAndSignedFactors()
    {
        var model = CreateModel();
        var set = StructuralLoadCombinationSet.Create(model,
        [
            new("ultimate-study", "Ultimate study combination",
            [
                new("dead", 1.2m),
                new("wave", -0.8m)
            ])
        ]);

        var result = StructuralLoadCombinationValidator.Validate(model, set);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UnresolvedLoadCaseAndEmptyCombinationAreReported()
    {
        var model = CreateModel();
        var set = StructuralLoadCombinationSet.Create(model,
        [
            new("broken", "Broken combination", [new("missing", 1m)]),
            new("empty", "Empty combination", [])
        ]);

        var result = StructuralLoadCombinationValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.load-combination.loadcase.unresolved");
        Assert.Contains(result.Issues, x => x.Code == "structure.load-combination.factors.empty");
    }

    [Fact]
    public void DuplicateCasesZeroFactorsAndDuplicateCombinationIdsAreRejected()
    {
        var model = CreateModel();
        var set = StructuralLoadCombinationSet.Create(model,
        [
            new("same", "First",
            [
                new("dead", 1m),
                new("dead", 0m)
            ]),
            new("same", "Second", [new("wave", 1m)])
        ]);

        var result = StructuralLoadCombinationValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.load-combination.loadcase.duplicate");
        Assert.Contains(result.Issues, x => x.Code == "structure.load-combination.factor.invalid");
        Assert.Contains(result.Issues, x => x.Code == "structure.load-combination.duplicate");
    }

    [Fact]
    public void CombinationsArePinnedToExactModelRevision()
    {
        var model = CreateModel();
        var set = StructuralLoadCombinationSet.Create(model) with { StructuralModelRevision = 3 };

        var result = StructuralLoadCombinationValidator.Validate(model, set);

        Assert.Contains(result.Issues,
            x => x.Code == "structure.load-combination.structure.revision.mismatch");
    }

    [Fact]
    public void RevisionAdvancesWithoutChangingModelIdentity()
    {
        var model = CreateModel();
        var original = StructuralLoadCombinationSet.Create(model);
        var revised = original.Revise([]);

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(model.VesselDesignId, revised.VesselDesignId);
        Assert.Equal(model.Revision, revised.StructuralModelRevision);
    }
}
