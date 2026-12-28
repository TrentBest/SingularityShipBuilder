namespace SingularityShipBuilder.Core.Operations;

/// <summary>How a survey reading is supported by its source evidence.</summary>
public enum AsteroidSurveyReadingDisposition
{
    Measured,
    Estimated,
    Unknown
}

/// <summary>
/// Exact source identity for the asteroid state observed by one survey. The Physics revision
/// is an immutable source commit; asteroid and geometry revisions identify the observed state.
/// </summary>
public sealed record AsteroidSurveySourcePin(
    Guid AsteroidId,
    int AsteroidRevision,
    int GeometryRevision,
    string PhysicsSourceRevision,
    string CoordinateFrameId,
    string SpatialUnit);

/// <summary>The exact vessel sensor configuration used to acquire the survey.</summary>
public sealed record AsteroidSurveySensorPin(
    Guid SensorConfigurationId,
    int SensorConfigurationRevision);

/// <summary>
/// One named sensor output. Unknown readings carry no numeric value; estimated readings must
/// carry a confidence in [0,1]. Units and evidence references are explicit rather than inferred.
/// </summary>
public sealed record AsteroidSurveyReading(
    string SignalId,
    AsteroidSurveyReadingDisposition Disposition,
    double? Value,
    string Unit,
    double? Confidence,
    string EvidenceReference);

/// <summary>
/// Immutable survey evidence. This is an evidence envelope, not a sensor simulator, asteroid
/// material model, valuation, or claim that every field is physically measurable.
/// </summary>
public sealed record AsteroidSurveyEvidence(
    Guid OperationId,
    int OperationRevision,
    Guid SurveyId,
    int SurveyRevision,
    AsteroidSurveySourcePin Source,
    AsteroidSurveySensorPin Sensor,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    IReadOnlyList<AsteroidSurveyReading> Readings);

public sealed record AsteroidSurveyIssue(string Code, string Message);

