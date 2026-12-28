namespace SingularityShipBuilder.Core.Hulls;

/// <summary>Arrangement of the primary buoyant hulls in a surface or underwater vessel.</summary>
public enum HullArrangement
{
    Monohull,
    Catamaran,
    Trimaran,
    Multihull
}

/// <summary>
/// Principal hull dimensions for a marine vessel. This is a design input, not a
/// hydrostatic, stability, resistance, or structural solution.
/// </summary>
public sealed record HullDefinition(
    Guid Id,
    string Name,
    int Revision,
    HullArrangement Arrangement,
    int HullCount,
    decimal LengthOverallMeters,
    decimal BeamOverallMeters,
    decimal? DesignDraftMeters,
    string? StructuralMaterialId = null)
{
    public static HullDefinition Create(
        string name,
        HullArrangement arrangement,
        int hullCount,
        decimal lengthOverallMeters,
        decimal beamOverallMeters,
        decimal? designDraftMeters = null,
        string? structuralMaterialId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new HullDefinition(Guid.NewGuid(), name.Trim(), 1, arrangement, hullCount,
            lengthOverallMeters, beamOverallMeters, designDraftMeters, structuralMaterialId);
    }

    public HullDefinition Revise(
        HullArrangement arrangement,
        int hullCount,
        decimal lengthOverallMeters,
        decimal beamOverallMeters,
        decimal? designDraftMeters,
        string? structuralMaterialId) =>
        this with
        {
            Revision = checked(Revision + 1),
            Arrangement = arrangement,
            HullCount = hullCount,
            LengthOverallMeters = lengthOverallMeters,
            BeamOverallMeters = beamOverallMeters,
            DesignDraftMeters = designDraftMeters,
            StructuralMaterialId = structuralMaterialId
        };
}

public sealed record HullDesignIssue(string Code, string Message);

public sealed record HullDesignAnalysis(
    decimal? LengthToBeamRatio,
    IReadOnlyList<HullDesignIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Checks principal hull inputs without claiming naval-architecture validation.</summary>
public static class HullDefinitionAnalyzer
{
    public static HullDesignAnalysis Analyze(HullDefinition hull)
    {
        ArgumentNullException.ThrowIfNull(hull);
        var issues = new List<HullDesignIssue>();

        if (string.IsNullOrWhiteSpace(hull.Name))
            issues.Add(new("hull.name.required", "A hull design must have a name."));
        if (!Enum.IsDefined(hull.Arrangement))
            issues.Add(new("hull.arrangement.invalid", "The hull arrangement is not recognized."));
        if (hull.LengthOverallMeters <= 0)
            issues.Add(new("hull.length.invalid", "Length overall must be greater than zero metres."));
        if (hull.BeamOverallMeters <= 0)
            issues.Add(new("hull.beam.invalid", "Beam overall must be greater than zero metres."));
        if (hull.DesignDraftMeters is < 0)
            issues.Add(new("hull.draft.invalid", "Design draft cannot be negative."));

        var expectedCount = hull.Arrangement switch
        {
            HullArrangement.Monohull => 1,
            HullArrangement.Catamaran => 2,
            HullArrangement.Trimaran => 3,
            HullArrangement.Multihull => -1,
            _ => 0
        };

        if (expectedCount == 0 || hull.HullCount <= 0 ||
            (expectedCount > 0 && hull.HullCount != expectedCount) ||
            (expectedCount == -1 && hull.HullCount < 2))
            issues.Add(new("hull.count.incompatible",
                $"Hull count {hull.HullCount} is incompatible with arrangement '{hull.Arrangement}'."));

        decimal? ratio = hull.LengthOverallMeters > 0 && hull.BeamOverallMeters > 0
            ? hull.LengthOverallMeters / hull.BeamOverallMeters
            : null;

        return new HullDesignAnalysis(ratio, issues);
    }
}
