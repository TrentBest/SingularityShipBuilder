# Singularity Ship Builder

**From a first sketch to an engineered vessel. Any vessel.**

Singularity Ship Builder is the vessel-design and shipbuilding domain for The Singularity Workshop. Its ambition is to become the go-to toolkit for creating, engineering, assembling, exploring and operating vessels across domains: sailboats, motor yachts, autonomous electric multihulls, aircraft, spacecraft, fighters, capital ships and vessels that do not exist yet.

This is a rebuild of a Unity-era project as a host-neutral Workshop capability. Unity is not a runtime dependency or architectural foundation.

## The product idea: progressively reveal engineering depth

A user should be able to begin with an ordinary sentence:

> "I want a 20-foot sailboat for weekend coastal sailing."

The tooling captures that intent, proposes the next useful questions, and lets the user choose how deep to go. A concept can remain a concept. When the user wants more, the system opens the next layer: hull arrangement and dimensions, structure, materials, rig, propulsion, electrical systems, interiors, autonomy, manufacturing and operations.

Readiness is always stated against an explicit level of detail. Completing a concept brief is not a claim that a vessel is safe, seaworthy, structurally validated or ready to manufacture. Assumptions, user decisions, imported facts and derived values remain distinguishable and traceable.

See [Progressive Design Intent](docs/PROGRESSIVE_DESIGN_INTENT.md), the [first reference-vessel intent seeds](samples/REFERENCE_VESSEL_SEEDS.md), and the [Orbital Shipyard Design Room experience](docs/DESIGN_ROOM_EXPERIENCE.md).

## A suite of cooperating builders

The long-term authoring experience is a family of focused builders over one coherent, revisioned vessel design:

- **Mission and requirements** — intended use, environment, payload, people, autonomy, constraints and cost.
- **Hull and arrangement** — hull form, dimensions, compartments, decks, appendages and spatial layout.
- **Structure and materials** — load paths, members, panels, joints, material evidence, fatigue and manufacturing detail.
- **Propulsion and energy** — sails, rigs, engines, electric drives, storage, generation, distribution, cooling and endurance.
- **Controls and autonomy** — steering, navigation, sensors, command authority, fault handling and uncrewed operation.
- **Interior and payload** — accommodation, cargo, workspaces, service access, accessibility and habitability.
- **Mission systems** — optional sensors, communications and, where appropriate, weapons systems.
- **Manufacturing and logistics** — materials, processes, facilities, work packages, supply and schedule.
- **Operations and test** — commissioning, handling, scenarios, maintenance and evidence capture.

The user can move between builders, inspect dependencies and see how a design decision changes the rest of the vessel. A ship is not a mesh with upgrade buttons; it is a system of geometry, structure, materials, energy, propulsion, controls and operations.

## Reference vessel progression

Our first design studies are deliberately approachable and physically meaningful:

1. **20-foot sailboat** — establish hull proportions, rig, appendages, crew and basic operating constraints.
2. **35-foot sailboat** — explore greater payload and accommodation, larger structural loads, more complex rigging, auxiliary propulsion and electrical systems.
3. **MODX 70-inspired autonomous electric catamaran** — use the real MODX 70 as a source-linked reference, then explore a crewless variant with four distributed compute spaces.

The catamaran concept includes four former crew spaces considered for micro-data-centre equipment, forward and aft on port and starboard to distribute mass. That is a design study, not a validated arrangement: mass properties, centre of gravity, cooling, ventilation, fire protection, electrical distribution, moisture, vibration, service access and redundancy become explicit engineering questions.

From there, the same design system scales into fighter craft, capital ships, civilian spacecraft, stations and fleets. The ambition is a living simulation in which ships are real participants in the world, not background artwork.

## Domain boundaries

```text
Intent and requirements
          |
          v
  Vessel design + builders
     /      |       \
   Hull   Systems   Structure
     \      |       /
          |
    Engineering plans
          |
  Physics-owned analyses
          |
  Operations / construction
          |
 Experience host + players/NPCs
```

- **Ship Builder** owns vessel design intent, composition, subsystem requirements, configuration, build planning and orchestration of vessel-specific analyses.
- **Physics** owns physical models, material-property evidence and simulation results. Ship Builder supplies explicit inputs and consumes bounded outputs; it does not reimplement solvers.
- **Renderer** owns observer-aware computational representation. Near-field inspection can expose detail while distant fleet views use aggregates.
- **Visualize** owns scene and visual projections. A beautiful hull view is not itself a structural analysis.
- **GUI** owns semantic human-facing interface descriptions. Builder panels are views over authoritative design records.
- **FSM_API / FSM_Execution** own workflow/state execution at their respective boundaries; vessel domain rules remain here.
- **StoryBuilder** owns narrative canon and the shared visitor journey, not vessel engineering facts.
- **CiAi / Gauntlet** own governed evidence and publication/proving paths.

Integration is contract-first. No copied physics engine, second GUI model, parallel scheduler, or unverified API dependency.

## Current implementation

