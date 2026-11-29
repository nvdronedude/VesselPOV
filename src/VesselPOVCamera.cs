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
        private FlightCamera camera;
        private Transform oldParent, oldTarget;
        private Vector3 oldPosition, oldScale;
        private Quaternion oldRotation;
        private float oldFov, oldNear;
        private FlightCamera.TargetMode oldTargetMode;
        private bool oldUpdate, active, entering, locked;
        private Vessel vessel;
        private readonly List<View> views = new List<View>();
        private int index;

        private sealed class View
        {
            public string Name;
            public Transform Anchor;
            public Vector3 Position;
            public Quaternion Rotation;
            public View(string n, Transform a, Vector3 p, Quaternion r)
            { Name=n; Anchor=a; Position=p; Rotation=r; }
        }

        private void Start()
        {
            UpdateLock();
            Debug.Log("[VesselPOV] Loaded. C cycles exterior / IVA / POV; V cycles POV views.");
        }

        private void Update()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT) return;
            UpdateLock();
            if (MapView.MapIsEnabled) { if (active) StopPov(); return; }
            if (entering) return;
            if (Input.GetKeyDown(KeyCode.C)) { CycleCamera(); return; }
            if (active && Input.GetKeyDown(KeyCode.V)) NextView();
        }

        private void LateUpdate()
        {
            if (!active) return;
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight ||
                FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel != vessel)
            { StopPov(); return; }
            if (views.Count == 0 || views[index].Anchor == null) Rebuild();
        }

        private void OnDestroy()
        {
            StopPov();
            if (locked) InputLockManager.RemoveControlLock(LockId);
        }

        private void UpdateLock()
        {
            bool want = HighLogic.LoadedScene == GameScenes.FLIGHT && !MapView.MapIsEnabled;
            if (want && !locked) { InputLockManager.SetControlLock(ControlTypes.CAMERAMODES, LockId); locked=true; }
            else if (!want && locked) { InputLockManager.RemoveControlLock(LockId); locked=false; }
        }

        private void CycleCamera()
        {
            if (active) { StopPov(); Message("Camera: Stock exterior"); return; }
            CameraManager m = CameraManager.Instance;
            if (m == null) return;
            if (m.currentCameraMode == CameraManager.CameraMode.IVA ||
                m.currentCameraMode == CameraManager.CameraMode.Internal) { BeginPov(); return; }
            if (m.currentCameraMode == CameraManager.CameraMode.Flight ||
                m.currentCameraMode == CameraManager.CameraMode.External)
            {
                if (m.SetCameraIVA()) Message("Camera: Interior (stock / FreeIVA)");
                else BeginPov();
            }
        }

        private void BeginPov()
        {
            if (active || entering || FlightGlobals.ActiveVessel == null) return;
            vessel = FlightGlobals.ActiveVessel;
            if (CameraManager.Instance == null) return;
            if (CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
                CameraManager.Instance.SetCameraFlight();
            entering = true;
            StartCoroutine(EnterAfterSwitch(vessel));
        }

        private IEnumerator EnterAfterSwitch(Vessel target)
        {
            yield return null;
            entering = false;
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || target == null ||
                FlightGlobals.ActiveVessel != target || CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight) yield break;
            camera = FlightCamera.fetch;
            if (camera == null || camera.mainCamera == null) { Message("POV unavailable: flight camera not ready"); yield break; }
            List<View> built = BuildViews(target);
            if (built.Count == 0) { Message("POV unavailable: no camera positions"); yield break; }

            oldParent=camera.transform.parent;
            oldPosition=camera.transform.localPosition;
            oldRotation=camera.transform.localRotation;
            oldScale=camera.transform.localScale;
            oldTarget=camera.Target;
            oldTargetMode=camera.targetMode;
            oldFov=camera.mainCamera.fieldOfView;
            oldNear=camera.mainCamera.nearClipPlane;
            oldUpdate=camera.updateActive;

            camera.SetTargetNone();
            camera.DeactivateUpdate();
            views.Clear(); views.AddRange(built);
            index=0; active=true;
            ApplyView();
        }

        private List<View> BuildViews(Vessel v)
        {
            List<View> result=new List<View>();
            if (v == null || v.transform == null) return result;
            foreach (Part p in v.parts)
            {
                if (p == null || p.State == PartStates.DEAD || p.Modules == null) continue;
                foreach (PartModule mod in p.Modules)
                {
                    ModuleDockingNode node=mod as ModuleDockingNode;
                    if (node == null) continue;
                    Transform t=node.nodeTransform;
                    if (t == null && !String.IsNullOrEmpty(node.nodeTransformName))
                        t=p.FindModelTransform(node.nodeTransformName);
                    if (t != null)
                        result.Add(new View("Docking Port - "+p.partInfo.title,t,
                            new Vector3(0,0,-0.18f),Quaternion.identity));
                }
            }

            Vector3 min=new Vector3(float.MaxValue,float.MaxValue,float.MaxValue);
            Vector3 max=new Vector3(float.MinValue,float.MinValue,float.MinValue);
            foreach (Part p in v.parts)
            {
                if (p == null || p.State == PartStates.DEAD) continue;
                Renderer[] rs=p.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    Bounds b=r.bounds;
                    Vector3 c=b.center,e=b.extents;
                    for (int x=-1;x<=1;x+=2) for (int y=-1;y<=1;y+=2) for (int z=-1;z<=1;z+=2)
                    {
                        Vector3 q=v.transform.InverseTransformPoint(c+Vector3.Scale(e,new Vector3(x,y,z)));
                        min=Vector3.Min(min,q); max=Vector3.Max(max,q);
                    }
                }
                Vector3 pp=v.transform.InverseTransformPoint(p.transform.position);
                min=Vector3.Min(min,pp); max=Vector3.Max(max,pp);
            }
            if (min.x == float.MaxValue) { min=new Vector3(-1,-1,-1); max=Vector3.one; }
            Vector3 center=(min+max)*0.5f;
            float len=Mathf.Max(max.z-min.z,1f), width=Mathf.Max(max.x-min.x,0.5f);
            float end=Mathf.Max(0.35f,len*0.025f), side=Mathf.Max(0.35f,width*0.025f);

            result.Add(new View("Front of Craft - Looking Forward",v.transform,
                new Vector3(center.x,center.y,max.z+end),Quaternion.LookRotation(Vector3.forward,Vector3.up)));
            result.Add(new View("Aft of Craft - Looking Aft",v.transform,
                new Vector3(center.x,center.y,min.z-end),Quaternion.LookRotation(Vector3.back,Vector3.up)));
            result.Add(new View("Aft - From Craft Body",v.transform,
                new Vector3(center.x,max.y+0.2f,center.z+len*0.12f),Quaternion.LookRotation(Vector3.back,Vector3.up)));
            result.Add(new View("Side View - 90 Degrees Starboard - Looking Outward",v.transform,
                new Vector3(max.x+side,center.y,center.z),Quaternion.LookRotation(Vector3.right,Vector3.up)));
            return result;
        }

        private void NextView()
        {
            if (!active || views.Count==0) return;
            for (int i=0;i<views.Count;i++)
            {
                index=(index+1)%views.Count;
                if (views[index].Anchor != null) { ApplyView(); return; }
            }
            StopPov();
        }

        private void Rebuild()
        {
            if (!active || vessel == null) return;
            List<View> fresh=BuildViews(vessel);
            if (fresh.Count==0) { StopPov(); return; }
            views.Clear(); views.AddRange(fresh); index=0; ApplyView();
        }

        private void ApplyView()
        {
            if (camera == null || views.Count==0 || views[index].Anchor==null) return;
            View v=views[index];
            camera.transform.SetParent(v.Anchor,false);
            camera.transform.localPosition=v.Position;
            camera.transform.localRotation=v.Rotation;
            camera.transform.localScale=Vector3.one;
            camera.SetFoV(60f);
            if (camera.mainCamera != null) camera.mainCamera.nearClipPlane=0.03f;
            Message("POV: "+v.Name+" ("+(index+1)+"/"+views.Count+")");
        }

        private void StopPov()
        {
            if (!active && camera==null) return;
            FlightCamera c=camera != null ? camera : FlightCamera.fetch;
            if (c != null)
            {
                try
                {
                    c.SetTargetNone(); c.DeactivateUpdate();
                    c.transform.SetParent(oldParent,false);
                    c.transform.localPosition=oldPosition;
                    c.transform.localRotation=oldRotation;
                    c.transform.localScale=oldScale;
                    c.SetFoV(oldFov);
                    if (c.mainCamera != null) c.mainCamera.nearClipPlane=oldNear;
                    if (oldUpdate) c.ActivateUpdate(); else c.DeactivateUpdate();
                    if (oldTarget != null && (FlightGlobals.ActiveVessel==null || FlightGlobals.ActiveVessel==vessel))
                        c.SetTarget(oldTarget,false,oldTargetMode);
                    else if (HighLogic.LoadedScene==GameScenes.FLIGHT && FlightGlobals.ActiveVessel!=null)
                        FlightCamera.SetTarget(FlightGlobals.ActiveVessel);
                }
                catch (Exception ex) { Debug.LogWarning("[VesselPOV] Camera restore warning: "+ex); }
            }
            active=false; entering=false; vessel=null; camera=null; views.Clear(); index=0;
        }

        private static void Message(string s)
        { ScreenMessages.PostScreenMessage(s,2f,ScreenMessageStyle.UPPER_CENTER); }
    }
}