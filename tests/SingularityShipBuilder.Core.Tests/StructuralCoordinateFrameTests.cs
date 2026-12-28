using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralCoordinateFrameTests
{
    private static readonly Guid DesignId = Guid.Parse("4f16c7d1-3b2d-4e91-9c21-81b5a27a4a10");

    private static StructuralFrameTransform Identity =>
        new(0m, 0m, 0m, 0m, 0m, 0m, 1m);

    [Fact]
    public void ValidRootAndNestedFrameHierarchyIsAccepted()
    {
        var model = StructuralModel.Create(DesignId, 2,
            [
                new("origin", "Origin", new("vessel", 0m, 0m, 0m)),
                new("sensor", "Sensor", new("instrument", 1m, 2m, 3m))
            ],
            loadCases:
            [
                new("loads", "Instrument loads",
                [
                    new("sensor", "instrument", 1m, 0m, 0m, 0m, 0m, 0m,
                        StructuralLoadEvidence.UserSpecified)
                ])
            ]);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, Identity),
            new("instrument", "vessel",
                new(2m, 0m, 0m, 0m, 0m, 0m, 1m))
        ]);

        var result = StructuralCoordinateFrameValidator.Validate(model, frames);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UnresolvedParentAndModelFrameReferencesAreRejected()
    {
        var model = StructuralModel.Create(DesignId, 1,
            [new("n1", "Node", new("missing-node-frame", 0m, 0m, 0m))]);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, Identity),
            new("orphan", "missing-parent", Identity)
        ]);

        var result = StructuralCoordinateFrameValidator.Validate(model, frames);

        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.parent.unresolved");
        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.node.unresolved");
        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.hierarchy.disconnected");
    }

    [Fact]
    public void CyclicHierarchyIsRejected()
    {
        var model = StructuralModel.Create(DesignId, 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, Identity),
            new("a", "b", Identity),
            new("b", "a", Identity)
        ]);

        var result = StructuralCoordinateFrameValidator.Validate(model, frames);

        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.hierarchy.cycle");
    }

    [Fact]
    public void NonUnitQuaternionAndInvalidRootTransformAreRejected()
    {
        var model = StructuralModel.Create(DesignId, 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, new(1m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("instrument", "vessel", new(0m, 0m, 0m, 0m, 0m, 0m, 2m))
        ]);

        var result = StructuralCoordinateFrameValidator.Validate(model, frames);

        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.root.transform.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.rotation.not-unit");
    }

    [Fact]
    public void StaleModelRevisionIsRejectedAndFrameSetRevisionAdvances()
    {
        var model = StructuralModel.Create(DesignId, 3);
        var original = StructuralCoordinateFrameSet.Create(model, "vessel",
            [new("vessel", null, Identity)]);
        var revised = original.Revise("vessel", [new("vessel", null, Identity)]);
        var stale = original with { StructuralModelRevision = 9 };

        var result = StructuralCoordinateFrameValidator.Validate(model, stale);

        Assert.Contains(result.Issues, issue => issue.Code == "structure.frames.model.pin.mismatch");
        Assert.Equal(1, original.Revision);
        Assert.Equal(2, revised.Revision);
    }
}