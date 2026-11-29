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
        private const float PovNearClip = 0.03f;
        private const float MinPovFov = 20f;
        private const float MaxPovFov = 120f;
        private const float FovPerWheelNotch = 4f;

        private FlightCamera camera;
        private GameObject cameraParent;
        private Transform oldParent, oldTarget;
        private Vector3 oldPosition, oldScale;
        private Quaternion oldRotation;
        private float oldMainFov, oldFlightFov, oldNear;
        private FlightCamera.Modes oldMode;
        private FlightCamera.TargetMode oldTargetMode;
        private bool oldUpdate, active, entering, locked, preCullRegistered;
        private Vessel vessel;
        private readonly List<View> views = new List<View>();
        private int index;
        private float scrollAccumulator;

        private sealed class View
        {
            public string Name;
            public Transform Anchor;
            public Vector3 Position;
            public Quaternion Rotation;
            public float FieldOfView = 60f;

            public View(string name, Transform anchor, Vector3 position, Quaternion rotation)
            {
                Name = name;
                Anchor = anchor;
                Position = position;
                Rotation = rotation;
            }
        }

        private void Start()
        {
            UpdateLock();
            Debug.Log("[VesselPOV] Loaded. Uses the user's stock Camera Mode and Camera Next key bindings.");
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
                scrollAccumulator = 0f;
                return;
            }

            if (entering)
                return;

            // Read the actual KSP bindings rather than hard-coding C and V.
            // GetKeyDown(true) is intentional: this addon owns camera-mode input while in Flight
            // and applies its own CAMERAMODES input lock to prevent duplicate stock handling.
            bool cameraModePressed = GameSettings.CAMERA_MODE != null
                ? GameSettings.CAMERA_MODE.GetKeyDown(true)
                : Input.GetKeyDown(KeyCode.C);

            bool cameraNextPressed = GameSettings.CAMERA_NEXT != null
                ? GameSettings.CAMERA_NEXT.GetKeyDown(true)
                : Input.GetKeyDown(KeyCode.V);

            if (cameraModePressed)
            {
                CycleCamera();
                return;
            }

            if (active)
            {
                if (cameraNextPressed)
                    NextView();

                HandleAltScroll();
            }
            else
            {
                scrollAccumulator = 0f;

                // Preserve stock V behaviour outside VesselPOV.
                if (cameraNextPressed)
                    CycleStockCameraStyle();
            }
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
                Rebuild();
                return;
            }

            ApplyActiveCameraPose();
        }

        private void OnDestroy()
        {
            StopPov();

            if (locked)
                InputLockManager.RemoveControlLock(LockId);
        }

        private void UpdateLock()
        {
            bool wantLock = HighLogic.LoadedScene == GameScenes.FLIGHT && !MapView.MapIsEnabled;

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

        private void CycleCamera()
        {
            if (active)
            {
                StopPov();
                Message("Camera: Stock exterior");
                return;
            }

            CameraManager manager = CameraManager.Instance;
            if (manager == null)
                return;

            if (manager.currentCameraMode == CameraManager.CameraMode.IVA ||
                manager.currentCameraMode == CameraManager.CameraMode.Internal)
            {
                BeginPov();
                return;
            }

            if (manager.currentCameraMode == CameraManager.CameraMode.Flight ||
                manager.currentCameraMode == CameraManager.CameraMode.External)
            {
                if (manager.SetCameraIVA())
                    Message("Camera: Interior (stock / FreeIVA)");
                else
                    BeginPov();
            }
        }

        private void CycleStockCameraStyle()
        {
            CameraManager manager = CameraManager.Instance;
            FlightCamera flightCamera = FlightCamera.fetch;

            if (manager == null || flightCamera == null)
                return;

            if (manager.currentCameraMode == CameraManager.CameraMode.Flight ||
                manager.currentCameraMode == CameraManager.CameraMode.External)
            {
                flightCamera.SetNextMode();
            }
        }

        private void BeginPov()
        {
            if (active || entering || FlightGlobals.ActiveVessel == null)
                return;

            vessel = FlightGlobals.ActiveVessel;

            if (CameraManager.Instance == null)
                return;

            if (CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                CameraManager.Instance.SetCameraFlight();

            entering = true;
            StartCoroutine(EnterAfterSwitch(vessel));
        }

        private IEnumerator EnterAfterSwitch(Vessel target)
        {
            yield return null;
            entering = false;

            if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                target == null ||
                FlightGlobals.ActiveVessel != target ||
                CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                yield break;

            camera = FlightCamera.fetch;

            if (camera == null || camera.mainCamera == null)
            {
                Message("POV unavailable: flight camera not ready");
                yield break;
            }

            List<View> built = BuildViews(target);

            if (built.Count == 0)
            {
                Message("POV unavailable: no camera positions");
                yield break;
            }

            oldParent = camera.transform.parent;
            oldPosition = camera.transform.localPosition;
            oldRotation = camera.transform.localRotation;
            oldScale = camera.transform.localScale;
            oldTarget = camera.Target;
            oldTargetMode = camera.targetMode;
            oldMode = camera.mode;
            oldFlightFov = camera.FieldOfView;
            oldMainFov = camera.mainCamera.fieldOfView;
            oldNear = camera.mainCamera.nearClipPlane;
            oldUpdate = camera.updateActive;

            // Do not parent FlightCamera directly to the vessel/part hierarchy.
            // KSP camera mods commonly use a neutral parent and move that parent instead.
            cameraParent = new GameObject("VesselPOV.CameraParent");
            cameraParent.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);

            camera.SetTargetNone();
            camera.mode = FlightCamera.Modes.FREE;
            camera.transform.SetParent(cameraParent.transform, false);
            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;
            camera.transform.localScale = Vector3.one;
            camera.DeactivateUpdate();

            views.Clear();
            views.AddRange(built);
            index = 0;
            active = true;
            ApplyView();

            Camera.onPreCull += OnCameraPreCull;
            preCullRegistered = true;
        }

        private List<View> BuildViews(Vessel activeVessel)
        {
            List<View> result = new List<View>();

            if (activeVessel == null || activeVessel.transform == null)
                return result;

            Vector3 min;
            Vector3 max;

            if (!TryGetVesselBounds(activeVessel, out min, out max))
            {
                min = new Vector3(-0.5f, -0.5f, -0.5f);
                max = new Vector3(0.5f, 0.5f, 0.5f);
            }

            Vector3 center = (min + max) * 0.5f;
            float length = Mathf.Max(max.z - min.z, 0.01f);
            float width = Mathf.Max(max.x - min.x, 0.01f);

            // Docking node local +Y is the port-facing direction in KSP's docking-port frame.
            // Move 50 cm out along that normal and rotate the camera's +Z view axis onto +Y.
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
                        // KSP docking transforms face along their local +Z / blue axis.
                        // Use the node's actual world forward (not its local up axis).
                        Vector3 outwardWorld = node.forward.normalized;
                        Vector3 outwardLocal = activeVessel.transform.InverseTransformDirection(outwardWorld).normalized;
                        Vector3 nodeLocal = activeVessel.transform.InverseTransformPoint(node.position);

                        // Place the camera beyond the furthest point of the whole vessel along
                        // this docking axis, then add the 0.50 m clearance. This avoids clipping
                        // even when a port transform sits slightly inside a custom part's mesh.
                        float furthestProjection = GetMaxProjection(min, max, outwardLocal);
                        float offset = Mathf.Max(
                            SafetyMargin,
                            furthestProjection - Vector3.Dot(nodeLocal, outwardLocal) + SafetyMargin);

                        Vector3 cameraWorld = node.position + outwardWorld * offset;
                        Vector3 cameraLocal = node.InverseTransformPoint(cameraWorld);

                        result.Add(new View(
                            "Docking Port - " + part.partInfo.title,
                            node,
                            cameraLocal,
                            Quaternion.identity));
                    }
                }
            }

            // All three external views are placed beyond the complete visible/collider envelope.
            // A fixed 0.50 m margin is deliberately independent of vessel size, so the same
            // clearance applies to tiny probes and 5 m launch vehicles.
            result.Add(new View(
                "Front of Craft - Looking Forward",
                activeVessel.transform,
                new Vector3(center.x, center.y, max.z + SafetyMargin),
                Quaternion.LookRotation(Vector3.forward, Vector3.up)));

            result.Add(new View(
                "Aft of Craft - Looking Aft",
                activeVessel.transform,
                new Vector3(center.x, center.y, min.z - SafetyMargin),
                Quaternion.LookRotation(Vector3.back, Vector3.up)));

            // Falcon 9 style booster/re-entry camera: mounted just outside the starboard hull,
            // near the forward quarter of the stage, looking aft and slightly back toward the skin.
            float boosterCameraZ = Mathf.Lerp(max.z, min.z, 0.18f);
            Vector3 boosterDirection = new Vector3(-0.20f, -0.08f, -1f).normalized;

            result.Add(new View(
                "Booster Re-entry Camera - Hull Mounted, Looking Aft",
                activeVessel.transform,
                new Vector3(max.x + SafetyMargin, center.y, boosterCameraZ),
                Quaternion.LookRotation(boosterDirection, Vector3.up)));

            result.Add(new View(
                "Side View - 90 Degrees Starboard - Looking Outward",
                activeVessel.transform,
                new Vector3(max.x + SafetyMargin, center.y, center.z),
                Quaternion.LookRotation(Vector3.right, Vector3.up)));

            Debug.Log(
                "[VesselPOV] Bounds for " + activeVessel.vesselName +
                ": " + width.ToString("F2") + " m wide, " +
                length.ToString("F2") + " m long. External clearance: " +
                SafetyMargin.ToString("F2") + " m.");

            return result;
        }

        private static float GetMaxProjection(Vector3 min, Vector3 max, Vector3 direction)
        {
            Vector3 support = new Vector3(
                direction.x >= 0f ? max.x : min.x,
                direction.y >= 0f ? max.y : min.y,
                direction.z >= 0f ? max.z : min.z);

            return Vector3.Dot(support, direction);
        }

        private bool TryGetVesselBounds(Vessel activeVessel, out Vector3 min, out Vector3 max)
        {
            min = Vector3.zero;
            max = Vector3.zero;
            bool hasBounds = false;
            Transform vesselTransform = activeVessel.transform;

            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD)
                    continue;

                // Include actual visible model bounds, not effects such as smoke/trails.
                Renderer[] renderers = part.GetComponentsInChildren<Renderer>(true);

                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                        continue;

                    string rendererType = renderer.GetType().Name;
                    if (rendererType == "ParticleSystemRenderer" ||
                        rendererType == "TrailRenderer" ||
                        rendererType == "LineRenderer")
                        continue;

                    EncapsulateWorldBounds(renderer.bounds, vesselTransform, ref min, ref max, ref hasBounds);
                }

                // Colliders catch fairings, invisible physical shells, and model areas where
                // render bounds alone may be too small. Trigger volumes are intentionally skipped.
                Collider[] colliders = part.GetComponentsInChildren<Collider>(true);

                foreach (Collider collider in colliders)
                {
                    if (collider == null || !collider.enabled || collider.isTrigger ||
                        !collider.gameObject.activeInHierarchy)
                        continue;

                    EncapsulateWorldBounds(collider.bounds, vesselTransform, ref min, ref max, ref hasBounds);
                }

                Vector3 partPosition = vesselTransform.InverseTransformPoint(part.transform.position);
                EncapsulatePoint(partPosition, ref min, ref max, ref hasBounds);
            }

            return hasBounds;
        }

        private static void EncapsulateWorldBounds(
            Bounds worldBounds,
            Transform reference,
            ref Vector3 min,
            ref Vector3 max,
            ref bool initialized)
        {
            Vector3 bMin = worldBounds.min;
            Vector3 bMax = worldBounds.max;

            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 corner = new Vector3(
                            x == 0 ? bMin.x : bMax.x,
                            y == 0 ? bMin.y : bMax.y,
                            z == 0 ? bMin.z : bMax.z);

                        Vector3 localCorner = reference.InverseTransformPoint(corner);
                        EncapsulatePoint(localCorner, ref min, ref max, ref initialized);
                    }
                }
            }
        }

        private static void EncapsulatePoint(
            Vector3 point,
            ref Vector3 min,
            ref Vector3 max,
            ref bool initialized)
        {
            if (!initialized)
            {
                min = point;
                max = point;
                initialized = true;
            }
            else
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
        }

        private void HandleAltScroll()
        {
            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!altHeld || !active || views.Count == 0)
                return;

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) < 0.001f)
                return;

            // Alt + wheel adjusts the current view's FOV only; it never changes the POV index.
            // Wheel up narrows the FOV (zooms in), wheel down widens it.
            View view = views[index];
            view.FieldOfView = Mathf.Clamp(
                view.FieldOfView - wheel * FovPerWheelNotch * 10f,
                MinPovFov,
                MaxPovFov);

            ApplyFieldOfView(view);
            Message("POV FOV: " + view.FieldOfView.ToString("F0") + "°");
        }

        private void NextView()
        {
            CycleView(1);
        }

        private void PreviousView()
        {
            CycleView(-1);
        }

        private void CycleView(int direction)
        {
            if (!active || views.Count == 0)
                return;

            for (int i = 0; i < views.Count; i++)
            {
                index = (index + direction + views.Count) % views.Count;

                if (views[index].Anchor != null)
                {
                    ApplyView();
                    return;
                }
            }

            StopPov();
        }

        private void Rebuild()
        {
            if (!active || vessel == null)
                return;

            List<View> fresh = BuildViews(vessel);

            if (fresh.Count == 0)
            {
                StopPov();
                return;
            }

            views.Clear();
            views.AddRange(fresh);
            index = 0;
            ApplyView();
        }

        private void ApplyView()
        {
            if (camera == null || cameraParent == null || views.Count == 0 || views[index].Anchor == null)
                return;

            ApplyActiveCameraPose();
            ApplyFieldOfView(views[index]);

            if (camera.mainCamera != null)
                camera.mainCamera.nearClipPlane = PovNearClip;

            Message("POV: " + views[index].Name + " (" + (index + 1) + "/" + views.Count + ")");
        }

        // FlightCamera stays at local identity under an independent parent object.
        // The parent follows the selected vessel/part anchor, avoiding direct parenting
        // of the camera rig into animated/physics-driven part hierarchies.
        private void ApplyActiveCameraPose()
        {
            if (!active || camera == null || cameraParent == null || views.Count == 0)
                return;

            View view = views[index];
            if (view.Anchor == null)
                return;

            Vector3 worldPosition = view.Anchor.TransformPoint(view.Position);
            Quaternion worldRotation = view.Anchor.rotation * view.Rotation;
            cameraParent.transform.SetPositionAndRotation(worldPosition, worldRotation);

            if (camera.transform.parent != cameraParent.transform)
            {
                Debug.LogWarning("[VesselPOV] FlightCamera parent was changed externally; restoring VesselPOV camera parent.");
                camera.transform.SetParent(cameraParent.transform, false);
            }

            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;
            camera.transform.localScale = Vector3.one;

            if (camera.Target != null)
                camera.SetTargetNone();

            camera.DeactivateUpdate();
        }

        // Re-apply the pose immediately before the owned FlightCamera renders. This catches
        // late floating-origin/Krakensbane transform corrections that happen after LateUpdate.
        private void OnCameraPreCull(Camera renderingCamera)
        {
            if (!active || camera == null || camera.mainCamera == null || renderingCamera != camera.mainCamera)
                return;

            ApplyActiveCameraPose();
        }

        private void ApplyFieldOfView(View view)
        {
            if (camera == null || view == null)
                return;

            float fov = Mathf.Clamp(view.FieldOfView, MinPovFov, MaxPovFov);
            view.FieldOfView = fov;
            camera.FieldOfView = fov;
            camera.SetFoV(fov);
        }

        private void StopPov()
        {
            if (preCullRegistered)
            {
                Camera.onPreCull -= OnCameraPreCull;
                preCullRegistered = false;
            }

            if (!active && camera == null && cameraParent == null)
                return;

            FlightCamera flightCamera = camera != null ? camera : FlightCamera.fetch;

            if (flightCamera != null)
            {
                try
                {
                    flightCamera.SetTargetNone();
                    flightCamera.DeactivateUpdate();

                    // Reattach to the exact stock parent and restore its local pose.
                    flightCamera.transform.SetParent(oldParent, false);
                    flightCamera.transform.localPosition = oldPosition;
                    flightCamera.transform.localRotation = oldRotation;
                    flightCamera.transform.localScale = oldScale;
                    flightCamera.mode = oldMode;
                    flightCamera.FieldOfView = oldFlightFov;
                    flightCamera.SetFoV(oldMainFov);

                    if (flightCamera.mainCamera != null)
                        flightCamera.mainCamera.nearClipPlane = oldNear;

                    if (oldUpdate)
                        flightCamera.ActivateUpdate();
                    else
                        flightCamera.DeactivateUpdate();

                    if (oldTarget != null &&
                        (FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel == vessel))
                    {
                        flightCamera.SetTarget(oldTarget, false, oldTargetMode);
                    }
                    else if (HighLogic.LoadedScene == GameScenes.FLIGHT && FlightGlobals.ActiveVessel != null)
                    {
                        FlightCamera.SetTarget(FlightGlobals.ActiveVessel);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[VesselPOV] Camera restore warning: " + ex);
                }
            }

            if (cameraParent != null)
            {
                Destroy(cameraParent);
                cameraParent = null;
            }

            active = false;
            entering = false;
            vessel = null;
            camera = null;
            views.Clear();
            index = 0;
        }

        private static void Message(string text)
        {
            ScreenMessages.PostScreenMessage(text, 2f, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}