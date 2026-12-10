namespace SingularityShipBuilder.Core.Structure;

/// <summary>Engineering coordinate expressed in metres within a named reference frame.</summary>
public sealed record StructuralPoint(string FrameId, decimal X, decimal Y, decimal Z);

/// <summary>A named point where structural members and panels meet.</summary>
public sealed record StructuralNode(string Id, string Name, StructuralPoint Position);

public enum StructuralMemberKind
{
    Keel,
    LongitudinalGirder,
    Frame,
    DeckBeam,
    BulkheadStiffener,
    Mast,
    Strut,
    Other
}

/// <summary>
/// A topological member between two structural nodes. Section and material identifiers
/// reference external catalogues; they are not interpreted as strength properties here.
/// </summary>
public sealed record StructuralMember(
    string Id,
    string Name,
    StructuralMemberKind Kind,
    string StartNodeId,
    string EndNodeId,
    string SectionDefinitionId,
    string MaterialPropertyReferenceId);

/// <summary>
/// A plate, shell or panel bounded by an ordered loop of structural node identifiers.
/// Thickness is a design input in metres, not a laminate or strength calculation.
/// </summary>
public sealed record StructuralPanel(
    string Id,
    string Name,
    IReadOnlyList<string> BoundaryNodeIds,
    decimal ThicknessMeters,
    string MaterialPropertyReferenceId);

public enum StructuralLoadEvidence
{
    UserSpecified,
    Imported,
    Assumed,
    Derived
}

/// <summary>
/// A force and moment applied at a node. Components are expressed in the named
/// coordinate frame: newtons and newton-metres respectively.
/// </summary>
public sealed record StructuralNodalLoad(
    string NodeId,
    string CoordinateFrameId,
    decimal ForceXNewtons,
    decimal ForceYNewtons,
    decimal ForceZNewtons,
    decimal MomentXNewtonMeters,
    decimal MomentYNewtonMeters,
    decimal MomentZNewtonMeters,
    StructuralLoadEvidence Evidence,
    string? EvidenceReference = null);

/// <summary>A named, revisioned set of explicit structural input loads.</summary>
public sealed record StructuralLoadCase(
    string Id,
    string Name,
    IReadOnlyList<StructuralNodalLoad> NodalLoads);

/// <summary>
/// Revisioned structural topology and load inputs associated with one exact vessel
/// design revision. This record does not calculate stress, deflection, buckling,
/// fatigue, failure or finite-element results.
/// </summary>
public sealed record StructuralModel(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int Revision,
    IReadOnlyList<StructuralNode> Nodes,
    IReadOnlyList<StructuralMember> Members,
    IReadOnlyList<StructuralPanel> Panels,
    IReadOnlyList<StructuralLoadCase> LoadCases)
{
    public static StructuralModel Create(
        Guid vesselDesignId,
        int vesselDesignRevision,
        IEnumerable<StructuralNode>? nodes = null,
        IEnumerable<StructuralMember>? members = null,
        IEnumerable<StructuralPanel>? panels = null,
        IEnumerable<StructuralLoadCase>? loadCases = null) =>
        new(vesselDesignId, vesselDesignRevision, 1,
            (nodes ?? []).ToArray(),
            (members ?? []).ToArray(),
            (panels ?? []).ToArray(),
            (loadCases ?? []).ToArray());

    public StructuralModel Revise(
        IEnumerable<StructuralNode> nodes,
        IEnumerable<StructuralMember> members,
        IEnumerable<StructuralPanel> panels,
        IEnumerable<StructuralLoadCase> loadCases) =>
        this with
        {
            Revision = checked(Revision + 1),
            Nodes = nodes.ToArray(),
            Members = members.ToArray(),
            Panels = panels.ToArray(),
            LoadCases = loadCases.ToArray()
        };
}

public sealed record StructuralModelIssue(string Code, string Message);

