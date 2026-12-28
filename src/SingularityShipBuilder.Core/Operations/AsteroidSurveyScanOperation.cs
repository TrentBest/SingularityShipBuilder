namespace SingularityShipBuilder.Core.Operations;

/// <summary>
/// Inputs captured by a scan command. Readings must come from an explicitly identified
/// observation producer; this request does not synthesize sensor output.
/// </summary>
public sealed record AsteroidSurveyScanRequest(
    Guid OperationId,
    int OperationRevision,
    Guid SurveyId,
    int SurveyRevision,
    AsteroidSurveySourcePin ObservedSource,
    AsteroidSurveySensorPin Sensor,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    IReadOnlyList<AsteroidSurveyReading> Readings);

/// <summary>The result of attempting one deterministic asteroid scan acquisition.</summary>
public sealed record AsteroidSurveyScanResult(
    AsteroidSurveyEvidence? Evidence,
    IReadOnlyList<AsteroidSurveyIssue> Issues)
{
    public bool IsSuccess => Evidence is not null && Issues.Count == 0;
}

/// <summary>
/// Deterministic scan-operation boundary. It composes caller-supplied Physics observations
/// into revision-pinned survey evidence, verifies the installed sensor declaration and current
/// target/design revisions, and fails closed. It does not simulate sensors or infer resources.
/// </summary>
public static class AsteroidSurveyScanOperation
{
    public static AsteroidSurveyScanResult Acquire(
        AsteroidSurveyScanRequest request,
        AsteroidSurveySensorConfiguration sensorConfiguration,
        AsteroidSurveySourcePin currentSource,
        Guid currentVesselDesignId,
        int currentVesselDesignRevision)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(sensorConfiguration);
        ArgumentNullException.ThrowIfNull(currentSource);

        var issues = new List<AsteroidSurveyIssue>();

        var designValidation = AsteroidSurveySensorConfigurationValidator
            .ValidateAgainstCurrentDesign(
                sensorConfiguration, currentVesselDesignId, currentVesselDesignRevision);
        issues.AddRange(designValidation.Issues.Select(
            issue => new AsteroidSurveyIssue(issue.Code, issue.Message)));

        var evidence = new AsteroidSurveyEvidence(
            request.OperationId,
            request.OperationRevision,
            request.SurveyId,
            request.SurveyRevision,
            request.ObservedSource,
            request.Sensor,
            request.StartedAt,
            request.CompletedAt,
            request.Readings is null
                ? Array.Empty<AsteroidSurveyReading>()
                : Array.AsReadOnly(request.Readings.ToArray()));

        var sourceValidation = AsteroidSurveyEvidenceValidator.ValidateAgainstCurrentSource(
            evidence, currentSource,
            new AsteroidSurveySensorPin(
                sensorConfiguration.ConfigurationId, sensorConfiguration.Revision));
        issues.AddRange(sourceValidation.Issues);

        var sensorValidation = AsteroidSurveySensorConfigurationValidator.ValidateSurvey(
            evidence, sensorConfiguration);
        issues.AddRange(sensorValidation.Issues.Select(
            issue => new AsteroidSurveyIssue(issue.Code, issue.Message)));

        if (issues.Count > 0)
            return new AsteroidSurveyScanResult(null, issues.AsReadOnly());

        return new AsteroidSurveyScanResult(evidence, Array.Empty<AsteroidSurveyIssue>());
    }
}
