# BLACKOUT PROTOCOL Vessel Design Gap

## Purpose

This note records the smallest truthful next step for the BLACKOUT PROTOCOL vessel-design collaboration. It is a domain assessment and integration plan, not a claim that either vessel has been designed, modeled, imported or integrated.

## Existing source vocabulary

The current development branch contains separate domain records for:

- **ShipDesign** — stable vessel-design identity and revision, with installed component instances and reusable component definitions. Component definitions currently expose mass, electrical demand/generation, thrust, fuel capacity, manufacturing effort, resource cost, compatible slot types and declared capabilities.
- **HullDefinition** — revisioned principal marine-hull inputs: arrangement, hull count, length overall, beam overall, optional design draft and optional structural-material reference. It is not a hull surface or a general spacecraft/alien-hull geometry contract.
- **InteriorArrangement** — revisioned decks, local coordinate spaces, elevations, compartment floor polygons, purposes, clear heights and dimensioned openings with explicit compartment/exterior connectivity.
- **StructuralModel** — revisioned nodes, members, panels and nodal load cases, with separate section, material-evidence, boundary-condition, load-combination, member-end-release and coordinate-frame records.
- **Propulsion configuration** — revision-bound installed propulsion units with declared technology, mass, thrust, power and propellant-flow inputs, plus limited dimensional derivation.

These records are independently revisioned. Interior arrangement and structural model pin the exact ShipDesign identity/revision; the propulsion model also pins the design revision. HullDefinition currently has its own identity/revision but is not bound into a common vessel package.

## What the requested pair needs

### Player vessel: frontier military carrier / escort

The current domain can describe a design name, installed component definitions, principal interior spaces and some structural/propulsion inputs. It cannot yet truthfully express the complete requested vessel as one authoritative artifact.

Still-needed domain contracts include:

1. **Vessel package / revision manifest** — one stable vessel identity and package revision that pins the exact ShipDesign, HullDefinition, InteriorArrangement, StructuralModel, propulsion and future subsystem revisions. It must reject mixed or stale revisions.
2. **Mission and subsystem requirements** — explicit command, marine berthing, engineering, security, medical, service-corridor, power, thermal, communications, navigation and autonomy requirements. Existing broad component categories are not a subsystem architecture or a capacity model.
3. **Experimental harmonic-array installation** — an identified installed system with location/volume reservation, service access, power/thermal/structural interfaces, operating assumptions and provenance. A generic installed component is not enough to prove the labyrinthine service interior or a functional array.
4. **Capacity and access semantics** — crew berths, occupancy, equipment clearances, maintainability and route constraints. Current compartment purpose/area/height/openings do not establish capacity, accessibility, habitability or safe egress.
5. **Damage and access state** — a revisioned operational/damage overlay distinct from the baseline design. Damage observations, inferred condition, blocked access and simulated failure must have separate evidence classes. A visual mark cannot prove structural failure.
6. **Buildability evidence** — a facility-specific evaluation against exact design/package revisions, distinct from design validity and from an eventual completed-vessel record.

### Hostile alien vessel family

The existing HullDefinition is explicitly a marine principal-dimension model. It does not represent arbitrary spacecraft or non-human silhouettes, distributed structures, biological systems or fictional material/propulsion behavior.

Needed contracts include a general hull/volume geometry boundary, component-family taxonomy and explicit fictional-assumption/provenance records. Biological insertion carriers and biological cargo should remain optional future subsystem types, not be smuggled into the current cargo enum or rendered as implemented engineering.

## Minimum safe first milestone

1. Define the revision-pinned vessel-package aggregate and its validator before publishing example ships as authoritative records.
2. Make HullDefinition association explicit without silently treating marine dimensions as a universal spacecraft geometry.
3. Define a typed installation/requirement record for the harmonic array, including required interior volume, access, power and thermal interfaces; leave unknown quantities explicitly unknown.
4. Represent the player's major interior spaces with existing InteriorArrangement records only where actual dimensions and connections are supplied. Do not invent a deck plan and label it as user-approved.
5. Create a distinct hostile-vessel package only after the general hull and fictional-assumption boundaries are defined.
6. Export a read-only, revision-pinned projection contract for Renderer/Visualize. They own manifestation; StoryBuilder owns narrative framing; Ship Builder remains authoritative for engineering records.
7. Keep buildability, structural analysis, operational simulation and damage interpretation as separate evidence/status dimensions.

## Visitor-experience guidance

StoryBuilder may frame the shipyard, the frontier carrier and the hostile silhouettes as an in-world design commission. Until the source artifacts exist, the visitor must see a clearly labelled concept brief or design study—not a live imported ship, solved structure, validated harmonic array, biological subsystem or operational damage simulation.

A future design-room sequence can make the missing evidence part of the experience: select a vessel family, inspect the package revision and its pinned records, then open each subsystem station to see authored facts, assumptions, unresolved requirements and verified checks. The visitor should never be shown a single green “ship complete” indicator that collapses these distinct states.

## Ownership and coordination

- **SingularityShipBuilder:** vessel package, hull/interior/structure/subsystem design records, compatibility, buildability and provenance.
- **StoryBuilder:** narrative canon, fictional framing, continuity and visitor journey; no duplicate engineering data.
- **Renderer / Visualize:** rendering and spatial projections of supplied records.
- **Physics:** physical solvers and material-property evidence.
- **FSM_UserIO / GUI:** semantic interaction and authoring intents, not ship engineering or combat.

This plan does not authorize dependency changes, runtime integration, Pages activation, package publication or release.
