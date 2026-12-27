using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Arrangement;

/// <summary>A named deck-level reference plane in a vessel's local arrangement space.</summary>
public sealed record DeckDefinition(string Id, string Name, string CoordinateSpaceId, decimal ElevationMeters)
{
    /// <summary>Explicit arrangement-plan to Physics world-frame mapping; absent on legacy arrangements.</summary>
    public DeckPhysicsFrame? PhysicsFrame { get; init; }

    /// <summary>Authored physical construction dimensions required before this deck can produce collision geometry.</summary>
    public DeckCollisionProfile? CollisionProfile { get; init; }
}

/// <summary>
/// Explicit first-pass collision construction dimensions for one deck. These values are authored,
/// never inferred. This uniform deck profile is a v1 boundary; per-boundary construction remains future work.
/// </summary>
public sealed record DeckCollisionProfile(
    decimal WallThicknessMeters,
    decimal FloorSlabThicknessMeters,
    decimal CeilingSlabThicknessMeters);

/// <summary>A two-dimensional point in a named vessel arrangement coordinate space.</summary>
public sealed record ArrangementPoint(string CoordinateSpaceId, decimal X, decimal Y);

public enum CompartmentPurpose
{
    Accommodation,
    Bridge,
    Machinery,
    Electrical,
    DataCentre,
    Cargo,
    Workshop,
    Storage,
    Passage,
    Tank,
    Utility,
    Other
}

/// <summary>
/// A usable-space definition bounded by an authored floor-plan polygon and a clear height.
/// The boundary is descriptive geometry; it is not a watertight solid or a compliance result.
/// </summary>
public sealed record CompartmentDefinition(
    string Id,
    string Name,
    string DeckId,
    CompartmentPurpose Purpose,
    IReadOnlyList<ArrangementPoint> FloorBoundary,
    decimal ClearHeightMeters);

/// <summary>Operational role of a permanently installed crew interaction point.</summary>
public enum CrewStationRole
{
    Pilot, Operations, Engineering, Cargo, Science, Communications, Maintenance, Other
}

/// <summary>Stable compartment-mounted crew interaction point; runtime occupancy is separate.</summary>
public sealed record CrewStationDefinition(
    string Id, string Name, CrewStationRole Role, string CompartmentId,
    ArrangementPoint Position, decimal ElevationMeters, decimal InteractionRadiusMeters);

public enum OpeningKind
{
    Door,
    Hatch,
    Passage,
    Stair,
    Ladder,
    Lift,
    ServiceAccess,
    Other
}

/// <summary>
/// An authored connection opening between two compartments, or between one compartment
/// and the exterior. Position is expressed in the named arrangement coordinate space.
/// </summary>
public sealed record CompartmentOpening(
    string Id,
    string Name,
    OpeningKind Kind,
    string CoordinateSpaceId,
    decimal X,
    decimal Y,
    decimal ElevationMeters,
    decimal ClearWidthMeters,
    decimal ClearHeightMeters,
    string? FromCompartmentId,
    string? ToCompartmentId)
{
    /// <summary>
    /// Optional zero-based edge index on the From compartment floor boundary.
    /// The indexed edge runs from FloorBoundary[index] to FloorBoundary[index + 1].
    /// </summary>
    public int? FromBoundaryEdgeIndex { get; init; }

    /// <summary>
    /// Optional zero-based edge index on the To compartment floor boundary.
    /// The indexed edge runs from FloorBoundary[index] to FloorBoundary[index + 1].
    /// </summary>
    public int? ToBoundaryEdgeIndex { get; init; }
}

