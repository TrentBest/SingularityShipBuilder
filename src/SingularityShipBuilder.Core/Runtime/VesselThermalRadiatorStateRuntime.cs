using TheSingularityWorkshop.Physics.Energy;
using TheSingularityWorkshop.Physics.Thermodynamics;
using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// Immutable, host-owned thermal state for one revision-pinned radiator assembly.
/// The body is a lumped sensible-heat approximation supplied by Physics.
/// </summary>
public sealed record VesselThermalRadiatorState(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string RadiatorId,
    int Revision,
    LumpedThermalState Body);

public sealed record VesselThermalRadiatorStateIssue(string Code, string Message);

public sealed record VesselThermalRadiatorStateObservation(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string RadiatorId,
    long LogicalTick,
    int PreviousStateRevision,
    int StateRevision,
    double TimeStepSeconds,
    double InitialTemperatureKelvin,
    double FinalTemperatureKelvin,
    double GeneratorRejectedHeatJoules,
    double NetRadiatedPowerWatts,
    double NetRadiatedEnergyJoules,
    double NetEnergyIntoRadiatorJoules,
    ThermalRadiationExchangeSample PhysicsExchange,
    string PhysicsSourceRevision);

public sealed record VesselThermalRadiatorStateResult(
    VesselThermalRadiatorState? State,
    VesselThermalRadiatorStateObservation? Observation,
    IReadOnlyList<VesselThermalRadiatorStateIssue> Issues)
{
    public bool IsSuccess => State is not null && Issues.Count == 0;
}

/// <summary>
/// Advances a lumped radiator thermal state from generator rejected heat and Physics radiation.
/// The caller owns committing the returned immutable state and supplies the authoritative tick.
/// </summary>
/// <remarks>
/// This is one uniform-temperature radiator body with constant specific heat and a parallel
/// gray-surface exchange against the declared space reference. It is not a coolant loop,
/// finite-view-factor geometry, deployment/attitude model, spatial thermal mesh, or material
/// phase-change model. Rejected heat enters the radiator; signed net radiation leaves it
/// (or enters it when the environment is warmer). No hidden clock or state mutation occurs.
/// </remarks>
public static class VesselThermalRadiatorStateRuntime
{
    public const string PhysicsSourceRevision = VesselThermalRadiatorRuntime.PhysicsSourceRevision;

    public static VesselThermalRadiatorStateResult Create(
        VesselThermalRadiatorProfile profile,
        ShipDesign design,
        InteriorArrangement arrangement,
        double massKilograms,
        double specificHeatCapacityJoulesPerKilogramKelvin,
        double? referenceTemperatureKelvin = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = ValidateProfile(profile, design, arrangement);
        if (!double.IsFinite(massKilograms) || massKilograms <= 0d)
            issues.Add(new("thermal.radiator.mass.invalid", "Radiator thermal mass must be positive and finite."));
        if (!double.IsFinite(specificHeatCapacityJoulesPerKilogramKelvin) ||
            specificHeatCapacityJoulesPerKilogramKelvin <= 0d)
            issues.Add(new("thermal.radiator.specific_heat.invalid", "Radiator specific heat must be positive and finite."));
        var reference = referenceTemperatureKelvin ?? profile.SurfaceTemperatureKelvin;
        if (!double.IsFinite(reference) || reference < 0d)
            issues.Add(new("thermal.radiator.reference_temperature.invalid",
                "Reference temperature must be finite and non-negative."));
        if (issues.Count > 0)
            return Failure(issues);

        var body = new LumpedThermalState(
            massKilograms,
            profile.SurfaceTemperatureKelvin,
            specificHeatCapacityJoulesPerKilogramKelvin,
            reference);
        if (!body.IsValid)
            return Failure("thermal.radiator.body.invalid", "Physics rejected the radiator's lumped thermal properties.");

        return new(new VesselThermalRadiatorState(
            profile.VesselDesignId,
            profile.VesselDesignRevision,
            profile.ArrangementRevision,
            profile.Id,
            1,
            body), null, Array.Empty<VesselThermalRadiatorStateIssue>());
    }

