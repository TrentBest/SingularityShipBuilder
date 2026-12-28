using System.Collections.ObjectModel;
using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using TheSingularityWorkshop.Physics.Electricity;
using TheSingularityWorkshop.Physics.Energy;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>Immutable electrical switch state pinned to one model and arrangement revision.</summary>
public sealed record VesselElectricalRuntimeState(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int ElectricalSystemRevision,
    int Revision,
    IReadOnlyDictionary<string, bool> LoadEnabledStates);

public sealed record VesselElectricalRuntimeIssue(string Code, string Message, string? LoadId = null);

public sealed record VesselElectricalLoadRuntimeObservation(
    string LoadId,
    string CompartmentId,
    VesselElectricalLoadRole Role,
    bool IsEnabled,
    double VoltageVolts,
    double ResistanceOhms,
    double CurrentAmperes,
    double PowerWatts);

/// <summary>One host-tick observation of the Physics ideal DC-bus calculation.</summary>
public sealed record VesselElectricalRuntimeObservation(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int ElectricalSystemRevision,
    int StateRevision,
    long LogicalTick,
    string BusId,
    double BusVoltageVolts,
    double GenerationCapacityWatts,
    double DemandWatts,
    double TotalCurrentAmperes,
    double RemainingCapacityWatts,
    bool IsOverloaded,
    string PhysicsSourceRevision,
    IReadOnlyList<VesselElectricalLoadRuntimeObservation> Loads)
{
    /// <summary>Nameplate limit before applying an optional thermal source conversion.</summary>
    public double NameplateGenerationCapacityWatts { get; init; } = GenerationCapacityWatts;

    /// <summary>Host-provided interval used for thermal energy conversion, when configured.</summary>
    public double? TimeStepSeconds { get; init; }

    /// <summary>Identity of the optional declared thermal generator.</summary>
    public string? ThermalGeneratorId { get; init; }

    /// <summary>Physics energy ledger for the current host interval, when configured.</summary>
    public ThermalPowerConversionObservation? ThermalConversion { get; init; }

    /// <summary>Cold-side reservoir temperature actually used by the Physics conversion, when configured.</summary>
    public double? ColdReservoirTemperatureKelvinUsed { get; init; }
}

public sealed record VesselElectricalRuntimeResult(
    VesselElectricalRuntimeState? State,
    IReadOnlyList<VesselElectricalRuntimeIssue> Issues)
{
    public bool IsSuccess => State is not null && Issues.Count == 0;
}

public sealed record VesselElectricalObservationResult(
    VesselElectricalRuntimeObservation? Observation,
    IReadOnlyList<VesselElectricalRuntimeIssue> Issues)
{
    public bool IsSuccess => Observation is not null && Issues.Count == 0;
}

/// <summary>
/// Immutable ShipBuilder adapter over the pinned Physics ideal resistive DC-grid calculation.
/// ShipBuilder owns installed equipment, compartment associations, switch snapshots and
/// revision pins. Physics owns Ohm's-law current and power calculation.
/// </summary>
/// <remarks>
/// Nominal kW loads are represented as equivalent resistances at the declared bus voltage.
/// This is a one-bus, fixed-voltage accounting model. It does not model batteries, generator
/// dynamics, voltage sag, AC systems, protection, load shedding, startup transients, or heat.
/// LogicalTick is supplied and owned by the host; Observe does not advance time.
/// </remarks>
public static class VesselElectricalRuntime
{
    /// <summary>Exact Physics source revision pinned by the ShipBuilder development build.</summary>
    public const string PhysicsSourceRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";

    public static VesselElectricalRuntimeResult Create(
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement)
    {
        var validation = VesselElectricalSystemValidator.Validate(model, design, arrangement);
        if (!validation.IsValid)
            return Failure(validation.Issues);

        var states = model.Loads.ToDictionary(
            load => load.Id, load => load.EnabledAtStartup, StringComparer.Ordinal);
        return new(new VesselElectricalRuntimeState(
            model.VesselDesignId,
            model.VesselDesignRevision,
            model.ArrangementRevision,
            model.Revision,
            1,
            new ReadOnlyDictionary<string, bool>(states)),
            Array.Empty<VesselElectricalRuntimeIssue>());
    }

