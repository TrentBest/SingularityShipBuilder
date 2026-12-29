using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Runtime;

/// <summary>
/// One atomic host proposal for the vessel's currently modeled electrical and thermal branches.
/// The host remains responsible for committing all returned immutable states together.
/// </summary>
public sealed record VesselThermalPlantTick(
    VesselElectricalRuntimeState ElectricalState,
    VesselCoolantLoopState CoolantState,
    VesselThermalRadiatorState RadiatorState,
    VesselElectricalRuntimeObservation ElectricalObservation,
    VesselCoolantLoopObservation CoolantObservation,
    VesselThermalRadiatorStateObservation RadiatorObservation);

public sealed record VesselThermalPlantIssue(string Code, string Message);

public sealed record VesselThermalPlantResult(
    VesselThermalPlantTick? Tick,
    IReadOnlyList<VesselThermalPlantIssue> Issues)
{
    public bool IsSuccess => Tick is not null && Issues.Count == 0;
}

/// <summary>
/// Coordinates the electrical generator, ideal coolant-loop conduction and radiator radiation
/// on one vessel snapshot, logical tick and host interval.
/// </summary>
/// <remarks>
/// This coordinator deliberately preserves the present physical boundaries: the coolant loop
/// transfers energy between its declared hot-side and coolant bodies; the generator's rejected
/// heat enters the radiator body; the radiator temperature feeds the generator cold-side input.
/// No unmodeled pipe-to-radiator connection or coolant-to-generator heat exchanger is inferred.
/// All three branches consume the same electrical observation and interval. The host commits
/// the returned electrical, coolant and radiator states together or commits none of them.
/// </remarks>
public static class VesselThermalPlantRuntime
{
    public static VesselThermalPlantResult Advance(
        VesselElectricalRuntimeState electricalState,
        VesselElectricalSystemModel electricalModel,
        VesselCoolantLoopState coolantState,
        VesselCoolantLoopProfile coolantProfile,
        VesselThermalRadiatorState radiatorState,
        VesselThermalRadiatorProfile radiatorProfile,
        ShipDesign design,
        InteriorArrangement arrangement,
        int expectedElectricalStateRevision,
        int expectedCoolantStateRevision,
        int expectedRadiatorStateRevision,
        long logicalTick,
        double timeStepSeconds)
    {
        ArgumentNullException.ThrowIfNull(electricalState);
        ArgumentNullException.ThrowIfNull(electricalModel);
        ArgumentNullException.ThrowIfNull(coolantState);
        ArgumentNullException.ThrowIfNull(coolantProfile);
        ArgumentNullException.ThrowIfNull(radiatorState);
        ArgumentNullException.ThrowIfNull(radiatorProfile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = new List<VesselThermalPlantIssue>();
        if (expectedElectricalStateRevision <= 0 ||
            electricalState.Revision != expectedElectricalStateRevision)
            issues.Add(new("thermal.plant.electrical_revision.conflict",
                "The expected electrical state revision is stale."));
        if (logicalTick < 0)
            issues.Add(new("thermal.plant.tick.invalid", "The host logical tick must be non-negative."));
        if (!double.IsFinite(timeStepSeconds) || timeStepSeconds <= 0d)
            issues.Add(new("thermal.plant.interval.invalid", "The host interval must be positive and finite."));
        if (coolantProfile.VesselDesignId != radiatorProfile.VesselDesignId ||
            coolantProfile.VesselDesignRevision != radiatorProfile.VesselDesignRevision ||
            coolantProfile.ArrangementRevision != radiatorProfile.ArrangementRevision ||
            coolantProfile.VesselDesignId != design.Id ||
            coolantProfile.VesselDesignRevision != design.Revision ||
            coolantProfile.ArrangementRevision != arrangement.Revision)
            issues.Add(new("thermal.plant.snapshot.mismatch",
                "Electrical, coolant, radiator, design and arrangement must share exact vessel and arrangement pins."));

        ValidateInstalledEquipmentBinding(design, electricalModel.ThermalGenerator?.InstalledComponentSlotId,
            ComponentCategory.Power, "thermal.plant.generator.installation", "thermal generator", issues);
        ValidateInstalledEquipmentBinding(design, coolantProfile.InstalledExchangerSlotId,
            ComponentCategory.Utility, "thermal.plant.coolant.installation", "coolant exchanger", issues);
        ValidateInstalledEquipmentBinding(design, coolantProfile.InstalledPumpSlotId,
            ComponentCategory.Utility, "thermal.plant.coolant.pump.installation", "coolant circulation pump", issues);
        ValidateInstalledEquipmentBinding(design, radiatorProfile.InstalledComponentSlotId,
            ComponentCategory.Utility, "thermal.plant.radiator.installation", "radiator assembly", issues);

        if (issues.Count > 0)
            return Failure(issues);

        // The radiator body is the declared generator cold-side reservoir. This observation
        // becomes the single electrical/thermal ledger consumed by both downstream branches.
        var electrical = VesselElectricalRuntime.Observe(
            electricalState, electricalModel, design, arrangement,
            logicalTick, timeStepSeconds, radiatorState.Body.TemperatureKelvin);
        if (!electrical.IsSuccess)
            return Failure(electrical.Issues.Select(x =>
                new VesselThermalPlantIssue("thermal.plant.electrical." + x.Code, x.Message)));

        var coolant = VesselCoolantLoopRuntime.Advance(
            coolantState, coolantProfile, design, arrangement, electricalModel,
            electrical.Observation!, expectedCoolantStateRevision);
        if (!coolant.IsSuccess)
            return Failure(coolant.Issues.Select(x =>
                new VesselThermalPlantIssue("thermal.plant." + x.Code, x.Message)));

        var radiator = VesselThermalRadiatorStateRuntime.Advance(
            radiatorState, radiatorProfile, electrical.Observation!,
            design, arrangement, expectedRadiatorStateRevision);
        if (!radiator.IsSuccess)
            return Failure(radiator.Issues.Select(x =>
                new VesselThermalPlantIssue("thermal.plant." + x.Code, x.Message)));

        if (coolant.Observation!.LogicalTick != electrical.Observation!.LogicalTick ||
            radiator.Observation!.LogicalTick != electrical.Observation.LogicalTick ||
            coolant.Observation.TimeStepSeconds != radiator.Observation.TimeStepSeconds ||
            coolant.Observation.TimeStepSeconds != electrical.Observation.TimeStepSeconds)
            return Failure("thermal.plant.interval.correlation.failed",
                "Electrical, coolant and radiator observations must share the exact host tick and interval.");

        return new(new VesselThermalPlantTick(
            electricalState,
            coolant.State!,
            radiator.State!,
            electrical.Observation,
            coolant.Observation,
            radiator.Observation), Array.Empty<VesselThermalPlantIssue>());
    }

    private static void ValidateInstalledEquipmentBinding(
        ShipDesign design,
        string? slotId,
        ComponentCategory expectedCategory,
        string issueCode,
        string equipmentName,
        List<VesselThermalPlantIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(slotId))
        {
            issues.Add(new(issueCode + ".missing",
                $"The {equipmentName} must reference an installed ShipDesign component slot."));
            return;
        }

        var matches = (design.Components ?? [])
            .Where(component => component is not null &&
                StringComparer.Ordinal.Equals(component.SlotId, slotId))
            .ToArray();
        if (matches.Length != 1)
        {
            issues.Add(new(issueCode + ".slot",
                $"The {equipmentName} slot '{slotId}' must resolve to exactly one installed component."));
            return;
        }

        if (matches[0].Definition is null || matches[0].Definition.Category != expectedCategory)
            issues.Add(new(issueCode + ".category",
                $"The installed component in slot '{slotId}' must have category {expectedCategory}."));
    }

    private static VesselThermalPlantResult Failure(IEnumerable<VesselThermalPlantIssue> issues) =>
        new(null, issues.ToArray());

    private static VesselThermalPlantResult Failure(string code, string message) =>
        new(null, [new VesselThermalPlantIssue(code, message)]);
}
