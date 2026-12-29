using System.Collections.ObjectModel;
using SingularityShipBuilder.Core.Arrangement;

namespace SingularityShipBuilder.Core.Domain;

/// <summary>Functional class assigned to one ideal DC-bus load.</summary>
public enum VesselElectricalLoadRole
{
    FlightControls,
    Navigation,
    Sensors,
    LifeSupport,
    Lighting,
    Propulsion,
    Engineering,
    CargoHandling,
    Airlock,
    CrewSupport,
    Other
}

/// <summary>
/// One installed vessel load at its nominal operating power. The first runtime maps this
/// nominal demand to an equivalent resistive load at the bus voltage; it does not claim
/// constant-power electronics or startup transients.
/// </summary>
public sealed record VesselElectricalLoad(
    string Id,
    string Name,
    string CompartmentId,
    VesselElectricalLoadRole Role,
    decimal NominalPowerKilowatts,
    bool EnabledAtStartup = true);

/// <summary>
/// Explicit thermal-to-electric source profile. Heat input and reservoir temperatures are
/// authored assumptions; Physics applies its declared Carnot-bounded conversion ledger.
/// This is not a reactor, working-fluid, turbine, or generator-dynamics model.
/// </summary>
public sealed record VesselThermalGeneratorProfile(
    string Id,
    decimal HeatInputKilowatts,
    decimal HotReservoirTemperatureKelvin,
    decimal ColdReservoirTemperatureKelvin,
    decimal CarnotLimitFraction,
    decimal GeneratorEfficiencyFraction)
{
    /// <summary>Installed ShipDesign component slot occupied by this generator.</summary>
    public string? InstalledComponentSlotId { get; init; }
}

/// <summary>
/// Revisioned single-bus electrical configuration pinned to one vessel design and one
/// interior arrangement revision. Generation capacity is available electrical power,
/// not an energy-storage or generator-dynamics model.
/// </summary>
public sealed record VesselElectricalSystemModel(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int Revision,
    string BusId,
    decimal NominalVoltageVolts,
    decimal GenerationCapacityKilowatts,
    IReadOnlyList<VesselElectricalLoad> Loads)
{
    /// <summary>Optional explicit thermal-to-electric source profile; null uses declared fixed capacity.</summary>
    public VesselThermalGeneratorProfile? ThermalGenerator { get; init; }

    /// <summary>Creates the first revision of an electrical bus and its installed loads.</summary>
    public static VesselElectricalSystemModel Create(
        Guid vesselDesignId,
        int vesselDesignRevision,
        int arrangementRevision,
        string busId,
        decimal nominalVoltageVolts,
        decimal generationCapacityKilowatts,
        IEnumerable<VesselElectricalLoad>? loads = null) =>
        new(vesselDesignId, vesselDesignRevision, arrangementRevision, 1, busId,
            nominalVoltageVolts, generationCapacityKilowatts, (loads ?? []).ToArray());

    /// <summary>Creates a new model revision while preserving the vessel and arrangement pins.</summary>
    public VesselElectricalSystemModel Revise(
        IEnumerable<VesselElectricalLoad> loads,
        decimal? generationCapacityKilowatts = null) =>
        this with
        {
            Revision = checked(Revision + 1),
            Loads = loads.ToArray(),
            GenerationCapacityKilowatts = generationCapacityKilowatts ?? GenerationCapacityKilowatts
        };
}

public sealed record VesselElectricalSystemIssue(string Code, string Message, string? LoadId = null);

public sealed record VesselElectricalLoadAnalysis(
    string LoadId,
    string CompartmentId,
    VesselElectricalLoadRole Role,
    decimal NominalPowerKilowatts,
    bool EnabledAtStartup);

