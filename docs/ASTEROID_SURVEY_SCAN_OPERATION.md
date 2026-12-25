# Asteroid Survey Scan Operation

## Acquisition boundary

\`AsteroidSurveyScanOperation.Acquire\` is the deterministic command boundary between a cockpit scan request and the existing \`AsteroidSurveyEvidence\` envelope. The caller supplies the observations produced by the Physics-owned source/adapter; ShipBuilder does not simulate a sensor, query a second asteroid store, or invent readings.

The request pins:
- Scan operation identity and revision.
- Survey identity and revision.
- Exact asteroid and geometry revisions observed.
- Physics source commit, coordinate frame and spatial unit.
- Sensor configuration identity and revision.
- Explicit UTC start/completion timestamps.
- Source-referenced readings with measured/estimated/unknown semantics.

Acquisition verifies the sensor configuration against the current vessel-design identity/revision, checks the observed asteroid/source pins against the currently selected target, validates every signal and unit against the installed sensor suite, and snapshots the readings collection before returning evidence. Any stale, unsupported, malformed or mismatched input fails closed; no partial survey is returned as successful.

## Replay handoff

A successful result is an ordinary \`AsteroidSurveyEvidence\` value and is exported through \`AsteroidSurveySerializer\` using \`singularity.shipbuilder.asteroid-survey.v1\`. The serializer performs its own validation and snapshots the collection for the detached JSON handoff. This is deterministic replay evidence, not a live cockpit integration or a generated Physics observation.

## Tests

The focused tests cover successful acquisition, changed asteroid geometry, a stale vessel-design pin, unsupported signals, unit mismatch and immutable collection handoff. Test fixture values are explicitly synthetic and do not represent measured asteroid composition or value.

## Still outside this slice

- Sensor hardware simulation or a Physics observation provider.
- Live asteroid-field selection, cockpit controls or target tracking.
- Composition, density, grade, mass, recoverable quantity or valuation inference.
- Mining/ablation geometry mutation, towing, station receiving or currency settlement.
- A rendered visitor scene; Visualize owns that presentation.
