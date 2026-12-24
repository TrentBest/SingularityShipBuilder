using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Operations;
using Xunit;

namespace SingularityShipBuilder.Core.Tests;

public sealed class VesselSpaceTrialRunnerTests
{
    [Fact]
    public void Run_FreeDriftPreservesVelocityAndRecordsReplayStates()
    {
        var (design, propulsion, profile) = CreateFixture();
        profile = profile with
        {
            InitialConditions = profile.InitialConditions with
            {
                LinearVelocityWorldMetersPerSecond = new SpaceTrialVector3(2d, 0d, 0d)
            },
            FixedTimeStepSeconds = 0.1d,
            MaximumSteps = 5
        };

        var result = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid(), throttle: 0d);

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Run!.Steps.Count);
        Assert.Equal(1d, result.Run.AchievedState.BodyOriginPositionWorldMeters.X, 10);
        Assert.Equal(2d, result.Run.AchievedState.BodyOriginLinearVelocityWorldMetersPerSecond.X, 10);
        Assert.Equal(VesselSpaceTrialRunner.PhysicsSourceRevision, result.Run.PhysicsSourceRevision);
    }

    [Fact]
    public void Run_FullThrottleUsesPhysicsFixedStepIntegration()
    {
        var (design, propulsion, profile) = CreateFixture();
        profile = profile with { FixedTimeStepSeconds = 0.02d, MaximumSteps = 5 };

        var result = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.Equal(0.4d, result.Run!.AchievedState.BodyOriginLinearVelocityWorldMetersPerSecond.X, 10);
        // Physics uses semi-implicit Euler: sum(a * dt * k) * dt for k=1..N.
        Assert.Equal(0.024d, result.Run.AchievedState.BodyOriginPositionWorldMeters.X, 10);
        Assert.Equal(20_000d, result.Run.Steps[0].ThrustForceWorldNewtons.X, 8);
    }

    [Fact]
    public void Run_UniformGravityAndPointMassGravityAreSampledThroughPhysics()
    {
        var (design, propulsion, profile) = CreateFixture();
        var uniform = profile with
        {
            Environment = profile.Environment with
            {
                Gravity = profile.Environment.Gravity with
                {
                    Mode = SpaceTrialGravityMode.UniformAcceleration,
                    UniformAccelerationWorldMetersPerSecondSquared = new SpaceTrialVector3(0d, -9.81d, 0d)
                }
            },
            FixedTimeStepSeconds = 0.02d,
            MaximumSteps = 5
        };

        var uniformResult = VesselSpaceTrialRunner.Run(uniform, design, propulsion, Guid.NewGuid(), throttle: 0d);
        Assert.True(uniformResult.IsSuccess);
        Assert.Equal(-0.981d, uniformResult.Run!.AchievedState.BodyOriginLinearVelocityWorldMetersPerSecond.Y, 8);

        var pointMass = profile with
        {
            InitialConditions = profile.InitialConditions with
            {
                PositionWorldMeters = new SpaceTrialVector3(0d, 1_000d, 0d)
            },
            Environment = profile.Environment with
            {
                Gravity = new SpaceTrialGravityProfile(
                    SpaceTrialGravityMode.PointMassSources,
                    SpaceTrialVector3.Zero,
                    [new SpaceTrialGravitySource("primary", 5.972e24, SpaceTrialVector3.Zero)],
                    6.67430e-11)
            },
            FixedTimeStepSeconds = 0.001d,
            MaximumSteps = 1
        };

        var pointMassResult = VesselSpaceTrialRunner.Run(pointMass, design, propulsion, Guid.NewGuid(), throttle: 0d);
        Assert.True(pointMassResult.IsSuccess);
        Assert.True(pointMassResult.Run!.Steps[0].GravityForceWorldNewtons.Y < 0d);
    }

    [Fact]
    public void Run_MapsBodyOriginAndVelocityThroughAnOffsetCenterOfMass()
    {
        var (design, propulsion, profile) = CreateFixture();
        profile = profile with
        {
            MassProperties = profile.MassProperties with
            {
                CenterOfMassBodyMeters = new SpaceTrialVector3(10d, 0d, 0d)
            },
            InitialConditions = profile.InitialConditions with
            {
                AngularVelocityWorldRadiansPerSecond = new SpaceTrialVector3(0d, 0d, 1d)
            },
            FixedTimeStepSeconds = 0.02d,
            MaximumSteps = 1
        };

        var result = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid(), throttle: 0d);

        Assert.True(result.IsSuccess);
        Assert.True(result.Run!.AchievedState.BodyOriginPositionWorldMeters.X > 0.001d);
        Assert.True(result.Run.AchievedState.BodyOriginLinearVelocityWorldMetersPerSecond.X > 0.1d);
    }

    [Fact]
    public void Run_ReplaysDeterministicallyAndDoesNotMutateDesignInputs()
    {
        var (design, propulsion, profile) = CreateFixture();
        var originalDesign = design;
        var runId = Guid.NewGuid();

        var first = VesselSpaceTrialRunner.Run(profile, design, propulsion, runId);
        var replay = VesselSpaceTrialRunner.Run(profile, design, propulsion, runId);

        Assert.True(first.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.Equal(first.Run!.InitialState, replay.Run!.InitialState);
        Assert.Equal(first.Run.AchievedState, replay.Run.AchievedState);
        Assert.Equal(first.Run.Steps, replay.Run.Steps);
        Assert.Equal(originalDesign, design);
    }

    [Fact]
    public void Run_FailsClosedForInvalidThrottleAndOversizedReplay()
    {
        var (design, propulsion, profile) = CreateFixture();

        var invalidThrottle = VesselSpaceTrialRunner.Run(profile, design, propulsion, Guid.NewGuid(), throttle: 1.1d);
        Assert.False(invalidThrottle.IsSuccess);
        Assert.Contains(invalidThrottle.Issues, issue => issue.Code == "trial.run.throttle.invalid");

        var oversized = VesselSpaceTrialRunner.Run(
            profile with { MaximumSteps = VesselSpaceTrialRunner.MaximumReplayableSteps + 1 },
            design, propulsion, Guid.NewGuid());
        Assert.False(oversized.IsSuccess);
        Assert.Contains(oversized.Issues, issue => issue.Code == "trial.runtime.step-limit.unsupported");
    }

    private static (ShipDesign Design, PropulsionModel Propulsion, VesselSpaceTrialProfile Profile) CreateFixture()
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
                "Illustrative test fixture mass, not a vehicle specification.",
                "fixture:space-trial-runner:v1"),
            new SpaceTrialPropulsionProfile(
                SpaceTrialPropulsionAggregationMode.SelectedUnitsAlignedOnFixedAxis,
                ["main-left", "main-right"],
                new SpaceTrialVector3(1d, 0d, 0d),
                "fighter.body",
                "fixture:aligned-engine-axis:v1"),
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
            5);
        return (design, propulsion, profile);
    }
}
