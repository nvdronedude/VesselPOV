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
        private GameObject cameraParent;
        private GameObject audioListenerObject;
        private Transform oldParent, oldTarget, oldAudioParent;
        private Vector3 oldPosition, oldScale, oldAudioLocalPosition, oldAudioLocalScale;
        private Quaternion oldRotation, oldAudioLocalRotation;
        private float oldMainFov, oldFlightFov, oldNear;
        private FlightCamera.Modes oldMode;
        private FlightCamera.TargetMode oldTargetMode;
        private bool oldUpdate, oldAudioActive, active, entering, locked, timingRegistered;
        private Vessel vessel;
        private readonly List<View> views = new List<View>();
        private int index;
        private float manualOrbitYaw;
        private float manualOrbitPitch;
        private bool manualOrbitActive;

        private sealed class View
        {
            public string Name;
            public Transform Anchor;
            public Vector3 Position;
            public Quaternion Rotation;
            public float FieldOfView = 60f;
            public bool VesselFrame;

            public View(string name, Transform anchor, Vector3 position, Quaternion rotation, bool vesselFrame = false)
            {
                Name = name;
                Anchor = anchor;
                Position = position;
                Rotation = rotation;
                VesselFrame = vesselFrame;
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
                return;
            }

            if (entering)
                return;

            bool cameraModePressed = GameSettings.CAMERA_MODE != null
                ? GameSettings.CAMERA_MODE.GetKeyDown(true)
                : Input.GetKeyDown(KeyCode.C);

            if (cameraModePressed)
            {
                // In stock exterior KSP owns C and enters IVA normally. The mod only
                // handles IVA -> POV and POV -> stock exterior.
                CameraManager manager = CameraManager.Instance;
                if (active || (manager != null &&
                    (manager.currentCameraMode == CameraManager.CameraMode.IVA ||
                     manager.currentCameraMode == CameraManager.CameraMode.Internal)))
                    CycleCamera();

                return;
            }

            if (!active)
                return;

            bool cameraNextPressed = GameSettings.CAMERA_NEXT != null
                ? GameSettings.CAMERA_NEXT.GetKeyDown(true)
                : Input.GetKeyDown(KeyCode.V);

            if (cameraNextPressed)
                NextView();

            HandleAltScroll();
            HandleManualOrbitInput();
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

            if (views.Count == 0 || (!views[index].VesselFrame && views[index].Anchor == null))
            {
                Rebuild();
                return;
            }

            // Match Camera Tools Continued: refresh once per rendered frame, then also
            // apply the post-Krakensbane correction in BetterLateThanNever.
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
            bool inFlight = HighLogic.LoadedScene == GameScenes.FLIGHT && !MapView.MapIsEnabled;

            // Never lock controls for the duration of IVA: KSP must retain full control
            // of internal view switching and active-crew selection.
            bool wantLock = inFlight && (active || entering);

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

            // Let KSP's stock camera system handle external -> IVA. It owns cockpit
            // choice, active crew selection, and FreeIVA integration.
            if (manager.currentCameraMode == CameraManager.CameraMode.IVA ||
                manager.currentCameraMode == CameraManager.CameraMode.Internal)
            {
                BeginPov();
            }
        }

        private void BeginPov()
        {
            if (active || entering || FlightGlobals.ActiveVessel == null)
                return;

            vessel = FlightGlobals.ActiveVessel;

            if (CameraManager.Instance == null)
                return;

            // Block the C press that requests the IVA -> POV transition, then retain
            // the lock only while the POV camera is actually active.
            InputLockManager.SetControlLock(ControlTypes.CAMERAMODES, LockId);
            locked = true;

            if (CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                CameraManager.Instance.SetCameraFlight();

            entering = true;
            StartCoroutine(EnterAfterSwitch(vessel));
        }

        private IEnumerator EnterAfterSwitch(Vessel target)
        {
            // The stock C handler and IVA camera can finish their transition after this
            // addon sees the key. Keep the camera-mode lock and wait for Flight to be
            // stable before taking ownership of FlightCamera.
            int stableFlightFrames = 0;
            for (int frame = 0; frame < 8 && stableFlightFrames < 2; frame++)
            {
                yield return null;

                if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                    target == null ||
                    FlightGlobals.ActiveVessel != target ||
                    CameraManager.Instance == null)
                    break;

                CameraManager manager = CameraManager.Instance;
                if (manager.currentCameraMode == CameraManager.CameraMode.Flight)
                {
                    stableFlightFrames++;
                }
                else
                {
                    stableFlightFrames = 0;
                    if (manager.currentCameraMode == CameraManager.CameraMode.IVA ||
                        manager.currentCameraMode == CameraManager.CameraMode.Internal)
                        manager.SetCameraFlight();
                }
            }

            entering = false;

            if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                target == null ||
                FlightGlobals.ActiveVessel != target ||
                CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight ||
                stableFlightFrames < 2)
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

            // FlightCamera's spatial-audio listener is a separate GameObject in KSP.
            audioListenerObject = camera.AudioListenerGameObject;
            if (audioListenerObject != null && audioListenerObject.transform != camera.transform)
            {
                Transform listenerTransform = audioListenerObject.transform;
                oldAudioParent = listenerTransform.parent;
                oldAudioLocalPosition = listenerTransform.localPosition;
                oldAudioLocalRotation = listenerTransform.localRotation;
                oldAudioLocalScale = listenerTransform.localScale;
                oldAudioActive = audioListenerObject.activeSelf;
            }

            Vector3 cameraWorldPosition = camera.transform.position;
            Quaternion cameraWorldRotation = camera.transform.rotation;
            Vector3 vesselWorldOrigin = GetVesselWorldOrigin(target);

            // Match Camera Tools Continued: parent at vessel CoM, camera position in local offset.
            cameraParent = new GameObject("VesselPOV.CameraParent");
            // Camera Tools Continued uses an unrotated CoM parent and writes the actual
            // FlightCamera local pose. Keeping the parent rotation at identity avoids
            // rotating KSP's camera rig itself (which can upset its internal camera state).
            cameraParent.transform.SetPositionAndRotation(vesselWorldOrigin, Quaternion.identity);

            camera.SetTargetNone();
            // Preserve FlightCamera.mode. Camera Tools Continued deactivates Update()
            // without forcing FREE, retaining KSP's camera configuration.
            // SetParent with worldPositionStays=true preserves the exact stock pose;
            // the local pose is then explicitly expressed relative to the CoM parent.
            camera.transform.SetParent(cameraParent.transform, true);
            camera.transform.localPosition = cameraParent.transform.InverseTransformPoint(cameraWorldPosition);
            camera.transform.localRotation = cameraWorldRotation;
            camera.transform.localScale = Vector3.one;
            camera.DeactivateUpdate();

            if (audioListenerObject != null && audioListenerObject.transform != camera.transform)
            {
                // Follow the camera's local offset, not the CoM parent.
                audioListenerObject.transform.SetParent(camera.transform, false);
                audioListenerObject.transform.localPosition = Vector3.zero;
                audioListenerObject.transform.localRotation = Quaternion.identity;
                audioListenerObject.transform.localScale = Vector3.one;
                audioListenerObject.SetActive(true);
            }

            views.Clear();
            views.AddRange(built);
            index = 0;
            manualOrbitYaw = 0f;
            manualOrbitPitch = 0f;
            manualOrbitActive = false;
            active = true;
            ApplyView();

            TimingManager.FixedUpdateAdd(
                TimingManager.TimingStage.BetterLateThanNever,
                UpdateCameraPoseAfterKSP);
            timingRegistered = true;
        }

        private List<View> BuildViews(Vessel activeVessel)
        {
            List<View> result = new List<View>();
            if (activeVessel == null)
                return result;

            Vector3 min;
            Vector3 max;
            if (!TryGetVesselBounds(activeVessel, out min, out max))
            {
                min = new Vector3(-0.5f, -0.5f, -0.5f);
                max = new Vector3(0.5f, 0.5f, 0.5f);
            }

            Quaternion vesselFrame = GetVesselFacingRotation(activeVessel);
            Quaternion inverseFrame = Quaternion.Inverse(vesselFrame);
            Vector3 vesselOrigin = GetVesselWorldOrigin(activeVessel);
            Vector3 center = (min + max) * 0.5f;
            float length = Mathf.Max(max.z - min.z, 0.01f);
            float width = Mathf.Max(max.x - min.x, 0.01f);

            // Docking node local +Z (blue axis) points outward. Project the whole
            // vessel envelope along this axis and place the camera beyond it.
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
                    if (node == null)
                        continue;

                    Vector3 outwardWorld = node.forward.normalized;
                    Vector3 outwardLocal = (inverseFrame * outwardWorld).normalized;
                    Vector3 nodeLocal = inverseFrame * (node.position - vesselOrigin);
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
                        Quaternion.identity,
                        false));
                }
            }

            // KSP vessel-facing axes are X=starboard, Y=up, Z=forward. These positions
            // are offsets from the live CoM and vessel reference frame, not vessel.transform.
            result.Add(new View(
                "Front of Craft - Looking Forward",
                null,
                new Vector3(center.x, center.y, max.z + SafetyMargin),
                Quaternion.LookRotation(Vector3.forward, Vector3.up),
                true));

            result.Add(new View(
                "Aft of Craft - Looking Aft",
                null,
                new Vector3(center.x, center.y, min.z - SafetyMargin),
                Quaternion.LookRotation(Vector3.back, Vector3.up),
                true));

            // Falcon 9 booster-style hull camera: starboard side, near the forward quarter,
            // looking aft/down the booster toward the engine section.
            float boosterCameraZ = Mathf.Lerp(max.z, min.z, 0.18f);
            Vector3 boosterDirection = new Vector3(-0.20f, -0.08f, -1f).normalized;
            result.Add(new View(
                "Booster Re-entry Camera - Hull Mounted, Looking Aft",
                null,
                new Vector3(max.x + SafetyMargin, center.y, boosterCameraZ),
                Quaternion.LookRotation(boosterDirection, Vector3.up),
                true));

            result.Add(new View(
                "Side View - 90 Degrees Starboard - Looking Outward",
                null,
                new Vector3(max.x + SafetyMargin, center.y, center.z),
                Quaternion.LookRotation(Vector3.right, Vector3.up),
                true));

            Debug.Log(
                "[VesselPOV] Vessel frame for " + activeVessel.vesselName +
                ": CoM=" + vesselOrigin.ToString("F1") +
                ", bounds=" + width.ToString("F2") + " m wide x " +
                length.ToString("F2") + " m long, clearance=" +
                SafetyMargin.ToString("F2") + " m. Main body=" +
                (activeVessel.mainBody != null ? activeVessel.mainBody.bodyName : "unknown") + ".");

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

        private static Vector3 GetVesselWorldOrigin(Vessel activeVessel)
        {
            if (activeVessel == null)
                return Vector3.zero;

            // CoM follows the rendered loaded vessel through floating-origin/Krakensbane moves.
            if (activeVessel.loaded)
                return activeVessel.CoM;

            Vector3d world = activeVessel.GetWorldPos3D();
            return new Vector3((float)world.x, (float)world.y, (float)world.z);
        }

        private static Quaternion GetVesselFacingRotation(Vessel activeVessel)
        {
            if (activeVessel == null)
                return Quaternion.identity;

            // KSP ReferenceTransform axes differ from craft-facing camera axes.
            // -90° around X yields +Z=fore, +Y=top, +X=starboard.
            if (activeVessel.ReferenceTransform != null)
                return activeVessel.ReferenceTransform.rotation * Quaternion.Euler(-90f, 0f, 0f);

            if (activeVessel.transform != null)
                return activeVessel.transform.rotation * Quaternion.Euler(-90f, 0f, 0f);

            return Quaternion.identity;
        }

        private bool TryGetVesselBounds(Vessel activeVessel, out Vector3 min, out Vector3 max)
        {
            min = Vector3.zero;
            max = Vector3.zero;
            bool hasBounds = false;
            Quaternion inverseFrame = Quaternion.Inverse(GetVesselFacingRotation(activeVessel));
            Vector3 vesselOrigin = GetVesselWorldOrigin(activeVessel);

            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD)
                    continue;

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

                    EncapsulateWorldBounds(renderer.bounds, vesselOrigin, inverseFrame, ref min, ref max, ref hasBounds);
                }

                Collider[] colliders = part.GetComponentsInChildren<Collider>(true);
                foreach (Collider collider in colliders)
                {
                    if (collider == null || !collider.enabled || collider.isTrigger ||
                        !collider.gameObject.activeInHierarchy)
                        continue;

                    EncapsulateWorldBounds(collider.bounds, vesselOrigin, inverseFrame, ref min, ref max, ref hasBounds);
                }

                Vector3 partPosition = inverseFrame * (part.transform.position - vesselOrigin);
                EncapsulatePoint(partPosition, ref min, ref max, ref hasBounds);
            }

            return hasBounds;
        }

        private static void EncapsulateWorldBounds(
            Bounds worldBounds,
            Vector3 worldOrigin,
            Quaternion inverseFrame,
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

                        Vector3 localCorner = inverseFrame * (corner - worldOrigin);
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
            manualOrbitYaw = 0f;
            manualOrbitPitch = 0f;
            manualOrbitActive = false;
            view.FieldOfView = Mathf.Clamp(
                view.FieldOfView - wheel * FovPerWheelNotch * 10f,
                MinPovFov,
                MaxPovFov);

            ApplyFieldOfView(view);
            Message("POV FOV: " + view.FieldOfView.ToString("F0") + "°");
        }

        private void HandleManualOrbitInput()
        {
            if (!active || camera == null || vessel == null || views.Count == 0)
                return;

            float sensitivity = Mathf.Max(0.001f, camera.orbitSensitivity);

            // Stock KSP middle-mouse drag.
            if (Input.GetMouseButton(2))
            {
                manualOrbitYaw += Input.GetAxis("Mouse X") * sensitivity * 0.5f;
                manualOrbitPitch -= Input.GetAxis("Mouse Y") * sensitivity * 0.5f;
                manualOrbitActive = true;
            }

            // Respect the player's configured stock camera-orbit keys.
            float keyStep = Time.unscaledDeltaTime;
            if (GameSettings.CAMERA_ORBIT_LEFT.GetKey())
            {
                manualOrbitYaw += keyStep;
                manualOrbitActive = true;
            }
            if (GameSettings.CAMERA_ORBIT_RIGHT.GetKey())
            {
                manualOrbitYaw -= keyStep;
                manualOrbitActive = true;
            }
            if (GameSettings.CAMERA_ORBIT_UP.GetKey())
            {
                manualOrbitPitch += keyStep;
                manualOrbitActive = true;
            }
            if (GameSettings.CAMERA_ORBIT_DOWN.GetKey())
            {
                manualOrbitPitch -= keyStep;
                manualOrbitActive = true;
            }

            // Respect configured controller/axis bindings too.
            float headingAxis = GameSettings.AXIS_CAMERA_HDG != null
                ? GameSettings.AXIS_CAMERA_HDG.GetAxis()
                : 0f;
            float pitchAxis = GameSettings.AXIS_CAMERA_PITCH != null
                ? GameSettings.AXIS_CAMERA_PITCH.GetAxis()
                : 0f;

            if (Mathf.Abs(headingAxis) > 0.001f || Mathf.Abs(pitchAxis) > 0.001f)
            {
                manualOrbitYaw += headingAxis * sensitivity;
                manualOrbitPitch -= pitchAxis * sensitivity;
                manualOrbitActive = true;
            }

            manualOrbitPitch = Mathf.Clamp(
                manualOrbitPitch,
                -85f * Mathf.Deg2Rad,
                85f * Mathf.Deg2Rad);
            manualOrbitYaw = Mathf.Repeat(manualOrbitYaw + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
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

                if (views[index].VesselFrame || views[index].Anchor != null)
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
            if (camera == null || cameraParent == null || views.Count == 0 ||
                (!views[index].VesselFrame && views[index].Anchor == null))
                return;

            ApplyActiveCameraPose();
            ApplyFieldOfView(views[index]);

            // Preserve KSP's stock near clip plane. An artificially tiny near plane
            // reduces depth-buffer precision at orbital/far distances and can flicker.

            if (camera != null && camera.mainCamera != null && vessel != null)
            {
                float distanceFromCom = Vector3.Distance(camera.transform.position, vessel.CoM);
                Debug.Log(
                    "[VesselPOV] View=" + views[index].Name +
                    ", camera=" + camera.transform.position.ToString("F2") +
                    ", CoM=" + vessel.CoM.ToString("F2") +
                    ", distance=" + distanceFromCom.ToString("F2") + "m" +
                    ", FOV=" + camera.mainCamera.fieldOfView.ToString("F1") +
                    ", clip=" + camera.mainCamera.nearClipPlane.ToString("F3") +
                    "-" + camera.mainCamera.farClipPlane.ToString("F0") + "m");
            }

            Message("POV: " + views[index].Name + " (" + (index + 1) + "/" + views.Count + ")");
        }

        // FlightCamera stays at local identity under an independent parent object.
        // The parent follows the selected vessel/part anchor, avoiding direct parenting
        // of the camera rig into animated/physics-driven part hierarchies.
        private void ApplyActiveCameraPose()
        {
            if (!active || camera == null || cameraParent == null || views.Count == 0 || vessel == null)
                return;

            View view = views[index];
            Vector3 vesselOrigin = GetVesselWorldOrigin(vessel);
            Vector3 baseWorldPosition;
            Quaternion baseWorldRotation;

            if (view.VesselFrame)
            {
                Quaternion frame = GetVesselFacingRotation(vessel);
                baseWorldPosition = vesselOrigin + frame * view.Position;
                baseWorldRotation = frame * view.Rotation;
            }
            else
            {
                if (view.Anchor == null)
                    return;

                baseWorldPosition = view.Anchor.TransformPoint(view.Position);
                baseWorldRotation = view.Anchor.rotation * view.Rotation;
            }

            Vector3 worldPosition = baseWorldPosition;
            Quaternion worldRotation = baseWorldRotation;

            if (manualOrbitActive)
            {
                // Middle-mouse is a look-direction control, not an orbit control:
                // the camera remains at exactly the same craft-relative position.
                // Apply yaw/pitch in the selected view's local camera frame.
                Quaternion lookOffset = Quaternion.Euler(
                    -manualOrbitPitch * Mathf.Rad2Deg,
                    manualOrbitYaw * Mathf.Rad2Deg,
                    0f);
                worldRotation = baseWorldRotation * lookOffset;
            }

            // Match Camera Tools Continued: the independent parent follows CoM but
            // remains unrotated. The FlightCamera itself receives the world pose as
            // local position/rotation. This keeps the camera rig away from animated
            // docking-port/part hierarchies while preserving a stable vessel-relative pose.
            cameraParent.transform.SetPositionAndRotation(vesselOrigin, Quaternion.identity);
            camera.transform.localPosition = worldPosition - vesselOrigin;
            camera.transform.localRotation = worldRotation;
            camera.transform.localScale = Vector3.one;

            if (camera.transform.parent != cameraParent.transform)
            {
                Debug.LogWarning("[VesselPOV] FlightCamera parent was changed externally; restoring VesselPOV camera parent.");
                camera.transform.SetParent(cameraParent.transform, false);
                camera.transform.localPosition = cameraParent.transform.InverseTransformPoint(worldPosition);
                camera.transform.localRotation = Quaternion.identity;
            }

            // The target is cleared once on entry. Do not call SetTargetNone every
            // frame: that repeatedly touches FlightCamera's target state and is not
            // needed while the addon owns its transform.
        }

        private void UpdateCameraPoseAfterKSP()
        {
            if (!active || !timingRegistered || HighLogic.LoadedScene != GameScenes.FLIGHT ||
                MapView.MapIsEnabled || CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                return;

            // Camera Tools Continued corrects its camera at BetterLateThanNever.
            // Resolve against the live CoM after KSP's floating-origin/Krakensbane moves.
            ApplyActiveCameraPose();
        }

        private void ApplyFieldOfView(View view)
        {
            if (camera == null || view == null)
                return;

            float fov = Mathf.Clamp(view.FieldOfView, MinPovFov, MaxPovFov);
            view.FieldOfView = fov;

            // Follow Camera Tools Continued: let FlightCamera.SetFoV update KSP's FOV state.
            camera.SetFoV(fov);
        }

        private void StopPov()
        {
            if (timingRegistered)
            {
                TimingManager.FixedUpdateRemove(
                    TimingManager.TimingStage.BetterLateThanNever,
                    UpdateCameraPoseAfterKSP);
                timingRegistered = false;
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
                    flightCamera.SetFoV(oldFlightFov);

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

            if (audioListenerObject != null && audioListenerObject.transform != null)
            {
                try
                {
                    audioListenerObject.transform.SetParent(oldAudioParent, false);
                    audioListenerObject.transform.localPosition = oldAudioLocalPosition;
                    audioListenerObject.transform.localRotation = oldAudioLocalRotation;
                    audioListenerObject.transform.localScale = oldAudioLocalScale;
                    audioListenerObject.SetActive(oldAudioActive);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[VesselPOV] Audio listener restore warning: " + ex);
                }
            }

            if (cameraParent != null)
            {
                Destroy(cameraParent);
                cameraParent = null;
            }

            audioListenerObject = null;
            manualOrbitYaw = 0f;
            manualOrbitPitch = 0f;
            manualOrbitActive = false;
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