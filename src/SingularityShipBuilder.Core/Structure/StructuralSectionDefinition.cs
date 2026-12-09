namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// Geometric section properties supplied by a named catalogue or engineering source.
/// Values are inputs, not material strength or member resistance calculations.
/// </summary>
public sealed record StructuralSectionDefinition(
    string Id,
    string Name,
    int Revision,
    decimal CrossSectionalAreaSquareMeters,
    decimal SecondMomentOfAreaAboutXMetresToFourth,
    decimal SecondMomentOfAreaAboutYMetresToFourth,
    decimal TorsionalConstantMetresToFourth,
    StructuralSectionEvidence Evidence,
    string? EvidenceReference = null);

public enum StructuralSectionEvidence
{
    UserSpecified,
    Imported,
    Assumed,
    Derived
}

public sealed record StructuralSectionValidation(IReadOnlyList<StructuralModelIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Checks section-property record completeness and provenance only. It does not derive
/// section properties, calculate section modulus, or determine strength or resistance.
/// </summary>
public static class StructuralSectionValidator
{
    public static StructuralSectionValidation Validate(StructuralSectionDefinition section)
    {
        ArgumentNullException.ThrowIfNull(section);
        var issues = new List<StructuralModelIssue>();

        if (string.IsNullOrWhiteSpace(section.Id) || string.IsNullOrWhiteSpace(section.Name))
            issues.Add(new("structure.section.identity.invalid", "A section needs an identifier and name."));
        if (section.Revision <= 0)
            issues.Add(new("structure.section.revision.invalid", "Section revision must be positive."));
        if (section.CrossSectionalAreaSquareMeters <= 0m)
            issues.Add(new("structure.section.area.invalid", "Cross-sectional area must be greater than zero square metres."));
        if (section.SecondMomentOfAreaAboutXMetresToFourth <= 0m ||
            section.SecondMomentOfAreaAboutYMetresToFourth <= 0m)
            issues.Add(new("structure.section.second-moment.invalid", "Both second moments of area must be greater than zero metres to the fourth."));
        if (section.TorsionalConstantMetresToFourth <= 0m)
            issues.Add(new("structure.section.torsion.invalid", "Torsional constant must be greater than zero metres to the fourth."));
        if (section.Evidence is StructuralSectionEvidence.Imported or StructuralSectionEvidence.Derived &&
            string.IsNullOrWhiteSpace(section.EvidenceReference))
            issues.Add(new("structure.section.provenance.missing", "Imported or derived section properties need an evidence reference."));

        return new StructuralSectionValidation(issues);
    }
}
