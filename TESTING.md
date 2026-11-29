# In-game test checklist (KSP 1.12.5)

## Stock and IVA controls
- [ ] Stock exterior C enters IVA using native KSP handling.
- [ ] Stock IVA can switch between crew members and internal views.
- [ ] C from IVA enters VesselPOV.
- [ ] C from VesselPOV returns to stock exterior.
- [ ] V cycles stock camera perspectives in normal exterior view.
- [ ] V cycles VesselPOV views while VesselPOV is active.
- [ ] Remap Camera Mode and Camera Next; confirm the mod follows the remapped keys.

## Free-look / positioning diagnostics
- [ ] Hold middle mouse and move mouse: camera orbits around the vessel and looks back at it.
- [ ] Configured Camera Orbit keys and Camera Heading/Pitch axes also rotate the view.
- [ ] Remap orbit keys/controller axes and confirm custom bindings work.
- [ ] Orbit resets when changing POV, exiting to stock and re-entering POV.
- [ ] Inspect whether the vessel is visible from every selected view and whether the black/flicker symptom changes.

## FOV and rendering
- [ ] Alt + wheel changes FOV without changing view.
- [ ] Wide (120°) and narrow (20°) FOV remain rendered.
- [ ] Camera follows the craft during launch, rotation and re-entry without flicker.
- [ ] KSP stock near clip distance is preserved.

## Scale, audio and planetary systems
- [ ] Engine/atmospheric audio follows the camera.
- [ ] Test 0.625 m / 1.25 m probe, 2.5 m rocket, and 5 m diameter rocket.
- [ ] Docking cameras look outward along blue/+Z axis.
- [ ] Test stock Kerbol and RSS/RO or another planetary system replacement.
- [ ] Test floating-origin shifts and high orbital speed.
- [ ] Test map view, vessel switching, staging, docking and scene changes.
- [ ] Repeat with Breaking Ground and Making History installed.

Automated compilation/package success does not replace in-game testing.