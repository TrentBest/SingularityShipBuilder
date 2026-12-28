using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Energy;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselThermalRadiatorStateRuntimeTests
{
    private static (ShipDesign Design, InteriorArrangement Arrangement, VesselThermalRadiatorProfile Profile) Fixture()
    {
        var design = ShipDesign.Create("Utility tug");
        const string space = "vessel-local";
        var deck = new DeckDefinition("main", "Main", space, 0m);
        var compartment = new CompartmentDefinition("engineering", "Engineering", "main",
            CompartmentPurpose.Machinery,
            [
                new ArrangementPoint(space, 0m, 0m),
                new ArrangementPoint(space, 3m, 0m),
                new ArrangementPoint(space, 3m, 3m),
                new ArrangementPoint(space, 0m, 3m)
            ], 2.5m);
        var arrangement = InteriorArrangement.Create(design.Id, design.Revision, [deck], [compartment]);
        var profile = new VesselThermalRadiatorProfile(
            "main-radiator", design.Id, design.Revision, arrangement.Revision,
            300d, 3d, 0.85d, 10d);
        return (design, arrangement, profile);
    }

    private static ThermalPowerConversionObservation Conversion() =>
        ThermalPowerConversion.Observe(10_000d, 900d, 300d, 0.4d, 0.9d);

    [Fact]
    public void RejectedHeatRaisesLumpedRadiatorTemperatureAndAdvancesRevision()
    {
        var (design, arrangement, profile) = Fixture();
        var created = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d);
        Assert.True(created.IsSuccess);

        var advanced = VesselThermalRadiatorStateRuntime.Advance(
            created.State!, profile, Conversion(), design, arrangement, 1, 5, 1d);

        Assert.True(advanced.IsSuccess);
        Assert.Equal(2, advanced.State!.Revision);
        Assert.True(advanced.Observation!.FinalTemperatureKelvin > 300d);
        Assert.Equal(7333.333333333333d, advanced.Observation.GeneratorRejectedHeatJoules, 5);
        Assert.Equal(advanced.Observation.GeneratorRejectedHeatJoules -
                     advanced.Observation.NetRadiatedEnergyJoules,
            advanced.Observation.NetEnergyIntoRadiatorJoules, 8);
    }

    [Fact]
    public void StaleStateRevisionAndMismatchedArrangementFailClosed()
    {
        var (design, arrangement, profile) = Fixture();
        var created = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d);
        var advanced = VesselThermalRadiatorStateRuntime.Advance(
            created.State!, profile, Conversion(), design, arrangement, 1, 5, 1d);
        var stale = VesselThermalRadiatorStateRuntime.Advance(
            advanced.State!, profile, Conversion(), design, arrangement, 1, 6, 1d);
        var revisedArrangement = arrangement.Revise(arrangement.Decks, arrangement.Compartments, arrangement.Openings);
        var mismatch = VesselThermalRadiatorStateRuntime.Advance(
            advanced.State!, profile, Conversion(), design, revisedArrangement, 2, 6, 1d);

        Assert.False(stale.IsSuccess);
        Assert.Contains(stale.Issues, issue => issue.Code == "thermal.radiator.state.revision.conflict");
        Assert.False(mismatch.IsSuccess);
        Assert.Contains(mismatch.Issues, issue => issue.Code == "thermal.radiator.arrangement.revision.mismatch");
    }

    [Fact]
    public void RadiatorCoolsWhenRadiativeLossExceedsRejectedHeat()
    {
        var (design, arrangement, profile) = Fixture();
        profile = profile with { ExchangeAreaSquareMeters = 100d };
        var created = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d);
        var lowHeat = ThermalPowerConversion.Observe(100d, 900d, 300d, 0.4d, 0.9d);

        var advanced = VesselThermalRadiatorStateRuntime.Advance(
            created.State!, profile, lowHeat, design, arrangement, 1, 5, 1d);

        Assert.True(advanced.IsSuccess);
        Assert.True(advanced.Observation!.FinalTemperatureKelvin < 300d);
    }

    [Fact]
    public void ElectricalObservationOverloadBindsThermalLedgerTickAndColdSide()
    {
        var (design, arrangement, profile) = Fixture();
        var model = VesselElectricalSystemModel.Create(design.Id, design.Revision, arrangement.Revision,
            "main-dc", 120m, 2.5m, [new VesselElectricalLoad("engineering", "Engineering",
                "engineering", VesselElectricalLoadRole.Engineering, 0.5m)]) with
        { ThermalGenerator = new VesselThermalGeneratorProfile("thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m) };
        var electricalState = VesselElectricalRuntime.Create(model, design, arrangement).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d).State!;
        var electrical = VesselElectricalRuntime.Observe(electricalState, model, design, arrangement, 17, 1d, 300d).Observation!;
        var advanced = VesselThermalRadiatorStateRuntime.Advance(radiatorState, profile, electrical, design, arrangement, radiatorState.Revision);
        Assert.True(advanced.IsSuccess);
        Assert.Equal(electrical.LogicalTick, advanced.Observation!.LogicalTick);
        Assert.Equal(electrical.TimeStepSeconds, advanced.Observation.TimeStepSeconds);
        Assert.Equal(electrical.ThermalConversion!.RejectedThermalEnergyJoules, advanced.Observation.GeneratorRejectedHeatJoules);
    }

    [Fact]
    public void ElectricalObservationWithMismatchedColdSideOrMissingLedgerFailsClosed()
    {
        var (design, arrangement, profile) = Fixture();
        var model = VesselElectricalSystemModel.Create(design.Id, design.Revision, arrangement.Revision,
            "main-dc", 120m, 2.5m, [new VesselElectricalLoad("engineering", "Engineering",
                "engineering", VesselElectricalLoadRole.Engineering, 0.5m)]) with
        { ThermalGenerator = new VesselThermalGeneratorProfile("thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m) };
        var electricalState = VesselElectricalRuntime.Create(model, design, arrangement).State!;
        var radiatorState = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d).State!;
        var electrical = VesselElectricalRuntime.Observe(electricalState, model, design, arrangement, 17, 1d, 300d).Observation!;
        var wrongColdSide = VesselThermalRadiatorStateRuntime.Advance(radiatorState, profile,
            electrical with { ColdReservoirTemperatureKelvinUsed = 310d }, design, arrangement, radiatorState.Revision);
        var missingLedger = VesselThermalRadiatorStateRuntime.Advance(radiatorState, profile,
            electrical with { ThermalConversion = null }, design, arrangement, radiatorState.Revision);
        Assert.False(wrongColdSide.IsSuccess);
        Assert.Contains(wrongColdSide.Issues, issue => issue.Code == "thermal.radiator.electrical_cold_side.mismatch");
        Assert.False(missingLedger.IsSuccess);
        Assert.Contains(missingLedger.Issues, issue => issue.Code == "thermal.radiator.electrical_conversion.missing");
    }
    [Fact]
    public void InvalidThermalMassAndTimeStepAreRejected()
    {
        var (design, arrangement, profile) = Fixture();
        var invalidMass = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 0d, 900d);
        var created = VesselThermalRadiatorStateRuntime.Create(profile, design, arrangement, 100d, 900d);
        var invalidStep = VesselThermalRadiatorStateRuntime.Advance(
            created.State!, profile, Conversion(), design, arrangement, 1, 5, 0d);

        Assert.False(invalidMass.IsSuccess);
        Assert.Contains(invalidMass.Issues, issue => issue.Code == "thermal.radiator.mass.invalid");
        Assert.False(invalidStep.IsSuccess);
        Assert.Contains(invalidStep.Issues, issue => issue.Code == "thermal.radiator.time_step.invalid");
    }
}
