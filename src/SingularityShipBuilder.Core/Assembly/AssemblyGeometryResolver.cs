namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// One primitive's pose expressed in assembly-root coordinates. The original
/// definition remains attached so dimensions, units and evidence are preserved.
/// </summary>
public sealed record ResolvedAssemblyGeometry(
    AssemblyGeometryDefinition Source,
    double CenterXMetres,
    double CenterYMetres,
    double CenterZMetres,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW);

/// <summary>
/// Result of composing authored module placements into the assembly-root frame.
/// Unresolved modules are deliberately omitted rather than treated as origin.
/// </summary>
public sealed record AssemblyGeometryResolution(
    Guid AssemblyId,
    int AssemblyRevision,
    int GeometryRevision,
    IReadOnlyList<ResolvedAssemblyGeometry> Resolved,
    IReadOnlyList<string> UnresolvedModuleIds,
    IReadOnlyList<string> IssueCodes)
{
    public bool IsComplete => UnresolvedModuleIds.Count == 0 && IssueCodes.Count == 0;
}

/// <summary>
/// Pure double-precision rigid-transform composition for analytic geometry.
/// Placement transforms are parent-local; primitive poses are module-local.
/// All resolved centers are returned in assembly-root metres. This is not a
/// collision, clearance, fit, structural or physical simulation solver.
/// </summary>
public sealed record ResolvedAssemblyPose(
    double XMetres,
    double YMetres,
    double ZMetres,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW);

public static class AssemblyGeometryResolver
{
    private const double QuaternionNormTolerance = 1e-6;

    private readonly record struct Vector3(double X, double Y, double Z);
    private readonly record struct Quaternion(double X, double Y, double Z, double W)
    {
        public static Quaternion Identity => new(0, 0, 0, 1);
    }
    private readonly record struct Transform(Vector3 Translation, Quaternion Rotation)
    {
        public static Transform Identity => new(new(0, 0, 0), Quaternion.Identity);
    }

    public static AssemblyGeometryResolution Resolve(
        AssemblyDesign assembly,
        AssemblyGeometrySet geometry)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(geometry);

        var validation = AssemblyGeometryValidator.Validate(assembly, geometry);
        var placementValidation = AssemblyPlacementValidator.Validate(assembly);
        var issueCodes = validation.Issues.Select(issue => issue.Code)
            .Concat(placementValidation.Issues.Select(issue => issue.Code))
            .Distinct(StringComparer.Ordinal).ToArray();

