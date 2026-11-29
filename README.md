# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

## Controls
- The current KSP **Camera Mode** binding (default C) enters stock IVA from stock exterior, enters VesselPOV from IVA, and exits VesselPOV to stock exterior.
- The current KSP **Camera Next** binding (default V) cycles VesselPOV views only while VesselPOV is active. At all other times KSP receives the key normally, including stock camera perspective cycling.
- **Alt + mouse wheel** changes the current POV's FOV only (20°–120°, default 60°); it does not switch views.

## Views
- Each detected `ModuleDockingNode`, positioned outside the vessel along the docking transform's forward (+Z / blue) axis and looking outward.
- Front of craft, at least 0.50 m beyond the full vessel bounds, looking forward.
- Aft of craft, at least 0.50 m beyond the full vessel bounds, looking aft.
- A Falcon 9 booster-style hull-mounted re-entry view, outside the hull and aimed aft toward the engine section.
- Starboard side view, at least 0.50 m beyond the full vessel bounds, looking outward at 90 degrees to the craft's forward axis.

## Coordinates, planetary systems and stability
All vessel-facing POVs use the active vessel's live `Vessel.CoM` as their world-space origin and the KSP `ReferenceTransform` corrected into craft axes (+Z fore, +Y top, +X starboard). Bounds are measured relative to this same frame. The camera pose is refreshed during LateUpdate and immediately before rendering to follow the vessel through KSP floating-origin/Krakensbane movement.

No planet radius, Kerbin/Earth dimensions, or absolute planetary origin is hard-coded. RSS and custom planetary systems use the same KSP CoM/reference-frame data, so planet scaling does not change the camera coordinate calculations.

The existing KSP `FlightCamera` is attached to a neutral standalone parent object. Its separate audio-listener GameObject follows the same POV rig and is restored on exit.

## Design
VesselPOV creates no parts, `PartModule`s, craft-file changes, ModuleManager patches, second Unity Camera, RenderTextures, video streams, or network connections.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. Extract that ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.