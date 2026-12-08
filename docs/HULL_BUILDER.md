# Hull Builder — first bounded capability

The first Hull Builder slice records revisioned principal dimensions for marine vessels:

- arrangement: monohull, catamaran, trimaran or multihull
- hull count
- length overall and beam overall in metres
- optional design draft in metres
- optional stable structural-material reference

The analyzer checks input consistency and reports the length-to-beam ratio as a geometric descriptor. It does **not** calculate displacement, centre of buoyancy, righting arms, metacentric height, resistance, seakeeping, scantlings, laminate schedules, slamming loads or structural safety.

A hull definition is one subsystem of a vessel design. It is not the entire ship and must not be conflated with a render mesh. Detailed geometry and structural topology will need explicit, versioned representations and physics-backed validation.

The material reference is deliberately only an identifier. The Physics repository owns material-property definitions, evidence status, units, source/version and validity conditions. Ship Builder must consume those records through a future explicit integration contract rather than inventing a parallel material catalogue.

## Next hull-builder layers

1. Principal arrangement and dimensions (implemented).
2. Compartment/deck/appendage layout and geometric topology.
3. Material assignment with sourced property records and environmental validity.
4. Structural members, panels, joints, load paths and load cases.
5. Hydrostatics, intact/damaged stability and loading conditions.
6. Hydrodynamics, resistance, propulsion interaction and seakeeping.
7. Manufacturing definition, inspection and traceable evidence.

Each layer must identify its assumptions, missing inputs, valid operating envelope and evidence. A completed geometry model is not automatically a safe hull.
