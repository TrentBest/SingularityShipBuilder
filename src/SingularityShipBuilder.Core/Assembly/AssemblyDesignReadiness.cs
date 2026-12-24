namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// Reports design completeness gaps without converting them into invented dimensions,
/// connection properties or claims of buildability.
/// </summary>
public sealed record AssemblyDesignReadinessReport(
    IReadOnlyList<string> ModulesWithoutInterfaces,
    IReadOnlyList<string> ModulesWithoutParentAttachments,
    IReadOnlyList<string> CandidateModules,
    IReadOnlyList<string> AttachmentsWithoutDefinedConnection,
    IReadOnlyList<string> UnpinnedImportedSources)
{
    /// <summary>
    /// Non-root modules whose transform into the direct parent's frame has not
    /// been authored. A missing placement is unknown, not an origin placement.
    /// </summary>
    public IReadOnlyList<string> ModulesWithoutPlacements { get; init; } = [];

    public bool HasUnresolvedDesignInputs =>
        ModulesWithoutInterfaces.Count > 0 ||
        ModulesWithoutParentAttachments.Count > 0 ||
        ModulesWithoutPlacements.Count > 0 ||
        CandidateModules.Count > 0 ||
        AttachmentsWithoutDefinedConnection.Count > 0 ||
        UnpinnedImportedSources.Count > 0;
}

public static class AssemblyDesignReadinessEvaluator
{
    public static AssemblyDesignReadinessReport Evaluate(AssemblyDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        var interfaces = design.Interfaces ?? [];
        var attachments = design.Attachments ?? [];
        var modules = design.Modules ?? [];
        var placements = design.Placements ?? [];

        var modulesWithoutInterfaces = modules
            .Where(module => module is not null &&
                !interfaces.Any(item => item is not null && item.ModuleId == module.Id))
            .Select(module => module.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var attachedChildModules = attachments
            .Where(attachment => attachment is not null)
            .Select(attachment => interfaces.FirstOrDefault(item =>
                item is not null && item.Id == attachment.ChildInterfaceId)?.ModuleId)
            .Where(id => id is not null)
            .ToHashSet(StringComparer.Ordinal);

        var modulesWithoutParentAttachments = modules
            .Where(module => module is not null &&
                module.Id != design.RootModuleId &&
                !attachedChildModules.Contains(module.Id))
            .Select(module => module.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var placedModules = placements
            .Where(placement => placement is not null)
            .Select(placement => placement.ModuleId)
            .ToHashSet(StringComparer.Ordinal);

        var modulesWithoutPlacements = modules
            .Where(module => module is not null &&
                module.Id != design.RootModuleId &&
                !placedModules.Contains(module.Id))
            .Select(module => module.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var candidateModules = modules
            .Where(module => module is not null && module.Status == AssemblyModuleStatus.Candidate)
            .Select(module => module.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var attachmentsWithoutDefinedConnection = attachments
            .Where(attachment => attachment is not null &&
                attachment.Kind == AssemblyAttachmentKind.Unspecified)
            .Select(attachment => attachment.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var unpinnedImportedSources = (design.Sources ?? [])
            .Where(source => source is not null &&
                source.Evidence == AssemblyEvidence.Imported &&
                !IsImmutableCommitSha(source.CommitSha))
            .Select(source => $"{source.Repository}/{source.Path}")
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        return new(modulesWithoutInterfaces, modulesWithoutParentAttachments,
            candidateModules, attachmentsWithoutDefinedConnection, unpinnedImportedSources)
        {
            ModulesWithoutPlacements = modulesWithoutPlacements
        };
    }

    private static bool IsImmutableCommitSha(string? value) =>
        value is { Length: 40 or 64 } && value.All(Uri.IsHexDigit);
}
