using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Runtime;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class InteriorCollisionObstacleSnapshotComposerTests
{
    private static DeckDefinition Deck() => new("main", "Main", "vessel-local", 2.4m)
    {
        PhysicsFrame = new DeckPhysicsFrame("vessel-local", 0m, 0m,
            DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
        {
            PlanUnitsToMetres = 1m
        },
        CollisionProfile = new DeckCollisionProfile(0.1m, 0.12m, 0.1m)
    };

    private static CompartmentDefinition Cabin() =>
        new("bridge", "Bridge", "main", CompartmentPurpose.Bridge,
        [
            new("vessel-local", 0m, 0m),
            new("vessel-local", 3m, 0m),
            new("vessel-local", 3m, 2m),
            new("vessel-local", 0m, 2m)
        ], 2.1m);

    [Fact]
    public void ComposesWallAndSlabObstaclesWhenAllSourcePinsMatch()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 4, [Deck()], [Cabin()]);
        var walls = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        var slabs = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.True(walls.IsSuccess);
        Assert.True(slabs.IsSuccess);
        var result = InteriorCollisionObstacleSnapshotComposer.Compose(walls.Snapshot!, slabs.Snapshot!);

        Assert.True(result.IsSuccess);
        Assert.Equal(arrangement.VesselDesignId, result.Snapshot!.VesselDesignId);
        Assert.Equal(4, result.Snapshot.VesselDesignRevision);
        Assert.Equal(arrangement.Revision, result.Snapshot.ArrangementRevision);
        Assert.Equal("main", result.Snapshot.DeckId);
        Assert.Equal(4, result.Snapshot.WallObstacleCount);
        Assert.Equal(2, result.Snapshot.SlabObstacleCount);
        Assert.Equal(6, result.Snapshot.Obstacles.Count);
        Assert.Equal(6, result.Snapshot.Obstacles.Select(item => item.ObstacleId).Distinct().Count());
    }

    [Fact]
    public void RejectsWallAndSlabSnapshotsFromDifferentArrangementRevisions()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [Cabin()]);
        var revised = arrangement.Revise(arrangement.Decks, arrangement.Compartments, arrangement.Openings);
        var walls = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        var slabs = InteriorDeckSlabObstacleSnapshotBuilder.Build(revised, "main");

        Assert.True(walls.IsSuccess);
        Assert.True(slabs.IsSuccess);
        var result = InteriorCollisionObstacleSnapshotComposer.Compose(walls.Snapshot!, slabs.Snapshot!);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue =>
            issue.Code == "interior_collision_snapshot.source_pin_mismatch");
    }

    [Fact]
    public void RejectsSnapshotsFromDifferentVesselDesignIdentities()
    {
        var first = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [Cabin()]);
        var second = first with { VesselDesignId = Guid.NewGuid() };
        var walls = InteriorWallObstacleSnapshotBuilder.Build(first, "main");
        var slabs = InteriorDeckSlabObstacleSnapshotBuilder.Build(second, "main");

        Assert.True(walls.IsSuccess);
        Assert.True(slabs.IsSuccess);
        var result = InteriorCollisionObstacleSnapshotComposer.Compose(walls.Snapshot!, slabs.Snapshot!);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue =>
            issue.Code == "interior_collision_snapshot.source_pin_mismatch");
    }
}
