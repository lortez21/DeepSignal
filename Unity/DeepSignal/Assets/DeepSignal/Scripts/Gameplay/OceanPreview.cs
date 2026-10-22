using UnityEngine;
namespace DeepSignal.Gameplay
{
    // Surface-menu scenery. Never moves an XR camera or sends platform commands.
    public sealed class OceanPreview : MonoBehaviour
    {
        public Renderer water;public Transform vessel;public float previewTime;
        Vector3 rest;Quaternion restRotation;MaterialPropertyBlock block;
        void Awake(){rest=vessel.position;restRotation=vessel.rotation;}
        void Update(){SetTime(previewTime+Time.deltaTime);}
        public void SetTime(float t){previewTime=t;block??=new MaterialPropertyBlock();block.SetFloat("_OceanTime",t);water.SetPropertyBlock(block);vessel.position=rest+Vector3.up*(Mathf.Sin(t*.6f)*.13f);vessel.rotation=restRotation*Quaternion.Euler(Mathf.Sin(t*.45f)*1.1f,0,Mathf.Sin(t*.55f)*1.5f);}
    }
}
