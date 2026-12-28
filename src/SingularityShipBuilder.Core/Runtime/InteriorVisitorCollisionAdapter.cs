using System.Collections.ObjectModel;
using TheSingularityWorkshop.Physics.Collision;
using TheSingularityWorkshop.Physics.Spatial;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>Validation or snapshot-identity failure for one interior visitor movement request.</summary>
public sealed record InteriorVisitorMovementIssue(string Code, string Message);

/// <summary>
/// One instantaneous Physics-backed AABB visitor movement observation against a composed
/// interior obstacle snapshot. The host remains responsible for actor-state commit and time.
/// </summary>
public sealed record InteriorVisitorMovementObservation(
    string VisitorId,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string DeckId,
    long LogicalTick,
    AxisAlignedBounds InitialBounds,
    AxisAlignedBounds ProposedBounds,
    SweptAabbTangentialSlideResult PhysicsResponse);

/// <summary>Result of validating and evaluating one interior visitor movement request.</summary>
public sealed record InteriorVisitorMovementResult(
    InteriorVisitorMovementObservation? Observation,
    IReadOnlyList<InteriorVisitorMovementIssue> Issues)
{
    /// <summary>True when a validated Physics response was produced; inspect PhysicsResponse.IsSupported separately.</summary>
    public bool IsSuccess => Observation is not null && Issues.Count == 0;
}

/// <summary>
/// Thin ShipBuilder-to-Physics adapter for one axis-aligned visitor translation through a
/// revision-pinned interior obstacle snapshot. It delegates collision and bounded response
/// entirely to Physics; it does not own an actor, world clock, movement loop, or commit.
/// </summary>
/// <remarks>
/// Bounds and displacement must already be expressed in the same frame as the supplied
/// Physics obstacle snapshot, in metres. This adapter does not apply a vessel pose or
/// transform moving geometry. It is suitable only while that frame is the host's current
/// static query frame. Physics retains its declared limits: AABB visitor, static AABBs,
/// one unambiguous impact plane and at most one verified tangential continuation.
/// </remarks>
public static class InteriorVisitorCollisionAdapter
{
    /// <summary>Evaluates one visitor translation against a composed interior obstacle snapshot.</summary>
    public static InteriorVisitorMovementResult Resolve(
        InteriorCollisionObstacleSnapshot snapshot,
        Guid expectedVesselDesignId,
        int expectedVesselDesignRevision,
        int expectedArrangementRevision,
        string expectedDeckId,
        string visitorId,
        long logicalTick,
        AxisAlignedBounds visitorBounds,
        Vector3d requestedDisplacement)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (expectedVesselDesignId == Guid.Empty ||
            expectedVesselDesignRevision <= 0 ||
            expectedArrangementRevision <= 0 ||
            string.IsNullOrWhiteSpace(expectedDeckId) ||
            string.IsNullOrWhiteSpace(visitorId) ||
            logicalTick < 0)
            return Failure("interior_visitor.request.identity.invalid",
                "Expected vessel/design/arrangement/deck identity, visitor identity, positive revisions, and a nonnegative logical tick are required.");

        if (visitorBounds.Max.X <= visitorBounds.Min.X ||
            visitorBounds.Max.Y <= visitorBounds.Min.Y ||
            visitorBounds.Max.Z <= visitorBounds.Min.Z)
            return Failure("interior_visitor.bounds.invalid",
                "The visitor AABB must have positive extent on all three axes.");

        if (!double.IsFinite(requestedDisplacement.X) ||
            !double.IsFinite(requestedDisplacement.Y) ||
            !double.IsFinite(requestedDisplacement.Z))
            return Failure("interior_visitor.displacement.invalid",
                "Requested displacement components must be finite.");

        if (snapshot.VesselDesignId != expectedVesselDesignId ||
            snapshot.VesselDesignRevision != expectedVesselDesignRevision ||
            snapshot.ArrangementRevision != expectedArrangementRevision ||
            !string.Equals(snapshot.DeckId, expectedDeckId, StringComparison.Ordinal))
            return Failure("interior_visitor.snapshot_pin.mismatch",
                "The obstacle snapshot does not match the expected vessel identity, design revision, arrangement revision, and deck.");

        var response = SweptAabbTangentialSlideResponse.Resolve(
            visitorBounds, requestedDisplacement, snapshot.Obstacles);
        var proposedBounds = Translate(visitorBounds, response.AchievedDisplacement);
        return new(new InteriorVisitorMovementObservation(
            visitorId,
            snapshot.VesselDesignId,
            snapshot.VesselDesignRevision,
            snapshot.ArrangementRevision,
            snapshot.DeckId,
            logicalTick,
            visitorBounds,
            proposedBounds,
            response), Array.Empty<InteriorVisitorMovementIssue>());
    }

    private static AxisAlignedBounds Translate(AxisAlignedBounds bounds, Vector3d displacement) =>
        new(
            bounds.Min.X + displacement.X,
            bounds.Min.Y + displacement.Y,
            bounds.Min.Z + displacement.Z,
            bounds.Max.X + displacement.X,
            bounds.Max.Y + displacement.Y,
            bounds.Max.Z + displacement.Z);

    private static InteriorVisitorMovementResult Failure(string code, string message) =>
        new(null, new ReadOnlyCollection<InteriorVisitorMovementIssue>(
            new[] { new InteriorVisitorMovementIssue(code, message) }));
}
