namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// One interface datum expressed in assembly-root metres and root orientation.
/// Source retains the exact authored anchor and its evidence classification.
/// </summary>
public sealed record ResolvedAssemblyInterfaceAnchor(
    AssemblyInterfaceAnchor Source,
    string ModuleId,
    double XMetres,
    double YMetres,
    double ZMetres,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW);

public sealed record AssemblyInterfaceAnchorResolution(
    Guid AssemblyId,
    int AssemblyRevision,
    int AnchorRevision,
    IReadOnlyList<ResolvedAssemblyInterfaceAnchor> Resolved,
    IReadOnlyList<string> UnresolvedInterfaceIds,
    IReadOnlyList<string> IssueCodes)
{
    public bool IsComplete => UnresolvedInterfaceIds.Count == 0 && IssueCodes.Count == 0;
}

/// <summary>
/// Resolves explicitly authored module-local interface datums through the assembly
/// placement hierarchy. This produces measurable poses only; it does not evaluate
/// mating compatibility, tolerances, contact, collision, clearance or joint behavior.
/// </summary>
public static class AssemblyInterfaceAnchorResolver
{
    public static AssemblyInterfaceAnchorResolution Resolve(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(anchors);

        var issues = AssemblyDesignValidator.Validate(assembly).Issues
            .Select(issue => issue.Code)
            .Concat(AssemblyInterfaceAnchorValidator.Validate(assembly, anchors).Issues
                .Select(issue => issue.Code))
            .Concat(AssemblyPlacementValidator.Validate(assembly).Issues
                .Select(issue => issue.Code))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var interfaces = (assembly.Interfaces ?? [])
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.Id))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);

        var resolved = new List<ResolvedAssemblyInterfaceAnchor>();
        var unresolved = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var anchor in anchors.Anchors ?? [])
        {
            if (anchor is null || string.IsNullOrWhiteSpace(anchor.InterfaceId) ||
                !seen.Add(anchor.InterfaceId))
                continue;

            if (!interfaces.TryGetValue(anchor.InterfaceId, out var assemblyInterface))
            {
                unresolved.Add(anchor.InterfaceId);
                issues.Add("assembly.interface-anchor.interface.unresolved");
                continue;
            }

            if (!AssemblyGeometryResolver.TryResolveModuleLocalPose(
                assembly, assemblyInterface.ModuleId,
                anchor.X, anchor.Y, anchor.Z,
                anchor.RotationX, anchor.RotationY, anchor.RotationZ, anchor.RotationW,
                anchor.LengthUnit, out var pose))
            {
                unresolved.Add(anchor.InterfaceId);
                issues.Add("assembly.interface-anchor.pose.unresolved");
                continue;
            }

            resolved.Add(new(anchor, assemblyInterface.ModuleId,
                pose.XMetres, pose.YMetres, pose.ZMetres,
                pose.RotationX, pose.RotationY, pose.RotationZ, pose.RotationW));
        }

        return new(assembly.Id, assembly.Revision, anchors.AnchorRevision,
            resolved, unresolved.Order(StringComparer.Ordinal).ToArray(),
            issues.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
    }
}
