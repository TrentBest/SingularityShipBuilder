namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Readiness result for a proposed work-cell attachment against one exact
/// analytic-geometry snapshot. Coverage is a prerequisite for spatial inspection;
/// it is not an alignment, clearance, collision or strength result.
/// </summary>
public sealed record AssemblyWorkCellGeometryReadiness(
    Guid AssemblyId,
    int AssemblyRevision,
    int GeometryRevision,
    string ParentInterfaceId,
    string ChildInterfaceId,
    IReadOnlyList<string> MissingGeometryModuleIds,
    IReadOnlyList<string> InvalidGeometryIssueCodes)
{
    public bool IsReady => MissingGeometryModuleIds.Count == 0 &&
        InvalidGeometryIssueCodes.Count == 0;
}

/// <summary>
/// Checks that both sides of a proposed interface attachment have authored
/// analytic geometry in the exact assembly revision. This prevents a work cell
/// from presenting an ungrounded spatial inspection as if geometry existed.
/// </summary>
public static class AssemblyWorkCellGeometryPreflight
{
    public static AssemblyWorkCellGeometryReadiness Evaluate(
        AssemblyWorkCellOperation operation,
        AssemblyDesign assembly,
        AssemblyGeometrySet geometry)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(geometry);

        var geometryValidation = AssemblyGeometryValidator.Validate(assembly, geometry);
        var invalidCodes = geometryValidation.Issues
            .Select(issue => issue.Code)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var parent = (assembly.Interfaces ?? [])
            .Where(item => item is not null && item.Id == operation.ParentInterfaceId)
            .ToArray();
        var child = (assembly.Interfaces ?? [])
            .Where(item => item is not null && item.Id == operation.ChildInterfaceId)
            .ToArray();

        var requiredModuleIds = new HashSet<string>(StringComparer.Ordinal);
        if (parent.Length == 1)
            requiredModuleIds.Add(parent[0].ModuleId);
        if (child.Length == 1)
            requiredModuleIds.Add(child[0].ModuleId);

        var representedModuleIds = (geometry.Definitions ?? [])
            .Where(item => item is not null)
            .Select(item => item.ModuleId)
            .ToHashSet(StringComparer.Ordinal);

        var missing = requiredModuleIds
            .Where(moduleId => !representedModuleIds.Contains(moduleId))
            .Order(StringComparer.Ordinal)
            .ToArray();

        if (parent.Length != 1)
            invalidCodes = invalidCodes.Append("assembly.workcell.parent-interface.unresolved")
                .Distinct(StringComparer.Ordinal).ToArray();
        if (child.Length != 1)
            invalidCodes = invalidCodes.Append("assembly.workcell.child-interface.unresolved")
                .Distinct(StringComparer.Ordinal).ToArray();
        if (operation.AssemblyDesignId != assembly.Id ||
            operation.AssemblyDesignRevision != assembly.Revision)
            invalidCodes = invalidCodes.Append("assembly.workcell.proposal.stale")
                .Distinct(StringComparer.Ordinal).ToArray();

        return new(assembly.Id, assembly.Revision, geometry.GeometryRevision,
            operation.ParentInterfaceId, operation.ChildInterfaceId, missing, invalidCodes);
    }
}
