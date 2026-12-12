namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// Rigid local-to-parent frame placement. Translation is metres; rotation is a
/// unit quaternion. This record defines transform data but does not apply it to geometry.
/// </summary>
public sealed record StructuralFrameTransform(
    decimal TranslationXMetres,
    decimal TranslationYMetres,
    decimal TranslationZMetres,
    decimal RotationX,
    decimal RotationY,
    decimal RotationZ,
    decimal RotationW);

/// <summary>A named coordinate frame in a vessel-local frame hierarchy.</summary>
public sealed record StructuralCoordinateFrame(
    string Id,
    string? ParentFrameId,
    StructuralFrameTransform LocalToParent);

/// <summary>
/// Immutable, revisioned coordinate-frame hierarchy for one exact structural-model snapshot.
/// The root frame is vessel-local and has an identity transform.
/// </summary>
public sealed record StructuralCoordinateFrameSet(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int StructuralModelRevision,
    int Revision,
    string RootFrameId,
    IReadOnlyList<StructuralCoordinateFrame> Frames)
{
    public static StructuralCoordinateFrameSet Create(
        StructuralModel model,
        string rootFrameId,
        IEnumerable<StructuralCoordinateFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(frames);
        return new(model.VesselDesignId, model.VesselDesignRevision, model.Revision,
            1, rootFrameId, frames.ToArray());
    }

    public StructuralCoordinateFrameSet Revise(
        string rootFrameId,
        IEnumerable<StructuralCoordinateFrame> frames) =>
        this with
        {
            Revision = checked(Revision + 1),
            RootFrameId = rootFrameId,
            Frames = frames.ToArray()
        };
}

