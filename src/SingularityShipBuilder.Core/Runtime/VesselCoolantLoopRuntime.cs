using TheSingularityWorkshop.Physics.Materials;
using TheSingularityWorkshop.Physics.Thermodynamics;
using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>Host-controlled state of the coolant circulation pump.</summary>
public enum VesselCoolantPumpStatus
{
    Stopped,
    Running,
    Faulted
}

/// <summary>
/// Authored ideal forced-circulation loop and lumped heat-exchanger coupling.
/// Conductivity evidence and its validity range are explicit Physics material metadata.
/// </summary>
public sealed record VesselCoolantLoopProfile(
    string Id,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int Revision,
    string PumpElectricalLoadId,
    MaterialPropertyDefinition ExchangerConductivity,
    double ExchangerAreaSquareMeters,
    double ExchangerWallThicknessMeters,
    double CoolantMassKilograms,
    double CoolantSpecificHeatCapacityJoulesPerKilogramKelvin,
    double CoolantInitialTemperatureKelvin,
    double ReferenceTemperatureKelvin)
{
    /// <summary>Installed ShipDesign component slot occupied by the loop's exchanger assembly.</summary>
    public string? InstalledExchangerSlotId { get; init; }

    /// <summary>Installed ShipDesign component slot occupied by the circulation pump.</summary>
    public string? InstalledPumpSlotId { get; init; }
}

/// <summary>Immutable host-owned coolant and hot-side thermal inventory.</summary>
public sealed record VesselCoolantLoopState(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string LoopId,
    int ProfileRevision,
    int Revision,
    VesselCoolantPumpStatus PumpStatus,
    LumpedThermalState HotSide,
    LumpedThermalState Coolant);

public sealed record VesselCoolantLoopIssue(string Code, string Message);

public sealed record VesselCoolantLoopObservation(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    string LoopId,
    int ProfileRevision,
    int PreviousStateRevision,
    int StateRevision,
    long LogicalTick,
    double TimeStepSeconds,
    VesselCoolantPumpStatus PumpStatus,
    bool PumpElectricalLoadEnabled,
    double InitialHotTemperatureKelvin,
    double FinalHotTemperatureKelvin,
    double InitialCoolantTemperatureKelvin,
    double FinalCoolantTemperatureKelvin,
    double EnergyTransferredToCoolantJoules,
    double EnergyBalanceResidualJoules,
    ThermalConductionEnergyBalanceObservation? PhysicsEnergyBalance,
    string PhysicsSourceRevision);

public sealed record VesselCoolantLoopResult(
    VesselCoolantLoopState? State,
    VesselCoolantLoopObservation? Observation,
    IReadOnlyList<VesselCoolantLoopIssue> Issues)
{
    public bool IsSuccess => State is not null && Issues.Count == 0;
}

/// <summary>
/// Revision-pinned, host-ticked ideal pumped coolant loop using Physics' bounded
/// two-lumped-body conduction primitive. This is not a fluid-flow or hydrodynamics solver.
/// </summary>
/// <remarks>
/// Pump operation is an explicit host command and must agree with the named installed
/// electrical load in the same electrical observation. A stopped or faulted pump prevents
/// forced-circulation heat-exchanger transfer in this idealized model. The profile does not
/// infer mass flow, pressure, pump curves, cavitation, fluid properties varying with temperature,
/// wall thermal mass, distributed pipe losses, or exchanger fouling.
/// </remarks>
public static class VesselCoolantLoopRuntime
{
    public const string PhysicsSourceRevision = VesselElectricalRuntime.PhysicsSourceRevision;