public sealed record StructuralModelValidation(IReadOnlyList<StructuralModelIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates topology and input references only; it is not a structural solver.</summary>
public static class StructuralModelValidator
{
    public static StructuralModelValidation Validate(StructuralModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var issues = new List<StructuralModelIssue>();
        if (model.VesselDesignId == Guid.Empty)
            issues.Add(new("structure.design.id.required", "A vessel design identity is required."));
        if (model.VesselDesignRevision <= 0 || model.Revision <= 0)
            issues.Add(new("structure.revision.invalid", "Design and structural revisions must be positive."));

        var nodesById = model.Nodes
            .Where(node => !string.IsNullOrWhiteSpace(node.Id))
            .GroupBy(node => node.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var nodeIds = nodesById.Keys.ToHashSet(StringComparer.Ordinal);
        AddDuplicateIssues(model.Nodes.Select(x => x.Id), "structure.node.duplicate", issues);
        AddDuplicateIssues(model.Members.Select(x => x.Id), "structure.member.duplicate", issues);
        AddDuplicateIssues(model.Panels.Select(x => x.Id), "structure.panel.duplicate", issues);
        AddDuplicateIssues(model.LoadCases.Select(x => x.Id), "structure.loadcase.duplicate", issues);

        foreach (var node in model.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id) || string.IsNullOrWhiteSpace(node.Name) ||
                string.IsNullOrWhiteSpace(node.Position.FrameId))
                issues.Add(new("structure.node.identity.invalid", $"Node '{node.Id}' needs an id, name and coordinate frame."));
        }

        foreach (var member in model.Members)
        {
            var hasStart = nodesById.TryGetValue(member.StartNodeId, out var start);
            var hasEnd = nodesById.TryGetValue(member.EndNodeId, out var end);
            if (!hasStart || !hasEnd)
                issues.Add(new("structure.member.endpoint.missing", $"Member '{member.Id}' references a missing endpoint node."));
            if (member.StartNodeId == member.EndNodeId)
                issues.Add(new("structure.member.zero.length", $"Member '{member.Id}' must connect two distinct nodes."));
            if (hasStart && hasEnd && start!.Position.FrameId != end!.Position.FrameId)
                issues.Add(new("structure.member.frame.mismatch", $"Member '{member.Id}' endpoints must use the same coordinate frame until transforms are defined."));
            else if (hasStart && hasEnd &&
                     start!.Position.X == end!.Position.X &&
                     start!.Position.Y == end!.Position.Y &&
                     start!.Position.Z == end!.Position.Z)
                issues.Add(new("structure.member.geometry.zero-length",
                    $"Member '{member.Id}' endpoints occupy the same coordinates and do not define a non-zero geometric length."));
            if (string.IsNullOrWhiteSpace(member.SectionDefinitionId) ||
                string.IsNullOrWhiteSpace(member.MaterialPropertyReferenceId))
                issues.Add(new("structure.member.definition.missing", $"Member '{member.Id}' needs section and material references."));
        }

        foreach (var panel in model.Panels)
        {
            var boundaryNodes = panel.BoundaryNodeIds
                .Where(nodeIds.Contains)
                .Select(id => nodesById[id])
                .ToArray();
            if (panel.BoundaryNodeIds.Count < 3 ||
                panel.BoundaryNodeIds.Any(id => !nodeIds.Contains(id)) ||
                panel.BoundaryNodeIds.Distinct(StringComparer.Ordinal).Count() != panel.BoundaryNodeIds.Count)
                issues.Add(new("structure.panel.boundary.invalid", $"Panel '{panel.Id}' needs at least three distinct existing boundary nodes."));
            if (boundaryNodes.Select(node => node.Position.FrameId).Distinct(StringComparer.Ordinal).Count() > 1)
                issues.Add(new("structure.panel.frame.mismatch", $"Panel '{panel.Id}' boundary nodes must use the same coordinate frame until transforms are defined."));
            if (panel.ThicknessMeters <= 0)
                issues.Add(new("structure.panel.thickness.invalid", $"Panel '{panel.Id}' thickness must be greater than zero metres."));
            if (string.IsNullOrWhiteSpace(panel.MaterialPropertyReferenceId))
                issues.Add(new("structure.panel.material.missing", $"Panel '{panel.Id}' needs a material-property reference."));
        }

        foreach (var loadCase in model.LoadCases)
        foreach (var load in loadCase.NodalLoads)
        {
            if (!nodesById.TryGetValue(load.NodeId, out var node))
                issues.Add(new("structure.load.node.missing", $"Load case '{loadCase.Id}' references missing node '{load.NodeId}'."));
            if (string.IsNullOrWhiteSpace(load.CoordinateFrameId))
                issues.Add(new("structure.load.frame.missing", $"Load case '{loadCase.Id}' contains a load without a coordinate frame."));
            else if (node is not null && load.CoordinateFrameId != node.Position.FrameId)
                issues.Add(new("structure.load.frame.mismatch", $"Load case '{loadCase.Id}' must use the target node's frame until transforms are defined."));
            if (load.Evidence == StructuralLoadEvidence.Imported &&
                string.IsNullOrWhiteSpace(load.EvidenceReference))
                issues.Add(new("structure.load.provenance.missing", $"Imported load in case '{loadCase.Id}' needs an evidence reference."));
        }

        return new StructuralModelValidation(issues);
    }

    private static void AddDuplicateIssues(
        IEnumerable<string> ids,
        string code,
        ICollection<StructuralModelIssue> issues)
    {
        foreach (var duplicate in ids.Where(id => !string.IsNullOrWhiteSpace(id))
                     .GroupBy(id => id, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1)
                     .Select(group => group.Key))
            issues.Add(new(code, $"Identifier '{duplicate}' is used more than once."));
    }
}
