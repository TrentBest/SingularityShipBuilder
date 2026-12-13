# Structural Analysis, GPU Compute and Vessel Operations Roadmap

## Purpose
The vessel document must eventually support a traceable chain from authored geometry and materials to structural response, then from the same accepted vessel configuration to a physically coherent operating simulation.

The target is a revision-bound engineering and operations loop:

`Design revision -> physical inputs -> analysis cases -> solver result -> spatial result fields -> operating model -> pilot/creator control`

Every result must identify the exact design revision, solver/model version, input evidence, coordinate frames, units, assumptions, convergence status and validity envelope that produced it.

## 1. Structural truth before GPU acceleration

Ship Builder owns vessel-specific structural intent:
- coordinate-framed nodes, members, panels and their topology
- section/profile references and section orientation
- connection and support intent
- load cases and load combinations, including factors and provenance
- the association between all of the above and an exact vessel design revision

Physics owns material constitutive data and physical solvers. Ship Builder must resolve immutable, versioned Physics references rather than copy material constants into a parallel Ship Builder catalogue. A resolved material record must retain source identity/revision, units, conditions, uncertainty and evidence status.

The core now contains revision-pinned input contracts for:
- nodal kinematic constraints (fixed or prescribed translation/rotation by degree of freedom, with frame and provenance checks)
- linear load combinations that reference existing load cases with explicit dimensionless factors

These are validated authoring inputs only. The boundary-condition contract does not yet represent elastic support stiffness, contact, joint behavior or solver matrix constraints. The load-combination contract does not prescribe a classification standard, generate distributed/pressure/thermal/inertial loads, or calculate response. Neither contract proves that a model is stable, sufficiently restrained or structurally adequate.

Before a structural solve can be meaningful, the model needs:
1. Explicit coordinate-frame transforms and units. A pure frame-chain resolver and point-to-root conversion now exist; applying those conversions consistently to members, panels, nodal loads and boundary conditions remains an open gate.
2. Member section resolution, local axes and orientation.
3. Connection semantics (rigid, pinned, semi-rigid, bonded, contact, etc.) with degrees of freedom and constraints defined rather than inferred from coincident points.
4. Boundary conditions and support models.
5. Load cases and combinations, including distributed, pressure, thermal, inertial and dynamic loads where appropriate.
6. Material models and validity conditions.
7. A reproducible discretization/mesh policy and quality diagnostics.

A graph of connected nodes is not automatically a valid load path. A model that passes input validation is not evidence of structural adequacy.

## 2. Analysis ladder

Implement progressively, with each level independently testable and explicitly labelled.

### Level A — deterministic structural calculations
- Resolve section geometry and material evidence.
- Compute member local/global transformations.
- Calculate section properties, axial/bending/shear/torsional resultants and elementary beam response for explicitly supported cases.
- Provide hand-checkable closed-form benchmarks and dimensional checks.

### Level B — frame and beam finite elements
- Start with a documented 3D beam/frame element formulation and small-displacement linear-elastic assumptions.
- Assemble stiffness and load systems, apply boundary conditions, solve displacements and recover element end forces.
- Report singular/ill-conditioned systems, unconstrained degrees of freedom, mechanism indicators and invalid elements; never silently regularize a broken model into a green result.
- Compare against analytical cantilevers, simply supported beams, frames and published benchmark cases.

### Level C — plate/shell and spatial hull structure
- Add shell/plate elements only after element formulations and verification suites are established.
- Preserve mesh provenance, local coordinate frames, thickness/orientation, joint coupling and load transfer.
- Add mesh refinement studies and report convergence of the quantities the user is inspecting, not only a global scalar.

### Level D — nonlinear and transient response
- Geometric/material nonlinearity, buckling, fatigue, vibration, impact, fluid/pressure coupling and thermal response are separate capabilities with their own assumptions and verification.
- Do not imply that a linear static result predicts these behaviors.

## 3. GPU compute architecture

GPU acceleration is a backend capability, not the definition of the solver.

- Define a host-neutral Physics analysis contract first: immutable input snapshot, solver/model identifier, requested analysis, output field selection, cancellation and deterministic metadata.
- Keep a CPU reference implementation for correctness, portability and differential testing.
- Introduce GPU kernels where measured workloads justify them: element-level stiffness/load evaluation, batched element recovery, matrix/vector operations, many load cases, parameter sweeps and suitable iterative solvers.
- Treat sparse global assembly and sparse direct solve as separate profiling decisions; GPU availability does not guarantee that every sparse factorization is faster or numerically better.
- Use explicit precision policy. Compare GPU outputs to the CPU reference with scale-aware tolerances and residual checks; do not trade away stability for impressive throughput.
- Cache compiled kernels and reusable topology data only under keys that include exact input/model revisions.
- Support CPU fallback, capability discovery, memory budgeting, cancellation and reproducible run metadata.
- Benchmark representative vessel sizes and mesh densities before selecting a GPU API or claiming speedups.

The GPU path must never be the only path that can validate a result. A deterministic CPU reference and benchmark corpus are mandatory.

## 4. "Force at any point" inspection

