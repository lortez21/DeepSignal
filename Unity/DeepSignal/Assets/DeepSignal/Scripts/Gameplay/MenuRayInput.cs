using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.XR;
namespace DeepSignal.Gameplay
{
    // Shared menu controls are regular editable Unity buttons. No hand meshes are needed.
    public sealed class MenuRayInput : MonoBehaviour
    {
        public Camera view; public Transform rightPose; public InputActionAsset controls;
        public Canvas canvas; public LineRenderer line; public Transform dot;
        public bool ManualSimulation {get;set;}
        Button hovered,pressed; bool heldBefore,armed,focused=true;
        InputAction fire,tracked;
        Button[] buttons;
        EventSystem pointerSystem;
        PointerEventData pointerData;
        MenuPointerVisual visual;
        void Start()
        {
            gameObject.AddComponent<SeatedOriginAlignment>().Configure(view,controls);
            var left=rightPose.parent.Find("Left aim pose");
            visual=gameObject.AddComponent<MenuPointerVisual>();visual.Configure(left,rightPose,controls,line,dot);
        }
        void OnEnable(){controls.Enable();fire=controls.FindAction("Bench/RightFire",true);tracked=controls.FindAction("Tracking/RightTracked",true);RefreshTargets();}
        // Include hidden pages once; their active/interactable state is checked on each ray.
        public void RefreshTargets(){buttons=canvas.GetComponentsInChildren<Button>(true);}
        PointerEventData Data()
        {
            if(pointerData==null||pointerSystem!=EventSystem.current){pointerSystem=EventSystem.current;pointerData=new PointerEventData(pointerSystem);}
            pointerData.Reset();pointerData.button=PointerEventData.InputButton.Left;return pointerData;
        }
        void OnDisable(){Cancel();controls.Disable();}
        void OnApplicationFocus(bool value){focused=value;if(!value)Cancel();}
        void Update()
        {
            if(ManualSimulation)return;
            if(!focused||!canvas.gameObject.activeInHierarchy){Cancel();return;}
            bool xr=XRSettings.isDeviceActive;
            var ray=xr?new Ray(rightPose.position,rightPose.forward):view.ScreenPointToRay(Mouse.current!=null?Mouse.current.position.ReadValue():new Vector2(Screen.width/2,Screen.height/2));
            Process(ray,xr?fire.ReadValue<float>()>.5f:Mouse.current!=null&&Mouse.current.leftButton.isPressed,!xr||tracked.ReadValue<float>()>.5f,xr);
        }
        public void Process(Ray ray,bool held,bool valid,bool show=false)
        {
            if(!valid){Cancel();return;}
            Button hit=null;float distance=3;
            var plane=new Plane(canvas.transform.forward,canvas.transform.position);
            if(plane.Raycast(ray,out float d)&&d>0&&d<5)
            {
                distance=d;var point=ray.GetPoint(d);
                foreach(var b in buttons)
                    if(b&&b.IsActive()&&b.IsInteractable()&&((RectTransform)b.transform).rect.Contains(b.transform.InverseTransformPoint(point))){hit=b;break;}
            }
            var data=Data();
            if(hovered!=hit){if(hovered)ExecuteEvents.Execute(hovered.gameObject,data,ExecuteEvents.pointerExitHandler);hovered=hit;if(hit)ExecuteEvents.Execute(hit.gameObject,data,ExecuteEvents.pointerEnterHandler);}
            if(!held&&!heldBefore)armed=true;
            if(held&&!heldBefore&&armed){pressed=hit;if(pressed)ExecuteEvents.Execute(pressed.gameObject,data,ExecuteEvents.pointerDownHandler);}
            if(!held&&heldBefore)
            {
                var clicked=pressed;pressed=null;
                if(clicked)ExecuteEvents.Execute(clicked.gameObject,data,ExecuteEvents.pointerUpHandler);
                if(clicked&&clicked==hit){Cancel();clicked.onClick.Invoke();return;}
            }
            heldBefore=held;
            if(visual)visual.Draw(ray,ray.GetPoint(distance),d>0&&d<5,show);
        }
        public void Cancel()
        {
            if((pressed||hovered)&&EventSystem.current){var p=Data();if(pressed)ExecuteEvents.Execute(pressed.gameObject,p,ExecuteEvents.pointerUpHandler);if(hovered)ExecuteEvents.Execute(hovered.gameObject,p,ExecuteEvents.pointerExitHandler);}
            hovered=pressed=null;armed=heldBefore=false;if(line)line.enabled=false;if(dot)dot.gameObject.SetActive(false);
            if(visual)visual.SetVisible(false);
        }
    }
}
