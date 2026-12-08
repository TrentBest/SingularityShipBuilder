# Singularity Ship Builder

**Design the vessel. Engineer its capabilities. Build it into the civilization.**

Singularity Ship Builder is a host-neutral ship design, shipyard, and construction domain for The Singularity Workshop. It is being rebuilt from a Unity-era idea as a first-class Workshop capability. Unity is not a runtime dependency or architectural foundation.

## Vision

A ship is not a mesh with a list of upgrades. It is an engineered, identifiable vessel assembled from compatible components whose properties determine what the vessel can do, how it behaves, what it costs, and how long it takes to construct.

The system models three connected but distinct domains:

1. **Design** — component selection, compatibility, structure, mass, power, propulsion, crew, cargo, and capability analysis.
2. **Shipyard** — facilities, manufacturing capabilities, workforce, inventories, production queues, and shuttle-linked logistics.
3. **Construction** — resource reservations and consumption, work progress, simulated time, completion, and provenance.

A design is not a constructed ship. A shipyard is not a station. A drive's name does not grant capabilities: installed component specifications and validated interfaces do.

## Foundational design decisions

- The orbital shipyard is an independent facility with its own location, footprint, inventory, manufacturing capabilities, and production queue.
- A station and a shipyard may be co-located or connected, but remain separate entities.
- Shuttles provide transport between facilities; they do not erase logistics, capacity, or travel time.
- Ships are assembled from real-world and speculative components represented by explicit specifications.
- Propulsion and drive systems contribute declared capabilities. Chemical, electric, warp, hyperspace, and jump technologies are capability families, not hard-coded ship classes.
- Construction is a time- and resource-dependent process, not an instantaneous UI action.
- Civilization technology manifests describe what a civilization can manufacture; they are not proof that a design is buildable until checked against a specific facility and its inventory.
- Stable identities and provenance connect designs, revisions, components, production orders, and completed vessels.

## Architecture

The initial implementation is deliberately host-neutral and dependency-light:

```text
Experience / Host (AnyApp, WebPage, MyVR)
                 |
          GUI / Renderer
                 |
        Ship Builder domain
          /      |       \
      Design  Shipyard  Construction
          \      |       /
          Workshop contracts / future MicroBundles
                 |
         FSM_API orchestration
```

The domain owns shipbuilding meaning and rules. It does not own GUI widgets, graphics APIs, physics simulation, runtime composition, or a particular host.

- **FSM_API** is the intended deterministic workflow/state-transition substrate.
- **FSM_COS** is the composition boundary; this repository must not become a second composition system.
- **Renderer / Visualize** portray designs, facilities, production, and completed vessels.
- **GUI** provides semantic authoring and inspection surfaces.
- **Physics** owns physical simulation. Ship Builder defines engineering inputs and consumes validated physical properties; it does not reimplement a physics engine.
- **StoryBuilder** coordinates fictional context and the Pages experience. It does not own or implement this domain.

Dependencies will be introduced only when their contracts and current development versions are verified. The core domain must remain testable without a graphics engine or network service.

## Initial domain vocabulary

| Concept | Responsibility |
|---|---|
| ShipDesign | Immutable identity plus revisioned design intent |
| ShipComponent | Installed part and its declared specifications |
| ComponentDefinition | Reusable, versioned component specification |
| ComponentSlot | Typed mounting/connection point and compatibility rules |
| ShipCapability | Derived capability with evidence from installed components |
| Shipyard | Independent production facility |
| ManufacturingCapability | Processes and component classes a facility can produce |
| Inventory | Available, reserved, and consumed resources/components |
| ConstructionOrder | Authorized plan to build a specific design revision |
| WorkPackage | Sequenced manufacturing/assembly work |
| ConstructionProgress | Work completed against simulated time |
| CompletedVessel | Constructed ship with identity and provenance |
| CivilizationManifest | Technology and manufacturing availability profile |

## Engineering rules

- Derived capabilities must be explainable from installed components.
- Invalid connections, incompatible interfaces, unsupported power demands, and missing structural requirements must be reported explicitly.
- Mass, power, thrust, fuel, range, crew, cargo, and other engineering values must retain units and provenance.
- A design may be valid yet not buildable at a particular shipyard.
- A production order must not consume resources before the reservation/authorization boundary.
- Progress advances only through explicit simulated-time input; wall-clock time is not silently substituted.
- Completion is a state transition with evidence, not a UI flag.
- Fictional lore and implementation facts remain distinct.

## Development status

This repository was empty when the rebuild began. The first implementation slice will establish the host-neutral domain model, deterministic validation, resource-aware construction planning, tests, and documentation. Visual shipyard experiences and host integrations follow verified domain behavior.

No public Pages deployment, package publication, release, or deployment is authorized by this work.

## Development

The active development line is intended to be `development`; `master` is reserved for published, immutable state under the Workshop's Sith policy. Do not publish packages or promote a release without explicit authorization.

## License

License selection is pending.
