# Structural Builder

## Purpose

The Structural Builder records a vessel's structural topology and explicit load inputs as revisioned engineering data. It is the authoritative place for vessel-specific structural member and panel intent; it is not a structural solver.

## Current records

- **StructuralModel** — ties a structural-model revision to one exact vessel design identity and revision.
- **StructuralNode** — named location in metres within a named coordinate frame.
- **StructuralMember** — connects two node identifiers and records a member kind, external section-definition identifier and external Physics material-property reference identifier.
- **StructuralPanel** — ordered boundary-node loop, thickness in metres and external material-property reference.
- **StructuralLoadCase** — named collection of nodal loads.
- **StructuralNodalLoad** — force components in newtons, moment components in newton-metres, coordinate frame, evidence origin and optional evidence reference.

Member and panel material references are opaque identifiers at this stage. No material values or constitutive behavior are copied into Ship Builder. The Physics integration contract must later pin the exact source and revision and preserve evidence status, units, validity conditions and uncertainty.

## Validation

StructuralModelValidator currently checks:

- non-empty vessel identity and positive vessel/model revisions
- duplicate node, member, panel and load-case identifiers
- member endpoint references, distinct endpoints and same-frame endpoint coordinates
- presence of member section and material references
- panel boundary size, distinct node references and a single coordinate frame
- positive panel thickness
- panel material reference presence
- load target node and coordinate-frame presence/match
- provenance reference for imported loads

Validation is limited to structural input consistency. It does not infer a physical load path, resolve section properties, check coordinate transformations, combine load cases, calculate stress/strain/deflection, assess buckling or fatigue, determine failure, or certify a design. In particular, a syntactically valid model is not evidence that a real vessel structure is safe.

## Engineering evidence discipline

Keep the following distinct:

1. User-entered geometry and design decisions.
2. Imported measurements and their source.
3. Assumed values used for a scenario.
4. Derived values produced by a named, versioned model.
5. Solver outputs with explicit assumptions, validity envelope and design revision.

The current load records preserve evidence origin and source reference, but do not yet implement a full evidence registry or source-resolution service.

## Next contract gates

1. Define a stable material-reference resolver that consumes Physics-owned property definitions without copying them.
2. Define section-property catalogue contracts and revision provenance.
3. Define explicit structural connection types and constraint semantics.
4. Establish coordinate-frame transforms and load-case combinations.
5. Only then define a bounded analysis request/result contract against a pinned Physics model.

See [Domain Model](DOMAIN_MODEL.md), [Implementation Status](IMPLEMENTATION_STATUS.md) and [Workshop Integration Boundaries](INTEGRATION_BOUNDARIES.md).
