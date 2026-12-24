namespace SingularityShipBuilder.Core.Assembly;

/// <summary>The required relationship between authored interface mating axes.</summary>
public enum AssemblyMatingAxisRelationship
{
    Opposed,
    Aligned
}

/// <summary>
/// An authored unit axis in each interface's own local frame. The convention is
/// meaningful only for the exact attachment and pinned assembly/anchor revisions.
/// </summary>
public sealed record AssemblyMatingAxisConvention(
    string AttachmentId,
    string ParentInterfaceId,
    string ChildInterfaceId,
    double ParentAxisX,
    double ParentAxisY,
    double ParentAxisZ,
    double ChildAxisX,
    double ChildAxisY,
    double ChildAxisZ,
    AssemblyMatingAxisRelationship Relationship,
    AssemblyEvidence Evidence,
    string? EvidenceReference = null);

public sealed record AssemblyMatingAxisConventionSet(
    Guid AssemblyId,
    int AssemblyRevision,
    int AnchorRevision,
    int ConventionRevision,
    IReadOnlyList<AssemblyMatingAxisConvention> Conventions);

public sealed record AssemblyMatingAxisConventionIssue(string Code, string Message);

public sealed record AssemblyMatingAxisConventionValidation(
    IReadOnlyList<AssemblyMatingAxisConventionIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates authored mating-axis declarations against exact assembly attachments.</summary>
public static class AssemblyMatingAxisConventionValidator
{
    private const double AxisNormTolerance = 1e-6;

    public static AssemblyMatingAxisConventionValidation Validate(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions) =>
        ValidateCore(assembly, anchors, conventions, null);

    public static AssemblyMatingAxisConventionValidation ValidateForProposal(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyWorkCellOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ValidateCore(assembly, anchors, conventions, operation);
    }

    private static AssemblyMatingAxisConventionValidation ValidateCore(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyWorkCellOperation? operation)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(conventions);
        var issues = new List<AssemblyMatingAxisConventionIssue>();

        if (conventions.AssemblyId != assembly.Id ||
            conventions.AssemblyRevision != assembly.Revision ||
            conventions.AnchorRevision != anchors.AnchorRevision ||
            conventions.ConventionRevision <= 0 ||
            anchors.AssemblyId != assembly.Id ||
            anchors.AssemblyRevision != assembly.Revision)
            issues.Add(new("assembly.mating-axis.revision.mismatch",
                "Convention, assembly and anchor revisions must pin the same authored inputs."));

        var anchorValidation = AssemblyInterfaceAnchorValidator.Validate(assembly, anchors);
        if (!anchorValidation.IsValid)
            issues.Add(new("assembly.mating-axis.anchors.invalid",
                "Mating axes require a valid interface-anchor set."));

        var attachments = (assembly.Attachments ?? [])
            .Where(item => item is not null && !string.IsNullOrWhiteSpace(item.Id))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in conventions.Conventions ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.AttachmentId) ||
                !seen.Add(item.AttachmentId))
            {
                issues.Add(new("assembly.mating-axis.attachment.duplicate",
                    "Each mating-axis convention needs one unique attachment identity."));
                continue;
            }

            var committedMatch = attachments.TryGetValue(item.AttachmentId, out var matches) &&
                matches.Length == 1 &&
                matches[0].ParentInterfaceId == item.ParentInterfaceId &&
                matches[0].ChildInterfaceId == item.ChildInterfaceId;
            var proposedMatch = operation is not null &&
                operation.ProposedAttachmentId == item.AttachmentId &&
                operation.ParentInterfaceId == item.ParentInterfaceId &&
                operation.ChildInterfaceId == item.ChildInterfaceId &&
                operation.AssemblyDesignId == assembly.Id &&
                operation.AssemblyDesignRevision == assembly.Revision;
            if (!committedMatch && !proposedMatch)
                issues.Add(new("assembly.mating-axis.attachment.unresolved",
                    $"Convention '{item.AttachmentId}' must match exactly one committed attachment or the exact revision-pinned work-cell proposal."));

            if (!ValidUnitAxis(item.ParentAxisX, item.ParentAxisY, item.ParentAxisZ) ||
                !ValidUnitAxis(item.ChildAxisX, item.ChildAxisY, item.ChildAxisZ))
                issues.Add(new("assembly.mating-axis.axis.invalid",
                    $"Convention '{item.AttachmentId}' requires finite, normalized local axes."));

            if (!Enum.IsDefined(item.Relationship) || !Enum.IsDefined(item.Evidence) ||
                (item.Evidence == AssemblyEvidence.Imported &&
                 string.IsNullOrWhiteSpace(item.EvidenceReference)))
                issues.Add(new("assembly.mating-axis.provenance.invalid",
                    $"Convention '{item.AttachmentId}' requires a valid relationship and evidence provenance."));
        }

        return new(issues);
    }

    private static bool ValidUnitAxis(double x, double y, double z)
    {
        var norm = x * x + y * y + z * z;
        return double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z) &&
            double.IsFinite(norm) && Math.Abs(norm - 1d) <= AxisNormTolerance;
    }
}