public sealed record AsteroidSurveyValidationResult(IReadOnlyList<AsteroidSurveyIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Fail-closed validation for revision-pinned asteroid survey evidence.</summary>
public static class AsteroidSurveyEvidenceValidator
{
    public static AsteroidSurveyValidationResult Validate(AsteroidSurveyEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);

        var issues = new List<AsteroidSurveyIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (evidence.OperationId == Guid.Empty)
            Add("survey.operation.identity.empty", "A stable scan-operation identity is required.");
        if (evidence.OperationRevision <= 0)
            Add("survey.operation.revision.invalid", "The scan-operation revision must be positive.");
        if (evidence.SurveyId == Guid.Empty)
            Add("survey.identity.empty", "A stable survey identity is required.");
        if (evidence.SurveyRevision <= 0)
            Add("survey.revision.invalid", "The survey revision must be positive.");

        if (evidence.Source is null)
        {
            Add("survey.source.missing", "An exact asteroid source pin is required.");
        }
        else
        {
            if (evidence.Source.AsteroidId == Guid.Empty)
                Add("survey.source.asteroid.identity.empty", "A stable asteroid identity is required.");
            if (evidence.Source.AsteroidRevision <= 0)
                Add("survey.source.asteroid.revision.invalid", "The asteroid revision must be positive.");
            if (evidence.Source.GeometryRevision <= 0)
                Add("survey.source.geometry.revision.invalid", "The observed geometry revision must be positive.");
            if (!IsCommitSha(evidence.Source.PhysicsSourceRevision))
                Add("survey.source.physics.revision.invalid",
                    "The Physics source revision must be a 40-character hexadecimal commit SHA.");
            if (string.IsNullOrWhiteSpace(evidence.Source.CoordinateFrameId))
                Add("survey.source.frame.missing", "The observed coordinate-frame identity is required.");
            if (string.IsNullOrWhiteSpace(evidence.Source.SpatialUnit))
                Add("survey.source.unit.missing", "The observed spatial unit must be explicit.");
        }

        if (evidence.Sensor is null)
        {
            Add("survey.sensor.missing", "An exact sensor-configuration pin is required.");
        }
        else
        {
            if (evidence.Sensor.SensorConfigurationId == Guid.Empty)
                Add("survey.sensor.identity.empty", "A stable sensor-configuration identity is required.");
            if (evidence.Sensor.SensorConfigurationRevision <= 0)
                Add("survey.sensor.revision.invalid", "The sensor-configuration revision must be positive.");
        }

        if (evidence.StartedAt.Offset != TimeSpan.Zero || evidence.CompletedAt.Offset != TimeSpan.Zero)
            Add("survey.time.not-utc", "Survey timestamps must be normalized to UTC.");
        if (evidence.CompletedAt < evidence.StartedAt)
            Add("survey.time.order.invalid", "Survey completion cannot precede its start.");

        if (evidence.Readings is null || evidence.Readings.Count == 0)
        {
            Add("survey.readings.empty", "At least one explicit reading, including an unknown reading, is required.");
        }
        else
        {
            var seenSignals = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < evidence.Readings.Count; index++)
            {
                var reading = evidence.Readings[index];
                if (reading is null)
                {
                    Add("survey.reading.null", $"Reading {index} is null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(reading.SignalId))
                    Add("survey.reading.signal.missing", $"Reading {index} requires a stable signal identifier.");
                else if (!seenSignals.Add(reading.SignalId))
                    Add("survey.reading.signal.duplicate", $"Signal '{reading.SignalId}' appears more than once.");

                if (!Enum.IsDefined(reading.Disposition))
                    Add("survey.reading.disposition.invalid", $"Reading {index} has an unsupported disposition.");
                if (string.IsNullOrWhiteSpace(reading.Unit))
                    Add("survey.reading.unit.missing", $"Reading {index} must declare its unit.");
                if (string.IsNullOrWhiteSpace(reading.EvidenceReference))
                    Add("survey.reading.evidence.missing", $"Reading {index} must identify its evidence source.");

                switch (reading.Disposition)
                {
                    case AsteroidSurveyReadingDisposition.Measured:
                        if (reading.Value is null || !double.IsFinite(reading.Value.Value))
                            Add("survey.reading.measured.value.invalid",
                                $"Measured reading {index} requires a finite numeric value.");
                        if (reading.Confidence is not null)
                            Add("survey.reading.measured.confidence.unsupported",
                                $"Measured reading {index} must not substitute confidence for measurement uncertainty.");
                        break;

                    case AsteroidSurveyReadingDisposition.Estimated:
                        if (reading.Value is null || !double.IsFinite(reading.Value.Value))
                            Add("survey.reading.estimated.value.invalid",
                                $"Estimated reading {index} requires a finite numeric value.");
                        if (reading.Confidence is null || !double.IsFinite(reading.Confidence.Value) ||
                            reading.Confidence.Value is < 0d or > 1d)
                        {
                            Add("survey.reading.estimated.confidence.invalid",
                                $"Estimated reading {index} requires confidence in [0,1].");
                        }
                        break;

                    case AsteroidSurveyReadingDisposition.Unknown:
                        if (reading.Value is not null || reading.Confidence is not null)
                            Add("survey.reading.unknown.has-value",
                                $"Unknown reading {index} cannot carry a numeric value or confidence.");
                        break;
                }
            }
        }

        return new AsteroidSurveyValidationResult(issues.AsReadOnly());
    }

    /// <summary>
    /// Validates evidence and rejects it when the currently selected asteroid geometry or
    /// sensor configuration has advanced beyond the exact revisions observed by the scan.
    /// </summary>
    public static AsteroidSurveyValidationResult ValidateAgainstCurrentSource(
        AsteroidSurveyEvidence evidence,
        AsteroidSurveySourcePin currentSource,
        AsteroidSurveySensorPin currentSensor)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(currentSource);
        ArgumentNullException.ThrowIfNull(currentSensor);

        var issues = Validate(evidence).Issues.ToList();
        if (evidence.Source is not null)
        {
            if (evidence.Source.AsteroidId != currentSource.AsteroidId)
                issues.Add(new("survey.source.asteroid.identity.stale",
                    "The survey belongs to a different asteroid than the currently selected target."));
            if (evidence.Source.AsteroidRevision != currentSource.AsteroidRevision)
                issues.Add(new("survey.source.asteroid.revision.stale",
                    "The asteroid changed after this survey was acquired."));
            if (evidence.Source.GeometryRevision != currentSource.GeometryRevision)
                issues.Add(new("survey.source.geometry.revision.stale",
                    "The asteroid geometry changed after this survey was acquired."));
            if (!StringComparer.Ordinal.Equals(
                    evidence.Source.PhysicsSourceRevision, currentSource.PhysicsSourceRevision))
                issues.Add(new("survey.source.physics.revision.stale",
                    "The Physics source revision differs from the survey source."));
            if (!StringComparer.Ordinal.Equals(
                    evidence.Source.CoordinateFrameId, currentSource.CoordinateFrameId))
                issues.Add(new("survey.source.frame.stale",
                    "The current asteroid source uses a different coordinate frame."));
            if (!StringComparer.Ordinal.Equals(
                    evidence.Source.SpatialUnit, currentSource.SpatialUnit))
                issues.Add(new("survey.source.unit.stale",
                    "The current asteroid source uses a different spatial unit."));
        }

        if (evidence.Sensor is not null)
        {
            if (evidence.Sensor.SensorConfigurationId != currentSensor.SensorConfigurationId)
                issues.Add(new("survey.sensor.identity.stale",
                    "The survey was acquired with a different sensor configuration."));
            if (evidence.Sensor.SensorConfigurationRevision != currentSensor.SensorConfigurationRevision)
                issues.Add(new("survey.sensor.revision.stale",
                    "The sensor configuration changed after this survey was acquired."));
        }

        return new AsteroidSurveyValidationResult(issues.AsReadOnly());
    }

    private static bool IsCommitSha(string? value) =>
        value is { Length: 40 } && value.All(Uri.IsHexDigit);
}
