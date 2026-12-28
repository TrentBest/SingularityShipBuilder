# Shipbuilding Domain Model

## Progressive intent and revision identity

DesignIntent captures answers to builder questions in an immutable, revisioned record. Each answer records its origin: user-specified, imported, assumed or derived. Questions are assigned a depth (seed, concept, preliminary, detailed or engineering) and can be required or optional for that depth.

IntentCoverageEvaluator reports missing required questions and a completion ratio for the depth selected by the user. This is a workflow completeness measure only. It is not engineering validation, regulatory compliance, or a safety certificate.

## Design is not a vessel

A ShipDesign is a revisioned engineering definition. A completed vessel is a separate lifecycle entity that must be created only after a construction order reaches completion. Editing a design creates a new revision; it must not silently rewrite an order already referencing an earlier revision.

## Component specifications

A ComponentDefinition describes reusable engineering facts:

- mass in kilograms
- electrical demand and generation in kilowatts
- thrust in kilonewtons
- fuel capacity in kilograms
- manufacturing work in hours
- resource quantities keyed by explicit resource identity
- declared capabilities and compatible slot types

These are intentionally explicit units. Future extensions should use typed quantities and validated unit conversion rather than ambiguous floating-point fields.

An InstalledComponent is an instance of a definition at a named slot. The same definition may be installed multiple times; each installation retains its own slot identity and quantity.

## Hull builder boundary

HullDefinition records marine hull arrangement (monohull, catamaran, trimaran or multihull), hull count, length overall, beam overall and optional design draft in metres. Its current analyzer checks positive principal dimensions and arrangement/count consistency, and reports length-to-beam ratio.

This is not a geometric hull surface, hydrostatic model, stability analysis, resistance prediction, seakeeping solver or structural calculation. A hull's visual mesh is a projection, not the authoritative engineering definition. See [Hull Builder](HULL_BUILDER.md).

## Interior arrangement and habitability authoring

InteriorArrangement is a separately revisioned domain record tied to an exact vessel-design identity and revision. Its design-aware validator overload verifies both values against the supplied ShipDesign, preventing an arrangement from being silently applied to a different vessel or stale design revision. Its first authoring slice contains:

- deck definitions with named local coordinate spaces and elevations in metres;
- compartments assigned to decks, with a declared purpose, floor-boundary points and clear height in metres;
- dimensioned openings (doors, hatches, passages, stairs, ladders, lifts and service access) with explicit coordinate space and compartment endpoints; a missing endpoint represents the exterior.

InteriorArrangementValidator checks record identity/revision, duplicate identifiers, deck and compartment references, coordinate-space consistency, minimum boundary point count, positive clear dimensions, non-zero polygon area, proper self-intersection, same-deck interior overlap and opening-to-compartment boundary anchoring. These are exact-decimal planar checks, not tolerance-aware CAD boolean operations or a 3D clash kernel. CompartmentConnectivityAnalyzer reports graph reachability from authored exterior openings through undirected opening connections. It does not assess route geometry, obstruction, operation, accessible routes, escape adequacy, fire zones, habitability, structural adequacy or regulatory compliance.

This is the first authoritative data needed for a WYSIWYG interior plan. It is not yet a complete 3D room solid or an inhabitable walkthrough. See [WYSIWYG Interior and Vessel Authoring](WYSIWYG_AUTHORING.md).

## Structural builder boundary

StructuralModel is revisioned independently while retaining the exact vessel design identity and revision it describes. It currently stores:

- named structural nodes with coordinates in metres and an explicit coordinate-frame identifier
- members joining two node identifiers, with member kind plus external section-definition and material-property reference identifiers
- panels with ordered boundary-node identifiers, thickness in metres and an external material-property reference
- load cases containing nodal force components in newtons and moment components in newton-metres, with an explicit coordinate frame, evidence origin and optional source reference
- revisioned StructuralSectionDefinition records for geometric section inputs: cross-sectional area in square metres, two second moments of area and a torsional constant in metres to the fourth, with evidence origin and source reference

StructuralModelValidator checks identity/revision values, duplicate identifiers, member endpoints and non-zero geometric length, section/material references, panel boundaries and thickness, load-node references, coordinate-frame presence and imported-load provenance. StructuralCoordinateFrameSet defines a revision-pinned hierarchy of local-to-parent rigid transforms (metre translations and normalized quaternions), with an identity vessel root. Its validator checks unique frame IDs, parent resolution, cycles, connectivity, node/load frame references and exact vessel/model revision pins. StructuralCoordinateFrameResolver composes the local-to-parent hierarchy and can convert an individual StructuralPoint into vessel-root metres. This conversion does not mutate the model. The resolver also rotates free vectors and nodal force/moment components into root axes while preserving load evidence; translation is not applied to vectors, and moments remain referenced to their original physical node. It still does not normalize member/panel geometry or boundary-condition degrees of freedom; members and panels require matching endpoint/boundary frames. StructuralSectionValidator checks section identity/revision, positive geometric-property values and provenance for imported or derived properties. StructuralSectionCatalogueValidator pins the catalogue to the same vessel/structural revisions and resolves member section identifiers against unique definitions.

