# Changelog

## 0.1.4
- Replaced vessel.transform camera coordinates with the live loaded Vessel.CoM plus KSP's corrected ReferenceTransform facing frame (+Z fore, +Y up, +X starboard).
- Recomputed renderer and collider bounds in the same CoM-relative vessel-facing frame.
- Uses no hard-coded Kerbin/Earth radius or planetary origin; RSS/custom planet systems rely on KSP's live CoM and floating-origin frame.
- Moves FlightCamera.AudioListenerGameObject with the POV rig and restores it afterwards, so spatial audio follows the active POV.
- Removed the global flight-scene camera input lock. KSP receives its stock Camera Next (V) input whenever VesselPOV is not active.
- Uses the configured Camera Mode binding (C) to enter IVA, enter POV from IVA, and exit POV to stock exterior; locks only while IVA/POV requires it.

## 0.1.3
- Changed Alt + mouse wheel to adjust the current POV's field of view, not switch views.
- FlightCamera moved under a neutral standalone camera parent.
- Added pre-render pose refresh and per-view FOV.

## 0.1.2
- Added 0.50 m clearance beyond visible/collider bounds.
- Corrected docking cameras to look outward along the docking node forward axis.
- Added Alt + mouse wheel input and configured KSP keybinding support.
- Added a Falcon 9 booster-style hull-mounted re-entry view.