using System.Text.Json;
using System.Text.Json.Serialization;
using SingularityShipBuilder.Core.Arrangement;
using SingularityShipBuilder.Core.Domain;
using SingularityShipBuilder.Core.Runtime;
using TheSingularityWorkshop.Physics.Collision;
using TheSingularityWorkshop.Physics.Spatial;

const string coordinateSpace = "utility-tug.main-deck";
const string deckId = "main";
const decimal deckElevation = 0.5m;
const decimal clearHeight = 2.1m;
const decimal doorWidth = 0.9m;
const decimal doorHeight = 1.95m;

var outputPath = args.Length > 0 ? args[0] : "artifacts/utility-tug-interior-collision.json";
var designId = Guid.Parse("a0f7c0de-4b2a-4a10-8f31-000000000014");
var deck = new DeckDefinition(deckId, "Main deck", coordinateSpace, deckElevation)
{
    PhysicsFrame = new DeckPhysicsFrame(coordinateSpace, 0m, 0m,
        DeckPlanAxisDirection.PositiveX, DeckPlanAxisDirection.PositiveZ)
    {
        PlanUnitsToMetres = 1m
    },
    CollisionProfile = new DeckCollisionProfile(
        WallThicknessMeters: 0.08m,
        FloorSlabThicknessMeters: 0.12m,
        CeilingSlabThicknessMeters: 0.10m)
};

static CompartmentDefinition Room(
    string id, string name, CompartmentPurpose purpose,
    decimal left, decimal bottom, decimal right, decimal top) =>
    new(id, name, "main", purpose,
    [
        new("utility-tug.main-deck", left, bottom),
        new("utility-tug.main-deck", right, bottom),
        new("utility-tug.main-deck", right, top),
        new("utility-tug.main-deck", left, top)
    ], 2.1m);

var compartments = new[]
{
    Room("flight-deck", "Flight deck", CompartmentPurpose.Bridge, 0m, 0m, 3m, 3m),
    Room("operations", "Operations / prospecting", CompartmentPurpose.Other, 3m, 0m, 6m, 3m),
    Room("engineering", "Engineering", CompartmentPurpose.Machinery, 0m, 3m, 3m, 6m),
    Room("work-bay", "Industrial work bay", CompartmentPurpose.Workshop, 3m, 3m, 6m, 6m),
    Room("crew-support", "Crew support", CompartmentPurpose.Accommodation, 0m, 6m, 3m, 9m),
    Room("airlock", "Airlock / EVA staging", CompartmentPurpose.Utility, 3m, 6m, 6m, 9m)
};

static CompartmentOpening Door(
    string id, string name, decimal x, decimal y,
    string from, int fromEdge, string to, int toEdge) =>
    new(id, name, OpeningKind.Door, "utility-tug.main-deck",
        x, y, 0.5m, 0.9m, 1.95m, from, to)
    {
        FromBoundaryEdgeIndex = fromEdge,
        ToBoundaryEdgeIndex = toEdge
    };

var openings = new[]
{
    Door("flight-operations", "Flight deck to operations", 3m, 1.5m,
        "flight-deck", 1, "operations", 3),
    Door("flight-engineering", "Flight deck to engineering", 1.5m, 3m,
        "flight-deck", 2, "engineering", 0),
    Door("operations-work-bay", "Operations to work bay", 4.5m, 3m,
        "operations", 2, "work-bay", 0),
    Door("engineering-work-bay", "Engineering to work bay", 3m, 4.5m,
        "engineering", 1, "work-bay", 3),
    Door("engineering-crew", "Engineering to crew support", 1.5m, 6m,
        "engineering", 2, "crew-support", 0),
    Door("work-bay-airlock", "Work bay to airlock", 4.5m, 6m,
        "work-bay", 2, "airlock", 0),
    Door("crew-airlock", "Crew support to airlock", 3m, 7.5m,
        "crew-support", 1, "airlock", 3),
    new CompartmentOpening("airlock-exterior", "Exterior hatch", OpeningKind.Hatch,
        coordinateSpace, 6m, 7.5m, deckElevation, doorWidth, doorHeight,
        "airlock", null)
    {
        FromBoundaryEdgeIndex = 1
    }
};

