namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Authored pose of a typed assembly interface in its owning module-local frame.
/// This identifies the physical connection datum; it does not define mating
/// tolerances, contact, joint behavior, or prove that two interfaces align.
/// </summary>
public sealed record AssemblyInterfaceAnchor(
    string InterfaceId,
    double X,
    double Y,
    double Z,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit LengthUnit,
    AssemblyEvidence Evidence,
    string? EvidenceReference = null);

public sealed record AssemblyInterfaceAnchorSet(
    Guid AssemblyId,
    int AssemblyRevision,
    int AnchorRevision,
    IReadOnlyList<AssemblyInterfaceAnchor> Anchors);

public sealed record AssemblyInterfaceAnchorIssue(string Code, string Message);

public sealed record AssemblyInterfaceAnchorValidation(
    IReadOnlyList<AssemblyInterfaceAnchorIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates interface datum ownership and provenance against one exact assembly
/// revision. Anchor poses remain module-local until passed through the assembly
/// transform resolver; no implicit origin or inferred mating point is permitted.
/// </summary>
public static class AssemblyInterfaceAnchorValidator
{
    private const double QuaternionTolerance = 1e-6;

    public static AssemblyInterfaceAnchorValidation Validate(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(anchors);
        var issues = new List<AssemblyInterfaceAnchorIssue>();

        if (anchors.AssemblyId != assembly.Id ||
            anchors.AssemblyRevision != assembly.Revision ||
            anchors.AnchorRevision <= 0)
            issues.Add(new("assembly.interface-anchor.revision.mismatch",
                "Anchors must pin the exact assembly identity/revision and a positive anchor revision."));

        var interfaces = (assembly.Interfaces ?? [])
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.Id))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var anchor in anchors.Anchors ?? [])
        {
            if (anchor is null || string.IsNullOrWhiteSpace(anchor.InterfaceId) ||
                !seen.Add(anchor.InterfaceId))
            {
                issues.Add(new("assembly.interface-anchor.id.invalid",
                    "Each interface anchor needs one unique, non-empty interface identifier."));
                continue;
            }

            if (!interfaces.TryGetValue(anchor.InterfaceId, out var matches) ||
                matches.Length != 1)
                issues.Add(new("assembly.interface-anchor.interface.unresolved",
                    $"Anchor '{anchor.InterfaceId}' must resolve to exactly one assembly interface."));

            if (!double.IsFinite(anchor.X) || !double.IsFinite(anchor.Y) ||
                !double.IsFinite(anchor.Z) || !Enum.IsDefined(anchor.LengthUnit))
                issues.Add(new("assembly.interface-anchor.position.invalid",
                    $"Anchor '{anchor.InterfaceId}' needs finite coordinates and a supported length unit."));

            var norm = anchor.RotationX * anchor.RotationX +
                anchor.RotationY * anchor.RotationY + anchor.RotationZ * anchor.RotationZ +
                anchor.RotationW * anchor.RotationW;
            if (!double.IsFinite(norm) || Math.Abs(norm - 1d) > QuaternionTolerance)
                issues.Add(new("assembly.interface-anchor.orientation.invalid",
                    $"Anchor '{anchor.InterfaceId}' needs a finite normalized quaternion."));

            if (!Enum.IsDefined(anchor.Evidence) ||
                (anchor.Evidence == AssemblyEvidence.Imported &&
                 string.IsNullOrWhiteSpace(anchor.EvidenceReference)))
                issues.Add(new("assembly.interface-anchor.provenance.invalid",
                    $"Anchor '{anchor.InterfaceId}' needs valid evidence and an imported evidence reference."));
        }

        return new(issues);
    }
}
