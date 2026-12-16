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

## Design room: the shipyard command center

The primary Pages experience is a working orbital shipyard design room. The visitor arrives at a panoramic design chamber with the vessel visible in its dry dock and functional display banks arranged around the room. Displays are grouped by design responsibility: mission/intent, hull, structure/materials, propulsion, power/energy, interior arrangement, crew/cargo/life support, manufacturing/logistics, and analysis/evidence. Each group should expose controls and records owned by the corresponding domain slice, not a generic dashboard of decorative widgets.

The central vessel manifestation follows the accepted design revision. For example, changing from a conventional drive to ion propulsion must update the installed propulsion records and the shipyard projection together. Ship Builder now has a revision-bound propulsion model that can report each installed unit's technology, mass, declared thrust, power demand, propellant identity and mass-flow input, plus derived specific impulse where appropriate. Technology-specific input validation requires power and propellant flow for ion/Hall/MPD thrusters, power for electric propellers, and propellant flow for chemical rockets. It does not yet calculate delta-v, acceleration, efficiency, range, endurance, thermal behavior or flight dynamics; those must not appear as verified outputs.

The visitor can leave the design room, enter the vessel, select a deck or room, and access a context-sensitive control group for that volume. A room selection must remain the same stable domain identity across plan, elevation, section, 3D and walkthrough views. A local edit is an explicit proposal to Ship Builder; accepted edits create a new design revision and refresh all projections. Do not simulate an interactive walkthrough or room-specific equipment that the underlying geometry and interaction contracts do not yet support.

The complete visitor-facing direction, display groups, ownership boundaries, evidence labels and Pages readiness sequence are maintained in [Orbital Shipyard Design Room](DESIGN_ROOM_EXPERIENCE.md).

## Structural station: make the evidence visible

The structural station should expose real Ship Builder records rather than inventing a stress-analysis dashboard. A visitor should be able to select a keel girder or frame, inspect its endpoint nodes and coordinate frame, view its external section/material references, then open the member's resolved geometric section-property record through the exact revisioned StructuralSectionCatalogue. The new StructuralMaterialEvidenceSet can show the exact Physics material/profile version and source commit, plus its property facts, including units, conditions, uncertainty, evidence class and source provenance; explicit unknown/unreported states must remain visible rather than being shown as zero. A neighboring load-case display can show nodal force and moment inputs with units and evidence origins. This is evidence inspection, not a strength calculation.

The interaction should visually distinguish:
- authored topology and dimensions
- imported or assumed section-property values and their source
- input consistency checks that have actually run
- unresolved catalogue/material references
- Physics profile versions, evidence status and unavailable property states
- analysis results that do not yet exist

Current section inputs include cross-sectional area, two second moments of area and a torsional constant. They are not a stress, resistance, buckling, fatigue or safety result. The current validator does not derive section properties from a profile sketch or resolve member references automatically. The latest structural input slice also records revision-pinned nodal fixed/prescribed constraints, linear combinations of named load cases with explicit factors, and idealized member-end release declarations. A visitor can inspect which nodal degrees of freedom are restrained, which member-end degrees of freedom are released, and which load cases contribute to a named combination. The current analysis-input manifest now pins the exact model, section, material, support, load-combination, member-end release and coordinate-frame revisions, and reruns the corresponding input validators. Coordinate-frame records define a vessel-rooted hierarchy with metre translations and normalized quaternion rotations; the validator checks parent resolution, cycles, root connectivity and node/load frame references. The resolver composes a frame chain and converts individual points, free vectors and nodal force/moment components into vessel-root coordinates. Force and moment components are rotated without applying translation; nodal moments retain their original physical reference node. It does not yet normalize member/panel geometry or transform boundary-condition degrees of freedom, so the visitor display must not suggest that the complete structural model has been converted between frames. The UI can present this as a coherent revision-pinned authoring-input snapshot, while clearly distinguishing it from a solver request, connection constitutive model, stability assessment or solved response. The display must not imply that connection behavior, constraint adequacy, a classification-standard combination, a stable structure, solver compatibility or a solved response has been established. This distinction is part of the experience: visitors see engineering discipline, not a fabricated green "safe" badge.

