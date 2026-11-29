# In-game test checklist (KSP 1.12.5)

## Controls
- [ ] C cycles Exterior -> IVA -> POV -> Exterior using the current KSP Camera Mode binding.
- [ ] V cycles POVs using the current KSP Camera Next binding.
- [ ] Change Camera Mode and Camera Next bindings in KSP settings and confirm the mod follows them.
- [ ] Outside VesselPOV, V still cycles the stock camera mode.
- [ ] Hold Alt + mouse wheel: wheel up narrows the current view FOV; wheel down widens it.
- [ ] Confirm Alt + wheel does not change the selected POV, and each POV remembers its own FOV.

## Camera placement and direction
- [ ] Front view is at least 0.50 m outside the nose and looks forward.
- [ ] Aft view is at least 0.50 m outside the aft end and looks aft.
- [ ] Side view is at least 0.50 m outside the starboard hull and looks outward.
- [ ] Booster re-entry view is outside the hull, mounted near the forward quarter, and looks aft toward the engines.
- [ ] Docking cameras are outside the vessel and look outward along each docking port's blue/+Z axis.
- [ ] Test with stock docking ports and modded/custom docking ports.

## Stability, scale and restoration
- [ ] Watch for flicker during normal flight and atmospheric re-entry.
- [ ] Test a small probe (0.625 m / 1.25 m body), a 2.5 m rocket, and a 5 m diameter rocket.
- [ ] Check the views while rotating, accelerating, under staging and after docking/undocking.
- [ ] Leaving POV with Camera Mode restores stock camera, parent, position, rotation, FOV, near clip and update state.
- [ ] Test map view, vessel switching and scene transitions.
- [ ] Repeat with Breaking Ground and Making History installed.

The automated build confirms compile/package success only; the items above require in-game testing.