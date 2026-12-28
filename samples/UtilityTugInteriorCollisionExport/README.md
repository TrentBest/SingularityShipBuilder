# Utility tug interior collision fixture

This sample authors a compact, six-compartment utility-tug main deck and exports the validated static obstacle geometry produced by the ShipBuilder arrangement pipeline.

The synthetic layout contains the flight deck, operations/prospecting, engineering, industrial work bay, crew support, and airlock/EVA staging. It authors seven internal door openings, one exterior hatch, and six crew stations. The exporter validates the arrangement, builds wall obstacles, builds floor/ceiling slab obstacles, and composes them only when all source revision pins match.

Run:

```sh
dotnet run --project samples/UtilityTugInteriorCollisionExport/UtilityTugInteriorCollisionExport.csproj -- artifacts/utility-tug-interior-collision.json
```

The JSON is a deterministic authored-geometry fixture, two executed Physics static-AABB visitor responses, and a revision-pinned ideal DC-bus switch scenario: a 0.5 m × 1.7 m × 0.5 m proxy floating 0.1 m above the deck crosses an authored 0.9 m doorway, then is stopped by an unopened hull boundary. The response is pinned to the exact Physics source revision used by CI. A negative test also records that exact floor contact is not a supported horizontal-walking mode in the current Physics AABB response. The electrical scenario starts at 1.6 kW on a 2.4 kW available / 2.5 kW nameplate, 120 V bus, reports overload at 2.8 kW when cargo handling is enabled, and returns to 1.6 kW when isolated. It uses the pinned Physics ElectricalGrid calculation and a declared 10 kW thermal input converted through Physics ThermalPowerConversion (900 K hot reservoir, 300 K cold reservoir, 0.4 Carnot-limit fraction, 0.9 generator efficiency) to 2.4 kW electrical output. The fixture also compares the conversion's 7.33 kW rejected heat with a declared 20 m², 300 K, 0.85-emissivity radiator surface facing a 3 K ideal blackbody space reference using Physics ThermalRadiation; the idealized surface rejects enough heat for that single interval. This is a fixed-temperature, parallel-surface boundary comparison, not a dynamic radiator, coolant loop, or thermal storage model. The electrical calculation remains an ideal fixed-voltage resistive-load and bounded energy-conversion ledger, not a reactor, turbine cycle, battery, dynamic generator, breaker, or load-shedding model. This is not live telemetry, a persistent actor simulation, or a character controller; it does not implement actor-state commit, moving-vessel transforms, gravity/grounding, zero-G maneuvering, or vertical ladder/stair openings.
