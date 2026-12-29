using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Materials;
using TheSingularityWorkshop.Physics.Thermodynamics;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselThermalPlantRuntimeTests
{
    private static (ShipDesign Design, InteriorArrangement Arrangement,
        VesselElectricalSystemModel Electrical, VesselCoolantLoopProfile Coolant,
        VesselThermalRadiatorProfile Radiator) Fixture()
    {
        var design = ShipDesign.Create("Utility tug",
        [
            new InstalledComponent("thermal-generator",
                new ComponentDefinition("thermal-generator", "Thermal generator", ComponentCategory.Power, 100m)),
            new InstalledComponent("coolant-exchanger",
                new ComponentDefinition("coolant-exchanger", "Coolant exchanger", ComponentCategory.Utility, 80m)),
            new InstalledComponent("coolant-pump",
                new ComponentDefinition("coolant-pump", "Coolant circulation pump", ComponentCategory.Utility, 25m)),
            new InstalledComponent("main-radiator",
                new ComponentDefinition("main-radiator", "Radiator assembly", ComponentCategory.Utility, 120m))
        ]);
        const string space = "vessel-local";
        var deck = new DeckDefinition("main", "Main", space, 0m);
        var compartment = new CompartmentDefinition("engineering", "Engineering", "main",
            CompartmentPurpose.Machinery,
            [new ArrangementPoint(space, 0m, 0m), new ArrangementPoint(space, 3m, 0m),
             new ArrangementPoint(space, 3m, 3m), new ArrangementPoint(space, 0m, 3m)], 2.5m);
        var arrangement = InteriorArrangement.Create(design.Id, design.Revision, [deck], [compartment]);
        var electrical = VesselElectricalSystemModel.Create(design.Id, design.Revision,
            arrangement.Revision, "main-dc", 120m, 2.5m,
            [new VesselElectricalLoad("coolant-pump", "Coolant circulation pump",
                "engineering", VesselElectricalLoadRole.Engineering, 0.35m, false)]) with
        {
            ThermalGenerator = new VesselThermalGeneratorProfile(
                "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
            { InstalledComponentSlotId = "thermal-generator" }
        };
        var conductivity = new MaterialPropertyDefinition(
            "illustrative-exchanger-alloy", "thermal-conductivity", 15d, "W/(m*K)",
            PropertyEvidenceStatus.Illustrative, "fixture:thermal-plant", "v1",
            "temperature", "K", 250d, 500d, "Illustrative test range only.");
        var coolant = new VesselCoolantLoopProfile("primary-coolant", design.Id,
            design.Revision, arrangement.Revision, 1, "coolant-pump", conductivity,
            0.5d, 0.01d, 20d, 3900d, 300d, 300d)
        {
            InstalledExchangerSlotId = "coolant-exchanger",
            InstalledPumpSlotId = "coolant-pump"
        };
        var radiator = new VesselThermalRadiatorProfile(
            "main-radiator", design.Id, design.Revision, arrangement.Revision,
            300d, 3d, 0.85d, 10d)
        { InstalledComponentSlotId = "main-radiator" };
        return (design, arrangement, electrical, coolant, radiator);
    }

    [Fact]
    public void AdvancesAllModeledBranchesOnOneTickAndOneInterval()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var electricalState = VesselElectricalRuntime.Create(electrical, design, arrangement).State!;
        electricalState = VesselElectricalRuntime.SetLoadEnabled(
            electricalState, electrical, design, arrangement, electricalState.Revision,
            "coolant-pump", true).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        coolantState = VesselCoolantLoopRuntime.SetPumpStatus(coolantState, coolantProfile,
            design, arrangement, electrical, coolantState.Revision,
            VesselCoolantPumpStatus.Running).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, design, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, coolantProfile,
            radiatorState, radiatorProfile, design, arrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision,
            41, 1d);

        Assert.True(result.IsSuccess);
        Assert.Equal(41, result.Tick!.ElectricalObservation.LogicalTick);
        Assert.Equal(41, result.Tick.CoolantObservation.LogicalTick);
        Assert.Equal(41, result.Tick.RadiatorObservation.LogicalTick);
        Assert.Equal(1d, result.Tick.ElectricalObservation.TimeStepSeconds);
        Assert.Equal(result.Tick.ElectricalObservation.TimeStepSeconds,
            result.Tick.CoolantObservation.TimeStepSeconds);
        Assert.Equal(result.Tick.ElectricalObservation.TimeStepSeconds,
            result.Tick.RadiatorObservation.TimeStepSeconds);
        Assert.True(result.Tick.CoolantObservation.EnergyTransferredToCoolantJoules > 0d);
        Assert.True(result.Tick.RadiatorObservation.GeneratorRejectedHeatJoules > 0d);
        Assert.Equal(300d, result.Tick.ElectricalObservation.ColdReservoirTemperatureKelvinUsed);
        Assert.Equal(3, result.Tick.CoolantState.Revision);
        Assert.Equal(2, result.Tick.RadiatorState.Revision);
    }

    [Fact]
    public void RejectsCrossSnapshotInputsBeforeProducingAnyProposedStates()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var electricalState = VesselElectricalRuntime.Create(electrical, design, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile with { ArrangementRevision = radiatorProfile.ArrangementRevision + 1 },
            design, arrangement, 100d, 900d).State;

        Assert.Null(radiatorState);
        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, coolantProfile,
            VesselThermalRadiatorStateRuntime.Create(radiatorProfile, design, arrangement, 100d, 900d).State!,
            radiatorProfile with { ArrangementRevision = radiatorProfile.ArrangementRevision + 1 },
            design, arrangement, electricalState.Revision, coolantState.Revision, 1, 42, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x => x.Code == "thermal.plant.snapshot.mismatch");
    }

    [Fact]
    public void StaleElectricalRevisionFailsClosed()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var electricalState = VesselElectricalRuntime.Create(electrical, design, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, design, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, coolantProfile,
            radiatorState, radiatorProfile, design, arrangement,
            electricalState.Revision + 1, coolantState.Revision, radiatorState.Revision,
            43, 1d);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues, x => x.Code == "thermal.plant.electrical_revision.conflict");
    }

    [Fact]
    public void RejectsPumpElectricalMismatchWithoutReturningPartialBranchStates()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var electricalState = VesselElectricalRuntime.Create(electrical, design, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        coolantState = VesselCoolantLoopRuntime.SetPumpStatus(coolantState, coolantProfile,
            design, arrangement, electrical, coolantState.Revision,
            VesselCoolantPumpStatus.Running).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, design, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, coolantProfile,
            radiatorState, radiatorProfile, design, arrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision,
            44, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x =>
            x.Code == "thermal.plant.coolant.pump.electrical_state.mismatch");
    }
    [Fact]
    public void RejectsThermalEquipmentWithoutInstalledComponentBindings()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var unboundElectrical = electrical with
        {
            ThermalGenerator = electrical.ThermalGenerator! with { InstalledComponentSlotId = null }
        };
        var electricalState = VesselElectricalRuntime.Create(unboundElectrical, design, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, design, arrangement,
            unboundElectrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, design, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, unboundElectrical, coolantState, coolantProfile,
            radiatorState, radiatorProfile, design, arrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision,
            45, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x => x.Code == "thermal.plant.generator.installation.missing");
    }

    [Fact]
    public void RejectsCoolantPumpWithoutInstalledComponentBinding()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var unboundCoolant = coolantProfile with { InstalledPumpSlotId = null };
        var electricalState = VesselElectricalRuntime.Create(electrical, design, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(unboundCoolant, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, design, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, unboundCoolant,
            radiatorState, radiatorProfile, design, arrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision, 48, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x =>
            x.Code == "thermal.plant.coolant.pump.installation.missing");
    }

    [Fact]
    public void RejectsInstalledThermalEquipmentInAnIncompatibleComponentCategory()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var incompatibleDesign = design.Revise(design.Components.Select(component =>
            component.SlotId == "thermal-generator"
                ? component with
                {
                    Definition = component.Definition with { Category = ComponentCategory.Utility }
                }
                : component));
        var incompatibleArrangement = InteriorArrangement.Create(
            incompatibleDesign.Id, incompatibleDesign.Revision,
            arrangement.Decks, arrangement.Compartments);
        var incompatibleElectrical = electrical with
        {
            VesselDesignRevision = incompatibleDesign.Revision,
            ArrangementRevision = incompatibleArrangement.Revision
        };
        var incompatibleCoolant = coolantProfile with
        {
            VesselDesignRevision = incompatibleDesign.Revision,
            ArrangementRevision = incompatibleArrangement.Revision
        };
        var incompatibleRadiator = radiatorProfile with
        {
            VesselDesignRevision = incompatibleDesign.Revision,
            ArrangementRevision = incompatibleArrangement.Revision
        };
        var electricalState = VesselElectricalRuntime.Create(
            incompatibleElectrical, incompatibleDesign, incompatibleArrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(incompatibleCoolant,
            incompatibleDesign, incompatibleArrangement, incompatibleElectrical,
            new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            incompatibleRadiator, incompatibleDesign, incompatibleArrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, incompatibleElectrical, coolantState, incompatibleCoolant,
            radiatorState, incompatibleRadiator, incompatibleDesign, incompatibleArrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision, 46, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x => x.Code == "thermal.plant.generator.installation.category");
    }

    [Fact]
    public void RejectsAmbiguousInstalledEquipmentSlotIdentity()
    {
        var (design, arrangement, electrical, coolantProfile, radiatorProfile) = Fixture();
        var ambiguousDesign = design with
        {
            Components = design.Components.Append(design.Components[0]).ToArray()
        };
        var electricalState = VesselElectricalRuntime.Create(electrical, ambiguousDesign, arrangement).State!;
        var coolantState = VesselCoolantLoopRuntime.Create(coolantProfile, ambiguousDesign, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d)).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(
            radiatorProfile, ambiguousDesign, arrangement, 100d, 900d).State!;

        var result = VesselThermalPlantRuntime.Advance(
            electricalState, electrical, coolantState, coolantProfile,
            radiatorState, radiatorProfile, ambiguousDesign, arrangement,
            electricalState.Revision, coolantState.Revision, radiatorState.Revision, 47, 1d);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Tick);
        Assert.Contains(result.Issues, x => x.Code == "thermal.plant.generator.installation.slot");
    }

}
