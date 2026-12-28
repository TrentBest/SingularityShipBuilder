# Vessel electrical runtime

The first ShipBuilder electrical runtime is a revision-pinned adapter over the Physics ideal DC electrical grid. It gives the tug a real, switchable electrical load ledger without adding a second Ohm's-law implementation to ShipBuilder.

## Ownership and contract

- ShipBuilder owns the installed bus definition, equipment/load identities, compartment associations, nominal kW ratings, startup switch state, vessel/design/arrangement pins, and immutable switch-state revisions.
- Physics owns the electrical calculation. The adapter maps each nominal kW load to an equivalent resistance at the authored bus voltage and calls the exact pinned Physics ElectricalGrid observation.
- A host may switch an installed load with an expected state revision. A stale command is rejected; an idempotent command does not invent a new revision.
- Observe receives the host logical tick and echoes it in the result. It does not advance time or store authoritative world state.
- The result exposes per-load current/power, aggregate demand, remaining capacity, and overload status. Overload is evidence, not automatic load shedding.

## Deliberate v1 boundary

This is one ideal fixed-voltage DC bus with resistive-equivalent loads. It is suitable for an initial control/monitoring loop, not a complete ship electrical plant. It does not model:
- battery energy, state of charge, charge/discharge limits, or bus transients;
- generator startup, governor/alternator dynamics, voltage sag, short circuits, breakers, protection coordination, or automatic load shedding;
- AC three-phase systems, converters, switching harmonics, or constant-power electronic loads;
- wiring topology, cable resistance/voltage drop, fault propagation, or thermal effects;
- propulsion thrust response, life-support process behavior, or independent equipment simulation.

Loads are pinned to compartments in the exact interior arrangement revision. The runtime rejects stale design/arrangement/model state rather than applying a switch to a different installed layout.

## Deterministic fixture

The focused test fixture uses a 120 V DC bus with 2.0 kW declared generation capacity:
- life support: 0.6 kW, enabled at startup;
- navigation: 0.4 kW, enabled at startup;
- cargo handling: 1.2 kW, disabled at startup.

Startup demand is 1.0 kW. Enabling cargo handling raises demand to 2.2 kW and reports a 0.2 kW overload. Disabling it restores the 1.0 kW demand. These values are analytical Physics grid observations, not measured ship telemetry.