public sealed record StructuralCoordinateFrameIssue(string Code, string Message);
public sealed record StructuralCoordinateFrameValidation(
    IReadOnlyList<StructuralCoordinateFrameIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates a revision-pinned rigid-frame hierarchy, its transforms and all frame
/// references in the structural model. It does not transform geometry, loads or constraints.
/// </summary>
public static class StructuralCoordinateFrameValidator
{
    private const decimal Tolerance = 0.000001m;

    public static StructuralCoordinateFrameValidation Validate(
        StructuralModel model,
        StructuralCoordinateFrameSet frameSet)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(frameSet);
        var issues = new List<StructuralCoordinateFrameIssue>();

        if (frameSet.VesselDesignId != model.VesselDesignId ||
            frameSet.VesselDesignRevision != model.VesselDesignRevision ||
            frameSet.StructuralModelRevision != model.Revision)
            issues.Add(new("structure.frames.model.pin.mismatch",
                "Coordinate frames must target the exact vessel-design and structural-model revisions."));
        if (frameSet.Revision <= 0)
            issues.Add(new("structure.frames.revision.invalid",
                "Coordinate-frame set revision must be positive."));
        if (frameSet.Frames is null)
        {
            issues.Add(new("structure.frames.items.missing",
                "A coordinate-frame set must contain a frame collection."));
            return new(issues);
        }

        var validFrames = frameSet.Frames.Where(frame => frame is not null).ToArray();
        if (validFrames.Length != frameSet.Frames.Count)
            issues.Add(new("structure.frames.null", "Coordinate-frame collection cannot contain null entries."));

        var byId = validFrames
            .Where(frame => !string.IsNullOrWhiteSpace(frame.Id))
            .GroupBy(frame => frame.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        foreach (var duplicate in byId.Where(pair => pair.Value.Length > 1))
            issues.Add(new("structure.frames.id.duplicate",
                $"Coordinate-frame identifier '{duplicate.Key}' is defined more than once."));

        if (string.IsNullOrWhiteSpace(frameSet.RootFrameId) ||
            !byId.TryGetValue(frameSet.RootFrameId, out var rootDefinitions) ||
            rootDefinitions.Length != 1)
            issues.Add(new("structure.frames.root.unresolved",
                "The root frame must resolve to exactly one coordinate-frame definition."));

        foreach (var frame in validFrames)
        {
            if (string.IsNullOrWhiteSpace(frame.Id))
                issues.Add(new("structure.frames.id.required", "Every coordinate frame needs an identifier."));
            if (frame.LocalToParent is null)
            {
                issues.Add(new("structure.frames.transform.missing",
                    $"Coordinate frame '{frame.Id}' needs a local-to-parent transform."));
                continue;
            }

            var transform = frame.LocalToParent;
            if (!Finite(transform))
                issues.Add(new("structure.frames.transform.nonfinite",
                    $"Coordinate frame '{frame.Id}' transform components must be finite."));
            else
            {
                var norm = transform.RotationX * transform.RotationX +
                           transform.RotationY * transform.RotationY +
                           transform.RotationZ * transform.RotationZ +
                           transform.RotationW * transform.RotationW;
                if (Math.Abs(norm - 1m) > Tolerance)
                    issues.Add(new("structure.frames.rotation.not-unit",
                        $"Coordinate frame '{frame.Id}' rotation quaternion must be normalized."));
            }

            if (frame.Id == frameSet.RootFrameId)
            {
                if (frame.ParentFrameId is not null || !IsIdentity(transform))
                    issues.Add(new("structure.frames.root.transform.invalid",
                        "The root frame must have no parent and an identity local transform."));
            }
            else if (string.IsNullOrWhiteSpace(frame.ParentFrameId) ||
                     !byId.ContainsKey(frame.ParentFrameId))
                issues.Add(new("structure.frames.parent.unresolved",
                    $"Coordinate frame '{frame.Id}' references an unresolved parent frame."));
        }

        if (byId.TryGetValue(frameSet.RootFrameId, out rootDefinitions) &&
            rootDefinitions.Length == 1)
        {
            foreach (var frame in validFrames.Where(frame => !string.IsNullOrWhiteSpace(frame.Id)))
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                var current = frame;
                while (current.ParentFrameId is not null)
                {
                    if (!visited.Add(current.Id))
                    {
                        issues.Add(new("structure.frames.hierarchy.cycle",
                            $"Coordinate-frame hierarchy contains a cycle reachable from '{frame.Id}'."));
                        break;
                    }
                    if (!byId.TryGetValue(current.ParentFrameId, out var parents) || parents.Length != 1)
                        break;
                    current = parents[0];
                }
                if (current.Id != frameSet.RootFrameId && !issues.Any(issue =>
                        issue.Code == "structure.frames.hierarchy.cycle" &&
                        issue.Message.Contains(frame.Id, StringComparison.Ordinal)))
                    issues.Add(new("structure.frames.hierarchy.disconnected",
                        $"Coordinate frame '{frame.Id}' does not resolve to root frame '{frameSet.RootFrameId}'."));
            }
        }

        var knownIds = byId.Where(pair => pair.Value.Length == 1)
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var node in model.Nodes)
            if (!knownIds.Contains(node.Position.FrameId))
                issues.Add(new("structure.frames.node.unresolved",
                    $"Node '{node.Id}' references unresolved coordinate frame '{node.Position.FrameId}'."));
        foreach (var loadCase in model.LoadCases)
        foreach (var load in loadCase.NodalLoads)
            if (!knownIds.Contains(load.CoordinateFrameId))
                issues.Add(new("structure.frames.load.unresolved",
                    $"Load case '{loadCase.Id}' references unresolved coordinate frame '{load.CoordinateFrameId}'."));

        return new(issues);
    }

    private static bool Finite(StructuralFrameTransform value) =>
        decimal.Abs(value.TranslationXMetres) <= decimal.MaxValue &&
        decimal.Abs(value.TranslationYMetres) <= decimal.MaxValue &&
        decimal.Abs(value.TranslationZMetres) <= decimal.MaxValue &&
        decimal.Abs(value.RotationX) <= decimal.MaxValue &&
        decimal.Abs(value.RotationY) <= decimal.MaxValue &&
        decimal.Abs(value.RotationZ) <= decimal.MaxValue &&
        decimal.Abs(value.RotationW) <= decimal.MaxValue;

    private static bool IsIdentity(StructuralFrameTransform value) =>
        value.TranslationXMetres == 0m && value.TranslationYMetres == 0m &&
        value.TranslationZMetres == 0m && value.RotationX == 0m &&
        value.RotationY == 0m && value.RotationZ == 0m &&
        value.RotationW == 1m;
}