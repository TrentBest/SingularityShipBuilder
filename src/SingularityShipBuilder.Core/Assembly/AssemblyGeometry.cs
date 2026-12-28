namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Authored analytic geometry attached to a module-local coordinate frame.
/// These primitives are useful for visualization and early spatial reasoning;
/// they are not CAD boundary representations or proof of collision, clearance,
/// contact, structural strength, or manufacturability.
/// </summary>
public abstract record AssemblyGeometryDefinition(
    string Id,
    string ModuleId,
    string CoordinateFrameId,
    double CenterX,
    double CenterY,
    double CenterZ,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit LengthUnit,
    AssemblyEvidence Evidence,
    string? EvidenceReference = null);

/// <summary>
/// A centered box primitive. SizeX/Y/Z are full side lengths in the declared unit.
/// Its center and orientation are expressed in the owning module's local frame.
/// </summary>
public sealed record AssemblyBoxGeometry(
    string Id,
    string ModuleId,
    string CoordinateFrameId,
    double CenterX,
    double CenterY,
    double CenterZ,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit LengthUnit,
    AssemblyEvidence Evidence,
    double SizeX,
    double SizeY,
    double SizeZ,
    string? EvidenceReference = null)
    : AssemblyGeometryDefinition(Id, ModuleId, CoordinateFrameId, CenterX, CenterY, CenterZ,
        RotationX, RotationY, RotationZ, RotationW, LengthUnit, Evidence, EvidenceReference);

/// <summary>
/// A cylinder primitive whose local longitudinal axis is +Z. Length is the full
/// axial length and Radius is the radial extent, both in the declared unit.
/// </summary>
public sealed record AssemblyCylinderGeometry(
    string Id,
    string ModuleId,
    string CoordinateFrameId,
    double CenterX,
    double CenterY,
    double CenterZ,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit LengthUnit,
    AssemblyEvidence Evidence,
    double Radius,
    double Length,
    string? EvidenceReference = null)
    : AssemblyGeometryDefinition(Id, ModuleId, CoordinateFrameId, CenterX, CenterY, CenterZ,
        RotationX, RotationY, RotationZ, RotationW, LengthUnit, Evidence, EvidenceReference);

/// <summary>A sphere primitive with a positive radius in the declared unit.</summary>
public sealed record AssemblySphereGeometry(
    string Id,
    string ModuleId,
    string CoordinateFrameId,
    double CenterX,
    double CenterY,
    double CenterZ,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit LengthUnit,
    AssemblyEvidence Evidence,
    double Radius,
    string? EvidenceReference = null)
    : AssemblyGeometryDefinition(Id, ModuleId, CoordinateFrameId, CenterX, CenterY, CenterZ,
        RotationX, RotationY, RotationZ, RotationW, LengthUnit, Evidence, EvidenceReference);

/// <summary>
/// A geometry snapshot pinned to one exact assembly revision. Geometry records are
/// immutable inputs; editing them requires a new snapshot/revision.
/// </summary>
public sealed record AssemblyGeometrySet(
    Guid AssemblyId,
    int AssemblyRevision,
    int GeometryRevision,
    IReadOnlyList<AssemblyGeometryDefinition> Definitions);

public sealed record AssemblyGeometryIssue(string Code, string Message);

public sealed record AssemblyGeometryValidation(IReadOnlyList<AssemblyGeometryIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

public static class AssemblyGeometryValidator
{
    private const double QuaternionNormTolerance = 1e-6;

    public static AssemblyGeometryValidation Validate(
        AssemblyDesign assembly,
        AssemblyGeometrySet geometry)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(geometry);
        var issues = new List<AssemblyGeometryIssue>();

        if (geometry.AssemblyId != assembly.Id ||
            geometry.AssemblyRevision != assembly.Revision ||
            geometry.GeometryRevision <= 0)
            issues.Add(new("assembly.geometry.revision.mismatch",
                "Geometry must pin the exact assembly identity and revision and have a positive geometry revision."));

        var modules = (assembly.Modules ?? [])
            .Where(module => module is not null && !string.IsNullOrWhiteSpace(module.Id))
            .GroupBy(module => module.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in geometry.Definitions ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) ||
                !ids.Add(item.Id))
            {
                issues.Add(new("assembly.geometry.id.invalid",
                    "Every geometry definition needs a unique, non-empty identifier."));
                continue;
            }

            if (!modules.TryGetValue(item.ModuleId, out var owners) || owners.Length != 1)
                issues.Add(new("assembly.geometry.module.unresolved",
                    $"Geometry '{item.Id}' must resolve to exactly one assembly module."));
            else if (owners[0].CoordinateFrameId != item.CoordinateFrameId)
                issues.Add(new("assembly.geometry.frame.mismatch",
                    $"Geometry '{item.Id}' must use its owning module's local coordinate frame."));

            if (!double.IsFinite(item.CenterX) || !double.IsFinite(item.CenterY) ||
                !double.IsFinite(item.CenterZ) || !Enum.IsDefined(item.LengthUnit))
                issues.Add(new("assembly.geometry.transform.invalid",
                    $"Geometry '{item.Id}' needs finite center coordinates and a supported length unit."));

            var normSquared = item.RotationX * item.RotationX +
                item.RotationY * item.RotationY + item.RotationZ * item.RotationZ +
                item.RotationW * item.RotationW;
            if (!double.IsFinite(normSquared) ||
                Math.Abs(normSquared - 1d) > QuaternionNormTolerance)
                issues.Add(new("assembly.geometry.orientation.invalid",
                    $"Geometry '{item.Id}' needs a finite normalized quaternion."));

            if (!Enum.IsDefined(item.Evidence) ||
                (item.Evidence == AssemblyEvidence.Imported &&
                 string.IsNullOrWhiteSpace(item.EvidenceReference)))
                issues.Add(new("assembly.geometry.provenance.invalid",
                    $"Geometry '{item.Id}' needs valid evidence classification and an imported evidence reference."));

            switch (item)
            {
                case AssemblyBoxGeometry box when
                    !IsPositiveFinite(box.SizeX) || !IsPositiveFinite(box.SizeY) ||
                    !IsPositiveFinite(box.SizeZ):
                    issues.Add(new("assembly.geometry.box.dimensions.invalid",
                        $"Box '{box.Id}' needs positive finite X, Y and Z side lengths."));
                    break;
                case AssemblyCylinderGeometry cylinder when
                    !IsPositiveFinite(cylinder.Radius) || !IsPositiveFinite(cylinder.Length):
                    issues.Add(new("assembly.geometry.cylinder.dimensions.invalid",
                        $"Cylinder '{cylinder.Id}' needs positive finite radius and axial length."));
                    break;
                case AssemblySphereGeometry sphere when !IsPositiveFinite(sphere.Radius):
                    issues.Add(new("assembly.geometry.sphere.radius.invalid",
                        $"Sphere '{sphere.Id}' needs a positive finite radius."));
                    break;
                case not (AssemblyBoxGeometry or AssemblyCylinderGeometry or AssemblySphereGeometry):
                    issues.Add(new("assembly.geometry.kind.unsupported",
                        $"Geometry '{item.Id}' uses an unsupported analytic primitive."));
                    break;
            }
        }

        return new(issues);
    }

    private static bool IsPositiveFinite(double value) => double.IsFinite(value) && value > 0;
}
