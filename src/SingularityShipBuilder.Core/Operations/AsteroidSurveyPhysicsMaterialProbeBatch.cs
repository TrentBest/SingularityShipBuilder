using TheSingularityWorkshop.Physics.Geology;
using TheSingularityWorkshop.Physics.Spatial;

namespace SingularityShipBuilder.Core.Operations;

/// <summary>One explicitly identified world-space sample requested from a pinned asteroid volume.</summary>
public sealed record AsteroidSurveyPhysicsProbeSample(string SampleId, Vector3d WorldPosition);

/// <summary>A direct Physics observation paired with the stable identity of its requested sample.</summary>
public sealed record AsteroidSurveyPhysicsProbeSampleObservation(
    string SampleId,
    AsteroidSurveyPhysicsMaterialObservation Observation);

/// <summary>Result of one bounded, deterministic material-observation sweep.</summary>
public sealed record AsteroidSurveyPhysicsProbeBatchResult(
    IReadOnlyList<AsteroidSurveyPhysicsProbeSampleObservation>? Observations,
    IReadOnlyList<AsteroidSurveyPhysicsProbeIssue> Issues)
{
    public bool IsSuccess => Observations is not null && Issues.Count == 0;
}

/// <summary>
/// Executes bounded direct Physics voxel queries against one immutable, revision-pinned
/// geological volume. This is a spatial material-observation sweep, not a sensor simulation,
/// assay, composition estimate, or mining operation. Failed batches never expose partial results.
/// </summary>
public static class AsteroidSurveyPhysicsMaterialProbeBatch
{
    public const int MaximumSamples = 4096;

    public static AsteroidSurveyPhysicsProbeBatchResult Query(
        AsteroidSurveySourcePin asteroidSource,
        AsteroidSurveyPhysicsVolumeBinding binding,
        GeologicalVoxelVolumeRevision3d physicsRevision,
        IReadOnlyList<AsteroidSurveyPhysicsProbeSample> samples)
    {
        ArgumentNullException.ThrowIfNull(asteroidSource);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(physicsRevision);
        ArgumentNullException.ThrowIfNull(samples);

        var issues = new List<AsteroidSurveyPhysicsProbeIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (samples.Count == 0)
            Add("survey.physics.batch.samples.empty", "At least one explicit sample point is required.");
        if (samples.Count > MaximumSamples)
        {
            Add("survey.physics.batch.samples.limit",
                $"A batch cannot exceed {MaximumSamples} sample points.");
            return new AsteroidSurveyPhysicsProbeBatchResult(null, issues.AsReadOnly());
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < samples.Count; index++)
        {
            var sample = samples[index];
            if (sample is null)
            {
                Add("survey.physics.batch.sample.null", $"Sample {index} is null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(sample.SampleId))
                Add("survey.physics.batch.sample.identity.missing",
                    $"Sample {index} requires a stable identity.");
            else if (!seen.Add(sample.SampleId))
                Add("survey.physics.batch.sample.identity.duplicate",
                    $"Sample identity '{sample.SampleId}' occurs more than once.");

            if (!double.IsFinite(sample.WorldPosition.X) ||
                !double.IsFinite(sample.WorldPosition.Y) ||
                !double.IsFinite(sample.WorldPosition.Z))
            {
                Add("survey.physics.batch.sample.position.invalid",
                    $"Sample '{sample.SampleId}' must have finite world coordinates.");
            }
        }

        if (issues.Count > 0)
            return new AsteroidSurveyPhysicsProbeBatchResult(null, issues.AsReadOnly());

        var observations = new List<AsteroidSurveyPhysicsProbeSampleObservation>(samples.Count);
        foreach (var sample in samples)
        {
            var result = AsteroidSurveyPhysicsMaterialProbe.Query(
                asteroidSource, binding, physicsRevision, sample.WorldPosition);
            if (!result.IsSuccess)
            {
                issues.AddRange(result.Issues);
                continue;
            }

            observations.Add(new AsteroidSurveyPhysicsProbeSampleObservation(
                sample.SampleId, result.Observation!));
        }

        if (issues.Count > 0)
            return new AsteroidSurveyPhysicsProbeBatchResult(null, issues.AsReadOnly());

        return new AsteroidSurveyPhysicsProbeBatchResult(
            observations.AsReadOnly(), Array.Empty<AsteroidSurveyPhysicsProbeIssue>());
    }
}
