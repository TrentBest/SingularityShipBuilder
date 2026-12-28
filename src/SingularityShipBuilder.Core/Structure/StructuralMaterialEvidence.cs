namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// Mirrors the identity of a Physics-owned material-property profile. This is an adapter
/// boundary: Ship Builder stores the reference and does not become the material catalogue.
/// </summary>
public sealed record PhysicsMaterialProfileIdentity(
    string MaterialId,
    string MaterialVersion,
    string ProfileId,
    string ProfileVersion,
    string PhysicsSourceCommitSha,
    string? PhysicsPackageVersion = null);

/// <summary>Availability states preserved from Physics property evidence.</summary>
public enum PhysicsPropertyValueStatus
{
    Known,
    Unknown,
    NotApplicable,
    NotReportedBySource,
    OmittedFromProfile,
    OutOfModelRange
}

/// <summary>Evidence classes preserved from Physics property evidence.</summary>
public enum PhysicsPropertyEvidenceClass
{
    Measured,
    CriticallyEvaluated,
    Calculated,
    Estimated,
    Inferred,
    Illustrative
}

/// <summary>Condition metadata accompanying a Physics-owned property fact.</summary>
public sealed record PhysicsPropertyConditions(
    double? TemperatureKelvin = null,
    double? PressurePascals = null,
    string? Phase = null,
    string? Composition = null,
    string? Method = null,
    string? Notes = null,
    double? RelativeHumidityFraction = null);

/// <summary>Source attribution for one Physics-owned property fact.</summary>
public sealed record PhysicsPropertyProvenance(
    string SourceId,
    string SourceVersion,
    string SourceReference,
    string LicenseId,
    PhysicsPropertyEvidenceClass EvidenceClass);

/// <summary>
/// A transport snapshot of one Physics property fact. The adapter preserves explicit
/// unavailable states; it must never translate missing evidence into a numeric zero.
/// </summary>
public sealed record PhysicsMaterialPropertyFact(
    string MaterialId,
    string PropertyId,
    PhysicsPropertyValueStatus Status,
    double? MinimumValue,
    double? MaximumValue,
    string Unit,
    PhysicsPropertyConditions Conditions,
    double? Uncertainty,
    PhysicsPropertyProvenance Provenance);

/// <summary>
/// One resolved Physics material profile, pinned to exact material and profile versions.
/// Values remain Physics-owned evidence; this snapshot is not a local material database.
/// </summary>
public sealed record PhysicsMaterialProfileSnapshot(
    string StructuralMaterialReferenceId,
    PhysicsMaterialProfileIdentity Identity,
    IReadOnlyList<PhysicsMaterialPropertyFact> Properties);

/// <summary>
/// Versioned set of resolved material-profile snapshots for one exact structural-model revision.
/// </summary>
public sealed record StructuralMaterialEvidenceSet(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int StructuralModelRevision,
    int Revision,
    IReadOnlyList<PhysicsMaterialProfileSnapshot> Profiles)
{
    public static StructuralMaterialEvidenceSet Create(
        StructuralModel model,
        IEnumerable<PhysicsMaterialProfileSnapshot>? profiles = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision, 1,
            (profiles ?? []).ToArray());
    }

    public StructuralMaterialEvidenceSet Revise(
        IEnumerable<PhysicsMaterialProfileSnapshot> profiles) =>
        this with { Revision = checked(Revision + 1), Profiles = profiles.ToArray() };
}

public sealed record StructuralMaterialEvidenceIssue(
    string Code,
    string Message,
    string? StructuralMaterialReferenceId = null,
    string? PropertyId = null);

