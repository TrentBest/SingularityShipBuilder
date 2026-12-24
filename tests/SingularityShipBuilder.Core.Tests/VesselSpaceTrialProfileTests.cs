using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Operations;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselSpaceTrialProfileTests
{
    [Fact]
    public void ValidProfilePinsDesignAndPropulsionAndDerivesSelectedThrust()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion);

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
        Assert.Equal(20_000m, result.SelectedMaximumThrustNewtons);
    }

    [Fact]
    public void ValidationRejectsStaleDesignAndPropulsionRevisions()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            VesselDesignRevision = design.Revision + 1,
            PropulsionModelRevision = propulsion.Revision + 1
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.Contains(result.Issues, issue => issue.Code == "trial.design.revision.mismatch");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.propulsion.revision.mismatch");
    }

    [Fact]
    public void ValidationRejectsIncompleteMassAndInvalidInertia()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            MassProperties = new SpaceTrialMassProperties(
                0d,
                new SpaceTrialVector3(double.NaN, 0d, 0d),
                new SpaceTrialVector3(1d, 0d, 1d),
                "",
                "")
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.Contains(result.Issues, issue => issue.Code == "trial.mass.total.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.mass.center.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.mass.inertia.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.mass.composition.missing");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.mass.evidence.missing");
    }

    [Fact]
    public void ValidationRequiresExplicitAlignedThrustAxisAndMatchingBodyFrame()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            Propulsion = CreateProfile(design, propulsion).Propulsion with
            {
                UnitThrustAxisBody = new SpaceTrialVector3(2d, 0d, 0d),
                ThrustAxisFrameId = "wrong-frame",
                AlignmentAssumptionReference = ""
            }
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.Contains(result.Issues, issue => issue.Code == "trial.propulsion.axis.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.propulsion.alignment.evidence.missing");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.frame.body.mismatch");
    }

    [Fact]
    public void VacuumProfileRequiresExplicitZeroDensityButAllowsDeclaredPointMassGravity()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            Environment = CreateProfile(design, propulsion).Environment with
            {
                Gravity = new SpaceTrialGravityProfile(
                    SpaceTrialGravityMode.PointMassSources,
                    SpaceTrialVector3.Zero,
                    [new SpaceTrialGravitySource("primary", 5.972e24,
                        new SpaceTrialVector3(0d, 0d, 0d))],
                    6.67430e-11),
                AtmosphericDensityKilogramsPerCubicMeter = 0d
            }
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.True(result.IsValid);
        Assert.Equal(0d, profile.Environment.AtmosphericDensityKilogramsPerCubicMeter);
    }

    [Fact]
    public void ValidationRejectsDuplicateOrUnresolvedPropulsionAndGravitySources()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            Propulsion = CreateProfile(design, propulsion).Propulsion with
            {
                IncludedUnitIds = ["main-left", "main-left", "missing"]
            },
            Environment = CreateProfile(design, propulsion).Environment with
            {
                Gravity = new SpaceTrialGravityProfile(
                    SpaceTrialGravityMode.PointMassSources,
                    SpaceTrialVector3.Zero,
                    [
                        new SpaceTrialGravitySource("primary", 5.972e24, SpaceTrialVector3.Zero),
                        new SpaceTrialGravitySource("primary", 0d, SpaceTrialVector3.Zero)
                    ],
                    0d)
            }
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.Contains(result.Issues, issue => issue.Code == "trial.propulsion.unit.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.propulsion.unit.unresolved");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.gravity.source.duplicate");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.gravity.source.mass.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.gravity.constant.invalid");
    }

    [Fact]
    public void ValidationRejectsUnboundedOrInvalidStepConfiguration()
    {
        var (design, propulsion) = CreateFighter();
        var profile = CreateProfile(design, propulsion) with
        {
            FixedTimeStepSeconds = 0d,
            MaximumSteps = 1_000_001
        };

        var result = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsion);

        Assert.Contains(result.Issues, issue => issue.Code == "trial.timestep.invalid");
        Assert.Contains(result.Issues, issue => issue.Code == "trial.step-limit.invalid");
    }

    private static (ShipDesign Design, PropulsionModel Propulsion) CreateFighter()
    {
        var design = ShipDesign.Create("Space-trial fighter fixture",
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
        return (design, propulsion);
    }

    private static VesselSpaceTrialProfile CreateProfile(
        ShipDesign design,
        PropulsionModel propulsion) =>
        new(
            Guid.NewGuid(),
            1,
            design.Id,
            design.Revision,
            propulsion.Revision,
            new SpaceTrialMassProperties(
                5_000d,
                new SpaceTrialVector3(0d, 0d, 0d),
                new SpaceTrialVector3(2_000d, 5_000d, 5_000d),
                "Illustrative test fixture total including hull, engines, propellant and payload.",
                "fixture:space-trial-fighter:v1"),
            new SpaceTrialPropulsionProfile(
                SpaceTrialPropulsionAggregationMode.SelectedUnitsAlignedOnFixedAxis,
                ["main-left", "main-right"],
                new SpaceTrialVector3(1d, 0d, 0d),
                "fighter.body",
                "fixture:aligned-main-engine-axis:v1"),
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
            5_000);
}
