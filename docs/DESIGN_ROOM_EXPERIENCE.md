# Orbital Shipyard Design Room

## Experience premise

The Ship Builder Pages destination is an explorable shipyard whose primary working space is a vessel design room. It should feel like entering a professional design facility, not opening a marketing page or a dashboard template. A visitor sees the ship in a dry dock through the room's central panoramic display, with banks of functional displays arranged around the room.

The design room is a presentation of the actual Ship Builder document. Every editable value, diagnostic and visualization must resolve to an authoritative record and exact revision. A screen may explain a planned capability, but it must visibly distinguish roadmap concepts from implemented controls.

## Spatial organization

The room is organized into functional stations rather than a wall of unrelated widgets:

| Station | Design responsibility | Primary records and evidence |
|---|---|---|
| Mission and intent | Purpose, environment, payload, crew, autonomy and constraints | Revisioned DesignIntent, answer origins, depth coverage |
| Hull and geometry | Hull arrangement and principal dimensions | HullDefinition and hull input analysis |
| Structure and materials | Nodes, members, panels, section inputs and material references | StructuralModel, revision-pinned StructuralSectionCatalogue, load cases and Physics material evidence snapshots |
| Propulsion | Installed drive technology, thrust, power demand and propellant inputs | Revision-bound PropulsionModel and per-unit analysis |
| Power and energy | Generation, storage, distribution and consumers | Installed components and derived electrical totals; detailed network analysis remains future work |
| Interior arrangement | Decks, rooms, openings and access connections | InteriorArrangement, geometry validation and connectivity observations |
| Crew, cargo and life support | Accommodation, payload and environmental requirements | Design intent and future subsystem records; do not show as implemented controls before they exist |
| Manufacturing and logistics | Facility capability, inventory, processes and work estimates | Shipyard and ConstructionPlan |
| Analysis and evidence | Validation issues, assumptions, imported evidence and revision provenance | Domain-owned analysis records and source references |

Each station has a focused display group. A user can open a station to expand its controls, compare the current and proposed values, inspect dependencies, and see which other views will change. The room's ambient status wall is an evidence index, not a fabricated pass/fail safety console. Material cards must expose exact material/profile versions, immutable Physics source commit SHA, explicit unavailable states, units, conditions, uncertainty and source provenance; they must not imply a strength or safety verdict.

## Central shipyard manifestation

The center display presents the selected vessel in its current shipyard context. Selecting a different propulsion configuration should update the vessel manifestation from the new design revision and the installed propulsion records. The propulsion station should show per-unit technology, installed mass, declared thrust, electrical demand, propellant identity and mass-flow input, plus derived specific impulse only where the authored mass-flow input makes that calculation meaningful. The current validator requires electrical power and propellant flow for ion/Hall/MPD thrusters, electrical power for electric propellers, and propellant flow for chemical rockets.

A change to propulsion is not merely a visual skin. It is a proposed domain edit. Ship Builder validates the proposal, checks the exact design identity/revision, accepts or rejects it, and emits a new revision. Renderer and Visualize then project that accepted revision. Until performance solvers exist, the room must not invent delta-v, acceleration, range, endurance, thermal behavior or flight characteristics.

## Enter the vessel

The visitor can leave the design room and enter the vessel at human scale. Deck selection, plan, elevation, section and 3D views all select the same stable domain entities. Selecting a compartment highlights that same room in every view. Selecting a door reveals the two spaces it connects. Entering a room opens a local control surface for its dimensions, purpose, clear height, openings and authored equipment.

Room/volume-specific controls must remain scoped to the selected domain entity and exact revision. A property edit is a typed request to Ship Builder, not a direct mutation of a rendered object. Unsupported transforms, stale selections and invalid dimensions are reported explicitly. The first walkthrough may only use geometry actually represented in the design; absent machinery, fittings, pipes, furniture or life-safety equipment must not be fabricated as implemented content.

## Interaction and ownership