/// <summary>
/// Compares the authored local mating axes after transforming them through the
/// resolved interface poses. This is an axis-direction check only; it does not
/// establish contact, insertion depth, clocking, fit, collision, clearance,
/// attachment strength, or joint behavior.
/// </summary>
public static class AssemblyMatingAxisAssessor
{
    public static AssemblyMatingAxisAssessment Assess(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyInterfaceAnchorResolution resolution,
        string attachmentId,
        double maximumAngularDeviationRadians)
    {
        return AssessCore(assembly, anchors, conventions, resolution,
            attachmentId, maximumAngularDeviationRadians, null);
    }

    public static AssemblyMatingAxisAssessment AssessProposal(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyInterfaceAnchorResolution resolution,
        AssemblyWorkCellOperation operation,
        double maximumAngularDeviationRadians)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return AssessCore(assembly, anchors, conventions, resolution,
            operation.ProposedAttachmentId, maximumAngularDeviationRadians, operation);
    }

    private static AssemblyMatingAxisAssessment AssessCore(
        AssemblyDesign assembly,
        AssemblyInterfaceAnchorSet anchors,
        AssemblyMatingAxisConventionSet conventions,
        AssemblyInterfaceAnchorResolution resolution,
        string attachmentId,
        double maximumAngularDeviationRadians,
        AssemblyWorkCellOperation? operation)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(anchors);
        ArgumentNullException.ThrowIfNull(conventions);
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentException.ThrowIfNullOrWhiteSpace(attachmentId);

        var validation = operation is null
            ? AssemblyMatingAxisConventionValidator.Validate(assembly, anchors, conventions)
            : AssemblyMatingAxisConventionValidator.ValidateForProposal(assembly, anchors, conventions, operation);
        var issues = validation.Issues.Select(issue => issue.Code).ToList();

        if (resolution.AssemblyId != assembly.Id ||
            resolution.AssemblyRevision != assembly.Revision ||
            resolution.AnchorRevision != anchors.AnchorRevision ||
            !resolution.IsComplete)
            issues.Add("assembly.mating-axis.pose-resolution.invalid");

        if (!double.IsFinite(maximumAngularDeviationRadians) ||
            maximumAngularDeviationRadians < 0 ||
            maximumAngularDeviationRadians > Math.PI)
            issues.Add("assembly.mating-axis.tolerance.invalid");

        var entries = (conventions.Conventions ?? [])
            .Where(item => item is not null && item.AttachmentId == attachmentId)
            .ToArray();
        if (entries.Length != 1)
            issues.Add("assembly.mating-axis.convention.unresolved");

        var measured = double.NaN;
        var target = double.NaN;
        var within = false;
        if (entries.Length == 1 && resolution.IsComplete)
        {
            var entry = entries[0];
            var parent = resolution.Resolved
                .Where(item => item.Source.InterfaceId == entry.ParentInterfaceId).ToArray();
            var child = resolution.Resolved
                .Where(item => item.Source.InterfaceId == entry.ChildInterfaceId).ToArray();
            if (parent.Length != 1 || child.Length != 1)
                issues.Add("assembly.mating-axis.interface-pose.unresolved");
            else
            {
                var parentAxis = Rotate(parent[0], entry.ParentAxisX, entry.ParentAxisY, entry.ParentAxisZ);
                var childAxis = Rotate(child[0], entry.ChildAxisX, entry.ChildAxisY, entry.ChildAxisZ);
                var dot = Math.Clamp(
                    parentAxis.X * childAxis.X + parentAxis.Y * childAxis.Y + parentAxis.Z * childAxis.Z,
                    -1d, 1d);
                measured = Math.Acos(dot);
                target = entry.Relationship == AssemblyMatingAxisRelationship.Opposed ? Math.PI : 0d;
                var deviation = Math.Abs(measured - target);
                within = double.IsFinite(deviation) &&
                    deviation <= maximumAngularDeviationRadians;
            }
        }

        var ordered = issues.Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal).ToArray();
        return new(attachmentId, measured, target,
            double.IsFinite(measured) && double.IsFinite(target)
                ? Math.Abs(measured - target) : double.NaN,
            within, ordered);
    }

    private static (double X, double Y, double Z) Rotate(
        ResolvedAssemblyInterfaceAnchor pose, double x, double y, double z)
    {
        // q * v * conjugate(q), expanded to avoid temporary quaternion allocations.
        var qx = pose.RotationX;
        var qy = pose.RotationY;
        var qz = pose.RotationZ;
        var qw = pose.RotationW;
        var tx = 2d * (qy * z - qz * y);
        var ty = 2d * (qz * x - qx * z);
        var tz = 2d * (qx * y - qy * x);
        return (
            x + qw * tx + (qy * tz - qz * ty),
            y + qw * ty + (qz * tx - qx * tz),
            z + qw * tz + (qx * ty - qy * tx));
    }
}

public sealed record AssemblyMatingAxisAssessment(
    string AttachmentId,
    double MeasuredAxisAngleRadians,
    double TargetAxisAngleRadians,
    double AngularDeviationRadians,
    bool WithinAngularTolerance,
    IReadOnlyList<string> IssueCodes)
{
    public bool IsEvaluable => IssueCodes.Count == 0;
    public bool IsWithinCriteria => IsEvaluable && WithinAngularTolerance;
}
