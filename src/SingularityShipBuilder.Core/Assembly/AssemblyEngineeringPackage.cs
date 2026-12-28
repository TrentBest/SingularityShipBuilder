namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Identifies an engineering discipline represented in a package. A package can
/// require only the disciplines appropriate to its assembly kind and design depth.
/// </summary>
public enum AssemblyDisciplineKind
{
    ShipDesign,
    Hull,
    InteriorArrangement,
    Structure,
    Propulsion,
    MissionSystems,
    Electrical,
    ControlsAndAutonomy,
    Manufacturing,
    Operations
}

/// <summary>
/// Pins one discipline record to an immutable source revision. OwnerDesignId and
/// OwnerDesignRevision explicitly associate discipline records that share a vessel
/// design baseline; they are not inferred from a filename or display name.
/// </summary>
public sealed record AssemblyDisciplineRevisionPin(
    AssemblyDisciplineKind Discipline,
    string RecordId,
    int Revision,
    string SourceRepository,
    string SourcePath,
    string SourceCommitSha,
    string? ModuleId = null,
    Guid? OwnerDesignId = null,
    int? OwnerDesignRevision = null);

/// <summary>
/// A revisioned package manifest that composes an assembly with exact discipline
/// record revisions. It is a reference contract, not proof that those records are
/// persisted, validated, compatible, solved or buildable.
/// </summary>
public sealed record AssemblyEngineeringPackage(
    Guid Id,
    string Name,
    int Revision,
    Guid AssemblyDesignId,
    int AssemblyDesignRevision,
    IReadOnlyList<AssemblyDisciplineKind> RequiredDisciplines,
    IReadOnlyList<AssemblyDisciplineRevisionPin> DisciplinePins)
{
    public static AssemblyEngineeringPackage Create(
        string name,
        AssemblyDesign assembly,
        IEnumerable<AssemblyDisciplineKind> requiredDisciplines,
        IEnumerable<AssemblyDisciplineRevisionPin>? disciplinePins = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(requiredDisciplines);
        return new(Guid.NewGuid(), name.Trim(), 1, assembly.Id, assembly.Revision,
            requiredDisciplines.Distinct().ToArray(), (disciplinePins ?? []).ToArray());
    }

    public AssemblyEngineeringPackage Revise(
        AssemblyDesign assembly,
        IEnumerable<AssemblyDisciplineKind> requiredDisciplines,
        IEnumerable<AssemblyDisciplineRevisionPin> disciplinePins) =>
        this with
        {
            Revision = checked(Revision + 1),
            AssemblyDesignId = assembly.Id,
            AssemblyDesignRevision = assembly.Revision,
            RequiredDisciplines = requiredDisciplines.Distinct().ToArray(),
            DisciplinePins = disciplinePins.ToArray()
        };
}

public sealed record AssemblyEngineeringPackageIssue(string Code, string Message);

