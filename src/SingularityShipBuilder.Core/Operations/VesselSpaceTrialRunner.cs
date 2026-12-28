using System.Collections.ObjectModel;
using SingularityShipBuilder.Core.Domain;
using TheSingularityWorkshop.Physics.Astronomy;
using TheSingularityWorkshop.Physics.Dynamics;
using TheSingularityWorkshop.Physics.Spatial;

namespace SingularityShipBuilder.Core.Operations;

/// <summary>
/// A ShipBuilder-facing state expressed at the vessel body origin. Position and linear
/// velocity are world-frame quantities; orientation maps body-local axes into the world frame.
/// </summary>
public sealed record VesselSpaceTrialState(
    long StepIndex,
    double ElapsedTimeSeconds,
    SpaceTrialVector3 BodyOriginPositionWorldMeters,
    SpaceTrialQuaternion OrientationBodyToWorld,
    SpaceTrialVector3 BodyOriginLinearVelocityWorldMetersPerSecond,
    SpaceTrialVector3 AngularVelocityWorldRadiansPerSecond);

/// <summary>One immutable Physics step and its force/torque evidence, mapped to ShipBuilder frames.</summary>
public sealed record VesselSpaceTrialStep(
    VesselSpaceTrialState State,
    SpaceTrialVector3 ThrustForceWorldNewtons,
    SpaceTrialVector3 AerodynamicDragForceWorldNewtons,
    SpaceTrialVector3 GravityForceWorldNewtons,
    SpaceTrialVector3 NetForceWorldNewtons,
    SpaceTrialVector3 AppliedTorqueBodyNewtonMeters,
    SpaceTrialVector3 LinearAccelerationWorldMetersPerSecondSquared);

/// <summary>
/// Immutable replay evidence for one bounded run. The profile/design/propulsion revisions
/// and exact Physics source revision are recorded so the result is not detached from its inputs.
/// </summary>
public sealed record VesselSpaceTrialRun(
    Guid RunId,
    Guid TrialProfileId,
    int TrialProfileRevision,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int PropulsionModelRevision,
    string PhysicsSourceRevision,
    double Throttle,
    double FixedTimeStepSeconds,
    VesselSpaceTrialState InitialState,
    VesselSpaceTrialState AchievedState,
    IReadOnlyList<VesselSpaceTrialStep> Steps);

/// <summary>Fail-closed result from attempting to execute a vessel space trial.</summary>
public sealed record VesselSpaceTrialExecutionResult(
    VesselSpaceTrialRun? Run,
    IReadOnlyList<SpaceTrialProfileIssue> Issues)
{
    public bool IsSuccess => Run is not null && Issues.Count == 0;
}

/// <summary>
/// Executes a revision-pinned vessel profile through the Workshop Physics flight stepper.
/// Physics owns all force and integration equations; ShipBuilder owns the vessel/profile
/// mapping, source pins, and replay record.
/// </summary>
public static class VesselSpaceTrialRunner
{
    /// <summary>The exact Physics development source revision used by the ShipBuilder build.</summary>
    public const string PhysicsSourceRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120";

    /// <summary>
    /// Maximum steps captured in one immutable replay record. The profile validator has a
    /// larger general-purpose bound; this stricter execution bound prevents accidental
    /// multi-million-object replay allocations.
    /// </summary>
    public const int MaximumReplayableSteps = 100_000;

    /// <summary>
    /// Executes full-throttle by default, or an explicitly supplied throttle in [0,1].
    /// Initial position and velocity are interpreted at the vessel body origin. The adapter
    /// converts them to the COM reference point required by the Physics rigid-body integrator,
    /// including the angular-velocity cross-offset term, then maps every achieved state back.
    /// </summary>
    public static VesselSpaceTrialExecutionResult Run(
        VesselSpaceTrialProfile profile,
        ShipDesign design,
        PropulsionModel propulsionModel,
        Guid runId,
        double throttle = 1d)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(propulsionModel);

        var validation = VesselSpaceTrialProfileValidator.Validate(profile, design, propulsionModel);
        var issues = new List<SpaceTrialProfileIssue>(validation.Issues);
        void Add(string code, string message) => issues.Add(new(code, message));

        if (runId == Guid.Empty)
            Add("trial.run.identity.empty", "A stable run identity is required.");
        if (!double.IsFinite(throttle) || throttle < 0d || throttle > 1d)
            Add("trial.run.throttle.invalid", "Throttle must be finite and between zero and one.");
        if (profile.MaximumSteps > MaximumReplayableSteps)
            Add("trial.runtime.step-limit.unsupported",
                $"Replay capture is bounded to {MaximumReplayableSteps} steps per run.");

        if (issues.Count > 0)
            return new VesselSpaceTrialExecutionResult(null, new ReadOnlyCollection<SpaceTrialProfileIssue>(issues));

        var mass = profile.MassProperties!;
        var propulsion = profile.Propulsion!;
        var aerodynamics = profile.Aerodynamics!;
        var environment = profile.Environment!;
        var initial = profile.InitialConditions!;
        var centerOfMassBody = ToPhysicsVector(mass.CenterOfMassBodyMeters);
        var orientation = ToPhysicsQuaternion(initial.OrientationBodyToWorld);
        var angularVelocity = ToPhysicsVector(initial.AngularVelocityWorldRadiansPerSecond);
        var bodyOriginPosition = ToPhysicsVector(initial.PositionWorldMeters);
        var centerOfMassOffsetWorld = orientation.Rotate(centerOfMassBody);
        var centerOfMassPosition = bodyOriginPosition + centerOfMassOffsetWorld;
        var bodyOriginVelocity = ToPhysicsVector(initial.LinearVelocityWorldMetersPerSecond);
        var centerOfMassVelocity = bodyOriginVelocity + angularVelocity.Cross(centerOfMassOffsetWorld);