    public static VesselThermalRadiatorStateResult Advance(
        VesselThermalRadiatorState state,
        VesselThermalRadiatorProfile profile,
        ThermalPowerConversionObservation conversion,
        ShipDesign design,
        InteriorArrangement arrangement,
        int expectedStateRevision,
        long logicalTick,
        double timeStepSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(conversion);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = ValidateProfile(profile, design, arrangement);
        if (state.VesselDesignId != profile.VesselDesignId ||
            state.VesselDesignRevision != profile.VesselDesignRevision ||
            state.ArrangementRevision != profile.ArrangementRevision ||
            !StringComparer.Ordinal.Equals(state.RadiatorId, profile.Id) ||
            state.Revision <= 0 || !state.Body.IsValid)
            issues.Add(new("thermal.radiator.state.snapshot.mismatch",
                "Radiator state must match the exact design, arrangement, radiator identity and valid thermal body."));
        if (expectedStateRevision <= 0 || state.Revision != expectedStateRevision)
            issues.Add(new("thermal.radiator.state.revision.conflict",
                "The expected radiator state revision is stale."));
        if (logicalTick < 0)
            issues.Add(new("thermal.radiator.tick.invalid", "The host logical tick must be non-negative."));
        if (!double.IsFinite(timeStepSeconds) || timeStepSeconds <= 0d)
            issues.Add(new("thermal.radiator.time_step.invalid", "The host interval must be positive and finite."));
        if (!double.IsFinite(conversion.RejectedThermalEnergyJoules) ||
            conversion.RejectedThermalEnergyJoules < 0d)
            issues.Add(new("thermal.radiator.rejected_heat.invalid",
                "Physics must provide finite non-negative rejected thermal energy."));
        if (issues.Count > 0)
            return Failure(issues);

        ThermalRadiationExchangeSample exchange;
        try
        {
            exchange = ThermalRadiation.CalculateParallelSurfaceExchange(
                profile.Id,
                $"deep-space-reference:{profile.Id}",
                state.Body.TemperatureKelvin,
                profile.SpaceTemperatureKelvin,
                profile.SurfaceEmissivityFraction,
                1d,
                profile.ExchangeAreaSquareMeters);
        }
        catch (Exception exception) when (exception is ArgumentException or ArithmeticException)
        {
            return Failure("thermal.radiator.physics_exchange.failed",
                $"The pinned Physics radiation calculation rejected the state: {exception.Message}");
        }

        var radiatedEnergy = exchange.NetPowerFromFirstToSecondWatts * timeStepSeconds;
        var netEnergy = conversion.RejectedThermalEnergyJoules - radiatedEnergy;
        if (!double.IsFinite(radiatedEnergy) || !double.IsFinite(netEnergy))
            return Failure("thermal.radiator.energy.non_finite",
                "The radiator energy balance exceeded the finite numeric range.");

        LumpedThermalState nextBody;
        try
        {
            nextBody = state.Body.ApplyNetEnergyTransfer(netEnergy);
        }
        catch (Exception exception) when (exception is ArgumentException or ArithmeticException)
        {
            return Failure("thermal.radiator.physics_state.advance.failed",
                $"The pinned Physics lumped thermal state rejected the energy balance: {exception.Message}");
        }

        var nextState = state with { Revision = checked(state.Revision + 1), Body = nextBody };
        var observation = new VesselThermalRadiatorStateObservation(
            state.VesselDesignId,
            state.VesselDesignRevision,
            state.ArrangementRevision,
            state.RadiatorId,
            logicalTick,
            state.Revision,
            nextState.Revision,
            timeStepSeconds,
            state.Body.TemperatureKelvin,
            nextBody.TemperatureKelvin,
            conversion.RejectedThermalEnergyJoules,
            exchange.NetPowerFromFirstToSecondWatts,
            radiatedEnergy,
            netEnergy,
            exchange,
            PhysicsSourceRevision);
        return new(nextState, observation, Array.Empty<VesselThermalRadiatorStateIssue>());
    }

