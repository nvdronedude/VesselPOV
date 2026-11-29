# Changelog

## 0.1.3
- Changed Alt + mouse wheel to adjust the current POV's field of view, not switch views.
- FOV is stored per POV, adjustable from 20° to 120°; default is 60°.
- Moved FlightCamera under a neutral standalone camera parent instead of parenting the camera rig directly to moving vessel/part transforms.
- Reasserted camera-parent world pose in LateUpdate and immediately before rendering to reduce jitter/flicker from vessel transform and floating-origin updates.
- Restore original camera parent, local transform, camera mode, FlightCamera FOV, rendered FOV, near clip and update state when leaving POV.

## 0.1.2
- Added a 0.50 m clearance beyond the complete visible/collider bounds for front, aft, side and booster views.
- Moved docking cameras out along the docking transform's local +Z / forward axis; camera looks outward.
- Added Alt + mouse-wheel input and configured KSP keybinding support.
- Added a Falcon 9 booster-style hull-mounted re-entry view aimed aft.

## 0.1.1
- Corrected front, aft and starboard side camera views to look outward.
- Uses the existing stock FlightCamera; no streaming or capture pipeline.
- Added automated KSP 1.12.5 build and GameData packaging.