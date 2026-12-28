using System.Text.Json;
using System.Text.Json.Serialization;
using SingularityShipBuilder.Core.Operations;

namespace SingularityShipBuilder.Core.Serialization;

/// <summary>Neutral, versioned handoff for a source-pinned asteroid survey.</summary>
public sealed record AsteroidSurveyDocument(
    string Schema,
    AsteroidSurveyEvidence Survey);

/// <summary>
/// Serializes only validated survey evidence. This does not perform sensor analysis, infer
/// resource composition, assign a value, or award currency.
/// </summary>
public static class AsteroidSurveySerializer
{
    public const string Schema = "singularity.shipbuilder.asteroid-survey.v1";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public static AsteroidSurveyDocument CreateDocument(AsteroidSurveyEvidence survey)
    {
        ArgumentNullException.ThrowIfNull(survey);

        var validation = AsteroidSurveyEvidenceValidator.Validate(survey);
        if (!validation.IsValid)
            throw new ArgumentException(
                "Only valid, revision-pinned asteroid survey evidence can be serialized.",
                nameof(survey));

        var snapshot = survey with
        {
            Readings = Array.AsReadOnly(survey.Readings.ToArray())
        };
        return new AsteroidSurveyDocument(Schema, snapshot);
    }

    public static string Serialize(AsteroidSurveyEvidence survey) =>
        JsonSerializer.Serialize(CreateDocument(survey), JsonOptions);

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