## BLACKOUT PROTOCOL vessel-design collaboration

The first requested player-carrier and hostile-vessel pair is not yet a source-backed design package. Existing ShipDesign, HullDefinition, InteriorArrangement, StructuralModel and PropulsionConfiguration records are separately revisioned; the current domain has no aggregate that pins these records together with subsystem requirements, field-level provenance, fictional assumptions, buildability evidence and a distinct damage/access state. Do not present a complete ship, array installation, biological cargo system or imported model until the missing package contract and source artifacts exist. See [BLACKOUT PROTOCOL design gap](BLACKOUT_PROTOCOL_DESIGN_GAP.md).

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

An enormous orbital industrial campus with open dry docks, fabrication halls, material stores, structural test rigs and propulsion test cells. The design room is the main working stage: panoramic shipyard view in front, grouped banks of engineering displays around the room, and an accessible path from each display to the affected ship/room. The visitor can walk around and through vessels as the authoring model gains sufficient geometry and interaction support.

Use the Workshop's Renderer/Visualize stack and semantic GUI contracts; do not build a Unity scene or substitute a static landing page for a working experience.

## Coordination contract

StoryBuilder coordinates narrative canon, continuity and the shared visitor journey. It does not implement vessel engineering or become a second source of design data. Ship Builder supplies source-linked domain records and evidence. The owner has authorized preparation for Pages deployment once the experience genuinely meets its readiness bar. The repository remains private until the owner makes it public and configures Pages; no deployment has been made. The experience must first show the real source-pinned assembly, revision-pinned package/readiness gaps, interactive authoring path and truthful integration status.

## Starbase 01 design-room narrative

Starbase 01 is the first concrete orbital-assembly study. The visitor journey should begin with a distant orbital survey, then enter the Ship Builder engineering room where the candidate assembly hierarchy is inspectable. The central spatial projection may show the authored Visualize blockout, but its labels must distinguish presentation geometry from engineering records.

The engineering console should expose the actual assembly tree (service spine, habitat ring, four docking berths, hangar, industrial modules, solar wings and the navigation-light system (communications and navigation systems are not separate source-backed modules in the current candidate manifest), module status, declared interfaces/attachments, source revision and unresolved inputs. Selecting a module should open its engineering evidence and readiness gaps; it must not invent dimensions, placements, material properties, power values, structural connections or manufacturing quantities.

The visitor can then inspect the buildability boundary: a design composition is not a build plan, an in-progress project or a completed persistent station. Only a later accepted engineering package and build lifecycle may hand off to raWWar's persistent world instance. This gives StoryBuilder a real dramatic arc—survey, inspect, resolve missing engineering, plan, construct, commission—without narrating future stages as already implemented.

StoryBuilder owns the pacing, voice, transitions and shared Workshop continuity. Ship Builder supplies the assembly/readiness data. Visualize renders the read-only spatial projection. raWWar owns the eventual persistent station and construction gameplay. Keep the current scene clearly marked candidate until its canon status is changed by raWWar.

## Engineering package / readiness console

The design room can now describe an `AssemblyEngineeringPackage` as a real manifest concept: exact assembly revision, required disciplines, and source-pinned record revisions for each supplied discipline. For Starbase 01, the visitor-facing console should distinguish the source-backed candidate module tree from the still-unpopulated engineering package. The current package contract can report required hull, interior, structure and propulsion pins as missing; it must not display invented records or claim cross-discipline validation.

The package validator checks reference shape and consistency, not the contents of remote records. A future integrated validation station must resolve each exact source revision, invoke the owning discipline validator and display the resulting evidence independently. Keep that limitation visible in the experience.
