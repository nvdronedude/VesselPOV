# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

## Controls
- The mod reads the active KSP **Camera Mode** binding (default C) to cycle stock exterior -> stock IVA / FreeIVA -> VesselPOV -> stock exterior.
- The mod reads the active KSP **Camera Next** binding (default V) to cycle VesselPOV views. Outside VesselPOV, stock Camera Next behaviour is preserved.
- **Alt + mouse wheel** adjusts the field of view of the current POV only. It does not switch cameras. Each POV remembers its own FOV (20°–120°, default 60°).

## Views
- Each detected `ModuleDockingNode`, positioned outside the vessel along the docking transform's forward (+Z / blue) axis and looking outward.
- Front of craft, at least 0.50 m beyond the full vessel bounds, looking forward.
- Aft of craft, at least 0.50 m beyond the full vessel bounds, looking aft.
- A Falcon 9 booster-style hull-mounted re-entry view, outside the hull and aimed aft toward the engine section.
- Starboard side view, at least 0.50 m beyond the full vessel bounds, looking outward at 90 degrees to the craft's forward axis.

## Camera stability and scale
Vessel bounds include active visible renderers and enabled non-trigger colliders. Positions are calculated in vessel-local coordinates, so the same logic scales from small probes to 5 m rockets. External views use a 0.50 m clearance beyond the measured vessel envelope.

The existing KSP `FlightCamera` is attached to a neutral standalone parent object. The parent is moved to each selected POV in world space, while `FlightCamera` remains at local identity. The pose is refreshed during LateUpdate and immediately before the owned camera renders to reduce jitter from moving vessel transforms and floating-origin updates.

## Design
VesselPOV temporarily repositions KSP's existing `FlightCamera`. It creates no parts, `PartModule`s, craft-file changes, ModuleManager patches, second Unity Camera, RenderTextures, video streams, or network connections.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. Extract that ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.