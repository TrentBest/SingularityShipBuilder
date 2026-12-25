# Asteroid Survey Replay Export

This .NET 10 sample runs two distinct paths against the exact Physics source revision pinned by CI:

1. ShipBuilder's deterministic scan-acquisition boundary exports a versioned survey document:
   `singularity.shipbuilder.asteroid-survey.v1`.
2. ShipBuilder's Physics material probe calls the Physics-owned `GeologicalVoxelVolumeRevision3d.QueryMaterialAt` API and exports direct world-state observations.

## Run

```sh
dotnet run --project samples/AsteroidSurveyReplayExport/AsteroidSurveyReplayExport.csproj -- artifacts/asteroid-survey-replay.json artifacts/asteroid-physics-material-observations.json
```

The survey fixture deliberately includes all three reading dispositions:

- **Measured** reflectance with a declared unit and evidence reference.
- **Estimated** resource signature with explicit confidence.
- **Unknown** bulk density with no numeric value or confidence.

The Physics observation fixture creates one occupied voxel with caller-defined material ID 17 and geological provenance, then queries both that voxel and an adjacent absent voxel. The output preserves Physics dataset/revision, source commit, coordinate frame, units, material-catalogue identity, query status, material ID and formation provenance. The absent voxel remains **Unknown** because the revision declares no complete classification coverage.

## Provenance and honest boundaries

The scan readings and Physics voxel volume are explicitly synthetic fixtures. Unlike the survey-reading references, the two material observations are produced by calling the actual Physics query API from the exact source commit pinned by CI. This proves the ShipBuilder-to-Physics source integration and preserves the Physics query's result; it does **not** simulate a sensor, perform a spectral assay, infer composition/density/mass/value, or establish physical properties from material ID 17.

The explicit asteroid-to-Physics-volume binding is supplied by the world owner and validated against asteroid identity/revisions, Physics dataset/revision, source commit, coordinate frame and unit. It is not guessed from matching numbers or visual geometry.

The sample adds no package dependencies and does not publish NuGet packages.
