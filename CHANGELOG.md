# Changelog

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