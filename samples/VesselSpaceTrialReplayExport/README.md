# Vessel Space-Trial Replay Export

This .NET 10 sample generates a deterministic, versioned replay fixture using the actual ShipBuilder `VesselSpaceTrialRunner` and its pinned Workshop Physics source dependency.

## Run

```sh
dotnet run --project samples/VesselSpaceTrialReplayExport/VesselSpaceTrialReplayExport.csproj -- artifacts/vessel-space-trial-replay.json
```

The output schema is `singularity.shipbuilder.space-trial-replay.v1`. It includes exact design, propulsion, trial-profile and Physics source pins, explicit environment/gravity, initial and achieved body-origin states, and every fixed-step force/state record.

## Honest boundary

All values in this sample are illustrative software-fixture inputs. The fighter is a visual-blockout identity, not an engineered vehicle specification. The component identity is explicitly exported with `geometryStatus: not-provided`; this sample does not supply a hull mesh, real mass properties, verified propulsion performance, structural adequacy, aerodynamic lift, fuel depletion, per-engine moments, collision, docking or landing.

The sample uses the same Physics source SHA as ShipBuilder CI and does not add or update NuGet packages.