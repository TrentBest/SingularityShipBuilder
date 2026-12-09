# StoryBuilder Experience Brief

**Working title:** The Orbital Shipyards — The Vessel Foundry

**Purpose:** Let visitors experience the act of designing and engineering a vessel, then see how those designs become operational participants in a larger world.

## Experience premise

The visitor arrives at a shipbuilding institution by shuttle. The first area is a working design concourse, not a static catalogue. Three reference vessels are present as inspectable design studies:

- a 20-foot coastal sailboat
- a 35-foot cruising sailboat
- a crewless, data-centre-equipped variant inspired by the MODX 70

The MODX 70 is the identified real-world reference: a 70-foot catamaran with two inflatable, automated, retractable wingsails, electric propulsion, solar generation and hydrogeneration, designed by VPLP. The manufacturer publishes a 21.33 m length, 10 m beam, 2 m draft, two 125 m² wings, 70 m² of solar panels, a 250 kWh battery bank and 2 × (2 × 20 kW) electric motors. The visitor experience must preserve the source revision because older brochures publish different figures. See the [manufacturer's current specifications](https://modx-catamarans.com/en/) and [VPLP design account](https://www.vplp.fr/en/news/modx-70-the-culmination-of-a-revolutionary-design/).

The proposed Ship Builder reference variant is not the production MODX 70. It adds a crewless/autonomous operating requirement and four distributed micro-data-centre spaces, forward and aft on port and starboard. The older manufacturer brochure describes two crew cabins, not four, so the visitor should see this as a layout redesign question. Automated wings and electric propulsion do not establish full autonomy; navigation, collision avoidance, remote supervision, emergency response, communications loss and safe harbor entry remain explicit requirements.

The visitor can approach each vessel, inspect its design intent, and enter focused builder stations: hull, structure/materials, propulsion/energy, controls/autonomy, interiors/payload, manufacturing and operations. Every projection should be tied to an actual record or explicitly labelled as conceptual.

## Visitor journey

1. Shuttle arrival and docking at the independent shipbuilding facility.
2. Walk the vessel gallery and select a reference design.
3. Enter the mission/intent builder and progressively choose a depth of specification.
4. Move through hull, structure, propulsion, energy, control and payload builder stations.
5. Inspect the design's current assumptions, derived properties, unresolved questions and evidence.
6. Compare the design against a specific shipyard's processes, inventory and work capacity.
7. Explore a test range or sea-trial environment once the corresponding physical models and operating loop exist.
8. Transition into fleet-scale experiences only when simulation and authority contracts are implemented.

## Structural station: make the evidence visible

The structural station should expose real Ship Builder records rather than inventing a stress-analysis dashboard. A visitor should be able to select a keel girder or frame, inspect its endpoint nodes and coordinate frame, view its external section/material references, then open the separately revisioned geometric section-property record. A neighboring load-case display can show nodal force and moment inputs with units and evidence origins.

The interaction should visually distinguish:
- authored topology and dimensions
- imported or assumed section-property values and their source
- input consistency checks that have actually run
- unresolved catalogue/material references
- analysis results that do not yet exist

Current section inputs include cross-sectional area, two second moments of area and a torsional constant. They are not a stress, resistance, buckling, fatigue or safety result. The current validator does not derive section properties from a profile sketch or resolve member references automatically. This distinction is part of the experience: visitors see engineering discipline, not a fabricated green "safe" badge.

## Interior arrangement station: make the vessel inhabitable

The first interior-arrangement record now gives the visitor a grounded plan-view station: named decks, compartment floor outlines, declared room purposes, clear heights and dimensioned doors/hatches/passages with explicit connections. The WYSIWYG authoring direction is not a cosmetic room-layout toy. It must let a designer move between deck plans, elevations, sections and 3D views while retaining stable domain identity and exact design revisions.

The station can now truthfully demonstrate basic planar floor-boundary validation, same-deck compartment overlap checks, opening-to-boundary anchoring and graph reachability from exterior openings. It should reveal isolated compartments as a topology observation, not label them as failed escape routes. The station should make it possible to inspect the same compartment from a plan view and a future walk-through projection, select a door and see the spaces it connects, and distinguish authored dimensions from future checks that have not yet been implemented. GUI owns the semantic editing surface and interaction intents; Ship Builder owns accepted domain edits and revisions; Renderer/Visualize own the resulting manifestations. See [WYSIWYG Interior and Vessel Authoring](WYSIWYG_AUTHORING.md) and [GUI editor interaction contract #75](https://github.com/TrentBest/TheSingularityWorkshop.GUI/issues/75).

Do not portray a room as safe, accessible, fire-compliant or habitable merely because a polygon and door have been authored. Those require separate, tested engineering and regulatory checks.

## Narrative / implementation boundary

StoryBuilder owns fictional framing, world history, characters, factions, places and visitor-facing campaign. SingularityShipBuilder owns vessel design intent, engineering rules, subsystem definitions, shipyard model and construction lifecycle.

Physics owns physical solvers and material-property evidence. Renderer owns observer-aware representation. Visualize owns scene projections. GUI owns semantic interface trees. FSM_API/FSM_Execution own workflow execution at their boundaries.

The experience must distinguish:
- verified implementation behavior
- user-specified intent
- imported evidence
- assumptions and derived values
- simulated operational data
- authored fictional context
- future capability concepts

A cinematic may dramatize a warp drive, but the implementation must not claim warp travel is operational until a valid drive specification and capability rule exist.

## Visual direction

An enormous orbital industrial campus with a vessel gallery, open dry docks, fabrication halls, material stores, structural test rigs, propulsion test cells, a sea-trial projection and fleet command spaces. The visitor can walk around and through vessels as the authoring model gains sufficient geometry and interaction support.

Use the Workshop's Renderer/Visualize stack and semantic GUI contracts; do not build a Unity scene or substitute a static landing page for a working experience.

## Coordination contract

StoryBuilder coordinates narrative canon, continuity and the shared visitor journey. It does not implement vessel engineering or become a second source of design data. Ship Builder supplies source-linked domain records and evidence. Pages remain inactive until the owner explicitly activates public deployment.
