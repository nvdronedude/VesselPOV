# In-game test checklist (KSP 1.12.5)

## Stock and IVA controls
- [ ] From a crewed craft with a usable IVA: C cycles stock exterior -> VesselPOV -> IVA -> stock exterior.
- [ ] From a crewless/robotic craft: C cycles stock exterior -> VesselPOV -> stock exterior.
- [ ] A crewed craft with no usable IVA interior falls back to stock exterior after VesselPOV.
- [ ] From stock IVA, C goes to stock exterior and does not immediately re-enter VesselPOV.
- [ ] From stock exterior, the next C press enters VesselPOV.
- [ ] F8 remains a direct POV toggle from IVA or exterior.
- [ ] F8 directly enters VesselPOV from stock exterior and from IVA.
- [ ] F8 exits VesselPOV to the stock exterior.
- [ ] V cycles stock camera perspectives in normal exterior view.
- [ ] V cycles VesselPOV views in POV.
- [ ] Remap Camera Mode and Camera Next; confirm the mod follows the remapped keys.

## Crash recovery
- [ ] While VesselPOV is active, destroy the part hosting the current camera anchor; confirm the camera returns to stock exterior before the part is destroyed and the stock crash/recovery interface remains usable.
- [ ] Destroy a different, non-anchor part while VesselPOV is active; confirm the selected camera view remains active.

## Direct-parent camera rendering
- [ ] Verify the vessel and planets are visible in every camera view (not only the skybox).
- [ ] Check for black/flickering frames during launch, rotation, high orbit and re-entry.
- [ ] Check engine/spatial audio follows the camera.
- [ ] Verify the current FlightCamera is attached to the selected existing part/reference/docking-node transform.
- [ ] Confirm leaving POV restores the original parent, local transform, FOV, near clip and update state.

## Look, FOV, positioning and overlays
- [ ] Hold middle mouse and move the mouse: camera rotates in place without translating.
- [ ] Configured Camera Orbit keys and Camera Heading/Pitch axes also rotate the view.
- [ ] Remap orbit keys/controller axes and confirm custom bindings work.
- [ ] Look rotation resets when changing POV, exiting and re-entering POV.
- [ ] Alt + wheel changes FOV without changing the selected view.
- [ ] F7 toggles overlays on/off and the chosen state persists while cycling views.
- [ ] Docking-port views show a black outer crosshair stroke and white centre stroke.
- [ ] With TUFX installed, docking-port camera imagery is fully desaturated; without TUFX, the crosshair remains black and white over the normal colour image.
- [ ] Front and rear flight HUDs show surface-relative speed in m/s above Mach; speed and altitude use bold text.
- [ ] Front and rear HUD speed and altitude values are horizontally aligned; REVERSE remains directly above the rear altitude value.
- [ ] Rear flight HUD displays the REVERSE label above altitude.
- [ ] With the vessel pitched +30° and banked left, the rear ladder shows -30° and the opposite bank direction; reverse inversion affects the ladder only, not numeric pitch/roll, altitude or vertical-speed readouts.
- [ ] The moving bank pointer above the ladder is visibly bolder than the fixed bank-scale ticks.
- [ ] Side/booster views show a subtle 5x5 reseau cross grid and MET timestamp.
- [ ] Overlay remains visible at different resolutions and does not intercept flight controls.
- [ ] Docking cameras look outward along blue/+Z, with 0.50 m offset.
- [ ] Starboard and port 90-degree outward cameras are placed symmetrically and look directly out from their respective sides.
- [ ] Front, aft and side camera positions clear the KSP vessel bounds.
- [ ] Aft camera clears a tall rocket whose root part is at the nose.
- [ ] Booster re-entry camera maintains a small visible gap from the hull.

## Performance and compatibility
- [ ] Compare FPS with VesselPOV inactive/active on a large station.
- [ ] Test a 0.625 m / 1.25 m probe, 2.5 m rocket, and 5 m diameter rocket.
- [ ] Test stock Kerbol and RSS/RO or another planetary system replacement.
- [ ] Test map view, vessel switching, staging, docking and scene changes.
- [ ] Repeat with Breaking Ground and Making History installed.

Automated compilation/package success does not replace in-game testing.