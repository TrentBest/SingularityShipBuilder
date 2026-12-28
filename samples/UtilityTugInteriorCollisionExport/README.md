# Utility tug interior collision fixture

This sample authors a compact, six-compartment utility-tug main deck and exports the validated static obstacle geometry produced by the ShipBuilder arrangement pipeline.

The synthetic layout contains the flight deck, operations/prospecting, engineering, industrial work bay, crew support, and airlock/EVA staging. It authors seven internal door openings, one exterior hatch, and six crew stations. The exporter validates the arrangement, builds wall obstacles, builds floor/ceiling slab obstacles, and composes them only when all source revision pins match.

Run:

```sh
dotnet run --project samples/UtilityTugInteriorCollisionExport/UtilityTugInteriorCollisionExport.csproj -- artifacts/utility-tug-interior-collision.json
```

The JSON is a deterministic authored-geometry fixture plus two executed Physics static-AABB visitor responses: a 0.5 m × 1.7 m × 0.5 m proxy floating 0.1 m above the deck crosses an authored 0.9 m doorway, then is stopped by an unopened hull boundary. The response is pinned to the exact Physics source revision used by CI. A negative test also records that exact floor contact is not a supported horizontal-walking mode in the current Physics AABB response. This is not live telemetry, a persistent actor simulation, or a character controller; it does not implement actor-state commit, moving-vessel transforms, gravity/grounding, zero-G maneuvering, or vertical ladder/stair openings.
