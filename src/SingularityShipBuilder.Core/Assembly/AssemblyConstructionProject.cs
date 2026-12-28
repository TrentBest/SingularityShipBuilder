namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Lifecycle of a planned assembly build. This records project intent and evidence;
/// it does not reserve inventory, schedule work, execute construction or create a world entity.
/// </summary>
public enum AssemblyConstructionProjectStatus
{
    Proposed,
    Planned,
    UnderConstruction,
    Commissioned
}

/// <summary>
/// A revisioned handoff from an exact engineering package to a construction project.
/// Every transition requires explicit evidence and advances the project revision.
/// </summary>
public sealed record AssemblyConstructionProject(
    Guid Id,
    string Name,
    int Revision,
    Guid AssemblyDesignId,
    int AssemblyDesignRevision,
    Guid EngineeringPackageId,
    int EngineeringPackageRevision,
    AssemblyConstructionProjectStatus Status,
    string? FacilityId,
    Guid? ConstructionPlanId,
    int? ConstructionPlanRevision,
    string? AuthorizationEvidenceReference,
    string? CompletionEvidenceReference,
    string? AcceptanceEvidenceReference)
{
    public static AssemblyConstructionProject Propose(
        string name,
        AssemblyDesign assembly,
        AssemblyEngineeringPackage package)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(package);
        return new(Guid.NewGuid(), name.Trim(), 1, assembly.Id, assembly.Revision,
            package.Id, package.Revision, AssemblyConstructionProjectStatus.Proposed,
            null, null, null, null, null, null);
    }

    /// <summary>
    /// Records a plan produced by the construction-planning domain. The plan is
    /// referenced by identity/revision; this method does not validate its contents.
    /// </summary>
    public AssemblyConstructionProject Plan(
        string facilityId,
        Guid constructionPlanId,
        int constructionPlanRevision)
    {
        RequireStatus(AssemblyConstructionProjectStatus.Proposed);
        ArgumentException.ThrowIfNullOrWhiteSpace(facilityId);
        if (constructionPlanId == Guid.Empty || constructionPlanRevision <= 0)
            throw new ArgumentException("A construction plan identity and positive revision are required.");
        return this with
        {
            Revision = checked(Revision + 1),
            Status = AssemblyConstructionProjectStatus.Planned,
            FacilityId = facilityId.Trim(),
            ConstructionPlanId = constructionPlanId,
            ConstructionPlanRevision = constructionPlanRevision
        };
    }

    /// <summary>Records explicit authorization to begin work against the pinned plan.</summary>
    public AssemblyConstructionProject BeginConstruction(string authorizationEvidenceReference)
    {
        RequireStatus(AssemblyConstructionProjectStatus.Planned);
        ArgumentException.ThrowIfNullOrWhiteSpace(authorizationEvidenceReference);
        return this with
        {
            Revision = checked(Revision + 1),
            Status = AssemblyConstructionProjectStatus.UnderConstruction,
            AuthorizationEvidenceReference = authorizationEvidenceReference.Trim()
        };
    }

    /// <summary>
    /// Records completion and acceptance evidence. It does not instantiate or mutate
    /// a persistent world entity; the owning experience host performs that handoff.
    /// </summary>
    public AssemblyConstructionProject Commission(
        string completionEvidenceReference,
        string acceptanceEvidenceReference)
    {
        RequireStatus(AssemblyConstructionProjectStatus.UnderConstruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(completionEvidenceReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptanceEvidenceReference);
        return this with
        {
            Revision = checked(Revision + 1),
            Status = AssemblyConstructionProjectStatus.Commissioned,
            CompletionEvidenceReference = completionEvidenceReference.Trim(),
            AcceptanceEvidenceReference = acceptanceEvidenceReference.Trim()
        };
    }

    private void RequireStatus(AssemblyConstructionProjectStatus expected)
    {
        if (Status != expected)
            throw new InvalidOperationException(
                $"Cannot perform this transition while project status is '{Status}'. Expected '{expected}'.");
    }
}

public sealed record AssemblyConstructionProjectIssue(string Code, string Message);

public sealed record AssemblyConstructionProjectValidation(
    IReadOnlyList<AssemblyConstructionProjectIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates lifecycle evidence and exact assembly/package pins. It does not fetch
/// the referenced plan or independently prove construction completion.
/// </summary>
public static class AssemblyConstructionProjectValidator
{
    public static AssemblyConstructionProjectValidation Validate(
        AssemblyConstructionProject project,
        AssemblyDesign assembly,
        AssemblyEngineeringPackage package)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(package);
        var issues = new List<AssemblyConstructionProjectIssue>();

        if (project.Id == Guid.Empty || string.IsNullOrWhiteSpace(project.Name) ||
            project.Revision <= 0 || !Enum.IsDefined(project.Status))
            issues.Add(new("assembly.project.identity.invalid",
                "Project identity, name, positive revision and valid status are required."));

        if (project.AssemblyDesignId != assembly.Id ||
            project.AssemblyDesignRevision != assembly.Revision ||
            project.EngineeringPackageId != package.Id ||
            project.EngineeringPackageRevision != package.Revision ||
            package.AssemblyDesignId != assembly.Id ||
            package.AssemblyDesignRevision != assembly.Revision)
            issues.Add(new("assembly.project.revision.pin.mismatch",
                "The project, package and supplied assembly must reference the exact same revisions."));

        if (project.Status >= AssemblyConstructionProjectStatus.Planned &&
            (string.IsNullOrWhiteSpace(project.FacilityId) ||
             !project.ConstructionPlanId.HasValue || project.ConstructionPlanId.Value == Guid.Empty ||
             project.ConstructionPlanRevision is null or <= 0))
            issues.Add(new("assembly.project.plan.missing",
                "A planned project must pin a facility and a positive construction-plan revision."));

        if (project.Status >= AssemblyConstructionProjectStatus.UnderConstruction &&
            string.IsNullOrWhiteSpace(project.AuthorizationEvidenceReference))
            issues.Add(new("assembly.project.authorization.missing",
                "An under-construction project must carry authorization evidence."));

        if (project.Status == AssemblyConstructionProjectStatus.Commissioned &&
            (string.IsNullOrWhiteSpace(project.CompletionEvidenceReference) ||
             string.IsNullOrWhiteSpace(project.AcceptanceEvidenceReference)))
            issues.Add(new("assembly.project.commissioning.evidence.missing",
                "A commissioned project must carry both completion and acceptance evidence."));

        return new(issues);
    }
}
