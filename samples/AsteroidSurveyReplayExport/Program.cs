using System.Text.Json;
using System.Text.Json.Serialization;
using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;
using TheSingularityWorkshop.Physics.Geology;
using TheSingularityWorkshop.Physics.Spatial;

const string physicsRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";
const string fixturePrefix = "fixture:asteroid-prospecting:sample-v1";
var outputPath = args.Length > 0 ? args[0] : "artifacts/asteroid-survey-replay.json";
var physicsOutputPath = args.Length > 1 ? args[1] : "artifacts/asteroid-physics-material-observations.json";

var asteroidId = Guid.Parse("11111111-1111-1111-1111-111111111111");
var vesselDesignId = Guid.Parse("55555555-5555-5555-5555-555555555555");
var sensorConfigurationId = Guid.Parse("44444444-4444-4444-4444-444444444444");
var source = new AsteroidSurveySourcePin(
    asteroidId,
    AsteroidRevision: 7,
    GeometryRevision: 3,
    PhysicsSourceRevision: physicsRevision,
    CoordinateFrameId: "asteroid.local",
    SpatialUnit: "m");
var configuration = new AsteroidSurveySensorConfiguration(
    sensorConfigurationId,
    Revision: 2,
    vesselDesignId,
    VesselDesignRevision: 4,
    [
        new AsteroidSurveySensorCapability(
            "sensor.reflectance.band-a", "ratio", $"{fixturePrefix}:capability:reflectance"),
        new AsteroidSurveySensorCapability(
            "resource.signature.alpha", "fraction", $"{fixturePrefix}:capability:signature"),
        new AsteroidSurveySensorCapability(
            "resource.bulk-density", "kg/m3", $"{fixturePrefix}:capability:density")
    ]);
var startedAt = DateTimeOffset.Parse("2026-12-24T12:00:00Z");
var request = new AsteroidSurveyScanRequest(
    Guid.Parse("22222222-2222-2222-2222-222222222222"),
    OperationRevision: 1,
    Guid.Parse("33333333-3333-3333-3333-333333333333"),
    SurveyRevision: 1,
    source,
    new AsteroidSurveySensorPin(sensorConfigurationId, configuration.Revision),
    startedAt,
    startedAt.AddSeconds(8),
    [
        new AsteroidSurveyReading(
            "sensor.reflectance.band-a",
            AsteroidSurveyReadingDisposition.Measured,
            0.42d,
            "ratio",
            null,
            $"{fixturePrefix}:observation:reflectance"),
        new AsteroidSurveyReading(
            "resource.signature.alpha",
            AsteroidSurveyReadingDisposition.Estimated,
            0.18d,
            "fraction",
            0.65d,
            $"{fixturePrefix}:observation:signature"),
        new AsteroidSurveyReading(
            "resource.bulk-density",
            AsteroidSurveyReadingDisposition.Unknown,
            null,
            "kg/m3",
            null,
            $"{fixturePrefix}:observation:not-provided")
    ]);

var result = AsteroidSurveyScanOperation.Acquire(
    request,
    configuration,
    currentSource: source,
    currentVesselDesignId: vesselDesignId,
    currentVesselDesignRevision: configuration.VesselDesignRevision);

if (!result.IsSuccess)
{
    foreach (var issue in result.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var json = AsteroidSurveySerializer.Serialize(result.Evidence!);
WriteFile(outputPath, json);

var physicsBinding = new AsteroidSurveyPhysicsVolumeBinding(
    asteroidId,
    source.AsteroidRevision,
    source.GeometryRevision,
    "asteroid.dataset.fixture",
    "physics-volume.revision-7",
    physicsRevision);
var volume = new SparseMaterialVoxelVolume3d(new Vector3d(-10d, 20d, -5d), 0.5d, 8);
var occupiedVoxel = new GridCoordinate3i(0, 0, 0);
volume.SetMaterial(occupiedVoxel, 17);
var envelope = new SparseMaterialVoxelVolumeEnvelope3d(
    volume.CaptureSnapshot(),
    regionId: "asteroid.region.fixture",
    datasetId: physicsBinding.PhysicsDatasetId,
    revisionId: physicsBinding.PhysicsVolumeRevisionId,
    coordinateFrameId: source.CoordinateFrameId,
    linearUnit: source.SpatialUnit,
    axisConvention: "X=east;Y=north;Z=up",
    verticalDatum: "asteroid.model-relative",
    verticalPositiveDirection: "up",
    materialCatalogId: "materials.asteroid-fixture.v1",
    sourceRepository: "TrentBest/TheSingularityWorkshop.Physics",
    sourceRevision: physicsRevision,
    modelId: "model.asteroid.fixture",
    modelVersion: "1",
    algorithmId: "algorithm.sparse-material-voxel",
    algorithmVersion: "1",
    generationParametersJson: "{\"synthetic\":true}",
    sourceRunId: "fixture.run");
var provenance = new GeologicalVoxelProvenance3d(envelope,
[
    new GeologicalVoxelProvenanceSample3d(occupiedVoxel, "layer-2", 17, "formation-3")
]);
var physicsRevisionSnapshot = new GeologicalVoxelVolumeRevision3d(envelope, provenance);
var occupiedProbe = AsteroidSurveyPhysicsMaterialProbe.Query(
    source, physicsBinding, physicsRevisionSnapshot,
    new Vector3d(-9.75d, 20.25d, -4.75d));
var unknownProbe = AsteroidSurveyPhysicsMaterialProbe.Query(
    source, physicsBinding, physicsRevisionSnapshot,
    new Vector3d(-9.25d, 20.25d, -4.75d));

if (!occupiedProbe.IsSuccess || !unknownProbe.IsSuccess)
{
    foreach (var issue in occupiedProbe.Issues.Concat(unknownProbe.Issues))
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var physicsJson = JsonSerializer.Serialize(
    new[] { occupiedProbe.Observation, unknownProbe.Observation },
    new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    });
WriteFile(physicsOutputPath, physicsJson);

Console.WriteLine($"Generated {AsteroidSurveySerializer.Schema}");
Console.WriteLine($"Physics source pin: {physicsRevision}");
Console.WriteLine($"Asteroid revision / geometry revision: {source.AsteroidRevision} / {source.GeometryRevision}");
Console.WriteLine($"Sensor configuration revision: {configuration.Revision}");
Console.WriteLine("Sensor readings: 1 measured, 1 estimated, 1 unknown (synthetic fixture)");
Console.WriteLine("Physics voxel observations: 1 supported material/provenance, 1 unknown occupancy");
Console.WriteLine("Physics observations use the pinned Physics query API; fixture volume/material IDs are synthetic, not sensor assays or material properties");
Console.WriteLine($"Survey output: {Path.GetFullPath(outputPath)}");
Console.WriteLine($"Physics observation output: {Path.GetFullPath(physicsOutputPath)}");
return 0;

static void WriteFile(string path, string content)
{
    var fullPath = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
    File.WriteAllText(fullPath, content);
}
