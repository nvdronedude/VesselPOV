using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace VesselPOV
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class VesselPOVCamera : MonoBehaviour
    {
        private const string LockId = "VesselPOV_CameraModeKeys";
        // Private lock bit above KSP's defined ControlTypes range (bits 0-28).
        // Isolates C without locking V or any stock action-group control.
        private const ulong CameraModeLockMask = 1UL << 30;
        private const float SafetyMargin = 0.5f;
        private const float HullCameraMargin = 0.10f;
        private const float AftHudVerticalOffset = 0.75f;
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
        private KeyBinding cameraModeBinding;
        private ulong originalCameraModeInputLockMask;
        private bool cameraModeInputLockCaptured;
        private Vessel vessel;
        private readonly List<View> views = new List<View>();
        private int index;
        private float lookYaw, lookPitch;
        private bool lookChanged;
        private bool overlayEnabled = true;
        private float nextOverlayRefresh;
        private float overlayPitch, overlayRoll;
        private string overlayMachText = "MACH --";
        private string overlayAltitudeText = "ALT --";
        private string overlayGForceText = "G 0.00";
        private string overlayVerticalSpeedText = "V/S --";
        private string overlayPitchText = "PITCH --";
        private string overlayRollText = "ROLL --";
        private string overlayMissionTimeText = "MET 00:00:00";
        private GUIStyle overlayTextStyle;
        private GUIStyle overlayRightTextStyle;
        private GUIStyle overlaySmallTextStyle;

        // Optional TUFX post-processing volume for monochrome docking-port views.
        // This is discovered at runtime so TUFX is never a mandatory dependency.
        private Component monochromeVolume;
        private UnityEngine.Object monochromeProfile;
        private GameObject monochromeVolumeObject;
        private static bool monochromeWarningShown;

        private enum OverlayPreset
        {
            CenterCrosshair,
            FlightHud,
            ApolloReseau
        }

        private sealed class View
        {
            public string Name;
            public Transform Anchor;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public float FieldOfView = 60f;
            public OverlayPreset Overlay;
            public bool Monochrome;

            public View(
                string name,
                Transform anchor,
                Vector3 localPosition,
                Quaternion localRotation,
                OverlayPreset overlay = OverlayPreset.CenterCrosshair,
                bool monochrome = false)
            {
                Name = name;
                Anchor = anchor;
                LocalPosition = localPosition;
                LocalRotation = localRotation;
                Overlay = overlay;
                Monochrome = monochrome;
            }
        }

        private void Start()
        {
            IsolateCameraModeBinding();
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

            RestoreCameraModeBinding();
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
            // The Camera Mode binding remains owned by VesselPOV in every flight
            // camera state, including IVA. C is routed explicitly in Update().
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
            bool cameraModePressed = IsCameraModeKeyDown();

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

                if (Input.GetKeyDown(KeyCode.F7))
                {
                    overlayEnabled = !overlayEnabled;
                    UpdateMonochromeForCurrentView();
                    Message("POV overlay: " + (overlayEnabled ? "ON" : "OFF"));
                }

                HandleFovInput();
                HandleLookInput();
                if (overlayEnabled)
                    RefreshOverlayTelemetry();
                return;
            }

            // F8 remains a direct toggle from either exterior or IVA.
            if (directTogglePressed)
            {
                BeginPov();
                return;
            }

            if (inIva)
            {
                // Consume the IVA exit ourselves. The next physical C press, now
                // from stock exterior, enters POV; it cannot re-trigger on this
                // same press because we do not call BeginPov in this branch.
                if (cameraModePressed)
                {
                    manager.SetCameraFlight();
                    Message("Camera: Stock exterior");
                }
                return;
            }

            // In stock external flight view, C enters VesselPOV.
            if (cameraModePressed)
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

            // Lock only the CAMERA_MODE binding with VesselPOV's private bit.
            // CAMERA_NEXT keeps its stock CAMERAMODES mask, so V remains native
            // in exterior and IVA while C is still reserved for VesselPOV.
            bool wantLock = inFlight && manager != null &&
                manager.currentCameraMode != CameraManager.CameraMode.Map;

            if (wantLock && !locked)
            {
                InputLockManager.SetControlLock((ControlTypes)CameraModeLockMask, LockId);
                locked = true;
            }
            else if (!wantLock && locked)
            {
                InputLockManager.RemoveControlLock(LockId);
                locked = false;
            }
        }

        private void IsolateCameraModeBinding()
        {
            KeyBinding binding = GameSettings.CAMERA_MODE;
            if (binding == null)
                return;

            cameraModeBinding = binding;
            originalCameraModeInputLockMask = binding.inputLockMask;
            cameraModeInputLockCaptured = true;

            // Preserve any other lock categories on C, but replace the shared
            // camera-group bit with a private one used only by CAMERA_MODE.
            binding.inputLockMask =
                (originalCameraModeInputLockMask & ~((ulong)ControlTypes.CAMERAMODES)) |
                CameraModeLockMask;
        }

        private void RestoreCameraModeBinding()
        {
            if (!cameraModeInputLockCaptured || cameraModeBinding == null)
                return;

            cameraModeBinding.inputLockMask = originalCameraModeInputLockMask;
            cameraModeBinding = null;
            cameraModeInputLockCaptured = false;
        }

        private void BeginPov()
        {
            if (active || entering || FlightGlobals.ActiveVessel == null)
                return;

            vessel = FlightGlobals.ActiveVessel;
            if (CameraManager.Instance == null)
                return;

            entering = true;
            InputLockManager.SetControlLock((ControlTypes)CameraModeLockMask, LockId);
            locked = true;

            if (CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                CameraManager.Instance.SetCameraFlight();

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
            nextOverlayRefresh = 0f;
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
            List<View> dockingViews = new List<View>();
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
            float aftExtent = aftRadius;

            Transform vesselAnchor = activeVessel.ReferenceTransform != null
                ? activeVessel.ReferenceTransform
                : activeVessel.vesselTransform;

            // Docking ports use their own existing node transform. KSP's blue/+Z
            // docking axis is the outward direction; 50 cm gives local hull clearance.
            // At the same time, estimate the actual aft-most part position from
            // part origins and prefab dimensions. Vessel.vesselSize gives the full
            // span, but the vessel root transform is not necessarily at its centre.
            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD)
                    continue;

                if (part.transform != null)
                {
                    float partRadius = part.prefabSize.sqrMagnitude > 0.01f
                        ? 0.5f * part.prefabSize.magnitude * Mathf.Max(0.1f, part.rescaleFactor)
                        : 0.5f;

                    float partAftExtent =
                        Vector3.Dot(center - part.transform.position, forward) + partRadius;
                    aftExtent = Mathf.Max(aftExtent, partAftExtent);


                }

                if (part.Modules == null)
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
                        dockingViews.Add(new View(
                            "Docking Port - " + part.partInfo.title,
                            node,
                            new Vector3(0f, 0f, SafetyMargin),
                            Quaternion.identity,
                            OverlayPreset.CenterCrosshair,
                            true));
                    }
                }
            }

            // Keep the forward flight HUD as index zero so entering VesselPOV
            // always starts with the same familiar default view.
            AddVesselView(
                result, "Front of Craft - Looking Forward", vesselAnchor,
                center + forward * (frontRadius + SafetyMargin),
                Quaternion.LookRotation(forward, up),
                OverlayPreset.FlightHud);

            float aftClearance = aftExtent + SafetyMargin;
            AddVesselView(
                result, "Aft of Craft - Looking Aft", vesselAnchor,
                center - forward * aftClearance + up * AftHudVerticalOffset,
                Quaternion.LookRotation(-forward, up),
                OverlayPreset.FlightHud);

            // Docking views follow the two primary flight HUD views; they must
            // never displace the forward HUD as the default POV on entry.
            result.AddRange(dockingViews);

            // Mount one camera on the outer side-booster cluster and the other
            // on the central core. The dominant transverse spread determines
            // whether the boosters are arranged along vessel-right or vessel-up.
            Part sideBoosterPart;
            Part centralCorePart;
            Vector3 sideBoosterDirection;
            Vector3 centralMountDirection;
            Vector3 aftCameraUp;
            bool hasSideBoosterLayout = FindHullCameraMounts(
                activeVessel, center, forward, right, up,
                out sideBoosterPart, out sideBoosterDirection,
                out centralCorePart, out centralMountDirection, out aftCameraUp);

            string outerViewName = hasSideBoosterLayout
                ? "Booster Re-entry Camera - Outer Side Booster, Looking Aft"
                : "Booster Re-entry Camera - Starboard Hull, Looking Aft";
            string coreViewName = hasSideBoosterLayout
                ? "Booster Re-entry Camera - Central Core, Looking Aft"
                : "Booster Re-entry Camera - Dorsal Hull, Looking Aft";

            float sideBoosterStation = sideBoosterPart != null
                ? Vector3.Dot(sideBoosterPart.transform.position - center, forward)
                : 0f;
            float centralCoreStation = centralCorePart != null
                ? Vector3.Dot(centralCorePart.transform.position - center, forward)
                : 0f;

            // Resolve the live visual envelope only when the custom views are
            // built. Cached renderer lists include procedural fairing geometry,
            // which prefabSize on a small root satellite cannot represent.
            Vector3 sideBoosterSurface;
            Vector3 centralCoreSurface;
            bool foundSideSurface;
            bool foundCoreSurface;
            FindVisualHullSurfacePoints(
                activeVessel, center, forward,
                sideBoosterDirection, sideBoosterStation,
                centralMountDirection, centralCoreStation,
                out foundSideSurface, out sideBoosterSurface,
                out foundCoreSurface, out centralCoreSurface);

            float ignoredExtent;
            Vector3 selectedSurface;
            if (!foundSideSurface)
            {
                sideBoosterSurface = center + forward * sideBoosterStation +
                    sideBoosterDirection * SupportRadius(size, sideBoosterDirection);
                if (sideBoosterPart != null &&
                    TryGetPartSupportPoint(sideBoosterPart, center, sideBoosterDirection, out ignoredExtent, out selectedSurface))
                    sideBoosterSurface = selectedSurface;
            }
            if (!foundCoreSurface)
            {
                centralCoreSurface = center + forward * centralCoreStation +
                    centralMountDirection * SupportRadius(size, centralMountDirection);
                if (centralCorePart != null &&
                    TryGetPartSupportPoint(centralCorePart, center, centralMountDirection, out ignoredExtent, out selectedSurface))
                    centralCoreSurface = selectedSurface;
            }

            Vector3 sideBoosterPosition = sideBoosterSurface + sideBoosterDirection * HullCameraMargin;
            Quaternion aftCameraRotation = Quaternion.LookRotation(-forward, aftCameraUp);
            if (sideBoosterPart != null)
            {
                AddPartMountedView(
                    result, outerViewName,
                    sideBoosterPart, sideBoosterPosition, aftCameraRotation, OverlayPreset.ApolloReseau);
            }
            else
            {
                AddVesselView(
                    result, outerViewName, vesselAnchor,
                    sideBoosterPosition, aftCameraRotation, OverlayPreset.ApolloReseau);
            }

            Vector3 centralCorePosition = centralCoreSurface + centralMountDirection * HullCameraMargin;
            if (centralCorePart != null)
            {
                AddPartMountedView(
                    result, coreViewName,
                    centralCorePart, centralCorePosition, aftCameraRotation, OverlayPreset.ApolloReseau);
            }
            else
            {
                AddVesselView(
                    result, coreViewName, vesselAnchor,
                    centralCorePosition, aftCameraRotation, OverlayPreset.ApolloReseau);
            }

            AddVesselView(
                result, "Side View - 90 Degrees Starboard - Looking Outward", vesselAnchor,
                center + right * (sideRadius + SafetyMargin),
                Quaternion.LookRotation(right, up),
                OverlayPreset.ApolloReseau);

            Debug.Log(
                "[VesselPOV] Hull camera arrangement: " +
                (hasSideBoosterLayout ? "side boosters along " + (Mathf.Abs(Vector3.Dot(sideBoosterDirection, up)) > 0.5f ? "vessel-up" : "vessel-right") : "single-core/default") +
                "; outer anchor=" + (sideBoosterPart != null ? sideBoosterPart.partInfo.title : "vessel") +
                "; core anchor=" + (centralCorePart != null ? centralCorePart.partInfo.title : "vessel") + ".");

            Debug.Log(
                "[VesselPOV] Camera layout: size=" + size.ToString("F2") +
                ", front clearance=" + (frontRadius + SafetyMargin).ToString("F2") +
                "m, computed aft clearance=" + aftClearance.ToString("F2") +
                "m, hull camera margin=" + HullCameraMargin.ToString("F2") +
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

        private static void FindVisualHullSurfacePoints(
            Vessel activeVessel,
            Vector3 origin,
            Vector3 forward,
            Vector3 sideDirection,
            float sideStation,
            Vector3 coreDirection,
            float coreStation,
            out bool foundSide,
            out Vector3 sideSurface,
            out bool foundCore,
            out Vector3 coreSurface)
        {
            float sideExtent = float.NegativeInfinity;
            float coreExtent = float.NegativeInfinity;
            foundSide = false;
            foundCore = false;
            sideSurface = origin;
            coreSurface = origin;

            if (activeVessel == null || activeVessel.parts == null)
                return;

            // This work runs once when BuildViews creates the custom POV list,
            // not per frame. KSP caches model renderer lists per part.
            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD)
                    continue;

                List<Renderer> renderers = part.FindModelRenderersCached();
                if (renderers == null)
                    continue;

                for (int i = 0; i < renderers.Count; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                        continue;

                    Bounds bounds = renderer.bounds;
                    if (bounds.size.sqrMagnitude < 0.0001f)
                        continue;

                    Vector3 extents = bounds.extents;
                    float longitudinalCenter = Vector3.Dot(bounds.center - origin, forward);
                    float longitudinalRadius =
                        Mathf.Abs(forward.x) * extents.x +
                        Mathf.Abs(forward.y) * extents.y +
                        Mathf.Abs(forward.z) * extents.z;

                    if (sideStation >= longitudinalCenter - longitudinalRadius - 0.25f &&
                        sideStation <= longitudinalCenter + longitudinalRadius + 0.25f)
                    {
                        float support = Vector3.Dot(bounds.center - origin, sideDirection) +
                            Mathf.Abs(sideDirection.x) * extents.x +
                            Mathf.Abs(sideDirection.y) * extents.y +
                            Mathf.Abs(sideDirection.z) * extents.z;
                        if (!foundSide || support > sideExtent)
                        {
                            sideExtent = support;
                            foundSide = true;
                        }
                    }

                    if (coreStation >= longitudinalCenter - longitudinalRadius - 0.25f &&
                        coreStation <= longitudinalCenter + longitudinalRadius + 0.25f)
                    {
                        float support = Vector3.Dot(bounds.center - origin, coreDirection) +
                            Mathf.Abs(coreDirection.x) * extents.x +
                            Mathf.Abs(coreDirection.y) * extents.y +
                            Mathf.Abs(coreDirection.z) * extents.z;
                        if (!foundCore || support > coreExtent)
                        {
                            coreExtent = support;
                            foundCore = true;
                        }
                    }
                }
            }

            if (foundSide)
                sideSurface = origin + forward * sideStation + sideDirection * sideExtent;
            if (foundCore)
                coreSurface = origin + forward * coreStation + coreDirection * coreExtent;
        }

        private static bool FindHullCameraMounts(
            Vessel activeVessel,
            Vector3 origin,
            Vector3 forward,
            Vector3 right,
            Vector3 up,
            out Part sideBoosterPart,
            out Vector3 sideBoosterDirection,
            out Part centralCorePart,
            out Vector3 centralMountDirection,
            out Vector3 cameraUp)
        {
            sideBoosterPart = null;
            centralCorePart = null;
            sideBoosterDirection = right;
            centralMountDirection = up;
            cameraUp = up;

            if (activeVessel == null || activeVessel.parts == null || activeVessel.parts.Count == 0)
                return false;

            // Sample part origins only once when building the view list. A median
            // estimates the longitudinal core axis without being pulled toward
            // a pair of symmetrically mounted side boosters.
            List<Part> candidates = new List<Part>();
            List<float> rightOffsets = new List<float>();
            List<float> upOffsets = new List<float>();
            List<float> forwardOffsets = new List<float>();

            foreach (Part part in activeVessel.parts)
            {
                if (part == null || part.State == PartStates.DEAD || part.transform == null)
                    continue;

                candidates.Add(part);
                Vector3 delta = part.transform.position - origin;
                rightOffsets.Add(Vector3.Dot(delta, right));
                upOffsets.Add(Vector3.Dot(delta, up));
                forwardOffsets.Add(Vector3.Dot(delta, forward));
            }

            if (candidates.Count == 0)
                return false;

            float medianRight = Median(rightOffsets);
            float medianUp = Median(upOffsets);
            float medianForward = Median(forwardOffsets);
            float spreadRight = StandardDeviation(rightOffsets, medianRight);
            float spreadUp = StandardDeviation(upOffsets, medianUp);

            // Side boosters form a second cluster displaced from the main
            // longitudinal core. Pick the more pronounced transverse axis so
            // the layout works for either horizontal or vertical booster pairs.
            bool hasSideBoosterLayout =
                Mathf.Max(spreadRight, spreadUp) > 1f &&
                Mathf.Abs(spreadRight - spreadUp) > Mathf.Max(0.5f, Mathf.Min(spreadRight, spreadUp) * 0.20f);
            bool boostersAlongUp = hasSideBoosterLayout && spreadUp > spreadRight;
            Vector3 boosterAxis = boostersAlongUp ? up : right;
            Vector3 coreAxis = boostersAlongUp ? right : up;
            float medianBooster = boostersAlongUp ? medianUp : medianRight;
            float maxBoosterOffset = 0f;

            for (int i = 0; i < candidates.Count; i++)
            {
                Vector3 delta = candidates[i].transform.position - origin;
                float offset = Mathf.Abs(Vector3.Dot(delta, boosterAxis) - medianBooster);
                maxBoosterOffset = Mathf.Max(maxBoosterOffset, offset);
            }

            // Prefer a part in the outer booster cluster, but choose the segment
            // nearest the vessel's longitudinal midpoint to avoid mounting on
            // nose cones or engine bells at the ends of the vehicle.
            float outerThreshold = hasSideBoosterLayout
                ? Mathf.Max(0.6f, maxBoosterOffset * 0.55f)
                : float.PositiveInfinity;
            float bestOuterScore = float.PositiveInfinity;
            float bestOuterOffset = -1f;
            float bestOuterSign = 1f;
            for (int i = 0; i < candidates.Count; i++)
            {
                Part part = candidates[i];
                Vector3 delta = part.transform.position - origin;
                float signedOffset = Vector3.Dot(delta, boosterAxis) - medianBooster;
                float absOffset = Mathf.Abs(signedOffset);
                if (absOffset < outerThreshold)
                    continue;

                float longitudinalDistance = Mathf.Abs(Vector3.Dot(delta, forward) - medianForward);
                float score = longitudinalDistance + (maxBoosterOffset - absOffset) * 2f;
                if (score < bestOuterScore ||
                    (Mathf.Abs(score - bestOuterScore) < 0.001f && absOffset > bestOuterOffset))
                {
                    bestOuterScore = score;
                    bestOuterOffset = absOffset;
                    bestOuterSign = signedOffset >= 0f ? 1f : -1f;
                    sideBoosterPart = part;
                }
            }

            // On single-core craft (or when no clear side-booster cluster exists),
            // keep the conventional starboard-side view and simply mount it to a
            // mid-body part. With side boosters, the selected outer part is one of
            // the displaced boosters.
            if (sideBoosterPart == null)
            {
                float bestDistance = float.PositiveInfinity;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Vector3 delta = candidates[i].transform.position - origin;
                    float longitudinalDistance = Mathf.Abs(Vector3.Dot(delta, forward) - medianForward);
                    float rightDistance = Vector3.Dot(delta, right) - medianRight;
                    float upDistance = Vector3.Dot(delta, up) - medianUp;
                    float radialDistance = Mathf.Sqrt(
                        rightDistance * rightDistance + upDistance * upDistance);
                    float score = longitudinalDistance + radialDistance;
                    if (score < bestDistance)
                    {
                        bestDistance = score;
                        sideBoosterPart = candidates[i];
                    }
                }
            }

            float bestCoreScore = float.PositiveInfinity;
            for (int i = 0; i < candidates.Count; i++)
            {
                Part part = candidates[i];
                Vector3 delta = part.transform.position - origin;
                float rightDistance = Vector3.Dot(delta, right) - medianRight;
                float upDistance = Vector3.Dot(delta, up) - medianUp;
                float radialDistance = Mathf.Sqrt(rightDistance * rightDistance + upDistance * upDistance);
                float longitudinalDistance = Mathf.Abs(Vector3.Dot(delta, forward) - medianForward);
                float score = radialDistance * 2f + longitudinalDistance;
                if (score < bestCoreScore)
                {
                    bestCoreScore = score;
                    centralCorePart = part;
                }
            }

            sideBoosterDirection = boosterAxis * bestOuterSign;
            centralMountDirection = coreAxis;
            cameraUp = coreAxis;
            return hasSideBoosterLayout && sideBoosterPart != null;
        }

        private static float Median(List<float> values)
        {
            values.Sort();
            int middle = values.Count / 2;
            if ((values.Count & 1) == 1)
                return values[middle];
            return (values[middle - 1] + values[middle]) * 0.5f;
        }

        private static float StandardDeviation(List<float> values, float mean)
        {
            if (values.Count == 0)
                return 0f;
            float sum = 0f;
            for (int i = 0; i < values.Count; i++)
            {
                float difference = values[i] - mean;
                sum += difference * difference;
            }
            return Mathf.Sqrt(sum / values.Count);
        }

        private static void AddPartMountedView(
            List<View> list,
            string name,
            Part part,
            Vector3 worldPosition,
            Quaternion worldRotation,
            OverlayPreset overlay)
        {
            if (part == null || part.transform == null)
                return;

            Transform anchor = part.transform;
            Vector3 localPosition = anchor.InverseTransformPoint(worldPosition);
            Quaternion localRotation = Quaternion.Inverse(anchor.rotation) * worldRotation;
            list.Add(new View(name, anchor, localPosition, localRotation, overlay));
        }

        private static bool TryGetPartSupportPoint(
            Part part,
            Vector3 origin,
            Vector3 direction,
            out float extent,
            out Vector3 surfacePoint)
        {
            extent = 0f;
            surfacePoint = origin;
            if (part == null || part.transform == null)
                return false;

            Transform partTransform = part.transform;
            Vector3 dimensions = part.prefabSize;
            if (dimensions.sqrMagnitude < 0.01f)
            {
                surfacePoint = partTransform.position + direction * 0.5f;
                extent = Vector3.Dot(surfacePoint - origin, direction);
                return true;
            }

            Vector3 half = dimensions * (0.5f * Mathf.Max(0.1f, part.rescaleFactor));
            Vector3 offset = Vector3.zero;
            float localRight = Vector3.Dot(direction, partTransform.right);
            float localUp = Vector3.Dot(direction, partTransform.up);
            float localForward = Vector3.Dot(direction, partTransform.forward);

            // Move to the outward support face/corner for the requested direction.
            // Axes with no meaningful projection do not move the surface point.
            if (Mathf.Abs(localRight) > 0.0001f)
                offset += partTransform.right * (localRight > 0f ? half.x : -half.x);
            if (Mathf.Abs(localUp) > 0.0001f)
                offset += partTransform.up * (localUp > 0f ? half.y : -half.y);
            if (Mathf.Abs(localForward) > 0.0001f)
                offset += partTransform.forward * (localForward > 0f ? half.z : -half.z);

            surfacePoint = partTransform.position + offset;
            extent = Vector3.Dot(surfacePoint - origin, direction);
            return true;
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
            Quaternion worldRotation,
            OverlayPreset overlay = OverlayPreset.CenterCrosshair)
        {
            if (anchor == null)
                return;

            Vector3 localPosition = anchor.InverseTransformPoint(worldPosition);
            Quaternion localRotation = Quaternion.Inverse(anchor.rotation) * worldRotation;
            list.Add(new View(name, anchor, localPosition, localRotation, overlay));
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
            UpdateMonochromeForCurrentView();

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
            CleanupMonochromeVolume();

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



        private static Type FindLoadedType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(fullName, false);
                if (type != null)
                    return type;
            }
            return null;
        }

        private bool TryCreateMonochromeVolume()
        {
            if (camera == null || camera.mainCamera == null)
                return false;

            // TUFX provides Unity's Post Processing Stack. Use its existing
            // camera layer and a single global ColorGrading override when present.
            // This keeps grayscale to one post-process pass and adds no camera.
            Type layerType = FindLoadedType("UnityEngine.Rendering.PostProcessing.PostProcessLayer");
            Type volumeType = FindLoadedType("UnityEngine.Rendering.PostProcessing.PostProcessVolume");
            Type profileType = FindLoadedType("UnityEngine.Rendering.PostProcessing.PostProcessProfile");
            Type gradingType = FindLoadedType("UnityEngine.Rendering.PostProcessing.ColorGrading");

            if (layerType == null || volumeType == null || profileType == null || gradingType == null)
                return false;

            Camera renderCamera = Camera.main != null ? Camera.main : camera.mainCamera;
            Component layer = renderCamera.GetComponent(layerType);
            if (layer == null && camera.mainCamera != renderCamera)
            {
                renderCamera = camera.mainCamera;
                layer = renderCamera.GetComponent(layerType);
            }

            if (layer == null)
                return false;

            FieldInfo volumeLayerField = layerType.GetField("volumeLayer");
            if (volumeLayerField == null)
                return false;

            LayerMask volumeMask;
            try
            {
                volumeMask = (LayerMask)volumeLayerField.GetValue(layer);
            }
            catch
            {
                return false;
            }

            int volumeLayerIndex = -1;
            for (int i = 0; i < 32; i++)
            {
                if ((volumeMask.value & (1 << i)) != 0)
                {
                    volumeLayerIndex = i;
                    break;
                }
            }

            if (volumeLayerIndex < 0)
                return false;

            GameObject volumeObject = new GameObject("VesselPOV Docking Monochrome");
            volumeObject.layer = volumeLayerIndex;
            volumeObject.transform.SetParent(renderCamera.transform, false);

            ScriptableObject profile = null;
            try
            {
                profile = ScriptableObject.CreateInstance(profileType);
                MethodInfo addSettings = profileType.GetMethod("AddSettings", new Type[] { typeof(Type) });
                if (addSettings == null)
                    throw new MissingMethodException(profileType.FullName, "AddSettings(Type)");

                object grading = addSettings.Invoke(profile, new object[] { gradingType });
                FieldInfo saturationField = gradingType.GetField("saturation");
                if (saturationField == null)
                    throw new MissingFieldException(gradingType.FullName, "saturation");

                object saturation = saturationField.GetValue(grading);
                FieldInfo valueField = saturation.GetType().GetField("value");
                FieldInfo overrideField = saturation.GetType().GetField("overrideState");
                if (valueField == null || overrideField == null)
                    throw new MissingFieldException(saturation.GetType().FullName, "value/overrideState");

                valueField.SetValue(saturation, -100f);
                overrideField.SetValue(saturation, true);
                saturationField.SetValue(grading, saturation);

                Component volume = volumeObject.AddComponent(volumeType);
                volumeType.GetField("sharedProfile").SetValue(volume, profile);
                volumeType.GetField("isGlobal").SetValue(volume, true);
                volumeType.GetField("priority").SetValue(volume, 1000f);
                volumeType.GetField("weight").SetValue(volume, 0f);

                monochromeVolumeObject = volumeObject;
                monochromeVolume = volume;
                monochromeProfile = profile;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VesselPOV] Could not create optional TUFX monochrome volume: " + ex.Message);
                if (volumeObject != null)
                    Destroy(volumeObject);
                if (profile != null)
                    Destroy(profile);
                return false;
            }
        }

        private void UpdateMonochromeForCurrentView()
        {
            if (!active || views.Count == 0)
                return;

            bool wantsMonochrome = overlayEnabled && views[index].Monochrome;
            if (wantsMonochrome && monochromeVolume == null)
            {
                if (!TryCreateMonochromeVolume() && !monochromeWarningShown)
                {
                    monochromeWarningShown = true;
                    Debug.LogWarning("[VesselPOV] Docking camera grayscale requires TUFX with its post-processing camera layer. The black/white crosshair remains available without TUFX.");
                    Message("Docking grayscale needs TUFX; crosshair remains active");
                }
            }

            if (monochromeVolume != null)
            {
                FieldInfo weightField = monochromeVolume.GetType().GetField("weight");
                if (weightField != null)
                    weightField.SetValue(monochromeVolume, wantsMonochrome ? 1f : 0f);
            }
        }

        private void CleanupMonochromeVolume()
        {
            if (monochromeVolumeObject != null)
                Destroy(monochromeVolumeObject);
            if (monochromeProfile != null)
                Destroy(monochromeProfile);

            monochromeVolumeObject = null;
            monochromeVolume = null;
            monochromeProfile = null;
        }

        private void RefreshOverlayTelemetry()
        {
            if (Time.unscaledTime < nextOverlayRefresh)
                return;

            // Update HUD text and attitude only five times per second. OnGUI then
            // draws cached values, avoiding string formatting and flight-data math
            // on every GUI event.
            nextOverlayRefresh = Time.unscaledTime + 0.2f;

            Vessel dataVessel = vessel != null ? vessel : FlightGlobals.ActiveVessel;
            if (dataVessel == null)
                return;

            double mach = dataVessel.mach;
            overlayMachText = !Double.IsNaN(mach) && !Double.IsInfinity(mach) && mach > 0.0
                ? "MACH " + mach.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                : "MACH --";

            double altitude = dataVessel.altitude;
            if (Double.IsNaN(altitude) || Double.IsInfinity(altitude))
                overlayAltitudeText = "ALT --";
            else if (Math.Abs(altitude) >= 1000.0)
                overlayAltitudeText = "ALT " +
                    (altitude / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
            else
                overlayAltitudeText = "ALT " +
                    altitude.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m";

            overlayMissionTimeText = "MET " + FormatMissionTime(dataVessel.missionTime);

            double geeForce = dataVessel.geeForce;
            overlayGForceText = !Double.IsNaN(geeForce) && !Double.IsInfinity(geeForce)
                ? "G " + geeForce.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                : "G --";

            double verticalSpeed = dataVessel.verticalSpeed;
            overlayVerticalSpeedText = !Double.IsNaN(verticalSpeed) && !Double.IsInfinity(verticalSpeed)
                ? (verticalSpeed >= 0.0 ? "CLB " : "DES ") +
                  Math.Abs(verticalSpeed).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s"
                : "V/S --";

            float pitch;
            float roll;
            if (TryGetSurfaceAttitude(dataVessel, out pitch, out roll))
            {
                overlayPitch = Mathf.Clamp(pitch, -89f, 89f);
                overlayRoll = Mathf.DeltaAngle(0f, roll);
                overlayPitchText = "PITCH " +
                    overlayPitch.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture) + "°";
                overlayRollText = "ROLL " +
                    overlayRoll.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture) + "°";
            }
            else
            {
                overlayPitch = 0f;
                overlayRoll = 0f;
                overlayPitchText = "PITCH --";
                overlayRollText = "ROLL --";
            }
        }

        private static string FormatMissionTime(double missionTime)
        {
            if (Double.IsNaN(missionTime) || Double.IsInfinity(missionTime) || missionTime < 0.0)
                missionTime = 0.0;

            long totalSeconds = (long)Math.Floor(missionTime);
            long days = totalSeconds / 86400;
            long hours = (totalSeconds / 3600) % 24;
            long minutes = (totalSeconds / 60) % 60;
            long seconds = totalSeconds % 60;

            if (days > 0)
                return days.ToString(System.Globalization.CultureInfo.InvariantCulture) + "d " +
                    hours.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    seconds.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

            return hours.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                seconds.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Surface attitude calculation adapted from KSP Data Export's flight-data
        // utility (itself based on MechJeb). It uses the active body's local-up and
        // north directions rather than a Kerbin/Earth-specific reference.
        private static bool TryGetSurfaceAttitude(Vessel sourceVessel, out float pitch, out float roll)
        {
            pitch = 0f;
            roll = 0f;

            if (sourceVessel == null || sourceVessel.mainBody == null ||
                sourceVessel.transform == null)
                return false;

            Vector3 up = (sourceVessel.CoM - sourceVessel.mainBody.position).normalized;
            if (up.sqrMagnitude < 0.5f)
                return false;

            Vector3 northReference =
                sourceVessel.mainBody.position +
                sourceVessel.mainBody.transform.up * (float)sourceVessel.mainBody.Radius -
                sourceVessel.CoM;

            Vector3 north = Vector3.ProjectOnPlane(northReference, up).normalized;
            if (north.sqrMagnitude < 0.5f)
                north = Vector3.ProjectOnPlane(sourceVessel.mainBody.transform.forward, up).normalized;
            if (north.sqrMagnitude < 0.5f)
                return false;

            Quaternion surfaceRotation = Quaternion.Inverse(
                Quaternion.Euler(90f, 0f, 0f) *
                Quaternion.Inverse(sourceVessel.transform.rotation) *
                Quaternion.LookRotation(north, up));

            Vector3 euler = surfaceRotation.eulerAngles;
            pitch = euler.x > 180f ? 360f - euler.x : -euler.x;
            roll = euler.z > 180f ? 360f - euler.z : -euler.z;

            return !Single.IsNaN(pitch) && !Single.IsInfinity(pitch) &&
                   !Single.IsNaN(roll) && !Single.IsInfinity(roll);
        }

        private void OnGUI()
        {
            if (!active || !overlayEnabled || camera == null || views.Count == 0)
                return;
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            EnsureOverlayStyles();

            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 1.5f);

            try
            {
                switch (views[index].Overlay)
                {
                    case OverlayPreset.FlightHud:
                        DrawFlightHud(scale);
                        break;
                    case OverlayPreset.ApolloReseau:
                        DrawApolloReseau(scale);
                        break;
                    default:
                        DrawCenterCrosshair(scale);
                        if (views[index].Name.StartsWith("Docking Port - ", StringComparison.Ordinal))
                            DrawDockingAttitude(scale);
                        break;
                }

                // Keep the mission clock in the same lower-right corner on
                // every overlay preset, including the docking reticle.
                DrawMissionClock(scale);
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.color = previousColor;
            }
        }

        private void EnsureOverlayStyles()
        {
            if (overlayTextStyle != null)
                return;

            GUIStyle baseStyle = GUI.skin != null ? GUI.skin.label : new GUIStyle();
            overlayTextStyle = new GUIStyle(baseStyle);
            overlayTextStyle.fontSize = 14;
            overlayTextStyle.fontStyle = FontStyle.Normal;
            overlayTextStyle.alignment = TextAnchor.MiddleLeft;
            overlayTextStyle.wordWrap = false;
            overlayTextStyle.normal.textColor = Color.white;

            overlayRightTextStyle = new GUIStyle(overlayTextStyle);
            overlayRightTextStyle.alignment = TextAnchor.MiddleRight;

            overlaySmallTextStyle = new GUIStyle(overlayTextStyle);
            overlaySmallTextStyle.fontSize = 10;
            overlaySmallTextStyle.alignment = TextAnchor.MiddleRight;
        }

        private static void DrawOverlayLine(float x1, float y1, float x2, float y2, float thickness)
        {
            if (Mathf.Abs(x2 - x1) >= Mathf.Abs(y2 - y1))
            {
                float width = Mathf.Abs(x2 - x1);
                if (width < 0.5f)
                    return;
                GUI.DrawTexture(
                    new Rect(Mathf.Min(x1, x2), y1 - thickness * 0.5f, width, thickness),
                    Texture2D.whiteTexture);
            }
            else
            {
                float height = Mathf.Abs(y2 - y1);
                if (height < 0.5f)
                    return;
                GUI.DrawTexture(
                    new Rect(x1 - thickness * 0.5f, Mathf.Min(y1, y2), thickness, height),
                    Texture2D.whiteTexture);
            }
        }

        private static void DrawCross(float x, float y, float armLength, float thickness)
        {
            DrawOverlayLine(x - armLength, y, x + armLength, y, thickness);
            DrawOverlayLine(x, y - armLength, x, y + armLength, thickness);
        }

        private static void DrawCenterCrosshair(float scale)
        {
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            float arm = 13f * scale;
            float gap = 5f * scale;
            float thickness = Mathf.Max(0.8f, scale);

            // A black outer stroke with a fine white centre gives the reticle
            // contrast on both bright and dark docking-port imagery.
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            DrawOverlayLine(centerX - arm, centerY, centerX - gap, centerY, thickness + 2f);
            DrawOverlayLine(centerX + gap, centerY, centerX + arm, centerY, thickness + 2f);
            DrawOverlayLine(centerX, centerY - arm, centerX, centerY - gap, thickness + 2f);
            DrawOverlayLine(centerX, centerY + gap, centerX, centerY + arm, thickness + 2f);

            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            DrawOverlayLine(centerX - arm, centerY, centerX - gap, centerY, thickness);
            DrawOverlayLine(centerX + gap, centerY, centerX + arm, centerY, thickness);
            DrawOverlayLine(centerX, centerY - arm, centerX, centerY - gap, thickness);
            DrawOverlayLine(centerX, centerY + gap, centerX, centerY + arm, thickness);
        }

        private void DrawFlightHud(float scale)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.86f);

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.53f;
            float labelWidth = 128f * scale;
            float labelHeight = 20f * scale;
            float dataY = centerY - 12f * scale;

            // Mach and altitude flank the centre attitude indicator. Pitch and
            // roll are stacked just below altitude on the right, like compact
            // fighter-aircraft repeater data rather than screen-corner captions.
            // Keep the telemetry blocks outside the central attitude display.
            // The ladder remains visible and rotates through the full bank range,
            // as on a fighter HUD, around a fixed boresight reference.
            float leftX = centerX - 292f * scale;
            float rightX = centerX + 150f * scale;
            GUI.Label(
                new Rect(leftX, dataY, labelWidth, labelHeight),
                overlayMachText,
                overlayRightTextStyle);
            GUI.Label(
                new Rect(leftX, dataY + 23f * scale, labelWidth, labelHeight),
                overlayGForceText,
                overlayRightTextStyle);

            GUI.Label(
                new Rect(rightX, dataY, labelWidth, labelHeight),
                overlayAltitudeText,
                overlayTextStyle);
            GUI.Label(
                new Rect(rightX, dataY + 23f * scale, labelWidth, labelHeight),
                overlayVerticalSpeedText,
                overlayTextStyle);

            GUI.color = new Color(1f, 1f, 1f, 0.74f);
            GUI.Label(
                new Rect(rightX, dataY + 46f * scale, labelWidth, labelHeight),
                overlayPitchText,
                overlayTextStyle);
            GUI.Label(
                new Rect(rightX, dataY + 69f * scale, labelWidth, labelHeight),
                overlayRollText,
                overlayTextStyle);

            DrawPitchLadder(scale);
        }

        private void DrawPitchLadder(float scale)
        {
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.53f;
            float pixelsPerDegree = Screen.height * 0.0042f;
            float thickness = Mathf.Max(0.8f, scale);
            float halfWidth = 62f * scale;
            float centerGap = 9f * scale;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(-overlayRoll, new Vector2(centerX, centerY));

            GUI.color = new Color(1f, 1f, 1f, 0.78f);
            for (int mark = -40; mark <= 40; mark += 10)
            {
                float y = centerY + (overlayPitch - mark) * pixelsPerDegree;
                if (y < 42f * scale || y > Screen.height - 42f * scale)
                    continue;

                if (mark == 0)
                {
                    DrawOverlayLine(centerX - halfWidth, y, centerX + halfWidth, y, thickness);
                }
                else
                {
                    float halfSegment = halfWidth - 11f * scale;
                    DrawOverlayLine(centerX - halfWidth, y, centerX - centerGap, y, thickness);
                    DrawOverlayLine(centerX + centerGap, y, centerX + halfWidth, y, thickness);
                    DrawOverlayLine(
                        centerX - halfSegment, y - 4f * scale,
                        centerX - halfSegment, y + 4f * scale, thickness);
                    DrawOverlayLine(
                        centerX + halfSegment, y - 4f * scale,
                        centerX + halfSegment, y + 4f * scale, thickness);
                }

                if (overlaySmallTextStyle != null)
                {
                    string value = mark.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture);
                    GUI.Label(
                        new Rect(centerX - halfWidth - 38f * scale, y - 10f * scale, 30f * scale, 20f * scale),
                        value,
                        overlayRightTextStyle);
                    GUI.Label(
                        new Rect(centerX + halfWidth + 8f * scale, y - 10f * scale, 30f * scale, 20f * scale),
                        value,
                        overlayTextStyle);
                }
            }

            GUI.matrix = previousMatrix;

            // Fixed boresight marker: the pitch ladder moves behind this symbol.
            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            DrawOverlayLine(centerX - 29f * scale, centerY, centerX - 10f * scale, centerY, thickness);
            DrawOverlayLine(centerX + 10f * scale, centerY, centerX + 29f * scale, centerY, thickness);
            DrawOverlayLine(centerX, centerY - 7f * scale, centerX, centerY + 7f * scale, thickness);

            // Small bank scale above the ladder, with a pointer for current roll.
            GUI.color = new Color(1f, 1f, 1f, 0.72f);
            float bankY = centerY - 112f * scale;
            float bankHalfWidth = 52f * scale;
            DrawOverlayLine(centerX - bankHalfWidth, bankY, centerX + bankHalfWidth, bankY, thickness);
            for (int bank = -90; bank <= 90; bank += 15)
            {
                float x = centerX + bank * (bankHalfWidth / 90f);
                int magnitude = Mathf.Abs(bank);
                float tickHeight = magnitude == 0 ? 9f :
                    (magnitude == 30 || magnitude == 45 || magnitude == 60 || magnitude == 90 ? 7f : 4f);
                DrawOverlayLine(x, bankY, x, bankY + tickHeight * scale, thickness);
            }
            float pointerX = centerX + Mathf.Clamp(overlayRoll, -90f, 90f) * (bankHalfWidth / 90f);
            DrawOverlayLine(pointerX - 4f * scale, bankY - 6f * scale, pointerX, bankY - 1f * scale, thickness);
            DrawOverlayLine(pointerX, bankY - 1f * scale, pointerX + 4f * scale, bankY - 6f * scale, thickness);
        }

        private void DrawApolloReseau(float scale)
        {
            // The Apollo Hasselblad reseau plate used a calibrated 5x5 grid of
            // fine fiducial crosses; the central cross was double-sized.
            // Recreate that restrained photographic marking in screen space.
            GUI.color = new Color(1f, 1f, 1f, 0.48f);
            const float edgeFraction = 0.13f;
            const float gridFraction = 0.185f;
            float thickness = Mathf.Max(0.7f, scale * 0.8f);
            float arm = 5.5f * scale;

            for (int row = 0; row < 5; row++)
            {
                float y = Screen.height * (edgeFraction + row * gridFraction);
                for (int column = 0; column < 5; column++)
                {
                    float x = Screen.width * (edgeFraction + column * gridFraction);
                    float markerArm = row == 2 && column == 2 ? arm * 1.8f : arm;
                    DrawCross(x, y, markerArm, thickness);
                }
            }

        }

        private void DrawDockingAttitude(float scale)
        {
            // Match the flight HUD's right-side telemetry column instead of
            // occupying the lower-left area used by KSP's stock flight HUD.
            GUI.color = new Color(1f, 1f, 1f, 0.78f);
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.53f;
            float x = centerX + 150f * scale;
            float y = centerY + 34f * scale;
            GUI.Label(new Rect(x, y, 128f * scale, 18f * scale), overlayPitchText, overlayTextStyle);
            GUI.Label(new Rect(x, y + 21f * scale, 128f * scale, 18f * scale), overlayRollText, overlayTextStyle);
        }

        private void DrawMissionClock(float scale)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.72f);
            const float rightMargin = 28f;
            const float topMargin = 22f;
            GUI.Label(
                new Rect(Screen.width - (rightMargin + 132f) * scale, topMargin * scale,
                         132f * scale, 18f * scale),
                overlayMissionTimeText,
                overlaySmallTextStyle);
        }

        private static void Message(string text)
        {
            ScreenMessages.PostScreenMessage(text, 2f, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}