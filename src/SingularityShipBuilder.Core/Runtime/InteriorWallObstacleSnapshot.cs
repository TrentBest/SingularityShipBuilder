using System.Collections.ObjectModel;
using System.Globalization;
using TheSingularityWorkshop.Physics.Collision;
using SingularityShipBuilder.Core.Arrangement;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Immutable static wall-obstacle projection for one exact deck and interior-arrangement revision.
/// This is geometry data only; Physics owns collision queries and movement response.
/// </summary>
public sealed class InteriorWallObstacleSnapshot
{
    public Guid VesselDesignId { get; }
    public int VesselDesignRevision { get; }
    public int ArrangementRevision { get; }
    public string DeckId { get; }
    public IReadOnlyList<StaticAabbObstacle> Obstacles { get; }

    internal InteriorWallObstacleSnapshot(
        Guid vesselDesignId, int vesselDesignRevision, int arrangementRevision,
        string deckId, IEnumerable<StaticAabbObstacle> obstacles)
    {
        VesselDesignId = vesselDesignId;
        VesselDesignRevision = vesselDesignRevision;
        ArrangementRevision = arrangementRevision;
        DeckId = deckId;
        Obstacles = new ReadOnlyCollection<StaticAabbObstacle>(obstacles.ToArray());
    }
}

public sealed record InteriorWallObstacleIssue(string Code, string Message);

public sealed record InteriorWallObstacleSnapshotResult(
    InteriorWallObstacleSnapshot? Snapshot,
    IReadOnlyList<InteriorWallObstacleIssue> Issues)
{
    public bool IsSuccess => Snapshot is not null && Issues.Count == 0;
}

/// <summary>
/// Projects authored orthogonal compartment boundaries into identified static Physics AABBs.
/// Openings must pin their exact boundary edges. Shared edges are emitted once. No actor,
/// vessel pose, floor/ceiling slab, angled-wall approximation, or movement response is produced.
/// </summary>
public static class InteriorWallObstacleSnapshotBuilder
{
    private readonly record struct EdgeKey(decimal X1, decimal Y1, decimal X2, decimal Y2)
    {
        public static EdgeKey Create(ArrangementPoint a, ArrangementPoint b) =>
            a.X < b.X || (a.X == b.X && a.Y <= b.Y)
                ? new(a.X, a.Y, b.X, b.Y)
                : new(b.X, b.Y, a.X, a.Y);

        public string StableId =>
            string.Join("_", X1.ToString(CultureInfo.InvariantCulture),
                Y1.ToString(CultureInfo.InvariantCulture), X2.ToString(CultureInfo.InvariantCulture),
                Y2.ToString(CultureInfo.InvariantCulture));
    }

    private sealed record WallEdge(
        EdgeKey Key, ArrangementPoint Start, ArrangementPoint End,
        decimal BottomMeters, decimal TopMeters);

    private sealed record OpeningCutout(decimal Start, decimal End, decimal Bottom, decimal Top, string Id);

    public static InteriorWallObstacleSnapshotResult Build(
        InteriorArrangement arrangement, string deckId)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var issues = new List<InteriorWallObstacleIssue>();
        if (string.IsNullOrWhiteSpace(deckId))
            return Failure("wall_snapshot.deck.required", "A deck identity is required.");

        var validation = InteriorArrangementValidator.Validate(arrangement);
        if (!validation.IsValid)
            return Failure("wall_snapshot.arrangement.invalid",
                "The supplied interior arrangement does not pass current validation.");

        var deck = arrangement.Decks.SingleOrDefault(item => item.Id == deckId);
        if (deck is null)
            return Failure("wall_snapshot.deck.missing", $"Deck '{deckId}' does not exist.");

        if (deck.PhysicsFrame is not { PlanUnitsToMetres: > 0m } frame)
            return Failure("wall_snapshot.physics_frame.required",
                $"Deck '{deckId}' requires a complete Physics frame with positive plan-unit scale.");
        if (deck.CollisionProfile is not { WallThicknessMeters: > 0m } profile)
            return Failure("wall_snapshot.collision_profile.required",
                $"Deck '{deckId}' requires an explicit positive wall-thickness profile.");

