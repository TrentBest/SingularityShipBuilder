using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Operations;

/// <summary>The explicitly selected gravity boundary for a space-trial scenario.</summary>
public enum SpaceTrialGravityMode
{
    ZeroGravity,
    UniformAcceleration,
    PointMassSources
}

/// <summary>The only propulsion aggregation assumption supported by the first trial profile.</summary>
public enum SpaceTrialPropulsionAggregationMode
{
    SelectedUnitsAlignedOnFixedAxis
}

/// <summary>A finite Cartesian vector whose coordinate frame is declared by its owning field.</summary>
public readonly record struct SpaceTrialVector3(double X, double Y, double Z)
{
    public static SpaceTrialVector3 Zero => new(0d, 0d, 0d);

    public bool IsFinite =>
        double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public double MagnitudeSquared => (X * X) + (Y * Y) + (Z * Z);

    public bool IsUnit(double tolerance = 1e-6) =>
        IsFinite && double.IsFinite(tolerance) && tolerance > 0d &&
        Math.Abs(MagnitudeSquared - 1d) <= tolerance;
}

/// <summary>A body-local-to-world orientation quaternion.</summary>
public readonly record struct SpaceTrialQuaternion(double X, double Y, double Z, double W)
{
    public static SpaceTrialQuaternion Identity => new(0d, 0d, 0d, 1d);

    public bool IsFinite =>
        double.IsFinite(X) && double.IsFinite(Y) &&
        double.IsFinite(Z) && double.IsFinite(W);

    public bool IsUnit(double tolerance = 1e-6)
    {
        if (!IsFinite || !double.IsFinite(tolerance) || tolerance <= 0d)
            return false;

        var magnitudeSquared = (X * X) + (Y * Y) + (Z * Z) + (W * W);
        return Math.Abs(magnitudeSquared - 1d) <= tolerance;
    }
}

/// <summary>
/// Explicit trial mass properties. The total mass and its composition are supplied by the
/// trial author; they are not silently inferred from design dry mass or propulsion nameplate data.
/// Principal moments are expressed in the declared body frame.
/// </summary>
public sealed record SpaceTrialMassProperties(
    double TotalMassKilograms,
    SpaceTrialVector3 CenterOfMassBodyMeters,
    SpaceTrialVector3 PrincipalInertiaKilogramSquareMeters,
    string MassComposition,
    string EvidenceReference);

/// <summary>
/// An explicit fixed-axis aggregation of selected propulsion units. The alignment statement is
/// an authored trial assumption, not something inferred from nameplate thrust totals.
/// </summary>
public sealed record SpaceTrialPropulsionProfile(
    SpaceTrialPropulsionAggregationMode AggregationMode,
    IReadOnlyList<string> IncludedUnitIds,
    SpaceTrialVector3 UnitThrustAxisBody,
    string ThrustAxisFrameId,
    string AlignmentAssumptionReference);

/// <summary>Constant-coefficient aerodynamic inputs for the bounded first flight model.</summary>
public sealed record SpaceTrialAerodynamics(
    double DragCoefficient,
    double ReferenceAreaSquareMeters);

/// <summary>A point-mass gravity source in the trial world frame.</summary>
public sealed record SpaceTrialGravitySource(
    string BodyId,
    double MassKilograms,
    SpaceTrialVector3 PositionWorldMeters);

/// <summary>Explicit gravity selection for a trial; no default field is substituted.</summary>
public sealed record SpaceTrialGravityProfile(
    SpaceTrialGravityMode Mode,
    SpaceTrialVector3 UniformAccelerationWorldMetersPerSecondSquared,
    IReadOnlyList<SpaceTrialGravitySource> PointMassSources,
    double GravitationalConstantCubicMetersPerKilogramSecondSquared);

/// <summary>Environment boundary conditions for one space-trial profile.</summary>
public sealed record SpaceTrialEnvironment(
    string WorldFrameId,
    SpaceTrialGravityProfile Gravity,
    double AtmosphericDensityKilogramsPerCubicMeter,
    SpaceTrialVector3 WindVelocityWorldMetersPerSecond);

/// <summary>Initial achieved state, with world and body frames explicitly named.</summary>
public sealed record SpaceTrialInitialConditions(
    string WorldFrameId,
    string BodyFrameId,
    SpaceTrialVector3 PositionWorldMeters,
    SpaceTrialQuaternion OrientationBodyToWorld,
    SpaceTrialVector3 LinearVelocityWorldMetersPerSecond,
    SpaceTrialVector3 AngularVelocityWorldRadiansPerSecond);