A point query must be defined in terms of a physical field and a location, not a guessed scalar. At a selected point on or within a structural component, the inspector should be able to request the supported quantities, for example:
- displacement vector and magnitude
- strain tensor and principal strains
- stress tensor, principal stresses and von Mises equivalent stress where the material/model assumptions make that quantity applicable
- member axial force, shear forces, bending moments and torsion at a specified station
- panel/shell membrane forces, bending moments and transverse shear resultants
- support reactions and applied loads
- utilization or margin only when a documented allowable/limit state and its provenance are present

The UI should show a **range/envelope** across selected load cases and combinations, not collapse all results into an unexplained number. Each value must show units, sign convention, location/frame, case/combination, min/max and the governing case. Interpolation inside an element must be tied to that element's shape functions and recovery method; extrapolation beyond the mesh or unsupported locations must be rejected or clearly marked.

A visually continuous heat map is only a projection of discrete solver output. It must expose mesh/element identity, result sampling and interpolation limitations. Never label a stress field "force" or imply that a stress contour alone establishes safety.

## 5. Verification and evidence gates

Every solver capability requires:
- analytical tests for simple canonical cases
- independent benchmark cases with source citations and versioned expected tolerances
- dimensional/unit tests and coordinate-transform tests
- mesh quality and convergence checks
- CPU/GPU differential tests
- residual/equilibrium checks and failure-mode tests
- regression fixtures with immutable input snapshots
- explicit solver assumptions, limitations and uncertainty reporting

A successful solve means only that the selected mathematical model completed within its stated checks. It is not certification, seaworthiness approval, or a guarantee of real-world safety.

## 6. From design model to operating vessel

The long-term "take it for a spin" experience should operate the same accepted vessel design, not a hand-authored game vehicle that merely resembles it.

The progression is:

1. **Static inspection:** walk through the authored vessel and inspect real compartments, equipment placeholders and systems.
2. **Kinematic preview:** move control surfaces, actuators, doors, landing gear or thrusters without claiming physical response beyond implemented models.
3. **6-DOF rigid-body simulation:** integrate position, orientation, linear and angular velocity using mass properties, centre of mass, inertia tensor, external forces and moments.
4. **Environment coupling:** add the appropriate environment model—water/hydrodynamics for marine craft, atmosphere/aerodynamics for aircraft, vacuum/orbital mechanics for spacecraft. These are distinct model families, not one generic flight equation.
5. **Subsystem coupling:** propulsion thrust/torque and fuel/propellant flow, electrical generation/storage/distribution, thermal constraints, control surfaces, sensors and actuator limits feed the same simulation state.
6. **Creator-operated controls:** the creator can pilot through keyboard, mouse, gamepad, HOTAS or accessible semantic controls. The control layer sends typed pilot intents; it does not directly mutate physics state.
7. **Autonomous operation:** an AI/autopilot/crew controller uses the same command, sensor and actuator interfaces as a human pilot. Authority handoff, emergency stop, control limits, fault states and telemetry are visible.
8. **Replay and scenario testing:** record input commands, initial conditions, model versions and state snapshots so a flight/sea trial can be reproduced and compared.

Physics owns force/torque integration and environment models. Ship Builder owns the vessel configuration and maps its systems to Physics contracts. GUI owns pilot-control semantics and accessibility. Renderer/Visualize display the live state. FSM_API/FSM_Execution can orchestrate modes and crew workflows when their contracts are ready. StoryBuilder stages the experience but does not invent simulation results.

## 7. Operational telemetry and structural envelope

The same analysis infrastructure should eventually support operational inspection:
- compare authored design limits with simulated operational loads
- query local structural response at a location and across a time window
- show peak, minimum, range and governing timestamp/load case
- identify which model and structural revision generated the result
- distinguish simulated telemetry from measured telemetry
- flag when the operating scenario leaves the validated analysis envelope

This is a design aspiration, not an existing capability. Do not feed an unvalidated structural result back into autopilot authority or claim that a simulated envelope guarantees a real vessel is safe.

## 8. Ownership and sequencing

- **Ship Builder:** vessel structure, configuration, revisioning, load-case intent, subsystem-to-vessel mapping and authoring workflow.
- **Physics:** materials, physical equations, structural and dynamics solvers, CPU/GPU backends, verification suites and solver result contracts.
- **Renderer:** rendering and observer-aware representation.
- **Visualize:** spatial scene projection, engineering field visualization and synchronized views.
- **GUI:** semantic editors, property inspection and pilot-control intents.
- **FSM_API / FSM_Execution:** workflow and operational state orchestration.
- **StoryBuilder:** narrative and visitor experience.

Sequence the work contract-first: resolve Physics-owned material evidence; close structural topology/section/frame/load semantics; implement and verify a CPU beam/frame reference solver; define result-field and point-query contracts; profile and add GPU acceleration; expand to shells/nonlinear analyses; then connect the vessel's mass properties and systems to an independently verified 6-DOF operations model.

The Pages experience may preview the roadmap, but it must label every stage as implemented, verified, experimental or planned. A creator should be able to tell the difference between a working engineering instrument and a cinematic concept.
