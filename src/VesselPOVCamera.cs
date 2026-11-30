using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VesselPOV
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class VesselPOVCamera : MonoBehaviour
    {
        private const string LockId = "VesselPOV_CameraModeKeys";
        private const float SafetyMargin = 0.5f;
        private const float MinPovFov = 20f;
        private const float MaxPovFov = 120f;
        private const float FovPerWheelNotch = 4f;

        private FlightCamera camera;
        private Transform oldParent;
        private Vector3 oldLocalPosition, oldLocalScale;
        private Quaternion oldLocalRotation;
        private float oldFlightFov, oldNearClip;
        private FlightCamera.Modes oldMode;
        private bool oldUpdateActive;
        private bool active, entering, locked;
        private Vessel vessel;
        private readonly List<View> views = new List<View>();
        private int index;
        private float lookYaw, lookPitch;
        private bool lookChanged;

        private sealed class View
        {
            public string Name;
            public Transform Anchor;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public float FieldOfView = 60f;

            public View(string name, Transform anchor, Vector3 localPosition, Quaternion localRotation)
            {
                Name = name;
                Anchor = anchor;
                LocalPosition = localPosition;
                LocalRotation = localRotation;
            }
        }

        private void Start()
        {
            GameEvents.OnCameraChange.Add(OnCameraModeChanged);
            UpdateLock();

            Debug.Log("[VesselPOV] Loaded. C cycles stock exterior -> VesselPOV -> IVA (when a usable crewed IVA exists) -> stock exterior. F8 remains a direct POV toggle. FlightCamera is attached directly to existing vessel/part transforms; no extra camera is created.");
        }

        private void OnDestroy()
        {
            GameEvents.OnCameraChange.Remove(OnCameraModeChanged);
            StopPov();

            if (locked)
            {
                InputLockManager.RemoveControlLock(LockId);
                locked = false;
            }
        }

        private static bool IsIvaMode(CameraManager.CameraMode mode)
        {
            return mode == CameraManager.CameraMode.IVA ||
                   mode == CameraManager.CameraMode.Internal;
        }

        private static bool IsCameraModeKeyDown()
        {
            // Read the raw default key as well as KSP's configured binding. The
            // raw check remains visible even when KSP processes C first.
            bool pressed = Input.GetKeyDown(KeyCode.C);
            if (GameSettings.CAMERA_MODE != null)
                pressed |= GameSettings.CAMERA_MODE.GetKeyDown(true);
            return pressed;
        }

        private void OnCameraModeChanged(CameraManager.CameraMode mode)
        {
            // Keep the Camera Mode key for VesselPOV while in external flight
            // camera mode, but release it in IVA so stock C controls remain native.
            UpdateLock();
        }

        private void Update()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
                return;

            UpdateLock();

            if (MapView.MapIsEnabled)
            {
                if (active)
                    StopPov();
                return;
            }

            CameraManager manager = CameraManager.Instance;
            if (manager == null || entering)
                return;

            bool inIva = IsIvaMode(manager.currentCameraMode);
            bool directTogglePressed = Input.GetKeyDown(KeyCode.F8);

            // Deliberately do not read/consume the Camera Mode binding in IVA.
            // KSP retains native control there, including its return to external.
            bool cameraModePressed = !inIva && IsCameraModeKeyDown();

            if (active)
            {
                if (cameraModePressed)
                {
                    CycleFromPov();
                    return;
                }

                if (directTogglePressed)
                {
                    StopPov();
                    Message("Camera: Stock exterior");
                    return;
                }

                bool cameraNextPressed = GameSettings.CAMERA_NEXT != null
                    ? GameSettings.CAMERA_NEXT.GetKeyDown(true)
                    : Input.GetKeyDown(KeyCode.V);

                if (cameraNextPressed)
                    NextView();

                HandleFovInput();
                HandleLookInput();
                return;
            }

            // F8 remains a direct toggle from either exterior or IVA.
            if (directTogglePressed)
            {
                BeginPov();
                return;
            }

            // In external flight view, C enters VesselPOV first. In IVA, native
            // KSP owns C and returns to the external camera as usual.
            if (!inIva && cameraModePressed)
                BeginPov();
        }

        private void CycleFromPov()
        {
            Vessel currentVessel = vessel != null ? vessel : FlightGlobals.ActiveVessel;
            int crewCount = currentVessel != null ? currentVessel.GetCrewCount() : 0;

            // Restore the stock FlightCamera before asking KSP to activate an IVA.
            StopPov();

            CameraManager manager = CameraManager.Instance;
            if (crewCount > 0 && manager != null && manager.SetCameraIVA())
            {
                Message("Camera: Stock IVA");
                return;
            }

            Message(crewCount > 0
                ? "No usable IVA camera; Camera: Stock exterior"
                : "No crew aboard; Camera: Stock exterior");
        }

        private void LateUpdate()
        {
            if (!active)
                return;

            if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight ||
                FlightGlobals.ActiveVessel == null ||
                FlightGlobals.ActiveVessel != vessel)
            {
                StopPov();
                return;
            }

            if (views.Count == 0 || views[index].Anchor == null)
            {
                Debug.LogWarning("[VesselPOV] Current camera anchor is no longer available; leaving POV safely.");
                StopPov();
                return;
            }

            // Hullcam-style direct parenting means the camera follows the anchor
            // automatically. Only correct the hierarchy if another system steals it.
            if (camera != null && camera.transform.parent != views[index].Anchor)
            {
                Debug.LogWarning("[VesselPOV] FlightCamera parent changed externally; restoring the selected camera anchor.");
                ApplyView(false);
            }

            if (lookChanged)
                ApplyLookRotation();
        }

        private void UpdateLock()
        {
            bool inFlight = HighLogic.LoadedScene == GameScenes.FLIGHT && !MapView.MapIsEnabled;
            CameraManager manager = CameraManager.Instance;

            // VesselPOV owns C whenever the stock external flight camera is active.
            // In IVA, KSP regains the binding so C can return to external normally.
            bool ownsCameraModeKey = manager != null &&
                manager.currentCameraMode != CameraManager.CameraMode.Map &&
                !IsIvaMode(manager.currentCameraMode);

            bool wantLock = inFlight && ownsCameraModeKey;

            if (wantLock && !locked)
            {
                InputLockManager.SetControlLock(ControlTypes.CAMERAMODES, LockId);
                locked = true;
            }
            else if (!wantLock && locked)
            {
                InputLockManager.RemoveControlLock(LockId);
                locked = false;
            }
        }

        private void BeginPov()
        {
            if (active || entering || FlightGlobals.ActiveVessel == null)
                return;

            vessel = FlightGlobals.ActiveVessel;
            if (CameraManager.Instance == null)
                return;

            InputLockManager.SetControlLock(ControlTypes.CAMERAMODES, LockId);
            locked = true;

            if (CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                CameraManager.Instance.SetCameraFlight();

            entering = true;
            StartCoroutine(EnterAfterSwitch(vessel));
        }

        private IEnumerator EnterAfterSwitch(Vessel target)
        {
            // Let CameraManager complete the IVA -> Flight transition before taking
            // over the external FlightCamera.
            yield return null;
            yield return new WaitForEndOfFrame();
            entering = false;

            if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                target == null ||
                FlightGlobals.ActiveVessel != target ||
                CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
            {
                UpdateLock();
                yield break;
            }

            camera = FlightCamera.fetch;
            if (camera == null || !camera.enabled || camera.mainCamera == null || !camera.mainCamera.enabled)
            {
                Message("POV unavailable: stock flight camera is not enabled");
                UpdateLock();
                yield break;
            }

            List<View> built = BuildViews(target);
            if (built.Count == 0)
            {
                Message("POV unavailable: no valid camera positions");
                UpdateLock();
                yield break;
            }

            oldParent = camera.transform.parent;
            oldLocalPosition = camera.transform.localPosition;
            oldLocalRotation = camera.transform.localRotation;
            oldLocalScale = camera.transform.localScale;
            oldFlightFov = camera.FieldOfView;
            oldNearClip = camera.mainCamera.nearClipPlane;
            oldMode = camera.mode;
            oldUpdateActive = camera.updateActive;

            // Do not change the FlightCamera pivot, create a second camera, or make
            // a new parent object. Hullcam VDS uses this direct existing-transform
            // attachment pattern for its part-mounted cameras.
            camera.DeactivateUpdate();

            views.Clear();
            views.AddRange(built);
            index = 0;
            lookYaw = 0f;
            lookPitch = 0f;
            lookChanged = false;
            active = true;

            ApplyView(true);

            Debug.Log(
                "[VesselPOV] Activated on " + target.vesselName +
                "; parts=" + target.parts.Count +
                "; docking views=" + CountDockingViews() +
                "; vesselSize=" + target.vesselSize.ToString("F2") + ".");
        }

        private int CountDockingViews()
        {
            int count = 0;
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i].Name.StartsWith("Docking Port - ", StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        private List<View> BuildViews(Vessel activeVessel)
        {
            List<View> result = new List<View>();
            if (activeVessel == null || activeVessel.vesselTransform == null)
                return result;

            // Use KSP's maintained vessel bounds. Vessel.UpdateVesselSize() already
            // calculates these when the part count changes; do not rescan every
            // renderer and collider in a large station ourselves.
            Vector3 size = activeVessel.vesselSize;
            if (size.sqrMagnitude < 0.01f)
                size = new Vector3(2f, 2f, 2f);

            Vector3 center = activeVessel.vesselTransform.position;
            Quaternion frame = GetVesselFacingRotation(activeVessel);
            Vector3 forward = (frame * Vector3.forward).normalized;
            Vector3 up = (frame * Vector3.up).normalized;
            Vector3 right = (frame * Vector3.right).normalized;

            // vesselSize is KSP's world-axis-aligned bounding size. Project its
            // half extents onto the camera direction to get a conservative support
            // distance without allocating renderer/collider arrays.
            float frontRadius = SupportRadius(size, forward);
            float aftRadius = SupportRadius(size, -forward);
            float sideRadius = SupportRadius(size, right);

            Transform vesselAnchor = activeVessel.ReferenceTransform != null
                ? activeVessel.ReferenceTransform
                : activeVessel.vesselTransform;

            // Docking ports use their own existing node transform. KSP's blue/+Z
            // docking axis is the outward direction; 50 cm gives local hull clearance.
            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD || part.Modules == null)
                    continue;

                foreach (PartModule module in part.Modules)
                {
                    ModuleDockingNode dockingNode = module as ModuleDockingNode;
                    if (dockingNode == null)
                        continue;

                    Transform node = dockingNode.nodeTransform;
                    if (node == null && !String.IsNullOrEmpty(dockingNode.nodeTransformName))
                        node = part.FindModelTransform(dockingNode.nodeTransformName);

                    if (node != null)
                    {
                        result.Add(new View(
                            "Docking Port - " + part.partInfo.title,
                            node,
                            new Vector3(0f, 0f, SafetyMargin),
                            Quaternion.identity));
                    }
                }
            }

            AddVesselView(
                result, "Front of Craft - Looking Forward", vesselAnchor,
                center + forward * (frontRadius + SafetyMargin),
                Quaternion.LookRotation(forward, up));

            AddVesselView(
                result, "Aft of Craft - Looking Aft", vesselAnchor,
                center - forward * (aftRadius + SafetyMargin),
                Quaternion.LookRotation(-forward, up));

            // Falcon 9 booster/re-entry angle: mounted outside the starboard hull,
            // slightly forward of mid-stage, looking aft and slightly inward/down.
            Vector3 boosterPosition =
                center +
                right * (sideRadius + SafetyMargin) +
                forward * (frontRadius * 0.20f);

            Vector3 boosterDirection = (-forward - right * 0.16f - up * 0.08f).normalized;
            AddVesselView(
                result, "Booster Re-entry Camera - Hull Mounted, Looking Aft", vesselAnchor,
                boosterPosition,
                Quaternion.LookRotation(boosterDirection, up));

            AddVesselView(
                result, "Side View - 90 Degrees Starboard - Looking Outward", vesselAnchor,
                center + right * (sideRadius + SafetyMargin),
                Quaternion.LookRotation(right, up));

            Debug.Log(
                "[VesselPOV] Camera layout: size=" + size.ToString("F2") +
                ", front clearance=" + (frontRadius + SafetyMargin).ToString("F2") +
                "m, aft clearance=" + (aftRadius + SafetyMargin).ToString("F2") +
                "m, side clearance=" + (sideRadius + SafetyMargin).ToString("F2") + "m.");

            return result;
        }

        private static float SupportRadius(Vector3 worldAabbSize, Vector3 direction)
        {
            Vector3 half = worldAabbSize * 0.5f;
            return Mathf.Abs(direction.x) * half.x +
                   Mathf.Abs(direction.y) * half.y +
                   Mathf.Abs(direction.z) * half.z;
        }

        private static Quaternion GetVesselFacingRotation(Vessel activeVessel)
        {
            Transform reference = activeVessel != null && activeVessel.ReferenceTransform != null
                ? activeVessel.ReferenceTransform
                : (activeVessel != null ? activeVessel.vesselTransform : null);

            if (reference == null)
                return Quaternion.identity;

            // KSP's ReferenceTransform uses another local-axis convention.
            // -90° around X yields +Z=fore, +Y=top and +X=starboard.
            return reference.rotation * Quaternion.Euler(-90f, 0f, 0f);
        }

        private static void AddVesselView(
            List<View> list,
            string name,
            Transform anchor,
            Vector3 worldPosition,
            Quaternion worldRotation)
        {
            if (anchor == null)
                return;

            Vector3 localPosition = anchor.InverseTransformPoint(worldPosition);
            Quaternion localRotation = Quaternion.Inverse(anchor.rotation) * worldRotation;
            list.Add(new View(name, anchor, localPosition, localRotation));
        }

        private void HandleFovInput()
        {
            if (!active || views.Count == 0)
                return;

            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!altHeld)
                return;

            float wheel = GameSettings.AXIS_MOUSEWHEEL != null
                ? GameSettings.AXIS_MOUSEWHEEL.GetAxis()
                : Input.GetAxis("Mouse ScrollWheel");

            if (Mathf.Abs(wheel) < 0.001f)
                return;

            View view = views[index];
            view.FieldOfView = Mathf.Clamp(
                view.FieldOfView - wheel * FovPerWheelNotch * 10f,
                MinPovFov,
                MaxPovFov);

            ApplyFieldOfView(view);
            Message("POV FOV: " + view.FieldOfView.ToString("F0") + "°");
        }

        private void HandleLookInput()
        {
            if (!active || camera == null || views.Count == 0)
                return;

            float sensitivity = Mathf.Max(0.001f, camera.orbitSensitivity);

            // Match stock KSP FlightCamera: middle mouse drag rotates the view
            // in place. The camera does not translate or orbit around the vessel.
            if (Input.GetMouseButton(2))
            {
                lookYaw += Input.GetAxis("Mouse X") * sensitivity * 0.5f;
                lookPitch -= Input.GetAxis("Mouse Y") * sensitivity * 0.5f;
                lookChanged = true;
            }

            // Configured KSP camera-orbit keyboard bindings.
            float keyStep = Time.unscaledDeltaTime;
            if (GameSettings.CAMERA_ORBIT_LEFT.GetKey())
            {
                lookYaw += keyStep;
                lookChanged = true;
            }
            if (GameSettings.CAMERA_ORBIT_RIGHT.GetKey())
            {
                lookYaw -= keyStep;
                lookChanged = true;
            }
            if (GameSettings.CAMERA_ORBIT_UP.GetKey())
            {
                lookPitch += keyStep;
                lookChanged = true;
            }
            if (GameSettings.CAMERA_ORBIT_DOWN.GetKey())
            {
                lookPitch -= keyStep;
                lookChanged = true;
            }

            // Configured controller/axis bindings.
            float headingAxis = GameSettings.AXIS_CAMERA_HDG != null
                ? GameSettings.AXIS_CAMERA_HDG.GetAxis()
                : 0f;
            float pitchAxis = GameSettings.AXIS_CAMERA_PITCH != null
                ? GameSettings.AXIS_CAMERA_PITCH.GetAxis()
                : 0f;

            if (Mathf.Abs(headingAxis) > 0.001f || Mathf.Abs(pitchAxis) > 0.001f)
            {
                lookYaw += headingAxis * sensitivity;
                lookPitch -= pitchAxis * sensitivity;
                lookChanged = true;
            }

            lookPitch = Mathf.Clamp(lookPitch, -85f * Mathf.Deg2Rad, 85f * Mathf.Deg2Rad);
            lookYaw = Mathf.Repeat(lookYaw + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;

            if (lookChanged)
                ApplyLookRotation();
        }

        private void ApplyLookRotation()
        {
            if (!active || camera == null || views.Count == 0 || views[index].Anchor == null)
                return;

            View view = views[index];
            Quaternion lookOffset = Quaternion.Euler(
                -lookPitch * Mathf.Rad2Deg,
                lookYaw * Mathf.Rad2Deg,
                0f);

            camera.transform.localRotation = view.LocalRotation * lookOffset;
        }

        private void NextView()
        {
            if (!active || views.Count == 0)
                return;

            index = (index + 1) % views.Count;
            ApplyView(true);
        }

        private void ApplyView(bool resetLook)
        {
            if (camera == null || views.Count == 0 || views[index].Anchor == null)
                return;

            View view = views[index];

            if (resetLook)
            {
                lookYaw = 0f;
                lookPitch = 0f;
                lookChanged = false;
            }

            // Hullcam VDS pattern: parent the existing FlightCamera directly to the
            // selected part/node/reference transform and set local pose. No world-space
            // rig movement, extra parent, renderer scan, or second Unity Camera.
            camera.transform.SetParent(view.Anchor, false);
            camera.transform.localPosition = view.LocalPosition;
            camera.transform.localRotation = view.LocalRotation;
            camera.transform.localScale = Vector3.one;

            ApplyFieldOfView(view);

            Debug.Log(
                "[VesselPOV] Selected " + view.Name +
                ", anchor=" + view.Anchor.name +
                ", localPosition=" + view.LocalPosition.ToString("F2") +
                ", FOV=" + view.FieldOfView.ToString("F1") +
                ", near=" + camera.mainCamera.nearClipPlane.ToString("F3") +
                ", far=" + camera.mainCamera.farClipPlane.ToString("F0") + ".");

            Message("POV: " + view.Name + " (" + (index + 1) + "/" + views.Count + ")");
        }

        private void ApplyFieldOfView(View view)
        {
            if (camera == null || view == null)
                return;

            view.FieldOfView = Mathf.Clamp(view.FieldOfView, MinPovFov, MaxPovFov);
            camera.SetFoV(view.FieldOfView);
        }

        private void StopPov()
        {
            if (!active && camera == null)
            {
                entering = false;
                UpdateLock();
                return;
            }

            FlightCamera flightCamera = camera != null ? camera : FlightCamera.fetch;
            if (flightCamera != null)
            {
                try
                {
                    flightCamera.transform.SetParent(oldParent, false);
                    flightCamera.transform.localPosition = oldLocalPosition;
                    flightCamera.transform.localRotation = oldLocalRotation;
                    flightCamera.transform.localScale = oldLocalScale;
                    flightCamera.mode = oldMode;
                    flightCamera.SetFoV(oldFlightFov);

                    if (flightCamera.mainCamera != null)
                        flightCamera.mainCamera.nearClipPlane = oldNearClip;

                    if (oldUpdateActive)
                        flightCamera.ActivateUpdate();
                    else
                        flightCamera.DeactivateUpdate();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[VesselPOV] Camera restore warning: " + ex);
                }
            }

            active = false;
            entering = false;
            camera = null;
            vessel = null;
            views.Clear();
            index = 0;
            lookYaw = 0f;
            lookPitch = 0f;
            lookChanged = false;
            UpdateLock();
        }

        private static void Message(string text)
        {
            ScreenMessages.PostScreenMessage(text, 2f, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}