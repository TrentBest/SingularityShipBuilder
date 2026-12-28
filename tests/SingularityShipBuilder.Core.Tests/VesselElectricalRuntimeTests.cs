using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselElectricalRuntimeTests
{
    private static (ShipDesign Design, InteriorArrangement Arrangement, VesselElectricalSystemModel Model) CreateFixture()
    {
        var design = ShipDesign.Create("Utility tug");
        const string space = "vessel-local";
        var deck = new DeckDefinition("main", "Main", space, 0m);
        var compartment = new CompartmentDefinition("engineering", "Engineering", "main",
            CompartmentPurpose.Other,
            [
                new ArrangementPoint(space, 0m, 0m),
                new ArrangementPoint(space, 3m, 0m),
                new ArrangementPoint(space, 3m, 3m),
                new ArrangementPoint(space, 0m, 3m)
            ],
            2.5m);
        var arrangement = InteriorArrangement.Create(design.Id, design.Revision,
            [deck], [compartment]);
        var model = VesselElectricalSystemModel.Create(
            design.Id, design.Revision, arrangement.Revision,
            "main-dc", 120m, 2m,
            [
                new VesselElectricalLoad("life-support", "Life support", "engineering",
                    VesselElectricalLoadRole.LifeSupport, 0.6m),
                new VesselElectricalLoad("navigation", "Navigation", "engineering",
                    VesselElectricalLoadRole.Navigation, 0.4m),
                new VesselElectricalLoad("cargo-handling", "Cargo handling", "engineering",
                    VesselElectricalLoadRole.CargoHandling, 1.2m, EnabledAtStartup: false)
            ]);
        return (design, arrangement, model);
    }

    [Fact]
    public void CreateAndObserveUsePinnedPhysicsGridForStartupDemand()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);

        Assert.True(created.IsSuccess);
        var result = VesselElectricalRuntime.Observe(created.State!, model, design, arrangement, 42);

        Assert.True(result.IsSuccess);
        var observation = result.Observation!;
        Assert.Equal(42, observation.LogicalTick);
        Assert.Equal("main-dc", observation.BusId);
        Assert.Equal(120d, observation.BusVoltageVolts);
        Assert.Equal(2000d, observation.GenerationCapacityWatts);
        Assert.Equal(1000d, observation.DemandWatts, 8);
        Assert.Equal(8.333333333333334d, observation.TotalCurrentAmperes, 8);
        Assert.False(observation.IsOverloaded);
        Assert.Equal(VesselElectricalRuntime.PhysicsSourceRevision, observation.PhysicsSourceRevision);
        Assert.Equal(new[] { "cargo-handling", "life-support", "navigation" },
            observation.Loads.Select(load => load.LoadId));
        Assert.False(observation.Loads.Single(load => load.LoadId == "cargo-handling").IsEnabled);
    }

    [Fact]
    public void SwitchingCargoHandlingOnProducesPinnedOverloadObservation()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);
        var switched = VesselElectricalRuntime.SetLoadEnabled(
            created.State!, model, design, arrangement, 1, "cargo-handling", true);

        Assert.True(switched.IsSuccess);
        Assert.Equal(2, switched.State!.Revision);
        var result = VesselElectricalRuntime.Observe(switched.State, model, design, arrangement, 43);

        Assert.True(result.IsSuccess);
        Assert.Equal(2200d, result.Observation!.DemandWatts, 8);
        Assert.Equal(-200d, result.Observation.RemainingCapacityWatts, 8);
        Assert.True(result.Observation.IsOverloaded);
        Assert.True(result.Observation.Loads.Single(load => load.LoadId == "cargo-handling").IsEnabled);
    }

    [Fact]
    public void SwitchingCargoHandlingBackOffRestoresAvailableCapacity()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);
        var on = VesselElectricalRuntime.SetLoadEnabled(
            created.State!, model, design, arrangement, 1, "cargo-handling", true);
        var off = VesselElectricalRuntime.SetLoadEnabled(
            on.State!, model, design, arrangement, 2, "cargo-handling", false);

        Assert.True(off.IsSuccess);
        Assert.Equal(3, off.State!.Revision);
        var result = VesselElectricalRuntime.Observe(off.State, model, design, arrangement, 44);
        Assert.True(result.IsSuccess);
        Assert.Equal(1000d, result.Observation!.DemandWatts, 8);
        Assert.False(result.Observation.IsOverloaded);
    }

    [Fact]
    public void StaleSwitchRevisionAndUnknownLoadsFailWithoutChangingState()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);
        var changed = VesselElectricalRuntime.SetLoadEnabled(
            created.State!, model, design, arrangement, 1, "cargo-handling", true);

        var stale = VesselElectricalRuntime.SetLoadEnabled(
            changed.State!, model, design, arrangement, 1, "cargo-handling", false);
        var unknown = VesselElectricalRuntime.SetLoadEnabled(
            changed.State!, model, design, arrangement, 2, "missing", true);

        Assert.False(stale.IsSuccess);
        Assert.Contains(stale.Issues, issue => issue.Code == "electrical.state.revision.conflict");
        Assert.False(unknown.IsSuccess);
        Assert.Contains(unknown.Issues, issue => issue.Code == "electrical.command.load.unknown");
        Assert.True(changed.State!.LoadEnabledStates["cargo-handling"]);
    }

    [Fact]
    public void NoOpSwitchCommandDoesNotInventANewStateRevision()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);

        var result = VesselElectricalRuntime.SetLoadEnabled(
            created.State!, model, design, arrangement, 1, "cargo-handling", false);

        Assert.True(result.IsSuccess);
        Assert.Same(created.State, result.State);
        Assert.Equal(1, result.State!.Revision);
    }

    [Fact]
    public void ModelAndRuntimeStateMustMatchExactDesignAndArrangementRevisions()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);
        var revisedArrangement = arrangement.Revise(arrangement.Decks, arrangement.Compartments, arrangement.Openings);

        var staleModel = VesselElectricalRuntime.Create(model, design, revisedArrangement);
        var staleStateObservation = VesselElectricalRuntime.Observe(
            created.State!, model, design, revisedArrangement, 1);
        var wrongDesign = design.Revise(design.Components);

        Assert.False(staleModel.IsSuccess);
        Assert.False(staleStateObservation.IsSuccess);
        Assert.False(VesselElectricalRuntime.Observe(
            created.State!, model, wrongDesign, arrangement, 1).IsSuccess);
    }

    [Fact]
    public void ValidatorRejectsLoadsWithoutInstalledCompartmentAndInvalidBusInputs()
    {
        var (design, arrangement, model) = CreateFixture();
        var invalid = model with
        {
            BusId = " ",
            NominalVoltageVolts = 0m,
            GenerationCapacityKilowatts = -1m,
            Loads =
            [
                new VesselElectricalLoad("orphan", "Orphan load", "missing",
                    VesselElectricalLoadRole.Other, 1m)
            ]
        };

        var result = VesselElectricalSystemValidator.Validate(invalid, design, arrangement);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.bus.identity.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.bus.voltage.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.bus.capacity.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.load.compartment.missing");
    }

    [Fact]
    public void ValidatorRejectsDuplicateLoadIdsAndNonPositivePower()
    {
        var (design, arrangement, model) = CreateFixture();
        var invalid = model with
        {
            Loads =
            [
                new VesselElectricalLoad("duplicate", "First", "engineering",
                    VesselElectricalLoadRole.Other, 1m),
                new VesselElectricalLoad("duplicate", "Second", "engineering",
                    VesselElectricalLoadRole.Other, 0m)
            ]
        };

        var result = VesselElectricalSystemValidator.Validate(invalid, design, arrangement);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.load.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.load.power.invalid");
    }

    [Fact]
    public void ThermalGeneratorUsesPhysicsConversionToSetIntervalElectricalCapacity()
    {
        var (design, arrangement, model) = CreateFixture();
        var thermalModel = model with
        {
            GenerationCapacityKilowatts = 2.5m,
            ThermalGenerator = new VesselThermalGeneratorProfile(
                "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
        };
        var created = VesselElectricalRuntime.Create(thermalModel, design, arrangement);
        Assert.True(created.IsSuccess);

        var oneSecond = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 10, 1d);
        var twoSeconds = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 11, 2d);

        Assert.True(oneSecond.IsSuccess);
        Assert.True(twoSeconds.IsSuccess);
        Assert.Equal(2500d, oneSecond.Observation!.NameplateGenerationCapacityWatts, 8);
        Assert.Equal(2400d, oneSecond.Observation.GenerationCapacityWatts, 5);
        Assert.Equal(10000d, oneSecond.Observation.ThermalConversion!.HeatInputJoules, 5);
        Assert.Equal(2400d, oneSecond.Observation.ThermalConversion.ElectricalEnergyJoules, 5);
        Assert.Equal(2400d, twoSeconds.Observation!.GenerationCapacityWatts, 5);
        Assert.Equal(4800d, twoSeconds.Observation.ThermalConversion!.ElectricalEnergyJoules, 5);
    }

    [Fact]
    public void ThermalGeneratorRequiresExplicitPositiveHostTimeStep()
    {
        var (design, arrangement, model) = CreateFixture();
        var thermalModel = model with
        {
            GenerationCapacityKilowatts = 2.5m,
            ThermalGenerator = new VesselThermalGeneratorProfile(
                "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
        };
        var created = VesselElectricalRuntime.Create(thermalModel, design, arrangement);

        var missingStep = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 10);
        var zeroStep = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 10, 0d);

        Assert.False(missingStep.IsSuccess);
        Assert.Contains(missingStep.Issues, issue => issue.Code == "electrical.generator.time_step.required");
        Assert.False(zeroStep.IsSuccess);
        Assert.Contains(zeroStep.Issues, issue => issue.Code == "electrical.observation.time_step.invalid");
    }

    [Fact]
    public void ValidatorRejectsInvalidThermalGeneratorProfile()
    {
        var (design, arrangement, model) = CreateFixture();
        var invalid = model with
        {
            ThermalGenerator = new VesselThermalGeneratorProfile(
                " ", 0m, 300m, 900m, 1.2m, -0.1m)
        };

        var result = VesselElectricalSystemValidator.Validate(invalid, design, arrangement);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.generator.identity.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.generator.heat_input.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.generator.cold_temperature.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.generator.carnot_fraction.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.generator.efficiency.invalid");
    }

    [Fact]
    public void ObservationRejectsNegativeHostLogicalTick()
    {
        var (design, arrangement, model) = CreateFixture();
        var created = VesselElectricalRuntime.Create(model, design, arrangement);

        var result = VesselElectricalRuntime.Observe(created.State!, model, design, arrangement, -1);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, issue => issue.Code == "electrical.observation.tick.invalid");
    }
    [Fact]
    public void ThermalGeneratorUsesHostSuppliedRadiatorTemperatureForColdSideEfficiency()
    {
        var (design, arrangement, model) = CreateFixture();
        var thermalModel = model with
        {
            GenerationCapacityKilowatts = 2.5m,
            ThermalGenerator = new VesselThermalGeneratorProfile(
                "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
        };
        var created = VesselElectricalRuntime.Create(thermalModel, design, arrangement);
        var baseline = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 10, 1d);
        var warmerColdSide = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 11, 1d, 400d);

        Assert.True(baseline.IsSuccess);
        Assert.True(warmerColdSide.IsSuccess);
        Assert.Equal(300d, baseline.Observation!.ColdReservoirTemperatureKelvinUsed);
        Assert.Equal(400d, warmerColdSide.Observation!.ColdReservoirTemperatureKelvinUsed);
        Assert.True(warmerColdSide.Observation.GenerationCapacityWatts <
                    baseline.Observation.GenerationCapacityWatts);
        Assert.Equal(10_000d, warmerColdSide.Observation.ThermalConversion!.HeatInputJoules);
    }

    [Fact]
    public void ThermalGeneratorRejectsInvalidHostSuppliedColdSideTemperature()
    {
        var (design, arrangement, model) = CreateFixture();
        var thermalModel = model with
        {
            GenerationCapacityKilowatts = 2.5m,
            ThermalGenerator = new VesselThermalGeneratorProfile(
                "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
        };
        var created = VesselElectricalRuntime.Create(thermalModel, design, arrangement);

        var invalid = VesselElectricalRuntime.Observe(
            created.State!, thermalModel, design, arrangement, 10, 1d, 900d);

        Assert.False(invalid.IsSuccess);
        Assert.Contains(invalid.Issues,
            issue => issue.Code == "electrical.generator.cold_temperature.override.invalid");
    }

}
