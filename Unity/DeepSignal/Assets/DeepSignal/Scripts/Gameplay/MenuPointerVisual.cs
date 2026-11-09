using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace DeepSignal.Gameplay
{
    // Shared by all menu screens. Aim poses use the same OpenXR aim position/rotation pair.
    public sealed class MenuPointerVisual : MonoBehaviour
    {
        Transform leftPose,rightPose,leftModel,rightModel;
        InputAction leftTracked,rightTracked;
        LineRenderer ray;
        Transform cursor;
        Material material;
        readonly List<InputAction> modelActions=new();
        readonly Dictionary<Material,Material> modelMaterials=new();
        bool visible;
        public void Configure(Transform left,Transform right,InputActionAsset controls,LineRenderer line,Transform dot)
        {
            leftPose=left;rightPose=right;ray=line;cursor=dot;
            leftTracked=controls.FindAction("Tracking/LeftTracked",true);rightTracked=controls.FindAction("Tracking/RightTracked",true);
            material=Resources.Load<Material>("MenuPointer");
            if(!material)throw new System.InvalidOperationException("MenuPointer material missing");
            ray.sharedMaterial=material;ray.useWorldSpace=true;ray.positionCount=2;
            ray.widthMultiplier=1;ray.startWidth=.006f;ray.endWidth=.009f;
            ray.startColor=new Color(.75f,.94f,1,1);ray.endColor=Color.white;
            ray.alignment=LineAlignment.View;ray.numCapVertices=4;
            ray.shadowCastingMode=ShadowCastingMode.Off;ray.receiveShadows=false;ray.sortingOrder=100;
            cursor.GetComponent<Renderer>().sharedMaterial=material;cursor.localScale=Vector3.one*.022f;
            if(leftPose)leftModel=CreateController(leftPose,"Left");
            if(rightPose)rightModel=CreateController(rightPose,"Right");
            SetVisible(false);
        }
        Transform CreateController(Transform aim,string hand)
        {
            var prefab=Resources.Load<GameObject>("XRIControllers/"+hand);
            if(!prefab)throw new System.InvalidOperationException("XRI "+hand+" controller prefab missing");
            // The model uses the grip pose. Aim remains independent for precise UI pointing.
            var model=new GameObject(hand+" menu controller");model.SetActive(false);
            model.transform.SetParent(aim.parent,false);
            var driver=model.AddComponent<TrackedPoseDriver>();
            driver.positionInput=ModelAction(hand,"devicePosition","Vector3");
            driver.rotationInput=ModelAction(hand,"deviceRotation","Quaternion");
            driver.trackingStateInput=ModelAction(hand,"trackingState","Integer");
            driver.updateType=TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            // Preserve sample model offsets, orientation, mirrored handedness and materials.
            var instance=Instantiate(prefab,model.transform,false);
            // World-space panels draw without depth; draw the nearby controllers after those panels.
            // Keep the supplied PBR colours/textures, and the pointer above both.
            foreach(var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var source=materials[i];
                    if(!modelMaterials.TryGetValue(source,out var overlay))
                    {overlay=new Material(source){renderQueue=4050};modelMaterials.Add(source,overlay);}
                    materials[i]=overlay;
                }
                renderer.sharedMaterials=materials;
                renderer.sortingOrder=50;
            }
            return model.transform;
        }
        InputActionProperty ModelAction(string hand,string control,string type)
        {
            var action=new InputAction(hand+" model "+control,InputActionType.Value,
                "<XRController>{"+hand+"Hand}/"+control,expectedControlType:type);
            modelActions.Add(action);return new InputActionProperty(action);
        }
        public void SetVisible(bool value)
        {
            visible=value;
            if(leftModel)leftModel.gameObject.SetActive(value && leftTracked.ReadValue<float>()>.5f);
            if(rightModel)rightModel.gameObject.SetActive(value && rightTracked.ReadValue<float>()>.5f);
        }
        public void Draw(Ray aim,Vector3 endpoint,bool hit,bool show)
        {
            SetVisible(show);ray.enabled=show;cursor.gameObject.SetActive(show&&hit);
            if(!show)return;
            ray.SetPosition(0,aim.origin+aim.direction*.045f);ray.SetPosition(1,endpoint-aim.direction*.012f);
            cursor.position=endpoint-aim.direction*.018f;
            // Constant apparent size over the supported menu distance range.
            cursor.localScale=Vector3.one*Mathf.Clamp(Vector3.Distance(aim.origin,endpoint)*.011f,.018f,.045f);
        }
        void LateUpdate(){if(visible)SetVisible(true);}
        void OnDestroy()
        {
            if(leftModel){leftModel.gameObject.SetActive(false);Destroy(leftModel.gameObject);}
            if(rightModel){rightModel.gameObject.SetActive(false);Destroy(rightModel.gameObject);}
            foreach(var action in modelActions)action.Dispose();
            foreach(var material in modelMaterials.Values)Destroy(material);
        }
    }
}
