# Structural Builder

## Purpose

The Structural Builder records a vessel's structural topology and explicit load inputs as revisioned engineering data. It is the authoritative place for vessel-specific structural member and panel intent; it is not a structural solver.

## Current records

- **StructuralModel** — ties a structural-model revision to one exact vessel design identity and revision.
- **StructuralNode** — named location in metres within a named coordinate frame.
- **StructuralMember** — connects two node identifiers and records a member kind, external section-definition identifier and external Physics material-property reference identifier.
- **StructuralPanel** — ordered boundary-node loop, thickness in metres and external material-property reference.
- **StructuralLoadCase** — named collection of nodal loads.
- **StructuralBoundaryConditionSet** — revision-pinned nodal fixed/prescribed constraints for six translational/rotational degrees of freedom, with explicit frame and evidence provenance.
- **StructuralLoadCombinationSet** — revision-pinned linear combinations that reference existing load cases using explicit dimensionless factors.
- **StructuralNodalLoad** — force components in newtons, moment components in newton-metres, coordinate frame, evidence origin and optional evidence reference.
- **StructuralCoordinateFrameSet** — revision-pinned rigid-frame hierarchy for one exact vessel/model snapshot. Each frame stores a local-to-parent translation in metres and a normalized quaternion; the root is vessel-local with identity transform. Validation checks unique identities, root/parent resolution, cycles, disconnected frames, model node/load frame references and revision pins. StructuralCoordinateFrameResolver now composes validated local-to-parent rigid transforms and can convert an individual StructuralPoint into vessel-root metres without mutating the source record. The resolver rejects ambiguous, cyclic, disconnected and non-normalized frame chains. It is a point-coordinate primitive only: model-wide member/panel normalization and load/constraint transformation are not implemented.
- **StructuralSectionDefinition** — revisioned geometric section-property input: cross-sectional area in square metres, two second moments of area and a torsional constant in metres to the fourth, plus evidence origin and optional source reference.
- **StructuralSectionCatalogue** — a revisioned collection tied to one exact vessel-design and structural-model revision; each member section identifier must resolve to exactly one catalogue definition.

Member and panel material references remain opaque identifiers in StructuralModel. The new StructuralMaterialEvidenceSet is a separate, revisioned adapter snapshot tied to the exact vessel-design and structural-model revisions. Each referenced material can be accompanied by a PhysicsMaterialProfileIdentity (material ID/version, profile ID/version, exact Physics source commit SHA and optional package version) plus condition-qualified property facts that preserve Physics availability status, numeric bounds, units, uncertainty, evidence class and source/license provenance. StructuralMaterialEvidenceValidator checks identity, revision, reference coverage, duplicate facts and fact consistency. It does not query Physics, select properties for an analysis, match operating conditions, or copy the facts into a local material catalogue.

StructuralSectionCatalogueValidator resolves every member's section identifier against the pinned catalogue, rejects unresolved or duplicate definitions, and validates every catalogue entry—including unused entries. StructuralSectionValidator checks positive geometric-property inputs and requires provenance for imported or derived records. It does not derive these properties from a profile sketch. Section properties do not establish material strength, allowable stress, section modulus, member resistance or safety.

## Validation

StructuralModelValidator currently checks:

- non-empty vessel identity and positive vessel/model revisions
- duplicate node, member, panel and load-case identifiers
- member endpoint references, distinct endpoint identities, non-coincident endpoint coordinates and same-frame endpoint coordinates
- presence of member section and material references
- panel boundary size, distinct node references and a single coordinate frame
- positive panel thickness
- panel material reference presence
- load target node and coordinate-frame presence/match
- provenance reference for imported loads

StructuralSectionValidator currently checks:

- section identity and positive revision
- positive cross-sectional area
- positive second moments of area about the declared X and Y axes
- positive torsional constant
- evidence reference for imported or derived properties

