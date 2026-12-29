# Vessel Coolant Loop Runtime

## Purpose

The coolant loop is a revision-pinned ShipBuilder subsystem that couples an authored hot-side thermal body to a coolant thermal body through the pinned Physics conduction primitive. It is an ideal forced-circulation heat-exchanger model, not a fluid solver.

## Ownership and contract

- ShipBuilder owns loop identity, vessel/design/arrangement/profile revisions, the installed pump-load identity, exchanger configuration, immutable host state and observations.
- Physics owns the lumped thermal state, bounded conduction transfer and closed two-body sensible-energy audit.
- The host owns logical ticks, interval duration, persistence, state commits and command authorization.
- The electrical runtime owns the pump's electrical switch observation. The pump command and the installed electrical load must agree in the same observation.

The pump starts stopped. A host may issue Running, Stopped or Faulted through an optimistic-concurrency command. A running pump requires its named electrical load to be enabled. A stopped or faulted pump requires that load to be disabled. A mismatch fails closed; it is not silently reconciled.

## One host interval

For a running pump, VesselCoolantLoopRuntime.Advance calls Physics ThermalConduction.Transfer with the current hot-side and coolant LumpedThermalState, declared MaterialPropertyDefinition, exchanger area, wall conduction-path thickness and the exact host interval. The returned states replace both thermal bodies in the proposed immutable state. The Physics energy-balance observation is included in the runtime observation.

For a stopped or faulted pump, the ideal forced-circulation coupling is disabled and neither thermal body changes. The host still receives a tick observation and a new loop-state revision. The caller commits the returned state; ShipBuilder does not mutate stored state.

The conduction primitive rejects an interval that would reverse the two bodies' temperature ordering. The host should reduce its interval rather than bypassing that limit.

## Material evidence

The exchanger conductivity is a MaterialPropertyDefinition with property ID thermal-conductivity, unit W/(m*K), temperature validity conditions in kelvin, evidence status and source/version metadata. Illustrative values in tests are explicitly fixtures, not engineering recommendations. Real vessel design must supply sourced or measured material evidence and a valid temperature range.

## Deliberate limits

This version does not calculate coolant mass flow, pump curves, pressure drop, pressure, cavitation, fluid velocity, Reynolds number, distributed pipe losses, wall thermal mass, fouling, phase change or temperature-dependent properties. It does not claim that coolant is transported at a specified kg/s. Pump electrical demand is represented by the installed electrical load; electrical power is not converted into pump heat or mechanical fluid work by this model.

This loop is a first bounded integration point, not a complete shipboard thermal-management system. The host-level `VesselThermalPlantRuntime` now coordinates the coolant, generator/electrical and radiator observations on one common vessel snapshot and logical interval. That coordination is transactional and same-tick only: it does not connect the coolant body to the radiator or generator, route coolant through a physical circuit, or transfer coolant heat into radiator rejection. Those physical links remain absent until ShipBuilder has authored and validated explicit compatible thermal ports and connections, and the participating runtime models consume those connections. No topology or heat-transfer path is inferred from component installation alone.

## Tests

The runtime tests cover:
- Pump-on Physics conduction and closed energy balance.
- Pump-off and pump-fault no-transfer behavior.
- Electrical switch/pump command mismatch rejection.
- Optimistic state revision and profile pin mismatch.
- Invalid conductivity metadata and invalid host interval.
