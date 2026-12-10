namespace SingularityShipBuilder.Core.Structure;

public enum StructuralDegreeOfFreedom
{
    TranslationX, TranslationY, TranslationZ, RotationX, RotationY, RotationZ
}

public enum StructuralConstraintKind { Fixed, Prescribed }

/// <summary>One nodal kinematic constraint. Translation values are metres; rotations are radians.</summary>
public sealed record StructuralNodalConstraint(
    string NodeId,
    string CoordinateFrameId,
    StructuralDegreeOfFreedom DegreeOfFreedom,
    StructuralConstraintKind Kind,
    decimal? PrescribedValue = null,
    StructuralLoadEvidence Evidence = StructuralLoadEvidence.UserSpecified,
    string? EvidenceReference = null);

/// <summary>
/// Revision-pinned kinematic constraints. Does not represent elastic support stiffness,
/// contact, connection behavior or a solver-ready constraint matrix.
/// </summary>
public sealed record StructuralBoundaryConditionSet(
    Guid VesselDesignId, int VesselDesignRevision, int StructuralModelRevision, int Revision,
    IReadOnlyList<StructuralNodalConstraint> Constraints)
{
    public static StructuralBoundaryConditionSet Create(
        StructuralModel model, IEnumerable<StructuralNodalConstraint>? constraints = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision, 1,
            (constraints ?? []).ToArray());
    }

    public StructuralBoundaryConditionSet Revise(IEnumerable<StructuralNodalConstraint> constraints) =>
        this with { Revision = checked(Revision + 1), Constraints = constraints.ToArray() };
}

public sealed record StructuralBoundaryConditionIssue(string Code, string Message);
public sealed record StructuralBoundaryConditionValidation(IReadOnlyList<StructuralBoundaryConditionIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates support identity and kinematic-input consistency only.</summary>
public static class StructuralBoundaryConditionValidator
{
    public static StructuralBoundaryConditionValidation Validate(
        StructuralModel model, StructuralBoundaryConditionSet boundaryConditions)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(boundaryConditions);
        var issues = new List<StructuralBoundaryConditionIssue>();

        if (boundaryConditions.VesselDesignId != model.VesselDesignId)
            issues.Add(new("structure.boundary.design.identity.mismatch", "Boundary conditions belong to a different vessel-design identity."));
        if (boundaryConditions.VesselDesignRevision != model.VesselDesignRevision)
            issues.Add(new("structure.boundary.design.revision.mismatch", "Boundary conditions target a different vessel-design revision."));
        if (boundaryConditions.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.boundary.structure.revision.mismatch", "Boundary conditions target a different structural-model revision."));
        if (boundaryConditions.Revision <= 0)
            issues.Add(new("structure.boundary.revision.invalid", "Boundary-condition revision must be positive."));
        if (boundaryConditions.Constraints is null)
        {
            issues.Add(new("structure.boundary.constraints.missing", "A boundary-condition set must contain a constraint collection."));
            return new(issues);
        }

        var nodes = model.Nodes.Where(n => n is not null && !string.IsNullOrWhiteSpace(n.Id))
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var seen = new HashSet<(string NodeId, StructuralDegreeOfFreedom DegreeOfFreedom)>();

        foreach (var constraint in boundaryConditions.Constraints)
        {
            if (constraint is null)
            {
                issues.Add(new("structure.boundary.constraint.null", "A boundary-condition set cannot contain a null constraint."));
                continue;
            }

            var node = string.IsNullOrWhiteSpace(constraint.NodeId)
                ? null
                : nodes.GetValueOrDefault(constraint.NodeId);
            if (node is null)
                issues.Add(new("structure.boundary.node.missing", $"Boundary condition references missing node '{constraint.NodeId}'."));

            if (!Enum.IsDefined(constraint.DegreeOfFreedom) ||
                !Enum.IsDefined(constraint.Kind) || !Enum.IsDefined(constraint.Evidence))
                issues.Add(new("structure.boundary.classification.invalid",
                    "Boundary condition contains an unknown degree of freedom, constraint kind or evidence classification."));

            if (string.IsNullOrWhiteSpace(constraint.CoordinateFrameId))
                issues.Add(new("structure.boundary.frame.missing", $"Boundary condition at node '{constraint.NodeId}' needs a coordinate frame."));
            else if (node is not null && constraint.CoordinateFrameId != node.Position.FrameId)
                issues.Add(new("structure.boundary.frame.mismatch",
                    $"Boundary condition at node '{constraint.NodeId}' must use the node's frame until transforms are defined."));

            var valueValid = constraint.Kind switch
            {
                StructuralConstraintKind.Fixed => constraint.PrescribedValue is null,
                StructuralConstraintKind.Prescribed => constraint.PrescribedValue is not null,
                _ => false
            };
            if (!valueValid)
                issues.Add(new("structure.boundary.value.invalid",
                    $"Constraint at node '{constraint.NodeId}' must omit a value when fixed and provide one when prescribed."));

            if (!seen.Add((constraint.NodeId, constraint.DegreeOfFreedom)))
                issues.Add(new("structure.boundary.constraint.duplicate",
                    $"Degree of freedom '{constraint.DegreeOfFreedom}' is constrained more than once at node '{constraint.NodeId}'."));

            if (constraint.Evidence == StructuralLoadEvidence.Imported &&
                string.IsNullOrWhiteSpace(constraint.EvidenceReference))
                issues.Add(new("structure.boundary.provenance.missing",
                    $"Imported boundary condition at node '{constraint.NodeId}' needs an evidence reference."));
        }

        return new(issues);
    }
}