        var compartments = arrangement.Compartments
            .Where(item => item.DeckId == deckId)
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        if (compartments.Length == 0)
            return Failure("wall_snapshot.compartments.empty",
                $"Deck '{deckId}' has no compartments to project.");

        var edges = new Dictionary<EdgeKey, WallEdge>();
        var compartmentEdges = new Dictionary<(string CompartmentId, int EdgeIndex), EdgeKey>();
        foreach (var compartment in compartments)
        {
            var boundary = compartment.FloorBoundary;
            for (var index = 0; index < boundary.Count; index++)
            {
                var start = boundary[index];
                var end = boundary[(index + 1) % boundary.Count];
                if (start.X == end.X && start.Y == end.Y)
                {
                    issues.Add(new("wall_snapshot.edge.zero_length",
                        $"Compartment '{compartment.Id}' boundary edge {index} has zero length."));
                    continue;
                }
                if (start.X != end.X && start.Y != end.Y)
                {
                    issues.Add(new("wall_snapshot.edge.not_orthogonal",
                        $"Compartment '{compartment.Id}' boundary edge {index} is angled; v1 wall projection accepts only axis-aligned edges."));
                    continue;
                }

                var key = EdgeKey.Create(start, end);
                compartmentEdges[(compartment.Id, index)] = key;
                var candidate = new WallEdge(key, start, end, deck.ElevationMeters,
                    deck.ElevationMeters + compartment.ClearHeightMeters);
                if (edges.TryGetValue(key, out var existing))
                {
                    if (existing.BottomMeters != candidate.BottomMeters ||
                        existing.TopMeters != candidate.TopMeters)
                        issues.Add(new("wall_snapshot.shared_wall.height_mismatch",
                            $"Compartments sharing boundary {key.StableId} disagree on wall height."));
                }
                else
                {
                    edges.Add(key, candidate);
                }
            }
        }

        // Exact shared edges are canonicalized by EdgeKey. Partial collinear overlaps are not:
        // emitting both would create duplicate, overlapping Physics obstacles. Until the projection
        // can split pinned openings across canonical sub-edges, reject these T-junctions explicitly.
        var edgeList = edges.Values.OrderBy(item => item.Key.StableId, StringComparer.Ordinal).ToArray();
        for (var firstIndex = 0; firstIndex < edgeList.Length; firstIndex++)
        {
            for (var secondIndex = firstIndex + 1; secondIndex < edgeList.Length; secondIndex++)
            {
                if (HasPartialCollinearOverlap(edgeList[firstIndex], edgeList[secondIndex]))
                    issues.Add(new("wall_snapshot.edge.partial_overlap_unsupported",
                        $"Boundary edges {edgeList[firstIndex].Key.StableId} and {edgeList[secondIndex].Key.StableId} partially overlap; v1 requires exact shared-edge segmentation."));
            }
        }
        if (issues.Count > 0)
            return new(null, new ReadOnlyCollection<InteriorWallObstacleIssue>(issues));

