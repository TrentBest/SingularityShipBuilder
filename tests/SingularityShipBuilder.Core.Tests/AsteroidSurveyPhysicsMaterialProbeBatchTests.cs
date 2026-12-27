using SingularityShipBuilder.Core.Operations;
using TheSingularityWorkshop.Physics.Geology;
using TheSingularityWorkshop.Physics.Spatial;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AsteroidSurveyPhysicsMaterialProbeBatchTests
{
    private const string PhysicsSha = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";

    [Fact]
    public void Query_PreservesSampleOrderAndUnknownOccupancyAcrossOnePinnedVolume()
    {
        var fixture = CreateFixture();
        AsteroidSurveyPhysicsProbeSample[] samples =
        [
            new("supported", new Vector3d(-9.75d, 20.25d, -4.75d)),
            new("unknown", new Vector3d(-9.25d, 20.25d, -4.75d))
        ];

        var result = AsteroidSurveyPhysicsMaterialProbeBatch.Query(
            fixture.Source, fixture.Binding, fixture.Revision, samples);

        Assert.True(result.IsSuccess);
        Assert.Equal(["supported", "unknown"],
            result.Observations!.Select(observation =>
                observation.Status == GeologicalVoxelMaterialQueryStatus3d.Supported
                    ? "supported" : "unknown"));
        Assert.Equal(GeologicalVoxelMaterialQueryStatus3d.Supported, result.Observations[0].Status);
        Assert.Equal(17, result.Observations[0].MaterialId);
        Assert.Equal(GeologicalVoxelMaterialQueryStatus3d.Unknown, result.Observations[1].Status);
        Assert.Null(result.Observations[1].MaterialId);
    }

    [Fact]
    public void Query_RejectsDuplicateSampleIdentityWithoutReturningPartialResults()
    {
        var fixture = CreateFixture();
        AsteroidSurveyPhysicsProbeSample[] samples =
        [
            new("same", new Vector3d(-9.75d, 20.25d, -4.75d)),
            new("same", new Vector3d(-9.25d, 20.25d, -4.75d))
        ];

        var result = AsteroidSurveyPhysicsMaterialProbeBatch.Query(
            fixture.Source, fixture.Binding, fixture.Revision, samples);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Observations);
        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.physics.batch.sample.identity.duplicate");
    }

    [Fact]
    public void Query_RejectsNonFiniteCoordinatesAndEmptyBatches()
    {
        var fixture = CreateFixture();
        var invalid = AsteroidSurveyPhysicsMaterialProbeBatch.Query(
            fixture.Source, fixture.Binding, fixture.Revision,
            [new AsteroidSurveyPhysicsProbeSample("bad", new Vector3d(double.NaN, 0d, 0d))]);
        var empty = AsteroidSurveyPhysicsMaterialProbeBatch.Query(
            fixture.Source, fixture.Binding, fixture.Revision,
            Array.Empty<AsteroidSurveyPhysicsProbeSample>());

        Assert.False(invalid.IsSuccess);
        Assert.Contains(invalid.Issues,
            issue => issue.Code == "survey.physics.batch.sample.position.invalid");
        Assert.False(empty.IsSuccess);
        Assert.Contains(empty.Issues,
            issue => issue.Code == "survey.physics.batch.samples.empty");
    }

    [Fact]
    public void Query_RejectsOversizedBatchesBeforeQueryingPhysics()
    {
        var fixture = CreateFixture();
        var samples = Enumerable.Range(0, AsteroidSurveyPhysicsMaterialProbeBatch.MaximumSamples + 1)
            .Select(index => new AsteroidSurveyPhysicsProbeSample(
                $"sample-{index}", new Vector3d(0d, 0d, 0d)))
            .ToArray();

        var result = AsteroidSurveyPhysicsMaterialProbeBatch.Query(
            fixture.Source, fixture.Binding, fixture.Revision, samples);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Observations);
        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.physics.batch.samples.limit");
    }

    private static ProbeFixture CreateFixture()
    {
        var asteroidId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var source = new AsteroidSurveySourcePin(
            asteroidId, 7, 3, PhysicsSha, "asteroid.local", "m");
        var binding = new AsteroidSurveyPhysicsVolumeBinding(
            asteroidId, 7, 3, "asteroid.dataset.fixture", "revision-7", PhysicsSha);

        var volume = new SparseMaterialVoxelVolume3d(new Vector3d(-10d, 20d, -5d), 0.5d, 8);
        var voxel = new GridCoordinate3i(0, 0, 0);
        volume.SetMaterial(voxel, 17);
        var envelope = new SparseMaterialVoxelVolumeEnvelope3d(
            volume.CaptureSnapshot(), "asteroid.region.fixture", binding.PhysicsDatasetId,
            binding.PhysicsVolumeRevisionId, "asteroid.local", "m",
            "X=east;Y=north;Z=up", "asteroid.model-relative", "up",
            "materials.asteroid-fixture.v1", "TrentBest/TheSingularityWorkshop.Physics",
            PhysicsSha, "model.asteroid.fixture", "1",
            "algorithm.sparse-material-voxel", "1", "{\"synthetic\":true}", "fixture.run");
        var provenance = new GeologicalVoxelProvenance3d(envelope,
        [
            new GeologicalVoxelProvenanceSample3d(voxel, "layer-2", 17, "formation-3")
        ]);
        var revision = new GeologicalVoxelVolumeRevision3d(envelope, provenance);
        return new ProbeFixture(source, binding, revision);
    }

    private sealed record ProbeFixture(
        AsteroidSurveySourcePin Source,
        AsteroidSurveyPhysicsVolumeBinding Binding,
        GeologicalVoxelVolumeRevision3d Revision);
}