    /// <summary>
    /// Advances from the exact electrical host-tick observation that produced the rejected heat.
    /// This overload binds thermal energy, cold-side feedback, and radiator advancement to one
    /// vessel/design/arrangement snapshot and one logical interval.
    /// </summary>
    public static VesselThermalRadiatorStateResult Advance(
        VesselThermalRadiatorState state, VesselThermalRadiatorProfile profile,
        VesselElectricalRuntimeObservation electricalObservation, ShipDesign design,
        InteriorArrangement arrangement, int expectedStateRevision)
    {
        ArgumentNullException.ThrowIfNull(electricalObservation);
        if (electricalObservation.ThermalConversion is null)
            return Failure("thermal.radiator.electrical_conversion.missing",
                "The electrical observation must contain the Physics thermal conversion ledger.");
        if (electricalObservation.VesselDesignId != profile.VesselDesignId ||
            electricalObservation.VesselDesignRevision != profile.VesselDesignRevision ||
            electricalObservation.ArrangementRevision != profile.ArrangementRevision)
            return Failure("thermal.radiator.electrical_snapshot.mismatch",
                "Electrical and radiator observations must pin the same vessel design and arrangement revisions.");
        if (electricalObservation.TimeStepSeconds is not { } interval || !double.IsFinite(interval) || interval <= 0d)
            return Failure("thermal.radiator.electrical_interval.invalid",
                "The electrical observation must carry a positive finite host interval.");
        if (electricalObservation.ColdReservoirTemperatureKelvinUsed is not { } coldSide ||
            !double.IsFinite(coldSide) || coldSide < 0d ||
            Math.Abs(coldSide - state.Body.TemperatureKelvin) > 1e-9d)
            return Failure("thermal.radiator.electrical_cold_side.mismatch",
                "The electrical conversion must use the current radiator-body temperature as its cold-side feedback.");
        return Advance(state, profile, electricalObservation.ThermalConversion, design, arrangement,
            expectedStateRevision, electricalObservation.LogicalTick, interval);
    }
    private static List<VesselThermalRadiatorStateIssue> ValidateProfile(
        VesselThermalRadiatorProfile profile,
        ShipDesign design,
        InteriorArrangement arrangement)
    {
        var issues = new List<VesselThermalRadiatorStateIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));
        if (string.IsNullOrWhiteSpace(profile.Id))
            Add("thermal.radiator.identity.invalid", "A stable radiator identity is required.");
        if (profile.VesselDesignId == Guid.Empty || profile.VesselDesignId != design.Id ||
            arrangement.VesselDesignId != design.Id)
            Add("thermal.radiator.design.identity.mismatch", "Radiator, design and arrangement identities must match.");
        if (profile.VesselDesignRevision <= 0 || profile.VesselDesignRevision != design.Revision ||
            arrangement.VesselDesignRevision != design.Revision)
            Add("thermal.radiator.design.revision.mismatch", "Radiator, design and arrangement revisions must match.");
        if (profile.ArrangementRevision <= 0 || profile.ArrangementRevision != arrangement.Revision)
            Add("thermal.radiator.arrangement.revision.mismatch", "Radiator must pin the exact arrangement revision.");
        if (!double.IsFinite(profile.SurfaceTemperatureKelvin) || profile.SurfaceTemperatureKelvin < 0d)
            Add("thermal.radiator.surface_temperature.invalid", "Initial surface temperature must be finite and non-negative.");
        if (!double.IsFinite(profile.SpaceTemperatureKelvin) || profile.SpaceTemperatureKelvin < 0d)
            Add("thermal.radiator.space_temperature.invalid", "Space reference temperature must be finite and non-negative.");
        if (!double.IsFinite(profile.SurfaceEmissivityFraction) ||
            profile.SurfaceEmissivityFraction < 0d || profile.SurfaceEmissivityFraction > 1d)
            Add("thermal.radiator.emissivity.invalid", "Surface emissivity must be within [0, 1].");
        if (!double.IsFinite(profile.ExchangeAreaSquareMeters) || profile.ExchangeAreaSquareMeters <= 0d)
            Add("thermal.radiator.area.invalid", "Exchange area must be positive and finite.");
        return issues;
    }

    private static VesselThermalRadiatorStateResult Failure(
        IEnumerable<VesselThermalRadiatorStateIssue> issues) =>
        new(null, null, issues.ToArray());

    private static VesselThermalRadiatorStateResult Failure(string code, string message) =>
        new(null, null, [new VesselThermalRadiatorStateIssue(code, message)]);
}
