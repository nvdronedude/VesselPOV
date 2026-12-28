# VesselPOV

Part-free camera plugin for Kerbal Space Program 1.12.5.

**[⬇ Download the latest installable ZIP](https://github.com/nvdronedude/VesselPOV/raw/refs/heads/main/downloads/VesselPOV-GameData-KSP-1.12.5.zip)**  
<sub>Current version: 0.1.21 · KSP 1.12.5</sub>

Extract the ZIP into your KSP installation directory and replace the existing `GameData/VesselPOV` folder. See [all releases](https://github.com/nvdronedude/VesselPOV/releases).

## Controls
- **C** cycles the camera modes: stock exterior → VesselPOV → stock IVA (when the vessel has crew and a usable IVA) → stock exterior.
- On an **uncrewed craft**, C cycles stock exterior → VesselPOV → stock exterior; it never tries to open an unavailable IVA.
- In stock IVA, VesselPOV handles C and requests the stock exterior camera directly. The next C press from exterior enters VesselPOV, so the IVA-exit press cannot immediately re-enter POV.
- **F8** directly toggles VesselPOV from either stock exterior or IVA, and exits to the stock exterior when VesselPOV is active.
- **F7** toggles the optional camera overlay while VesselPOV is active. The overlay is enabled by default and the setting is remembered when cycling POVs.
- The configured **Camera Next** key (default V) cycles POVs only while VesselPOV is active. In stock exterior, KSP handles its native perspective cycle; in stock IVA, V retains native crew switching.
- **Alt + mouse wheel** changes the current POV's FOV only (20°–120°, default 60°).
- **Middle mouse button + mouse movement** rotates the current view in place without translating the camera.
- Configured KSP **Camera Orbit Up/Down/Left/Right** bindings and **Camera Heading/Pitch** axes also rotate the view. Custom keyboard/controller bindings are read from KSP settings.
- Look rotation resets whenever the POV changes, when leaving POV, and when entering POV again.

## Example Images
Some example images made from different camera's on rockets, spacestations, sattelites and aircraft.
<img width="3440" height="1440" alt="screenshot606" src="https://github.com/user-attachments/assets/6d4e9c57-ad8b-42d4-aa8a-7da3f6a1358b" />
<img width="3440" height="1440" alt="screenshot517" src="https://github.com/user-attachments/assets/b102dfe6-b4de-4d02-a07b-5e75bcf6129b" />
<img width="3440" height="1440" alt="screenshot507" src="https://github.com/user-attachments/assets/d65286da-b49e-434e-8274-d6ec5f9ea7ad" />
<img width="3440" height="1440" alt="screenshot494" src="https://github.com/user-attachments/assets/2c4a118f-6f6a-4950-b8f9-421900e3faac" />
<img width="3440" height="1440" alt="screenshot468" src="https://github.com/user-attachments/assets/d6878a24-5d11-4692-9d44-5fa5e3566ce0" />
<img width="3440" height="1440" alt="screenshot465" src="https://github.com/user-attachments/assets/a5a3cbb0-0915-4419-9d5b-3c5119915bd2" />
<img width="3440" height="1440" alt="screenshot647" src="https://github.com/user-attachments/assets/17156a47-5837-4a8b-976e-2e19fc24cc54" />
<img width="3440" height="1440" alt="screenshot643" src="https://github.com/user-attachments/assets/0e600df2-f511-4b4d-aa3c-b15b60c7a81d" />
<img width="3440" height="1440" alt="screenshot640" src="https://github.com/user-attachments/assets/c6d5df5f-7742-449f-baac-7490adec2b7a" />
<img width="3440" height="1440" alt="screenshot628" src="https://github.com/user-attachments/assets/06754b29-34d8-4009-a190-b92bf4389de4" />
<img width="3440" height="1440" alt="screenshot609" src="https://github.com/user-attachments/assets/e83c96b3-e243-45ca-bdc9-f7baa151e4ac" />

## Views and overlay presets
- Each detected `ModuleDockingNode` has a black-and-white centre crosshair. When TUFX is installed and its post-processing layer is active on the flight camera, the docking-port image itself is desaturated using an optional ColorGrading volume. Without TUFX, the camera image remains in its normal colour but the reticle stays black-and-white.
- Front and aft views use a compact fighter-style HUD: surface-relative speed (m/s) aligned with altitude, with Mach and G-force below it on the left; the REVERSE label remains above altitude on the right, with climb/descent rate beneath it and pitch/roll below. Speed and altitude are emphasized in bold. The rear flight HUD inverts only the pitch ladder and bank direction for the aft-facing reference frame; numeric telemetry remains unchanged. The ladder remains visible through the full bank range around a fixed boresight, with a bold moving bank pointer on a scale covering up to 90 degrees.
- The two aft hull views use a 5x5 Apollo-style reseau grid and look exactly aft along the vessel centreline. Their mounting offsets are calculated from the current vessel's widest visible mesh bounds, including procedural fairings, when entering VesselPOV; the one-time scan avoids per-frame geometry work. On side-booster craft, one view mounts to an outer booster while the other mounts to the central core, with the layout adapting to horizontal or vertical booster placement so the side boosters appear to either side. Single-core craft retain starboard and dorsal hull-mounted aft views, plus matching 90-degree outward views from both the starboard and port sides. A small mission-time clock appears at the top-right of every overlay preset; docking views also show pitch/roll values in the right-side HUD column without an attitude ladder.
- The overlay is monochrome white, transparent and optional. Press **F7** while in VesselPOV to toggle it. It draws only during the GUI repaint event and refreshes text/attitude data five times per second.
- The two aft hull cameras are positioned approximately 0.10 m outside the selected part surface and are parented directly to those part transforms. Their aft-facing optical axes are parallel to the vessel's longitudinal centerline. Side-booster layouts are inferred from the transverse spread of part origins; the dominant axis determines which view sits on the outer booster and which sits on the central core.

## License
The current source and documentation are licensed under **Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International (CC BY-NC-SA 4.0)**. See [LICENSE](LICENSE) for the full legal code. Earlier releases distributed under MIT retain their original license grant.

## Camera implementation

VesselPOV isolates its C-key lock to the `CAMERA_MODE` binding with a private input-mask bit. It does not lock the shared `CAMERAMODES` group, so KSP's separate `CAMERA_NEXT` binding (V by default) remains available for stock exterior perspective cycling and IVA crew switching.
VesselPOV uses the existing KSP `FlightCamera`. It reparents that camera directly to existing vessel/reference or docking-node transforms and sets the camera's local position and rotation, following the simple part-camera approach used by Hullcam VDS Continued. It does not create another Unity Camera, camera-parent GameObject, RenderTexture, video stream, parts, PartModules, craft edits or ModuleManager patches.

Front/aft exterior endpoints use KSP's maintained `Vessel.vesselSize` bounds. When constructing the custom views on entry, the two hull-mounted aft cameras make one pass over KSP's cached model-renderer bounds to find the widest current visual envelope, including procedural fairings; if no usable renderer bounds are found, part prefab dimensions and vessel bounds provide the fallback. This geometry calculation does not run per frame. The camera follows its selected transform automatically; no per-frame world-space parent repositioning or extra Krakensbane callback is required. The stock audio listener remains in its normal child-of-main-camera hierarchy.

## Coordinates and planetary systems
Positions are calculated from the active vessel's reference orientation and KSP's maintained bounds; hull-mounted offsets additionally use per-part prefab dimensions. No Kerbin/Earth radius or absolute planetary origin is hard-coded, so RSS/custom planetary systems use the same vessel transforms and bounds supplied by KSP.

## Build and install
GitHub Actions compiles against KSP 1.12.5 reference assemblies and publishes an installable `GameData` ZIP. The forward flight HUD is the default first view, docking-port views follow it, and the aft flight-HUD camera is offset 0.75 m toward vessel-up. A successful build from a version tag (`vX.Y.Z`) also refreshes the permanent direct-download file linked at the top of this README. Extract the ZIP into the KSP installation directory. Breaking Ground and Making History require no separate setup.


