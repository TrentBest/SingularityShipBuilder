# Interior wall collision projection

The first geometry projection is intentionally narrow: `InteriorWallObstacleSnapshotBuilder` converts one deck's authored compartment boundary edges into immutable Physics `StaticAabbObstacle` records.

## Preconditions

- The arrangement passes `InteriorArrangementValidator`.
- The selected deck exists and has a `DeckPhysicsFrame` with a positive `PlanUnitsToMetres` scale.
- The deck has an explicit positive `DeckCollisionProfile.WallThicknessMeters`.
- Every projected boundary edge is non-zero and axis-aligned in arrangement-plan coordinates.
- Shared edges must have exactly matching endpoints in v1. Partial collinear overlaps/T-junction segmentation fail closed rather than emitting duplicate overlapping obstacles.
- Every opening touching the selected deck pins the exact boundary edge for each compartment endpoint. A two-compartment opening must identify the same shared edge from both sides.
- Opening clear width is converted from metres through the authored plan scale and must fit the selected edge; opening elevation and clear height must fit the wall.

## Snapshot contract

The result is pinned to vessel identity/revision, interior-arrangement revision, and deck identity. Shared edges with identical endpoints are canonicalized and emitted once. Each wall is represented by an axis-aligned box centred on its authored boundary, using half the explicitly authored wall thickness on each side. Openings split the wall into side, lower, and upper solids; overlapping openings are rejected. Obstacle IDs are deterministic from edge coordinates and segment order.

The projection fails closed for missing frame/profile, unpinned or mismatched openings, cross-deck openings, angled boundaries, inconsistent shared-wall heights, partially overlapping collinear edges, or overlapping cutouts. It does not guess a wall orientation or approximate a diagonal edge.

## Explicit limits

This increment emits **walls only**. It does not emit floor or ceiling slabs, structural framing, per-boundary material/thickness variation, doors or hatch leaves, moving-vessel transforms, actor bounds, Physics movement, or collision response. The profile's floor/ceiling slab dimensions are retained as authored construction inputs for later increments, not silently repurposed here.

Physics owns the static obstacle and swept-query contracts. ShipBuilder owns the deterministic projection from its revisioned arrangement. The snapshot is not a character controller: initial-overlap recovery, locomotion, support, and movement response remain Physics/host responsibilities.


## Floor and ceiling slab projection

`InteriorDeckSlabObstacleSnapshotBuilder` separately projects compartment-defined floor and ceiling slab volumes into immutable Physics static AABBs. It requires the same explicit deck Physics frame/scale and positive authored floor/ceiling slab thicknesses. Orthogonal simple footprints are decomposed by plan-coordinate scan bands into non-overlapping rectangles; each rectangle produces one floor and one ceiling obstacle with deterministic compartment-scoped IDs. The snapshot pins vessel identity/revision, arrangement revision, and deck identity.

This projection uses only the authored compartment footprints. It does not infer a larger continuous deck plate, structural framing, floor penetrations, doors/hatch leaves, or a vessel transform. Angled footprints and vertical access/cross-deck openings (stairs, ladders, lifts) fail closed until their exact slab cutout geometry is authored. Wall and slab projections remain separate immutable snapshots; a later composition step must verify matching vessel/design/arrangement/deck pins before combining them.


## Revision-matched obstacle composition

`InteriorCollisionObstacleSnapshotComposer` combines the wall-only and deck-slab-only snapshots without changing their geometry. It requires exact agreement on vessel identity, vessel-design revision, interior-arrangement revision, and deck identity; duplicate obstacle IDs reject composition. The result records source wall/slab counts and exposes one immutable obstacle list. A caller must regenerate both source snapshots after any arrangement revision rather than mixing stale geometry.


## Authored utility tug reference fixture

The [Utility Tug Interior Collision Export sample](../samples/UtilityTugInteriorCollisionExport/README.md) provides a compact six-compartment main-deck layout: flight deck, operations/prospecting, engineering, industrial work bay, crew support, and airlock/EVA staging. It includes seven internal door openings, one exterior hatch, and six crew stations. The sample validates the arrangement, creates the wall and slab snapshots, composes them against exact source pins, and emits a deterministic JSON artifact. CI uploads it as `utility-tug-interior-collision`.

The fixture is synthetic authored geometry, not a measured vessel or a live physical simulation. It is a concrete static-obstacle handoff for a future Visualize/host interior visitor; movement, grounding, moving-vessel transforms, and collision response remain outside this sample.


## Generator cold-side heat and ideal radiator boundary

`VesselThermalRadiatorRuntime` compares the Physics `ThermalPowerConversionObservation.RejectedThermalEnergyJoules` with an explicitly authored radiator surface using Physics `ThermalRadiation.CalculateParallelSurfaceExchange`. Both inputs are pinned to the same vessel design and interior-arrangement revisions. The host supplies the logical tick and interval.

The reference fixture uses a 300 K, 0.85-emissivity, 20 m² radiator surface against a 3 K ideal blackbody space reference. With the declared 10 kW heat input and 900 K / 300 K reservoirs, Physics reports approximately 7.33 kW of rejected thermal power; the idealized panel has sufficient calculated radiative rejection for that interval.

This is deliberately a boundary-capacity comparison, not a radiator simulation. The Physics radiation provider assumes two large parallel diffuse-gray surfaces with view factor one. The second surface is an ideal blackbody reference. Surface temperature is held at the authored value for each observation. The calculation does not model finite panel view factors, attitude, shadowing/occlusion, panel temperature evolution, radiator deployment, coolant/working-fluid flow, pumps, thermal storage, or heat transfer into vessel structure. It does not claim that generator shaft energy not delivered electrically becomes heat; only the Physics conversion's explicit rejected-thermal-energy field is counted.

An insufficient radiator reports positive unrejected heat for the interval; a colder panel facing a warmer reference reports net radiative heat gain. Neither result advances time or mutates a persistent thermal state. A future dynamic thermal loop must model and validate those state transitions explicitly.
