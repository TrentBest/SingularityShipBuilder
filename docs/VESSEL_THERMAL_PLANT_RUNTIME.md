# Vessel Thermal Plant Runtime

## Purpose

VesselThermalPlantRuntime coordinates the currently modeled electrical generator, coolant-loop and radiator branches on one host-owned vessel snapshot and one logical interval. It creates one electrical observation, then supplies that exact observation to both thermal branches.

## Host transaction

The host supplies the current immutable electrical, coolant and radiator states; their profiles and model; expected state revisions; a logical tick; and a positive finite interval. The coordinator:

1. Observes the electrical system once, using the current radiator-body temperature as the generator cold-side input.
2. Advances the coolant loop against that exact electrical observation, including the pump-load switch state.
3. Advances the radiator against that same electrical observation and its Physics rejected-heat ledger.
4. Verifies that all three observations share the exact logical tick and interval.
5. Returns all proposed states and observations together.

If any branch rejects its inputs, the coordinator returns no tick and no proposed state bundle. The host must commit all returned states together or commit none. This is an immutable proposal; it does not persist state, own a clock, authorize commands or mutate a store.

## Physical boundaries

This is a coordinator, not a new thermal solver. Physics remains authoritative for conduction, thermal power conversion and radiation. ShipBuilder owns the vessel-specific profiles, revision pins and state coordination.

The coolant loop transfers energy between its declared hot-side and coolant lumped bodies. The generator's rejected heat enters the radiator body, and the radiator temperature feeds the generator cold-side input. The current models do **not** declare a physical connection from the coolant body to the radiator or from the coolant body to the generator. The coordinator does not invent one, and it does not claim that the coolant loop is the generator's heat-rejection circuit.

A later engineering step must author and validate the actual plant topology and heat-exchanger interfaces before those domains can be physically coupled. Until then, the coordinator provides same-tick orchestration and transactional consistency for the existing independent branches.

## Tests

- All three branches advance from one electrical observation on one host tick and interval.
- Pump electrical state is checked by the coolant runtime against that observation.
- Radiator uses the same generator conversion ledger and cold-side temperature.
- Cross-snapshot and stale electrical state revisions fail closed with no proposed tick.

## Installed equipment identity boundary

The coordinated thermal-plant runtime now requires each modeled major assembly to bind to
exactly one installed ShipDesign component slot:

- The thermal generator binds to a Power component slot.
- The coolant exchanger binds to a Utility component slot.
- The radiator assembly binds to a Utility component slot.

A missing slot reference, an unresolved or multiply-used slot, or an incompatible component
category fails the plant tick before any branch proposal is returned. These references are
slot identities, not a claim that the component definition contains a detailed physical
generator, exchanger, or radiator model. The coolant pump now has two independent references: its electrical-load identity, which
proves it is powered by the modeled bus, and its installed Utility component slot, which
proves a physical pump assembly is present in the vessel inventory. The two identities are
validated independently; neither is inferred from the other.

The standalone branch runtimes remain useful for isolated subsystem tests and do not
independently require the coordinated plant's installed-equipment binding contract.
