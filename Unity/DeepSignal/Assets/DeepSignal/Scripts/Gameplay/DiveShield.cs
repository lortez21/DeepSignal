using UnityEngine;
using UnityEngine.UI;
namespace DeepSignal.Gameplay
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DiveShield : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            Vector2[] points={new(-.42f,.30f),new(0,.48f),new(.42f,.30f),new(.38f,-.06f),new(.23f,-.32f),new(0,-.5f),new(-.23f,-.32f),new(-.38f,-.06f)};
            for(int i=0;i<points.Length;i++)
            {
                Vector2 a=r.center+Vector2.Scale(points[i],r.size),b=r.center+Vector2.Scale(points[(i+1)%points.Length],r.size);
                Vector2 normal=new Vector2(-(b-a).y,(b-a).x).normalized*1.7f;int start=vh.currentVertCount;
                vh.AddVert(a-normal,color,Vector2.zero);vh.AddVert(a+normal,color,Vector2.zero);vh.AddVert(b+normal,color,Vector2.zero);vh.AddVert(b-normal,color,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
            }
        }
    }
}