The current .NET 10 core also includes a versioned, revision-pinned asteroid survey evidence envelope with measured/estimated/unknown reading semantics and validated JSON handoff, plus a revisioned sensor-suite declaration pinned to its vessel-design revision with evidence-backed signal/unit compatibility checks; neither simulates sensors, infers composition or assigns value. See [Asteroid Survey Evidence](docs/ASTEROID_SURVEY_EVIDENCE.md) and the [deterministic scan-operation boundary](docs/ASTEROID_SURVEY_SCAN_OPERATION.md). The [asteroid survey replay export sample](samples/AsteroidSurveyReplayExport/README.md) exercises that boundary and emits a versioned survey fixture plus a separate Physics-backed geological-voxel observation artifact in CI; the latter calls the pinned Physics query API and preserves `Supported` versus `Unknown` occupancy without treating material IDs as physical properties. Both fixtures are synthetic and explicitly labelled. The [utility-tug interior collision sample](samples/UtilityTugInteriorCollisionExport/README.md) authors a six-compartment main deck with seven internal doors, an exterior hatch and six crew stations, then exports revision-pinned static wall/floor/ceiling AABBs as a synthetic fixture in CI. This is authored geometry evidence only; it does not execute actor movement or a character controller. The current .NET 10 core includes revisioned component-based ship designs, basic mass/power/thrust/capability analysis, component-slot checks, non-mutating shipyard buildability estimates, progressive intent answers and readiness evaluation by selected depth, revisioned marine hull principal dimensions, a revisioned structural input model, a revisioned interior-arrangement model, and a generic revisioned assembly model for vessels, stations, facilities and megastructures, including a revision-pinned construction-project lifecycle from proposal through commissioning. A revision-pinned engineering package manifest composes exact assembly revisions with discipline records, source commits and optional module/owner-design associations; readiness reports missing required disciplines. The first source-pinned Starbase 01 candidate seed preserves 15 module identities and their parent hierarchy from raWWar development without importing presentation component IDs or inventing engineering properties. Structural records capture coordinate-framed nodes, members, panels, external section/material references, explicit nodal load cases with units and evidence origins, revisioned geometric section-property inputs and a member-resolving StructuralSectionCatalogue, revision-pinned fixed/prescribed nodal boundary conditions, explicit linear load combinations with dimensionless factors, revision-pinned idealized member-end release declarations, and a revision-pinned structural-analysis input manifest aggregating the exact section, material, support, load-combination, member-end release and coordinate-frame revisions. Coordinate frames store and validate a vessel-rooted hierarchy of rigid local-to-parent transform definitions; a pure resolver composes frame chains and converts individual points into vessel-root metres, while model-wide geometry/load/constraint transformation remains unimplemented. The core also includes revision-pinned Physics material-profile evidence snapshots with exact material/profile versions, upstream source commit SHA, condition-qualified facts, explicit unavailable states and source provenance. Interior arrangements capture deck spaces, compartment floor polygons, clear heights and dimensioned openings; planar validation checks polygon area/self-intersection, same-deck overlap and opening boundary anchors, while a topology analyzer reports connectivity to exterior openings.

The hull analyzer reports a geometric length-to-beam ratio only. The structural model does not calculate stress, deflection, buckling, fatigue, strength, or finite-element results. Section-property records now resolve to members through a pinned catalogue, but they do not establish strength or resistance. Neither is a safety or seaworthiness assessment. See [Structural Compute and Vessel Operations Roadmap](docs/STRUCTURAL_COMPUTE_AND_OPERATIONS_ROADMAP.md), [Implementation Status](docs/IMPLEMENTATION_STATUS.md), [Hull Builder](docs/HULL_BUILDER.md), [Structural Builder](docs/STRUCTURAL_BUILDER.md), [Progressive Design Intent](docs/PROGRESSIVE_DESIGN_INTENT.md), [Domain Model](docs/DOMAIN_MODEL.md) and [Workshop Integration Boundaries](docs/INTEGRATION_BOUNDARIES.md).

## Experience and showcase

The intended Pages experience is an orbital shipyard and vessel-design proving ground: arrive by shuttle, inspect the source-pinned Starbase 01 candidate assembly, walk through focused builder stations, compare reference vessels, and see which engineering claims are supported by executable evidence. The current Starbase seed is an inspectable identity hierarchy, not yet a complete buildable station design. The eventual experience should let visitors explore, configure and operate a vessel rather than merely view a static render.

StoryBuilder coordinates the world and narrative. Ship Builder supplies the authoritative domain records and capability evidence. The repository is now public. Pages deployment is the next delivery path, but no Ship Builder deployment has yet been verified. The experience must first demonstrate the source-pinned assembly, revision-pinned engineering package/readiness gaps, and an honest interactive authoring path; do not publish an empty placeholder. The entry experience should recognize likely desktop capability and offer the official AnyApp desktop host as the preferred path, while keeping browser access available and never implying that browser detection proves AnyApp is installed. Mobile and headset visitors should not be shown a desktop-only dead end.

## Development and release policy

development is the active implementation line. master is reserved for published immutable state under the Workshop's Sith policy. Owner direction is to publish meaningful immersive preview slices frequently from development as soon as a real runnable visitor path and Pages deployment path exist; no deployment has been made yet. Package publication, release, branch deletion and public visibility changes remain outside this work's authorization.

No build or test result is claimed until a GitHub Actions run completes successfully.

## License

License selection is pending.


## WYSIWYG authoring direction

The target is a WYSIWYG environment for creating complicated, inhabitable vessels—not simply a component configurator or a static hull viewer. The first revisioned interior-arrangement records cover deck coordinate spaces, compartment floor boundaries and clear heights, and dimensioned access openings. The current core pins Workshop GUI.Core `0.1.0-alpha.4` and projects interior-arrangement records into its platform-neutral semantic tree. This is read-only inspection, not the finished editor. Interactive editing requires a compatible published interaction-intent contract; Ship Builder retains authority over design edits and revisions, while Renderer/Visualize manifest synchronized views. See [WYSIWYG Interior and Vessel Authoring](docs/WYSIWYG_AUTHORING.md).