/// <summary>Validated electrical configuration totals; overload is reported, not rejected.</summary>
public sealed record VesselElectricalSystemAnalysis(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int ArrangementRevision,
    int ElectricalSystemRevision,
    string BusId,
    decimal NominalVoltageVolts,
    decimal GenerationCapacityKilowatts,
    decimal InstalledLoadKilowatts,
    decimal StartupDemandKilowatts,
    bool IsStartupOverloaded,
    IReadOnlyList<VesselElectricalLoadAnalysis> Loads,
    IReadOnlyList<VesselElectricalSystemIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates the vessel electrical model and its installation compartments. It does not
/// solve voltage drop, AC networks, generator response, batteries, protection, or thermal loads.
/// </summary>
public static class VesselElectricalSystemValidator
{
    public static VesselElectricalSystemAnalysis Validate(
        VesselElectricalSystemModel model,
        ShipDesign design,
        InteriorArrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(arrangement);

        var issues = new List<VesselElectricalSystemIssue>();
        void Add(string code, string message, string? loadId = null) =>
            issues.Add(new VesselElectricalSystemIssue(code, message, loadId));

        if (model.VesselDesignId == Guid.Empty || model.VesselDesignId != design.Id)
            Add("electrical.design.identity.mismatch",
                "The electrical system must reference the supplied vessel design identity.");
        if (model.VesselDesignRevision <= 0 || model.VesselDesignRevision != design.Revision)
            Add("electrical.design.revision.mismatch",
                "The electrical system must reference the supplied vessel design revision.");
        if (arrangement.VesselDesignId != design.Id ||
            arrangement.VesselDesignRevision != design.Revision)
            Add("electrical.arrangement.design.mismatch",
                "The interior arrangement must be pinned to the same vessel design identity and revision.");
        if (model.ArrangementRevision <= 0 || model.ArrangementRevision != arrangement.Revision)
            Add("electrical.arrangement.revision.mismatch",
                "The electrical system must reference the supplied interior arrangement revision.");
        if (model.Revision <= 0)
            Add("electrical.revision.invalid", "The electrical system revision must be positive.");
        if (string.IsNullOrWhiteSpace(model.BusId))
            Add("electrical.bus.identity.invalid", "A stable DC bus identity is required.");
        if (model.NominalVoltageVolts <= 0m)
            Add("electrical.bus.voltage.invalid", "Nominal bus voltage must be positive.");
        if (model.GenerationCapacityKilowatts < 0m)
            Add("electrical.bus.capacity.invalid", "Generation capacity must be non-negative.");
        if (model.Loads is null)
            Add("electrical.loads.missing", "The electrical load collection is required.");

        if (model.ThermalGenerator is { } generator)
        {
            if (string.IsNullOrWhiteSpace(generator.Id))
                Add("electrical.generator.identity.invalid", "A thermal generator identity is required.");
            if (generator.HeatInputKilowatts <= 0m)
                Add("electrical.generator.heat_input.invalid", "Thermal generator heat input must be positive.");
            if (generator.HotReservoirTemperatureKelvin <= 0m)
                Add("electrical.generator.hot_temperature.invalid", "Hot reservoir temperature must be positive.");
            if (generator.ColdReservoirTemperatureKelvin < 0m ||
                generator.ColdReservoirTemperatureKelvin >= generator.HotReservoirTemperatureKelvin)
                Add("electrical.generator.cold_temperature.invalid",
                    "Cold reservoir temperature must be non-negative and below hot reservoir temperature.");
            if (generator.CarnotLimitFraction < 0m || generator.CarnotLimitFraction > 1m)
                Add("electrical.generator.carnot_fraction.invalid",
                    "Carnot-limit fraction must be within [0, 1].");
            if (generator.GeneratorEfficiencyFraction < 0m || generator.GeneratorEfficiencyFraction > 1m)
                Add("electrical.generator.efficiency.invalid",
                    "Generator efficiency fraction must be within [0, 1].");
            if (model.GenerationCapacityKilowatts <= 0m)
                Add("electrical.generator.nameplate_capacity.invalid",
                    "A thermal generator requires positive electrical nameplate capacity.");
        }

        var loads = model.Loads ?? [];
        foreach (var duplicate in loads
                     .Where(load => load is not null && !string.IsNullOrWhiteSpace(load.Id))
                     .GroupBy(load => load.Id, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
            Add("electrical.load.duplicate",
                $"Electrical load identifier '{duplicate.Key}' is used more than once.", duplicate.Key);

        var compartments = arrangement.Compartments
            .Select(compartment => compartment.Id)
            .ToHashSet(StringComparer.Ordinal);
        decimal installed = 0m;
        decimal startup = 0m;
        var analyses = new List<VesselElectricalLoadAnalysis>();

        foreach (var load in loads)
        {
            if (load is null)
            {
                Add("electrical.load.null", "The electrical load collection cannot contain null entries.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(load.Id) || string.IsNullOrWhiteSpace(load.Name))
                Add("electrical.load.identity.invalid",
                    "Every electrical load must have an identifier and name.", load.Id);
            if (string.IsNullOrWhiteSpace(load.CompartmentId) || !compartments.Contains(load.CompartmentId))
                Add("electrical.load.compartment.missing",
                    $"Electrical load '{load.Name}' must reference a compartment in the pinned arrangement.", load.Id);
            if (!Enum.IsDefined(load.Role))
                Add("electrical.load.role.invalid",
                    $"Electrical load '{load.Name}' has an unrecognized role.", load.Id);
            if (load.NominalPowerKilowatts <= 0m)
                Add("electrical.load.power.invalid",
                    $"Electrical load '{load.Name}' must declare positive nominal power.", load.Id);

            try
            {
                installed = checked(installed + load.NominalPowerKilowatts);
                if (load.EnabledAtStartup)
                    startup = checked(startup + load.NominalPowerKilowatts);
            }
            catch (OverflowException)
            {
                Add("electrical.load.power.total.overflow",
                    "The installed or startup electrical demand exceeds the decimal accounting range.", load.Id);
            }

            analyses.Add(new VesselElectricalLoadAnalysis(
                load.Id, load.CompartmentId, load.Role,
                load.NominalPowerKilowatts, load.EnabledAtStartup));
        }

        return new VesselElectricalSystemAnalysis(
            model.VesselDesignId,
            model.VesselDesignRevision,
            model.ArrangementRevision,
            model.Revision,
            model.BusId,
            model.NominalVoltageVolts,
            model.GenerationCapacityKilowatts,
            installed,
            startup,
            startup > model.GenerationCapacityKilowatts,
            new ReadOnlyCollection<VesselElectricalLoadAnalysis>(analyses
                .OrderBy(load => load.LoadId, StringComparer.Ordinal).ToArray()),
            new ReadOnlyCollection<VesselElectricalSystemIssue>(issues));
    }
}
