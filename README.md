# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

## Controls
- The mod reads the active KSP **Camera Mode** binding (default C) to cycle stock exterior -> stock IVA / FreeIVA -> VesselPOV -> stock exterior.
- The mod reads the active KSP **Camera Next** binding (default V) to cycle VesselPOV views. Outside VesselPOV, the stock Camera Next action is preserved.
- **Alt + mouse wheel** cycles POV views while VesselPOV is active.

## Views
- Each detected stock or modded `ModuleDockingNode`, positioned outside the vessel along the docking transform's forward (+Z / blue) axis and looking outward.
- Front of craft, at least 0.50 m beyond the full vessel bounds, looking forward.
- Aft of craft, at least 0.50 m beyond the full vessel bounds, looking aft.
- A Falcon 9 booster-style hull-mounted re-entry view, outside the hull and aimed aft toward the engine section.
- Starboard side view, at least 0.50 m beyond the full vessel bounds, looking outward at 90 degrees to the craft's forward axis.

## Robustness
Vessel bounds include active visible renderers and enabled non-trigger colliders. Positions are calculated in vessel-local coordinates, so the same logic scales from small probes to 5 m rockets. The fixed 0.50 m clearance is added after the complete vessel envelope is measured.

## Design
VesselPOV temporarily repositions KSP's existing `FlightCamera`. It creates no parts, `PartModule`s, craft-file changes, ModuleManager patches, second Unity Camera, RenderTextures, video streams, or network connections.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. Extract that ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.