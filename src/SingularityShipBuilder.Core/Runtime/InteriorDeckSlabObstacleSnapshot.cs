using System.Collections.ObjectModel;
using TheSingularityWorkshop.Physics.Collision;
using SingularityShipBuilder.Core.Arrangement;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Immutable floor/ceiling slab projection for one exact deck and arrangement revision.
/// Geometry only; Physics remains responsible for collision queries and movement response.
/// </summary>
public sealed class InteriorDeckSlabObstacleSnapshot
{
    public Guid VesselDesignId { get; }
    public int VesselDesignRevision { get; }
    public int ArrangementRevision { get; }
    public string DeckId { get; }
    public IReadOnlyList<StaticAabbObstacle> Obstacles { get; }

    internal InteriorDeckSlabObstacleSnapshot(
        Guid vesselDesignId,
        int vesselDesignRevision,
        int arrangementRevision,
        string deckId,
        IEnumerable<StaticAabbObstacle> obstacles)
    {
        VesselDesignId = vesselDesignId;
        VesselDesignRevision = vesselDesignRevision;
        ArrangementRevision = arrangementRevision;
        DeckId = deckId;
        Obstacles = new ReadOnlyCollection<StaticAabbObstacle>(obstacles.ToArray());
    }
}

public sealed record InteriorDeckSlabObstacleIssue(string Code, string Message);

public sealed record InteriorDeckSlabObstacleSnapshotResult(
    InteriorDeckSlabObstacleSnapshot? Snapshot,
    IReadOnlyList<InteriorDeckSlabObstacleIssue> Issues)
{
    public bool IsSuccess => Snapshot is not null && Issues.Count == 0;
}

/// <summary>
/// Projects compartment floor footprints into explicit deck floor and ceiling slab AABBs.
/// Orthogonal polygons are decomposed into non-overlapping plan rectangles. Angled footprints
/// and vertical openings fail closed; no deck footprint or hatch cutout is inferred.
/// </summary>
public static class InteriorDeckSlabObstacleSnapshotBuilder
{
    private readonly record struct PlanRectangle(decimal MinX, decimal MinY, decimal MaxX, decimal MaxY);

    public static InteriorDeckSlabObstacleSnapshotResult Build(
        InteriorArrangement arrangement,
        string deckId)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        if (string.IsNullOrWhiteSpace(deckId))
            return Failure("deck_slab.deck.required", "A deck identity is required.");

        var validation = InteriorArrangementValidator.Validate(arrangement);
        if (!validation.IsValid)
            return Failure("deck_slab.arrangement.invalid",
                "The supplied interior arrangement does not pass current validation.");

        var deck = arrangement.Decks.SingleOrDefault(item => item.Id == deckId);
        if (deck is null)
            return Failure("deck_slab.deck.missing", $"Deck '{deckId}' does not exist.");
        if (deck.PhysicsFrame is not { PlanUnitsToMetres: > 0m } frame)
            return Failure("deck_slab.physics_frame.required",
                $"Deck '{deckId}' requires an explicit Physics frame with positive plan-unit scale.");
        if (deck.CollisionProfile is not
            { FloorSlabThicknessMeters: > 0m, CeilingSlabThicknessMeters: > 0m } profile)
            return Failure("deck_slab.collision_profile.required",
                $"Deck '{deckId}' requires explicit positive floor and ceiling slab thicknesses.");

        var compartments = arrangement.Compartments
            .Where(item => item.DeckId == deckId)
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        if (compartments.Length == 0)
            return Failure("deck_slab.compartments.empty",
                $"Deck '{deckId}' has no compartment footprints to project.");

        var compartmentIds = compartments.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var allCompartments = arrangement.Compartments.ToDictionary(item => item.Id, StringComparer.Ordinal);
        foreach (var opening in arrangement.Openings)
        {
            var touchesDeck = (opening.FromCompartmentId is not null &&
                               compartmentIds.Contains(opening.FromCompartmentId)) ||
                              (opening.ToCompartmentId is not null &&
                               compartmentIds.Contains(opening.ToCompartmentId));
            if (!touchesDeck)
                continue;

            var crossDeck = opening.FromCompartmentId is not null &&
                            opening.ToCompartmentId is not null &&
                            allCompartments.TryGetValue(opening.FromCompartmentId, out var from) &&
                            allCompartments.TryGetValue(opening.ToCompartmentId, out var to) &&
                            from.DeckId != to.DeckId;
            var verticalAccess = opening.Kind is OpeningKind.Stair or OpeningKind.Ladder or OpeningKind.Lift;
            if (crossDeck || verticalAccess)
                return Failure("deck_slab.opening.vertical_unsupported",
                    $"Opening '{opening.Id}' requires an explicit vertical slab cutout, which is not represented by the current arrangement contract.");
        }