StructuralSectionCatalogueValidator separately checks member-to-section identity resolution against the exact catalogue revision. These checks are limited to input consistency: they do not infer a physical load path, derive section properties from CAD geometry, calculate section modulus or member resistance, check coordinate transformations, calculate stress/strain/deflection, assess buckling or fatigue, determine failure, or certify a design. In particular, a syntactically valid model is not evidence that a real vessel structure is safe.

StructuralBoundaryConditionValidator checks exact design/model revision pins, node and coordinate-frame references, duplicate constrained degrees of freedom, fixed-versus-prescribed value rules and imported provenance. A prescribed translation is in metres and a prescribed rotation is in radians. The contract is kinematic only: it does not model elastic supports, contact, joints, constraint rank, rigid-body modes or solver matrices. StructuralLoadCombinationValidator checks exact revision pins, unique combination/case identities, resolved source load cases and non-zero dimensionless factors. It does not assign regulatory or classification-rule meaning to a combination and does not assemble or solve loads. StructuralMemberEndReleaseValidator checks exact design/model revision pins, member references, unique member-end declarations, unique released DOFs and imported provenance. A release declaration is an idealized kinematic input only; it does not define a physical joint, spring stiffness, force-transfer law or solver element. Neither these validators nor a valid model establish that a structure is adequately restrained or stable. StructuralCoordinateFrameValidator checks the revision-pinned frame hierarchy, normalized quaternion inputs, identity root, unique frame IDs, parent resolution, cycles, connectivity to root and every model node/load frame reference. StructuralCoordinateFrameResolver composes local-to-parent transforms from child through parent into vessel-root space. It converts individual points using metre translations and quaternion rotation, and rotates free vectors plus nodal force/moment components into root axes. Force and moment conversion deliberately ignores translation: a nodal moment remains referenced to the same physical node, so no moment-arm shift is introduced. Load evidence metadata is retained. The resolver is a pure conversion helper; it does not rewrite model records, transform boundary-condition degrees of freedom, or permit mixed-frame member/panel geometry to be combined. StructuralAnalysisInputManifest binds the exact design/model, section-catalogue, material-evidence, boundary-condition, load-combination, member-end release and coordinate-frame revisions into one analysis-input identity. Its validator checks every supplied revision pin, reruns all seven component validators, propagates their issues and requires non-empty support and combination records. The manifest now includes member-end releases, closing the previously documented omission; it remains a coherent authoring-input snapshot, not a solver request or proof of solver readiness. It does not establish support sufficiency, constraint rank, solver compatibility, stability, convergence or structural adequacy. This is a coherent partial input manifest only; it does not establish support sufficiency, constraint rank, solver compatibility, stability, convergence or structural adequacy.

## Engineering evidence discipline

Keep the following distinct:

1. User-entered geometry and design decisions.
2. Imported measurements and their source.
3. Assumed values used for a scenario.
4. Derived values produced by a named, versioned model.
5. Solver outputs with explicit assumptions, validity envelope and design revision.

The adapter contract preserves the Physics property-profile evidence shape, including explicit Unknown, NotApplicable, NotReportedBySource, OmittedFromProfile and OutOfModelRange states; unavailable values remain null rather than becoming zero. A host adapter must still fetch the pinned Physics profile and map the source records into this transport snapshot. The source-resolution service, condition matching and constitutive-model selection are not implemented.

## Next contract gates

1. Define explicit rigid, pinned, semi-rigid and connector semantics only when their physical meaning and evidence requirements are specified; do not infer them from an idealized release list.
2. Implement transform application to geometry, loads and constraints, then define richer support/connection semantics.
3. Define a stable material-reference resolver that consumes Physics-owned property definitions without copying them.
4. Define an analysis request/result contract against pinned Physics models and validated load combinations.

See [Domain Model](DOMAIN_MODEL.md), [Implementation Status](IMPLEMENTATION_STATUS.md) and [Workshop Integration Boundaries](INTEGRATION_BOUNDARIES.md).
