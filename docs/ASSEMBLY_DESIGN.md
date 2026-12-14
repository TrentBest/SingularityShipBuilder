# Engineered Assembly Design

## Purpose and boundary

AssemblyDesign is the reusable composition layer for vessels, orbital stations, facilities and larger engineered assemblies. It does not replace ShipDesign, HullDefinition, propulsion, structural, or interior records. Those remain specialized engineering capabilities that an assembly can reference in later revision-pinned package contracts.

The assembly model deliberately separates:

- **Engineering module identity** — stable module IDs and a parent/child hierarchy.
- **Local coordinate identity** — a named module-local frame. Naming a frame does not invent its origin, placement, orientation or transform.
- **Interfaces** — typed connection points owned by a specific module.
- **Attachments** — explicit relationships between a child module interface and its direct parent's interface.
- **Source provenance** — repository/path plus immutable commit when imported evidence is claimed.
- **Readiness** — missing interfaces, parent attachments, candidate modules and unpinned imported sources are reported separately from structural validation.

A module's ModuleKind is a domain classification, not a rendering component ID. The assembly contract has no field that silently promotes Visualize component IDs into engineering part identities.

## Validation and readiness

AssemblyDesignValidator checks assembly identity and revision, unique module/interface/attachment IDs and module-local frame IDs, one resolvable root, parent resolution, hierarchy cycles/connectivity, module-local interface frame ownership, attachment interface resolution, direct parent-child attachment ownership, and imported evidence references.

AssemblyDesignReadinessEvaluator reports gaps without filling them. A module without authored interfaces or a declared parent attachment is visible as incomplete. Candidate modules remain candidate. Attachments with an unspecified connection kind remain visible as open inputs. An imported source without a valid 40- or 64-character hexadecimal commit SHA is reported as unpinned by readiness and rejected by validation when classified as imported evidence.

These checks do not calculate geometry, infer dimensions, solve joints, prove structural adequacy, calculate material quantities, establish pressure integrity, or declare an assembly buildable. The model is a revisioned design composition, not a build order, construction project, or completed persistent world entity.

## Starbase 01 application

raWWar's data/starbase-01.json is a candidate world-instance manifest. It identifies the station and candidate module hierarchy, but its Visualize component IDs and procedural exterior blockout are presentation mappings, not engineering part identities or measured geometry.

Starbase01CandidateSeed now imports the 15 candidate module identities and parent relationships from raWWar development commit b31033b0b484c282bfd0f0dabaf113af71a39498. Each receives a Ship Builder engineering identity and a unique named local frame. The source pin is immutable and validator-checked. The seed deliberately imports no Visualize component IDs. Dimensions, frame placements, interface locations, structural topology, materials, masses, power loads, manufacturing quantities and processes remain unknown until authored or supported by engineering evidence. Interfaces and attachments remain empty until their semantics are actually defined; the readiness report exposes all 15 modules as lacking interfaces and all 14 child modules as lacking parent attachments.

The current seed validates the candidate assembly hierarchy and exposes missing connection/design inputs. It is not yet a complete Starbase 01 package: revision-pinned hull/interior/structural/propulsion references, explicit coordinate transforms, module geometry, system requirements and build lifecycle remain subsequent slices.

## Ownership and handoff

- SingularityShipBuilder owns assembly engineering identity, module composition, interfaces, attachments, design validation and build-readiness evidence.
- raWWar owns persistent world identity, gameplay state, traffic, staffing, construction gameplay and the completed world entity.
- Physics owns physical models and solver results.
- Renderer owns observer-aware representation policy.
- Visualize owns rendering and read-only spatial inspection.
- GUI owns semantic authoring and interaction contracts.
- StoryBuilder owns canon continuity and the visitor journey.

A future read-only projection must pin the exact assembly and child engineering revisions. It must not transfer source-of-truth ownership to raWWar, Visualize or StoryBuilder. No consumer DTO is treated as a public integration contract until the owning repositories agree its version and semantics.