/// <summary>
/// Revisioned interior arrangement tied to one exact vessel-design revision.
/// It records deck planes, compartment floor outlines and access openings.
/// </summary>
public sealed record InteriorArrangement(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int Revision,
    IReadOnlyList<DeckDefinition> Decks,
    IReadOnlyList<CompartmentDefinition> Compartments,
    IReadOnlyList<CompartmentOpening> Openings)
{
    /// <summary>Installed crew stations authored against this arrangement revision.</summary>
    public IReadOnlyList<CrewStationDefinition> Stations { get; init; } = Array.Empty<CrewStationDefinition>();
    public static InteriorArrangement Create(
        Guid vesselDesignId,
        int vesselDesignRevision,
        IEnumerable<DeckDefinition>? decks = null,
        IEnumerable<CompartmentDefinition>? compartments = null,
        IEnumerable<CompartmentOpening>? openings = null,
        IEnumerable<CrewStationDefinition>? stations = null) =>
        new InteriorArrangement(vesselDesignId, vesselDesignRevision, 1,
            (decks ?? []).ToArray(),
            (compartments ?? []).ToArray(),
            (openings ?? []).ToArray())
        {
            Stations = (stations ?? []).ToArray()
        };

    public InteriorArrangement Revise(
        IEnumerable<DeckDefinition> decks,
        IEnumerable<CompartmentDefinition> compartments,
        IEnumerable<CompartmentOpening> openings,
        IEnumerable<CrewStationDefinition>? stations = null) =>
        this with
        {
            Revision = checked(Revision + 1),
            Decks = decks.ToArray(),
            Compartments = compartments.ToArray(),
            Openings = openings.ToArray(),
            Stations = (stations ?? Stations).ToArray()
        };
}

public sealed record InteriorArrangementIssue(string Code, string Message);