        var obstacles = new List<StaticAabbObstacle>();
        foreach (var compartment in compartments)
        {
            if (!TryDecomposeOrthogonalFootprint(compartment, out var rectangles))
                return Failure("deck_slab.footprint.not_orthogonal",
                    $"Compartment '{compartment.Id}' has a zero-length or angled boundary; v1 slab projection accepts only valid orthogonal footprints.");

            var floorBottom = deck.ElevationMeters - profile.FloorSlabThicknessMeters;
            var floorTop = deck.ElevationMeters;
            var ceilingBottom = deck.ElevationMeters + compartment.ClearHeightMeters;
            var ceilingTop = ceilingBottom + profile.CeilingSlabThicknessMeters;

            for (var index = 0; index < rectangles.Count; index++)
            {
                var rectangle = rectangles[index];
                obstacles.Add(CreateSlabObstacle(
                    $"deck:{deck.Id}:compartment:{compartment.Id}:floor:{index}",
                    rectangle, compartment.FloorBoundary[0].CoordinateSpaceId,
                    floorBottom, floorTop, frame));
                obstacles.Add(CreateSlabObstacle(
                    $"deck:{deck.Id}:compartment:{compartment.Id}:ceiling:{index}",
                    rectangle, compartment.FloorBoundary[0].CoordinateSpaceId,
                    ceilingBottom, ceilingTop, frame));
            }
        }

        return new(new InteriorDeckSlabObstacleSnapshot(
            arrangement.VesselDesignId, arrangement.VesselDesignRevision,
            arrangement.Revision, deckId, obstacles), Array.Empty<InteriorDeckSlabObstacleIssue>());
    }

    private static bool TryDecomposeOrthogonalFootprint(
        CompartmentDefinition compartment,
        out IReadOnlyList<PlanRectangle> rectangles)
    {
        var boundary = compartment.FloorBoundary;
        var result = new List<PlanRectangle>();
        rectangles = result;
        if (boundary.Count < 3)
            return false;

        for (var index = 0; index < boundary.Count; index++)
        {
            var start = boundary[index];
            var end = boundary[(index + 1) % boundary.Count];
            if ((start.X == end.X && start.Y == end.Y) ||
                (start.X != end.X && start.Y != end.Y))
                return false;
        }

        var levels = boundary.Select(point => point.Y).Distinct().OrderBy(value => value).ToArray();
        for (var level = 0; level < levels.Length - 1; level++)
        {
            var minY = levels[level];
            var maxY = levels[level + 1];
            if (maxY <= minY)
                continue;

            var midpoint = minY + (maxY - minY) / 2m;
            var intersections = new List<decimal>();
            for (var index = 0; index < boundary.Count; index++)
            {
                var start = boundary[index];
                var end = boundary[(index + 1) % boundary.Count];
                if (start.X == end.X &&
                    midpoint > Math.Min(start.Y, end.Y) &&
                    midpoint < Math.Max(start.Y, end.Y))
                    intersections.Add(start.X);
            }

            intersections.Sort();
            if (intersections.Count < 2 || intersections.Count % 2 != 0)
                return false;

            for (var index = 0; index < intersections.Count; index += 2)
            {
                var minX = intersections[index];
                var maxX = intersections[index + 1];
                if (maxX <= minX)
                    return false;
                result.Add(new PlanRectangle(minX, minY, maxX, maxY));
            }
        }

        return result.Count > 0;
    }

    private static StaticAabbObstacle CreateSlabObstacle(
        string obstacleId,
        PlanRectangle rectangle,
        string coordinateSpaceId,
        decimal bottomMeters,
        decimal topMeters,
        DeckPhysicsFrame frame)
    {
        var corners = new[]
        {
            new ArrangementPoint(coordinateSpaceId, rectangle.MinX, rectangle.MinY),
            new ArrangementPoint(coordinateSpaceId, rectangle.MaxX, rectangle.MinY),
            new ArrangementPoint(coordinateSpaceId, rectangle.MaxX, rectangle.MaxY),
            new ArrangementPoint(coordinateSpaceId, rectangle.MinX, rectangle.MaxY)
        };
        var points = corners
            .SelectMany(corner => new[]
            {
                frame.ToPhysicsPoint(corner, bottomMeters),
                frame.ToPhysicsPoint(corner, topMeters)
            })
            .ToArray();

        var bounds = new AxisAlignedBounds(
            (double)points.Min(point => point.X),
            (double)points.Min(point => point.Y),
            (double)points.Min(point => point.Z),
            (double)points.Max(point => point.X),
            (double)points.Max(point => point.Y),
            (double)points.Max(point => point.Z));
        return new StaticAabbObstacle(obstacleId, bounds);
    }

    private static InteriorDeckSlabObstacleSnapshotResult Failure(string code, string message) =>
        new(null, new ReadOnlyCollection<InteriorDeckSlabObstacleIssue>(
            new[] { new InteriorDeckSlabObstacleIssue(code, message) }));
}
