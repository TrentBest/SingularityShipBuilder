namespace SingularityShipBuilder.Core.Structure;

/// <summary>
/// A resolved rigid transform from a named frame into the vessel-root frame.
/// Translation is expressed in metres; rotation is a normalized quaternion.
/// </summary>
public sealed record StructuralRootTransform(
    decimal TranslationXMetres,
    decimal TranslationYMetres,
    decimal TranslationZMetres,
    decimal RotationX,
    decimal RotationY,
    decimal RotationZ,
    decimal RotationW);

/// <summary>A point expressed in the vessel-root coordinate frame.</summary>
public sealed record StructuralRootPoint(decimal XMetres, decimal YMetres, decimal ZMetres);

/// <summary>A direction or free vector expressed in vessel-root axes; no translation is applied.</summary>
public sealed record StructuralRootVector(decimal X, decimal Y, decimal Z);

/// <summary>
/// A nodal load with force and moment components expressed in vessel-root axes.
/// The moment remains referenced to the same physical node; this conversion rotates
/// components but does not shift the moment reference point.
/// </summary>
public sealed record StructuralRootLoad(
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

/// <summary>
/// Resolves authored local-to-parent frame definitions into the vessel-root frame
/// and converts points between those frames. Call StructuralCoordinateFrameValidator
/// against the associated StructuralModel before consuming results; this helper checks
/// the requested chain but does not validate model revision pins or every unrelated frame.
/// It does not alter the source model.
/// </summary>
public static class StructuralCoordinateFrameResolver
{
    private const decimal Tolerance = 0.000001m;

    /// <summary>
    /// Attempts to compose the requested frame's local-to-parent chain into a
    /// local-to-vessel-root transform. Invalid, ambiguous, disconnected or cyclic
    /// hierarchies return false.
    /// </summary>
    public static bool TryResolveToRoot(
        StructuralCoordinateFrameSet frameSet,
        string frameId,
        out StructuralRootTransform? resolved)
    {
        ArgumentNullException.ThrowIfNull(frameSet);
        resolved = null;
        if (string.IsNullOrWhiteSpace(frameId) ||
            string.IsNullOrWhiteSpace(frameSet.RootFrameId) ||
            frameSet.Frames is null)
            return false;

        var definitions = frameSet.Frames
            .Where(frame => frame is not null && !string.IsNullOrWhiteSpace(frame.Id))
            .GroupBy(frame => frame.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        if (definitions.Values.Any(group => group.Length != 1) ||
            !definitions.TryGetValue(frameSet.RootFrameId, out var roots) ||
            roots.Length != 1 ||
            !definitions.TryGetValue(frameId, out var requested) ||
            requested.Length != 1)
            return false;

        var root = roots[0];
        if (root.ParentFrameId is not null || !IsIdentity(root.LocalToParent) ||
            !IsUsable(root.LocalToParent))
            return false;

        var chain = new List<StructuralCoordinateFrame>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var current = requested[0];
        while (current.Id != frameSet.RootFrameId)
        {
            if (!visited.Add(current.Id) || !IsUsable(current.LocalToParent) ||
                string.IsNullOrWhiteSpace(current.ParentFrameId) ||
                !definitions.TryGetValue(current.ParentFrameId, out var parents) ||
                parents.Length != 1)
                return false;
            chain.Add(current);
            current = parents[0];
        }

        var accumulated = Identity();
        for (var index = chain.Count - 1; index >= 0; index--)
            accumulated = Compose(accumulated, chain[index].LocalToParent);

        resolved = accumulated;
        return true;
    }

    /// <summary>Converts a point from its declared frame into vessel-root metres.</summary>
    public static bool TryTransformPointToRoot(
        StructuralCoordinateFrameSet frameSet,
        StructuralPoint point,
        out StructuralRootPoint? transformed)
    {
        ArgumentNullException.ThrowIfNull(frameSet);
        ArgumentNullException.ThrowIfNull(point);
        transformed = null;
        if (!TryResolveToRoot(frameSet, point.FrameId, out var frame) || frame is null)
            return false;

        var rotated = Rotate(frame, point.X, point.Y, point.Z);
        transformed = new(
            rotated.X + frame.TranslationXMetres,
            rotated.Y + frame.TranslationYMetres,
            rotated.Z + frame.TranslationZMetres);
        return true;
    }

    /// <summary>
    /// Rotates a free vector from its declared frame into vessel-root axes.
    /// Translation is deliberately ignored because vectors are not points.
    /// </summary>
    public static bool TryTransformVectorToRoot(
        StructuralCoordinateFrameSet frameSet,
        string frameId,
        decimal x,
        decimal y,
        decimal z,
        out StructuralRootVector? transformed)
    {
        ArgumentNullException.ThrowIfNull(frameSet);
        transformed = null;
        if (!TryResolveToRoot(frameSet, frameId, out var frame) || frame is null)
            return false;
        var rotated = Rotate(frame, x, y, z);
        transformed = new(rotated.X, rotated.Y, rotated.Z);
        return true;
    }

    /// <summary>
    /// Rotates a nodal force and moment into vessel-root axes. Because the load remains
    /// applied at the same node, this does not introduce a moment-arm shift. Validate
    /// the frame set against its StructuralModel before consuming this result.
    /// </summary>
    public static bool TryTransformLoadToRoot(
        StructuralCoordinateFrameSet frameSet,
        StructuralNodalLoad load,
        out StructuralRootLoad? transformed)
    {
        ArgumentNullException.ThrowIfNull(frameSet);
        ArgumentNullException.ThrowIfNull(load);
        transformed = null;
        if (!TryResolveToRoot(frameSet, load.CoordinateFrameId, out var frame) || frame is null)
            return false;

        var force = Rotate(frame, load.ForceXNewtons, load.ForceYNewtons, load.ForceZNewtons);
        var moment = Rotate(frame, load.MomentXNewtonMeters, load.MomentYNewtonMeters,
            load.MomentZNewtonMeters);
        transformed = new StructuralRootLoad(
            load.NodeId, frameSet.RootFrameId,
            force.X, force.Y, force.Z,
            moment.X, moment.Y, moment.Z,
            load.Evidence, load.EvidenceReference);
        return true;
    }

    private static StructuralRootTransform Compose(
        StructuralRootTransform parentToRoot,
        StructuralFrameTransform childToParent)
    {
        var translated = Rotate(parentToRoot,
            childToParent.TranslationXMetres,
            childToParent.TranslationYMetres,
            childToParent.TranslationZMetres);
        var rotation = Multiply(
            parentToRoot.RotationX, parentToRoot.RotationY,
            parentToRoot.RotationZ, parentToRoot.RotationW,
            childToParent.RotationX, childToParent.RotationY,
            childToParent.RotationZ, childToParent.RotationW);
        var normalized = Normalize(rotation.X, rotation.Y, rotation.Z, rotation.W);
        return new(
            translated.X + parentToRoot.TranslationXMetres,
            translated.Y + parentToRoot.TranslationYMetres,
            translated.Z + parentToRoot.TranslationZMetres,
            normalized.X, normalized.Y, normalized.Z, normalized.W);
    }

    private static (decimal X, decimal Y, decimal Z) Rotate(
        StructuralRootTransform transform, decimal x, decimal y, decimal z)
    {
        var tx = 2m * (transform.RotationY * z - transform.RotationZ * y);
        var ty = 2m * (transform.RotationZ * x - transform.RotationX * z);
        var tz = 2m * (transform.RotationX * y - transform.RotationY * x);
        return (
            x + transform.RotationW * tx +
                transform.RotationY * tz - transform.RotationZ * ty,
            y + transform.RotationW * ty +
                transform.RotationZ * tx - transform.RotationX * tz,
            z + transform.RotationW * tz +
                transform.RotationX * ty - transform.RotationY * tx);
    }

    private static (decimal X, decimal Y, decimal Z, decimal W) Multiply(
        decimal ax, decimal ay, decimal az, decimal aw,
        decimal bx, decimal by, decimal bz, decimal bw) =>
        (aw * bx + ax * bw + ay * bz - az * by,
         aw * by - ax * bz + ay * bw + az * bx,
         aw * bz + ax * by - ay * bx + az * bw,
         aw * bw - ax * bx - ay * by - az * bz);

    private static (decimal X, decimal Y, decimal Z, decimal W) Normalize(
        decimal x, decimal y, decimal z, decimal w)
    {
        var lengthSquared = x * x + y * y + z * z + w * w;
        var length = (decimal)Math.Sqrt((double)lengthSquared);
        return (x / length, y / length, z / length, w / length);
    }

    private static bool IsUsable(StructuralFrameTransform? transform)
    {
        if (transform is null ||
            Math.Abs(transform.RotationX) > 1m ||
            Math.Abs(transform.RotationY) > 1m ||
            Math.Abs(transform.RotationZ) > 1m ||
            Math.Abs(transform.RotationW) > 1m)
            return false;
        var norm = transform.RotationX * transform.RotationX +
                   transform.RotationY * transform.RotationY +
                   transform.RotationZ * transform.RotationZ +
                   transform.RotationW * transform.RotationW;
        return Math.Abs(norm - 1m) <= Tolerance;
    }

    private static bool IsIdentity(StructuralFrameTransform? transform) =>
        transform is not null &&
        transform.TranslationXMetres == 0m &&
        transform.TranslationYMetres == 0m &&
        transform.TranslationZMetres == 0m &&
        transform.RotationX == 0m &&
        transform.RotationY == 0m &&
        transform.RotationZ == 0m &&
        transform.RotationW == 1m;

    private static StructuralRootTransform Identity() =>
        new(0m, 0m, 0m, 0m, 0m, 0m, 1m);
}
