# Utility tug interior collision fixture

This sample authors a compact, six-compartment utility-tug main deck and exports the validated static obstacle geometry produced by the ShipBuilder arrangement pipeline.

The synthetic layout contains the flight deck, operations/prospecting, engineering, industrial work bay, crew support, and airlock/EVA staging. It authors seven internal door openings, one exterior hatch, and six crew stations. The exporter validates the arrangement, builds wall obstacles, builds floor/ceiling slab obstacles, and composes them only when all source revision pins match.

Run:

```sh
dotnet run --project samples/UtilityTugInteriorCollisionExport/UtilityTugInteriorCollisionExport.csproj -- artifacts/utility-tug-interior-collision.json
```

The JSON is a deterministic authored-geometry fixture, not live telemetry or an executed physical simulation. It contains static Physics `StaticAabbObstacle` bounds and explicit limitations. It does not implement actor locomotion, grounding, collision response, moving-vessel transforms, vertical ladder/stair openings, or a character controller.
