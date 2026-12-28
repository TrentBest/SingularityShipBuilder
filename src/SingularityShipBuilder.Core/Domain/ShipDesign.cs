namespace SingularityShipBuilder.Core.Domain;

/// <summary>A stable, revisioned engineering definition of a vessel.</summary>
public sealed record ShipDesign(
    Guid Id,
    string Name,
    int Revision,
    IReadOnlyList<InstalledComponent> Components)
{
    public static ShipDesign Create(string name, IEnumerable<InstalledComponent>? components = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new ShipDesign(Guid.NewGuid(), name.Trim(), 1,
            (components ?? []).ToArray());
    }

    public ShipDesign Revise(IEnumerable<InstalledComponent> components) =>
        this with { Revision = checked(Revision + 1), Components = components.ToArray() };
}

/// <summary>A component instance installed at a named design slot.</summary>
public sealed record InstalledComponent(
    string SlotId,
    ComponentDefinition Definition,
    decimal Quantity = 1m);

/// <summary>Reusable engineering specification; values retain explicit units.</summary>
public sealed record ComponentDefinition(
    string Id,
    string Name,
    ComponentCategory Category,
    decimal MassKilograms,
    decimal PowerDemandKilowatts = 0m,
    decimal PowerGenerationKilowatts = 0m,
    decimal ThrustKilonewtons = 0m,
    decimal FuelCapacityKilograms = 0m,
    IReadOnlySet<ShipCapability>? Provides = null,
    IReadOnlySet<string>? CompatibleSlotTypes = null,
    decimal ManufacturingHours = 0m,
    IReadOnlyDictionary<string, decimal>? ResourceCost = null,
    IReadOnlySet<string>? RequiredManufacturingProcesses = null);

public enum ComponentCategory
{
    Structure,
    Power,
    Propulsion,
    Drive,
    LifeSupport,
    CrewAccommodation,
    Cargo,
    Utility,
    Weapon,
    Sensor
}

public enum ShipCapability
{
    AtmosphericFlight,
    OrbitalFlight,
    ChemicalPropulsion,
    ElectricPropulsion,
    WarpTravel,
    HyperspaceTravel,
    JumpTravel,
    SustainedLifeSupport,
    CargoTransport,
    CrewTransport
}

/// <summary>A declared connection point in a vessel's structure.</summary>
public sealed record ComponentSlot(string Id, string SlotType, bool Required = false);