/// <summary>
/// Revision-pinned, authored inputs for a bounded vessel space trial. This is a design-domain
/// profile, not a Physics solver or a claim that the referenced vessel is flight-ready.
/// </summary>
public sealed record VesselSpaceTrialProfile(
    Guid Id,
    int Revision,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int PropulsionModelRevision,
    SpaceTrialMassProperties MassProperties,
    SpaceTrialPropulsionProfile Propulsion,
    SpaceTrialAerodynamics Aerodynamics,
    SpaceTrialEnvironment Environment,
    SpaceTrialInitialConditions InitialConditions,
    double FixedTimeStepSeconds,
    int MaximumSteps);

public sealed record SpaceTrialProfileIssue(string Code, string Message);

public sealed record SpaceTrialProfileValidationResult(
    decimal SelectedMaximumThrustNewtons,
    IReadOnlyList<SpaceTrialProfileIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

/// <summary>Validates explicit trial assumptions against exact vessel and propulsion revisions.</summary>
public static class VesselSpaceTrialProfileValidator
{
    private const int MaximumPermittedSteps = 1_000_000;
    private const double UnitTolerance = 1e-6;

    public static SpaceTrialProfileValidationResult Validate(
        VesselSpaceTrialProfile profile,
        ShipDesign design,
        PropulsionModel propulsionModel)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(propulsionModel);

        var issues = new List<SpaceTrialProfileIssue>();
        void Add(string code, string message) => issues.Add(new(code, message));

        if (profile.Id == Guid.Empty)
            Add("trial.identity.empty", "A stable trial-profile identity is required.");
        if (profile.Revision <= 0)
            Add("trial.revision.invalid", "The trial-profile revision must be positive.");
        if (profile.VesselDesignId != design.Id)
            Add("trial.design.identity.mismatch", "The profile must pin the supplied vessel design identity.");
        if (profile.VesselDesignRevision != design.Revision)
            Add("trial.design.revision.mismatch", "The profile must pin the supplied vessel design revision.");
        if (profile.PropulsionModelRevision != propulsionModel.Revision)
            Add("trial.propulsion.revision.mismatch", "The profile must pin the supplied propulsion-model revision.");

        var designAnalysis = ShipDesignAnalyzer.Analyze(design);
        foreach (var issue in designAnalysis.Issues)
            Add("design." + issue.Code, issue.Message);

        var propulsionAnalysis = PropulsionModelAnalyzer.Analyze(propulsionModel, design);
        foreach (var issue in propulsionAnalysis.Issues)
            Add("propulsion." + issue.Code, issue.Message);

        ValidateMassProperties(profile.MassProperties, Add);
        ValidatePropulsion(profile.Propulsion, propulsionModel, Add, out var selectedThrust);
        ValidateAerodynamics(profile.Aerodynamics, Add);
        ValidateEnvironment(profile.Environment, Add);
        ValidateInitialConditions(profile.InitialConditions, Add);

        if (profile.Environment is not null && profile.InitialConditions is not null)
        {
            if (!StringComparer.Ordinal.Equals(
                    profile.Environment.WorldFrameId, profile.InitialConditions.WorldFrameId))
            {
                Add("trial.frame.world.mismatch",
                    "The environment and initial conditions must use the same world-frame identity.");
            }
        }

        if (profile.Propulsion is not null && profile.InitialConditions is not null &&
            !StringComparer.Ordinal.Equals(
                profile.Propulsion.ThrustAxisFrameId, profile.InitialConditions.BodyFrameId))
        {
            Add("trial.frame.body.mismatch",
                "The propulsion thrust axis must use the initial state's declared body frame.");
        }

        if (!double.IsFinite(profile.FixedTimeStepSeconds) || profile.FixedTimeStepSeconds <= 0d)
            Add("trial.timestep.invalid", "The fixed timestep must be finite and positive.");
        if (profile.MaximumSteps <= 0 || profile.MaximumSteps > MaximumPermittedSteps)
            Add("trial.step-limit.invalid",
                $"The maximum step count must be between 1 and {MaximumPermittedSteps}.");

        return new SpaceTrialProfileValidationResult(selectedThrust, issues);
    }

    private static void ValidateMassProperties(
        SpaceTrialMassProperties? mass,
        Action<string, string> add)
    {
        if (mass is null)
        {
            add("trial.mass.missing", "Explicit trial mass properties are required.");
            return;
        }

        if (!double.IsFinite(mass.TotalMassKilograms) || mass.TotalMassKilograms <= 0d)
            add("trial.mass.total.invalid", "Total trial mass must be finite and positive.");
        if (!mass.CenterOfMassBodyMeters.IsFinite)
            add("trial.mass.center.invalid", "The body-frame centre of mass must be finite.");
        if (!mass.PrincipalInertiaKilogramSquareMeters.IsFinite ||
            mass.PrincipalInertiaKilogramSquareMeters.X <= 0d ||
            mass.PrincipalInertiaKilogramSquareMeters.Y <= 0d ||
            mass.PrincipalInertiaKilogramSquareMeters.Z <= 0d)
        {
            add("trial.mass.inertia.invalid",
                "All three principal moments of inertia must be finite and positive.");
        }
        if (string.IsNullOrWhiteSpace(mass.MassComposition))
            add("trial.mass.composition.missing",
                "The trial mass composition must state what the total mass includes.");
        if (string.IsNullOrWhiteSpace(mass.EvidenceReference))
            add("trial.mass.evidence.missing",
                "An evidence reference for the trial mass properties is required.");
    }

    private static void ValidatePropulsion(
        SpaceTrialPropulsionProfile? profile,
        PropulsionModel propulsionModel,
        Action<string, string> add,
        out decimal selectedThrust)
    {
        selectedThrust = 0m;
        if (profile is null)
        {
            add("trial.propulsion.missing", "An explicit propulsion aggregation profile is required.");
            return;
        }

        if (!Enum.IsDefined(profile.AggregationMode) ||
            profile.AggregationMode != SpaceTrialPropulsionAggregationMode.SelectedUnitsAlignedOnFixedAxis)
        {
            add("trial.propulsion.aggregation.unsupported",
                "Only explicitly selected units aligned on one fixed body axis are supported.");
        }
        if (!profile.UnitThrustAxisBody.IsUnit(UnitTolerance))
            add("trial.propulsion.axis.invalid",
                "The body-local thrust axis must be a finite unit vector.");
        if (string.IsNullOrWhiteSpace(profile.ThrustAxisFrameId))
            add("trial.propulsion.axis.frame.missing", "The thrust-axis body frame is required.");
        if (string.IsNullOrWhiteSpace(profile.AlignmentAssumptionReference))
            add("trial.propulsion.alignment.evidence.missing",
                "The fixed-axis alignment assumption requires an evidence reference.");

        if (profile.IncludedUnitIds is null || profile.IncludedUnitIds.Count == 0)
        {
            add("trial.propulsion.units.missing",
                "At least one propulsion unit must be explicitly selected.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unitId in profile.IncludedUnitIds)
        {
            if (string.IsNullOrWhiteSpace(unitId))
            {
                add("trial.propulsion.unit.identity.invalid",
                    "Selected propulsion unit identifiers cannot be empty.");
                continue;
            }
            if (!seen.Add(unitId))
            {
                add("trial.propulsion.unit.duplicate",
                    $"Propulsion unit '{unitId}' is selected more than once.");
                continue;
            }

            var matches = propulsionModel.Units
                .Where(unit => StringComparer.Ordinal.Equals(unit.Id, unitId))
                .ToArray();
            if (matches.Length != 1)
            {
                add("trial.propulsion.unit.unresolved",
                    $"Selected propulsion unit '{unitId}' must resolve exactly once.");
                continue;
            }

            if (matches[0].ThrustNewtons <= 0m)
            {
                add("trial.propulsion.unit.no-thrust",
                    $"Selected propulsion unit '{unitId}' must declare positive thrust.");
                continue;
            }

            selectedThrust += matches[0].ThrustNewtons;
        }

        if (selectedThrust <= 0m)
            add("trial.propulsion.thrust.zero",
                "The selected propulsion units must provide positive declared nameplate thrust.");
    }

    private static void ValidateAerodynamics(
        SpaceTrialAerodynamics? aerodynamics,
        Action<string, string> add)
    {
        if (aerodynamics is null)
        {
            add("trial.aerodynamics.missing", "Explicit aerodynamic inputs are required.");
            return;
        }

        if (!double.IsFinite(aerodynamics.DragCoefficient) || aerodynamics.DragCoefficient < 0d)
            add("trial.aerodynamics.drag.invalid",
                "The drag coefficient must be finite and non-negative.");
        if (!double.IsFinite(aerodynamics.ReferenceAreaSquareMeters) ||
            aerodynamics.ReferenceAreaSquareMeters <= 0d)
        {
            add("trial.aerodynamics.area.invalid",
                "The aerodynamic reference area must be finite and positive.");
        }
    }

    private static void ValidateEnvironment(
        SpaceTrialEnvironment? environment,
        Action<string, string> add)
    {
        if (environment is null)
        {
            add("trial.environment.missing", "Explicit environment boundary conditions are required.");
            return;
        }

        if (string.IsNullOrWhiteSpace(environment.WorldFrameId))
            add("trial.environment.frame.missing", "The environment world-frame identity is required.");
        if (!double.IsFinite(environment.AtmosphericDensityKilogramsPerCubicMeter) ||
            environment.AtmosphericDensityKilogramsPerCubicMeter < 0d)
        {
            add("trial.environment.density.invalid",
                "Atmospheric density must be finite and non-negative; vacuum must be declared as zero.");
        }
        if (!environment.WindVelocityWorldMetersPerSecond.IsFinite)
            add("trial.environment.wind.invalid", "World-frame wind velocity must be finite.");

        var gravity = environment.Gravity;
        if (gravity is null)
        {
            add("trial.gravity.missing", "An explicit gravity mode is required.");
            return;
        }

        if (!Enum.IsDefined(gravity.Mode))
        {
            add("trial.gravity.mode.invalid", "The gravity mode is not recognized.");
            return;
        }

        if (!gravity.UniformAccelerationWorldMetersPerSecondSquared.IsFinite)
            add("trial.gravity.acceleration.invalid", "Uniform gravity acceleration must be finite.");

        switch (gravity.Mode)
        {
            case SpaceTrialGravityMode.ZeroGravity:
                if (gravity.UniformAccelerationWorldMetersPerSecondSquared != SpaceTrialVector3.Zero ||
                    gravity.PointMassSources is { Count: > 0 })
                {
                    add("trial.gravity.zero.conflict",
                        "Zero-gravity mode cannot also declare acceleration or point-mass sources.");
                }
                break;

            case SpaceTrialGravityMode.UniformAcceleration:
                if (gravity.PointMassSources is { Count: > 0 })
                    add("trial.gravity.uniform.conflict",
                        "Uniform-acceleration mode cannot also declare point-mass sources.");
                break;

            case SpaceTrialGravityMode.PointMassSources:
                if (gravity.UniformAccelerationWorldMetersPerSecondSquared != SpaceTrialVector3.Zero)
                    add("trial.gravity.point-mass.conflict",
                        "Point-mass mode cannot also declare a uniform acceleration.");
                ValidateGravitySources(gravity, add);
                break;
        }
    }

    private static void ValidateGravitySources(
        SpaceTrialGravityProfile gravity,
        Action<string, string> add)
    {
        if (gravity.PointMassSources is null || gravity.PointMassSources.Count == 0)
        {
            add("trial.gravity.sources.missing",
                "Point-mass gravity requires at least one explicit source.");
            return;
        }

        if (!double.IsFinite(gravity.GravitationalConstantCubicMetersPerKilogramSecondSquared) ||
            gravity.GravitationalConstantCubicMetersPerKilogramSecondSquared <= 0d)
        {
            add("trial.gravity.constant.invalid",
                "The gravitational constant must be finite and positive.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in gravity.PointMassSources)
        {
            if (source is null || string.IsNullOrWhiteSpace(source.BodyId))
            {
                add("trial.gravity.source.identity.invalid",
                    "Every point-mass source requires a stable body identity.");
                continue;
            }
            if (!seen.Add(source.BodyId))
                add("trial.gravity.source.duplicate",
                    $"Point-mass source '{source.BodyId}' is declared more than once.");
            if (!double.IsFinite(source.MassKilograms) || source.MassKilograms <= 0d)
                add("trial.gravity.source.mass.invalid",
                    $"Point-mass source '{source.BodyId}' must have finite positive mass.");
            if (!source.PositionWorldMeters.IsFinite)
                add("trial.gravity.source.position.invalid",
                    $"Point-mass source '{source.BodyId}' must have a finite world position.");
        }
    }

    private static void ValidateInitialConditions(
        SpaceTrialInitialConditions? initial,
        Action<string, string> add)
    {
        if (initial is null)
        {
            add("trial.initial-state.missing", "Explicit initial rigid-body conditions are required.");
            return;
        }

        if (string.IsNullOrWhiteSpace(initial.WorldFrameId))
            add("trial.initial-state.world-frame.missing", "The initial world-frame identity is required.");
        if (string.IsNullOrWhiteSpace(initial.BodyFrameId))
            add("trial.initial-state.body-frame.missing", "The initial body-frame identity is required.");
        if (!initial.PositionWorldMeters.IsFinite)
            add("trial.initial-state.position.invalid", "Initial world position must be finite.");
        if (!initial.OrientationBodyToWorld.IsUnit(UnitTolerance))
            add("trial.initial-state.orientation.invalid",
                "Initial body-to-world orientation must be a finite unit quaternion.");
        if (!initial.LinearVelocityWorldMetersPerSecond.IsFinite)
            add("trial.initial-state.linear-velocity.invalid", "Initial linear velocity must be finite.");
        if (!initial.AngularVelocityWorldRadiansPerSecond.IsFinite)
            add("trial.initial-state.angular-velocity.invalid", "Initial angular velocity must be finite.");
    }
}
