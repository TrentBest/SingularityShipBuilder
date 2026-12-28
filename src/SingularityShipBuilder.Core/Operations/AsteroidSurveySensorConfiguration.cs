namespace SingularityShipBuilder.Core.Operations;

/// <summary>
/// A declared sensor output supported by the installed vessel configuration.
/// The evidence reference must identify the source that justifies this capability;
/// it is not itself a simulated measurement.
/// </summary>
public sealed record AsteroidSurveySensorCapability(
    string SignalId,
    string Unit,
    string CapabilityEvidenceReference);

/// <summary>
/// Revisioned sensor-suite declaration pinned to the vessel design that installs it.
/// This describes supported outputs; it does not implement a sensor or infer readings.
/// </summary>
public sealed record AsteroidSurveySensorConfiguration(
    Guid ConfigurationId,
    int Revision,
    Guid VesselDesignId,
    int VesselDesignRevision,
    IReadOnlyList<AsteroidSurveySensorCapability> Capabilities);

public sealed record AsteroidSurveySensorConfigurationIssue(string Code, string Message);

public sealed record AsteroidSurveySensorConfigurationValidationResult(
    IReadOnlyList<AsteroidSurveySensorConfigurationIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Fail-closed validation and survey compatibility checks for a declared sensor suite.
/// </summary>
public static class AsteroidSurveySensorConfigurationValidator
{
    public static AsteroidSurveySensorConfigurationValidationResult Validate(
        AsteroidSurveySensorConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var issues = new List<AsteroidSurveySensorConfigurationIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (configuration.ConfigurationId == Guid.Empty)
            Add("survey.sensor.configuration.identity.empty",
                "A stable sensor-configuration identity is required.");
        if (configuration.Revision <= 0)
            Add("survey.sensor.configuration.revision.invalid",
                "The sensor-configuration revision must be positive.");
        if (configuration.VesselDesignId == Guid.Empty)
            Add("survey.sensor.vessel.identity.empty",
                "The installed vessel-design identity is required.");
        if (configuration.VesselDesignRevision <= 0)
            Add("survey.sensor.vessel.revision.invalid",
                "The installed vessel-design revision must be positive.");

        if (configuration.Capabilities is null || configuration.Capabilities.Count == 0)
        {
            Add("survey.sensor.capabilities.empty",
                "At least one explicitly declared sensor capability is required.");
        }
        else
        {
            var seenSignals = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < configuration.Capabilities.Count; index++)
            {
                var capability = configuration.Capabilities[index];
                if (capability is null)
                {
                    Add("survey.sensor.capability.null",
                        $"Sensor capability {index} is null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(capability.SignalId))
                    Add("survey.sensor.capability.signal.missing",
                        $"Sensor capability {index} requires a stable signal identifier.");
                else if (!seenSignals.Add(capability.SignalId))
                    Add("survey.sensor.capability.signal.duplicate",
                        $"Signal '{capability.SignalId}' is declared more than once.");

                if (string.IsNullOrWhiteSpace(capability.Unit))
                    Add("survey.sensor.capability.unit.missing",
                        $"Sensor capability {index} must declare its output unit.");
                if (string.IsNullOrWhiteSpace(capability.CapabilityEvidenceReference))
                    Add("survey.sensor.capability.evidence.missing",
                        $"Sensor capability {index} must identify its supporting evidence.");
            }
        }

        return new AsteroidSurveySensorConfigurationValidationResult(issues.AsReadOnly());
    }

    /// <summary>
    /// Rejects a sensor suite when the vessel design it was installed against is no longer current.
    /// </summary>
    public static AsteroidSurveySensorConfigurationValidationResult ValidateAgainstCurrentDesign(
        AsteroidSurveySensorConfiguration configuration,
        Guid currentVesselDesignId,
        int currentVesselDesignRevision)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var issues = Validate(configuration).Issues.ToList();
        if (configuration.VesselDesignId != currentVesselDesignId)
            issues.Add(new("survey.sensor.vessel.identity.stale",
                "The sensor suite belongs to a different vessel design."));
        if (configuration.VesselDesignRevision != currentVesselDesignRevision)
            issues.Add(new("survey.sensor.vessel.revision.stale",
                "The vessel design changed after this sensor suite was configured."));

        return new AsteroidSurveySensorConfigurationValidationResult(issues.AsReadOnly());
    }

    /// <summary>
    /// Checks that a survey was acquired with this exact configuration and that every
    /// reported signal and unit is declared by the installed sensor suite.
    /// </summary>
    public static AsteroidSurveySensorConfigurationValidationResult ValidateSurvey(
        AsteroidSurveyEvidence survey,
        AsteroidSurveySensorConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(survey);
        ArgumentNullException.ThrowIfNull(configuration);

        var issues = Validate(configuration).Issues.ToList();
        issues.AddRange(AsteroidSurveyEvidenceValidator.Validate(survey).Issues
            .Select(issue => new AsteroidSurveySensorConfigurationIssue(issue.Code, issue.Message)));

        if (survey.Sensor is not null)
        {
            if (survey.Sensor.SensorConfigurationId != configuration.ConfigurationId)
                issues.Add(new("survey.sensor.configuration.identity.mismatch",
                    "The survey was acquired with a different sensor-configuration identity."));
            if (survey.Sensor.SensorConfigurationRevision != configuration.Revision)
                issues.Add(new("survey.sensor.configuration.revision.mismatch",
                    "The survey was acquired with a different sensor-configuration revision."));
        }

        if (configuration.Capabilities is null || survey.Readings is null)
            return new AsteroidSurveySensorConfigurationValidationResult(issues.AsReadOnly());

        var declared = new Dictionary<string, AsteroidSurveySensorCapability>(StringComparer.Ordinal);
        foreach (var capability in configuration.Capabilities)
        {
            if (capability is not null &&
                !string.IsNullOrWhiteSpace(capability.SignalId))
                declared.TryAdd(capability.SignalId, capability);
        }

        for (var index = 0; index < survey.Readings.Count; index++)
        {
            var reading = survey.Readings[index];
            if (reading is null || string.IsNullOrWhiteSpace(reading.SignalId))
                continue;

            if (!declared.TryGetValue(reading.SignalId, out var capability))
            {
                issues.Add(new("survey.sensor.signal.unsupported",
                    $"Survey signal '{reading.SignalId}' is not declared by this sensor suite."));
                continue;
            }

            if (!StringComparer.Ordinal.Equals(reading.Unit, capability.Unit))
                issues.Add(new("survey.sensor.signal.unit.mismatch",
                    $"Survey signal '{reading.SignalId}' uses unit '{reading.Unit}', but the sensor suite declares '{capability.Unit}'."));
        }

        return new AsteroidSurveySensorConfigurationValidationResult(issues.AsReadOnly());
    }
}