        var physicsState = new RigidBodyState(
            $"shipbuilder-vessel:{design.Id:D}",
            new Pose3d(centerOfMassPosition, orientation),
            centerOfMassVelocity,
            angularVelocity,
            0,
            0d);

        var definition = new FlightDynamicsDefinition(
            mass.TotalMassKilograms,
            (double)validation.SelectedMaximumThrustNewtons,
            aerodynamics.DragCoefficient,
            aerodynamics.ReferenceAreaSquareMeters,
            ToPhysicsVector(propulsion.UnitThrustAxisBody));
        var inertia = new DiagonalInertia(
            mass.PrincipalInertiaKilogramSquareMeters.X,
            mass.PrincipalInertiaKilogramSquareMeters.Y,
            mass.PrincipalInertiaKilogramSquareMeters.Z);

        var initialState = ToShipBuilderState(physicsState, centerOfMassBody);
        var steps = new List<VesselSpaceTrialStep>(profile.MaximumSteps);

        for (var index = 0; index < profile.MaximumSteps; index++)
        {
            var gravityAcceleration = SampleGravity(environment.Gravity, physicsState.Pose.Position);
            var input = new FlightDynamicsInput(
                throttle,
                gravityAcceleration,
                ToPhysicsVector(environment.WindVelocityWorldMetersPerSecond),
                environment.AtmosphericDensityKilogramsPerCubicMeter);

            var result = FlightDynamicsWrenchStepper.Advance(
                definition,
                physicsState,
                input,
                inertia,
                Vector3d.Zero,
                profile.FixedTimeStepSeconds);

            var achieved = ToShipBuilderState(result.State, centerOfMassBody);
            steps.Add(new VesselSpaceTrialStep(
                achieved,
                ToShipBuilderVector(result.ThrustForceNewtons),
                ToShipBuilderVector(result.AerodynamicDragForceNewtons),
                ToShipBuilderVector(result.GravityForceNewtons),
                ToShipBuilderVector(result.NetForceNewtons),
                ToShipBuilderVector(result.ControlTorqueBodyNewtonMeters),
                ToShipBuilderVector(result.LinearAccelerationMetersPerSecondSquared)));

            physicsState = result.State;
        }

        var readOnlySteps = new ReadOnlyCollection<VesselSpaceTrialStep>(steps);
        var achievedState = steps.Count == 0 ? initialState : steps[^1].State;
        var run = new VesselSpaceTrialRun(
            runId,
            profile.Id,
            profile.Revision,
            design.Id,
            design.Revision,
            propulsionModel.Revision,
            PhysicsSourceRevision,
            throttle,
            profile.FixedTimeStepSeconds,
            initialState,
            achievedState,
            readOnlySteps);

        return new VesselSpaceTrialExecutionResult(run, Array.Empty<SpaceTrialProfileIssue>());
    }

    private static Vector3d SampleGravity(SpaceTrialGravityProfile gravity, Vector3d centerOfMassWorldMeters)
    {
        return gravity.Mode switch
        {
            SpaceTrialGravityMode.ZeroGravity => Vector3d.Zero,
            SpaceTrialGravityMode.UniformAcceleration =>
                ToPhysicsVector(gravity.UniformAccelerationWorldMetersPerSecondSquared),
            SpaceTrialGravityMode.PointMassSources => NewtonianGravityField.Sample(
                gravity.PointMassSources.Select(source => new GravitatingPointMass(
                    source.BodyId,
                    source.MassKilograms,
                    ToPhysicsVector(source.PositionWorldMeters))),
                centerOfMassWorldMeters,
                gravity.GravitationalConstantCubicMetersPerKilogramSecondSquared)
                .AccelerationMetersPerSecondSquared,
            _ => throw new InvalidOperationException($"Unsupported gravity mode '{gravity.Mode}'.")
        };
    }

    private static VesselSpaceTrialState ToShipBuilderState(
        RigidBodyState centerOfMassState,
        Vector3d centerOfMassOffsetBodyMeters)
    {
        var orientation = centerOfMassState.Pose.Orientation;
        var offsetWorld = orientation.Rotate(centerOfMassOffsetBodyMeters);
        var bodyOriginPosition = centerOfMassState.Pose.Position - offsetWorld;
        var bodyOriginVelocity = centerOfMassState.LinearVelocity -
                                 centerOfMassState.AngularVelocity.Cross(offsetWorld);

        return new VesselSpaceTrialState(
            centerOfMassState.StepIndex,
            centerOfMassState.ElapsedTime,
            ToShipBuilderVector(bodyOriginPosition),
            new SpaceTrialQuaternion(orientation.X, orientation.Y, orientation.Z, orientation.W),
            ToShipBuilderVector(bodyOriginVelocity),
            ToShipBuilderVector(centerOfMassState.AngularVelocity));
    }

    private static Vector3d ToPhysicsVector(SpaceTrialVector3 value) => new(value.X, value.Y, value.Z);

    private static Quaterniond ToPhysicsQuaternion(SpaceTrialQuaternion value) =>
        new Quaterniond(value.W, value.X, value.Y, value.Z).Normalized();

    private static SpaceTrialVector3 ToShipBuilderVector(Vector3d value) =>
        new(value.X, value.Y, value.Z);
}
