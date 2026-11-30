# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

## Controls
- **C** cycles the camera modes: stock exterior → VesselPOV → stock IVA (when the vessel has crew and a usable IVA) → stock exterior.
- On an **uncrewed craft**, C cycles stock exterior → VesselPOV → stock exterior; it never tries to open an unavailable IVA.
- In stock IVA, KSP keeps native control of C, so pressing it returns to the stock exterior camera. IVA crew switching and internal camera controls remain native.
- **F8** directly toggles VesselPOV from either stock exterior or IVA, and exits to the stock exterior when VesselPOV is active.
- **F7** toggles the optional monochrome camera overlay while VesselPOV is active. The overlay is enabled by default and the setting is remembered when cycling POVs.
- The configured **Camera Next** key (default V) cycles POVs only while VesselPOV is active. Outside POV, KSP handles its native stock perspective cycle.
- **Alt + mouse wheel** changes the current POV's FOV only (20°–120°, default 60°).
- **Middle mouse button + mouse movement** rotates the current view in place without translating the camera.
- Configured KSP **Camera Orbit Up/Down/Left/Right** bindings and **Camera Heading/Pitch** axes also rotate the view. Custom keyboard/controller bindings are read from KSP settings.
- Look rotation resets whenever the POV changes, when leaving POV, and when entering POV again.

## Views and overlay presets
- Each detected `ModuleDockingNode` has a minimal centre crosshair only.
- Front and aft views use a compact fighter-style HUD: a moving pitch ladder rotated by bank angle, a small roll scale, Mach number and altitude.
- The booster re-entry and starboard side views use a 5x5 Apollo-style reseau grid of fine cross marks, a larger central mark and a small mission-elapsed-time readout.
- The overlay is monochrome white, transparent and optional. Press **F7** while in VesselPOV to toggle it. It draws only during the GUI repaint event and refreshes text/attitude data five times per second.
- The booster camera now sits 0.25 m outside the calculated hull radius. The aft camera uses the farthest aft part-origin projection plus a part-size safety radius, rather than assuming the vessel root is at the centre of a tall craft.

## Camera implementation
VesselPOV uses the existing KSP `FlightCamera`. It reparents that camera directly to existing vessel/reference or docking-node transforms and sets the camera's local position and rotation, following the simple part-camera approach used by Hullcam VDS Continued. It does not create another Unity Camera, camera-parent GameObject, RenderTexture, video stream, parts, PartModules, craft edits or ModuleManager patches.

External positions use KSP's maintained `Vessel.vesselSize` bounds instead of collecting every renderer and collider in every part. The camera follows its selected transform automatically; no per-frame world-space parent repositioning or extra Krakensbane callback is required. The stock audio listener remains in its normal child-of-main-camera hierarchy.

## Coordinates and planetary systems
Positions are calculated from the active vessel's reference orientation and KSP's maintained vessel bounds. No Kerbin/Earth radius or absolute planetary origin is hard-coded, so RSS/custom planetary systems use the same vessel transforms and bounds supplied by KSP.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. Extract that ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.