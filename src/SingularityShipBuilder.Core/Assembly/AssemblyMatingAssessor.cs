namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Explicit operator-authored comparison limits. No default tolerances are supplied.
/// Position is measured in metres; orientation is the shortest quaternion angular
/// separation in radians. This is datum-pose comparison, not a mating/joint solver.
/// </summary>
public sealed record AssemblyMatingCriteria(
    double MaximumPositionDeviationMetres,
    double MaximumOrientationDeviationRadians);

public sealed record AssemblyMatingAssessment(
    string ParentInterfaceId,
    string ChildInterfaceId,
    double PositionDeviationMetres,
    double OrientationDeviationRadians,
    bool InterfaceTypesMatch,
    bool WithinPositionTolerance,
    bool WithinOrientationTolerance,
    IReadOnlyList<string> IssueCodes)
{
    public bool IsEvaluable => IssueCodes.Count == 0;
    public bool IsWithinCriteria => IsEvaluable && InterfaceTypesMatch &&
        WithinPositionTolerance && WithinOrientationTolerance;
}

/// <summary>
/// Compares two resolved interface datum poses against explicit criteria.
/// It does not infer mating-axis conventions, contact, collision, clearance,
/// attachment kind, fastener pattern, strength or buildability.
/// </summary>
public static class AssemblyMatingAssessor
{
    public static AssemblyMatingAssessment Assess(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorResolution resolution,
        string parentInterfaceId,
        string childInterfaceId,
        AssemblyMatingCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentInterfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(childInterfaceId);

        var issues = new List<string>();
        if (resolution.AssemblyId != assembly.Id ||
            resolution.AssemblyRevision != assembly.Revision)
            issues.Add("assembly.mating.assembly-pin.stale");
        if (!resolution.IsComplete)
            issues.Add("assembly.mating.anchor-resolution.incomplete");
        if (!double.IsFinite(criteria.MaximumPositionDeviationMetres) ||
            criteria.MaximumPositionDeviationMetres < 0)
            issues.Add("assembly.mating.position-tolerance.invalid");
        if (!double.IsFinite(criteria.MaximumOrientationDeviationRadians) ||
            criteria.MaximumOrientationDeviationRadians < 0 ||
            criteria.MaximumOrientationDeviationRadians > Math.PI)
            issues.Add("assembly.mating.orientation-tolerance.invalid");

        var parent = resolution.Resolved
            .Where(item => item.Source.InterfaceId == parentInterfaceId).ToArray();
        var child = resolution.Resolved
            .Where(item => item.Source.InterfaceId == childInterfaceId).ToArray();
        if (parent.Length != 1)
            issues.Add("assembly.mating.parent-anchor.unresolved");
        if (child.Length != 1)
            issues.Add("assembly.mating.child-anchor.unresolved");

        var interfaces = (assembly.Interfaces ?? [])
            .Where(item => item is not null)
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);
        var typesMatch = interfaces.TryGetValue(parentInterfaceId, out var parentInterface) &&
            interfaces.TryGetValue(childInterfaceId, out var childInterface) &&
            string.Equals(parentInterface.InterfaceType, childInterface.InterfaceType,
                StringComparison.Ordinal);
        if (!typesMatch)
            issues.Add("assembly.mating.interface-type.mismatch");

        var position = double.NaN;
        var orientation = double.NaN;
        var withinPosition = false;
        var withinOrientation = false;
        if (parent.Length == 1 && child.Length == 1)
        {
            var dx = parent[0].XMetres - child[0].XMetres;
            var dy = parent[0].YMetres - child[0].YMetres;
            var dz = parent[0].ZMetres - child[0].ZMetres;
            position = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            var dot = Math.Abs(
                parent[0].RotationX * child[0].RotationX +
                parent[0].RotationY * child[0].RotationY +
                parent[0].RotationZ * child[0].RotationZ +
                parent[0].RotationW * child[0].RotationW);
            orientation = 2 * Math.Acos(Math.Clamp(dot, 0, 1));
            withinPosition = double.IsFinite(position) &&
                position <= criteria.MaximumPositionDeviationMetres;
            withinOrientation = double.IsFinite(orientation) &&
                orientation <= criteria.MaximumOrientationDeviationRadians;
        }

        return new(parentInterfaceId, childInterfaceId, position, orientation,
            typesMatch, withinPosition, withinOrientation,
            issues.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
    }
}
