namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// A revisioned engineering assembly. It composes modules and interfaces without
/// asserting that the assembly is a completed world entity or a validated structure.
/// </summary>
public sealed record AssemblyDesign(
    Guid Id,
    string Name,
    int Revision,
    AssemblyDesignKind Kind,
    string RootModuleId,
    IReadOnlyList<AssemblyModule> Modules,
    IReadOnlyList<AssemblyInterface> Interfaces,
    IReadOnlyList<AssemblyAttachment> Attachments,
    IReadOnlyList<AssemblySourceReference> Sources)
{
    /// <summary>
    /// Optional authored module-to-parent placements. Absence means placement is
    /// unknown, not that the module is located at the origin.
    /// </summary>
    public IReadOnlyList<AssemblyPlacement> Placements { get; init; } = [];

    public static AssemblyDesign Create(
        string name,
        AssemblyDesignKind kind,
        string rootModuleId,
        IEnumerable<AssemblyModule> modules,
        IEnumerable<AssemblyInterface>? interfaces = null,
        IEnumerable<AssemblyAttachment>? attachments = null,
        IEnumerable<AssemblySourceReference>? sources = null,
        IEnumerable<AssemblyPlacement>? placements = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootModuleId);
        ArgumentNullException.ThrowIfNull(modules);
        return new(Guid.NewGuid(), name.Trim(), 1, kind, rootModuleId,
            modules.ToArray(), (interfaces ?? []).ToArray(),
            (attachments ?? []).ToArray(), (sources ?? []).ToArray())
        { Placements = (placements ?? []).ToArray() };
    }

    public AssemblyDesign Revise(
        IEnumerable<AssemblyModule> modules,
        IEnumerable<AssemblyInterface> interfaces,
        IEnumerable<AssemblyAttachment> attachments,
        IEnumerable<AssemblySourceReference> sources,
        IEnumerable<AssemblyPlacement>? placements = null) =>
        this with
        {
            Revision = checked(Revision + 1),
            Modules = modules.ToArray(),
            Interfaces = interfaces.ToArray(),
            Attachments = attachments.ToArray(),
            Sources = sources.ToArray(),
            Placements = (placements ?? Placements).ToArray()
        };
}

public enum AssemblyDesignKind { Vessel, OrbitalStation, Megastructure, Facility, Other }

public enum AssemblyModuleStatus { Candidate, Authored, Defined, Accepted }

/// <summary>
/// A stable engineering module identity. CoordinateFrameId names the module-local
/// frame; it does not encode a placement or imply that a transform has been authored.
/// </summary>
public sealed record AssemblyModule(
    string Id,
    string Name,
    string ModuleKind,
    string? ParentModuleId,
    string CoordinateFrameId,
    AssemblyModuleStatus Status = AssemblyModuleStatus.Candidate);

/// <summary>A typed connection point owned by exactly one assembly module.</summary>
public sealed record AssemblyInterface(
    string Id,
    string ModuleId,
    string Role,
    string InterfaceType,
    string CoordinateFrameId);

public enum AssemblyAttachmentKind { Unspecified, Rigid, Rotary, Docking, Flexible }

public enum AssemblyEvidence { UserSpecified, Imported, Assumed, Derived }

/// <summary>
/// Connects two declared interfaces. This is an engineering relationship declaration,
/// not a joint solver, strength result, or proof that the connection is buildable.
/// </summary>
public sealed record AssemblyAttachment(
    string Id,
    string ParentInterfaceId,
    string ChildInterfaceId,
    AssemblyAttachmentKind Kind,
    AssemblyEvidence Evidence,
    string? EvidenceReference = null);

/// <summary>
/// Provenance for source material used to author an assembly. A source without an
/// immutable commit is discoverable context, not reproducible revision evidence.
/// </summary>
public sealed record AssemblySourceReference(
    string Repository,
    string Path,
    string? CommitSha,
    AssemblyEvidence Evidence);

public sealed record AssemblyDesignIssue(string Code, string Message);

