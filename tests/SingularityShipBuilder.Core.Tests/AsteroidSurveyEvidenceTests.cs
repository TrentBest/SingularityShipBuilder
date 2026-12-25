using System.Text.Json;
using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class AsteroidSurveyEvidenceTests
{
    [Fact]
    public void Validate_AcceptsMeasuredEstimatedAndUnknownReadingsWithExplicitProvenance()
    {
        var survey = CreateFixture();

        var result = AsteroidSurveyEvidenceValidator.Validate(survey);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Validate_RejectsUnknownReadingThatCarriesANumericValue()
    {
        var survey = CreateFixture();
        var readings = survey.Readings.ToArray();
        readings[2] = readings[2] with { Value = 12d };

        var result = AsteroidSurveyEvidenceValidator.Validate(survey with { Readings = readings });

        Assert.Contains(result.Issues, issue => issue.Code == "survey.reading.unknown.has-value");
    }

    [Fact]
    public void Validate_RejectsEstimatedReadingWithoutConfidence()
    {
        var survey = CreateFixture();
        var readings = survey.Readings.ToArray();
        readings[1] = readings[1] with { Confidence = null };

        var result = AsteroidSurveyEvidenceValidator.Validate(survey with { Readings = readings });

        Assert.Contains(result.Issues, issue => issue.Code == "survey.reading.estimated.confidence.invalid");
    }

    [Fact]
    public void Validate_RejectsStaleOrIncompleteSourcePins()
    {
        var survey = CreateFixture();
        var staleSource = survey.Source with
        {
            AsteroidRevision = 0,
            GeometryRevision = 0,
            PhysicsSourceRevision = "not-a-commit"
        };

        var result = AsteroidSurveyEvidenceValidator.Validate(survey with { Source = staleSource });

        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.asteroid.revision.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.geometry.revision.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.physics.revision.invalid");
    }

    [Fact]
    public void ValidateAgainstCurrentSource_RejectsChangedAsteroidGeometryAndSensorConfiguration()
    {
        var survey = CreateFixture();
        var currentSource = survey.Source with
        {
            AsteroidRevision = survey.Source.AsteroidRevision + 1,
            GeometryRevision = survey.Source.GeometryRevision + 1
        };
        var currentSensor = survey.Sensor with
        {
            SensorConfigurationRevision = survey.Sensor.SensorConfigurationRevision + 1
        };

        var result = AsteroidSurveyEvidenceValidator.ValidateAgainstCurrentSource(
            survey, currentSource, currentSensor);

        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.asteroid.revision.stale");
        Assert.Contains(result.Issues, issue => issue.Code == "survey.source.geometry.revision.stale");
        Assert.Contains(result.Issues, issue => issue.Code == "survey.sensor.revision.stale");
    }

    [Fact]
    public void Serialize_EmitsVersionedSourcePinsAndReadingDisposition()
    {
        var json = AsteroidSurveySerializer.Serialize(CreateFixture());

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(AsteroidSurveySerializer.Schema, root.GetProperty("schema").GetString());
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"),
            root.GetProperty("survey").GetProperty("source").GetProperty("asteroidId").GetGuid());
        Assert.Equal("measured",
            root.GetProperty("survey").GetProperty("readings")[0].GetProperty("disposition").GetString());
        Assert.Equal("unknown",
            root.GetProperty("survey").GetProperty("readings")[2].GetProperty("disposition").GetString());
    }

    [Fact]
    public void Serialize_RejectsInvalidSurveyEvidence()
    {
        var survey = CreateFixture();
        var invalid = survey with { SurveyRevision = 0 };

        Assert.Throws<ArgumentException>(() => AsteroidSurveySerializer.Serialize(invalid));
    }

    private static AsteroidSurveyEvidence CreateFixture() =>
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
