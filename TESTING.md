# In-game test checklist (KSP 1.12.5)

## Camera input
- [ ] C enters stock IVA from exterior, enters POV from IVA, and exits POV to exterior.
- [ ] V cycles stock camera perspectives in normal exterior view.
- [ ] V cycles VesselPOV views while VesselPOV is active.
- [ ] Remap Camera Mode and Camera Next in KSP settings; both behaviours follow the remapped keys.
- [ ] Alt + wheel changes FOV on the selected POV but does not change the selected view.

## Tracking, audio and image
- [ ] Front, aft, side and booster views move with the vessel during launch and while rotating.
- [ ] Engine/atmospheric sound is audible from the POV view.
- [ ] Check for flicker during acceleration, atmospheric flight and re-entry.
- [ ] Confirm camera shake/vibration follows the craft when KSP applies it.
- [ ] Check all external views have at least 0.50 m clearance.

## Docking and scale
- [ ] Docking cameras look outward along the docking port blue/+Z axis and clear the whole vessel envelope.
- [ ] Test stock and modded/custom docking ports.
- [ ] Test a 0.625 m / 1.25 m probe, 2.5 m rocket, and 5 m diameter rocket.

## Planetary systems
- [ ] Test in stock Kerbol system.
- [ ] Test in RSS/RO or another planetary system replacement.
- [ ] Test camera tracking through floating-origin shifts and high orbital speed.

## Restore and DLC
- [ ] Leaving POV restores stock camera, parent, position, rotation, FOV, near clip, update state and audio listener.
- [ ] Test map view, vessel switching, staging, docking and scene changes.
- [ ] Repeat with Breaking Ground and Making History installed.

A successful automated build confirms compile/package only; the items above require in-game testing.