# Implementation Status

This page reports verified source scope, not aspirational feature completion.

## Implemented in source

- Host-neutral .NET 10 core project with no Unity or graphics-engine dependency.
- Stable ship-design identity and revisioning.
- Installed components and engineering specifications with named units.
- Component slots, required-slot checks, duplicate occupancy checks and compatible-slot checks.
- Derived mass, electrical demand/generation, net power, thrust and declared component capabilities.
- Deterministic construction planning against a specific shipyard inventory snapshot.
- Resource shortfall and missing-manufacturing-process blockers; work-hour and simulation-hour estimates.
- Revisioned progressive design intent with user/imported/assumed/derived answer origins.
- Intent completeness evaluation at an explicitly requested depth, with required and optional questions distinguished.
- Revisioned marine hull principal dimensions (arrangement, hull count, length, beam and optional draft) with basic input consistency checks and length-to-beam ratio.

## Not implemented yet

- A complete question library or interactive progressive builder UI.
- Hull surface geometry, hydrostatics, displacement, centre of buoyancy, stability, resistance, seakeeping or vessel/water coupling.
- Structural topology, scantlings, load cases, fatigue, laminate schedules, joints or finite-element analysis.
- Direct Physics material-property and solver integration. The Physics repository owns those capabilities; Ship Builder currently holds only a material reference identifier and does not duplicate the Physics model.
- Propulsion performance, sail aerodynamics, fuel burn, endurance, range, electrical network simulation, thermal management or life-support sizing.
- Weapon, sensor, communications, navigation and autonomy subsystem builders.
- Component catalog persistence, component-definition revision provenance and unit conversion contracts.
- Resource reservation/consumption, inventory transactions, construction orders, work-package scheduling, progress, cancellation and completion.
- Civilization manifests, manufacturing recipes, stations, shuttles and inter-facility logistics.
- FSM_API orchestration, MicroBundle contracts, FSM_COS composition, GUI, Renderer, Visualize, host adapters, multiplayer and NPC crew simulation.
- Showcase experience and GitHub Pages deployment.

## Verification

GitHub Actions is configured to restore, build and test the .NET 10 test project on pushes and pull requests to development and master. The earlier runner-backed attempt exposed and allowed correction of a compile error in construction planning. Subsequent attempts have terminated before assigning a runner (no job steps executed and no build/test logs were produced). A successful runner-backed build and test run is still required before calling this slice verified.

## Release boundary

No package has been published. No release, Pages deployment, branch deletion, or public visibility change is authorized.
