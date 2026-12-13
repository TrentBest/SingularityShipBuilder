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
