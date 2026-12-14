# Implementation Status

This page reports verified source scope, not aspirational feature completion.

## Implemented in source

- Host-neutral .NET 10 core project with no Unity or graphics-engine dependency.
- Stable ship-design identity and revisioning.
- Installed components and engineering specifications with named units.
- Component slots, required-slot checks, duplicate occupancy checks and compatible-slot checks.
- Derived mass, electrical demand/generation, net power, thrust and declared component capabilities.
- Revision-bound propulsion configurations tied to an exact vessel-design identity/revision, with per-unit technology, installed mass, declared thrust, electrical demand, propellant identity/flow inputs and derived per-unit specific impulse where mass flow is declared. Technology-specific input checks require electrical power and propellant flow for ion/Hall/MPD thrusters, electrical power for electric propellers, and propellant flow for chemical rockets.
- Deterministic construction planning against a specific shipyard inventory snapshot.
- Resource shortfall and missing-manufacturing-process blockers; work-hour and simulation-hour estimates.
- Revisioned progressive design intent with user/imported/assumed/derived answer origins.
- Intent completeness evaluation at an explicitly requested depth, with required and optional questions distinguished.
- Revisioned marine hull principal dimensions (arrangement, hull count, length, beam and optional draft) with basic input consistency checks and length-to-beam ratio.
- Revisioned structural topology associated with an exact vessel design revision: coordinate-framed nodes, members, panels and explicit section/material reference identifiers.
- Explicit nodal load-case inputs with force in newtons, moment in newton-metres, coordinate-frame identifiers and evidence provenance.
- Revision-pinned structural boundary-condition sets with fixed/prescribed translational and rotational nodal constraints, exact design/model revision pins, coordinate-frame checks, duplicate-DOF detection and imported-evidence provenance.
- Revision-pinned linear load-combination sets with explicit dimensionless factors, unique source-case references, duplicate detection and exact design/model revision pins.
- Revision-pinned structural member-end release declarations with exact vessel/model revision pins, member/end identity, released translational/rotational DOFs, duplicate detection and imported-evidence provenance. These are idealized kinematic inputs only; physical connection behavior and solver interpretation remain unimplemented.
- Revision-pinned StructuralCoordinateFrameSet stores a vessel-rooted hierarchy of local-to-parent rigid transforms using metre translations and normalized quaternions; validation checks exact model pins, unique IDs, root identity, parent resolution, cycles, connectivity and node/load frame references. StructuralCoordinateFrameResolver composes a frame chain into vessel-root space and converts individual StructuralPoint values into root-frame metres. It also rotates free vectors and nodal force/moment components into root axes while preserving evidence metadata; translation is not applied to vectors and nodal moments retain their original physical reference node. It is a pure conversion helper; model-wide member/panel normalization and constraint-DOF transformation remain unimplemented, so cross-frame member/panel geometry remains rejected.
- StructuralAnalysisInputManifest aggregates the exact vessel/model, section catalogue, material evidence, boundary-condition, load-combination, member-end release and coordinate-frame revisions; its validator checks all dependency pins, propagates nested input issues and requires explicit support and combination records. This is a coherent revision-pinned authoring-input manifest, not a solver request or proof of solver readiness/stability.
- Structural input validation for duplicate identities, topology references, distinct and geometrically non-zero member endpoints, panel boundaries/thickness, load targets, frames and imported-load provenance.
- Pure coordinate-frame conversion for individual points, free vectors and nodal force/moment components into vessel-root coordinates. Load conversion rotates force and moment components without translating vectors or shifting the moment reference point; source model records are not mutated.
- Revisioned structural section-property input records for cross-sectional area, two second moments of area and torsional constant, with evidence origin and source-reference validation.
- Revisioned StructuralSectionCatalogue tied to an exact vessel-design and structural-model revision; member section identifiers resolve to exactly one definition, and every catalogue entry receives geometric-property/provenance validation.
- Revisioned Physics material-profile evidence snapshots pinned to exact vessel-design and structural-model revisions, preserving material/profile versions, exact Physics source commit SHA, condition-qualified property bounds, units, uncertainty, explicit availability states, evidence classes and source/license provenance; validation covers reference coverage, profile identity, duplicate facts and fact consistency.
- Revisioned interior arrangement inputs tied to an exact vessel-design revision: deck coordinate spaces/elevations, compartment floor boundaries and clear heights, and dimensioned access openings with compartment/exterior endpoints.
- Interior-arrangement validation for identities, revisions, duplicate IDs, deck/compartment references, coordinate-space consistency for compartment boundaries and opening endpoints, boundary point count, non-zero floor-boundary area, proper self-intersection, same-deck interior overlap, opening boundary anchoring and positive clear dimensions.
- Compartment connectivity analysis over authored openings, reporting which compartments are topologically connected to an exterior opening and which are not; this is graph reachability only, not access/egress or escape adequacy.

## Not implemented yet

