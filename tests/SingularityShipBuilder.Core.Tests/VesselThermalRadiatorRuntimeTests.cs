using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Energy;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselThermalRadiatorRuntimeTests
{
    private static (ShipDesign Design, InteriorArrangement Arrangement) CreateFixture()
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
            ],
            2.5m);
        var arrangement = InteriorArrangement.Create(design.Id, design.Revision,
            [deck], [compartment]);
        return (design, arrangement);
    }

    private static ThermalPowerConversionObservation Conversion() =>
        ThermalPowerConversion.Observe(10_000d, 900d, 300d, 0.4d, 0.9d);

    private static VesselThermalRadiatorProfile Profile(
        ShipDesign design,
        InteriorArrangement arrangement,
        double area = 20d,
        double surfaceTemperature = 300d,
        double spaceTemperature = 3d) =>
        new("main-radiator", design.Id, design.Revision, arrangement.Revision,
            surfaceTemperature, spaceTemperature, 0.85d, area);

    [Fact]
    public void PhysicsRadiationCapacityCanRejectTheGeneratorColdSideHeat()
    {
        var (design, arrangement) = CreateFixture();
        var result = VesselThermalRadiatorRuntime.Observe(
            Profile(design, arrangement), Conversion(), design, arrangement, 42, 1d);

        Assert.True(result.IsSuccess);
        var observation = result.Observation!;
        Assert.Equal(42, observation.LogicalTick);
        Assert.Equal(7333.333333333333d, observation.GeneratorRejectedHeatWatts, 5);
        Assert.True(observation.AvailableHeatRejectionWatts > 7600d);
        Assert.Equal(0d, observation.UnrejectedHeatWatts, 8);
        Assert.True(observation.IsHeatRejectionSufficient);
        Assert.Equal(VesselThermalRadiatorRuntime.PhysicsSourceRevision,
            observation.PhysicsSourceRevision);
        Assert.Equal("main-radiator", observation.PhysicsExchange.FirstSurfaceId);
        Assert.Equal("deep-space-reference:main-radiator",
            observation.PhysicsExchange.SecondSurfaceId);
    }

    [Fact]
    public void UndersizedRadiatorReportsUnrejectedHeatWithoutInventingTemperatureRise()
    {
        var (design, arrangement) = CreateFixture();
        var result = VesselThermalRadiatorRuntime.Observe(
            Profile(design, arrangement, area: 10d), Conversion(),
            design, arrangement, 7, 1d);

        Assert.True(result.IsSuccess);
        var observation = result.Observation!;
        Assert.False(observation.IsHeatRejectionSufficient);
        Assert.True(observation.UnrejectedHeatWatts > 0d);
        Assert.Equal(
            observation.GeneratorRejectedHeatWatts - observation.AvailableHeatRejectionWatts,
            observation.UnrejectedHeatWatts, 8);
    }

    [Fact]
    public void WarmerSpaceReferenceReportsRadiativeHeatGainAndZeroRejectionCapacity()
    {
        var (design, arrangement) = CreateFixture();
        var result = VesselThermalRadiatorRuntime.Observe(
            Profile(design, arrangement, surfaceTemperature: 250d, spaceTemperature: 300d),
            Conversion(), design, arrangement, 8, 1d);

        Assert.True(result.IsSuccess);
        Assert.Equal(0d, result.Observation!.AvailableHeatRejectionWatts);
        Assert.True(result.Observation.NetRadiativeHeatGainWatts > 0d);
        Assert.False(result.Observation.IsHeatRejectionSufficient);
    }

    [Fact]
    public void RadiatorRequiresExactVesselAndArrangementRevisionPins()
    {
        var (design, arrangement) = CreateFixture();
        var profile = Profile(design, arrangement);
        var revisedArrangement = arrangement.Revise(
            arrangement.Decks, arrangement.Compartments, arrangement.Openings);

        var stale = VesselThermalRadiatorRuntime.Observe(
            profile, Conversion(), design, revisedArrangement, 1, 1d);

        Assert.False(stale.IsSuccess);
        Assert.Contains(stale.Issues,
            issue => issue.Code == "thermal.radiator.arrangement.revision.mismatch");
    }

    [Fact]
    public void InvalidIntervalAndRadiatorInputsFailClosed()
    {
        var (design, arrangement) = CreateFixture();
        var invalid = Profile(design, arrangement) with
        {
            SurfaceEmissivityFraction = 1.1d,
            ExchangeAreaSquareMeters = 0d
        };

        var result = VesselThermalRadiatorRuntime.Observe(
            invalid, Conversion(), design, arrangement, -1, 0d);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Issues,
            issue => issue.Code == "thermal.radiator.tick.invalid");
        Assert.Contains(result.Issues,
            issue => issue.Code == "thermal.radiator.time_step.invalid");
        Assert.Contains(result.Issues,
            issue => issue.Code == "thermal.radiator.emissivity.invalid");
        Assert.Contains(result.Issues,
            issue => issue.Code == "thermal.radiator.area.invalid");
    }
}