StructuralSectionCatalogue binds the available section definitions to one exact vessel-design and structural-model revision. StructuralSectionCatalogueValidator resolves each member's SectionDefinitionId to exactly one definition and validates every catalogue entry; unresolved and duplicate section identities remain explicit issues. The catalogue is an authored input collection, not a profile-sketch/CAD section generator. Neither a section property nor a material reference establishes strength or member resistance.

The material-property identifiers are references, not copied Physics records. StructuralMaterialEvidenceSet can now carry revision-pinned transport snapshots of Physics material profiles, preserving exact material/profile versions, immutable Physics source commit SHA, explicit availability states, units, conditions, uncertainty and provenance. StructuralMaterialEvidenceValidator checks the snapshot against the exact structural-model revision and all referenced material IDs. It does not retrieve Physics data, select properties for a solver, or evaluate constitutive behavior; those remain host-adapter/Physics integration tasks. A load case is an explicit input record, not a solved load distribution. The revision-pinned StructuralBoundaryConditionSet records fixed or prescribed nodal translations/rotations with frame and evidence checks; the StructuralLoadCombinationSet references existing load cases with explicit dimensionless factors. Their validators check identity, references and input consistency only. They do not model elastic support stiffness, contact, joint behavior, constraint rank, code/classification load factors, distributed loads or solver matrices. StructuralAnalysisInputManifest provides a single revision-pinned identity across the model, section catalogue, material evidence, boundary conditions, load combinations, member-end release set and coordinate-frame set. StructuralAnalysisInputValidator checks all seven dependency revision pins, reruns their input validators, propagates nested issues and requires explicit support and combination records before an adapter can consider the snapshot. It is not a solver request and does not determine support sufficiency, constraint rank, solver compatibility or stability. The current structural slice does not calculate stress, strain, deflection, buckling, fatigue, failure, scantlings, laminate behavior or finite-element results. It does not establish that a structure is safe or buildable. See [Structural Builder](STRUCTURAL_BUILDER.md), [Implementation Status](IMPLEMENTATION_STATUS.md) and [Physics integration boundaries](INTEGRATION_BOUNDARIES.md).

## Derived capabilities

A capability is not inferred from a marketing label or ship class. It is derived from the set of capabilities declared by installed, validated component definitions. Future capability rules may express prerequisites and combinations (for example, a drive, power source, thermal management, and navigation package together enabling a travel mode). Such rules must remain explainable and testable.

## Shipyard boundary

A Shipyard is an independent production facility. It owns its own identity, inventory snapshot, manufacturing-process availability, and work capacity. A station is not implicitly a shipyard. Shuttle transport, storage, and inter-facility logistics are separate domain concerns.

A design can be structurally valid but not buildable at a particular shipyard. Construction planning evaluates a design against a facility's resources and capacity without mutating inventory.

## Construction and time

Construction duration is calculated from manufacturing work and the facility's available work-hours per simulation-hour. The planner is deterministic: it accepts explicit inputs and does not read wall-clock time.

The planner currently produces an estimate and blockers. A separate AssemblyConstructionProject record now tracks Proposed, Planned, UnderConstruction and Commissioned lifecycle states against exact assembly/package revisions, with explicit plan, authorization, completion and acceptance evidence references. It does not reserve/consume resources, schedule work packages, model workforce shifts, verify referenced plans or facilities, or create a completed vessel/world entity. Those remain explicit execution and integration gates, not implied capabilities.

## Provenance

Stable design identity and revision are carried into every construction plan. Future production orders and completed vessels must retain the exact design revision, component-definition revisions, resource lots, facility, and completion evidence used to create them.

## Engineered assembly composition

AssemblyDesign is a revisioned composition layer for vessels, orbital stations, facilities and megastructures. It contains stable module identities, a rooted parent/child hierarchy, module-local frame identifiers, typed module interfaces, explicit parent-child attachments and source references. It does not replace specialized vessel, hull, propulsion, interior or structural records. See [Engineered Assembly Design](ASSEMBLY_DESIGN.md).

AssemblyDesignValidator checks identity/revision, module and interface uniqueness, root and parent resolution, hierarchy cycles/connectivity, interface ownership/frame consistency, attachment endpoint ownership and imported-source provenance. AssemblyDesignReadinessEvaluator separately reports modules without interfaces or parent attachments, candidate modules and imported sources without immutable commit pins. Readiness gaps are not silently filled. Starbase01CandidateSeed provides a 15-module candidate hierarchy from raWWar development commit b31033b0b484c282bfd0f0dabaf113af71a39498; it imports no Visualize component IDs or unprovided engineering values. The model does not infer transforms, dimensions, geometry, joint stiffness, structural adequacy, resource quantities or buildability; it is not a construction order or completed world entity.

`AssemblyEngineeringPackage` composes the assembly revision with explicit required engineering disciplines and immutable record revision pins. Each pin records discipline, record identity/revision, source repository/path/commit, optional assembly-module association and optional owner-vessel revision. The same discipline may be pinned for multiple modules; owner revisions must agree within each module. Validation checks package/assembly identity, assembly validity, duplicate discipline/module pins, module ownership, source pin shape and owner revision consistency. Readiness reports required disciplines that have not yet been pinned. It does not load external records or replace each discipline's own validator; an integrated package must resolve and validate every pinned record before claiming cross-discipline validity.
