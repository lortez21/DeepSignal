using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Review
{
    // Same eight clipped corners as the original menu, with independently editable colors.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class PortraitReviewGraphic : MaskableGraphic
    {
        public float corner = 26, border = 2;
        public Color top = new(.20f,.205f,.215f), bottom = new(.07f,.075f,.08f);
        public Color edge = new(.48f,.40f,.27f);
        public override Texture mainTexture => Texture2D.whiteTexture;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            Fill(vh, r, corner, edge * color, edge * color);
            var inner = new Rect(r.x + border, r.y + border, r.width - 2*border, r.height - 2*border);
            Fill(vh, inner, Mathf.Max(0,corner-border), bottom * color, top * color);
        }
        static void Fill(VertexHelper vh, Rect r, float cut, Color low, Color high)
        {
            int n=vh.currentVertCount;
            Vector2[] p={new(r.xMin+cut,r.yMin),new(r.xMax-cut,r.yMin),new(r.xMax,r.yMin+cut),new(r.xMax,r.yMax-cut),
                new(r.xMax-cut,r.yMax),new(r.xMin+cut,r.yMax),new(r.xMin,r.yMax-cut),new(r.xMin,r.yMin+cut)};
            vh.AddVert(r.center,Color.Lerp(low,high,.5f),Vector2.zero);
            foreach(var point in p)vh.AddVert(point,Color.Lerp(low,high,Mathf.InverseLerp(r.yMin,r.yMax,point.y)),Vector2.zero);
            for(int i=0;i<8;i++)vh.AddTriangle(n,n+i+1,n+(i+1)%8+1);
        }
    }
}
