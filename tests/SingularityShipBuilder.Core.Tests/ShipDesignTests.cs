using SingularityShipBuilder.Core.Construction;
using SingularityShipBuilder.Core.Domain;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class ShipDesignTests
{
    [Fact]
    public void AnalysisDerivesMassPowerThrustAndCapabilitiesFromComponents()
    {
        var reactor = new ComponentDefinition("reactor", "Fusion reactor", ComponentCategory.Power,
            12_000m, PowerGenerationKilowatts: 800m);
        var drive = new ComponentDefinition("drive", "Ion drive", ComponentCategory.Propulsion,
            2_000m, PowerDemandKilowatts: 250m, ThrustKilonewtons: 40m,
            Provides: new HashSet<ShipCapability> { ShipCapability.ElectricPropulsion, ShipCapability.OrbitalFlight });
        var design = ShipDesign.Create("Test vessel",
            [new("reactor-slot", reactor), new("drive-slot", drive)]);

        var result = ShipDesignAnalyzer.Analyze(design);

        Assert.Equal(14_000m, result.DryMassKilograms);
        Assert.Equal(250m, result.PowerDemandKilowatts);
        Assert.Equal(800m, result.PowerGenerationKilowatts);
        Assert.Equal(550m, result.NetPowerKilowatts);
        Assert.Equal(40m, result.TotalThrustKilonewtons);
        Assert.Contains(ShipCapability.ElectricPropulsion, result.Capabilities);
        Assert.True(result.IsStructurallyValid);
    }

    [Fact]
    public void RequiredSlotsAndDuplicateOccupancyAreReported()
    {
        var part = new ComponentDefinition("frame", "Frame", ComponentCategory.Structure, 100m);
        var design = ShipDesign.Create("Incomplete", [new("core", part), new("core", part)]);
        var result = ShipDesignAnalyzer.Analyze(design,
            [new("core", "structural"), new("bridge", "command", Required: true)]);

        Assert.Contains(result.Issues, i => i.Code == "slot.duplicate");
        Assert.Contains(result.Issues, i => i.Code == "slot.required");
    }

    [Fact]
    public void ConstructionPlanningChecksInventoryAndUsesSimulationWorkCapacity()
    {
        var engine = new ComponentDefinition("engine", "Main engine", ComponentCategory.Propulsion,
            1_000m, ManufacturingHours: 24m,
            ResourceCost: new Dictionary<string, decimal> { ["alloy"] = 500m, ["crystal"] = 20m });
        var design = ShipDesign.Create("Courier", [new("engine", engine)]);
        var yard = new Shipyard(Guid.NewGuid(), "Orbital Yard",
            new HashSet<string> { "assembly" },
            new Dictionary<string, decimal> { ["alloy"] = 600m, ["crystal"] = 10m },
            AvailableWorkHoursPerSimulationHour: 8m);

        var plan = ConstructionPlanner.Plan(design, yard);

        Assert.False(plan.IsBuildable);
        Assert.Equal(24m, plan.TotalWorkHours);
        Assert.Equal(3m, plan.EstimatedSimulationHours);
        Assert.Single(plan.Blockers);
        Assert.Contains("crystal", plan.Blockers[0]);
    }

    [Fact]
    public void ConstructionPlanningRequiresTheFacilitiesManufacturingProcesses()
    {
        var engine = new ComponentDefinition("engine", "Main engine", ComponentCategory.Propulsion,
            1_000m, ManufacturingHours: 10m,
            RequiredManufacturingProcesses: new HashSet<string> { "precision-machining" });
        var design = ShipDesign.Create("Courier", [new("engine", engine)]);
        var yard = new Shipyard(Guid.NewGuid(), "Basic Yard",
            new HashSet<string> { "assembly" },
            new Dictionary<string, decimal>(),
            AvailableWorkHoursPerSimulationHour: 5m);

        var plan = ConstructionPlanner.Plan(design, yard);

        Assert.False(plan.IsBuildable);
        Assert.Contains(plan.Blockers, blocker => blocker.Contains("precision-machining"));
    }
}
