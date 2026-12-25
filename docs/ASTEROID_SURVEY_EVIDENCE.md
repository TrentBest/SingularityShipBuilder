# Asteroid Survey Evidence

ShipBuilder now defines a versioned evidence envelope for an asteroid survey. It records what a sensor operation reports without inventing the sensor model or the asteroid's physical properties.

## Source and operation pins

Each survey identifies:

- Scan operation identity and revision.
- Survey identity and revision.
- Asteroid identity and source revision.
- Geometry revision observed by the scan.
- Exact Physics source commit SHA.
- Coordinate-frame identity and spatial unit.
- Sensor-configuration identity and revision.
- UTC start and completion timestamps.

A survey is stale when its asteroid, geometry, Physics source, coordinate frame, spatial unit or sensor-configuration revision no longer matches the current target. `AsteroidSurveyEvidenceValidator.ValidateAgainstCurrentSource` performs that comparison and rejects stale evidence before a consumer accepts it.

## Reading semantics

Each reading has a stable signal identifier, explicit unit, evidence reference and one disposition:

- **Measured** — a finite numeric value directly reported by the declared source. Measurement uncertainty is not represented as confidence.
- **Estimated** — a finite numeric value and a confidence in the closed interval [0,1].
- **Unknown** — no numeric value and no confidence. Unknown is a first-class result, not zero.

The first contract intentionally does not prescribe mineral names, spectral bands, density, grade, mass, recoverable quantity or price. A producer may add signal identifiers only when its sensor/model and evidence support them. Appearance, procedural texture and a material identifier alone are not evidence of composition.

## Serialization

AsteroidSurveySerializer emits the schema singularity.shipbuilder.asteroid-survey.v1 with camel-case JSON and string enum values. It validates the evidence before serialization and snapshots the readings collection for the handoff.

## Boundary

This is a domain evidence contract, not a sensor simulator, Physics query implementation, asteroid material model, valuation engine or wallet. It does not generate scan results or mint fictional currency. Physics remains authoritative for asteroid state and supported physical observations; Visualize presents the result; Economy owns quotes and settlement. A scan may support a discovery quote, but recovery payout requires accepted delivered material under Economy's rules.

The sample values in AsteroidSurveyEvidenceTests are explicitly test fixtures, not measured asteroid data.

## Revisioned sensor-suite declarations

A vessel's asteroid-survey sensor suite is represented by a revisioned
`AsteroidSurveySensorConfiguration`. It pins the configuration identity and
revision to the exact vessel-design identity and revision that installs it.

Each declared capability identifies a stable signal, its output unit, and a
capability-evidence reference. Validation rejects duplicate or incomplete
capabilities. A current-design check rejects a suite when the vessel design has
advanced beyond the revision against which it was configured.

`AsteroidSurveySensorConfigurationValidator.ValidateSurvey` verifies that a
survey uses the exact configuration identity/revision and that every reported
signal and unit is declared by that suite. Unsupported signals, mismatched
units, and stale configuration pins fail closed.

This is a declaration and compatibility contract only. It does not simulate
sensor hardware, generate readings, infer composition, or establish that a
capability is physically realized beyond its referenced evidence.
