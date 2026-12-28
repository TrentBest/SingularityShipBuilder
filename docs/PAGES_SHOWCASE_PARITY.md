# Pages Showcase Parity — Singularity Bunnies Benchmark

## Purpose

Singularity Bunnies establishes the current Workshop benchmark for an immersive Pages destination. Its field station is a full-viewport, first-person 3D environment with keyboard/mouse navigation, contextual interaction prompts, inspectable subjects, live simulation telemetry, an explicit visitor objective, and a responsive interface. The experience makes the repository's domain observable rather than presenting a conventional landing page.

Ship Builder should meet or exceed that experiential standard with a distinct engineering identity: an orbital shipyard and vessel-design facility. The target is not a rabbit meadow reskin. It is a place where visitors can approach a dry dock, inspect a vessel or station module, enter engineering stations, and understand how authored records and accepted revisions change the design.

## What to carry forward

- **Immediate immersion:** the first viewport is the world, not a README, dashboard, or menu of links.
- **First-person agency:** visitors can navigate the environment, approach points of interest, and interact with nearby instruments.
- **Diegetic instruments:** telemetry, objectives, prompts, inspection panels and station consoles belong to the environment and expose useful state.
- **Inspectable entities:** selecting a subject opens a focused view of that same stable domain identity.
- **Live domain feedback:** visible values come from the authoritative simulation/design snapshot, not decorative counters.
- **Clear visitor direction:** a concise objective and contextual prompt help visitors discover the experience without a tutorial wall.
- **Responsive access:** keyboard and mouse are supported, with practical touch/mobile controls and readable fallbacks.
- **Evidence-backed delivery:** browser smoke tests verify that the world renders and core interactions work before publication; post-deployment checks verify the published destination.

## Ship Builder's distinct experience

The principal scene is an orbital shipyard design room overlooking an active dry dock. The visitor should be able to:

1. Arrive at the orbital facility and orient toward the central dry dock.
2. Approach a source-backed vessel or Starbase 01 assembly and inspect its identity, revision and evidence state.
3. Move among mission/intent, hull, structure/materials, propulsion, power, interior arrangement, manufacturing and analysis stations.
4. Select a real module, compartment, structural member or propulsion unit and preserve that identity across the scene and engineering views.
5. Propose a typed design edit, see validation feedback, and distinguish a proposal from an accepted new revision.
6. Inspect missing engineering pins and unresolved inputs without the scene inventing geometry, dimensions, material properties, solver results or construction status.

The initial showcase fixture must be deterministic and explicitly labelled. Starbase 01's current source-backed candidate hierarchy is not a spatially placed or engineered station. Its 15 module identities may be shown as a provenance-linked assembly tree, but the scene must not imply that their placements, envelopes, interfaces, structural connections, materials, masses, power budgets or manufacturing quantities are known.

## Technology and ownership boundary

The Bunnies Pages exhibit is a useful experiential reference, not a renderer dependency to copy. Its current browser scene imports Three.js from a CDN. Ship Builder must use the Workshop's own technology path: GUI for semantic interface trees and interaction intents, Renderer for rendering, Visualize for spatial scene projections, and the domain's own records for engineering truth. Do not introduce Three.js, Unity, a parallel scene-authoring stack, or a static WebGL mock as the production solution.

StoryBuilder owns the narrative framing, visitor journey, scene beats and continuity. Ship Builder owns vessel/assembly records, validation, accepted edits, revisions and engineering evidence. Renderer/Visualize own the visual manifestation. GUI owns semantic controls and selection/interaction contracts. Physics owns physical solvers and material evidence. No layer should fabricate another layer's authority.

## Required experience and verification gates

- [ ] A working first-person or equivalent embodied navigation path exists in the actual Workshop renderer.
- [ ] The shipyard scene is built from source-backed scene/design records; conceptual scenery is labelled.
- [ ] At least one deterministic vessel fixture is inspectable end-to-end.
- [ ] Selecting a domain entity preserves its stable identity across scene and engineering panels.
- [ ] Contextual prompts, objectives, telemetry and inspection panels display real state.
- [ ] An edit is a typed proposal; accepted changes create a new domain revision and refresh projections.
- [ ] Keyboard navigation and accessible non-mouse alternatives work.
- [ ] Mobile/touch layout is usable, or the first release explicitly scopes mobile support and provides a readable fallback.
- [ ] Automated browser smoke tests verify scene bootstrap, rendering, navigation, selection and a representative inspection interaction.
- [ ] CI restore/build/test and showcase checks have runner-backed passing evidence for the exact development commit.
- [ ] Pages deployment is automatic from `development` after the runnable visitor path and browser smoke-test gates pass; the workflow uses least privilege and verifies the published URL after deployment. Manual dispatch may remain available for recovery, but routine development previews do not wait for a separate owner click.

A workflow file, scene brief, screenshot, or successful static HTML check alone does not satisfy these gates. Do not claim readiness until the working visitor path and its tests exist.

## Deployment boundary

Owner direction (2026-12-23): use `development` as the active preview line and publish the immersive experience to GitHub Pages automatically and frequently as meaningful slices become runnable. Do not wait for a separate manual approval for routine preview deployments. Keep `master` immutable and NuGet frozen. The repository is public, removing the visibility blocker; a working Ship Builder Pages deployment and runnable Workshop-native visitor path still need to be established and verified. Build the desktop-aware entry offer alongside the visitor path: desktop-like browsers may offer the desktop-only AnyApp host, but device detection is only a hint and must not claim that AnyApp is installed. Mobile and headset visitors must not receive a desktop-only dead end. Reuse AnyApp #70 for the versioned, user-initiated host handoff; do not invent a second launch protocol. Verify each deployed revision and URL. Do not deploy an empty/static placeholder or claim a deployment before GitHub confirms it.
