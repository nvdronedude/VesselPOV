# Changelog

## 0.1.8
- Stabilise IVA -> POV handoff by waiting for the stock camera mode to settle before taking ownership of FlightCamera.
- Use an unrotated CoM-centred parent and write the FlightCamera local pose directly, following the Camera Tools Continued camera-rig pattern more closely.
- Keep the camera position fixed relative to the selected vessel view during middle-mouse look; mouse movement changes viewing direction only.
- Stop resetting FlightCamera's target state every rendered frame.
- Preserve the original stock camera pose, mode, FOV, near clip, target and audio-listener state on exit.

## 0.1.7
- Reworked the FlightCamera rig to match Camera Tools Continued's CoM-centred parent/local camera-offset model.
- Preserve the original FlightCamera mode instead of forcing FREE.
- Stock KSP now owns stock exterior C -> IVA, retaining native cockpit selection, IVA view cycling and FreeIVA handling.
- VesselPOV handles C only for IVA -> POV and POV -> exterior transitions.
- Added KSP-style middle-mouse drag to orbit around the active vessel, looking back at the craft at the original camera radius.
- Added configured Camera Orbit arrow bindings and configured camera heading/pitch axes for custom key/controller bindings.
- Orbit offsets reset on each POV switch and on exit to stock camera.
- AudioListener follows the FlightCamera transform rather than the CoM parent.
