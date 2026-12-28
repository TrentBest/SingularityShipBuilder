using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Materials;
using TheSingularityWorkshop.Physics.Thermodynamics;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselCoolantLoopRuntimeTests
{
    private static (ShipDesign Design, InteriorArrangement Arrangement,
        VesselElectricalSystemModel Electrical, VesselCoolantLoopProfile Profile) Fixture()
    {
        var design = ShipDesign.Create("Utility tug");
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
                "engineering", VesselElectricalLoadRole.Engineering, 0.35m, false)]);
        var conductivity = new MaterialPropertyDefinition(
            "illustrative-exchanger-alloy", "thermal-conductivity", 15d, "W/(m*K)",
            PropertyEvidenceStatus.Illustrative, "fixture:utility-tug", "v1",
            "temperature", "K", 250d, 500d, "Illustrative test range only.");
        var profile = new VesselCoolantLoopProfile("primary-coolant", design.Id,
            design.Revision, arrangement.Revision, 1, "coolant-pump", conductivity,
            0.5d, 0.01d, 20d, 3900d, 300d, 300d);
        return (design, arrangement, electrical, profile);
    }

    private static VesselElectricalRuntimeObservation Observe(
        ShipDesign design, InteriorArrangement arrangement, VesselElectricalSystemModel model,
        bool pumpEnabled, long tick)
    {
        var state = VesselElectricalRuntime.Create(model, design, arrangement).State!;
        if (pumpEnabled)
            state = VesselElectricalRuntime.SetLoadEnabled(state, model, design, arrangement,
                state.Revision, "coolant-pump", true).State!;
        return VesselElectricalRuntime.Observe(state, model, design, arrangement, tick, 1d).Observation!;
    }

    [Fact]
    public void PumpOnTransfersHeatThroughPhysicsAndConservesTwoBodyEnergy()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var hot = new LumpedThermalState(100d, 400d, 500d, 300d);
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical, hot);
        var running = VesselCoolantLoopRuntime.SetPumpStatus(created.State!, profile, design,
            arrangement, electrical, 1, VesselCoolantPumpStatus.Running);
        var electricalObservation = Observe(design, arrangement, electrical, true, 11);

        var advanced = VesselCoolantLoopRuntime.Advance(running.State!, profile, design,
            arrangement, electrical, electricalObservation, running.State!.Revision);

        Assert.True(advanced.IsSuccess);
        Assert.True(advanced.Observation!.FinalHotTemperatureKelvin < 400d);
        Assert.True(advanced.Observation.FinalCoolantTemperatureKelvin > 300d);
        Assert.True(advanced.Observation.EnergyTransferredToCoolantJoules > 0d);
        Assert.True(advanced.Observation.PhysicsEnergyBalance!.IsBalanced);
        Assert.Equal(0d, advanced.Observation.EnergyBalanceResidualJoules, 8);
        Assert.Equal(VesselCoolantLoopRuntime.PhysicsSourceRevision,
            advanced.Observation.PhysicsSourceRevision);
    }

    [Fact]
    public void StoppedPumpDoesNotTransferHeatAndStillProducesHostTickObservation()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical,
            new LumpedThermalState(100d, 400d, 500d, 300d));
        var electricalObservation = Observe(design, arrangement, electrical, false, 12);

        var advanced = VesselCoolantLoopRuntime.Advance(created.State!, profile, design,
            arrangement, electrical, electricalObservation, 1);

        Assert.True(advanced.IsSuccess);
        Assert.Equal(400d, advanced.Observation!.FinalHotTemperatureKelvin);
        Assert.Equal(300d, advanced.Observation.FinalCoolantTemperatureKelvin);
        Assert.Equal(0d, advanced.Observation.EnergyTransferredToCoolantJoules);
        Assert.Null(advanced.Observation.PhysicsEnergyBalance);
        Assert.Equal(2, advanced.State!.Revision);
    }

    [Fact]
    public void PumpCommandMustMatchTheElectricalLoadInTheSameObservation()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical,
            new LumpedThermalState(100d, 400d, 500d, 300d));
        var running = VesselCoolantLoopRuntime.SetPumpStatus(created.State!, profile, design,
            arrangement, electrical, 1, VesselCoolantPumpStatus.Running);
        var pumpOffObservation = Observe(design, arrangement, electrical, false, 13);

        var rejected = VesselCoolantLoopRuntime.Advance(running.State!, profile, design,
            arrangement, electrical, pumpOffObservation, running.State!.Revision);

        Assert.False(rejected.IsSuccess);
        Assert.Contains(rejected.Issues, x => x.Code == "coolant.pump.electrical_state.mismatch");
    }

    [Fact]
    public void FaultedPumpCannotTransferHeatEvenWhenElectricalLoadIsOff()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical,
            new LumpedThermalState(100d, 400d, 500d, 300d));
        var faulted = VesselCoolantLoopRuntime.SetPumpStatus(created.State!, profile, design,
            arrangement, electrical, 1, VesselCoolantPumpStatus.Faulted);
        var observation = Observe(design, arrangement, electrical, false, 14);

        var advanced = VesselCoolantLoopRuntime.Advance(faulted.State!, profile, design,
            arrangement, electrical, observation, faulted.State!.Revision);

        Assert.True(advanced.IsSuccess);
        Assert.Equal(VesselCoolantPumpStatus.Faulted, advanced.Observation!.PumpStatus);
        Assert.Equal(0d, advanced.Observation.EnergyTransferredToCoolantJoules);
        Assert.Equal(400d, advanced.State!.HotSide.TemperatureKelvin);
    }

    [Fact]
    public void StaleStateAndProfileRevisionMismatchFailClosed()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical,
            new LumpedThermalState(100d, 400d, 500d, 300d));
        var changed = VesselCoolantLoopRuntime.SetPumpStatus(created.State!, profile, design,
            arrangement, electrical, 1, VesselCoolantPumpStatus.Running);
        var stale = VesselCoolantLoopRuntime.SetPumpStatus(changed.State!, profile, design,
            arrangement, electrical, 1, VesselCoolantPumpStatus.Stopped);
        var changedProfile = profile with { Revision = 2 };
        var mismatch = VesselCoolantLoopRuntime.SetPumpStatus(changed.State!, changedProfile,
            design, arrangement, electrical, 2, VesselCoolantPumpStatus.Stopped);

        Assert.False(stale.IsSuccess);
        Assert.Contains(stale.Issues, x => x.Code == "coolant.state.revision.conflict");
        Assert.False(mismatch.IsSuccess);
        Assert.Contains(mismatch.Issues, x => x.Code == "coolant.state.snapshot.mismatch");
    }

    [Fact]
    public void InvalidThermalConductivityAndIntervalAreRejected()
    {
        var (design, arrangement, electrical, profile) = Fixture();
        var invalidProfile = profile with
        {
            ExchangerConductivity = profile.ExchangerConductivity with { Value = -1d }
        };
        var invalid = VesselCoolantLoopRuntime.Create(invalidProfile, design, arrangement,
            electrical, new LumpedThermalState(100d, 400d, 500d, 300d));
        var created = VesselCoolantLoopRuntime.Create(profile, design, arrangement, electrical,
            new LumpedThermalState(100d, 400d, 500d, 300d));
        var invalidObservation = Observe(design, arrangement, electrical, false, 15) with
        { TimeStepSeconds = 0d };
        var rejected = VesselCoolantLoopRuntime.Advance(created.State!, profile, design,
            arrangement, electrical, invalidObservation, 1);

        Assert.False(invalid.IsSuccess);
        Assert.Contains(invalid.Issues, x => x.Code == "coolant.conductivity.invalid");
        Assert.False(rejected.IsSuccess);
        Assert.Contains(rejected.Issues, x => x.Code == "coolant.time_step.invalid");
    }
}