- A complete question library or interactive progressive builder UI.
- Full WYSIWYG editor integration with GUI.Core, including a property inspector, multi-view synchronization, accepted edit commands, undo/redo, persistence and host adapter conformance. A read-only interior-arrangement semantic-tree projection now consumes the pinned GUI.Core package; it is not yet an interactive editor. The intended GUI contract and integration boundary are documented in [WYSIWYG Interior and Vessel Authoring](WYSIWYG_AUTHORING.md); GUI editor interactions are coordinated through [GUI issue #75](https://github.com/TrentBest/TheSingularityWorkshop.GUI/issues/75).
- Hull surface geometry, hydrostatics, displacement, centre of buoyancy, stability, resistance, seakeeping or vessel/water coupling.
- Robust CAD-grade polygon boolean operations, tolerance-aware topology, 3D clash/collision, access/egress, accessibility, fire safety, habitability or regulatory analysis.
- Structural section-profile authoring or derivation, a live resolver that fetches Physics profiles, condition matching/property selection, physical structural connection semantics (rigid/pinned/semi-rigid/contact/spring laws), applying coordinate transforms to member/panel geometry and boundary-condition degrees of freedom, model-wide normalization, load-path analysis, support stiffness/contact/constraint-rank analysis, load classification standards, distributed/pressure/thermal/inertial load generation, scantlings, stress/strain, deflection, buckling, fatigue, laminate schedules, failure criteria or finite-element analysis. The coordinate-frame hierarchy is validated and the resolver converts individual points, vectors and nodal loads, but does not yet normalize member/panel geometry or transform boundary-condition degrees of freedom. The material-evidence code validates revision-pinned transport snapshots; it does not call Physics or calculate structural response. The staged CPU-reference/GPU-acceleration strategy and point-query result-field requirements are documented in [Structural Compute and Vessel Operations Roadmap](STRUCTURAL_COMPUTE_AND_OPERATIONS_ROADMAP.md).
- Direct Physics service/package integration and structural solver consumption. Physics owns the source material profiles and physical solvers; Ship Builder now defines and validates a revision-pinned adapter snapshot shape, but a host adapter must still retrieve actual profiles and map them without creating a second material database.
- Propulsion performance maps, delta-v, acceleration, efficiency, sail aerodynamics, fuel burn/endurance/range, electrical network simulation, thermal management or life-support sizing. The propulsion model currently validates authored unit inputs and derives dimensional totals; it is not a performance solver.
- Weapon, sensor, communications, navigation and autonomy subsystem builders.
- Component catalog persistence, component-definition revision provenance and unit conversion contracts.
- Resource reservation/consumption, inventory transactions, construction orders, work-package scheduling, progress, cancellation and completion.
- Civilization manifests, manufacturing recipes, stations, shuttles and inter-facility logistics.
- FSM_API orchestration, MicroBundle contracts, FSM_COS composition, host adapters, multiplayer and NPC crew simulation.
- Vessel operating simulation: 6-DOF rigid-body dynamics, environment coupling, propulsion/energy/control integration, creator pilot controls, AI/autopilot authority handoff, replay and telemetry. The target progression is documented in [Structural Compute and Vessel Operations Roadmap](STRUCTURAL_COMPUTE_AND_OPERATIONS_ROADMAP.md).
- The interactive design-room UI, shipyard manifestation and inhabitable multi-view walkthrough. The spatial concept is documented in [Orbital Shipyard Design Room](DESIGN_ROOM_EXPERIENCE.md); it is not yet implemented.
- Showcase experience and GitHub Pages deployment.

- A complete provenance-backed vessel package/manifest that binds the player vessel's hull, ship-design revision, interior arrangement, structural model, propulsion and subsystem requirements is not yet implemented. BLACKOUT PROTOCOL's player/hostile vessel pair remains a domain-integration gap; see [BLACKOUT PROTOCOL design gap](BLACKOUT_PROTOCOL_DESIGN_GAP.md).

## Verification

GitHub Actions is configured to restore, build and test the .NET 10 test project on pushes and pull requests to development and master. The earlier runner-backed attempt exposed and allowed correction of a compile error in construction planning. Subsequent attempts have terminated before assigning a runner (no job steps executed and no build/test logs were produced). Recent runner-allocation failures include [Actions run #115](https://github.com/TrentBest/SingularityShipBuilder/actions/runs/48458963662) and [run #125](https://github.com/TrentBest/SingularityShipBuilder/actions/runs/48484844502). Run #115 failed on both attempts before runner assignment (runner ID 0, no steps/logs). Run #125 attempt 1 did the same; attempt 2 was queued at the time of this documentation update. These attempts did not execute Restore, Build or Test, so they are not source-code verdicts. The latest run on the current development head is [Actions run #168](https://github.com/TrentBest/SingularityShipBuilder/actions/runs/49182382928); its build-and-test job failed with an empty step list and no retrievable job logs. This is again a pre-step runner/infrastructure failure, not evidence that the new source compiled or failed to compile. No local .NET SDK/compiler is available in the current work environment. A successful runner-backed build and test run is still required before calling this slice verified.

## Release boundary

No package has been published. No release, Pages deployment, branch deletion, or public visibility change is authorized.
