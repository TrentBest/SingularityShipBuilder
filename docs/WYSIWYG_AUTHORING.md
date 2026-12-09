# WYSIWYG Interior and Vessel Authoring

## Product objective

SingularityShipBuilder is intended to become a WYSIWYG authoring environment for complicated, inhabitable vessels—not merely a component picker or a hull renderer. A user should be able to create and revise a vessel while seeing the same authoritative design represented as plans, sections, 3D views, subsystem overlays and inspectable records.

The design document remains authoritative. A rendered scene is a projection; dragging a rendered object is an edit request, not permission for the renderer to mutate vessel state.

## Design-room manifestation

The intended visitor experience is a shipyard design room with a central vessel manifestation and grouped functional display banks. Propulsion, hull, structure, power, interior arrangement, manufacturing and analysis displays are projections of domain-owned records; they are not independent UI state. The central shipyard view follows accepted design revisions, and the future interior walkthrough must preserve the same stable compartment/opening identities across plan, elevation, section and 3D views. See [Orbital Shipyard Design Room](DESIGN_ROOM_EXPERIENCE.md) for the visitor journey and presentation boundary.

## First executable authoring slice

The current interior-arrangement model records:

- a stable vessel design identity and exact vessel design revision;
- named deck levels with explicit local coordinate-space identity and elevation in metres;
- compartments with purpose, deck reference, floor-boundary points in that deck's coordinate space, and clear height in metres;
- doors, hatches, passages, stairs, ladders, lifts and service openings with explicit dimensions, position, coordinate space and compartment endpoints (a missing endpoint denotes the exterior);
- an independent arrangement revision.

The validator checks identity, revision, duplicate IDs, deck and compartment references, coordinate-space consistency for compartment boundaries and opening endpoints, boundary point count, non-zero polygon area, proper self-intersection, same-deck interior overlap, opening-to-compartment boundary anchoring, and positive clear dimensions. Shared compartment edges remain valid. These geometric checks are planar and exact-decimal; they are not a general-purpose CAD topology kernel. Openings that span different deck coordinate spaces are rejected until an explicit transform contract exists. It does not claim tolerance-aware CAD geometry, 3D collision, access/egress adequacy, fire safety, habitability, structural integrity or regulatory compliance checks.

## GUI integration contract

The authoring surface consumes the platform-neutral semantic model owned by [TheSingularityWorkshop.GUI](https://github.com/TrentBest/TheSingularityWorkshop.GUI), not a parallel collection of native WPF/HTML controls. The core project pins `TheSingularityWorkshop.GUI.Core` at `0.1.0-alpha.4` and now includes a read-only `InteriorArrangementGuiProjection` that builds a GUI semantic tree from deck, compartment, opening and validation records. This is the first executable GUI consumption point; it is not yet an interactive editor.

The intended flow is:

```text
InteriorArrangement / ShipDesign / StructuralModel
                    |
                    v
          Ship Builder GUI projection
                    |
                    v
       GUI.Core semantic tree + controls
                    |
                    v
       GUI editor interaction intents
                    |
          host validation / authorization
                    |
                    v
      accepted revisioned domain edit
                    |
                    v
     Renderer / Visualize manifestation
```

GUI already provides a recursive immutable `GuiNode` tree, semantic builders, coordinate-space-aware `GuiSpatialPoint`, and lifecycle-based `GuiInteractionIntent` values (select, move, transform, place, remove and activate). Its editor interaction contract is tracked in [GUI issue #75](https://github.com/TrentBest/TheSingularityWorkshop.GUI/issues/75). Ship Builder should consume that contract for selection, drag/transform, placement and removal, and use semantic value controls for property-inspector edits.

The GUI contract is deliberately separate from vessel rules. Ship Builder owns the authoring document, domain validation, revision creation, undo/redo policy, persistence and acceptance/rejection of edits. GUI describes presentation and interaction intent. Renderer/Visualize manifest the selected view; they do not own design state.

The GUI.Core package is consumed at the explicitly pinned prerelease version `0.1.0-alpha.4`; do not float this dependency. The package provides the semantic tree/builders used by the read-only projection. The newer development-branch interaction-intent API is not assumed to exist in that package version; interactive editing must wait for a compatible, verified package contract or an explicitly coordinated source integration.

## WYSIWYG interaction requirements

A complete authoring workflow must eventually support:

1. Select a deck, compartment, opening, component, structural member or panel by stable domain identity.
2. Drag, move, rotate, resize and place through explicit coordinate-space-aware interaction lifecycles.
3. Edit exact numeric dimensions and constraints in a property inspector; graphical manipulation must not be the only input path.
4. View plans, elevations, sections and 3D projections over the same design revision.
5. Select an item in one view and reveal the same identity in other views.
6. Show constraints, unresolved references, assumptions and validation diagnostics without inventing green safety indicators.
7. Navigate the interior at human scale once sufficient geometry exists, with doors, hatches, stairs, ladders, machinery spaces, service clearances and access routes represented by domain records.
8. Undo, redo, compare revisions and preserve the exact source revision behind every view.
9. Support keyboard and accessible alternatives to pointer-only editing.
10. Save, reopen and deterministically reconstruct the same semantic design.

## Sequencing

- Domain records and validators first.
- GUI semantic projection and editor intents next, coordinated through GUI issue #75.
- Multi-view 2D plan/elevation and 3D representation through Renderer/Visualize.
- Interactive WYSIWYG manipulation with host-validated revision commits.
- Inhabitable interior walkthroughs, access/circulation checks and richer subsystem builders.
- Engineering analyses only when Physics-owned contracts and validated evidence are available.

## Evidence boundary

The initial arrangement model is an authoring input contract. It is not a complete CAD kernel, naval-architecture package, clash detector, fire/escape analysis, accessibility certification or safety assessment. These limits are explicit and must remain visible in documentation and the UI.
