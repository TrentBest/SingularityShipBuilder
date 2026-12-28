using System.Text.Json;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselSpaceTrialReplaySerializerTests
{
    [Fact]
    public void Serialize_EmitsVersionedPinnedReplayAndIdentityOnlyComponents()
    {
        var (design, propulsion, profile) = CreateFixture();
        var execution = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid());
        Assert.True(execution.IsSuccess);

        var json = VesselSpaceTrialReplaySerializer.Serialize(profile, design, propulsion, execution.Run!);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(VesselSpaceTrialReplaySerializer.Schema, root.GetProperty("schema").GetString());
        Assert.Equal(design.Id, root.GetProperty("sourcePins").GetProperty("vesselDesignId").GetGuid());
        Assert.Equal(VesselSpaceTrialRunner.PhysicsSourceRevision,
            root.GetProperty("sourcePins").GetProperty("physicsSourceRevision").GetString());
        Assert.Equal(profile.MaximumSteps, root.GetProperty("steps").GetArrayLength());
        Assert.Equal("not-provided",
            root.GetProperty("vessel").GetProperty("components")[0].GetProperty("geometryStatus").GetString());
        Assert.Equal("zeroGravity", root.GetProperty("environment").GetProperty("gravityMode").GetString());
    }

    [Fact]
    public void CreateDocument_RejectsStaleOrMismatchedRunPins()
    {
        var (design, propulsion, profile) = CreateFixture();
        var execution = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid());
        Assert.True(execution.IsSuccess);

        var staleRun = execution.Run! with { VesselDesignRevision = design.Revision + 1 };

        Assert.Throws<ArgumentException>(() =>
            VesselSpaceTrialReplaySerializer.CreateDocument(profile, design, propulsion, staleRun));
    }

    private static (ShipDesign Design, PropulsionModel Propulsion, VesselSpaceTrialProfile Profile) CreateFixture()
    {
        var design = ShipDesign.Create("Replay serialization fixture",
        [
            new InstalledComponent("hull", new ComponentDefinition(
                "fighter-hull", "Fighter hull", ComponentCategory.Structure, 4_000m))
        ]);
        var propulsion = PropulsionModel.Create(design.Id, design.Revision,
        [
            new PropulsionUnit("main-left", "Main left engine", PropulsionTechnology.ChemicalRocket,
                250m, 10_000m, 0m, 0.5m, "test-propellant"),
            new PropulsionUnit("main-right", "Main right engine", PropulsionTechnology.ChemicalRocket,
                250m, 10_000m, 0m, 0.5m, "test-propellant")
        ]);
        var profile = new VesselSpaceTrialProfile(
            Guid.NewGuid(),
            1,
            design.Id,
            design.Revision,
            propulsion.Revision,
            new SpaceTrialMassProperties(
                5_000d,
                SpaceTrialVector3.Zero,
                new SpaceTrialVector3(2_000d, 5_000d, 5_000d),
                "Test fixture only.",
                "fixture:replay:v1"),
            new SpaceTrialPropulsionProfile(
                SpaceTrialPropulsionAggregationMode.SelectedUnitsAlignedOnFixedAxis,
                ["main-left", "main-right"],
                new SpaceTrialVector3(1d, 0d, 0d),
                "fighter.body",
                "fixture:aligned-axis:v1"),
            new SpaceTrialAerodynamics(0.2d, 12d),
            new SpaceTrialEnvironment(
                "trial.world",
                new SpaceTrialGravityProfile(
                    SpaceTrialGravityMode.ZeroGravity,
                    SpaceTrialVector3.Zero,
                    [],
                    6.67430e-11),
                0d,
                SpaceTrialVector3.Zero),
            new SpaceTrialInitialConditions(
                "trial.world",
                "fighter.body",
                SpaceTrialVector3.Zero,
                SpaceTrialQuaternion.Identity,
                SpaceTrialVector3.Zero,
                SpaceTrialVector3.Zero),
            0.02d,
            4);
        return (design, propulsion, profile);
    }
}