    /// <summary>Returns a new switch-state revision after an optimistic-concurrency check.</summary>
    public static VesselElectricalRuntimeResult SetLoadEnabled(
        VesselElectricalRuntimeState state,
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement,
        int expectedStateRevision,
        string loadId,
        bool enabled)
    {
        ArgumentNullException.ThrowIfNull(state);
        var validation = VesselElectricalSystemValidator.Validate(model, design, arrangement);
        if (!validation.IsValid)
            return Failure(validation.Issues);
        if (!Matches(state, model))
            return Failure("electrical.state.snapshot.mismatch",
                "The runtime state does not match the supplied vessel, arrangement, and electrical-model revisions.");
        if (expectedStateRevision <= 0 || state.Revision != expectedStateRevision)
            return Failure("electrical.state.revision.conflict",
                "The expected electrical runtime state revision is stale.");
        if (!HasExactLoadSet(state, model))
            return Failure("electrical.state.loads.mismatch",
                "The runtime switch snapshot must contain exactly the load identities in the supplied model.");
        if (string.IsNullOrWhiteSpace(loadId))
            return Failure("electrical.command.load_id.invalid", "A load identity is required.");

        if (!state.LoadEnabledStates.ContainsKey(loadId))
            return Failure("electrical.command.load.unknown",
                $"Electrical load '{loadId}' is not installed in the supplied model.", loadId);
        if (state.LoadEnabledStates[loadId] == enabled)
            return new(state, Array.Empty<VesselElectricalRuntimeIssue>());

        var next = new Dictionary<string, bool>(state.LoadEnabledStates, StringComparer.Ordinal)
        {
            [loadId] = enabled
        };
        return new(new VesselElectricalRuntimeState(
            state.VesselDesignId,
            state.VesselDesignRevision,
            state.ArrangementRevision,
            state.ElectricalSystemRevision,
            checked(state.Revision + 1),
            new ReadOnlyDictionary<string, bool>(next)),
            Array.Empty<VesselElectricalRuntimeIssue>());
    }

    /// <summary>Observes the supplied immutable switch snapshot at a host-owned logical tick.</summary>
    public static VesselElectricalObservationResult Observe(
        VesselElectricalRuntimeState state,
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement,
        long logicalTick) =>
        Observe(state, model, design, arrangement, logicalTick, null);

    /// <summary>
    /// Observes one host interval. A configured thermal generator requires a positive
    /// caller-owned interval so Physics can convert source power into energy and back to
    /// average electrical capacity for that interval.
    /// </summary>
    public static VesselElectricalObservationResult Observe(
        VesselElectricalRuntimeState state,
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement,
        long logicalTick,
        double? timeStepSeconds) =>
        Observe(state, model, design, arrangement, logicalTick, timeStepSeconds, null);

