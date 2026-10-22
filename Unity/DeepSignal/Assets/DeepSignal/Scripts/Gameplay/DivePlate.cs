using UnityEngine;
using UnityEngine.UI;
namespace DeepSignal.Gameplay
{
    // Editable vector geometry, not a baked mockup. Color is also the Button tint.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DivePlate : MaskableGraphic
    {
        public float corner=12,border=1.5f;
        public Color edge=new Color(.12f,.65f,.68f,.8f);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            Ring(vh,r,corner,edge*color);
            r=new Rect(r.x+border,r.y+border,r.width-2*border,r.height-2*border);
            Ring(vh,r,Mathf.Max(0,corner-border),new Color(.045f,.11f,.15f,.98f)*color,true);
        }
        static void Ring(VertexHelper vh,Rect r,float c,Color col,bool gradient=false)
        {
            int n=vh.currentVertCount;
            Vector2[] p={new(r.xMin+c,r.yMin),new(r.xMax-c,r.yMin),new(r.xMax,r.yMin+c),new(r.xMax,r.yMax-c),
                new(r.xMax-c,r.yMax),new(r.xMin+c,r.yMax),new(r.xMin,r.yMax-c),new(r.xMin,r.yMin+c)};
            vh.AddVert(r.center,col,Vector2.zero);
            for(int i=0;i<8;i++)
            {
                var tint=col;if(gradient){float shade=Mathf.Lerp(.55f,1.45f,Mathf.InverseLerp(r.yMin,r.yMax,p[i].y));tint.r*=shade;tint.g*=shade;tint.b*=shade;}
                vh.AddVert(p[i],tint,Vector2.zero);
            }
            for(int i=0;i<8;i++)vh.AddTriangle(n,n+1+i,n+1+(i+1)%8);
        }
    }
}
