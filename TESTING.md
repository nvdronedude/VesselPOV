# In-game test checklist (KSP 1.12.5)

## Controls
- [ ] C cycles Exterior -> IVA -> POV -> Exterior using the current KSP Camera Mode binding.
- [ ] V cycles POVs using the current KSP Camera Next binding.
- [ ] Change Camera Mode and Camera Next bindings in KSP settings and confirm the mod follows them.
- [ ] Outside VesselPOV, V still cycles the stock camera mode.
- [ ] Hold Alt + mouse wheel and confirm each wheel notch cycles one POV.

## Camera placement and direction
- [ ] Front view is at least 0.50 m outside the nose and looks forward.
- [ ] Aft view is at least 0.50 m outside the aft end and looks aft.
- [ ] Side view is at least 0.50 m outside the starboard hull and looks outward.
- [ ] Booster re-entry view is outside the hull, mounted near the forward quarter, and looks aft toward the engines.
- [ ] Docking cameras are outside the vessel and look outward along each docking port's blue/+Z axis.
- [ ] Test with stock docking ports and modded/custom docking ports.

## Scale and restoration
- [ ] Test a small probe (e.g. 0.625 m / 1.25 m body).
- [ ] Test a 2.5 m rocket.
- [ ] Test a 5 m diameter rocket, including side-mounted parts.
- [ ] Leaving POV with Camera Mode restores stock camera control, position, FOV and clipping plane.
- [ ] Test map view, vessel switching, staging, decoupling and docking.
- [ ] Repeat with Breaking Ground and Making History installed.

The automated build confirms compile/package success only; the items above require in-game testing.