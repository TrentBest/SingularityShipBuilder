using TheSingularityWorkshop.Physics.Geology;
using TheSingularityWorkshop.Physics.Spatial;

namespace SingularityShipBuilder.Core.Operations;

/// <summary>
/// Explicit binding between a ShipBuilder asteroid geometry revision and one immutable
/// Physics geological-volume revision. The binding is supplied by the world owner; it is
/// not inferred from geometry, material IDs, or matching revision numbers.
/// </summary>
public sealed record AsteroidSurveyPhysicsVolumeBinding(
    Guid AsteroidId,
    int AsteroidRevision,
    int GeometryRevision,
    string PhysicsDatasetId,
    string PhysicsVolumeRevisionId,
    string PhysicsSourceRevision);

/// <summary>
/// A direct Physics material-occupancy observation at one world-space point.
/// Material IDs remain catalogue identities; this record does not attach physical properties.
/// </summary>
public sealed record AsteroidSurveyPhysicsMaterialObservation(
    AsteroidSurveyPhysicsVolumeBinding Binding,
    double WorldX,
    double WorldY,
    double WorldZ,
    string CoordinateFrameId,
    string LinearUnit,
    string AxisConvention,
    string VerticalDatum,
    string VerticalPositiveDirection,
    string MaterialCatalogId,
    GeologicalVoxelMaterialQueryStatus3d Status,
    int? MaterialId,
    string? LayerId,
    string? FormationEventId);

public sealed record AsteroidSurveyPhysicsProbeIssue(string Code, string Message);

public sealed record AsteroidSurveyPhysicsProbeResult(
    AsteroidSurveyPhysicsMaterialObservation? Observation,
    IReadOnlyList<AsteroidSurveyPhysicsProbeIssue> Issues)
{
    public bool IsSuccess => Observation is not null && Issues.Count == 0;
}

/// <summary>
/// Adapts Physics-owned geological voxel queries into explicit ShipBuilder asteroid-world
/// observations. This is world-state evidence, not a simulated sensor reading or resource assay.
/// </summary>
public static class AsteroidSurveyPhysicsMaterialProbe
{
    public static AsteroidSurveyPhysicsProbeResult Query(
        AsteroidSurveySourcePin asteroidSource,
        AsteroidSurveyPhysicsVolumeBinding binding,
        GeologicalVoxelVolumeRevision3d physicsRevision,
        Vector3d worldPosition)
    {
        ArgumentNullException.ThrowIfNull(asteroidSource);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(physicsRevision);

        var issues = new List<AsteroidSurveyPhysicsProbeIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (asteroidSource.AsteroidId != binding.AsteroidId ||
            asteroidSource.AsteroidRevision != binding.AsteroidRevision ||
            asteroidSource.GeometryRevision != binding.GeometryRevision)
            Add("survey.physics.binding.asteroid.stale",
                "The Physics volume binding does not match the selected asteroid and geometry revisions.");

        if (!StringComparer.OrdinalIgnoreCase.Equals(
                asteroidSource.PhysicsSourceRevision, binding.PhysicsSourceRevision) ||
            !StringComparer.OrdinalIgnoreCase.Equals(
                physicsRevision.Envelope.SourceRevision, binding.PhysicsSourceRevision))
            Add("survey.physics.binding.source.stale",
                "The Physics volume source commit does not match the exact pinned Physics source revision.");

        if (!StringComparer.Ordinal.Equals(binding.PhysicsDatasetId, physicsRevision.DatasetId) ||
            !StringComparer.Ordinal.Equals(binding.PhysicsVolumeRevisionId, physicsRevision.RevisionId))
            Add("survey.physics.binding.volume.stale",
                "The Physics geological dataset/revision does not match the declared asteroid-volume binding.");

        if (!StringComparer.Ordinal.Equals(asteroidSource.CoordinateFrameId, physicsRevision.Envelope.CoordinateFrameId))
            Add("survey.physics.binding.frame.mismatch",
                "The Physics volume coordinate frame differs from the asteroid source frame.");

        if (!StringComparer.Ordinal.Equals(asteroidSource.SpatialUnit, physicsRevision.Envelope.LinearUnit))
            Add("survey.physics.binding.unit.mismatch",
                "The Physics volume linear unit differs from the asteroid source unit.");

        if (issues.Count > 0)
            return new AsteroidSurveyPhysicsProbeResult(null, issues.AsReadOnly());

        var query = physicsRevision.QueryMaterialAt(worldPosition);
        var provenance = query.Provenance;
        var observation = new AsteroidSurveyPhysicsMaterialObservation(
            binding,
            worldPosition.X,
            worldPosition.Y,
            worldPosition.Z,
            query.CoordinateFrameId,
            query.LinearUnit,
            query.AxisConvention,
            query.VerticalDatum,
            query.VerticalPositiveDirection,
            query.MaterialCatalogId,
            query.Status,
            query.MaterialId,
            provenance?.LayerId,
            provenance?.FormationEventId);

        return new AsteroidSurveyPhysicsProbeResult(observation, Array.Empty<AsteroidSurveyPhysicsProbeIssue>());
    }
}
