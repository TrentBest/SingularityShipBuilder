using SingularityShipBuilder.Core.Operations;
using TheSingularityWorkshop.Physics.Geology;
using TheSingularityWorkshop.Physics.Spatial;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AsteroidSurveyPhysicsMaterialProbeTests
{
    private const string PhysicsSha = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";

    [Fact]
    public void Query_PreservesPhysicsMaterialIdentityAndGeologicalProvenance()
    {
        var fixture = CreateFixture();

        var result = AsteroidSurveyPhysicsMaterialProbe.Query(
            fixture.Source, fixture.Binding, fixture.Revision,
            new Vector3d(-9.75d, 20.25d, -4.75d));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Observation);
        Assert.Equal(GeologicalVoxelMaterialQueryStatus3d.Supported, result.Observation.Status);
        Assert.Equal(17, result.Observation.MaterialId);
        Assert.Equal("layer-2", result.Observation.LayerId);
        Assert.Equal("formation-3", result.Observation.FormationEventId);
        Assert.Equal("materials.asteroid-fixture.v1", result.Observation.MaterialCatalogId);
        Assert.Equal(PhysicsSha, result.Observation.Binding.PhysicsSourceRevision);
    }

    [Fact]
    public void Query_PreservesUnknownOccupancyInsteadOfInventingEmptySpace()
    {
        var fixture = CreateFixture();

        var result = AsteroidSurveyPhysicsMaterialProbe.Query(
            fixture.Source, fixture.Binding, fixture.Revision,
            new Vector3d(-9.25d, 20.25d, -4.75d));

        Assert.True(result.IsSuccess);
        Assert.Equal(GeologicalVoxelMaterialQueryStatus3d.Unknown, result.Observation!.Status);
        Assert.Null(result.Observation.MaterialId);
        Assert.Null(result.Observation.LayerId);
    }

    [Fact]
    public void Query_RejectsStaleAsteroidGeometryBinding()
    {
        var fixture = CreateFixture();
        var staleSource = fixture.Source with { GeometryRevision = fixture.Source.GeometryRevision + 1 };

        var result = AsteroidSurveyPhysicsMaterialProbe.Query(
            staleSource, fixture.Binding, fixture.Revision,
            new Vector3d(-9.75d, 20.25d, -4.75d));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Observation);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.physics.binding.asteroid.stale");
    }

    [Fact]
    public void Query_RejectsPhysicsSourceOrVolumeRevisionDrift()
    {
        var fixture = CreateFixture();
        var staleBinding = fixture.Binding with { PhysicsVolumeRevisionId = "revision-8" };

        var result = AsteroidSurveyPhysicsMaterialProbe.Query(
            fixture.Source, staleBinding, fixture.Revision,
            new Vector3d(-9.75d, 20.25d, -4.75d));

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.physics.binding.volume.stale");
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
