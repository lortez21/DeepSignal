using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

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
        Material bodyMaterial;
        bool visible;
        public void Configure(Transform left,Transform right,InputActionAsset controls,LineRenderer line,Transform dot)
        {
            leftPose=left;rightPose=right;ray=line;cursor=dot;
            leftTracked=controls.FindAction("Tracking/LeftTracked",true);rightTracked=controls.FindAction("Tracking/RightTracked",true);
            material=Resources.Load<Material>("MenuPointer");
            bodyMaterial=Resources.Load<Material>("MenuControllerBody");
            if(!material)throw new System.InvalidOperationException("MenuPointer material missing");
            ray.sharedMaterial=material;ray.useWorldSpace=true;ray.positionCount=2;
            ray.widthMultiplier=1;ray.startWidth=.006f;ray.endWidth=.009f;
            ray.startColor=new Color(.75f,.94f,1,1);ray.endColor=Color.white;
            ray.alignment=LineAlignment.View;ray.numCapVertices=4;
            ray.shadowCastingMode=ShadowCastingMode.Off;ray.receiveShadows=false;ray.sortingOrder=100;
            cursor.GetComponent<Renderer>().sharedMaterial=material;cursor.localScale=Vector3.one*.022f;
            if(leftPose)leftModel=CreateController(leftPose,"Left menu controller");
            if(rightPose)rightModel=CreateController(rightPose,"Right menu controller");
            SetVisible(false);
        }
        Transform CreateController(Transform pose,string title)
        {
            var model=new GameObject(title).transform;model.SetParent(pose,false);
            Part(model,PrimitiveType.Capsule,"Grip",new Vector3(0,-.035f,-.035f),new Vector3(.036f,.06f,.042f));
            Part(model,PrimitiveType.Sphere,"Trigger head",new Vector3(0,.015f,-.005f),new Vector3(.06f,.032f,.075f));
            var tip=Part(model,PrimitiveType.Sphere,"Aim indicator",new Vector3(0,.016f,.03f),new Vector3(.016f,.01f,.012f));
            tip.sharedMaterial=material;
            model.gameObject.SetActive(false);return model;
        }
        Renderer Part(Transform parent,PrimitiveType type,string name,Vector3 position,Vector3 scale)
        {
            var part=GameObject.CreatePrimitive(type);part.name=name;part.transform.SetParent(parent,false);
            part.transform.localPosition=position;part.transform.localScale=scale;
            var collider=part.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            var renderer=part.GetComponent<Renderer>();renderer.sharedMaterial=bodyMaterial?bodyMaterial:material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return renderer;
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
        void OnDestroy(){if(leftModel)Destroy(leftModel.gameObject);if(rightModel)Destroy(rightModel.gameObject);}
    }
}