- **Ship Builder:** authoritative vessel design, propulsion and arrangement records, domain validation, accepted edits, revisioning, undo/redo policy and persistence.
- **GUI:** semantic display/control trees, selection identity, focus/accessibility and interaction intents.
- **Renderer:** visual manifestation and rendering.
- **Visualize:** scene projection, spatial presentation and multi-view coordination.
- **Physics:** physical solvers and material-property evidence.
- **StoryBuilder:** narrative canon, visitor journey, scene direction and continuity. It does not invent ship engineering.
- **CiAi:** governed build/deployment evidence after the owner enables public Pages.

The design room must remain usable through keyboard and accessible alternatives. A cinematic arrival can be dramatic, but all engineering controls and navigation need clear conventional alternatives.

## Evidence labels

Use consistent distinctions for:
- **Implemented:** behavior exists in the current source and has reproducible test/build evidence.
- **Authored:** user-specified design inputs, not necessarily validated.
- **Imported:** externally sourced values with a reference and source revision.
- **Assumed:** explicit provisional inputs.
- **Derived:** computed from named inputs by a documented analyzer.
- **Concept:** planned interaction or visual direction without an implementation claim.

A green status is never a substitute for evidence. Input consistency is not structural adequacy, seaworthiness, safe access, fire compliance, habitability or regulatory approval.

## Pages readiness sequence

1. Complete and verify the domain models that the first design-room displays will inspect.
2. Build a deterministic reference vessel and a reproducible design-room fixture.
3. Establish the GUI editor interaction and property-control contract without duplicating host state.
4. Coordinate Renderer/Visualize for a coherent shipyard, central vessel view and human-scale walkthrough.
5. Have StoryBuilder stage the visitor journey around actual interactions and label conceptual scenes.
6. Require runner-backed build/test evidence and a working visitor path before public release.\n\nThe immersive interaction and deployment acceptance bar is defined in [Pages Showcase Parity](PAGES_SHOWCASE_PARITY.md), using SingularityBunnies as the Workshop benchmark for first-person navigation, diegetic instruments, inspectable entities, responsive access, browser smoke tests and post-deployment verification. Reuse the experience standard, not Bunnies' Three.js implementation; Ship Builder remains on the Workshop GUI/Renderer/Visualize stack.

Pages remain inactive until the repository owner makes the repository public and enables the deployment path.

## Orbital assembly mode — Starbase 01

The generic assembly domain adds a second design-room context beyond a single vessel. Starbase 01 should appear as an orbital assembly inspection scene with a source-pinned candidate hierarchy, not as a marine hull form. The current `HullDefinition` is explicitly marine principal-dimension data and must not be repurposed as a station-envelope model.

The assembly console can inspect:
- the exact assembly identity and revision;
- candidate module identity, parent relationship and module-local frame name;
- declared module interfaces and parent-child attachments, when authored;
- source repository/path/commit for imported hierarchy facts;
- the `AssemblyEngineeringPackage` required-discipline list and immutable pins actually supplied;
- missing interfaces, attachments and required discipline references.

The current Starbase 01 seed has 15 source-backed candidate module identities. It does not contain engineering placements, dimensions, envelope geometry, interface locations, structural connections, materials, masses, power budgets or manufacturing quantities. The current readiness view must show those gaps; it must not infer them from the Visualize blockout.

Package validation checks assembly and reference consistency. It does not retrieve the referenced files, prove that a path contains the declared record revision, or run the hull/interior/structure/propulsion validators. A future integrated evidence station must resolve each pin and invoke the owning domain validator before showing cross-discipline validation. The design-room scene should distinguish a source-backed assembly tree, a package manifest with missing pins, and a completed engineering package as three different states.

For module-scoped pins, the same discipline may be represented on multiple child modules (for example, multiple craft in a station hangar). Owner-vessel identity/revision pins must agree within each module but may differ between modules. The manifest is an engineering reference map, not a persistent station entity or construction order.
