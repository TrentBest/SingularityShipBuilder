using System.Collections.ObjectModel;
using TheSingularityWorkshop.Physics.Collision;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Combined immutable static obstacle set for one exact vessel design, arrangement revision, and deck.
/// This is source geometry data only; Physics owns queries and movement response.
/// </summary>
public sealed class InteriorCollisionObstacleSnapshot
{
    public Guid VesselDesignId { get; }
    public int VesselDesignRevision { get; }
    public int ArrangementRevision { get; }
    public string DeckId { get; }
    public int WallObstacleCount { get; }
    public int SlabObstacleCount { get; }
    public IReadOnlyList<StaticAabbObstacle> Obstacles { get; }

    internal InteriorCollisionObstacleSnapshot(
        Guid vesselDesignId,
        int vesselDesignRevision,
        int arrangementRevision,
        string deckId,
        int wallObstacleCount,
        int slabObstacleCount,
        IEnumerable<StaticAabbObstacle> obstacles)
    {
        VesselDesignId = vesselDesignId;
        VesselDesignRevision = vesselDesignRevision;
        ArrangementRevision = arrangementRevision;
        DeckId = deckId;
        WallObstacleCount = wallObstacleCount;
        SlabObstacleCount = slabObstacleCount;
        Obstacles = new ReadOnlyCollection<StaticAabbObstacle>(obstacles.ToArray());
    }
}

public sealed record InteriorCollisionObstacleIssue(string Code, string Message);

public sealed record InteriorCollisionObstacleSnapshotResult(
    InteriorCollisionObstacleSnapshot? Snapshot,
    IReadOnlyList<InteriorCollisionObstacleIssue> Issues)
{
    public bool IsSuccess => Snapshot is not null && Issues.Count == 0;
}

/// <summary>
/// Combines independently generated wall and slab snapshots only when every source pin agrees.
/// No geometry is transformed, repaired, deduplicated, or inferred during composition.
/// </summary>
public static class InteriorCollisionObstacleSnapshotComposer
{
    public static InteriorCollisionObstacleSnapshotResult Compose(
        InteriorWallObstacleSnapshot walls,
        InteriorDeckSlabObstacleSnapshot slabs)
    {
        ArgumentNullException.ThrowIfNull(walls);
        ArgumentNullException.ThrowIfNull(slabs);

        if (walls.VesselDesignId != slabs.VesselDesignId ||
            walls.VesselDesignRevision != slabs.VesselDesignRevision ||
            walls.ArrangementRevision != slabs.ArrangementRevision ||
            !string.Equals(walls.DeckId, slabs.DeckId, StringComparison.Ordinal))
            return Failure("interior_collision_snapshot.source_pin_mismatch",
                "Wall and slab snapshots must identify the same vessel, design revision, arrangement revision, and deck.");

        var obstacles = walls.Obstacles.Concat(slabs.Obstacles).ToArray();
        var duplicateIds = obstacles
            .GroupBy(obstacle => obstacle.ObstacleId, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        if (duplicateIds.Length > 0)
            return Failure("interior_collision_snapshot.obstacle_id.duplicate",
                $"Combined wall/slab snapshots contain duplicate obstacle IDs: {string.Join(", ", duplicateIds)}.");

        return new(new InteriorCollisionObstacleSnapshot(
            walls.VesselDesignId,
            walls.VesselDesignRevision,
            walls.ArrangementRevision,
            walls.DeckId,
            walls.Obstacles.Count,
            slabs.Obstacles.Count,
            obstacles), Array.Empty<InteriorCollisionObstacleIssue>());
    }

    private static InteriorCollisionObstacleSnapshotResult Failure(string code, string message) =>
        new(null, new ReadOnlyCollection<InteriorCollisionObstacleIssue>(
            new[] { new InteriorCollisionObstacleIssue(code, message) }));
}
