namespace SingularityShipBuilder.Core.Structure;

/// <summary>A dimensionless factor applied to one explicit structural load case.</summary>
public sealed record StructuralLoadCaseFactor(string LoadCaseId, decimal Factor);

/// <summary>A linear combination of existing cases; it does not generate loads or calculate response.</summary>
public sealed record StructuralLoadCombination(string Id, string Name, IReadOnlyList<StructuralLoadCaseFactor> Factors);

/// <summary>Revision-pinned load combinations for one exact structural-model revision.</summary>
public sealed record StructuralLoadCombinationSet(
    Guid VesselDesignId, int VesselDesignRevision, int StructuralModelRevision, int Revision,
    IReadOnlyList<StructuralLoadCombination> Combinations)
{
    public static StructuralLoadCombinationSet Create(
        StructuralModel model, IEnumerable<StructuralLoadCombination>? combinations = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision, 1,
            (combinations ?? []).ToArray());
    }

    public StructuralLoadCombinationSet Revise(IEnumerable<StructuralLoadCombination> combinations) =>
        this with { Revision = checked(Revision + 1), Combinations = combinations.ToArray() };
}

public sealed record StructuralLoadCombinationIssue(string Code, string Message,
    string? CombinationId = null, string? LoadCaseId = null);
public sealed record StructuralLoadCombinationValidation(IReadOnlyList<StructuralLoadCombinationIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates source-case identity and factor consistency, not engineering load standards or response.</summary>
public static class StructuralLoadCombinationValidator
{
    public static StructuralLoadCombinationValidation Validate(
        StructuralModel model, StructuralLoadCombinationSet combinations)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(combinations);
        var issues = new List<StructuralLoadCombinationIssue>();

        if (combinations.VesselDesignId != model.VesselDesignId)
            issues.Add(new("structure.load-combination.design.identity.mismatch", "Load combinations belong to a different vessel-design identity."));
        if (combinations.VesselDesignRevision != model.VesselDesignRevision)
            issues.Add(new("structure.load-combination.design.revision.mismatch", "Load combinations target a different vessel-design revision."));
        if (combinations.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.load-combination.structure.revision.mismatch", "Load combinations target a different structural-model revision."));
        if (combinations.Revision <= 0)
            issues.Add(new("structure.load-combination.revision.invalid", "Load-combination-set revision must be positive."));
        if (combinations.Combinations is null)
        {
            issues.Add(new("structure.load-combination.items.missing", "A load-combination set must contain a combination collection."));
            return new(issues);
        }

        var loadCaseIds = model.LoadCases.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id))
            .Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var seenCombinationIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var combination in combinations.Combinations)
        {
            if (combination is null)
            {
                issues.Add(new("structure.load-combination.null", "A load-combination set cannot contain a null combination."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(combination.Id) || string.IsNullOrWhiteSpace(combination.Name))
                issues.Add(new("structure.load-combination.identity.invalid", "Every load combination needs an identifier and name."));
            else if (!seenCombinationIds.Add(combination.Id))
                issues.Add(new("structure.load-combination.duplicate", $"Load combination '{combination.Id}' is defined more than once."));

            if (combination.Factors is null || combination.Factors.Count == 0)
            {
                issues.Add(new("structure.load-combination.factors.empty", $"Load combination '{combination.Id}' must reference at least one load case."));
                continue;
            }

            var seenCases = new HashSet<string>(StringComparer.Ordinal);
            foreach (var factor in combination.Factors)
            {
                if (factor is null)
                {
                    issues.Add(new("structure.load-combination.factor.null", $"Load combination '{combination.Id}' contains a null factor.", combination.Id));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(factor.LoadCaseId) || !loadCaseIds.Contains(factor.LoadCaseId))
                    issues.Add(new("structure.load-combination.loadcase.unresolved",
                        $"Load combination '{combination.Id}' references missing load case '{factor.LoadCaseId}'.",
                        combination.Id, factor.LoadCaseId));

                if (factor.Factor == 0m)
                    issues.Add(new("structure.load-combination.factor.invalid",
                        $"Load combination '{combination.Id}' requires non-zero factors.", combination.Id, factor.LoadCaseId));

                if (!string.IsNullOrWhiteSpace(factor.LoadCaseId) && !seenCases.Add(factor.LoadCaseId))
                    issues.Add(new("structure.load-combination.loadcase.duplicate",
                        $"Load case '{factor.LoadCaseId}' occurs more than once in combination '{combination.Id}'.",
                        combination.Id, factor.LoadCaseId));
            }
        }

        return new(issues);
    }
}
