namespace SingularityShipBuilder.Core.Arrangement;

/// <summary>A named deck-level reference plane in a vessel's local arrangement space.</summary>
public sealed record DeckDefinition(string Id, string Name, string CoordinateSpaceId, decimal ElevationMeters);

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
    string? ToCompartmentId);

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
    public static InteriorArrangement Create(
        Guid vesselDesignId,
        int vesselDesignRevision,
        IEnumerable<DeckDefinition>? decks = null,
        IEnumerable<CompartmentDefinition>? compartments = null,
        IEnumerable<CompartmentOpening>? openings = null) =>
        new(vesselDesignId, vesselDesignRevision, 1,
            (decks ?? []).ToArray(),
            (compartments ?? []).ToArray(),
            (openings ?? []).ToArray());

    public InteriorArrangement Revise(
        IEnumerable<DeckDefinition> decks,
        IEnumerable<CompartmentDefinition> compartments,
        IEnumerable<CompartmentOpening> openings) =>
        this with
        {
            Revision = checked(Revision + 1),
            Decks = decks.ToArray(),
            Compartments = compartments.ToArray(),
            Openings = openings.ToArray()
        };
}

public sealed record InteriorArrangementIssue(string Code, string Message);

public sealed record InteriorArrangementValidation(IReadOnlyList<InteriorArrangementIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates authored arrangement identity, references and dimensional completeness.
/// It does not perform polygon intersection, collision, accessibility, fire, escape,
/// stability, structural, habitability or regulatory analysis.
/// </summary>
public static class InteriorArrangementValidator
{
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

            foreach (var endpointId in new[] { opening.FromCompartmentId, opening.ToCompartmentId }
                         .Where(id => id is not null))
            {
                if (compartments.TryGetValue(endpointId!, out var endpoint) &&
                    decks.TryGetValue(endpoint.DeckId, out var endpointDeck) &&
                    opening.CoordinateSpaceId != endpointDeck.CoordinateSpaceId)
                    issues.Add(new("arrangement.opening.frame.mismatch",
                        $"Opening '{opening.Id}' must use the coordinate space of connected compartment '{endpoint.Id}' until cross-deck transforms are defined."));
            }
        }

        return new InteriorArrangementValidation(issues);
    }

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
