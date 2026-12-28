# Vessel thermal radiator state runtime

The utility-tug thermal path now has two deliberately separate contracts:

1. `VesselThermalRadiatorRuntime.Observe` compares a Physics thermal-conversion rejected-heat ledger with an ideal fixed-temperature radiative surface. It is a capacity check, not a dynamic state.
2. `VesselThermalRadiatorStateRuntime` advances an immutable lumped radiator body using Physics `LumpedThermalState` and `ThermalRadiation`. The host commits the returned state and supplies the logical tick.

## State and ownership

The radiator state pins vessel identity/revision, arrangement revision, radiator identity, and its own optimistic-concurrency revision. The body carries mass, temperature, constant specific heat, and reference temperature. Creation rejects invalid pins and thermal properties. Advance rejects stale state revisions, mismatched profile/design/arrangement pins, invalid intervals, and invalid Physics energy inputs.

For each host interval:

- Physics `ThermalPowerConversion` supplies `RejectedThermalEnergyJoules`.
- Physics `ThermalRadiation.CalculateParallelSurfaceExchange` computes signed net radiant power from the current radiator temperature to the declared space reference.
- Radiated energy is signed power multiplied by the host interval. A warmer environment therefore adds heat rather than silently cooling the radiator.
- Net energy into the radiator is rejected generator heat minus signed radiated energy.
- Physics `LumpedThermalState.ApplyNetEnergyTransfer` produces the next temperature. ShipBuilder returns a new state revision and does not mutate or persist it.

The electrical runtime accepts an optional host-supplied cold-reservoir temperature. The utility-tug sample feeds the current radiator-body temperature into each subsequent generator observation. Thus a hotter radiator reduces the thermal conversion efficiency through Physics, and that lower electrical output feeds the next electrical-grid observation.

## Utility-tug fixture

The deterministic fixture uses a 100 kg lumped radiator body with 900 J/(kg·K) specific heat, initially at 300 K, 10 m² exchange area, emissivity 0.85, and a declared 3 K space reference. It advances three 1-second host intervals: startup, cargo handling enabled, and cargo handling isolated. Each tick reports the cold-side temperature used by the generator and the radiator's before/after temperature and energy balance.

These are declared analytical inputs, not measured spacecraft performance.

## Explicit limitations

This is not a complete thermal plant. It does not model coolant/pump flow, working fluid, exchanger walls, panel deployment, radiator attitude or occlusion, finite view factors, thermal gradients, material property variation, phase changes, radiator damage, or a reactor/turbine/generator dynamic model. The parallel gray-surface exchange assumes a transparent gap and view factor one. The lumped body assumes one uniform temperature and constant specific heat. Heat rejected by the generator is routed to this body by the host-level sample coupling; no hidden plant topology is inferred.

## Cross-system host-tick binding

The preferred Advance overload accepts the complete VesselElectricalRuntimeObservation rather than a detached Physics conversion ledger plus separately repeated tick and interval. It requires the electrical observation to pin the same vessel/design/arrangement revisions, carry a positive host interval and Physics thermal conversion, and report the current radiator-body temperature as the cold-side feedback. It derives the radiator tick and interval directly from that observation. This prevents pairing rejected heat from one electrical tick with another tick's radiator state or a mismatched cold-side temperature. The lower-level ledger overload remains available for explicit host integrations that provide equivalent correlation.
