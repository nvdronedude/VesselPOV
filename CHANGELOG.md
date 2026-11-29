# Changelog

## 0.1.2
- Added a 0.50 m clearance beyond the complete visible/collider bounds for front, aft, side and booster views.
- Moved docking cameras out along the docking transform's local +Z / forward axis; camera now looks outward.
- Reworked docking camera offset to clear the vessel envelope along each docking axis.
- Added Alt + mouse-wheel cycling while in VesselPOV.
- Read the configured KSP Camera Mode and Camera Next bindings so remapped controls are respected.
- Preserve stock Camera Next behaviour while outside VesselPOV.
- Re-entry view is now a hull-mounted booster camera aimed aft toward the engine section.

## 0.1.1
- Corrected front, aft and starboard side camera views to look outward.
- Uses the existing stock FlightCamera; no streaming or capture pipeline.
- Added automated KSP 1.12.5 build and GameData packaging.