using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Runtime;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class InteriorWallObstacleSnapshotTests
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

    private static CompartmentDefinition Cabin(string id, decimal offset = 0m) =>
        new(id, id, "main", CompartmentPurpose.Accommodation,
        [
            new("vessel-local", offset, 0m),
            new("vessel-local", offset + 3m, 0m),
            new("vessel-local", offset + 3m, 2m),
            new("vessel-local", offset, 2m)
        ], 2.1m);

    [Fact]
    public void ProjectsOneIdentifiedAabbForEachOrthogonalBoundaryEdge()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [Cabin("bridge")]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Snapshot!.ArrangementRevision);
        Assert.Equal(4, result.Snapshot.Obstacles.Count);
        Assert.Equal(4, result.Snapshot.Obstacles.Select(item => item.ObstacleId).Distinct().Count());
    }

    [Fact]
    public void SharedCompartmentBoundaryIsProjectedOnlyOnce()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [Deck()], [Cabin("port"), Cabin("starboard", 3m)]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Snapshot!.Obstacles.Count);
    }

    [Fact]
    public void PartialCollinearSharedEdgesFailClosedInsteadOfDuplicatingWallObstacles()
    {
        static CompartmentDefinition Rectangle(string id, decimal left, decimal bottom, decimal right, decimal top) =>
            new(id, id, "main", CompartmentPurpose.Accommodation,
            [
                new("vessel-local", left, bottom),
                new("vessel-local", right, bottom),
                new("vessel-local", right, top),
                new("vessel-local", left, top)
            ], 2.1m);

        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()],
        [
            Rectangle("full-height", 0m, 0m, 4m, 2m),
            Rectangle("lower-branch", 4m, 0m, 6m, 1m),
            Rectangle("upper-branch", 4m, 1m, 6m, 2m)
        ]);

        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue =>
            issue.Code == "wall_snapshot.edge.partial_overlap_unsupported");
    }

    [Fact]
    public void OpeningRequiresPinnedEdgeAndProducesARealWallCutout()
    {
        var opening = new CompartmentOpening("door", "Door", OpeningKind.Door,
            "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "bridge", null)
        {
            FromBoundaryEdgeIndex = 1
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [Deck()], [Cabin("bridge")], [opening]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Snapshot!.Obstacles.Count);
        Assert.DoesNotContain(result.Snapshot.Obstacles, obstacle =>
            obstacle.Bounds.Min.X < 3d && obstacle.Bounds.Max.X > 3d &&
            obstacle.Bounds.Min.Y < 4.3d && obstacle.Bounds.Max.Y > 4.3d &&
            obstacle.Bounds.Min.Z < 1d && obstacle.Bounds.Max.Z > 1d);
    }

    [Fact]
    public void OpeningWithoutPinnedBoundaryEdgeFailsClosed()
    {
        var opening = new CompartmentOpening("door", "Door", OpeningKind.Door,
            "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "bridge", null);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [Deck()], [Cabin("bridge")], [opening]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "wall_snapshot.opening.edge_pin.required");
    }

    [Fact]
    public void AngledBoundariesFailClosedInsteadOfBecomingApproximateAabbs()
    {
        var angled = Cabin("bridge") with
        {
            FloorBoundary =
            [
                new("vessel-local", 0m, 0m),
                new("vessel-local", 3m, 0m),
                new("vessel-local", 2m, 2m),
                new("vessel-local", 0m, 2m)
            ]
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [angled]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "wall_snapshot.edge.not_orthogonal");
    }

    [Fact]
    public void LegacyDeckWithoutPhysicsFrameOrCollisionProfileCannotBeProjected()
    {
        var legacyDeck = new DeckDefinition("main", "Main", "vessel-local", 2.4m);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1,
            [legacyDeck], [Cabin("bridge")]);
        var result = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "wall_snapshot.physics_frame.required");
    }
}
