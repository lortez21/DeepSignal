using DeepSignal.Gameplay;
using DeepSignal.Review;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Editor
{
    // Isolated stage-11 artwork. No input actions, scene transitions or hardware commands.
    public static class WhiteMenuArtwork
    {
        static Material ui;
        static readonly Color Accent=new(.82f,.87f,.90f),White=new(.91f,.94f,.96f),Muted=new(.59f,.65f,.69f);
        public static void Decorate(MainMenuPanel menu)
        {
            var root=menu.transform;
            foreach(var image in menu.GetComponentsInChildren<Image>(true)){if((image.name.Contains("amber")||image.name.Contains("white marker"))||image.name=="Top signal"||image.name=="Left frame accent")image.color=Accent;else if(image.name=="Top rest"||image.name=="Divider")image.color=new Color(.31f,.37f,.41f);}
            var frame=root.Find("Panel frame").GetComponent<PortraitReviewGraphic>();ui=frame.material;
            var medium=AssetDatabase.LoadAssetAtPath<Font>("Assets/DeepSignal/Review/UI_v04/Fonts/DeepSignalUI-Medium.ttf");
            var bold=AssetDatabase.LoadAssetAtPath<Font>("Assets/DeepSignal/Review/UI_v04/Fonts/DeepSignalUI-SemiBold.ttf");
            if(!medium||!bold)throw new System.InvalidOperationException("Review fonts have not been imported.");
            foreach(var t in menu.GetComponentsInChildren<Text>(true)){t.font=t.fontSize>=24?bold:medium;t.fontStyle=FontStyle.Normal;t.color=White;}
            Plate("Housing shadow",root,0,-5,690,806,39,2,new Color(.025f,.03f,.034f),new Color(.008f,.01f,.012f),new Color(.03f,.035f,.04f)).transform.SetSiblingIndex(0);
            Plate("Metal outer bevel",root,0,0,677,790,34,3,new Color(.29f,.31f,.33f),new Color(.10f,.12f,.13f),new Color(.39f,.43f,.46f)).transform.SetSiblingIndex(1);
            Plate("Recessed seam",root,0,0,659,773,29,3,new Color(.027f,.032f,.035f),new Color(.015f,.018f,.02f),new Color(.04f,.055f,.06f)).transform.SetSiblingIndex(2);
            frame.top=new Color(.14f,.165f,.175f);frame.bottom=new Color(.045f,.057f,.064f);frame.edge=new Color(.27f,.32f,.35f);frame.border=1.5f;
            Plate("Inset header",root,0,247,588,174,16,1,new Color(.205f,.225f,.23f),new Color(.115f,.137f,.145f),new Color(.27f,.30f,.32f)).transform.SetSiblingIndex(4);
            Text(menu,"Title").fontSize=52;Text(menu,"Title").rectTransform.sizeDelta=new Vector2(530,80);
            Text(menu,"Russian title").fontSize=20;Text(menu,"Russian title").color=Accent;
            Text(menu,"Station ID").fontSize=14;Text(menu,"Station ID").color=Muted;Text(menu,"Station ID").rectTransform.anchoredPosition=new Vector2(0,348);
            Text(menu,"Footer").color=Muted;
            Text(menu.home,"Mission detail").font=medium;Text(menu.home,"Mission detail").fontSize=18;Text(menu.home,"Mission detail").color=Muted;
            Text(menu.home,"Mission detail").rectTransform.anchoredPosition=new Vector2(0,73);Text(menu.home,"Mission detail").rectTransform.sizeDelta=new Vector2(524,32);
            Text(menu.home,"Mission").fontSize=24;Text(menu.home,"Mission").rectTransform.anchoredPosition=new Vector2(0,110);Text(menu.home,"Mission").rectTransform.sizeDelta=new Vector2(524,34);
            Text(menu.home,"Pointer hint").fontSize=18;Text(menu.home,"Pointer hint").color=Muted;
            // A restrained sonar emblem belongs to the title block, outside the text area.
            var emblem=Group("Sonar emblem",root,237,235,74,74);var dim=new Color(.34f,.40f,.44f,.7f);
            Arc(emblem,0,0,32,1.4f,0,360,dim);Arc(emblem,0,0,22,1.2f,0,360,new Color(.28f,.35f,.39f,.65f));
            Line(emblem,new Vector2(-32,0),new Vector2(32,0),1,new Color(.24f,.31f,.35f,.65f));Line(emblem,new Vector2(0,-32),new Vector2(0,32),1,new Color(.24f,.31f,.35f,.65f));
            Arc(emblem,0,0,32,3,10,104,Accent);Line(emblem,new Vector2(0,0),new Vector2(16,18),2,Accent);
            Bar("Contact",emblem,-12,10,4,4,Accent);Bar("Far contact",emblem,16,-14,3,3,new Color(.46f,.52f,.56f));Bar("Center",emblem,0,0,4,4,White);
            Plate("Mission inset",menu.home.transform,0,92,556,84,10,1,new Color(.095f,.12f,.13f),new Color(.065f,.085f,.092f),new Color(.21f,.25f,.25f)).transform.SetSiblingIndex(0);
            Bar("Mission accent",menu.home.transform,-276,92,3,58,new Color(.63f,.70f,.74f));
            EnhanceButton(menu.start,true,0);EnhanceButton(menu.options,false,1);EnhanceButton(menu.exit,false,2);
            foreach(var button in new[]{menu.start,menu.options,menu.exit})
            {
                var rect=(RectTransform)button.transform;
                var shadow=Plate(button.name+" button well",button.transform.parent,rect.anchoredPosition.x,rect.anchoredPosition.y-4,rect.sizeDelta.x+8,rect.sizeDelta.y+9,15,2,new Color(.035f,.044f,.048f),new Color(.01f,.014f,.017f),new Color(.08f,.10f,.11f));shadow.transform.SetSiblingIndex(0);
            }
            Bar("Control section rule",menu.home.transform,0,-247,556,1,new Color(.22f,.27f,.28f));
            Bar("Control section signal",menu.home.transform,-242,-247,72,2,Accent);
            Bar("Footer rule",root,0,-326,556,1,new Color(.18f,.23f,.25f));
            foreach(float x in new[]{-309f,309f})foreach(float y in new[]{354f,-354f})
            {
                var screw=Group("Frame fastener",root,x,y,12,12);Arc(screw,0,0,4,2,0,360,new Color(.30f,.33f,.35f));Line(screw,new Vector2(-2,-2),new Vector2(2,2),1.3f,new Color(.065f,.08f,.085f));
            }
            // Small grooves are kept away from labels and interactive targets.
            for(int i=0;i<5;i++)Bar("Upper frame groove",root,210+i*8,363,3,7,new Color(.40f,.44f,.47f));
            // Rasterize type at twice the logical size for clean close-up camera renders.
            foreach(var t in menu.GetComponentsInChildren<Text>(true)){t.fontSize*=2;t.rectTransform.sizeDelta*=2;t.rectTransform.localScale*=.5f;}
        }
        public static void EnhanceButton(Button button,bool primary,int icon)
        {
            var p=button.GetComponent<PortraitReviewGraphic>();var r=(RectTransform)button.transform;float w=r.sizeDelta.x,h=r.sizeDelta.y;
            p.top=primary?new Color(.81f,.87f,.91f):new Color(.22f,.25f,.26f);
            p.bottom=primary?new Color(.49f,.58f,.64f):new Color(.10f,.13f,.145f);
            p.edge=primary?new Color(.94f,.97f,1f):new Color(.40f,.44f,.47f);p.border=2;p.corner=12;
            var text=button.GetComponentInChildren<Text>();text.color=primary?new Color(.035f,.055f,.07f):White;text.fontSize=primary?29:25;
            text.rectTransform.anchoredPosition=new Vector2(15,0);
            var tint=primary?new Color(.075f,.10f,.12f):new Color(.72f,.79f,.82f);
            var symbol=Group("Separate button icon",r,-235,0,38,38);
            if(icon==0){Line(symbol,new Vector2(-6,-9),new Vector2(6,0),3,tint);Line(symbol,new Vector2(6,0),new Vector2(-6,9),3,tint);}
            if(icon==1){for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Line(symbol,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*9,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*14,3,tint);}Arc(symbol,0,0,9,2,0,360,tint);Arc(symbol,0,0,3,2,0,360,tint);}
            if(icon==3){Line(symbol,new Vector2(7,-8),new Vector2(-3,0),2,tint);Line(symbol,new Vector2(-3,0),new Vector2(7,8),2,tint);Line(symbol,new Vector2(-3,0),new Vector2(12,0),2,tint);}
            if(icon==4){Bar("Pause bar",symbol,-5,0,4,20,tint);Bar("Pause bar",symbol,5,0,4,20,tint);}
            if(icon==2){Arc(symbol,0,-1,10,2,130,410,tint);Line(symbol,new Vector2(0,1),new Vector2(0,12),2,tint);}
            Bar("Button icon divider",r,-207,0,1,h-29,primary?new Color(.31f,.39f,.45f):new Color(.30f,.35f,.35f));
            Bar("Button upper bevel",r,0,h/2-3,w-32,1,primary?new Color(.98f,.99f,1f):new Color(.47f,.51f,.54f));
            for(int i=0;i<3;i++)Bar("Button grip",r,w/2-23+i*5,0,1,13,primary?new Color(.31f,.39f,.45f):new Color(.30f,.35f,.36f));
        }
        static Text Text(Component root,string name)=>Text(root.gameObject,name);
        static Text Text(GameObject root,string name)=>root.transform.Find(name).GetComponent<Text>();
        static RectTransform Group(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);return r;}
        static PortraitReviewGraphic Plate(string name,Transform p,float x,float y,float w,float h,float cut,float border,Color top,Color bottom,Color edge){var r=Group(name,p,x,y,w,h);r.gameObject.AddComponent<CanvasRenderer>();var g=r.gameObject.AddComponent<PortraitReviewGraphic>();g.material=ui;g.corner=cut;g.border=border;g.top=top;g.bottom=bottom;g.edge=edge;g.raycastTarget=false;return g;}
        static void Bar(string name,Transform p,float x,float y,float w,float h,Color c){var r=Group(name,p,x,y,w,h);var i=r.gameObject.AddComponent<Image>();i.material=ui;i.color=c;i.raycastTarget=false;}
        static void Line(Transform p,Vector2 a,Vector2 b,float thickness,Color color){var d=b-a;var r=Group("Line",p,(a.x+b.x)/2,(a.y+b.y)/2,d.magnitude,thickness);r.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);var i=r.gameObject.AddComponent<Image>();i.material=ui;i.color=color;i.raycastTarget=false;}
        static void Arc(Transform p,float x,float y,float radius,float thickness,float start,float end,Color color){int n=Mathf.CeilToInt((end-start)/7);for(int i=0;i<n;i++){float a=Mathf.Lerp(start,end,i/(float)n)*Mathf.Deg2Rad,b=Mathf.Lerp(start,end,(i+1)/(float)n)*Mathf.Deg2Rad;Line(p,new Vector2(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius),new Vector2(x+Mathf.Cos(b)*radius,y+Mathf.Sin(b)*radius),thickness,color);}}
    }
}
