# Engineered Assembly Design

## Purpose and boundary

AssemblyDesign is the reusable composition layer for vessels, orbital stations, facilities and larger engineered assemblies. It does not replace ShipDesign, HullDefinition, propulsion, structural, or interior records. Those remain specialized engineering capabilities that an assembly can reference in later revision-pinned package contracts.

The assembly model deliberately separates:

- **Engineering module identity** — stable module IDs and a parent/child hierarchy.
- **Local coordinate identity** — a named module-local frame. Naming a frame does not invent its origin, placement, orientation or transform.
- **Interfaces** — typed connection points owned by a specific module.
- **Attachments** — explicit relationships between a child module interface and its direct parent's interface.
- **Source provenance** — repository/path plus immutable commit when imported evidence is claimed.
- **Readiness** — missing interfaces, parent attachments, module-to-parent placements, candidate modules and unpinned imported sources are reported separately from structural validation.

A module's ModuleKind is a domain classification, not a rendering component ID. The assembly contract has no field that silently promotes Visualize component IDs into engineering part identities.

## Validation and readiness

AssemblyDesignValidator checks assembly identity and revision, unique module/interface/attachment IDs and module-local frame IDs, one resolvable root, parent resolution, hierarchy cycles/connectivity, module-local interface frame ownership, attachment interface resolution, direct parent-child attachment ownership, and imported evidence references.

AssemblyDesignReadinessEvaluator reports gaps without filling them. A module without authored interfaces, a declared parent attachment or an explicit transform into its direct parent's frame is visible as incomplete. The root module is the sole placement exception because it defines the assembly frame. An authored placement clears only the placement gap; it does not imply a mating interface or attachment. Candidate modules remain candidate. Attachments with an unspecified connection kind remain visible as open inputs. An imported source without a valid 40- or 64-character hexadecimal commit SHA is reported as unpinned by readiness and rejected by validation when classified as imported evidence.

These checks do not calculate geometry, infer dimensions, solve joints, prove structural adequacy, calculate material quantities, establish pressure integrity, or declare an assembly buildable. The model is a revisioned design composition, not a build order, construction project, or completed persistent world entity.

## Starbase 01 application

raWWar's data/starbase-01.json is a candidate world-instance manifest. It identifies the station and candidate module hierarchy, but its Visualize component IDs and procedural exterior blockout are presentation mappings, not engineering part identities or measured geometry.

Starbase01CandidateSeed now imports the 15 candidate module identities and parent relationships from raWWar development commit b31033b0b484c282bfd0f0dabaf113af71a39498. Each receives a Ship Builder engineering identity and a unique named local frame. The source pin is immutable and validator-checked. The seed deliberately imports no Visualize component IDs. Dimensions, frame placements, interface locations, structural topology, materials, masses, power loads, manufacturing quantities and processes remain unknown until authored or supported by engineering evidence. Interfaces and attachments remain empty until their semantics are actually defined; the readiness report exposes all 15 modules as lacking interfaces and all 14 child modules as lacking parent attachments and explicit placements.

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

## Revision-pinned engineering package

`AssemblyEngineeringPackage` is the aggregate manifest layer above an assembly. It pins the exact `AssemblyDesign` identity and revision, declares which engineering disciplines are required at the selected design depth, and records immutable revision pins for each supplied discipline/module pair.

A discipline pin contains:
- discipline kind (ship design, hull, interior arrangement, structure, propulsion, mission systems, electrical, controls/autonomy, manufacturing or operations);
- stable record identity and positive record revision;
- source repository, source path and a 40- or 64-character hexadecimal commit SHA;
- optional assembly module ID, allowing the same discipline to be pinned for different child vessels/modules;
- optional owner vessel-design identity and revision. Owner pins must agree within the same module, while different modules may correctly reference different vessel designs.

The validator checks the package-to-assembly identity/revision, assembly validity, unique discipline/module pins, module ownership, pin shape, immutable source revisions and consistency of owner-design pins within each module. It does not fetch external records, prove that a path contains the claimed record, or run each discipline's specialized validator. Consumers must resolve the exact records and invoke their domain validators before claiming an integrated package is valid.

The readiness evaluator compares required disciplines with supplied pins and reports missing disciplines without creating placeholder records. Its assembly-aware overload also includes the exact assembly's design-readiness report, so one summary exposes both missing discipline references and missing module interfaces, parent attachments, placements, candidate status and source provenance. Starbase 01's current aggregate readiness therefore reports 4 deliberately required but unpinned disciplines, 15 modules without interfaces, 14 child modules without parent attachments, 14 child modules without placements, and 15 candidate modules. These are independent evidence gaps, not interchangeable counts. The evaluator does not resolve external records or certify compatibility, structural adequacy, or buildability. A package manifest is not a solver input or construction plan.


## Construction-project lifecycle

`AssemblyConstructionProject` now records a revision-pinned lifecycle from **Proposed** to **Planned**, **UnderConstruction** and **Commissioned**. It pins the exact assembly and engineering-package revisions throughout. Planning records a facility identity and an exact construction-plan identity/revision; beginning work requires an authorization evidence reference; commissioning requires both completion and acceptance evidence. Every transition advances the project revision, and invalid out-of-order transitions are rejected.

This is a lifecycle/evidence record, not a construction execution engine. It does not reserve or consume inventory, schedule work, track task progress, verify a facility's capabilities, fetch or validate the referenced construction plan, or instantiate a persistent raWWar world entity. Those responsibilities remain separate gates. A commissioned project means the project record contains the declared completion and acceptance references; it does not independently prove the real-world work or confer engineering certification.