        var modules = (assembly.Modules ?? [])
            .Where(module => module is not null && !string.IsNullOrWhiteSpace(module.Id))
            .GroupBy(module => module.Id, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);
        var placements = (assembly.Placements ?? [])
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.ModuleId))
            .GroupBy(item => item.ModuleId, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);

        var moduleTransforms = new Dictionary<string, Transform>(StringComparer.Ordinal);
        var unresolved = new HashSet<string>(StringComparer.Ordinal);
        var resolved = new List<ResolvedAssemblyGeometry>();

        foreach (var definition in geometry.Definitions ?? [])
        {
            if (definition is null || string.IsNullOrWhiteSpace(definition.ModuleId))
                continue;

            if (!modules.ContainsKey(definition.ModuleId) ||
                !IsNormalized(definition.RotationX, definition.RotationY,
                    definition.RotationZ, definition.RotationW) ||
                !TryResolveModuleTransform(definition.ModuleId, assembly.RootModuleId,
                    modules, placements, moduleTransforms, new HashSet<string>(StringComparer.Ordinal),
                    out var moduleTransform))
            {
                unresolved.Add(definition.ModuleId);
                continue;
            }

            var localCenter = new Vector3(
                ToMetres(definition.CenterX, definition.LengthUnit),
                ToMetres(definition.CenterY, definition.LengthUnit),
                ToMetres(definition.CenterZ, definition.LengthUnit));
            var rootCenter = Add(moduleTransform.Translation,
                Rotate(moduleTransform.Rotation, localCenter));
            var localRotation = new Quaternion(definition.RotationX, definition.RotationY,
                definition.RotationZ, definition.RotationW);
            var rootRotation = Normalize(Multiply(moduleTransform.Rotation, localRotation));

            resolved.Add(new(definition, rootCenter.X, rootCenter.Y, rootCenter.Z,
                rootRotation.X, rootRotation.Y, rootRotation.Z, rootRotation.W));
        }

        return new(assembly.Id, assembly.Revision, geometry.GeometryRevision,
            resolved, unresolved.Order(StringComparer.Ordinal).ToArray(), issueCodes);
    }


    /// <summary>
    /// Resolves one authored module-local pose into assembly-root coordinates.
    /// Returns false when the module chain is incomplete or the assembly/placement
    /// declarations are invalid; missing placement is never interpreted as origin.
    /// </summary>
    public static bool TryResolveModuleLocalPose(
        AssemblyDesign assembly,
        string moduleId,
        double x,
        double y,
        double z,
        double rotationX,
        double rotationY,
        double rotationZ,
        double rotationW,
        AssemblyLengthUnit lengthUnit,
        out ResolvedAssemblyPose pose)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        pose = new(0, 0, 0, 0, 0, 0, 0, 1);
        if (string.IsNullOrWhiteSpace(moduleId) ||
            !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
            !Enum.IsDefined(lengthUnit) ||
            !IsNormalized(rotationX, rotationY, rotationZ, rotationW) ||
            !AssemblyDesignValidator.Validate(assembly).IsValid ||
            !AssemblyPlacementValidator.Validate(assembly).IsValid)
            return false;

        var moduleGroups = (assembly.Modules ?? [])
            .Where(module => module is not null && !string.IsNullOrWhiteSpace(module.Id))
            .GroupBy(module => module.Id, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);
        var placements = (assembly.Placements ?? [])
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.ModuleId))
            .GroupBy(item => item.ModuleId, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);

        if (!moduleGroups.ContainsKey(moduleId) ||
            !TryResolveModuleTransform(moduleId, assembly.RootModuleId,
                moduleGroups, placements, new Dictionary<string, Transform>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal), out var moduleTransform))
            return false;

        var localPosition = new Vector3(ToMetres(x, lengthUnit),
            ToMetres(y, lengthUnit), ToMetres(z, lengthUnit));
        var rootPosition = Add(moduleTransform.Translation,
            Rotate(moduleTransform.Rotation, localPosition));
        var rootRotation = Normalize(Multiply(moduleTransform.Rotation,
            new Quaternion(rotationX, rotationY, rotationZ, rotationW)));
        pose = new(rootPosition.X, rootPosition.Y, rootPosition.Z,
            rootRotation.X, rootRotation.Y, rootRotation.Z, rootRotation.W);
        return true;
    }

    private static bool TryResolveModuleTransform(
        string moduleId,
        string rootModuleId,
        IReadOnlyDictionary<string, AssemblyModule> modules,
        IReadOnlyDictionary<string, AssemblyPlacement> placements,
        IDictionary<string, Transform> cache,
        ISet<string> visiting,
        out Transform transform)
    {
        if (cache.TryGetValue(moduleId, out transform))
            return true;
        if (!visiting.Add(moduleId) || !modules.TryGetValue(moduleId, out var module))
        {
            transform = Transform.Identity;
            return false;
        }

        if (moduleId == rootModuleId)
        {
            transform = Transform.Identity;
            cache[moduleId] = transform;
            visiting.Remove(moduleId);
            return true;
        }

        if (string.IsNullOrWhiteSpace(module.ParentModuleId) ||
            !modules.ContainsKey(module.ParentModuleId) ||
            !placements.TryGetValue(moduleId, out var placement) ||
            !IsNormalized(placement.RotationX, placement.RotationY,
                placement.RotationZ, placement.RotationW) ||
            !double.IsFinite(placement.TranslationX) ||
            !double.IsFinite(placement.TranslationY) ||
            !double.IsFinite(placement.TranslationZ) ||
            !Enum.IsDefined(placement.TranslationUnit) ||
            !TryResolveModuleTransform(module.ParentModuleId, rootModuleId,
                modules, placements, cache, visiting, out var parentTransform))
        {
            transform = Transform.Identity;
            visiting.Remove(moduleId);
            return false;
        }

        var local = new Transform(
            new(ToMetres(placement.TranslationX, placement.TranslationUnit),
                ToMetres(placement.TranslationY, placement.TranslationUnit),
                ToMetres(placement.TranslationZ, placement.TranslationUnit)),
            new(placement.RotationX, placement.RotationY,
                placement.RotationZ, placement.RotationW));
        transform = new(
            Add(parentTransform.Translation, Rotate(parentTransform.Rotation, local.Translation)),
            Normalize(Multiply(parentTransform.Rotation, local.Rotation)));
        cache[moduleId] = transform;
        visiting.Remove(moduleId);
        return true;
    }

    private static bool IsNormalized(double x, double y, double z, double w)
    {
        var normSquared = x * x + y * y + z * z + w * w;
        return double.IsFinite(normSquared) &&
            Math.Abs(normSquared - 1d) <= QuaternionNormTolerance;
    }

    private static double ToMetres(double value, AssemblyLengthUnit unit) =>
        unit == AssemblyLengthUnit.Millimetre ? value / 1000d : value;

    private static Vector3 Add(Vector3 left, Vector3 right) =>
        new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

    private static Quaternion Multiply(Quaternion left, Quaternion right) => new(
        left.W * right.X + left.X * right.W + left.Y * right.Z - left.Z * right.Y,
        left.W * right.Y - left.X * right.Z + left.Y * right.W + left.Z * right.X,
        left.W * right.Z + left.X * right.Y - left.Y * right.X + left.Z * right.W,
        left.W * right.W - left.X * right.X - left.Y * right.Y - left.Z * right.Z);

    private static Quaternion Normalize(Quaternion value)
    {
        var length = Math.Sqrt(value.X * value.X + value.Y * value.Y +
            value.Z * value.Z + value.W * value.W);
        return new(value.X / length, value.Y / length, value.Z / length, value.W / length);
    }

    private static Vector3 Rotate(Quaternion rotation, Vector3 value)
    {
        var qv = new Vector3(rotation.X, rotation.Y, rotation.Z);
        var twiceCross = Scale(Cross(qv, value), 2d);
        return Add(value, Add(Scale(twiceCross, rotation.W), Cross(qv, twiceCross)));
    }

    private static Vector3 Cross(Vector3 left, Vector3 right) => new(
        left.Y * right.Z - left.Z * right.Y,
        left.Z * right.X - left.X * right.Z,
        left.X * right.Y - left.Y * right.X);

    private static Vector3 Scale(Vector3 value, double scale) =>
        new(value.X * scale, value.Y * scale, value.Z * scale);
}
