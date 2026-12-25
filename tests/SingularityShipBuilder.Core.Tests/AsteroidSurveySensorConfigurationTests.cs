using SingularityShipBuilder.Core.Operations;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AsteroidSurveySensorConfigurationTests
{
    [Fact]
    public void Validate_AcceptsRevisionPinnedSensorSuiteWithEvidenceBackedSignals()
    {
        var result = AsteroidSurveySensorConfigurationValidator.Validate(CreateConfiguration());

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Validate_RejectsDuplicateSignalsAndMissingCapabilityEvidence()
    {
        var configuration = CreateConfiguration() with
        {
            Capabilities =
            [
                new AsteroidSurveySensorCapability(
                    "sensor.reflectance.band-a", "ratio", "fixture:capability:reflectance:v1"),
                new AsteroidSurveySensorCapability(
                    "sensor.reflectance.band-a", "ratio", "")
            ]
        };

        var result = AsteroidSurveySensorConfigurationValidator.Validate(configuration);

        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.capability.signal.duplicate");
        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.capability.evidence.missing");
    }

    [Fact]
    public void ValidateAgainstCurrentDesign_RejectsSensorSuiteFromOlderVesselRevision()
    {
        var configuration = CreateConfiguration();

        var result = AsteroidSurveySensorConfigurationValidator.ValidateAgainstCurrentDesign(
            configuration,
            configuration.VesselDesignId,
            configuration.VesselDesignRevision + 1);

        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.vessel.revision.stale");
    }

    [Fact]
    public void ValidateSurvey_AcceptsOnlySignalsAndUnitsDeclaredByPinnedSensorSuite()
    {
        var survey = CreateSurvey();
        var configuration = CreateConfiguration();

        var result = AsteroidSurveySensorConfigurationValidator.ValidateSurvey(survey, configuration);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void ValidateSurvey_RejectsUnsupportedSignalAndMismatchedUnit()
    {
        var survey = CreateSurvey();
        var readings = survey.Readings.ToArray();
        readings[0] = readings[0] with { Unit = "kelvin" };
        readings[1] = readings[1] with { SignalId = "resource.signature.unsupported" };
        var changedSurvey = survey with { Readings = readings };

        var result = AsteroidSurveySensorConfigurationValidator.ValidateSurvey(
            changedSurvey, CreateConfiguration());

        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.signal.unit.mismatch");
        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.signal.unsupported");
    }

    [Fact]
    public void ValidateSurvey_RejectsSurveyFromDifferentConfigurationRevision()
    {
        var survey = CreateSurvey();
        var configuration = CreateConfiguration() with { Revision = 3 };

        var result = AsteroidSurveySensorConfigurationValidator.ValidateSurvey(survey, configuration);

        Assert.Contains(result.Issues,
            issue => issue.Code == "survey.sensor.configuration.revision.mismatch");
    }

    private static AsteroidSurveySensorConfiguration CreateConfiguration() =>
        new(
            Guid.Parse("44444444-4444-4444-4444-444444444444"),
            2,
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            4,
            [
                new AsteroidSurveySensorCapability(
                    "sensor.reflectance.band-a", "ratio", "fixture:capability:reflectance:v1"),
                new AsteroidSurveySensorCapability(
                    "resource.signature.alpha", "fraction", "fixture:capability:signature:v1"),
                new AsteroidSurveySensorCapability(
                    "bulk.density", "kg/m3", "fixture:capability:density:v1")
            ]);

    private static AsteroidSurveyEvidence CreateSurvey() =>
        new(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            1,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            1,
            new AsteroidSurveySourcePin(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                7,
                3,
                "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120",
                "asteroid.local",
                "m"),
            new AsteroidSurveySensorPin(
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                2),
            DateTimeOffset.Parse("2026-12-24T12:00:00Z"),
            DateTimeOffset.Parse("2026-12-24T12:00:08Z"),
            [
                new AsteroidSurveyReading(
                    "sensor.reflectance.band-a",
                    AsteroidSurveyReadingDisposition.Measured,
                    0.42d,
                    "ratio",
                    null,
                    "fixture:survey:reflectance:v1"),
                new AsteroidSurveyReading(
                    "resource.signature.alpha",
                    AsteroidSurveyReadingDisposition.Estimated,
                    0.18d,
                    "fraction",
                    0.65d,
                    "fixture:survey:signature:v1"),
                new AsteroidSurveyReading(
                    "bulk.density",
                    AsteroidSurveyReadingDisposition.Unknown,
                    null,
                    "kg/m3",
                    null,
                    "fixture:survey:not-observed:v1")
            ]);
}
