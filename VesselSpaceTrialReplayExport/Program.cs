using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Operations;
using SingularityShipBuilder.Core.Serialization;

var outputPath = args.Length > 0 ? args[0] : "artifacts/vessel-space-trial-replay.json";
var design = new ShipDesign(
    Guid.Parse("d1f3c2a0-4e18-4f5d-9a01-000000000001"),
    "Fighter Mk.0 — illustrative visual blockout",
    1,
    [
        new InstalledComponent("hull", new ComponentDefinition(
            "fighter-hull-placeholder",
            "Fighter hull placeholder",
            ComponentCategory.Structure,
            4_000m))
    ]);
var propulsion = PropulsionModel.Create(design.Id, design.Revision,
[
    new PropulsionUnit("main-left", "Main left engine", PropulsionTechnology.ChemicalRocket,
        250m, 10_000m, 0m, 0.5m, "fixture-propellant"),
    new PropulsionUnit("main-right", "Main right engine", PropulsionTechnology.ChemicalRocket,
        250m, 10_000m, 0m, 0.5m, "fixture-propellant")
]);
var profile = new VesselSpaceTrialProfile(
    Guid.Parse("d1f3c2a0-4e18-4f5d-9a01-000000000002"),
    1,
    design.Id,
    design.Revision,
    propulsion.Revision,
    new SpaceTrialMassProperties(
        5_000d,
        SpaceTrialVector3.Zero,
        new SpaceTrialVector3(2_000d, 5_000d, 5_000d),
        "Illustrative software fixture only; not an engineered vehicle mass breakdown.",
        "fixture:fighter-mk0:mass-properties:v1"),
    new SpaceTrialPropulsionProfile(
        SpaceTrialPropulsionAggregationMode.SelectedUnitsAlignedOnFixedAxis,
        ["main-left", "main-right"],
        new SpaceTrialVector3(1d, 0d, 0d),
        "fighter.body",
        "fixture:fighter-mk0:aligned-thrust-axis:v1"),
    new SpaceTrialAerodynamics(0.2d, 12d),
    new SpaceTrialEnvironment(
        "fighter-trial.world",
        new SpaceTrialGravityProfile(
            SpaceTrialGravityMode.ZeroGravity,
            SpaceTrialVector3.Zero,
            [],
            6.67430e-11),
        0d,
        SpaceTrialVector3.Zero),
    new SpaceTrialInitialConditions(
        "fighter-trial.world",
        "fighter.body",
        SpaceTrialVector3.Zero,
        SpaceTrialQuaternion.Identity,
        SpaceTrialVector3.Zero,
        SpaceTrialVector3.Zero),
    0.02d,
    250);
var execution = VesselSpaceTrialRunner.Run(
    profile,
    design,
    propulsion,
    Guid.Parse("d1f3c2a0-4e18-4f5d-9a01-000000000003"),
    throttle: 1d);
if (!execution.IsSuccess)
{
    foreach (var issue in execution.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var json = VesselSpaceTrialReplaySerializer.Serialize(profile, design, propulsion, execution.Run!);
var fullPath = Path.GetFullPath(outputPath);
Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
File.WriteAllText(fullPath, json);
Console.WriteLine($"Generated {VesselSpaceTrialReplaySerializer.Schema}");
Console.WriteLine($"Physics source: {execution.Run!.PhysicsSourceRevision}");
Console.WriteLine($"Steps: {execution.Run.Steps.Count}");
Console.WriteLine($"Achieved velocity (m/s): {execution.Run.AchievedState.BodyOriginLinearVelocityWorldMetersPerSecond}");
Console.WriteLine($"Output: {fullPath}");
return 0;
