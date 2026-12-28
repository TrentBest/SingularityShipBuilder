# Vessel electrical runtime

The first ShipBuilder electrical runtime is a revision-pinned adapter over the Physics ideal DC electrical grid. It gives the tug a switchable electrical load ledger without adding a second Ohm's-law implementation to ShipBuilder. An optional declared thermal generator profile can feed the bus through Physics ThermalPowerConversion for each host-provided time interval.

## Ownership and contract

- ShipBuilder owns the installed bus definition, equipment/load identities, compartment associations, nominal kW ratings, startup switch state, vessel/design/arrangement pins, and immutable switch-state revisions.
- Physics owns the electrical and thermal conversion calculations. The adapter maps each nominal kW load to an equivalent resistance at the authored bus voltage and calls the exact pinned Physics ElectricalGrid observation. If a thermal generator profile is present, it calls Physics ThermalPowerConversion using the host-provided interval and cold-side reservoir temperature, then limits available bus power by the declared nameplate rating. The host can supply the current revision-pinned radiator body's temperature; the observation records the exact temperature used.
- A host may switch an installed load with an expected state revision. A stale command is rejected; an idempotent command does not invent a new revision.
- Observe receives the host logical tick and echoes it in the result. It does not advance time or store authoritative world state.
- The result exposes per-load current/power, aggregate demand, remaining capacity, and overload status. Overload is evidence, not automatic load shedding.

## Deliberate v1 boundary

This is one ideal fixed-voltage DC bus with resistive-equivalent loads. The optional thermal source is a declared constant heat input passed through the Physics Carnot-bound conversion ledger; it is not a full reactor or engine. It is suitable for an initial control/monitoring loop, not a complete ship electrical plant. It does not model:
- battery energy, state of charge, charge/discharge limits, or bus transients;
- reactor/fuel kinetics, working-fluid states, turbine maps, generator inertia/governor dynamics, coolant flow, or finite-view-factor radiator geometry;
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

Startup demand is 1.6 kW. The sample declares a 10 kW thermal input with a 900 K hot reservoir, 0.4 of the Carnot limit, and 0.9 generator efficiency; the host supplies the current radiator temperature as the cold-side reservoir. Physics reports interval electrical output under the 2.5 kW nameplate limit. The radiator state is advanced independently from the same Physics rejected-heat ledger, and its returned temperature becomes the next tick's cold-side input. Enabling cargo handling raises demand to 2.8 kW and reports a 0.4 kW overload. Disabling it restores the 1.6 kW demand. These are analytical Physics energy/grid observations, not measured ship telemetry.
