using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;

const string physicsRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";
const string fixturePrefix = "fixture:asteroid-prospecting:sample-v1";
var outputPath = args.Length > 0 ? args[0] : "artifacts/asteroid-survey-replay.json";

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
var fullPath = Path.GetFullPath(outputPath);
Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
File.WriteAllText(fullPath, json);

Console.WriteLine($"Generated {AsteroidSurveySerializer.Schema}");
Console.WriteLine($"Physics source pin: {physicsRevision}");
Console.WriteLine($"Asteroid revision / geometry revision: {source.AsteroidRevision} / {source.GeometryRevision}");
Console.WriteLine($"Sensor configuration revision: {configuration.Revision}");
Console.WriteLine("Readings: 1 measured, 1 estimated, 1 unknown");
Console.WriteLine("Evidence: explicitly labeled synthetic fixture; no sensor simulation or resource inference");
Console.WriteLine($"Output: {fullPath}");
return 0;
