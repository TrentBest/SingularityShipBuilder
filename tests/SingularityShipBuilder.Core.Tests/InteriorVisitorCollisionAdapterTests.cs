using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Collision;
using TheSingularityWorkshop.Physics.Spatial;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class InteriorVisitorCollisionAdapterTests
{
    private static InteriorCollisionObstacleSnapshot CreateSnapshot()
    {
        const string space = "vessel-local";
        var deck = new DeckDefinition("main", "Main", space, 0.5m)
        {
            PhysicsFrame = new DeckPhysicsFrame(space, 0m, 0m,
                DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
            {
                PlanUnitsToMetres = 1m
            },
            CollisionProfile = new DeckCollisionProfile(0.08m, 0.12m, 0.1m)
        };
        static CompartmentDefinition Room(string id, decimal left, decimal right) =>
            new(id, id, "main", CompartmentPurpose.Other,
            [
                new("vessel-local", left, 0m),
                new("vessel-local", right, 0m),
                new("vessel-local", right, 3m),
                new("vessel-local", left, 3m)
            ], 2.1m);

        var door = new CompartmentOpening("flight-operations", "Flight deck to operations",
            OpeningKind.Door, space, 3m, 1.5m, 0.5m, 0.9m, 1.95m,
            "flight", "operations")
        {
            FromBoundaryEdgeIndex = 1,
            ToBoundaryEdgeIndex = 3
        };
        var arrangement = InteriorArrangement.Create(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            1, [deck], [Room("flight", 0m, 3m), Room("operations", 3m, 6m)], [door]);
        var walls = InteriorWallObstacleSnapshotBuilder.Build(arrangement, "main");
        var slabs = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, "main");
        Assert.True(walls.IsSuccess);
        Assert.True(slabs.IsSuccess);
        var composed = InteriorCollisionObstacleSnapshotComposer.Compose(walls.Snapshot!, slabs.Snapshot!);
        Assert.True(composed.IsSuccess);
        return composed.Snapshot!;
    }

    [Fact]
    public void VisitorCanCrossAnAuthoredDoorwayUsingPhysicsTangentialSlideResponse()
    {
        var snapshot = CreateSnapshot();
        var bounds = new AxisAlignedBounds(1.25d, 0.6d, 1.25d, 1.75d, 2.3d, 1.75d);

        var result = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, "crew-1", 17,
            bounds, new Vector3d(3d, 0d, 0d));

        Assert.True(result.IsSuccess);
        var observation = result.Observation!;
        Assert.Equal(17, observation.LogicalTick);
        Assert.Equal(SweptAabbTangentialSlideStatus.Completed, observation.PhysicsResponse.Status);
        Assert.Equal(3d, observation.PhysicsResponse.AchievedDisplacement.X, 8);
        Assert.Equal(4.75d, observation.ProposedBounds.Max.X, 8);
        Assert.Equal(snapshot.ArrangementRevision, observation.ArrangementRevision);
    }

    [Fact]
    public void VisitorCannotPassThroughAnUnopenedHullBoundary()
    {
        var snapshot = CreateSnapshot();
        var bounds = new AxisAlignedBounds(1.25d, 0.6d, 0.25d, 1.75d, 2.3d, 0.75d);

        var result = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, "crew-1", 18,
            bounds, new Vector3d(-3d, 0d, 0d));

        Assert.True(result.IsSuccess);
        var response = result.Observation!.PhysicsResponse;
        Assert.Equal(SweptAabbTangentialSlideStatus.StoppedAtImpact, response.Status);
        Assert.True(response.AchievedDisplacement.X < 0d);
        Assert.True(response.AchievedDisplacement.X > -1.5d);
        Assert.True(result.Observation.ProposedBounds.Min.X > -0.1d);
    }

    [Fact]
    public void VisitorTouchingAdjacentDeckSlabsDoesNotClaimGroundedWalkingSupport()
    {
        var snapshot = CreateSnapshot();
        var floorContactBounds = new AxisAlignedBounds(1.25d, 0.5d, 1.25d, 1.75d, 2.2d, 1.75d);

        var result = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, "crew-1", 18,
            floorContactBounds, new Vector3d(3d, 0d, 0d));

        Assert.True(result.IsSuccess);
        var response = result.Observation!.PhysicsResponse;
        Assert.Equal(SweptAabbTangentialSlideStatus.StoppedAtImpact, response.Status);
        Assert.Contains(response.InitialCollisionEvidence.Impacts,
            impact => impact.ObstacleId == "deck:main:compartment:operations:floor:0");
    }

    [Fact]
    public void StaleArrangementSnapshotIsRejectedBeforePhysicsEvaluation()
    {
        var snapshot = CreateSnapshot();
        var bounds = new AxisAlignedBounds(1.25d, 0.5d, 1.25d, 1.75d, 2.2d, 1.75d);

        var result = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision + 1, snapshot.DeckId, "crew-1", 19,
            bounds, new Vector3d(1d, 0d, 0d));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Observation);
        Assert.Contains(result.Issues, issue => issue.Code == "interior_visitor.snapshot_pin.mismatch");
    }

    [Fact]
    public void InvalidVisitorIdentityTickAndBoundsAreRejected()
    {
        var snapshot = CreateSnapshot();
        var bounds = new AxisAlignedBounds(1.25d, 0.5d, 1.25d, 1.75d, 2.2d, 1.75d);

        var missingVisitor = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, " ", 1,
            bounds, Vector3d.Zero);
        var negativeTick = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, "crew-1", -1,
            bounds, Vector3d.Zero);
        var zeroExtent = InteriorVisitorCollisionAdapter.Resolve(
            snapshot, snapshot.VesselDesignId, snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision, snapshot.DeckId, "crew-1", 1,
            new AxisAlignedBounds(1d, 0.5d, 1d, 1d, 2.2d, 2d), Vector3d.Zero);

        Assert.False(missingVisitor.IsSuccess);
        Assert.False(negativeTick.IsSuccess);
        Assert.False(zeroExtent.IsSuccess);
        Assert.All(new[] { missingVisitor, negativeTick, zeroExtent },
            result => Assert.Null(result.Observation));
    }
}
