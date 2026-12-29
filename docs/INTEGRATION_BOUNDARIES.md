# Workshop Engineering Integration Boundaries

This document records source-grounded integration opportunities. It is not a claim that Ship Builder already consumes these packages.

## Physics

The Physics development branch currently contains useful bounded primitives:

| Physics source | Verified model boundary | Ship Builder use |
|---|---|---|
| Materials/MaterialPropertyDefinition.cs | A material-property value with unit, evidence status (measured, sourced, estimated, illustrative), source/version, validity range/conditions and optional uncertainty. Metadata only; not a constitutive law or material solver. | Reference source-backed material data. Do not copy or reinterpret its provenance model. |
| Dynamics/RigidBodyState.cs and RigidBodyIntegrator.cs | Immutable rigid-body snapshot and a deterministic semi-implicit Euler step for unconstrained motion with caller-supplied constant world-frame acceleration. No force calculation, collision, friction or constraints. | Potential basis for early free-body test fixtures after an explicit vessel/body adapter exists. |
| Mechanics/AxialSpringDamper.cs | One-dimensional two-body compliant link with linear spring/damper force and explicit units. Not a general joint or structural solver. | Potential bounded member/link experiments, not whole-hull structural validation. |
| Mechanics/AxialLinkFailureMonitor.cs | Detects a caller-defined axial-force threshold crossing for one link. It does not infer material strength or damage. | Explicit failure-threshold demonstrations only when the criterion has a sourced engineering basis. |
| Hydrodynamics/LinearWaveBasin1D.cs | Closed 1D linear wave reference model with fixed timestep and a Courant stability condition. | Environmental wave reference experiments, not vessel seakeeping. |
| Hydrodynamics/ShallowWaterBasin2D.cs | Deterministic depth-averaged 2D shallow-water model on a flat, closed basin with conservative fluxes. The source explicitly excludes moving-body coupling. | Water-domain experiments; ship/water interaction requires a separate coupled model. |
| Electricity/ElectricalGrid.cs | Ideal fixed-voltage DC accounting for resistive loads, Ohm's law and declared generation capacity. No voltage droop, generator dynamics, protection or load shedding. | Early DC load-budget studies, not a yacht-grade power-system simulation. |
| Aerodynamics/AtmosphericEntryLoads.cs | First-order dynamic pressure, drag and calibrated convective heating estimate for atmospheric entry. | Future atmospheric craft studies with explicit calibration and operating envelope. |

Thermal primitives verified against the pinned Physics source revision `d97b09d96b12a8b4ec4398e0dca21ed6f0d5f120`:

| Physics source | Verified model boundary | Ship Builder use |
|---|---|---|
| Thermodynamics/LumpedThermalState.cs | One lumped body with constant heat capacity and a reference temperature. No spatial gradients, phase change or temperature-dependent heat capacity. | Immutable thermal state for bounded equipment/body models. |
| Thermodynamics/ThermalConduction.cs | Pairwise transfer between two lumped bodies from declared conductivity, contact area, separation and duration. Conserves the pair's sensible energy and rejects an interval that would reverse temperature ordering. | Explicit two-body exchanger/contact calculations only; not a multi-node network solver. |
| Thermodynamics/ThermalRadiation.cs | Pairwise parallel-surface exchange under declared emissivity, view factor and area assumptions. | Explicit radiation boundary calculations; not a panel deployment, attitude, occlusion or distributed-surface model. |
| Energy/ThermalPowerConversion.cs | Thermal-to-shaft-to-electrical conversion ledger with a Carnot-bounded efficiency; not a physical working-fluid, turbine or generator-dynamics simulation. | Bounded source/energy accounting when all reservoir assumptions are authored. |

The current Ship Builder thermal plant coordinates independent electrical/generator, coolant-loop and radiator branches on one snapshot and interval. Its coolant loop applies pairwise conduction between its own hot-side and coolant bodies; generator rejected heat is applied to the radiator body; radiator temperature is used as the generator cold-side input. These are separate modeled relationships, not a connected shipboard coolant circuit. The pinned Physics API has no multi-node thermal-network solver or coolant-flow solver, so Ship Builder must not claim that authored pipe connectivity alone transports heat. A future topology contract must identify compatible equipment ports and state ownership, while each executable edge must use a Physics primitive whose assumptions match the authored relationship. Fluid circulation requires an appropriate fluid/flow model before it can be represented as transported coolant energy.


The Physics development branch provides MaterialDefinition plus MaterialPropertyProfile/PropertyValueRecord: exact material/profile versions and immutable Physics source commit SHA, condition-qualified values or explicit unavailable states, units, uncertainty, evidence classification and source/license provenance. Ship Builder now defines a revision-pinned transport snapshot and validator for those facts. It does not query Physics, reinterpret facts, or create a second catalogue; a live resolver and condition-aware property selection remain integration work.

The Physics capability catalog and tests remain authoritative for exact assumptions and omissions. A model's existence does not mean a coupled vessel solver exists.

## Renderer, Visualize and GUI

- Renderer owns observer-aware representation selection. Its current representation vocabulary includes semantic, aggregate, distant, near and interactive forms. Event Horizon policy may reduce geometry, animation, update frequency or simulation participation for distant observers; it must not alter authoritative design or physics state.
- Visualize owns visual scene composition and projection. Its current repository documentation describes architecture direction and explicitly does not claim a production volumetric renderer or complete sensory integrations.
- GUI owns the semantic interface tree and builders. GUI.Core builders create semantic nodes; platform adapters manifest them. Ship Builder should provide builder models and actions, not create a competing GUI framework.

A hull projection, scene, panel or interactive viewport is a view of the vessel design revision. It is not a new source of engineering truth.

## FSM and execution

Ship Builder will expose explicit domain operations and state transitions for orchestration. FSM_API and FSM_Execution own their runtime responsibilities; FSM_COS owns composition. This repository must not introduce a second scheduler or composition system. No FSM dependency is added until the relevant development contracts, package versions and tests have been inspected.

## Contract rules before integration

1. Pin an upstream repository, branch/commit or package version; never silently consume an unstable floating dependency.
2. Preserve source material/profile identity and versions, source units, condition metadata, evidence class, uncertainty and license/provenance; also preserve coordinate frames, timestep, solver assumptions and validity envelope.
3. Keep user intent, assumptions, imported measurements and derived results distinguishable.
4. Carry design revision and solver/model identity into every analysis result.
5. A failed, unsupported or out-of-envelope analysis is a visible result, not a hidden fallback.
6. Do not claim finite-element analysis, hydrostatics, stability, seakeeping, structural certification or coupled vessel simulation until the corresponding model and tests exist.
7. Renderer/Visualize/GUI consume projections; Physics owns physical results; Ship Builder owns vessel configuration and engineering orchestration.