static CrewStationDefinition Station(
    string id, string name, CrewStationRole role, string compartment,
    decimal x, decimal y) =>
    new(id, name, role, compartment,
        new ArrangementPoint("utility-tug.main-deck", x, y),
        1.1m, 0.9m);

var stations = new[]
{
    Station("pilot-helm", "Pilot helm", CrewStationRole.Pilot, "flight-deck", 1.5m, 1.5m),
    Station("survey-console", "Survey console", CrewStationRole.Operations, "operations", 4.5m, 1.5m),
    Station("power-control", "Power control", CrewStationRole.Engineering, "engineering", 1.5m, 4.5m),
    Station("cargo-controls", "Cargo handling", CrewStationRole.Cargo, "work-bay", 4.5m, 4.5m),
    Station("crew-stores", "Crew stores", CrewStationRole.Other, "crew-support", 1.5m, 7.5m),
    Station("eva-prep", "EVA preparation", CrewStationRole.Maintenance, "airlock", 4.5m, 7.5m)
};

var shipDesign = new ShipDesign(designId, "Utility tug", 1, Array.Empty<InstalledComponent>());
var arrangement = InteriorArrangement.Create(
    designId, 1, [deck], compartments, openings, stations);
var validation = InteriorArrangementValidator.Validate(arrangement);
if (!validation.IsValid)
{
    foreach (var issue in validation.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var walls = InteriorWallObstacleSnapshotBuilder.Build(arrangement, deckId);
var slabs = InteriorDeckSlabObstacleSnapshotBuilder.Build(arrangement, deckId);
if (!walls.IsSuccess || !slabs.IsSuccess)
{
    foreach (var issue in walls.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    foreach (var issue in slabs.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var composed = InteriorCollisionObstacleSnapshotComposer.Compose(walls.Snapshot!, slabs.Snapshot!);
if (!composed.IsSuccess)
{
    foreach (var issue in composed.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}

var snapshot = composed.Snapshot!;

// Evaluate the installed 120 V DC bus through the exact Physics ElectricalGrid implementation.
// The host owns the logical tick and immutable switch-state persistence.
var electricalModel = VesselElectricalSystemModel.Create(
    designId, 1, arrangement.Revision,
    "main-dc", 120m, 2.5m,
    [
        new VesselElectricalLoad("flight-controls", "Flight controls", "flight-deck",
            VesselElectricalLoadRole.FlightControls, 0.25m),
        new VesselElectricalLoad("survey-sensors", "Survey sensors", "operations",
            VesselElectricalLoadRole.Sensors, 0.4m),
        new VesselElectricalLoad("life-support", "Life support", "crew-support",
            VesselElectricalLoadRole.LifeSupport, 0.6m),
        new VesselElectricalLoad("engineering-pumps", "Engineering pumps", "engineering",
            VesselElectricalLoadRole.Engineering, 0.35m),
        new VesselElectricalLoad("cargo-handling", "Cargo handling", "work-bay",
            VesselElectricalLoadRole.CargoHandling, 1.2m, EnabledAtStartup: false),
        new VesselElectricalLoad("airlock-cycle", "Airlock cycle", "airlock",
            VesselElectricalLoadRole.Airlock, 0.9m, EnabledAtStartup: false)
    ]);
electricalModel = electricalModel with
{
    ThermalGenerator = new VesselThermalGeneratorProfile(
        "thermal-electric", 10m, 900m, 300m, 0.4m, 0.9m)
};
var electricalCreated = VesselElectricalRuntime.Create(electricalModel, shipDesign, arrangement);
if (!electricalCreated.IsSuccess)
{
    foreach (var issue in electricalCreated.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
// A host-owned lumped radiator state closes the generator's cold-side feedback loop.
// The same Physics radiator temperature is supplied to the next electrical observation.
var radiatorProfile = new VesselThermalRadiatorProfile(
    "main-radiator", designId, 1, arrangement.Revision,
    SurfaceTemperatureKelvin: 300d,
    SpaceTemperatureKelvin: 3d,
    SurfaceEmissivityFraction: 0.85d,
    ExchangeAreaSquareMeters: 10d);
var radiatorStateCreated = VesselThermalRadiatorStateRuntime.Create(
    radiatorProfile, shipDesign, arrangement,
    massKilograms: 100d,
    specificHeatCapacityJoulesPerKilogramKelvin: 900d);
if (!radiatorStateCreated.IsSuccess)
{
    foreach (var issue in radiatorStateCreated.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var radiatorState = radiatorStateCreated.State!;

var electricalStartup = VesselElectricalRuntime.Observe(
    electricalCreated.State!, electricalModel, shipDesign, arrangement,
    logicalTick: 0, timeStepSeconds: 1d,
    coldReservoirTemperatureKelvinOverride: radiatorState.Body.TemperatureKelvin);
if (!electricalStartup.IsSuccess)
{
    foreach (var issue in electricalStartup.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var radiatorObservation = VesselThermalRadiatorRuntime.Observe(
    radiatorProfile, electricalStartup.Observation!.ThermalConversion!,
    shipDesign, arrangement, logicalTick: 0, timeStepSeconds: 1d);
var radiatorStartupAdvance = VesselThermalRadiatorStateRuntime.Advance(
    radiatorState, radiatorProfile, electricalStartup.Observation.ThermalConversion!,
    shipDesign, arrangement, radiatorState.Revision, logicalTick: 0, timeStepSeconds: 1d);
if (!electricalStartup.IsSuccess || !radiatorObservation.IsSuccess ||
    !radiatorStartupAdvance.IsSuccess)
{
    foreach (var issue in electricalStartup.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    foreach (var issue in radiatorObservation.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    foreach (var issue in radiatorStartupAdvance.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    Console.Error.WriteLine("The initial Physics-backed generator/radiator energy exchange failed.");
    return 1;
}
radiatorState = radiatorStartupAdvance.State!;

var cargoEnabled = VesselElectricalRuntime.SetLoadEnabled(
    electricalCreated.State!, electricalModel, shipDesign, arrangement,
    electricalCreated.State!.Revision, "cargo-handling", true);
if (!cargoEnabled.IsSuccess)
{
    foreach (var issue in cargoEnabled.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var electricalOverload = VesselElectricalRuntime.Observe(
    cargoEnabled.State!, electricalModel, shipDesign, arrangement,
    logicalTick: 1, timeStepSeconds: 1d,
    coldReservoirTemperatureKelvinOverride: radiatorState.Body.TemperatureKelvin);
if (!electricalOverload.IsSuccess)
{
    foreach (var issue in electricalOverload.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var radiatorOverloadAdvance = VesselThermalRadiatorStateRuntime.Advance(
    radiatorState, radiatorProfile, electricalOverload.Observation!.ThermalConversion!,
    shipDesign, arrangement, radiatorState.Revision, logicalTick: 1, timeStepSeconds: 1d);
if (!electricalOverload.IsSuccess || !radiatorOverloadAdvance.IsSuccess)
{
    foreach (var issue in electricalOverload.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    foreach (var issue in radiatorOverloadAdvance.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
radiatorState = radiatorOverloadAdvance.State!;

var cargoIsolated = VesselElectricalRuntime.SetLoadEnabled(
    cargoEnabled.State!, electricalModel, shipDesign, arrangement,
    cargoEnabled.State!.Revision, "cargo-handling", false);
if (!cargoIsolated.IsSuccess)
{
    foreach (var issue in cargoIsolated.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var electricalRestored = VesselElectricalRuntime.Observe(
    cargoIsolated.State!, electricalModel, shipDesign, arrangement,
    logicalTick: 2, timeStepSeconds: 1d,
    coldReservoirTemperatureKelvinOverride: radiatorState.Body.TemperatureKelvin);
if (!electricalRestored.IsSuccess)
{
    foreach (var issue in electricalRestored.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    return 1;
}
var radiatorRestoredAdvance = VesselThermalRadiatorStateRuntime.Advance(
    radiatorState, radiatorProfile, electricalRestored.Observation!.ThermalConversion!,
    shipDesign, arrangement, radiatorState.Revision, logicalTick: 2, timeStepSeconds: 1d);
if (!electricalRestored.IsSuccess || !radiatorRestoredAdvance.IsSuccess ||
    electricalStartup.Observation!.IsOverloaded ||
    !electricalOverload.Observation!.IsOverloaded ||
    electricalRestored.Observation!.IsOverloaded)
{
    foreach (var issue in electricalRestored.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    foreach (var issue in radiatorRestoredAdvance.Issues)
        Console.Error.WriteLine($"{issue.Code}: {issue.Message}");
    Console.Error.WriteLine("The Physics-backed electrical/radiator fixture did not produce its expected startup/overload/isolation states.");
    return 1;
}
radiatorState = radiatorRestoredAdvance.State!;

// Execute two bounded visitor queries against the exact Physics-backed obstacle snapshot.
// The visitor is a test proxy, not a persistent player or character controller.
var visitorBounds = new AxisAlignedBounds(1.25d, 0.6d, 1.25d, 1.75d, 2.3d, 1.75d);
var doorwayMovement = InteriorVisitorCollisionAdapter.Resolve(
    snapshot, arrangement.VesselDesignId, arrangement.VesselDesignRevision,
    arrangement.Revision, deckId, "crew-visitor", 1,
    visitorBounds, new Vector3d(3d, 0d, 0d));
var hullApproachBounds = new AxisAlignedBounds(1.25d, 0.6d, 0.25d, 1.75d, 2.3d, 0.75d);
var hullCollision = InteriorVisitorCollisionAdapter.Resolve(
    snapshot, arrangement.VesselDesignId, arrangement.VesselDesignRevision,
    arrangement.Revision, deckId, "crew-visitor", 2,
    hullApproachBounds, new Vector3d(-3d, 0d, 0d));
if (!doorwayMovement.IsSuccess || !hullCollision.IsSuccess ||
    doorwayMovement.Observation!.PhysicsResponse.Status != SweptAabbTangentialSlideStatus.Completed ||
    hullCollision.Observation!.PhysicsResponse.Status != SweptAabbTangentialSlideStatus.StoppedAtImpact)
{
    Console.Error.WriteLine("The Physics-backed visitor doorway/hull collision fixture did not produce its expected bounded outcomes.");
    return 1;
}

var payload = new
{
    schema = "singularity-shipbuilder.utility-tug-interior-collision.v1",
    fixtureKind = "synthetic-authored-arrangement",
    isSyntheticFixture = true,
    physicalRuntimeExecuted = false,
    physicsVisitorCollisionExecuted = true,
    physicsElectricalGridExecuted = true,
    physicsThermalRadiationExecuted = true,
    characterControllerIncluded = false,
    vesselDesign = new
    {
        id = arrangement.VesselDesignId,
        revision = arrangement.VesselDesignRevision
    },
    arrangement = new
    {
        revision = arrangement.Revision,
        coordinateSpace,
        deck = new
        {
            id = deck.Id,
            elevationMetres = deck.ElevationMeters,
            physicsFrame = deck.PhysicsFrame,
            collisionProfile = deck.CollisionProfile
        },
        compartments = compartments.Select(compartment => new
        {
            compartment.Id,
            compartment.Name,
            compartment.Purpose,
            compartment.ClearHeightMeters,
            floorBoundary = compartment.FloorBoundary
        }),
        openings,
        stations
    },
    electricalSystem = new
    {
        schema = "singularity-shipbuilder.vessel-electrical-runtime.v1",
        physicsSourceRevision = VesselElectricalRuntime.PhysicsSourceRevision,
        modelRevision = electricalModel.Revision,
        stateRevision = new
        {
            startup = electricalStartup.Observation!.StateRevision,
            cargoHandlingEnabled = electricalOverload.Observation!.StateRevision,
            cargoHandlingIsolated = electricalRestored.Observation!.StateRevision
        },
        bus = new
        {
            id = electricalModel.BusId,
            nominalVoltageVolts = electricalStartup.Observation.BusVoltageVolts,
            nameplateGenerationCapacityWatts = electricalStartup.Observation.NameplateGenerationCapacityWatts,
            availableGenerationCapacityWatts = electricalStartup.Observation.GenerationCapacityWatts,
            thermalGeneratorId = electricalStartup.Observation.ThermalGeneratorId,
            timeStepSeconds = electricalStartup.Observation.TimeStepSeconds,
            thermalConversion = electricalStartup.Observation.ThermalConversion
        },
        startup = new
        {
            logicalTick = electricalStartup.Observation.LogicalTick,
            demandWatts = electricalStartup.Observation.DemandWatts,
            totalCurrentAmperes = electricalStartup.Observation.TotalCurrentAmperes,
            remainingCapacityWatts = electricalStartup.Observation.RemainingCapacityWatts,
            isOverloaded = electricalStartup.Observation.IsOverloaded,
            loads = electricalStartup.Observation.Loads
        },
        cargoHandlingEnabled = new
        {
            logicalTick = electricalOverload.Observation!.LogicalTick,
            demandWatts = electricalOverload.Observation.DemandWatts,
            remainingCapacityWatts = electricalOverload.Observation.RemainingCapacityWatts,
            isOverloaded = electricalOverload.Observation.IsOverloaded,
            loads = electricalOverload.Observation.Loads
        },
        cargoHandlingIsolated = new
        {
            logicalTick = electricalRestored.Observation!.LogicalTick,
            demandWatts = electricalRestored.Observation.DemandWatts,
            remainingCapacityWatts = electricalRestored.Observation.RemainingCapacityWatts,
            isOverloaded = electricalRestored.Observation.IsOverloaded,
            loads = electricalRestored.Observation.Loads
        }
    },
    thermalRadiator = new
    {
        physicsSourceRevision = VesselThermalRadiatorStateRuntime.PhysicsSourceRevision,
        radiatorId = radiatorProfile.Id,
        massKilograms = radiatorState.Body.MassKilograms,
        specificHeatCapacityJoulesPerKilogramKelvin = radiatorState.Body.SpecificHeatCapacityJoulesPerKilogramKelvin,
        spaceReferenceTemperatureKelvin = radiatorProfile.SpaceTemperatureKelvin,
        surfaceEmissivityFraction = radiatorProfile.SurfaceEmissivityFraction,
        exchangeAreaSquareMeters = radiatorProfile.ExchangeAreaSquareMeters,
        initialCapacityCheck = new
        {
            logicalTick = radiatorObservation.Observation!.LogicalTick,
            initialSurfaceTemperatureKelvin = radiatorObservation.Observation.PhysicsExchange.FirstTemperatureKelvin,
            generatorRejectedHeatWatts = radiatorObservation.Observation.GeneratorRejectedHeatWatts,
            availableHeatRejectionWatts = radiatorObservation.Observation.AvailableHeatRejectionWatts,
            unrejectedHeatWatts = radiatorObservation.Observation.UnrejectedHeatWatts,
            isHeatRejectionSufficient = radiatorObservation.Observation.IsHeatRejectionSufficient
        },
        startupTick = new
        {
            coldReservoirTemperatureKelvinUsed = electricalStartup.Observation!.ColdReservoirTemperatureKelvinUsed,
            initialTemperatureKelvin = radiatorStartupAdvance.Observation!.InitialTemperatureKelvin,
            finalTemperatureKelvin = radiatorStartupAdvance.Observation.FinalTemperatureKelvin,
            rejectedHeatJoules = radiatorStartupAdvance.Observation.GeneratorRejectedHeatJoules,
            radiatedEnergyJoules = radiatorStartupAdvance.Observation.NetRadiatedEnergyJoules,
            netEnergyJoules = radiatorStartupAdvance.Observation.NetEnergyIntoRadiatorJoules,
            stateRevision = radiatorStartupAdvance.State!.Revision
        },
        cargoHandlingTick = new
        {
            coldReservoirTemperatureKelvinUsed = electricalOverload.Observation!.ColdReservoirTemperatureKelvinUsed,
            initialTemperatureKelvin = radiatorOverloadAdvance.Observation!.InitialTemperatureKelvin,
            finalTemperatureKelvin = radiatorOverloadAdvance.Observation.FinalTemperatureKelvin,
            rejectedHeatJoules = radiatorOverloadAdvance.Observation.GeneratorRejectedHeatJoules,
            radiatedEnergyJoules = radiatorOverloadAdvance.Observation.NetRadiatedEnergyJoules,
            netEnergyJoules = radiatorOverloadAdvance.Observation.NetEnergyIntoRadiatorJoules,
            stateRevision = radiatorOverloadAdvance.State!.Revision
        },
        cargoIsolatedTick = new
        {
            coldReservoirTemperatureKelvinUsed = electricalRestored.Observation!.ColdReservoirTemperatureKelvinUsed,
            initialTemperatureKelvin = radiatorRestoredAdvance.Observation!.InitialTemperatureKelvin,
            finalTemperatureKelvin = radiatorRestoredAdvance.Observation.FinalTemperatureKelvin,
            rejectedHeatJoules = radiatorRestoredAdvance.Observation.GeneratorRejectedHeatJoules,
            radiatedEnergyJoules = radiatorRestoredAdvance.Observation.NetRadiatedEnergyJoules,
            netEnergyJoules = radiatorRestoredAdvance.Observation.NetEnergyIntoRadiatorJoules,
            stateRevision = radiatorRestoredAdvance.State!.Revision
        }
    },
    visitorCollisionProof = new
    {
        physicsSourceRevision = "d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120",
        visitorProxy = new
        {
            identity = "crew-visitor",
            widthMetres = 0.5d,
            heightMetres = 1.7d,
            depthMetres = 0.5d,
            bottomClearanceAboveDeckMetres = 0.1d
        },
        doorwayTraversal = new
        {
            status = doorwayMovement.Observation!.PhysicsResponse.Status.ToString(),
            isSupported = doorwayMovement.Observation.PhysicsResponse.IsSupported,
            logicalTick = doorwayMovement.Observation.LogicalTick,
            requestedDisplacement = doorwayMovement.Observation.PhysicsResponse.RequestedDisplacement,
            achievedDisplacement = doorwayMovement.Observation.PhysicsResponse.AchievedDisplacement,
            proposedBounds = doorwayMovement.Observation.ProposedBounds
        },
        unopenedHullBoundary = new
        {
            status = hullCollision.Observation!.PhysicsResponse.Status.ToString(),
            isSupported = hullCollision.Observation.PhysicsResponse.IsSupported,
            logicalTick = hullCollision.Observation.LogicalTick,
            requestedDisplacement = hullCollision.Observation.PhysicsResponse.RequestedDisplacement,
            achievedDisplacement = hullCollision.Observation.PhysicsResponse.AchievedDisplacement,
            proposedBounds = hullCollision.Observation.ProposedBounds
        }
    },
    obstacleSnapshot = new
    {
        snapshot.VesselDesignId,
        snapshot.VesselDesignRevision,
        snapshot.ArrangementRevision,
        snapshot.DeckId,
        snapshot.WallObstacleCount,
        snapshot.SlabObstacleCount,
        obstacleCount = snapshot.Obstacles.Count,
        obstacles = snapshot.Obstacles
            .OrderBy(obstacle => obstacle.ObstacleId, StringComparer.Ordinal)
            .Select(obstacle => new
            {
                obstacle.ObstacleId,
                bounds = new
                {
                    min = new
                    {
                        x = obstacle.Bounds.Min.X,
                        y = obstacle.Bounds.Min.Y,
                        z = obstacle.Bounds.Min.Z
                    },
                    max = new
                    {
                        x = obstacle.Bounds.Max.X,
                        y = obstacle.Bounds.Max.Y,
                        z = obstacle.Bounds.Max.Z
                    }
                }
            })
    },
    limitations = new[]
    {
        "Synthetic authored geometry; not a measured or manufactured vessel.",
        "Static wall and compartment floor/ceiling AABBs only.",
        "The visitor proof executes two instantaneous Physics static-AABB movement responses; it is not a persistent actor simulation or character controller.",
        "No moving-vessel transform, actor-state commit, gravity, grounding, or zero-G maneuvering model.",
        "No vertical ladder/stair/lift penetrations or moving hatch leaves.",
        "The electrical proof is one ideal fixed-voltage DC bus with resistive-equivalent loads.",
        "The thermal generator uses a declared constant heat input and Physics Carnot-bounded conversion ledger per host interval; it is not a reactor, working-fluid, turbine, or dynamic generator model.",
        "The radiator is a single lumped uniform-temperature body with constant specific heat and ideal parallel-surface exchange against a blackbody space reference; no finite view factor, panel attitude/occlusion, coolant flow, gradients, phase changes, or detailed thermal plant is modeled.",
        "No batteries, generator transients, voltage sag, breakers, protection, load shedding, or heat-sink coupling.",
        "No life-support process, pressure, thermal, structural, or habitability simulation."
    }
};

var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never
});
var fullPath = Path.GetFullPath(outputPath);
Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
File.WriteAllText(fullPath, json + Environment.NewLine);
Console.WriteLine($"Generated {payload.schema}");
Console.WriteLine($"Compartments: {compartments.Length}; openings: {openings.Length}; stations: {stations.Length}");
Console.WriteLine($"Wall obstacles: {snapshot.WallObstacleCount}; slab obstacles: {snapshot.SlabObstacleCount}");
Console.WriteLine($"Combined static obstacles: {snapshot.Obstacles.Count}");
Console.WriteLine($"Physics visitor doorway traversal: {doorwayMovement.Observation!.PhysicsResponse.Status}");
Console.WriteLine($"Physics visitor hull-boundary response: {hullCollision.Observation!.PhysicsResponse.Status}");
Console.WriteLine($"DC bus startup demand: {electricalStartup.Observation!.DemandWatts:F0} W");
Console.WriteLine($"Cargo handling enabled: {electricalOverload.Observation!.DemandWatts:F0} W; overloaded={electricalOverload.Observation.IsOverloaded}");
Console.WriteLine($"Cargo handling isolated: {electricalRestored.Observation!.DemandWatts:F0} W; overloaded={electricalRestored.Observation.IsOverloaded}");
Console.WriteLine($"Radiator temperature: {radiatorStartupAdvance.Observation!.InitialTemperatureKelvin:F2} K -> {radiatorRestoredAdvance.Observation!.FinalTemperatureKelvin:F2} K across three host ticks");
Console.WriteLine($"Radiator feedback cold-side: {electricalStartup.Observation!.ColdReservoirTemperatureKelvinUsed:F2} K -> {electricalRestored.Observation!.ColdReservoirTemperatureKelvinUsed:F2} K");
Console.WriteLine($"Output: {fullPath}");
return 0;
