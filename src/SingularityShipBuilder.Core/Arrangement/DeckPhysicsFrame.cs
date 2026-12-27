namespace SingularityShipBuilder.Core.Arrangement;

/// <summary>Cardinal direction of one positive deck-plan axis in the Physics world frame.</summary>
public enum DeckPlanAxisDirection
{
    PositiveX,
    NegativeX,
    PositiveZ,
    NegativeZ
}

/// <summary>A point expressed in the Physics world frame, in metres (world Y is vertical).</summary>
public readonly record struct PhysicsFramePoint(decimal X, decimal Y, decimal Z);

/// <summary>
/// Explicit axis-aligned mapping from one deck's 2D plan coordinate space into Physics world space.
/// The plan origin maps to the authored world X/Z origin; deck elevation maps to world Y.
/// </summary>
/// <remarks>
/// This v1 mapping supports only cardinal rotations/reflections. It deliberately does not
/// approximate angled geometry, apply a vessel pose, or create collision obstacles. Plan units are converted to metres using the explicit positive PlanUnitsToMetres scale.
/// </remarks>
public sealed record DeckPhysicsFrame(
    string CoordinateSpaceId,
    decimal OriginXMetres,
    decimal OriginZMetres,
    DeckPlanAxisDirection PlanXAxisDirection,
    DeckPlanAxisDirection PlanYAxisDirection)
{
    /// <summary>Explicit conversion from one plan-coordinate unit to metres; required for Physics mapping.</summary>
    public decimal? PlanUnitsToMetres { get; init; }

    /// <summary>Maps a point and deck elevation into the Physics world frame.</summary>
    public PhysicsFramePoint ToPhysicsPoint(ArrangementPoint point, decimal deckElevationMetres)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (point.CoordinateSpaceId != CoordinateSpaceId)
            throw new ArgumentException("The plan point must use this frame's coordinate-space identity.", nameof(point));
        if (PlanUnitsToMetres is not > 0m)
            throw new InvalidOperationException("The deck Physics frame requires an explicitly authored positive plan-units-to-metres scale.");
        if (!Enum.IsDefined(PlanXAxisDirection) || !Enum.IsDefined(PlanYAxisDirection) ||
            UsesSameWorldAxis(PlanXAxisDirection, PlanYAxisDirection))
            throw new InvalidOperationException("The deck Physics frame must use two orthogonal cardinal plan axes.");

        var x = OriginXMetres;
        var z = OriginZMetres;
        ApplyAxis(PlanXAxisDirection, point.X * PlanUnitsToMetres.Value, ref x, ref z);
        ApplyAxis(PlanYAxisDirection, point.Y * PlanUnitsToMetres.Value, ref x, ref z);
        return new PhysicsFramePoint(x, deckElevationMetres, z);
    }

    internal static bool UsesSameWorldAxis(DeckPlanAxisDirection first, DeckPlanAxisDirection second) =>
        IsWorldX(first) == IsWorldX(second);

    private static bool IsWorldX(DeckPlanAxisDirection direction) =>
        direction is DeckPlanAxisDirection.PositiveX or DeckPlanAxisDirection.NegativeX;

    private static void ApplyAxis(DeckPlanAxisDirection direction, decimal distance, ref decimal x, ref decimal z)
    {
        var signedDistance = direction is DeckPlanAxisDirection.NegativeX or DeckPlanAxisDirection.NegativeZ
            ? -distance
            : distance;
        if (IsWorldX(direction))
            x += signedDistance;
        else
            z += signedDistance;
    }
}
