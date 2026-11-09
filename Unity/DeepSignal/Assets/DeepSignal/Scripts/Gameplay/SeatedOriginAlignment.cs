using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace DeepSignal.Gameplay
{
    // Align the whole tracking origin once, including both controllers. Never offsets the HMD alone.
    public sealed class SeatedOriginAlignment:MonoBehaviour
    {
        XROrigin origin;
        InputAction tracked;
        Vector3 seatLocal,forwardLocal,upLocal;
        Transform anchor;
        int trackedFrames;
        public bool Centered{get;private set;}
        public void Configure(Camera camera,InputActionAsset controls)
        {
            origin=camera.GetComponentInParent<XROrigin>();
            if(!origin){enabled=false;return;}
            tracked=controls.FindAction("Tracking/HeadTracked",true);
            anchor=origin.transform.parent;
            Vector3 seat=origin.CameraFloorOffsetObject.transform.position;
            seatLocal=anchor?anchor.InverseTransformPoint(seat):seat;
            forwardLocal=anchor?anchor.InverseTransformDirection(origin.transform.forward):origin.transform.forward;
            upLocal=anchor?anchor.InverseTransformDirection(origin.transform.up):origin.transform.up;
        }
        void LateUpdate()
        {
            if(Centered || !origin || !XRSettings.isDeviceActive || tracked.ReadValue<float>()<.5f){trackedFrames=0;return;}
            if(++trackedFrames<3)return;
            Center();
        }
        public bool Center()
        {
            if(!origin || !origin.Camera)return false;
            var up=anchor?anchor.TransformDirection(upLocal):upLocal;
            var forward=anchor?anchor.TransformDirection(forwardLocal):forwardLocal;
            if(Vector3.ProjectOnPlane(origin.Camera.transform.forward,up).sqrMagnitude<.01f)return false;
            Centered=origin.MatchOriginUpCameraForward(up,forward) && origin.MoveCameraToWorldLocation(anchor?anchor.TransformPoint(seatLocal):seatLocal);
            return Centered;
        }
    }
}