public sealed record InteriorArrangementValidation(IReadOnlyList<InteriorArrangementIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates authored arrangement identity, references, dimensions and basic planar geometry.
/// Its exact-decimal polygon checks are not a tolerance-aware CAD topology kernel. It does not
/// perform 3D collision, accessibility, fire, escape, stability, structural, habitability
/// or regulatory analysis.
/// </summary>
public static class InteriorArrangementValidator
{
    public static InteriorArrangementValidation Validate(ShipDesign design, InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);
        var baseValidation = Validate(arrangement);
        var issues = baseValidation.Issues.ToList();
        if (arrangement.VesselDesignId != design.Id)
            issues.Add(new("arrangement.design.identity.mismatch",
                "Interior arrangement belongs to a different vessel-design identity."));
        if (arrangement.VesselDesignRevision != design.Revision)
            issues.Add(new("arrangement.design.revision.mismatch",
                $"Interior arrangement targets vessel-design revision {arrangement.VesselDesignRevision}, but the supplied design is revision {design.Revision}."));
        return new InteriorArrangementValidation(issues);
    }

    public static InteriorArrangementValidation Validate(InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        var issues = new List<InteriorArrangementIssue>();

        if (arrangement.VesselDesignId == Guid.Empty)
            issues.Add(new("arrangement.design.id.required", "A vessel design identity is required."));
        if (arrangement.VesselDesignRevision <= 0 || arrangement.Revision <= 0)
            issues.Add(new("arrangement.revision.invalid", "Design and arrangement revisions must be positive."));

        AddDuplicateIssues(arrangement.Decks.Select(x => x.Id), "arrangement.deck.duplicate", issues);
        AddDuplicateIssues(arrangement.Compartments.Select(x => x.Id), "arrangement.compartment.duplicate", issues);
        AddDuplicateIssues(arrangement.Openings.Select(x => x.Id), "arrangement.opening.duplicate", issues);
        AddDuplicateIssues(arrangement.Stations.Select(x => x.Id), "arrangement.station.duplicate", issues);

        var decks = arrangement.Decks
            .Where(x => !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
        var compartments = arrangement.Compartments
            .Where(x => !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);

        foreach (var deck in arrangement.Decks)
        {
            if (string.IsNullOrWhiteSpace(deck.Id) || string.IsNullOrWhiteSpace(deck.Name) ||
                string.IsNullOrWhiteSpace(deck.CoordinateSpaceId))
                issues.Add(new("arrangement.deck.identity.invalid", $"Deck '{deck.Id}' needs an id, name and coordinate-space identity."));
            if (deck.CollisionProfile is { } collisionProfile &&
                (collisionProfile.WallThicknessMeters <= 0m ||
                 collisionProfile.FloorSlabThicknessMeters <= 0m ||
                 collisionProfile.CeilingSlabThicknessMeters <= 0m))
                issues.Add(new("arrangement.deck.collision_profile.dimensions.invalid",
                    $"Deck '{deck.Id}' collision profile requires positive wall, floor-slab and ceiling-slab thicknesses."));

            if (deck.PhysicsFrame is { } frame)
            {
                if (frame.PlanUnitsToMetres is not > 0m)
                    issues.Add(new("arrangement.deck.physics_frame.scale.invalid",
                        $"Deck '{deck.Id}' Physics frame requires an explicitly authored positive plan-units-to-metres scale."));
                if (string.IsNullOrWhiteSpace(frame.CoordinateSpaceId) ||
                    frame.CoordinateSpaceId != deck.CoordinateSpaceId)
                    issues.Add(new("arrangement.deck.physics_frame.coordinate_space_mismatch",
                        $"Deck '{deck.Id}' Physics frame must identify coordinate space '{deck.CoordinateSpaceId}'."));
                if (!Enum.IsDefined(frame.PlanXAxisDirection) || !Enum.IsDefined(frame.PlanYAxisDirection))
                    issues.Add(new("arrangement.deck.physics_frame.axis.invalid",
                        $"Deck '{deck.Id}' Physics frame uses an unknown plan-axis direction."));
                else if (DeckPhysicsFrame.UsesSameWorldAxis(frame.PlanXAxisDirection, frame.PlanYAxisDirection))
                    issues.Add(new("arrangement.deck.physics_frame.axes.not_orthogonal",
                        $"Deck '{deck.Id}' plan X and Y axes must map to different Physics world axes."));
            }
        }

        foreach (var compartment in arrangement.Compartments)
        {
            if (string.IsNullOrWhiteSpace(compartment.Id) || string.IsNullOrWhiteSpace(compartment.Name))
                issues.Add(new("arrangement.compartment.identity.invalid", $"Compartment '{compartment.Id}' needs an id and name."));
            if (!decks.TryGetValue(compartment.DeckId, out var deck))
                issues.Add(new("arrangement.compartment.deck.missing", $"Compartment '{compartment.Id}' references missing deck '{compartment.DeckId}'."));
            if (!Enum.IsDefined(compartment.Purpose))
                issues.Add(new("arrangement.compartment.purpose.invalid", $"Compartment '{compartment.Id}' has an unknown purpose."));
            if (compartment.ClearHeightMeters <= 0)
                issues.Add(new("arrangement.compartment.height.invalid", $"Compartment '{compartment.Id}' clear height must be greater than zero metres."));
            if (compartment.FloorBoundary.Count < 3 ||
                compartment.FloorBoundary.Distinct().Count() != compartment.FloorBoundary.Count)
                issues.Add(new("arrangement.compartment.boundary.invalid", $"Compartment '{compartment.Id}' needs at least three distinct floor-boundary points."));
            if (deck is not null && compartment.FloorBoundary.Any(point =>
                    point.CoordinateSpaceId != deck.CoordinateSpaceId))
                issues.Add(new("arrangement.compartment.frame.mismatch", $"Compartment '{compartment.Id}' boundary points must use deck '{deck.Id}' coordinate space."));
        }

        foreach (var compartment in arrangement.Compartments)
        {
            if (compartment.FloorBoundary.Count >= 3)
            {
                if (SignedDoubleArea(compartment.FloorBoundary) == 0)
                    issues.Add(new("arrangement.compartment.boundary.area.zero",
                        $"Compartment '{compartment.Id}' floor boundary must enclose a non-zero area."));
                if (HasSelfIntersection(compartment.FloorBoundary))
                    issues.Add(new("arrangement.compartment.boundary.self_intersection",
                        $"Compartment '{compartment.Id}' floor boundary must not self-intersect."));
            }
        }

        var validCompartments = arrangement.Compartments
            .Where(compartment => compartment.FloorBoundary.Count >= 3 &&
                                  decks.ContainsKey(compartment.DeckId))
            .ToArray();
        for (var i = 0; i < validCompartments.Length; i++)
        {
            for (var j = i + 1; j < validCompartments.Length; j++)
            {
                var first = validCompartments[i];
                var second = validCompartments[j];
                if (first.DeckId == second.DeckId &&
                    first.FloorBoundary.All(point => point.CoordinateSpaceId == second.FloorBoundary[0].CoordinateSpaceId) &&
                    PolygonsOverlap(first.FloorBoundary, second.FloorBoundary))
                    issues.Add(new("arrangement.compartment.overlap",
                        $"Compartments '{first.Id}' and '{second.Id}' overlap on deck '{first.DeckId}'."));
            }
        }

        foreach (var station in arrangement.Stations)
        {
            if (string.IsNullOrWhiteSpace(station.Id) || string.IsNullOrWhiteSpace(station.Name))
                issues.Add(new("arrangement.station.identity.invalid", $"Crew station '{station.Id}' needs an id and name."));
            if (!Enum.IsDefined(station.Role))
                issues.Add(new("arrangement.station.role.invalid", $"Crew station '{station.Id}' has an unknown role."));
            if (station.InteractionRadiusMeters <= 0)
                issues.Add(new("arrangement.station.interaction_radius.invalid", $"Crew station '{station.Id}' interaction radius must be greater than zero metres."));
            if (!compartments.TryGetValue(station.CompartmentId, out var stationCompartment))
            {
                issues.Add(new("arrangement.station.compartment.missing", $"Crew station '{station.Id}' references missing compartment '{station.CompartmentId}'."));
                continue;
            }
            if (!decks.TryGetValue(stationCompartment.DeckId, out var stationDeck))
                continue;
            if (station.Position.CoordinateSpaceId != stationDeck.CoordinateSpaceId)
                issues.Add(new("arrangement.station.frame.mismatch", $"Crew station '{station.Id}' position must use compartment '{stationCompartment.Id}' coordinate space."));
            else if (stationCompartment.FloorBoundary.Count >= 3 &&
                     !IsStrictlyInside(station.Position, stationCompartment.FloorBoundary))
                issues.Add(new("arrangement.station.position.outside_compartment", $"Crew station '{station.Id}' position must be inside compartment '{stationCompartment.Id}'."));
            if (station.ElevationMeters < stationDeck.ElevationMeters ||
                station.ElevationMeters > stationDeck.ElevationMeters + stationCompartment.ClearHeightMeters)
                issues.Add(new("arrangement.station.elevation.outside_compartment", $"Crew station '{station.Id}' elevation must lie within compartment '{stationCompartment.Id}' clear height."));
        }

        foreach (var opening in arrangement.Openings)
        {
            if (string.IsNullOrWhiteSpace(opening.Id) || string.IsNullOrWhiteSpace(opening.Name) ||
                string.IsNullOrWhiteSpace(opening.CoordinateSpaceId))
                issues.Add(new("arrangement.opening.identity.invalid", $"Opening '{opening.Id}' needs an id, name and coordinate-space identity."));
            if (!Enum.IsDefined(opening.Kind))
                issues.Add(new("arrangement.opening.kind.invalid", $"Opening '{opening.Id}' has an unknown kind."));
            if (opening.ClearWidthMeters <= 0 || opening.ClearHeightMeters <= 0)
                issues.Add(new("arrangement.opening.dimensions.invalid", $"Opening '{opening.Id}' clear width and height must be greater than zero metres."));
            if (string.IsNullOrWhiteSpace(opening.FromCompartmentId) &&
                string.IsNullOrWhiteSpace(opening.ToCompartmentId))
                issues.Add(new("arrangement.opening.endpoint.required", $"Opening '{opening.Id}' must connect a compartment to another compartment or the exterior."));
            if (opening.FromCompartmentId is not null && opening.FromCompartmentId == opening.ToCompartmentId)
                issues.Add(new("arrangement.opening.endpoint.same", $"Opening '{opening.Id}' cannot connect a compartment to itself."));
            if (opening.FromCompartmentId is not null && !compartments.ContainsKey(opening.FromCompartmentId))
                issues.Add(new("arrangement.opening.from.missing", $"Opening '{opening.Id}' references missing compartment '{opening.FromCompartmentId}'."));
            if (opening.ToCompartmentId is not null && !compartments.ContainsKey(opening.ToCompartmentId))
                issues.Add(new("arrangement.opening.to.missing", $"Opening '{opening.Id}' references missing compartment '{opening.ToCompartmentId}'."));

            if (opening.FromCompartmentId is null && opening.FromBoundaryEdgeIndex is not null)
                issues.Add(new("arrangement.opening.from.edge.endpoint_missing",
                    $"Opening '{opening.Id}' cannot identify a From boundary edge without a From compartment."));
            if (opening.ToCompartmentId is null && opening.ToBoundaryEdgeIndex is not null)
                issues.Add(new("arrangement.opening.to.edge.endpoint_missing",
                    $"Opening '{opening.Id}' cannot identify a To boundary edge without a To compartment."));

            foreach (var endpoint in new[]
                     {
                         (CompartmentId: opening.FromCompartmentId, BoundaryEdgeIndex: opening.FromBoundaryEdgeIndex, Side: "From"),
                         (CompartmentId: opening.ToCompartmentId, BoundaryEdgeIndex: opening.ToBoundaryEdgeIndex, Side: "To")
                     }.Where(item => item.CompartmentId is not null))
            {
                if (!compartments.TryGetValue(endpoint.CompartmentId!, out var endpointCompartment))
                    continue;

                if (decks.TryGetValue(endpointCompartment.DeckId, out var endpointDeck) &&
                    opening.CoordinateSpaceId != endpointDeck.CoordinateSpaceId)
                    issues.Add(new("arrangement.opening.frame.mismatch",
                        $"Opening '{opening.Id}' must use the coordinate space of connected compartment '{endpointCompartment.Id}' until cross-deck transforms are defined."));

                if (endpointCompartment.FloorBoundary.Count >= 3 &&
                    endpointCompartment.FloorBoundary.All(point => point.CoordinateSpaceId == opening.CoordinateSpaceId) &&
                    !PointOnBoundary(opening.X, opening.Y, endpointCompartment.FloorBoundary))
                    issues.Add(new("arrangement.opening.boundary.mismatch",
                        $"Opening '{opening.Id}' must be anchored to the floor-boundary edge of connected compartment '{endpointCompartment.Id}'."));

                if (endpoint.BoundaryEdgeIndex is int edgeIndex)
                {
                    var boundary = endpointCompartment.FloorBoundary;
                    if (edgeIndex < 0 || edgeIndex >= boundary.Count)
                    {
                        issues.Add(new($"arrangement.opening.{endpoint.Side.ToLowerInvariant()}.edge.index.invalid",
                            $"Opening '{opening.Id}' {endpoint.Side} boundary-edge index {edgeIndex} is outside compartment '{endpointCompartment.Id}' boundary."));
                    }
                    else
                    {
                        var anchor = new ArrangementPoint(opening.CoordinateSpaceId, opening.X, opening.Y);
                        var edgeStart = boundary[edgeIndex];
                        var edgeEnd = boundary[(edgeIndex + 1) % boundary.Count];
                        if (!IsOnSegment(edgeStart, edgeEnd, anchor))
                            issues.Add(new($"arrangement.opening.{endpoint.Side.ToLowerInvariant()}.edge.mismatch",
                                $"Opening '{opening.Id}' anchor must lie on the explicitly selected {endpoint.Side} boundary edge of compartment '{endpointCompartment.Id}'."));
                        else if (!OpeningSpanFitsBoundaryEdge(edgeStart, edgeEnd, anchor, opening.ClearWidthMeters))
                            issues.Add(new($"arrangement.opening.{endpoint.Side.ToLowerInvariant()}.edge.width.exceeds",
                                $"Opening '{opening.Id}' clear width must fit entirely within the explicitly selected {endpoint.Side} boundary edge of compartment '{endpointCompartment.Id}'."));
                    }
                }
            }
        }

        return new InteriorArrangementValidation(issues);
    }

    private static decimal SignedDoubleArea(IReadOnlyList<ArrangementPoint> polygon)
    {
        decimal area = 0m;
        for (var i = 0; i < polygon.Count; i++)
        {
            var current = polygon[i];
            var next = polygon[(i + 1) % polygon.Count];
            area += current.X * next.Y - next.X * current.Y;
        }
        return area;
    }

    private static bool HasSelfIntersection(IReadOnlyList<ArrangementPoint> polygon)
    {
        for (var i = 0; i < polygon.Count; i++)
        {
            var iNext = (i + 1) % polygon.Count;
            for (var j = i + 1; j < polygon.Count; j++)
            {
                var jNext = (j + 1) % polygon.Count;
                if (i == j || iNext == j || jNext == i)
                    continue;
                if (SegmentsProperlyIntersect(polygon[i], polygon[iNext], polygon[j], polygon[jNext]))
                    return true;
            }
        }
        return false;
    }

    private static bool PolygonsOverlap(
        IReadOnlyList<ArrangementPoint> first,
        IReadOnlyList<ArrangementPoint> second)
    {
        for (var i = 0; i < first.Count; i++)
        {
            var a1 = first[i];
            var a2 = first[(i + 1) % first.Count];
            for (var j = 0; j < second.Count; j++)
            {
                var b1 = second[j];
                var b2 = second[(j + 1) % second.Count];
                if (SegmentsProperlyIntersect(a1, a2, b1, b2))
                    return true;
            }
        }
        for (var i = 0; i < first.Count; i++)
        {
            var a = first[i];
            var b = first[(i + 1) % first.Count];
            var midpoint = new ArrangementPoint(a.CoordinateSpaceId,
                (a.X + b.X) / 2m, (a.Y + b.Y) / 2m);
            if (IsStrictlyInside(midpoint, second))
                return true;
        }

        for (var i = 0; i < second.Count; i++)
        {
            var a = second[i];
            var b = second[(i + 1) % second.Count];
            var midpoint = new ArrangementPoint(a.CoordinateSpaceId,
                (a.X + b.X) / 2m, (a.Y + b.Y) / 2m);
            if (IsStrictlyInside(midpoint, first))
                return true;
        }

        return IsStrictlyInside(first[0], second) || IsStrictlyInside(second[0], first);
    }

    private static bool OpeningSpanFitsBoundaryEdge(
        ArrangementPoint edgeStart,
        ArrangementPoint edgeEnd,
        ArrangementPoint anchor,
        decimal clearWidthMeters)
    {
        var deltaX = edgeEnd.X - edgeStart.X;
        var deltaY = edgeEnd.Y - edgeStart.Y;
        var lengthSquared = deltaX * deltaX + deltaY * deltaY;
        if (lengthSquared <= 0m)
            return false;

        var anchorX = anchor.X - edgeStart.X;
        var anchorY = anchor.Y - edgeStart.Y;
        var projection = anchorX * deltaX + anchorY * deltaY;
        if (projection < 0m || projection > lengthSquared)
            return false;

        // Compare squared distances to avoid floating-point square roots in exact-decimal plan geometry.
        var halfWidthSquared = clearWidthMeters * clearWidthMeters / 4m;
        return projection * projection >= halfWidthSquared * lengthSquared &&
               (lengthSquared - projection) * (lengthSquared - projection) >= halfWidthSquared * lengthSquared;
    }

    private static bool PointOnBoundary(decimal x, decimal y, IReadOnlyList<ArrangementPoint> polygon)
    {
        var point = new ArrangementPoint(polygon[0].CoordinateSpaceId, x, y);
        for (var i = 0; i < polygon.Count; i++)
            if (IsOnSegment(polygon[i], polygon[(i + 1) % polygon.Count], point))
                return true;
        return false;
    }

    private static bool IsStrictlyInside(ArrangementPoint point, IReadOnlyList<ArrangementPoint> polygon)
    {
        if (PointOnBoundary(point.X, point.Y, polygon))
            return false;
        var inside = false;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private static bool SegmentsProperlyIntersect(
        ArrangementPoint a, ArrangementPoint b, ArrangementPoint c, ArrangementPoint d)
    {
        var abC = Cross(a, b, c);
        var abD = Cross(a, b, d);
        var cdA = Cross(c, d, a);
        var cdB = Cross(c, d, b);
        return ((abC > 0 && abD < 0) || (abC < 0 && abD > 0)) &&
               ((cdA > 0 && cdB < 0) || (cdA < 0 && cdB > 0));
    }

    private static decimal Cross(ArrangementPoint a, ArrangementPoint b, ArrangementPoint c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool IsOnSegment(ArrangementPoint a, ArrangementPoint b, ArrangementPoint point) =>
        Cross(a, b, point) == 0m &&
        point.X >= Math.Min(a.X, b.X) && point.X <= Math.Max(a.X, b.X) &&
        point.Y >= Math.Min(a.Y, b.Y) && point.Y <= Math.Max(a.Y, b.Y);

    private static void AddDuplicateIssues(
        IEnumerable<string> ids,
        string code,
        ICollection<InteriorArrangementIssue> issues)
    {
        foreach (var duplicate in ids.Where(id => !string.IsNullOrWhiteSpace(id))
                     .GroupBy(id => id, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1)
                     .Select(group => group.Key))
            issues.Add(new(code, $"Identifier '{duplicate}' is used more than once."));
    }
}
