using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralBoundaryConditionTests
{
    private static readonly Guid DesignId = Guid.Parse("6f36c88d-b4b7-44a0-9e75-24e45b5b3a18");

    private static StructuralModel CreateModel() =>
        StructuralModel.Create(DesignId, 4,
            [new StructuralNode("keel-a", "Keel A", new("vessel", 0m, 0m, 0m))]);

    [Fact]
    public void FixedAndPrescribedNodalConstraintsAreAccepted()
    {
        var model = CreateModel();
        var set = StructuralBoundaryConditionSet.Create(model,
        [
            new("keel-a", "vessel", StructuralDegreeOfFreedom.TranslationX,
                StructuralConstraintKind.Fixed),
            new("keel-a", "vessel", StructuralDegreeOfFreedom.TranslationY,
                StructuralConstraintKind.Prescribed, 0.015m)
        ]);

        var result = StructuralBoundaryConditionValidator.Validate(model, set);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingNodeAndMismatchedFrameAreReported()
    {
        var model = CreateModel();
        var set = StructuralBoundaryConditionSet.Create(model,
        [
            new("missing", "vessel", StructuralDegreeOfFreedom.TranslationX,
                StructuralConstraintKind.Fixed),
            new("keel-a", "local", StructuralDegreeOfFreedom.RotationZ,
                StructuralConstraintKind.Fixed)
        ]);

        var result = StructuralBoundaryConditionValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.boundary.node.missing");
        Assert.Contains(result.Issues, x => x.Code == "structure.boundary.frame.mismatch");
    }

    [Fact]
    public void ConstraintValueMustMatchFixedOrPrescribedKind()
    {
        var model = CreateModel();
        var set = StructuralBoundaryConditionSet.Create(model,
        [
            new("keel-a", "vessel", StructuralDegreeOfFreedom.TranslationX,
                StructuralConstraintKind.Fixed, 0m),
            new("keel-a", "vessel", StructuralDegreeOfFreedom.TranslationY,
                StructuralConstraintKind.Prescribed)
        ]);

        var result = StructuralBoundaryConditionValidator.Validate(model, set);

        Assert.Equal(2, result.Issues.Count(x => x.Code == "structure.boundary.value.invalid"));
    }

    [Fact]
    public void DuplicateDegreesOfFreedomAndUnsourcedImportedConstraintsAreRejected()
    {
        var model = CreateModel();
        var constraint = new StructuralNodalConstraint("keel-a", "vessel",
            StructuralDegreeOfFreedom.TranslationX, StructuralConstraintKind.Fixed);
        var set = StructuralBoundaryConditionSet.Create(model,
        [
            constraint,
            constraint with { Evidence = StructuralLoadEvidence.Imported }
        ]);

        var result = StructuralBoundaryConditionValidator.Validate(model, set);

        Assert.Contains(result.Issues, x => x.Code == "structure.boundary.constraint.duplicate");
        Assert.Contains(result.Issues, x => x.Code == "structure.boundary.provenance.missing");
    }

    [Fact]
    public void BoundaryConditionsArePinnedToExactModelRevision()
    {
        var model = CreateModel();
        var set = StructuralBoundaryConditionSet.Create(model) with { StructuralModelRevision = 2 };

        var result = StructuralBoundaryConditionValidator.Validate(model, set);

        Assert.Contains(result.Issues,
            x => x.Code == "structure.boundary.structure.revision.mismatch");
    }

    [Fact]
    public void RevisionAdvancesWithoutChangingModelIdentity()
    {
        var model = CreateModel();
        var original = StructuralBoundaryConditionSet.Create(model);
        var revised = original.Revise([]);

        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
        Assert.Equal(model.VesselDesignId, revised.VesselDesignId);
        Assert.Equal(model.Revision, revised.StructuralModelRevision);
    }
}