public sealed record StructuralMaterialEvidenceValidation(
    IReadOnlyList<StructuralMaterialEvidenceIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates identity, revision and evidence transport consistency only. It does not select
/// material values for a solver, match operating conditions, interpolate facts, or calculate
/// constitutive behavior, strength, resistance or structural adequacy.
/// </summary>
public static class StructuralMaterialEvidenceValidator
{
    public static StructuralMaterialEvidenceValidation Validate(
        StructuralModel model,
        StructuralMaterialEvidenceSet evidence)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(evidence);

        var issues = new List<StructuralMaterialEvidenceIssue>();
        if (evidence.VesselDesignId != model.VesselDesignId)
            issues.Add(new("structure.material-evidence.design.identity.mismatch",
                "Material evidence belongs to a different vessel-design identity."));
        if (evidence.VesselDesignRevision != model.VesselDesignRevision)
            issues.Add(new("structure.material-evidence.design.revision.mismatch",
                "Material evidence targets a different vessel-design revision."));
        if (evidence.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.material-evidence.structure.revision.mismatch",
                "Material evidence targets a different structural-model revision."));
        if (evidence.Revision <= 0)
            issues.Add(new("structure.material-evidence.revision.invalid",
                "Material evidence-set revision must be positive."));

        if (evidence.Profiles is null)
        {
            issues.Add(new("structure.material-evidence.profiles.missing",
                "A material evidence set must contain a profile collection."));
            return new StructuralMaterialEvidenceValidation(issues);
        }

        var requiredReferences = model.Members
            .Select(member => member.MaterialPropertyReferenceId)
            .Concat(model.Panels.Select(panel => panel.MaterialPropertyReferenceId))
            .Where(reference => !string.IsNullOrWhiteSpace(reference))
            .ToHashSet(StringComparer.Ordinal);

        var profilesByReference = evidence.Profiles
            .Where(profile => profile is not null &&
                !string.IsNullOrWhiteSpace(profile.StructuralMaterialReferenceId))
            .GroupBy(profile => profile.StructuralMaterialReferenceId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        foreach (var duplicate in profilesByReference.Where(pair => pair.Value.Length > 1))
            issues.Add(new("structure.material-evidence.profile.duplicate",
                $"More than one resolved profile was supplied for material reference '{duplicate.Key}'.",
                duplicate.Key));

        foreach (var reference in requiredReferences)
        {
            if (!profilesByReference.TryGetValue(reference, out var matches))
            {
                issues.Add(new("structure.material-evidence.profile.missing",
                    $"No Physics material-property profile was resolved for structural material reference '{reference}'.",
                    reference));
                continue;
            }

            if (matches.Length == 1)
                ValidateProfile(reference, matches[0], issues);
        }

        foreach (var reference in profilesByReference.Keys.Where(key => !requiredReferences.Contains(key)))
            issues.Add(new("structure.material-evidence.profile.unused",
                $"Resolved material profile '{reference}' is not referenced by this structural model.",
                reference));

        return new StructuralMaterialEvidenceValidation(issues);
    }

    private static void ValidateProfile(
        string reference,
        PhysicsMaterialProfileSnapshot profile,
        ICollection<StructuralMaterialEvidenceIssue> issues)
    {
        var identity = profile.Identity;
        if (identity is null ||
            string.IsNullOrWhiteSpace(identity.MaterialId) ||
            string.IsNullOrWhiteSpace(identity.MaterialVersion) ||
            string.IsNullOrWhiteSpace(identity.ProfileId) ||
            string.IsNullOrWhiteSpace(identity.ProfileVersion) ||
            !IsCommitSha(identity.PhysicsSourceCommitSha) ||
            (identity.PhysicsPackageVersion is not null &&
                string.IsNullOrWhiteSpace(identity.PhysicsPackageVersion)))
        {
            issues.Add(new("structure.material-evidence.identity.invalid",
                $"Material reference '{reference}' must resolve to a fully versioned Physics profile identity.",
                reference));
            return;
        }

        if (profile.Properties is null || profile.Properties.Count == 0)
        {
            issues.Add(new("structure.material-evidence.profile.empty",
                $"Material profile '{identity.ProfileId}' must contain at least one explicit property fact or availability state.",
                reference));
            return;
        }

        var seen = new HashSet<(string PropertyId, PhysicsPropertyConditions Conditions)>();
        foreach (var fact in profile.Properties)
        {
            if (fact is null)
            {
                issues.Add(new("structure.material-evidence.fact.null",
                    $"Material profile '{identity.ProfileId}' contains a null property fact.", reference));
                continue;
            }

            if (!string.Equals(fact.MaterialId, identity.MaterialId, StringComparison.Ordinal))
                issues.Add(new("structure.material-evidence.fact.subject.mismatch",
                    $"Property '{fact.PropertyId}' does not belong to the resolved material identity.",
                    reference, fact.PropertyId));

            if (!Enum.IsDefined(fact.Status) ||
                (fact.Provenance is not null && !Enum.IsDefined(fact.Provenance.EvidenceClass)))
                issues.Add(new("structure.material-evidence.fact.classification.invalid",
                    $"Property '{fact.PropertyId}' has an unknown status or evidence classification.",
                    reference, fact.PropertyId));

            var hasBounds = fact.MinimumValue is not null && fact.MaximumValue is not null;
            var boundsValid =
                (fact.MinimumValue is null || double.IsFinite(fact.MinimumValue.Value)) &&
                (fact.MaximumValue is null || double.IsFinite(fact.MaximumValue.Value)) &&
                (!hasBounds || fact.MinimumValue!.Value <= fact.MaximumValue!.Value);
            var statusMatchesBounds = fact.Status == PhysicsPropertyValueStatus.Known
                ? hasBounds
                : fact.MinimumValue is null && fact.MaximumValue is null;

            if (string.IsNullOrWhiteSpace(fact.PropertyId) ||
                string.IsNullOrWhiteSpace(fact.Unit) ||
                !boundsValid || !statusMatchesBounds ||
                (fact.Uncertainty is not null &&
                    (!double.IsFinite(fact.Uncertainty.Value) || fact.Uncertainty.Value < 0d)) ||
                fact.Conditions is null || !ConditionsAreValid(fact.Conditions) ||
                fact.Provenance is null || !ProvenanceIsValid(fact.Provenance))
                issues.Add(new("structure.material-evidence.fact.invalid",
                    $"Property '{fact.PropertyId}' has inconsistent status, bounds, units, conditions, uncertainty or provenance.",
                    reference, fact.PropertyId));

            if (fact.Conditions is not null &&
                !seen.Add((fact.PropertyId, fact.Conditions)))
                issues.Add(new("structure.material-evidence.fact.duplicate",
                    $"Property '{fact.PropertyId}' is repeated for the same declared conditions.",
                    reference, fact.PropertyId));
        }
    }

    private static bool IsCommitSha(string? value) =>
        value is not null && value.Length == 40 && value.All(Uri.IsHexDigit);

    private static bool ConditionsAreValid(PhysicsPropertyConditions conditions) =>
        (conditions.TemperatureKelvin is null ||
            (double.IsFinite(conditions.TemperatureKelvin.Value) && conditions.TemperatureKelvin.Value >= 0d)) &&
        (conditions.PressurePascals is null ||
            (double.IsFinite(conditions.PressurePascals.Value) && conditions.PressurePascals.Value >= 0d)) &&
        (conditions.RelativeHumidityFraction is null ||
            (double.IsFinite(conditions.RelativeHumidityFraction.Value) &&
                conditions.RelativeHumidityFraction.Value >= 0d &&
                conditions.RelativeHumidityFraction.Value <= 1d));

    private static bool ProvenanceIsValid(PhysicsPropertyProvenance provenance) =>
        !string.IsNullOrWhiteSpace(provenance.SourceId) &&
        !string.IsNullOrWhiteSpace(provenance.SourceVersion) &&
        !string.IsNullOrWhiteSpace(provenance.SourceReference) &&
        !string.IsNullOrWhiteSpace(provenance.LicenseId) &&
        Enum.IsDefined(provenance.EvidenceClass);
}
