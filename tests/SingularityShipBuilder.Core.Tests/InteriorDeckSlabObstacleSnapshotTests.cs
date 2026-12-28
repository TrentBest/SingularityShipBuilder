using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Runtime;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class InteriorDeckSlabObstacleSnapshotTests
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

    private static CompartmentDefinition Cabin(string id) =>
        new(id, id, "main", CompartmentPurpose.Accommodation,
        [
            new("vessel-local", 0m, 0m),
            new("vessel-local", 3m, 0m),
            new("vessel-local", 3m, 2m),
            new("vessel-local", 0m, 2m)
        ], 2.1m);

    [Fact]
    public void ProjectsAuthoredFloorAndCeilingSlabThicknesses()
    {
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [Cabin("bridge")]);

        var result = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Snapshot!.ArrangementRevision);
        Assert.Equal(2, result.Snapshot.Obstacles.Count);
        var floor = Assert.Single(result.Snapshot.Obstacles,
            obstacle => obstacle.ObstacleId.Contains(":floor:", StringComparison.Ordinal));
        var ceiling = Assert.Single(result.Snapshot.Obstacles,
            obstacle => obstacle.ObstacleId.Contains(":ceiling:", StringComparison.Ordinal));
        Assert.Equal(2.28d, floor.Bounds.Min.Y, 5);
        Assert.Equal(2.4d, floor.Bounds.Max.Y, 5);
        Assert.Equal(4.5d, ceiling.Bounds.Min.Y, 5);
        Assert.Equal(4.6d, ceiling.Bounds.Max.Y, 5);
        Assert.Equal(0d, floor.Bounds.Min.X, 5);
        Assert.Equal(3d, floor.Bounds.Max.X, 5);
        Assert.Equal(0d, floor.Bounds.Min.Z, 5);
        Assert.Equal(2d, floor.Bounds.Max.Z, 5);
    }

    [Fact]
    public void DecomposesConcaveOrthogonalFootprintIntoNonOverlappingSlabBoxes()
    {
        var lShaped = Cabin("L") with
        {
            FloorBoundary =
            [
                new("vessel-local", 0m, 0m),
                new("vessel-local", 3m, 0m),
                new("vessel-local", 3m, 1m),
                new("vessel-local", 1m, 1m),
                new("vessel-local", 1m, 3m),
                new("vessel-local", 0m, 3m)
            ]
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [lShaped]);

        var result = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Snapshot!.Obstacles.Count);
        Assert.Equal(2, result.Snapshot.Obstacles.Count(obstacle =>
            obstacle.ObstacleId.Contains(":floor:", StringComparison.Ordinal)));
        Assert.Equal(2, result.Snapshot.Obstacles.Count(obstacle =>
            obstacle.ObstacleId.Contains(":ceiling:", StringComparison.Ordinal)));
        Assert.Equal(4, result.Snapshot.Obstacles.Select(obstacle => obstacle.ObstacleId).Distinct().Count());
    }

    [Fact]
    public void AngledFootprintFailsClosedInsteadOfBecomingAnApproximateSlab()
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

        var result = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "deck_slab.footprint.not_orthogonal");
    }

    [Fact]
    public void VerticalAccessOpeningFailsClosedUntilADeckCutoutIsAuthored()
    {
        var ladder = new CompartmentOpening("ladder", "Deck ladder", OpeningKind.Ladder,
            "vessel-local", 3m, 1m, 2.4m, 0.8m, 1.9m, "bridge", null)
        {
            FromBoundaryEdgeIndex = 1
        };
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [Deck()], [Cabin("bridge")], [ladder]);

        var result = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "deck_slab.opening.vertical_unsupported");
    }

    [Fact]
    public void MissingPhysicsFrameOrCollisionProfileCannotProduceSlabs()
    {
        var legacyDeck = new DeckDefinition("main", "Main", "vessel-local", 2.4m);
        var arrangement = InteriorArrangement.Create(Guid.NewGuid(), 1, [legacyDeck], [Cabin("bridge")]);

        var result = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Issues, issue => issue.Code == "deck_slab.physics_frame.required");
    }
}
