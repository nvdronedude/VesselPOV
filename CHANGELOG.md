# Changelog

## 0.1.5
- Replaced Unity OnPreCull camera movement with KSP TimingManager BetterLateThanNever updates, matching Camera Tools Continued's post-Krakensbane timing.
- Removed the forced 0.03 m near clip plane; preserve KSP's stock near clipping distance to avoid degrading depth-buffer precision.
- Set FOV only through FlightCamera.SetFoV(), matching Camera Tools Continued's FOV path.
- Limited the CAMERAMODES input lock to POV ownership/transitions only; never hold it for the duration of IVA, so stock IVA switching and crew selection remain available.
- Outside VesselPOV, no longer intercept or reimplement stock Camera Next (V); KSP handles it natively.
- Kept the live CoM and ReferenceTransform coordinate frame and spatial AudioListener tracking.

## 0.1.4
- Replaced vessel.transform coordinates with live Vessel.CoM plus the corrected ReferenceTransform facing frame.
- Added spatial audio-listener movement with the POV rig.
- Removed global flight-scene camera input lock.

## 0.1.3
- Changed Alt + mouse wheel to adjust the current POV's FOV.
- Moved FlightCamera under a neutral standalone camera parent.