# Changelog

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