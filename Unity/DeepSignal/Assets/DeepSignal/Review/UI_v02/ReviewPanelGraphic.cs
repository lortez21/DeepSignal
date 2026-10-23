using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Review
{
    // Vector geometry for isolated art-review Canvases. No gameplay or hardware behavior.
    [ExecuteAlways, AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ReviewPanelGraphic : MaskableGraphic
    {
        protected ReviewPanelGraphic(){useLegacyMeshGeneration=false;}
        public float cut=22,stroke=1.5f;
        public Color top=new(.02f,.10f,.16f,.94f),bottom=new(.005f,.035f,.075f,.94f),edge=new(.19f,.63f,.72f,.65f);
        public override Texture mainTexture=>Texture2D.whiteTexture;
        static Vector2[] Points(Rect r,float c)=>new[]{new Vector2(r.xMin+c,r.yMin),new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMax-c),new Vector2(r.xMax-c,r.yMax),new Vector2(r.xMin,r.yMax),new Vector2(r.xMin,r.yMin+c)};
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;var outer=Points(r,cut);var inner=Points(new Rect(r.x+stroke,r.y+stroke,r.width-stroke*2,r.height-stroke*2),Mathf.Max(0,cut-stroke));
            for(int i=0;i<6;i++){vh.AddVert(outer[i],edge*color,Vector2.zero);vh.AddVert(inner[i],edge*color,Vector2.zero);}
            for(int i=0;i<6;i++){int j=(i+1)%6;vh.AddTriangle(i*2,j*2,i*2+1);vh.AddTriangle(i*2+1,j*2,j*2+1);}
            int n=vh.currentVertCount;vh.AddVert(r.center,Color.Lerp(bottom,top,.5f)*color,Vector2.zero);
            for(int i=0;i<6;i++)vh.AddVert(inner[i],Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,inner[i].y))*color,Vector2.zero);
            for(int i=0;i<6;i++)vh.AddTriangle(n,n+i+1,n+(i+1)%6+1);
        }
    }
}
