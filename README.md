# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

## Controls
- Stock KSP handles **Camera Mode** (default C) from stock exterior to IVA, preserving native cockpit selection and crew switching.
- In stock IVA/FreeIVA, the configured **Camera Mode** key (default C) enters VesselPOV.
- In VesselPOV, Camera Mode (default C) returns to stock exterior.
- The configured **Camera Next** key (default V) cycles POVs only while VesselPOV is active. Outside POV, KSP handles its native stock perspective cycle.
- **Alt + mouse wheel** changes the current POV's FOV only (20°–120°, default 60°).
- **Middle mouse button + mouse movement** orbits the current camera around vessel CoM at the same radius and looks back at the craft. This is a diagnostic/free-look mode to inspect the hull and view placement.
- Configured KSP **Camera Orbit Up/Down/Left/Right** bindings and **Camera Heading/Pitch** axes also orbit the POV. Custom keyboard/controller bindings are read from KSP settings.
- Orbit offset resets when switching POV, leaving POV, and entering POV again.

## Views
- Each detected `ModuleDockingNode`, positioned outside the vessel along the docking transform's forward (+Z / blue) axis and looking outward.
- Front of craft, at least 0.50 m beyond the full vessel bounds, looking forward.
- Aft of craft, at least 0.50 m beyond the full vessel bounds, looking aft.
- A Falcon 9 booster-style hull-mounted re-entry view, outside the hull and aimed aft toward the engine section.
- Starboard side view, at least 0.50 m beyond the full vessel bounds, looking outward at 90 degrees to the craft's forward axis.

## Camera rig and timing
The rig follows the CoM-centred parent/local camera-offset pattern used by Camera Tools Continued: a neutral parent sits at vessel CoM, and the stock `FlightCamera` is positioned using a local offset beneath that parent. The original `FlightCamera.mode` is preserved, rather than forcing FREE. The audio listener is parented to the actual camera transform while POV is active.

Camera position is refreshed during `LateUpdate` and again in KSP's `TimingManager.TimingStage.BetterLateThanNever`, after floating-origin/Krakensbane corrections. KSP's stock near clipping plane is preserved, and FOV is updated through `FlightCamera.SetFoV()`.

## Coordinates, planetary systems and scale
Vessel-facing POVs use live `Vessel.CoM` plus the KSP `ReferenceTransform` corrected into craft axes (+Z fore, +Y top, +X starboard). Bounds are measured in that same frame. No Kerbin/Earth radius or absolute planetary origin is hard-coded, so RSS/custom planetary systems use the same live KSP vessel coordinates.

## Design
VesselPOV creates no parts, `PartModule`s, craft-file changes, ModuleManager patches, second Unity Camera, RenderTextures, video streams or network connections.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. Extract that ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.