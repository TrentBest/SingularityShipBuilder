# StoryBuilder Experience Brief

**Working title:** The Orbital Shipyards

**Purpose:** Present shipbuilding as an operational civilization-scale system, not a static parts catalog.

## Experience premise

The visitor arrives by shuttle at an orbital shipyard independent of the nearby station. The yard is alive: gantries move, fabrication bays operate, resource containers arrive, incomplete hulls occupy dry docks, and completed vessels depart under their own power.

The visitor's first task is to inspect a ship design and understand why its installed components grant particular capabilities. A drive is not merely a visual upgrade; its engineering specification changes the vessel's operating envelope. The visitor can then inspect a production plan and see which materials, manufacturing processes, and work capacity are available or missing.

## Narrative / implementation boundary

StoryBuilder owns the fictional framing, world history, characters, factions, and visitor-facing campaign. SingularityShipBuilder owns the actual ship design, engineering rules, shipyard model, and construction lifecycle.

The experience must distinguish:
- verified implementation behavior
- simulated operational data
- authored fictional context
- future capability concepts

A cinematic may dramatize a warp drive, but the implementation must not claim warp travel is operational until a valid drive specification and capability rule exist.

## Proposed visitor flow

1. Shuttle approach and docking at the independent orbital yard.
2. Shipyard overview: station, yard, docks, cranes, fabrication and logistics.
3. Inspect a vessel from keel to installed systems.
4. Change a component and observe derived mass, power, thrust, and capabilities.
5. Submit the design to a specific shipyard and inspect resource/process blockers.
6. Watch a construction plan advance through explicit simulation time (once the construction lifecycle is implemented).
7. Walk the completed vessel and depart.

## Visual direction

Large-scale orbital-industrial spectacle: planetary limb, station traffic, shipyard trusses, illuminated dry docks, cranes, fabrication arms, material containers, and vessels at different construction stages. Use the Workshop's Renderer/Visualize stack and semantic GUI contracts; do not build a Unity scene or substitute a static landing page for a working experience.

## Coordination contract

StoryBuilder coordinates this narrative and continuity. It does not implement ship design, physics, manufacturing, rendering, or GUI behavior. Pages remain inactive until the owner explicitly activates public-facing deployment.
