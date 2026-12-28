namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// An authored rigid transform from a module's local frame into its direct
/// parent's local frame. This is a placement declaration only: it does not
/// establish geometry, clearances, collision freedom, alignment, or strength.
/// </summary>
public sealed record AssemblyPlacement(
    string ModuleId,
    string ParentFrameId,
    double TranslationX,
    double TranslationY,
    double TranslationZ,
    double RotationX,
    double RotationY,
    double RotationZ,
    double RotationW,
    AssemblyLengthUnit TranslationUnit,
    AssemblyEvidence Evidence,
    string? EvidenceReference = null);

public enum AssemblyLengthUnit { Metre, Millimetre }

public static class AssemblyPlacementValidator
{
    private const double QuaternionNormTolerance = 1e-6;

    public static AssemblyDesignValidation Validate(AssemblyDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        var issues = new List<AssemblyDesignIssue>();
        var modules = (design.Modules ?? [])
            .Where(module => module is not null && !string.IsNullOrWhiteSpace(module.Id))
            .GroupBy(module => module.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var placement in design.Placements ?? [])
        {
            if (placement is null || string.IsNullOrWhiteSpace(placement.ModuleId) ||
                !seen.Add(placement.ModuleId))
            {
                issues.Add(new("assembly.placement.module.duplicate",
                    "Each placement must identify one module exactly once."));
                continue;
            }

            if (!modules.TryGetValue(placement.ModuleId, out var owners) || owners.Length != 1)
            {
                issues.Add(new("assembly.placement.module.unresolved",
                    $"Placement module '{placement.ModuleId}' must resolve exactly once."));
                continue;
            }

            var module = owners[0];
            if (module.Id == design.RootModuleId || string.IsNullOrWhiteSpace(module.ParentModuleId))
                issues.Add(new("assembly.placement.root.invalid",
                    $"Root module '{module.Id}' cannot have a parent-relative placement."));

            if (!modules.TryGetValue(module.ParentModuleId ?? string.Empty, out var parents) ||
                parents.Length != 1 || parents[0].CoordinateFrameId != placement.ParentFrameId)
                issues.Add(new("assembly.placement.parent-frame.unresolved",
                    $"Placement for '{module.Id}' must name its direct parent's local frame."));

            if (!double.IsFinite(placement.TranslationX) ||
                !double.IsFinite(placement.TranslationY) ||
                !double.IsFinite(placement.TranslationZ) ||
                !Enum.IsDefined(placement.TranslationUnit))
                issues.Add(new("assembly.placement.translation.invalid",
                    $"Placement for '{module.Id}' needs finite translation values and a supported length unit."));

            var normSquared =
                placement.RotationX * placement.RotationX +
                placement.RotationY * placement.RotationY +
                placement.RotationZ * placement.RotationZ +
                placement.RotationW * placement.RotationW;
            if (!double.IsFinite(normSquared) ||
                Math.Abs(normSquared - 1d) > QuaternionNormTolerance)
                issues.Add(new("assembly.placement.orientation.invalid",
                    $"Placement for '{module.Id}' needs a finite normalized quaternion."));

            if (!Enum.IsDefined(placement.Evidence) ||
                (placement.Evidence == AssemblyEvidence.Imported &&
                 string.IsNullOrWhiteSpace(placement.EvidenceReference)))
                issues.Add(new("assembly.placement.provenance.invalid",
                    $"Placement for '{module.Id}' needs valid evidence classification and an imported evidence reference."));
        }

        return new(issues);
    }
}
