# Shipbuilding Domain Model

## Design is not a vessel

A `ShipDesign` is a revisioned engineering definition. A completed vessel is a separate lifecycle entity that must be created only after a construction order reaches completion. Editing a design creates a new revision; it must not silently rewrite an order already referencing an earlier revision.

## Component specifications

A `ComponentDefinition` describes reusable engineering facts:

- mass in kilograms
- electrical demand and generation in kilowatts
- thrust in kilonewtons
- fuel capacity in kilograms
- manufacturing work in hours
- resource quantities keyed by explicit resource identity
- declared capabilities and compatible slot types

These are intentionally explicit units. Future extensions should use typed quantities and validated unit conversion rather than ambiguous floating-point fields.

An `InstalledComponent` is an instance of a definition at a named slot. The same definition may be installed multiple times; each installation retains its own slot identity and quantity.

## Derived capabilities

A capability is not inferred from a marketing label or ship class. It is derived from the set of capabilities declared by installed, validated component definitions. Future capability rules may express prerequisites and combinations (for example, a drive, power source, thermal management, and navigation package together enabling a travel mode). Such rules must remain explainable and testable.

## Shipyard boundary

A `Shipyard` is an independent production facility. It owns its own identity, inventory snapshot, manufacturing-process availability, and work capacity. A station is not implicitly a shipyard. Shuttle transport, storage, and inter-facility logistics are separate domain concerns.

A design can be structurally valid but not buildable at a particular shipyard. Construction planning evaluates a design against a facility's resources and capacity without mutating inventory.

## Construction and time

Construction duration is calculated from manufacturing work and the facility's available work-hours per simulation-hour. The planner is deterministic: it accepts explicit inputs and does not read wall-clock time.

The planner currently produces an estimate and blockers. It does not yet reserve/consume resources, schedule work packages, model workforce shifts, or create a completed vessel. Those are explicit next implementation gates, not implied capabilities.

## Provenance

Stable design identity and revision are carried into every construction plan. Future production orders and completed vessels must retain the exact design revision, component-definition revisions, resource lots, facility, and completion evidence used to create them.
