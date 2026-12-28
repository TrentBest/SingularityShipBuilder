using System.Text.Json;
using System.Text.Json.Serialization;
using SingularityShipBuilder.Core.Domain;

namespace SingularityShipBuilder.Core.Serialization;

/// <summary>
/// Versioned, neutral presentation handoff for a completed ShipBuilder space trial.
/// Component records carry identity only; they do not imply that geometry was authored.
/// </summary>
public sealed record VesselSpaceTrialReplayDocument(
    string Schema,
    VesselSpaceTrialReplaySourcePins SourcePins,
    VesselSpaceTrialReplayVessel Vessel,
    VesselSpaceTrialReplayPropulsion Propulsion,
    VesselSpaceTrialReplayEnvironment Environment,
    Guid RunId,
    double Throttle,
    double FixedTimeStepSeconds,
    Operations.VesselSpaceTrialState InitialState,
    Operations.VesselSpaceTrialState AchievedState,
    IReadOnlyList<Operations.VesselSpaceTrialStep> Steps);

public sealed record VesselSpaceTrialReplaySourcePins(
    Guid TrialProfileId,
    int TrialProfileRevision,
    Guid VesselDesignId,
    int VesselDesignRevision,
    int PropulsionModelRevision,
    string PhysicsSourceRevision);

public sealed record VesselSpaceTrialReplayVessel(
    string Name,
    Guid Id,
    int Revision,
    IReadOnlyList<VesselSpaceTrialComponentIdentity> Components);

/// <summary>Stable design identity without an implied spatial placement or rendered shape.</summary>
public sealed record VesselSpaceTrialComponentIdentity(
    string SlotId,
    string DefinitionId,
    string Name,
    ComponentCategory Category,
    decimal Quantity,
    string GeometryStatus);

public sealed record VesselSpaceTrialReplayPropulsion(
    int Revision,
    IReadOnlyList<string> IncludedUnitIds,
    Operations.SpaceTrialVector3 ThrustAxisBody,
    string ThrustAxisFrameId,
    decimal SelectedMaximumThrustNewtons);

public sealed record VesselSpaceTrialReplayEnvironment(
    string WorldFrameId,
    Operations.SpaceTrialGravityMode GravityMode,
    Operations.SpaceTrialVector3 UniformAccelerationWorldMetersPerSecondSquared,
    IReadOnlyList<VesselSpaceTrialReplayGravitySource> PointMassSources,
    double GravitationalConstantCubicMetersPerKilogramSecondSquared,
    double AtmosphericDensityKilogramsPerCubicMeter,
    Operations.SpaceTrialVector3 WindVelocityWorldMetersPerSecond);

public sealed record VesselSpaceTrialReplayGravitySource(
    string BodyId,
    double MassKilograms,
    Operations.SpaceTrialVector3 PositionWorldMeters);

/// <summary>
/// Creates a versioned JSON handoff from one validated profile, exact design/propulsion
/// revisions, and the immutable run produced by VesselSpaceTrialRunner.
/// </summary>
public static class VesselSpaceTrialReplaySerializer
{
    public const string Schema = "singularity.shipbuilder.space-trial-replay.v1";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    /// <summary>Builds the neutral replay document and rejects mismatched or stale source pins.</summary>
    public static VesselSpaceTrialReplayDocument CreateDocument(
        Operations.VesselSpaceTrialProfile profile,
        ShipDesign design,
        PropulsionModel propulsionModel,
        Operations.VesselSpaceTrialRun run)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(propulsionModel);
        ArgumentNullException.ThrowIfNull(run);

        var validation = Operations.VesselSpaceTrialProfileValidator.Validate(profile, design, propulsionModel);
        if (!validation.IsValid)
            throw new ArgumentException("A valid, revision-matched trial profile is required.", nameof(profile));

        if (run.RunId == Guid.Empty ||
            run.TrialProfileId != profile.Id ||
            run.TrialProfileRevision != profile.Revision ||
            run.VesselDesignId != design.Id ||
            run.VesselDesignRevision != design.Revision ||
            run.PropulsionModelRevision != propulsionModel.Revision ||
            !StringComparer.Ordinal.Equals(run.PhysicsSourceRevision, Operations.VesselSpaceTrialRunner.PhysicsSourceRevision) ||
            run.Steps.Count != profile.MaximumSteps ||
            !double.IsFinite(run.Throttle) || run.Throttle is < 0d or > 1d ||
            run.FixedTimeStepSeconds != profile.FixedTimeStepSeconds)
        {
            throw new ArgumentException("The run must match the exact profile, design, propulsion and Physics source pins.", nameof(run));
        }

        var components = design.Components.Select(component => new VesselSpaceTrialComponentIdentity(
            component.SlotId,
            component.Definition.Id,
            component.Definition.Name,
            component.Definition.Category,
            component.Quantity,
            "not-provided")).ToArray();

        var propulsion = profile.Propulsion!;
        var environment = profile.Environment!;
        var gravity = environment.Gravity!;

        return new VesselSpaceTrialReplayDocument(
            Schema,
            new VesselSpaceTrialReplaySourcePins(
                profile.Id,
                profile.Revision,
                design.Id,
                design.Revision,
                propulsionModel.Revision,
                run.PhysicsSourceRevision),
            new VesselSpaceTrialReplayVessel(design.Name, design.Id, design.Revision, Array.AsReadOnly(components)),
            new VesselSpaceTrialReplayPropulsion(
                propulsionModel.Revision,
                Array.AsReadOnly(propulsion.IncludedUnitIds.ToArray()),
                propulsion.UnitThrustAxisBody,
                propulsion.ThrustAxisFrameId,
                validation.SelectedMaximumThrustNewtons),
            new VesselSpaceTrialReplayEnvironment(
                environment.WorldFrameId,
                gravity.Mode,
                gravity.UniformAccelerationWorldMetersPerSecondSquared,
                Array.AsReadOnly((gravity.PointMassSources ?? []).Select(source =>
                    new VesselSpaceTrialReplayGravitySource(
                        source.BodyId,
                        source.MassKilograms,
                        source.PositionWorldMeters)).ToArray()),
                gravity.GravitationalConstantCubicMetersPerKilogramSecondSquared,
                environment.AtmosphericDensityKilogramsPerCubicMeter,
                environment.WindVelocityWorldMetersPerSecond),
            run.RunId,
            run.Throttle,
            run.FixedTimeStepSeconds,
            run.InitialState,
            run.AchievedState,
            Array.AsReadOnly(run.Steps.ToArray()));
    }

    /// <summary>Serializes a validated run to stable camel-case, indented JSON.</summary>
    public static string Serialize(
        Operations.VesselSpaceTrialProfile profile,
        ShipDesign design,
        PropulsionModel propulsionModel,
        Operations.VesselSpaceTrialRun run) =>
        JsonSerializer.Serialize(CreateDocument(profile, design, propulsionModel, run), JsonOptions);

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
