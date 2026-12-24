namespace SingularityShipBuilder.Core.Assembly;

/// <summary>
/// An unforgeable-in-assembly preflight receipt. Only the evaluator can create
/// one; acceptance verifies its proposal and source-revision pins again.
/// </summary>
public sealed class AssemblyWorkCellPreflight
{
    internal AssemblyWorkCellPreflight(
        Guid assemblyId, int assemblyRevision, string proposedAttachmentId,
        string parentInterfaceId, string childInterfaceId, AssemblyAttachmentKind attachmentKind, int geometryRevision,
        int anchorRevision, int conventionRevision,
        AssemblyWorkCellGeometryReadiness geometry,
        AssemblyMatingAssessment mating,
        AssemblyMatingAxisAssessment matingAxis)
    {
        AssemblyId = assemblyId;
        AssemblyRevision = assemblyRevision;
        ProposedAttachmentId = proposedAttachmentId;
        ParentInterfaceId = parentInterfaceId;
        ChildInterfaceId = childInterfaceId;
        AttachmentKind = attachmentKind;
        GeometryRevision = geometryRevision;
        AnchorRevision = anchorRevision;
        ConventionRevision = conventionRevision;
        Geometry = geometry;
        Mating = mating;
        MatingAxis = matingAxis;
    }

    public Guid AssemblyId { get; }
    public int AssemblyRevision { get; }
    public string ProposedAttachmentId { get; }
    public string ParentInterfaceId { get; }
    public string ChildInterfaceId { get; }
    public AssemblyAttachmentKind AttachmentKind { get; }
    public int GeometryRevision { get; }
    public int AnchorRevision { get; }
    public int ConventionRevision { get; }
    public AssemblyWorkCellGeometryReadiness Geometry { get; }
    public AssemblyMatingAssessment Mating { get; }
    public AssemblyMatingAxisAssessment MatingAxis { get; }
    public bool IsReady => Geometry.IsReady && Mating.IsWithinCriteria &&
        MatingAxis.IsWithinCriteria;
}

/// <summary>
/// Combines analytic-geometry coverage, resolved datum-pose comparison and
/// authored mating-axis comparison for the exact proposed attachment.
/// No contact, collision, clearance, strength or joint solver is implied.
/// </summary>
public static class AssemblyWorkCellMatingPreflight
{
    public static AssemblyWorkCellPreflight Evaluate(
        AssemblyWorkCellOperation operation,
        AssemblyDesign assembly,
        AssemblyGeometrySet geometry,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyMatingCriteria matingCriteria,
        double maximumAxisDeviationRadians)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(conventions);
        ArgumentNullException.ThrowIfNull(matingCriteria);

        var geometryReadiness = AssemblyWorkCellGeometryPreflight.Evaluate(
            operation, assembly, geometry);
        var resolution = AssemblyInterfaceAnchorResolver.Resolve(assembly, anchors);
        var mating = AssemblyMatingAssessor.Assess(assembly, resolution,
            operation.ParentInterfaceId, operation.ChildInterfaceId, matingCriteria);
        var axis = AssemblyMatingAxisAssessor.AssessProposal(assembly, anchors,
            conventions, resolution, operation, maximumAxisDeviationRadians);

        return new(assembly.Id, assembly.Revision, operation.ProposedAttachmentId,
            operation.ParentInterfaceId, operation.ChildInterfaceId,
            operation.AttachmentKind, geometry.GeometryRevision, anchors.AnchorRevision,
            conventions.ConventionRevision, geometryReadiness, mating, axis);
    }
}
