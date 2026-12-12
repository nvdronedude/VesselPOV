# Changelog

## 0.1.21
- Added a port-side 90-degree outward camera view matching the existing starboard-side camera placement, orientation and Apollo reseau overlay.
- Aligned the front and rear HUD surface-speed readout with the altitude readout; the REVERSE label remains above altitude, on its own row.

## 0.1.20
- Restore the stock FlightCamera on KSP's part-will-die event when the part contains the active VesselPOV camera, preserving normal crash recovery without polling.
- Give the rear flight HUD a reverse attitude ladder: pitch and bank cues are sign-inverted for aft-facing orientation, while all numeric telemetry remains vessel-relative.
- Add surface-relative speed in m/s above Mach on the front and rear HUDs; emphasize speed and altitude readouts and the moving bank pointer.
- Label the rear flight HUD "REVERSE".

## 0.1.19
- Reverted hull-camera surface placement to the previous part-prefab support-point calculation after live renderer bounds produced invalid camera positions on some vessels.
- Increased the hull-camera clearance margin from 0.10 m to 0.20 m.
- Retained the 0.1.18 forward-HUD default ordering and 0.75 m aft-HUD vertical offset.

## 0.1.18
- Hull-mounted aft camera offsets are now calculated from the live cached renderer bounds of the current vessel, including procedural fairing geometry. The widest visible cross-section is resolved when the custom views are built, so a small satellite root no longer leaves the camera inside its enclosing fairing.
- The geometry pass runs once when entering VesselPOV, not per frame; the existing part-size/vessel-bounds calculation remains as a fallback when no usable renderer bounds are found.
- Shifted the aft flight-HUD camera 0.75 m toward vessel-up to keep it clear of the main engine plume.
- Guaranteed that the forward flight HUD is the first/default view, ahead of docking-port views.

## 0.1.17
- Corrected both hull-mounted aft camera orientations so their optical axes point exactly aft along the vessel longitudinal centerline, without the previous slight up/down/inward aiming offsets.
- Reworked the two hull-view mounts to select actual part anchors: one attaches to the outer side-booster cluster and the other to a central-core part when a side-booster layout is detected.
- Automatically detects whether side boosters are arranged along vessel-right or vessel-up, swapping the outer-booster and central-core mounting axes accordingly. The central-core view looks aft with the side boosters framed to either side.
- On single-core craft without a distinct side-booster layout, retains the conventional starboard and dorsal hull views, now parented directly to selected mid-body parts.

## 0.1.16
- Moved both hull-mounted aft views to within a 0.10 m clearance of the estimated local hull surface, using each part's oriented prefab dimensions instead of the full-vessel bounding box.
- Moved docking pitch/roll readouts into the flight HUD's right-side telemetry column to avoid KSP's stock lower-left HUD.
- Moved the mission-time clock to the top-right with a larger screen margin on every overlay preset.
- Kept the pitch ladder visible at all bank angles, rotating it with the attitude; expanded the fixed bank scale and pointer to cover up to 90 degrees.

## 0.1.15
- Expanded the forward/aft flight HUD with G-force below Mach and vertical climb/descent rate below altitude; moved telemetry outward and hide the pitch ladder above 50 degrees of bank to prevent overlap.
- Added the mission-time clock to every overlay preset.
- Added pitch and roll readouts to docking-port overlays without adding a ladder.
- Added a second dorsal hull-mounted aft-looking camera, rotated 90 degrees around the vessel's longitudinal axis from the existing starboard booster camera. Existing views remain unchanged.

## 0.1.14
- Replaced the shared CAMERAMODES lock with a private lock bit applied only to the CAMERA_MODE (C) binding. CAMERA_NEXT (V) is left completely untouched, restoring native stock camera perspective cycling and IVA crew switching while preserving VesselPOV's C cycle.

