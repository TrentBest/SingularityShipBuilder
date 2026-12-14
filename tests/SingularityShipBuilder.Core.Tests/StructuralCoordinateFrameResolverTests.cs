using SingularityShipBuilder.Core.Structure;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class StructuralCoordinateFrameResolverTests
{
    [Fact]
    public void NestedTranslationAndQuarterTurnComposeIntoVesselRoot()
    {
        var model = StructuralModel.Create(Guid.NewGuid(), 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("deck", "vessel",
                new(10m, 0m, 0m, 0m, 0m, 0.7071067811865475m, 0.7071067811865475m)),
            new("instrument", "deck",
                new(2m, 0m, 0m, 0m, 0m, 0m, 1m))
        ]);

        var success = StructuralCoordinateFrameResolver.TryTransformPointToRoot(
            frames, new("instrument", 1m, 0m, 0m), out var point);

        Assert.True(success);
        var actual = Assert.IsType<StructuralRootPoint>(point);
        Assert.Equal(10m, decimal.Round(actual.XMetres, 5));
        Assert.Equal(3m, decimal.Round(actual.YMetres, 5));
        Assert.Equal(0m, decimal.Round(actual.ZMetres, 5));
    }

    [Fact]
    public void VectorAndNodalLoadRotateWithoutApplyingFrameTranslation()
    {
        var model = StructuralModel.Create(Guid.NewGuid(), 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("deck", "vessel",
                new(100m, -20m, 7m, 0m, 0m, 0.7071067811865475m, 0.7071067811865475m))
        ]);
        var load = new StructuralNodalLoad(
            "node-1", "deck",
            3m, 0m, 0m,
            0m, 4m, 0m,
            StructuralLoadEvidence.UserSpecified);

        var vectorSuccess = StructuralCoordinateFrameResolver.TryTransformVectorToRoot(
            frames, "deck", 3m, 0m, 0m, out var vector);
        var loadSuccess = StructuralCoordinateFrameResolver.TryTransformLoadToRoot(
            frames, load, out var transformed);

        Assert.True(vectorSuccess);
        Assert.True(loadSuccess);
        var actualVector = Assert.IsType<StructuralRootVector>(vector);
        Assert.Equal(0m, decimal.Round(actualVector.X, 5));
        Assert.Equal(3m, decimal.Round(actualVector.Y, 5));
        Assert.Equal(0m, actualVector.Z);

        var actualLoad = Assert.IsType<StructuralRootLoad>(transformed);
        Assert.Equal("vessel", actualLoad.CoordinateFrameId);
        Assert.Equal(0m, decimal.Round(actualLoad.ForceXNewtons, 5));
        Assert.Equal(3m, decimal.Round(actualLoad.ForceYNewtons, 5));
        Assert.Equal(-4m, decimal.Round(actualLoad.MomentXNewtonMeters, 5));
        Assert.Equal(0m, decimal.Round(actualLoad.MomentYNewtonMeters, 5));
        Assert.Equal(StructuralLoadEvidence.UserSpecified, actualLoad.Evidence);
    }

    [Fact]
    public void RootFramePointRemainsUnchanged()
    {
        var model = StructuralModel.Create(Guid.NewGuid(), 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
            [new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m))]);

        var success = StructuralCoordinateFrameResolver.TryTransformPointToRoot(
            frames, new("vessel", 4m, -2m, 7m), out var point);

        Assert.True(success);
        Assert.Equal(new StructuralRootPoint(4m, -2m, 7m), point);
    }

    [Fact]
    public void CyclicOrAmbiguousHierarchyCannotBeResolved()
    {
        var model = StructuralModel.Create(Guid.NewGuid(), 1);
        var cyclic = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("a", "b", new(0m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("b", "a", new(0m, 0m, 0m, 0m, 0m, 0m, 1m))
        ]);
        var ambiguous = cyclic with
        {
            Frames = cyclic.Frames.Append(
                new StructuralCoordinateFrame("a", "vessel",
                    new(0m, 0m, 0m, 0m, 0m, 0m, 1m))).ToArray()
        };

        Assert.False(StructuralCoordinateFrameResolver.TryResolveToRoot(
            cyclic, "a", out _));
        Assert.False(StructuralCoordinateFrameResolver.TryResolveToRoot(
            ambiguous, "a", out _));
    }

    [Fact]
    public void NonNormalizedQuaternionCannotBeResolved()
    {
        var model = StructuralModel.Create(Guid.NewGuid(), 1);
        var frames = StructuralCoordinateFrameSet.Create(model, "vessel",
        [
            new("vessel", null, new(0m, 0m, 0m, 0m, 0m, 0m, 1m)),
            new("deck", "vessel", new(0m, 0m, 0m, 0m, 0m, 0m, 2m))
        ]);

        Assert.False(StructuralCoordinateFrameResolver.TryResolveToRoot(
            frames, "deck", out _));
    }
}
