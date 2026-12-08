# StoryBuilder Experience Brief

**Working title:** The Orbital Shipyards — The Vessel Foundry

**Purpose:** Let visitors experience the act of designing and engineering a vessel, then see how those designs become operational participants in a larger world.

## Experience premise

The visitor arrives at a shipbuilding institution by shuttle. The first area is a working design concourse, not a static catalogue. Three reference vessels are present as inspectable design studies:

- a 20-foot coastal sailboat
- a 35-foot cruising sailboat
- an approximately 70-foot autonomous electric catamaran with a dual vertical sail concept and distributed compute rooms

The visitor can approach each vessel, inspect its design intent, and enter focused builder stations: hull, structure/materials, propulsion/energy, controls/autonomy, interiors/payload, manufacturing and operations. Every projection should be tied to an actual record or explicitly labelled as conceptual.

The catamaran study includes four proposed micro-data-centre rooms in former crew spaces, arranged forward/aft and port/starboard. The experience should turn this into an engineering investigation—mass distribution, centre of gravity, cooling, ventilation, fire protection, electrical distribution, moisture, vibration, service access and redundancy—not present it as already solved.

As the platform matures, the same concourse expands into aircraft, fighters, spacecraft, capital ships and fleet operations. Ships should eventually move through a physically simulated world and be commanded by a mix of human players and FSM-driven NPC officers/crew. This is an eventual direction, not current implementation.

## Visitor journey

1. Shuttle arrival and docking at the independent shipbuilding facility.
2. Walk the vessel gallery and select a reference design.
3. Enter the mission/intent builder and progressively choose a depth of specification.
4. Move through hull, structure, propulsion, energy, control and payload builder stations.
5. Inspect the design's current assumptions, derived properties, unresolved questions and evidence.
6. Compare the design against a specific shipyard's processes, inventory and work capacity.
7. Explore a test range or sea-trial environment once the corresponding physical models and operating loop exist.
8. Transition into fleet-scale experiences only when simulation and authority contracts are implemented.

## Narrative / implementation boundary

StoryBuilder owns fictional framing, world history, characters, factions, places and visitor-facing campaign. SingularityShipBuilder owns vessel design intent, engineering rules, subsystem definitions, shipyard model and construction lifecycle.

Physics owns physical solvers and material-property evidence. Renderer owns observer-aware representation. Visualize owns scene projections. GUI owns semantic interface trees. FSM_API/FSM_Execution own workflow execution at their boundaries.

The experience must distinguish:
- verified implementation behavior
- user-specified intent
- imported evidence
- assumptions and derived values
- simulated operational data
- authored fictional context
- future capability concepts

A cinematic may dramatize a warp drive, but the implementation must not claim warp travel is operational until a valid drive specification and capability rule exist.

## Visual direction

An enormous orbital industrial campus with a vessel gallery, open dry docks, fabrication halls, material stores, structural test rigs, propulsion test cells, a sea-trial projection and fleet command spaces. The visitor can walk around and through vessels as the authoring model gains sufficient geometry and interaction support.

Use the Workshop's Renderer/Visualize stack and semantic GUI contracts; do not build a Unity scene or substitute a static landing page for a working experience.

## Coordination contract

StoryBuilder coordinates narrative canon, continuity and the shared visitor journey. It does not implement vessel engineering or become a second source of design data. Ship Builder supplies source-linked domain records and evidence. Pages remain inactive until the owner explicitly activates public deployment.