        var cutouts = edges.Keys.ToDictionary(key => key, _ => new List<OpeningCutout>());
        foreach (var opening in arrangement.Openings)
        {
            var fromOnDeck = opening.FromCompartmentId is not null &&
                compartments.Any(item => item.Id == opening.FromCompartmentId);
            var toOnDeck = opening.ToCompartmentId is not null &&
                compartments.Any(item => item.Id == opening.ToCompartmentId);
            if (!fromOnDeck && !toOnDeck)
                continue;

            if ((opening.FromCompartmentId is not null && !fromOnDeck) ||
                (opening.ToCompartmentId is not null && !toOnDeck))
            {
                issues.Add(new("wall_snapshot.opening.cross_deck_unsupported",
                    $"Opening '{opening.Id}' connects this deck to a compartment on another deck; cross-deck cutout projection is not supported."));
                continue;
            }

            EdgeKey? fromKey = null;
            EdgeKey? toKey = null;
            if (opening.FromCompartmentId is not null)
            {
                if (opening.FromBoundaryEdgeIndex is not int fromIndex ||
                    !compartmentEdges.TryGetValue((opening.FromCompartmentId, fromIndex), out var resolvedFrom))
                {
                    issues.Add(new("wall_snapshot.opening.edge_pin.required",
                        $"Opening '{opening.Id}' must pin a valid From boundary edge before wall projection."));
                    continue;
                }
                fromKey = resolvedFrom;
            }
            if (opening.ToCompartmentId is not null)
            {
                if (opening.ToBoundaryEdgeIndex is not int toIndex ||
                    !compartmentEdges.TryGetValue((opening.ToCompartmentId, toIndex), out var resolvedTo))
                {
                    issues.Add(new("wall_snapshot.opening.edge_pin.required",
                        $"Opening '{opening.Id}' must pin a valid To boundary edge before wall projection."));
                    continue;
                }
                toKey = resolvedTo;
            }
            if (fromKey is not null && toKey is not null && fromKey.Value != toKey.Value)
            {
                issues.Add(new("wall_snapshot.opening.edge_pair.mismatch",
                    $"Opening '{opening.Id}' does not identify the same shared boundary edge from both compartments."));
                continue;
            }

            var key = fromKey ?? toKey!.Value;
            var edge = edges[key];
            var isVerticalPlanEdge = edge.Start.X == edge.End.X;
            var anchor = isVerticalPlanEdge ? opening.Y : opening.X;
            var halfWidthPlan = opening.ClearWidthMeters / frame.PlanUnitsToMetres!.Value / 2m;
            var start = anchor - halfWidthPlan;
            var end = anchor + halfWidthPlan;
            var edgeMin = isVerticalPlanEdge
                ? Math.Min(edge.Start.Y, edge.End.Y)
                : Math.Min(edge.Start.X, edge.End.X);
            var edgeMax = isVerticalPlanEdge
                ? Math.Max(edge.Start.Y, edge.End.Y)
                : Math.Max(edge.Start.X, edge.End.X);
            var bottom = opening.ElevationMeters;
            var top = bottom + opening.ClearHeightMeters;
            if (start < edgeMin || end > edgeMax ||
                bottom < edge.BottomMeters || top > edge.TopMeters)
            {
                issues.Add(new("wall_snapshot.opening.clearance.outside_wall",
                    $"Opening '{opening.Id}' clear width or height exceeds its selected wall extent."));
                continue;
            }
            cutouts[key].Add(new OpeningCutout(start, end, bottom, top, opening.Id));
        }

        if (issues.Count > 0)
            return new(null, new ReadOnlyCollection<InteriorWallObstacleIssue>(issues));

        var obstacles = new List<StaticAabbObstacle>();
        foreach (var edge in edges.Values.OrderBy(item => item.Key.StableId, StringComparer.Ordinal))
        {
            var openings = cutouts[edge.Key].OrderBy(item => item.Start).ThenBy(item => item.End).ToArray();
            for (var index = 1; index < openings.Length; index++)
            {
                if (openings[index].Start < openings[index - 1].End)
                    issues.Add(new("wall_snapshot.opening.cutouts.overlap",
                        $"Openings '{openings[index - 1].Id}' and '{openings[index].Id}' overlap on one wall."));
            }
            if (issues.Count > 0)
                break;

            var edgeStart = edge.Start.X == edge.End.X
                ? Math.Min(edge.Start.Y, edge.End.Y)
                : Math.Min(edge.Start.X, edge.End.X);
            var edgeEnd = edge.Start.X == edge.End.X
                ? Math.Max(edge.Start.Y, edge.End.Y)
                : Math.Max(edge.Start.X, edge.End.X);
            var cursor = edgeStart;
            var part = 0;
            foreach (var opening in openings)
            {
                AddWallSegment(edge, cursor, opening.Start, edge.BottomMeters, edge.TopMeters, part++, obstacles, frame, profile.WallThicknessMeters);
                AddWallSegment(edge, opening.Start, opening.End, edge.BottomMeters, opening.Bottom, part++, obstacles, frame, profile.WallThicknessMeters);
                AddWallSegment(edge, opening.Start, opening.End, opening.Top, edge.TopMeters, part++, obstacles, frame, profile.WallThicknessMeters);
                cursor = opening.End;
            }
            AddWallSegment(edge, cursor, edgeEnd, edge.BottomMeters, edge.TopMeters, part, obstacles, frame, profile.WallThicknessMeters);
        }

