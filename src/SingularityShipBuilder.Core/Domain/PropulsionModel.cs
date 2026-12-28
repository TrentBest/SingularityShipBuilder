namespace SingularityShipBuilder.Core.Domain;

/// <summary>Declared propulsion technology; this classification does not imply a performance solver.</summary>
public enum PropulsionTechnology
{
    ChemicalRocket,
    Ion,
    HallEffect,
    Magnetoplasmadynamic,
    ElectricPropeller,
    Turbine,
    Sail,
    SolarSail,
    Other
}

/// <summary>
/// An installed propulsion unit's authored engineering inputs. Values are nameplate/design
/// inputs, not a validated engine map or a prediction of in-service performance.
/// </summary>
public sealed record PropulsionUnit(
    string Id,
    string Name,
    PropulsionTechnology Technology,
    decimal MassKilograms,
    decimal ThrustNewtons,
    decimal PowerDemandKilowatts,
    decimal PropellantMassFlowKilogramsPerSecond,
    string? PropellantId = null);

/// <summary>A revisioned propulsion configuration associated with one exact vessel revision.</summary>
public sealed record PropulsionModel(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int Revision,
    IReadOnlyList<PropulsionUnit> Units)
{
    public static PropulsionModel Create(
        Guid vesselDesignId,
        int vesselDesignRevision,
        IEnumerable<PropulsionUnit>? units = null) =>
        new(vesselDesignId, vesselDesignRevision, 1, (units ?? []).ToArray());

    public PropulsionModel Revise(IEnumerable<PropulsionUnit> units) =>
        this with { Revision = checked(Revision + 1), Units = units.ToArray() };
}

public sealed record PropulsionIssue(string Code, string Message, string? UnitId = null);

public sealed record PropulsionUnitAnalysis(
    string UnitId,
    decimal InstalledMassKilograms,
    decimal ThrustNewtons,
    decimal PowerDemandKilowatts,
    decimal PropellantMassFlowKilogramsPerSecond,
    decimal? SpecificImpulseSeconds);

