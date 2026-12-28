using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AsteroidSurveyScanOperationTests
{
    [Fact]
    public void Acquire_ComposesPhysicsObservationsIntoValidatedRevisionPinnedEvidence()
    {
        var fixture = CreateFixture();

        var result = AsteroidSurveyScanOperation.Acquire(
            fixture.Request, fixture.Configuration, fixture.Source,
            fixture.VesselDesignId, fixture.VesselDesignRevision);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Evidence);
        Assert.Equal(fixture.Request.OperationId, result.Evidence.OperationId);
        Assert.Equal(fixture.Source.AsteroidRevision, result.Evidence.Source.AsteroidRevision);
        Assert.Equal(fixture.Configuration.Revision,
            result.Evidence.Sensor.SensorConfigurationRevision);
        Assert.Equal(2, result.Evidence.Readings.Count);
        Assert.Equal(
            AsteroidSurveySerializer.Schema,
            AsteroidSurveySerializer.CreateDocument(result.Evidence).Schema);
    }

    [Fact]
    public void Acquire_RejectsTargetThatChangedAfterObservation()
    {
        var fixture = CreateFixture();
        var changed = fixture.Source with { GeometryRevision = fixture.Source.GeometryRevision + 1 };

        var result = AsteroidSurveyScanOperation.Acquire(
            fixture.Request, fixture.Configuration, changed,
            fixture.VesselDesignId, fixture.VesselDesignRevision);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Evidence);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.geometry.revision.stale");
    }

    [Fact]
    public void Acquire_RejectsSensorSuiteInstalledOnAnOldVesselDesign()
    {
        var fixture = CreateFixture();

        var result = AsteroidSurveyScanOperation.Acquire(
            fixture.Request, fixture.Configuration, fixture.Source,
            fixture.VesselDesignId, fixture.VesselDesignRevision + 1);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.sensor.vessel.revision.stale");
    }

    [Fact]
    public void Acquire_RejectsReadingNotDeclaredByInstalledSensorSuite()
    {
        var fixture = CreateFixture();
        var readings = fixture.Request.Readings.ToArray();
        readings[0] = readings[0] with { SignalId = "resource.signature.unsupported" };
        var request = fixture.Request with { Readings = readings };

        var result = AsteroidSurveyScanOperation.Acquire(
            request, fixture.Configuration, fixture.Source,
            fixture.VesselDesignId, fixture.VesselDesignRevision);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.sensor.signal.unsupported");
    }

    [Fact]
    public void Acquire_RejectsSensorUnitMismatch()
    {
        var fixture = CreateFixture();
        var readings = fixture.Request.Readings.ToArray();
        readings[0] = readings[0] with { Unit = "percent" };
        var request = fixture.Request with { Readings = readings };

        var result = AsteroidSurveyScanOperation.Acquire(
            request, fixture.Configuration, fixture.Source,
            fixture.VesselDesignId, fixture.VesselDesignRevision);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, issue => issue.Code == "survey.sensor.signal.unit.mismatch");
    }

    [Fact]
    public void Acquire_SnapshotsCallerReadingsForImmutableHandoff()
    {
        var fixture = CreateFixture();
        var mutableReadings = fixture.Request.Readings.ToList();
        var request = fixture.Request with { Readings = mutableReadings };

        var result = AsteroidSurveyScanOperation.Acquire(
            request, fixture.Configuration, fixture.Source,
            fixture.VesselDesignId, fixture.VesselDesignRevision);

        Assert.True(result.IsSuccess);
        mutableReadings.Clear();
        Assert.Equal(2, result.Evidence!.Readings.Count);
    }

    private static ScanFixture CreateFixture()
    {
        var asteroidId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vesselDesignId = Guid.Parse("55555555-5555-5555-5555-555555555555");
        var sensorId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var source = new AsteroidSurveySourcePin(
            asteroidId, 7, 3,
            "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120",
            "asteroid.local", "m");
        var configuration = new AsteroidSurveySensorConfiguration(
            sensorId, 2, vesselDesignId, 4,
            [
                new AsteroidSurveySensorCapability(
                    "sensor.reflectance.band-a", "ratio", "fixture:sensor:band-a:v1"),
                new AsteroidSurveySensorCapability(
                    "resource.signature.alpha", "fraction", "fixture:sensor:signature:v1")
            ]);
        var readings = new List<AsteroidSurveyReading>
        {
            new("sensor.reflectance.band-a",
                AsteroidSurveyReadingDisposition.Measured, 0.42d,
                "ratio", null, "fixture:physics:reflectance:v1"),
            new("resource.signature.alpha",
                AsteroidSurveyReadingDisposition.Estimated, 0.18d,
                "fraction", 0.65d, "fixture:physics:signature:v1")
        };
        var request = new AsteroidSurveyScanRequest(
            Guid.Parse("22222222-2222-2222-2222-222222222222"), 1,
            Guid.Parse("33333333-3333-3333-3333-333333333333"), 1,
            source, new AsteroidSurveySensorPin(sensorId, 2),
            DateTimeOffset.Parse("2026-12-24T12:00:00Z"),
            DateTimeOffset.Parse("2026-12-24T12:00:08Z"),
            readings);

        return new ScanFixture(request, configuration, source, vesselDesignId, 4);
    }

    private sealed record ScanFixture(
        AsteroidSurveyScanRequest Request,
        AsteroidSurveySensorConfiguration Configuration,
        AsteroidSurveySourcePin Source,
        Guid VesselDesignId,
        int VesselDesignRevision);
}