public sealed record AssemblyDesignValidation(IReadOnlyList<AssemblyDesignIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates assembly identity, hierarchy, interface ownership and provenance.</summary>
public static class AssemblyDesignValidator
{
    public static AssemblyDesignValidation Validate(AssemblyDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        var issues = new List<AssemblyDesignIssue>();

        if (design.Id == Guid.Empty || design.Revision <= 0 ||
            string.IsNullOrWhiteSpace(design.Name) || !Enum.IsDefined(design.Kind))
            issues.Add(new("assembly.identity.invalid",
                "Assembly identity, name, kind and positive revision are required."));

        if (design.Modules is null || design.Modules.Count == 0)
        {
            issues.Add(new("assembly.modules.missing", "An assembly must contain at least one module."));
            return new(issues);
        }

        var modules = design.Modules.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);

        foreach (var duplicate in modules.Where(x => x.Value.Length != 1))
            issues.Add(new("assembly.module.id.duplicate",
                $"Module identifier '{duplicate.Key}' is defined more than once."));

        foreach (var module in design.Modules)
        {
            if (module is null || string.IsNullOrWhiteSpace(module.Id) ||
                string.IsNullOrWhiteSpace(module.Name) ||
                string.IsNullOrWhiteSpace(module.ModuleKind) ||
                string.IsNullOrWhiteSpace(module.CoordinateFrameId) ||
                !Enum.IsDefined(module.Status))
                issues.Add(new("assembly.module.invalid",
                    "Every module needs an id, name, kind, local frame identifier and valid status."));
        }

        var duplicateFrames = design.Modules
            .Where(module => module is not null && !string.IsNullOrWhiteSpace(module.CoordinateFrameId))
            .GroupBy(module => module.CoordinateFrameId, StringComparer.Ordinal)
            .Where(group => group.Count() > 1);
        foreach (var duplicate in duplicateFrames)
            issues.Add(new("assembly.module.frame.duplicate",
                $"Module-local frame identifier '{duplicate.Key}' must be unique within the assembly."));

        if (string.IsNullOrWhiteSpace(design.RootModuleId) ||
            !modules.TryGetValue(design.RootModuleId, out var roots) || roots.Length != 1)
            issues.Add(new("assembly.root.unresolved",
                "The root module must resolve to exactly one module definition."));

        foreach (var module in design.Modules.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id)))
        {
            if (module.Id == design.RootModuleId)
            {
                if (module.ParentModuleId is not null)
                    issues.Add(new("assembly.root.parent.invalid", "The root module cannot have a parent."));
            }
            else if (string.IsNullOrWhiteSpace(module.ParentModuleId) ||
                     !modules.TryGetValue(module.ParentModuleId, out var parents) || parents.Length != 1)
                issues.Add(new("assembly.module.parent.unresolved",
                    $"Module '{module.Id}' must reference exactly one existing parent module."));
        }

        foreach (var module in design.Modules.Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id)))
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var current = module;
            while (current.ParentModuleId is not null)
            {
                if (!visited.Add(current.Id))
                {
                    issues.Add(new("assembly.module.hierarchy.cycle",
                        $"Module hierarchy contains a cycle reachable from '{module.Id}'."));
                    break;
                }
                if (!modules.TryGetValue(current.ParentModuleId, out var parent) || parent.Length != 1)
                    break;
                current = parent[0];
            }
            if (current.Id != design.RootModuleId &&
                !issues.Any(x => x.Code == "assembly.module.hierarchy.cycle" &&
                                 x.Message.Contains(module.Id, StringComparison.Ordinal)))
                issues.Add(new("assembly.module.hierarchy.disconnected",
                    $"Module '{module.Id}' does not resolve to root '{design.RootModuleId}'."));
        }

        var interfaces = (design.Interfaces ?? [])
            .Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);
        foreach (var duplicate in interfaces.Where(x => x.Value.Length != 1))
            issues.Add(new("assembly.interface.id.duplicate",
                $"Interface identifier '{duplicate.Key}' is defined more than once."));

        foreach (var item in design.Interfaces ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) ||
                string.IsNullOrWhiteSpace(item.Role) ||
                string.IsNullOrWhiteSpace(item.InterfaceType) ||
                string.IsNullOrWhiteSpace(item.CoordinateFrameId) ||
                !modules.TryGetValue(item.ModuleId, out var owner) || owner.Length != 1)
                issues.Add(new("assembly.interface.invalid",
                    $"Interface '{item?.Id}' needs valid identity, type, frame and module ownership."));
            else if (owner[0].CoordinateFrameId != item.CoordinateFrameId)
                issues.Add(new("assembly.interface.frame.mismatch",
                    $"Interface '{item.Id}' must use its owning module's local frame."));
        }

        var attachmentIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attachment in design.Attachments ?? [])
        {
            if (attachment is null || string.IsNullOrWhiteSpace(attachment.Id) ||
                !attachmentIds.Add(attachment.Id) ||
                !Enum.IsDefined(attachment.Kind) || !Enum.IsDefined(attachment.Evidence))
            {
                issues.Add(new("assembly.attachment.invalid",
                    "Attachments need unique identities and valid connection/evidence classifications."));
                continue;
            }

            if (!interfaces.TryGetValue(attachment.ParentInterfaceId, out var parentInterfaces) ||
                parentInterfaces.Length != 1 ||
                !interfaces.TryGetValue(attachment.ChildInterfaceId, out var childInterfaces) ||
                childInterfaces.Length != 1)
            {
                issues.Add(new("assembly.attachment.interface.unresolved",
                    $"Attachment '{attachment.Id}' must resolve both interfaces exactly once."));
                continue;
            }

            var parent = parentInterfaces[0];
            var child = childInterfaces[0];
            var parentModule = modules.GetValueOrDefault(parent.ModuleId)?.FirstOrDefault();
            var childModule = modules.GetValueOrDefault(child.ModuleId)?.FirstOrDefault();
            if (parentModule is null || childModule is null ||
                childModule.ParentModuleId != parentModule.Id)
                issues.Add(new("assembly.attachment.hierarchy.mismatch",
                    $"Attachment '{attachment.Id}' must connect a module to its declared direct parent."));
            if (attachment.Evidence == AssemblyEvidence.Imported &&
                string.IsNullOrWhiteSpace(attachment.EvidenceReference))
                issues.Add(new("assembly.attachment.provenance.missing",
                    $"Imported attachment '{attachment.Id}' needs an evidence reference."));
        }

        issues.AddRange(AssemblyPlacementValidator.Validate(design).Issues);
        foreach (var source in design.Sources ?? [])
        {
            if (source is null || string.IsNullOrWhiteSpace(source.Repository) ||
                string.IsNullOrWhiteSpace(source.Path) || !Enum.IsDefined(source.Evidence))
                issues.Add(new("assembly.source.invalid",
                    "Source references need a repository, path and valid evidence classification."));
            else if (source.Evidence == AssemblyEvidence.Imported &&
                     !IsImmutableCommitSha(source.CommitSha))
                issues.Add(new("assembly.source.commit.invalid",
                    $"Imported source '{source.Repository}/{source.Path}' must pin a 40- or 64-character hexadecimal commit SHA."));
        }

        return new(issues);
    }

    private static bool IsImmutableCommitSha(string? value) =>
        value is { Length: 40 or 64 } && value.All(Uri.IsHexDigit);
}
