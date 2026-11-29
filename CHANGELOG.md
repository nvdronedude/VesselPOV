# Changelog

## 0.1.6
- Refresh the live POV camera pose during LateUpdate as well as KSP TimingManager.BetterLateThanNever, following Camera Tools Continued's per-frame plus post-Krakensbane approach.
- Log one diagnostic line whenever a POV is selected: world camera position, vessel CoM, distance from CoM, FOV, and near/far clip range.

## 0.1.5
- Replaced Unity OnPreCull camera movement with KSP TimingManager BetterLateThanNever updates, matching Camera Tools Continued's post-Krakensbane timing.
- Removed the forced 0.03 m near clip plane; preserve KSP's stock near clipping distance.
- Set FOV only through FlightCamera.SetFoV().
- Limited the CAMERAMODES input lock to POV ownership/transitions only; never hold it for the duration of IVA.
- Outside VesselPOV, KSP handles native Camera Next (V) input.

## 0.1.4
- Replaced vessel.transform coordinates with live Vessel.CoM plus the corrected ReferenceTransform facing frame.
- Added spatial audio-listener movement with the POV rig.
- Removed global flight-scene camera input lock.