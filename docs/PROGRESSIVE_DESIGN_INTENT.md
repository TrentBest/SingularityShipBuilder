# Progressive Design Intent

## Purpose

Ship Builder should let a person begin with a sentence and progressively specify a vessel without forcing every engineering decision up front. The user chooses how deep to go. Each builder exposes the next useful questions, records answers as revisioned intent, and makes unresolved assumptions visible.

The system evaluates completeness **for a requested depth**. It does not claim that a concept-ready design is structurally safe, seaworthy, flightworthy, or buildable.

## Depth model

| Depth | User experience | Example for a sailboat |
|---|---|---|
| Seed | Capture the idea | "A 20-foot sailboat for weekend coastal use" |
| Concept | Establish mission and constraints | Crew, operating waters, trailerability, sailing style |
| Preliminary | Establish principal dimensions and arrangement | Length, beam, draft, hull arrangement, rig concept, payload |
| Detailed | Define subsystems and interfaces | Hull panels, bulkheads, spars, rigging, propulsion, batteries, wiring, steering |
| Engineering | Provide evidence-grade specifications | Material property sources, scantlings, load cases, fatigue, stability, tolerances, manufacturing processes |

A user may stop at any depth. The selected depth controls which questions are required for that workflow, not whether the vessel is certified or safe.

## Builder suite

Builders are specialized views over one revisioned vessel design. They should exchange stable component IDs, slot/interface contracts, units, constraints, and provenance rather than duplicate a separate vessel model.

- **Mission and requirements builder** — purpose, operating envelope, crew/passengers, cargo, autonomy, accessibility, cost and maintenance intent.
- **Hull and arrangement builder** — hull count/form, principal dimensions, compartments, deck plan, openings, appendages and internal volume.
- **Structure and materials builder** — structural members, joints, panels, load paths, material definitions, layups, corrosion/fatigue/environmental assumptions.
- **Propulsion and energy builder** — sails/rig, engines, electric drives, fuel, batteries, generation, distribution, thermal management and endurance.
- **Control and autonomy builder** — steering, sensors, navigation, command authority, fail-safe states, remote operations and crewless operating constraints.
- **Weapons and mission-systems builders** — optional, domain-specific modules for fictional or game vessels; never assumed for civilian craft.
- **Interior, habitability and payload builders** — berths, workspaces, storage, accessibility, life support, payload and service access.
- **Manufacturing and logistics builder** — materials, processes, tooling, work packages, supply, facility capability and cost/time estimates.
- **Operations and test builder** — commissioning, checklists, scenarios, fault injection, handling, maintenance and evidence capture.

Each builder must show the provenance of a value: user specified, imported, assumed, or derived. Derived values link to the model and revision that produced them. Assumptions must remain editable and must never silently become measured facts.

## Engineering ownership

Ship Builder owns vessel design intent, composition, requirements, configuration, build planning and the orchestration of vessel-specific analyses.

- **Physics** owns physical models and simulation results. Ship Builder supplies explicit inputs and consumes bounded, versioned outputs. It must not recreate material science, rigid-body dynamics, hydrodynamics, thermal or electrical solvers.
- **Renderer** owns observer-aware representation and computational detail. A user near a hull may inspect fine geometry; distant fleet views can use aggregates without changing authoritative vessel state.
- **Visualize** owns visual projections and scene composition. A beautiful hull projection is not itself a structural analysis.
- **GUI** owns semantic human-facing interface descriptions. Builder panels, plans and inspection tools are manifestations of design data, not the authoritative design store.
- **FSM_API / FSM_Execution** own stateful workflow execution and scheduling at their respective boundaries. Vessel domain logic remains in this repository.
- **StoryBuilder** owns narrative canon and the shared visitor journey. It does not own vessel engineering facts or implement Ship Builder functionality.
- **CiAi / Gauntlet** own governed evidence and publication/proving paths. A Pages experience must not imply that a solver or capability passed when it has not.

Integration is contract-first. Do not introduce dependencies or claim APIs until the relevant upstream source, package, version and tests have been inspected.

## Reference vessel progression

The first public-facing design studies should be real, understandable vessels whose constraints teach the platform:

1. **20-foot sailboat** — hull proportions, stability questions, structure, rig, appendages, crew, safety and basic auxiliary systems.
2. **35-foot sailboat** — larger accommodation and payload, more complex rig/load paths, electrical systems, propulsion and serviceability.
3. **MODX 70-inspired autonomous electric catamaran** — use the actual MODX 70 as a source-linked reference for twin inflatable/retractable wingsails, electric propulsion, solar and hydrogeneration. The proposed variant adds crewless operation and four distributed micro-data-centre spaces (forward/aft, port/starboard).

The MODX 70 is a reference, not a template to copy blindly. Manufacturer data must retain its source revision because older brochures and current product specifications differ. The published reference lists two crew cabins in its older brochure; four compute spaces in the proposed variant therefore require a new interior/technical-space layout. Moving from automated sail/propulsion to fully autonomous, crewless operation also adds navigation, collision avoidance, remote supervision, emergency handling, communications-loss and maintenance requirements.

The four compute spaces create explicit mass-distribution, centre-of-gravity, cooling, ventilation, fire-protection, electrical-distribution, vibration, service-access and redundancy questions. Those must become requirements and engineering analyses—not assumptions that the arrangement is automatically feasible.

Then expand into fighter craft, capital ships, civilian spacecraft, stations and mixed human/AI fleets. All remain compositions of shared design systems plus domain-specific capabilities.

## Simulation and multiplayer direction

The long-term fleet experience should be a simulation, not background artwork. Fleet orders, navigation, propulsion, crew tasks, damage, power, communications and NPC intent should be represented as explicit state and behavior. FSM-powered NPCs may participate as crew, officers or autonomous systems; human players may occupy or command the same vessels subject to explicit authority and concurrency rules.

Simulation fidelity must be budgeted by relevance and observer intent. Renderer can reduce representation detail; it must not silently change authoritative physics or command outcomes. Multiplayer authority, deterministic replay, networking, persistence and anti-cheat are separate contracts that require their own design and tests.

## Current implementation boundary

The current core provides revisioned component-based designs, basic derived mass/power/thrust/capability analysis, component-slot checks, and non-mutating shipyard construction estimates. The progressive intent records and evaluates question completeness at a chosen depth. The first marine hull model records principal dimensions and arrangement consistency.

It does **not** yet provide hull geometry, hydrostatics, stability, structural finite-element analysis, material constitutive models, hydrodynamic vessel coupling, propulsion performance, electrical network simulation, autonomy, rendering, interactive GUI, persistence, multiplayer or certification. Those remain explicit future work until implemented and tested.