## 0.1.13
- Restored native V behavior in stock exterior and IVA while keeping C captured by VesselPOV. The Camera Next binding bypasses only the CAMERAMODES lock bit in stock views; the original lock mask is restored during POV so V continues to cycle VesselPOV views.

## 0.1.12
- Fixed the IVA-to-exterior C handoff: VesselPOV now keeps the Camera Mode input locked throughout flight and explicitly requests stock exterior from IVA. The same key press no longer auto-enters VesselPOV after a one-frame external view.
- Docking reticles now use a black outer stroke and white centre for visibility against light and dark imagery.
- Added optional TUFX integration for true monochrome docking-camera imagery. When TUFX's post-processing layer is available on the flight camera, VesselPOV adds a high-priority saturation override only while a docking-port view is active; TUFX is not a hard dependency.
- Repositioned flight HUD data around the central attitude indicator: Mach on the left, altitude on the right, with pitch and roll readouts stacked below altitude.
- Changed the current repository license to Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International (CC BY-NC-SA 4.0). Older MIT-licensed releases remain under their original terms.

## 0.1.11
- Moved the booster re-entry camera closer to the hull while retaining a 0.25 m clearance margin.
- Fixed aft camera placement for tall rockets by calculating the aft-most part-origin projection and adding a conservative part-size radius; this no longer assumes the root transform is at the centre of the craft.
- Added an optional, monochrome screen-space overlay, enabled by default and toggled with F7 while VesselPOV is active.
- Docking-port views use a simple centre crosshair; forward/aft views use a small pitch ladder, roll scale, Mach and altitude HUD; side/booster views use an Apollo-style 5x5 reseau cross grid with a MET timestamp.
- HUD telemetry is refreshed at 5 Hz and drawn only during GUI repaint events to keep per-frame work low.

## 0.1.10
- Reworked C into a predictable camera cycle: stock external -> VesselPOV -> IVA when the vessel has crew and a usable IVA -> stock external.
- C now enters VesselPOV directly from the stock external flight camera, so uncrewed/robotic craft no longer depend on KSP being able to open an IVA.
- C returns from VesselPOV to stock exterior when no crew are aboard or KSP reports that no IVA camera is available.
- Kept KSP's native C behavior while already in IVA, including the return to stock exterior; released the camera-mode input lock in IVA.
- Kept F8 as a direct POV toggle.

## 0.1.9
- Fixed the C-key handoff by detecting KSP's actual IVA-to-flight camera transition instead of checking whether the camera is still in IVA after KSP has processed the same keypress.
- Preserved stock C behavior for exterior-to-IVA; the next C press from IVA now schedules VesselPOV activation after KSP completes the transition.
- Added F8 as a direct VesselPOV toggle from stock exterior or IVA, and as an alternate exit key while POV is active.
- Kept KSP's configured Camera Mode binding in the transition detector, alongside the raw default C key.

## 0.1.8
- Replaced the independent camera-parent/world-space rig with Hullcam-style direct parenting of the existing FlightCamera to an existing part, docking-node, or vessel reference transform.
- Removed the per-frame world-space repositioning and BetterLateThanNever camera callback. The selected transform now carries the camera naturally with the vessel.
- Removed per-part renderer/collider scans. External camera offsets use KSP's maintained Vessel.vesselSize bounds and a projected support distance plus a 0.50 m margin.
- Middle-mouse drag now rotates the view in place without moving the camera position. Configured camera orbit keys and heading/pitch axes are also supported.
- Changed IVA entry handling: KSP owns exterior-to-IVA; VesselPOV ignores the same keypress that triggered the IVA transition and only handles a new Camera Mode press from an already-active IVA.
- Preserved the native FlightCamera mode, FOV/near clip restoration, and stock audio listener hierarchy.

## 0.1.7
- CoM-centred parent and manual orbit prototype.
- Stock exterior-to-IVA input delegation.

## 0.1.6
- Added KSP BetterLateThanNever update and diagnostics.