    public static VesselCoolantLoopResult Create(
        VesselCoolantLoopProfile profile,
        ShipDesign design,
        InteriorArrangement arrangement,
        VesselElectricalSystemModel electricalModel,
        LumpedThermalState hotSide)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);
        ArgumentNullException.ThrowIfNull(electricalModel);

        var issues = ValidateProfile(profile, design, arrangement, electricalModel);
        if (!hotSide.IsValid)
            issues.Add(new("coolant.hot_side.invalid", "The hot-side Physics thermal state must be valid."));
        var coolant = new LumpedThermalState(profile.CoolantMassKilograms,
            profile.CoolantInitialTemperatureKelvin,
            profile.CoolantSpecificHeatCapacityJoulesPerKilogramKelvin,
            profile.ReferenceTemperatureKelvin);
        if (!coolant.IsValid)
            issues.Add(new("coolant.body.invalid", "The coolant Physics thermal state must be valid."));
        if (issues.Count > 0) return Failure(issues);

        return new(new VesselCoolantLoopState(profile.VesselDesignId, profile.VesselDesignRevision,
            profile.ArrangementRevision, profile.Id, profile.Revision, 1,
            VesselCoolantPumpStatus.Stopped, hotSide, coolant), null,
            Array.Empty<VesselCoolantLoopIssue>());
    }

    public static VesselCoolantLoopResult SetPumpStatus(
        VesselCoolantLoopState state,
        VesselCoolantLoopProfile profile,
        ShipDesign design,
        InteriorArrangement arrangement,
        VesselElectricalSystemModel electricalModel,
        int expectedStateRevision,
        VesselCoolantPumpStatus status)
    {
        ArgumentNullException.ThrowIfNull(state);
        var issues = ValidateProfile(profile, design, arrangement, electricalModel);
        AddStateIssues(state, profile, expectedStateRevision, issues);
        if (!Enum.IsDefined(status))
            issues.Add(new("coolant.pump.status.invalid", "Pump status is not a recognized value."));
        if (issues.Count > 0) return Failure(issues);
        if (state.PumpStatus == status)
            return new(state, null, Array.Empty<VesselCoolantLoopIssue>());
        return new(state with { PumpStatus = status, Revision = checked(state.Revision + 1) },
            null, Array.Empty<VesselCoolantLoopIssue>());
    }

    public static VesselCoolantLoopResult Advance(
        VesselCoolantLoopState state,
        VesselCoolantLoopProfile profile,
        ShipDesign design,
        InteriorArrangement arrangement,
        VesselElectricalSystemModel electricalModel,
        VesselElectricalRuntimeObservation electricalObservation,
        int expectedStateRevision)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(electricalObservation);
        var issues = ValidateProfile(profile, design, arrangement, electricalModel);
        AddStateIssues(state, profile, expectedStateRevision, issues);

        if (electricalObservation.VesselDesignId != profile.VesselDesignId ||
            electricalObservation.VesselDesignRevision != profile.VesselDesignRevision ||
            electricalObservation.ArrangementRevision != profile.ArrangementRevision ||
            electricalObservation.ElectricalSystemRevision != electricalModel.Revision)
            issues.Add(new("coolant.electrical_snapshot.mismatch",
                "The electrical observation must match the exact vessel, arrangement and electrical model revisions."));
        var load = electricalObservation.Loads.FirstOrDefault(x =>
            StringComparer.Ordinal.Equals(x.LoadId, profile.PumpElectricalLoadId));
        if (load is null)
            issues.Add(new("coolant.pump.electrical_load.missing",
                "The matching pump electrical load must be present in the same electrical observation."));
        var expectedEnabled = state.PumpStatus == VesselCoolantPumpStatus.Running;
        if (load is not null && load.IsEnabled != expectedEnabled)
            issues.Add(new("coolant.pump.electrical_state.mismatch",
                "Pump command state and its electrical load must agree in the same host-tick observation."));
        var step = electricalObservation.TimeStepSeconds ?? double.NaN;
        if (!double.IsFinite(step) || step <= 0d)
            issues.Add(new("coolant.time_step.invalid",
                "The electrical observation must carry a positive finite host interval."));
        if (electricalObservation.LogicalTick < 0)
            issues.Add(new("coolant.tick.invalid", "The host logical tick must be non-negative."));
        if (issues.Count > 0) return Failure(issues);

        var nextHot = state.HotSide;
        var nextCoolant = state.Coolant;
        var transferred = 0d;
        ThermalConductionEnergyBalanceObservation? balance = null;
        if (expectedEnabled)
        {
            try
            {
                var transfer = ThermalConduction.Transfer(state.HotSide, state.Coolant,
                    profile.ExchangerConductivity, profile.ExchangerAreaSquareMeters,
                    profile.ExchangerWallThicknessMeters, step);
                nextHot = transfer.FinalFirst;
                nextCoolant = transfer.FinalSecond;
                transferred = transfer.EnergyTransferredFromFirstToSecondJoules;
                balance = ThermalConduction.ObserveEnergyBalance(transfer);
                if (!balance.IsBalanced)
                    return Failure("coolant.physics.energy_balance.failed",
                        "Physics conduction did not satisfy the closed two-body energy balance.");
            }
            catch (Exception exception) when (exception is ArgumentException or ArithmeticException or InvalidOperationException)
            {
                return Failure("coolant.physics.transfer.failed",
                    $"Pinned Physics conduction rejected this interval: {exception.Message}");
            }
        }

        var next = state with { Revision = checked(state.Revision + 1), HotSide = nextHot, Coolant = nextCoolant };
        var observation = new VesselCoolantLoopObservation(
            state.VesselDesignId, state.VesselDesignRevision, state.ArrangementRevision,
            state.LoopId, state.ProfileRevision, state.Revision, next.Revision,
            electricalObservation.LogicalTick, step, state.PumpStatus, load!.IsEnabled,
            state.HotSide.TemperatureKelvin, nextHot.TemperatureKelvin,
            state.Coolant.TemperatureKelvin, nextCoolant.TemperatureKelvin,
            transferred, balance?.ResidualJoules ?? 0d, balance, PhysicsSourceRevision);
        return new(next, observation, Array.Empty<VesselCoolantLoopIssue>());
    }

    private static List<VesselCoolantLoopIssue> ValidateProfile(
        VesselCoolantLoopProfile profile, ShipDesign design,
        InteriorArrangement arrangement, VesselElectricalSystemModel electricalModel)
    {
        var issues = new List<VesselCoolantLoopIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));
        if (string.IsNullOrWhiteSpace(profile.Id) || profile.Revision <= 0)
            Add("coolant.profile.identity.invalid", "A stable loop identity and positive profile revision are required.");
        if (profile.VesselDesignId == Guid.Empty || profile.VesselDesignId != design.Id ||
            arrangement.VesselDesignId != design.Id || electricalModel.VesselDesignId != design.Id)
            Add("coolant.design.identity.mismatch", "Loop, design, arrangement and electrical model identities must match.");
        if (profile.VesselDesignRevision <= 0 || profile.VesselDesignRevision != design.Revision ||
            arrangement.VesselDesignRevision != design.Revision ||
            electricalModel.VesselDesignRevision != design.Revision)
            Add("coolant.design.revision.mismatch", "Loop, design, arrangement and electrical model revisions must match.");
        if (profile.ArrangementRevision <= 0 || profile.ArrangementRevision != arrangement.Revision ||
            electricalModel.ArrangementRevision != arrangement.Revision)
            Add("coolant.arrangement.revision.mismatch", "The loop must pin the exact arrangement revision.");
        if (string.IsNullOrWhiteSpace(profile.PumpElectricalLoadId) ||
            !electricalModel.Loads.Any(x => StringComparer.Ordinal.Equals(x.Id, profile.PumpElectricalLoadId)))
            Add("coolant.pump.electrical_load.invalid", "The pump must reference an installed electrical load.");
        try
        {
            profile.ExchangerConductivity.EnsureValid();
            if (profile.ExchangerConductivity.PropertyId != "thermal-conductivity" ||
                profile.ExchangerConductivity.Unit != "W/(m*K)" ||
                profile.ExchangerConductivity.Value <= 0d ||
                profile.ExchangerConductivity.ValidityQuantity != "temperature" ||
                profile.ExchangerConductivity.ValidityUnit != "K")
                Add("coolant.conductivity.invalid", "Exchanger conductivity must be a positive, temperature-valid Physics thermal-conductivity property in W/(m*K).");
        }
        catch (ArgumentException)
        {
            Add("coolant.conductivity.invalid", "Exchanger conductivity metadata must be internally valid.");
        }
        if (!double.IsFinite(profile.ExchangerAreaSquareMeters) || profile.ExchangerAreaSquareMeters <= 0d)
            Add("coolant.exchanger.area.invalid", "Exchanger area must be positive and finite.");
        if (!double.IsFinite(profile.ExchangerWallThicknessMeters) || profile.ExchangerWallThicknessMeters <= 0d)
            Add("coolant.exchanger.thickness.invalid", "Exchanger conduction path must be positive and finite.");
        if (!double.IsFinite(profile.CoolantMassKilograms) || profile.CoolantMassKilograms <= 0d)
            Add("coolant.mass.invalid", "Coolant mass must be positive and finite.");
        if (!double.IsFinite(profile.CoolantSpecificHeatCapacityJoulesPerKilogramKelvin) ||
            profile.CoolantSpecificHeatCapacityJoulesPerKilogramKelvin <= 0d)
            Add("coolant.specific_heat.invalid", "Coolant specific heat must be positive and finite.");
        if (!double.IsFinite(profile.CoolantInitialTemperatureKelvin) || profile.CoolantInitialTemperatureKelvin < 0d ||
            !double.IsFinite(profile.ReferenceTemperatureKelvin) || profile.ReferenceTemperatureKelvin < 0d)
            Add("coolant.temperature.invalid", "Coolant and reference temperatures must be finite and non-negative.");
        return issues;
    }

    private static void AddStateIssues(VesselCoolantLoopState state, VesselCoolantLoopProfile profile,
        int expectedRevision, List<VesselCoolantLoopIssue> issues)
    {
        if (state.VesselDesignId != profile.VesselDesignId ||
            state.VesselDesignRevision != profile.VesselDesignRevision ||
            state.ArrangementRevision != profile.ArrangementRevision ||
            !StringComparer.Ordinal.Equals(state.LoopId, profile.Id) ||
            state.ProfileRevision != profile.Revision || !state.HotSide.IsValid || !state.Coolant.IsValid)
            issues.Add(new("coolant.state.snapshot.mismatch",
                "Loop state must match the exact design, arrangement, profile and valid Physics thermal bodies."));
        if (expectedRevision <= 0 || state.Revision != expectedRevision)
            issues.Add(new("coolant.state.revision.conflict", "The expected coolant-loop state revision is stale."));
    }

    private static VesselCoolantLoopResult Failure(IEnumerable<VesselCoolantLoopIssue> issues) =>
        new(null, null, issues.ToArray());

    private static VesselCoolantLoopResult Failure(string code, string message) =>
        new(null, null, [new VesselCoolantLoopIssue(code, message)]);
}
