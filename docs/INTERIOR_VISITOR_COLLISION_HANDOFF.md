# Interior visitor collision handoff

InteriorVisitorCollisionAdapter is the first ShipBuilder consumer adapter for the Physics static-AABB visitor chain. It accepts a composed InteriorCollisionObstacleSnapshot, checks the expected vessel/design/arrangement/deck pins, and delegates one translation to Physics SweptAabbTangentialSlideResponse (5204–5206). It returns the Physics response and proposed visitor bounds; it never commits actor state.

## Contract

- The visitor is an identified, positive-volume axis-aligned AABB.
- Bounds and requested displacement are already expressed in the same metre-based frame as the composed obstacle snapshot.
- The request carries the expected vessel-design identity/revision, arrangement revision, deck identity, visitor identity, and nonnegative host logical tick.
- A mismatch between expected and supplied snapshot pins is rejected before Physics is called.
- Physics determines clear movement, stop-at-first-impact, one-plane tangential continuation, or an explicit unsupported result.
- The host owns input sampling, actor state, authoritative logical time, and commit policy. The logical tick is echoed as evidence; this adapter does not advance time or store a player transform.
- ProposedBounds is derived from Physics' achieved displacement. It is not an authoritative actor state and must only be committed under the host's policy.

## Executable reference

The focused test fixture proves two things against the exact Physics source revision pinned by ShipBuilder CI. The visitor proxy floats 0.1 m above the deck plane, consistent with a zero-gravity visitor rather than an assumed grounded walker:

1. A 0.5 m × 1.7 m × 0.5 m AABB visitor can translate through a 0.9 m × 1.95 m authored doorway between two adjacent compartments while floating 0.1 m above the deck.
2. The same visitor is stopped by an unopened outer hull boundary instead of passing through it.
3. A visitor whose bottom exactly touches the deck is stopped when its sweep enters the adjacent compartment floor slab. This is asserted as a limitation: the current static-AABB movement response does not provide grounded horizontal locomotion across separate slab obstacles.

The test is an instantaneous static-world collision/response proof. It is not a rendered first-person session, persistent actor simulation, gravity model, zero-G maneuvering system, or live moving-vessel integration.

## Explicit limits and next gates

Physics 5204–5206 currently supports only an AABB visitor against immutable static AABB obstacles, translational sweeps, one unambiguous impact plane, and at most one verified tangential continuation. Initial overlap, ambiguous corners, secondary impacts, arbitrary capsule/mesh shapes, stairs/ladders, moving obstacles, rotation, and a general character controller remain unsupported.

The deck frame maps arrangement coordinates into one fixed axis-aligned Physics query frame. It does not apply the tug's changing rigid-body pose. A host must not use this snapshot as world-space collision geometry for an arbitrarily rotating/moving tug without a separately validated local-frame or moving-world transform contract. The current proof is therefore stationary-frame geometry only; it does not establish that a player coasts with, inherits angular velocity from, or remains physically attached to a moving vessel.

Grounding is deliberately not part of this zero-assumption collision adapter. The tug does not assume artificial gravity. The 0.1 m clearance is a test-fixture free-drift condition, not a general movement policy. Handholds, restraint/boot attachment, free-drift kinematics, and vessel-relative inertial behavior need their own explicit Physics/host contracts. Physics #73 remains the separate review gate for an instantaneous support/grounding observation where a supported gravity/contact model is actually needed.
