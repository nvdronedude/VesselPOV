# In-game test checklist (KSP 1.12.5)

## Stock and IVA controls
- [ ] C enters stock IVA from stock exterior.
- [ ] In stock IVA, switch between crew members and internal views; confirm the mod does not block this.
- [ ] C from IVA enters VesselPOV.
- [ ] C from VesselPOV returns to stock exterior.
- [ ] V cycles stock camera perspectives in normal exterior view.
- [ ] V cycles VesselPOV views while VesselPOV is active.
- [ ] Remap Camera Mode and Camera Next in KSP settings; both behaviours follow the remapped keys.

## POV FOV and rendering
- [ ] Alt + wheel changes FOV on the selected POV but does not change the selected view.
- [ ] Wide FOV (120°) remains visible and does not go black.
- [ ] Narrow FOV (20°) remains visible and does not flicker.
- [ ] Check that the selected camera retains its stock near clip distance.
- [ ] Check for flicker during acceleration, atmospheric flight, and re-entry.
- [ ] Check KSP.log diagnostic line for camera position, CoM, distance, FOV and clip distances.

## Tracking, audio and positioning
- [ ] Front, aft, side and booster views follow the vessel during launch and while rotating.
- [ ] Engine and atmospheric audio is audible from POV.
- [ ] Docking cameras look outward along the port blue/+Z axis.
- [ ] External views have at least 0.50 m clearance from the measured vessel envelope.
- [ ] Test a 0.625 m / 1.25 m probe, 2.5 m rocket, and 5 m diameter rocket.

## Planetary systems and restoration
- [ ] Test stock Kerbol system.
- [ ] Test RSS/RO or another planetary system replacement.
- [ ] Test floating-origin shifts and high orbital speed.
- [ ] Leaving POV restores stock camera, parent, position, rotation, FOV, near clip, update state and audio listener.
- [ ] Test map view, vessel switching, staging, docking and scene changes.
- [ ] Repeat with Breaking Ground and Making History installed.

Automated compilation/package success does not replace in-game testing.