    /// <summary>Observes one interval using the current radiator/body temperature as the generator cold-side input.</summary>
    public static VesselElectricalObservationResult Observe(
        VesselElectricalRuntimeState state,
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement,
        long logicalTick,
        double? timeStepSeconds,
        double? coldReservoirTemperatureKelvinOverride)
    {
        ArgumentNullException.ThrowIfNull(state);
        var validation = VesselElectricalSystemValidator.Validate(model, design, arrangement);
        if (!validation.IsValid)
            return ObservationFailure(validation.Issues);
        if (logicalTick < 0)
            return ObservationFailure("electrical.observation.tick.invalid",
                "The host logical tick must be non-negative.");
        if (!Matches(state, model))
            return ObservationFailure("electrical.state.snapshot.mismatch",
                "The runtime state does not match the supplied vessel, arrangement, and electrical-model revisions.");
        if (!HasExactLoadSet(state, model))
            return ObservationFailure("electrical.state.loads.mismatch",
                "The runtime switch snapshot must contain exactly the load identities in the supplied model.");

        if (timeStepSeconds is { } suppliedStep &&
            (!double.IsFinite(suppliedStep) || suppliedStep <= 0d))
            return ObservationFailure("electrical.observation.time_step.invalid",
                "A supplied host time step must be positive and finite.");

        var voltage = (double)model.NominalVoltageVolts;
        var nameplateCapacityWatts = (double)(model.GenerationCapacityKilowatts * 1000m);
        var capacityWatts = nameplateCapacityWatts;
        ThermalPowerConversionObservation? thermalConversion = null;
        double? coldReservoirTemperatureUsed = null;
        if (model.ThermalGenerator is { } generator)
        {
            if (timeStepSeconds is not { } step)
                return ObservationFailure("electrical.generator.time_step.required",
                    "A positive host time step is required when a thermal generator profile is configured.");
            var heatInputJoules = (double)(generator.HeatInputKilowatts * 1000m) * step;
            var coldTemperatureKelvin = coldReservoirTemperatureKelvinOverride ??
                (double)generator.ColdReservoirTemperatureKelvin;
            if (!double.IsFinite(coldTemperatureKelvin) || coldTemperatureKelvin < 0d ||
                coldTemperatureKelvin >= (double)generator.HotReservoirTemperatureKelvin)
                return ObservationFailure("electrical.generator.cold_temperature.override.invalid",
                    "The supplied cold-side reservoir temperature must be finite, non-negative, and below the hot reservoir.");
            coldReservoirTemperatureUsed = coldTemperatureKelvin;
            try
            {
                thermalConversion = ThermalPowerConversion.Observe(
                    heatInputJoules,
                    (double)generator.HotReservoirTemperatureKelvin,
                    coldTemperatureKelvin,
                    (double)generator.CarnotLimitFraction,
                    (double)generator.GeneratorEfficiencyFraction);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                return ObservationFailure("electrical.generator.physics_conversion.invalid",
                    $"The pinned Physics thermal conversion rejected the generator profile: {exception.Message}");
            }

            var generatedWatts = thermalConversion.ElectricalEnergyJoules / step;
            if (!double.IsFinite(generatedWatts) || generatedWatts < 0d)
                return ObservationFailure("electrical.generator.output.invalid",
                    "The Physics thermal conversion did not produce finite non-negative electrical power.");
            capacityWatts = Math.Min(nameplateCapacityWatts, generatedWatts);
        }

        var physicsLoads = new List<ResistiveElectricalLoad>(model.Loads.Count);
        foreach (var load in model.Loads)
        {
            var powerWatts = (double)(load.NominalPowerKilowatts * 1000m);
            var resistanceOhms = voltage * voltage / powerWatts;
            if (!double.IsFinite(resistanceOhms) || resistanceOhms <= 0d)
                return ObservationFailure("electrical.load.equivalent_resistance.invalid",
                    $"Electrical load '{load.Id}' cannot be represented as a finite positive equivalent resistance.", load.Id);
            physicsLoads.Add(new ResistiveElectricalLoad(
                load.Id, resistanceOhms, state.LoadEnabledStates[load.Id]));
        }

        ElectricalGridObservation physicsObservation;
        try
        {
            physicsObservation = ElectricalGrid.Observe(voltage, capacityWatts, physicsLoads);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            return ObservationFailure("electrical.physics.observation.failed",
                $"The pinned Physics electrical-grid observation failed: {exception.Message}");
        }

        var definitions = model.Loads.ToDictionary(load => load.Id, StringComparer.Ordinal);
        var loads = physicsObservation.Loads.Select(observation =>
        {
            var definition = definitions[observation.LoadId];
            return new VesselElectricalLoadRuntimeObservation(
                observation.LoadId,
                definition.CompartmentId,
                definition.Role,
                observation.IsEnabled,
                observation.VoltageVolts,
                observation.ResistanceOhms,
                observation.CurrentAmperes,
                observation.PowerWatts);
        }).ToArray();

        return new(new VesselElectricalRuntimeObservation(
            model.VesselDesignId,
            model.VesselDesignRevision,
            model.ArrangementRevision,
            model.Revision,
            state.Revision,
            logicalTick,
            model.BusId,
            physicsObservation.BusVoltageVolts,
            physicsObservation.GenerationCapacityWatts,
            physicsObservation.DemandWatts,
            physicsObservation.TotalCurrentAmperes,
            physicsObservation.RemainingCapacityWatts,
            physicsObservation.IsOverloaded,
            PhysicsSourceRevision,
            new ReadOnlyCollection<VesselElectricalLoadRuntimeObservation>(loads))
        {
            NameplateGenerationCapacityWatts = nameplateCapacityWatts,
            TimeStepSeconds = timeStepSeconds,
            ThermalGeneratorId = model.ThermalGenerator?.Id,
            ThermalConversion = thermalConversion,
            ColdReservoirTemperatureKelvinUsed = coldReservoirTemperatureUsed
        }, Array.Empty<VesselElectricalRuntimeIssue>());
    }

    private static bool Matches(VesselElectricalRuntimeState state, VesselElectricalSystemModel model) =>
        state.VesselDesignId == model.VesselDesignId &&
        state.VesselDesignRevision == model.VesselDesignRevision &&
        state.ArrangementRevision == model.ArrangementRevision &&
        state.ElectricalSystemRevision == model.Revision &&
        state.Revision > 0;

    private static bool HasExactLoadSet(VesselElectricalRuntimeState state, VesselElectricalSystemModel model) =>
        state.LoadEnabledStates is not null &&
        state.LoadEnabledStates.Count == model.Loads.Count &&
        model.Loads.All(load => state.LoadEnabledStates.ContainsKey(load.Id));

    private static VesselElectricalRuntimeResult Failure(
        IEnumerable<VesselElectricalSystemIssue> issues) =>
        new(null, new ReadOnlyCollection<VesselElectricalRuntimeIssue>(issues
            .Select(issue => new VesselElectricalRuntimeIssue(issue.Code, issue.Message, issue.LoadId)).ToArray()));

    private static VesselElectricalRuntimeResult Failure(string code, string message, string? loadId = null) =>
        new(null, new ReadOnlyCollection<VesselElectricalRuntimeIssue>(
            new[] { new VesselElectricalRuntimeIssue(code, message, loadId) }));

    private static VesselElectricalObservationResult ObservationFailure(
        IEnumerable<VesselElectricalSystemIssue> issues) =>
        new(null, new ReadOnlyCollection<VesselElectricalRuntimeIssue>(issues
            .Select(issue => new VesselElectricalRuntimeIssue(issue.Code, issue.Message, issue.LoadId)).ToArray()));

    private static VesselElectricalObservationResult ObservationFailure(
        string code, string message, string? loadId = null) =>
        new(null, new ReadOnlyCollection<VesselElectricalRuntimeIssue>(
            new[] { new VesselElectricalRuntimeIssue(code, message, loadId) }));
}
