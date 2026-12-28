namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// A revision-pinned operator proposal to declare one module attachment in an assembly.
/// This is an engineering-record operation, not a physical placement or alignment solver.
/// </summary>
public sealed record AssemblyWorkCellOperation(
    Guid AssemblyDesignId,
    int AssemblyDesignRevision,
    string ParentInterfaceId,
    string ChildInterfaceId,
    AssemblyAttachmentKind AttachmentKind,
    string ProposedAttachmentId)
{
    public static AssemblyWorkCellOperation Propose(
        AssemblyDesign assembly,
        string parentInterfaceId,
        string childInterfaceId,
        AssemblyAttachmentKind attachmentKind)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentInterfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(childInterfaceId);
        if (!Enum.IsDefined(attachmentKind) || attachmentKind == AssemblyAttachmentKind.Unspecified)
            throw new ArgumentOutOfRangeException(nameof(attachmentKind),
                "A work-cell operation requires an explicitly declared attachment kind.");
        return new(assembly.Id, assembly.Revision, parentInterfaceId.Trim(),
            childInterfaceId.Trim(), attachmentKind, $"workcell.{Guid.NewGuid():N}");
    }

    /// <summary>
    /// Commits an explicitly accepted interface relationship as a new assembly revision.
    /// The supplied evidence reference records operator acceptance; no geometric or
    /// physical alignment is inferred from the interface declarations.
    /// </summary>
    public AssemblyDesign Accept(
        AssemblyDesign assembly,
        AssemblyWorkCellPreflight preflight,
        string acceptanceEvidenceReference)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(preflight);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptanceEvidenceReference);
        if (!preflight.IsReady ||
            preflight.AssemblyId != AssemblyDesignId ||
            preflight.AssemblyRevision != AssemblyDesignRevision ||
            preflight.ProposedAttachmentId != ProposedAttachmentId ||
            preflight.ParentInterfaceId != ParentInterfaceId ||
            preflight.ChildInterfaceId != ChildInterfaceId ||
            preflight.AttachmentKind != AttachmentKind)
            throw new InvalidOperationException(
                "A successful preflight for this exact proposal and assembly revision is required.");
        if (assembly.Id != AssemblyDesignId || assembly.Revision != AssemblyDesignRevision)
            throw new InvalidOperationException(
                "The work-cell proposal is stale or belongs to a different assembly.");

        var validation = AssemblyDesignValidator.Validate(assembly);
        if (!validation.IsValid)
            throw new InvalidOperationException(
                "The source assembly is invalid: " +
                string.Join("; ", validation.Issues.Select(issue => issue.Code)));

        var parent = assembly.Interfaces.SingleOrDefault(item => item.Id == ParentInterfaceId);
        var child = assembly.Interfaces.SingleOrDefault(item => item.Id == ChildInterfaceId);
        if (parent is null || child is null)
            throw new InvalidOperationException("Both proposed interfaces must resolve exactly once.");
        if (parent.ModuleId == child.ModuleId)
            throw new InvalidOperationException("An attachment must connect distinct modules.");

        var parentModule = assembly.Modules.Single(module => module.Id == parent.ModuleId);
        var childModule = assembly.Modules.Single(module => module.Id == child.ModuleId);
        if (childModule.ParentModuleId != parentModule.Id)
            throw new InvalidOperationException(
                "The proposed attachment must connect a module to its declared direct parent.");

        if (assembly.Attachments.Any(item =>
                item.ParentInterfaceId == ParentInterfaceId &&
                item.ChildInterfaceId == ChildInterfaceId))
            throw new InvalidOperationException("The proposed interface relationship already exists.");

        if (string.IsNullOrWhiteSpace(ProposedAttachmentId) ||
            assembly.Attachments.Any(item => item.Id == ProposedAttachmentId))
            throw new InvalidOperationException(
                "The proposed attachment identity is missing or already in use.");

        var attachment = new AssemblyAttachment(
            ProposedAttachmentId, ParentInterfaceId, ChildInterfaceId,
            AttachmentKind, AssemblyEvidence.UserSpecified, acceptanceEvidenceReference.Trim());

        var revised = assembly.Revise(assembly.Modules, assembly.Interfaces,
            assembly.Attachments.Append(attachment), assembly.Sources);
        var revisedValidation = AssemblyDesignValidator.Validate(revised);
        if (!revisedValidation.IsValid)
            throw new InvalidOperationException(
                "The accepted work-cell operation produced an invalid assembly: " +
                string.Join("; ", revisedValidation.Issues.Select(issue => issue.Code)));
        return revised;
    }
}
