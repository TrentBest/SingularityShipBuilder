namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// Revisioned collection of section definitions available to one exact vessel structural model.
/// Each member's SectionDefinitionId must resolve to exactly one definition in this catalogue.
/// </summary>
public sealed record StructuralSectionCatalogue(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int StructuralModelRevision,
    int Revision,
    IReadOnlyList<StructuralSectionDefinition> Sections)
{
    public static StructuralSectionCatalogue Create(
        StructuralModel model,
        IEnumerable<StructuralSectionDefinition>? sections = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision, 1,
            (sections ?? []).ToArray());
    }

    public StructuralSectionCatalogue Revise(IEnumerable<StructuralSectionDefinition> sections) =>
        this with { Revision = checked(Revision + 1), Sections = sections.ToArray() };
}

public sealed record StructuralSectionCatalogueIssue(
    string Code,
    string Message,
    string? MemberId = null,
    string? SectionDefinitionId = null);

public sealed record StructuralSectionCatalogueValidation(
    IReadOnlyList<StructuralSectionCatalogueIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Resolves member section identifiers against one pinned catalogue and validates the referenced
/// geometric section inputs. It does not calculate section modulus, member resistance, stress,
/// buckling, strength or structural adequacy.
/// </summary>
public static class StructuralSectionCatalogueValidator
{
    public static StructuralSectionCatalogueValidation Validate(
        StructuralModel model,
        StructuralSectionCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(catalogue);

        var issues = new List<StructuralSectionCatalogueIssue>();
        if (catalogue.VesselDesignId != model.VesselDesignId)
            issues.Add(new("structure.section-catalogue.design.identity.mismatch",
                "Section catalogue belongs to a different vessel-design identity."));
        if (catalogue.VesselDesignRevision != model.VesselDesignRevision)
            issues.Add(new("structure.section-catalogue.design.revision.mismatch",
                "Section catalogue targets a different vessel-design revision."));
        if (catalogue.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.section-catalogue.structure.revision.mismatch",
                "Section catalogue targets a different structural-model revision."));
        if (catalogue.Revision <= 0)
            issues.Add(new("structure.section-catalogue.revision.invalid",
                "Section catalogue revision must be positive."));

        if (catalogue.Sections is null)
        {
            issues.Add(new("structure.section-catalogue.sections.missing",
                "A section catalogue must contain a section collection."));
            return new StructuralSectionCatalogueValidation(issues);
        }

        foreach (var section in catalogue.Sections)
        {
            if (section is null)
            {
                issues.Add(new("structure.section-catalogue.section.null",
                    "A section catalogue cannot contain a null definition."));
                continue;
            }

            foreach (var issue in StructuralSectionValidator.Validate(section).Issues)
                issues.Add(new(issue.Code, issue.Message, SectionDefinitionId: section.Id));
        }

        var definitions = catalogue.Sections
            .Where(section => section is not null && !string.IsNullOrWhiteSpace(section.Id))
            .GroupBy(section => section.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        foreach (var duplicate in definitions.Where(pair => pair.Value.Length > 1))
            issues.Add(new("structure.section-catalogue.section.duplicate",
                $"Section identifier '{duplicate.Key}' is defined more than once.",
                SectionDefinitionId: duplicate.Key));

        foreach (var member in model.Members)
        {
            if (string.IsNullOrWhiteSpace(member.SectionDefinitionId))
            {
                issues.Add(new("structure.section-catalogue.member.reference.missing",
                    $"Member '{member.Id}' has no section-definition reference.", member.Id));
                continue;
            }

            if (!definitions.TryGetValue(member.SectionDefinitionId, out var matches))
            {
                issues.Add(new("structure.section-catalogue.section.unresolved",
                    $"Member '{member.Id}' references unresolved section '{member.SectionDefinitionId}'.",
                    member.Id, member.SectionDefinitionId));
                continue;
            }

            if (matches.Length != 1)
                continue;

        }

        return new StructuralSectionCatalogueValidation(issues);
    }
}
