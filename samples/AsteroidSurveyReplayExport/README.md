# Asteroid Survey Replay Export

This .NET 10 sample runs the actual ShipBuilder scan-acquisition boundary and exports a versioned JSON survey document:

`singularity.shipbuilder.asteroid-survey.v1`.

## Run

```sh
dotnet run --project samples/AsteroidSurveyReplayExport/AsteroidSurveyReplayExport.csproj -- artifacts/asteroid-survey-replay.json
```

The fixture deliberately includes all three reading dispositions:

- **Measured** reflectance with a declared unit and evidence reference.
- **Estimated** resource signature with explicit confidence.
- **Unknown** bulk density with no numeric value or confidence.

The export pins asteroid identity/revision, geometry revision, the Physics source commit, coordinate frame and spatial unit, vessel design and sensor configuration revisions, operation/survey identities and UTC acquisition interval. The scan operation validates the installed sensor declaration and rejects stale source/design pins before serialization.

## Honest boundary

Every reading and capability reference in this sample is synthetic and explicitly names the fixture. The Physics SHA is a source pin for the fixture's declared provenance; it does **not** mean Physics produced these sensor observations. This sample does not simulate a sensor, raycast, infer composition/density/mass/value, or mutate asteroid geometry. Replace the fixture observation producer with a supported host/Physics observation path before presenting readings as live measurements.

The sample adds no package dependencies and does not publish NuGet packages.