        if (issues.Count > 0)
            return new(null, new ReadOnlyCollection<InteriorWallObstacleIssue>(issues));

        return new(new InteriorWallObstacleSnapshot(arrangement.VesselDesignId,
            arrangement.VesselDesignRevision, arrangement.Revision, deckId, obstacles),
            Array.Empty<InteriorWallObstacleIssue>());
    }

    private static bool HasPartialCollinearOverlap(WallEdge first, WallEdge second)
    {
        if (first.Key == second.Key)
            return false;

        if (first.Start.X == first.End.X &&
            second.Start.X == second.End.X &&
            first.Start.X == second.Start.X)
        {
            var firstMin = Math.Min(first.Start.Y, first.End.Y);
            var firstMax = Math.Max(first.Start.Y, first.End.Y);
            var secondMin = Math.Min(second.Start.Y, second.End.Y);
            var secondMax = Math.Max(second.Start.Y, second.End.Y);
            return Math.Max(firstMin, secondMin) < Math.Min(firstMax, secondMax);
        }

        if (first.Start.Y == first.End.Y &&
            second.Start.Y == second.End.Y &&
            first.Start.Y == second.Start.Y)
        {
            var firstMin = Math.Min(first.Start.X, first.End.X);
            var firstMax = Math.Max(first.Start.X, first.End.X);
            var secondMin = Math.Min(second.Start.X, second.End.X);
            var secondMax = Math.Max(second.Start.X, second.End.X);
            return Math.Max(firstMin, secondMin) < Math.Min(firstMax, secondMax);
        }

        return false;
    }

    private static void AddWallSegment(
        WallEdge edge, decimal alongStart, decimal alongEnd, decimal bottom, decimal top,
        int part, ICollection<StaticAabbObstacle> obstacles, DeckPhysicsFrame frame, decimal thickness)
    {
        if (alongEnd <= alongStart || top <= bottom)
            return;

        ArrangementPoint PointAt(decimal along) => edge.Start.X == edge.End.X
            ? new ArrangementPoint(edge.Start.CoordinateSpaceId, edge.Start.X, along)
            : new ArrangementPoint(edge.Start.CoordinateSpaceId, along, edge.Start.Y);

        var first = frame.ToPhysicsPoint(PointAt(alongStart), bottom);
        var second = frame.ToPhysicsPoint(PointAt(alongEnd), top);
        var half = (double)thickness / 2d;
        double minX, minY = Math.Min((double)bottom, (double)top), minZ;
        double maxX, maxY = Math.Max((double)bottom, (double)top), maxZ;
        if (first.X != second.X)
        {
            minX = Math.Min((double)first.X, (double)second.X);
            maxX = Math.Max((double)first.X, (double)second.X);
            minZ = (double)first.Z - half;
            maxZ = (double)first.Z + half;
        }
        else
        {
            minX = (double)first.X - half;
            maxX = (double)first.X + half;
            minZ = Math.Min((double)first.Z, (double)second.Z);
            maxZ = Math.Max((double)first.Z, (double)second.Z);
        }

        var id = $"deck:{edge.Key.StableId}:wall:{part}";
        obstacles.Add(new StaticAabbObstacle(id,
            new AxisAlignedBounds(minX, minY, minZ, maxX, maxY, maxZ)));
    }

    private static InteriorWallObstacleSnapshotResult Failure(string code, string message) =>
        new(null, new ReadOnlyCollection<InteriorWallObstacleIssue>(new[] { new InteriorWallObstacleIssue(code, message) }));
}