public sealed record AssemblyEngineeringPackageValidation(
    IReadOnlyList<AssemblyEngineeringPackageIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Checks package-to-assembly identity and the shape/consistency of revision pins.
/// It does not load external records or assert that their source paths contain the
/// claimed record versions.
/// </summary>
public static class AssemblyEngineeringPackageValidator
{
    public static AssemblyEngineeringPackageValidation Validate(
        AssemblyEngineeringPackage package,
        AssemblyDesign assembly)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(assembly);
        var issues = new List<AssemblyEngineeringPackageIssue>();

        if (package.Id == Guid.Empty || string.IsNullOrWhiteSpace(package.Name) ||
            package.Revision <= 0 || package.AssemblyDesignId == Guid.Empty ||
            package.AssemblyDesignRevision <= 0)
            issues.Add(new("assembly.package.identity.invalid",
                "Package identity, name, positive revision and assembly revision pin are required."));

        if (package.AssemblyDesignId != assembly.Id ||
            package.AssemblyDesignRevision != assembly.Revision)
            issues.Add(new("assembly.package.assembly.pin.mismatch",
                "The package must pin the exact supplied assembly identity and revision."));

        if (!AssemblyDesignValidator.Validate(assembly).IsValid)
            issues.Add(new("assembly.package.assembly.invalid",
                "The referenced assembly must pass assembly identity and relationship validation."));

        var required = package.RequiredDisciplines ?? [];
        var pins = package.DisciplinePins ?? [];

        foreach (var discipline in required)
            if (!Enum.IsDefined(discipline))
                issues.Add(new("assembly.package.discipline.invalid",
                    $"Required discipline '{discipline}' is not recognized."));

        foreach (var duplicate in required.GroupBy(x => x).Where(x => x.Count() > 1))
            issues.Add(new("assembly.package.discipline.required.duplicate",
                $"Required discipline '{duplicate.Key}' is listed more than once."));

        if (pins.Any(pin => pin is null))
            issues.Add(new("assembly.package.pin.missing",
                "Discipline pin collections cannot contain null entries."));

        var validPins = pins.Where(pin => pin is not null).ToArray();
        foreach (var duplicate in validPins
            .GroupBy(pin => (pin.Discipline, pin.ModuleId))
            .Where(group => group.Count() > 1))
            issues.Add(new("assembly.package.pin.duplicate",
                $"Discipline '{duplicate.Key.Discipline}' has more than one revision pin for module '{duplicate.Key.ModuleId ?? "<assembly>"}'."));

        foreach (var pin in validPins)
        {
            if (!Enum.IsDefined(pin.Discipline) ||
                string.IsNullOrWhiteSpace(pin.RecordId) || pin.Revision <= 0 ||
                (pin.ModuleId is not null && !(assembly.Modules ?? []).Any(module => module is not null && module.Id == pin.ModuleId)) ||
                string.IsNullOrWhiteSpace(pin.SourceRepository) ||
                string.IsNullOrWhiteSpace(pin.SourcePath) ||
                !IsImmutableCommitSha(pin.SourceCommitSha))
                issues.Add(new("assembly.package.pin.invalid",
                    $"The '{pin.Discipline}' pin needs a record identity, positive revision, source repository/path and immutable commit SHA."));

            if (pin.OwnerDesignId.HasValue != pin.OwnerDesignRevision.HasValue ||
                pin.OwnerDesignId == Guid.Empty ||
                pin.OwnerDesignRevision is <= 0)
                issues.Add(new("assembly.package.pin.owner.invalid",
                    $"The '{pin.Discipline}' pin must provide a valid owner design identity and revision together, or omit both."));

        }

        foreach (var ownerGroup in validPins
            .Where(pin => pin.OwnerDesignId.HasValue && pin.OwnerDesignRevision.HasValue)
            .GroupBy(pin => pin.ModuleId, StringComparer.Ordinal))
        {
            var first = ownerGroup.First();
            if (ownerGroup.Any(pin =>
                pin.OwnerDesignId != first.OwnerDesignId ||
                pin.OwnerDesignRevision != first.OwnerDesignRevision))
                issues.Add(new("assembly.package.pin.owner.mismatch",
                    $"Discipline pins for module '{ownerGroup.Key ?? "<assembly>"}' must use the same owner-design identity and revision."));
        }

        return new(issues);
    }

    private static bool IsImmutableCommitSha(string? value) =>
        value is { Length: 40 or 64 } && value.All(Uri.IsHexDigit);
}

/// <summary>Reports absent required discipline references without fabricating records.</summary>
public sealed record AssemblyEngineeringPackageReadiness(
    IReadOnlyList<AssemblyDisciplineKind> MissingRequiredDisciplines)
{
    /// <summary>
    /// Optional assembly-design gaps included by the assembly-aware evaluator.
    /// Discipline-only evaluation leaves this null.
    /// </summary>
    public AssemblyDesignReadinessReport? AssemblyDesignReadiness { get; init; }

    public bool HasUnresolvedDisciplines => MissingRequiredDisciplines.Count > 0;

    public bool HasUnresolvedDesignInputs =>
        AssemblyDesignReadiness?.HasUnresolvedDesignInputs ?? false;

    public bool HasUnresolvedEngineeringInputs =>
        HasUnresolvedDisciplines || HasUnresolvedDesignInputs;
}

public static class AssemblyEngineeringPackageReadinessEvaluator
{
    public static AssemblyEngineeringPackageReadiness Evaluate(AssemblyEngineeringPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var pinned = (package.DisciplinePins ?? [])
            .Where(pin => pin is not null)
            .Select(pin => pin.Discipline)
            .ToHashSet();
        return new((package.RequiredDisciplines ?? [])
            .Where(discipline => !pinned.Contains(discipline))
            .Distinct()
            .OrderBy(discipline => discipline)
            .ToArray());
    }

    /// <summary>
    /// Combines package discipline coverage with the referenced assembly's design
    /// completeness report. This is a readiness summary, not a solver or buildability
    /// verdict; external discipline records still require their own resolution/validation.
    /// </summary>
    public static AssemblyEngineeringPackageReadiness Evaluate(
        AssemblyEngineeringPackage package,
        AssemblyDesign assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return Evaluate(package) with
        {
            AssemblyDesignReadiness = AssemblyDesignReadinessEvaluator.Evaluate(assembly)
        };
    }
}