public sealed record PropulsionAnalysis(
    Guid VesselDesignId,
    int VesselDesignRevision,
    int PropulsionRevision,
    decimal TotalInstalledMassKilograms,
    decimal TotalThrustNewtons,
    decimal TotalPowerDemandKilowatts,
    decimal TotalPropellantMassFlowKilogramsPerSecond,
    IReadOnlyList<PropulsionUnitAnalysis> Units,
    IReadOnlyList<PropulsionIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>
/// Validates propulsion input records and derives dimensional totals. It does not
/// calculate thrust curves, efficiency, delta-v, range, endurance, thermal loads,
/// propellant storage, or flight/vehicle dynamics.
/// </summary>
public static class PropulsionModelAnalyzer
{
    private const decimal StandardGravityMetersPerSecondSquared = 9.80665m;

    public static PropulsionAnalysis Analyze(PropulsionModel model, ShipDesign design)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(design);

        var issues = new List<PropulsionIssue>();
        if (model.VesselDesignId == Guid.Empty || model.VesselDesignId != design.Id)
            issues.Add(new("propulsion.design.identity.mismatch",
                "The propulsion model must reference the supplied vessel design identity."));
        if (model.VesselDesignRevision <= 0 || model.VesselDesignRevision != design.Revision)
            issues.Add(new("propulsion.design.revision.mismatch",
                "The propulsion model must reference the supplied vessel design revision."));
        if (model.Revision <= 0)
            issues.Add(new("propulsion.revision.invalid", "The propulsion revision must be positive."));

        foreach (var duplicate in model.Units
                     .Where(unit => !string.IsNullOrWhiteSpace(unit.Id))
                     .GroupBy(unit => unit.Id, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
            issues.Add(new("propulsion.unit.duplicate",
                $"Propulsion unit identifier '{duplicate.Key}' is used more than once.", duplicate.Key));

        decimal mass = 0, thrust = 0, power = 0, flow = 0;
        var unitResults = new List<PropulsionUnitAnalysis>();

        foreach (var unit in model.Units)
        {
            if (string.IsNullOrWhiteSpace(unit.Id) || string.IsNullOrWhiteSpace(unit.Name))
                issues.Add(new("propulsion.unit.identity.invalid",
                    "Every propulsion unit must have an identifier and name.", unit.Id));
            if (!Enum.IsDefined(unit.Technology))
                issues.Add(new("propulsion.technology.invalid",
                    $"Propulsion unit '{unit.Name}' has an unrecognized technology.", unit.Id));
            if (unit.MassKilograms < 0 || unit.ThrustNewtons < 0 ||
                unit.PowerDemandKilowatts < 0 || unit.PropellantMassFlowKilogramsPerSecond < 0)
                issues.Add(new("propulsion.input.negative",
                    $"Propulsion unit '{unit.Name}' contains a negative engineering input.", unit.Id));
            if (unit.PropellantMassFlowKilogramsPerSecond > 0 &&
                string.IsNullOrWhiteSpace(unit.PropellantId))
                issues.Add(new("propulsion.propellant.reference.missing",
                    $"Propulsion unit '{unit.Name}' has propellant flow but no propellant identifier.", unit.Id));
            if (unit.PropellantMassFlowKilogramsPerSecond > 0 && unit.ThrustNewtons <= 0)
                issues.Add(new("propulsion.flow.without.thrust",
                    $"Propulsion unit '{unit.Name}' declares propellant flow without positive thrust.", unit.Id));

            if (unit.ThrustNewtons > 0 &&
                (unit.Technology is PropulsionTechnology.Ion or PropulsionTechnology.HallEffect or
                    PropulsionTechnology.Magnetoplasmadynamic or PropulsionTechnology.ElectricPropeller) &&
                unit.PowerDemandKilowatts <= 0)
                issues.Add(new("propulsion.electric.power.missing",
                    $"Electric propulsion unit '{unit.Name}' must declare positive electrical power demand.", unit.Id));

            if (unit.ThrustNewtons > 0 &&
                (unit.Technology is PropulsionTechnology.Ion or PropulsionTechnology.HallEffect or
                    PropulsionTechnology.Magnetoplasmadynamic) &&
                unit.PropellantMassFlowKilogramsPerSecond <= 0)
                issues.Add(new("propulsion.electric.propellant.flow.missing",
                    $"Electric thruster '{unit.Name}' must declare positive propellant mass flow.", unit.Id));

            if (unit.ThrustNewtons > 0 && unit.Technology == PropulsionTechnology.ChemicalRocket &&
                unit.PropellantMassFlowKilogramsPerSecond <= 0)
                issues.Add(new("propulsion.chemical.propellant.flow.missing",
                    $"Chemical rocket '{unit.Name}' must declare positive propellant mass flow.", unit.Id));

            mass += unit.MassKilograms;
            thrust += unit.ThrustNewtons;
            power += unit.PowerDemandKilowatts;
            flow += unit.PropellantMassFlowKilogramsPerSecond;
            decimal? specificImpulse = unit.PropellantMassFlowKilogramsPerSecond > 0 &&
                                  unit.ThrustNewtons > 0
                ? unit.ThrustNewtons /
                  (unit.PropellantMassFlowKilogramsPerSecond * StandardGravityMetersPerSecondSquared)
                : null;
            unitResults.Add(new PropulsionUnitAnalysis(unit.Id, unit.MassKilograms,
                unit.ThrustNewtons, unit.PowerDemandKilowatts,
                unit.PropellantMassFlowKilogramsPerSecond, specificImpulse));
        }

        return new PropulsionAnalysis(model.VesselDesignId, model.VesselDesignRevision,
            model.Revision, mass, thrust, power, flow, unitResults, issues);
    }
}
