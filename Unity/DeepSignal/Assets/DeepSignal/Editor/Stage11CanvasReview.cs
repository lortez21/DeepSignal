using System;
using System.IO;
using DeepSignal.Gameplay;
using DeepSignal.Review;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage11CanvasReview
    {
        const string Folder="Assets/DeepSignal/Review/UI_v02";
        const string CaptureFolder="../../Captures/Stage11_Canvas_v02";
        static Material ui,metal,edgeMetal,glow;static Font font;
        static readonly Color White=new(.84f,.95f,1),Cyan=new(.20f,.85f,.94f),Dim=new(.40f,.62f,.70f),Amber=new(1,.64f,.27f),Ink=new(.015f,.055f,.085f);
        static Stage11CanvasReview(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string request="Library/DeepSignal.CanvasReview.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText("Logs/Stage11_CanvasReview.json","{\"success\":false,\"error\":\"Save the current scene before generating review copies.\"}");return;}string old=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            try{Build();File.WriteAllText("Logs/Stage11_CanvasReview.json","{\"success\":true,\"screens\":3,\"productionScenesModified\":false}");}
            catch(Exception e){File.WriteAllText("Logs/Stage11_CanvasReview.json",JsonUtility.ToJson(new Error{success=false,error=e.ToString()},true));Debug.LogException(e);}
            finally{EditorSceneManager.OpenScene(string.IsNullOrEmpty(old)?MainMenuSetup.MenuPath:old);}
        }
        [Serializable]class Error{public bool success;public string error;}
        [MenuItem("Deep Signal/Stage 11/Create three Canvas review scenes")]
        public static void Build()
        {
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save the current scene before generating review copies.");
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(CaptureFolder);AssetDatabase.Refresh();
            ui=AssetDatabase.LoadAssetAtPath<Material>("Assets/DeepSignal/Gameplay/UI/ReadableUI.mat");font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            metal=Material("Frame dark metal",new Color(.025f,.045f,.065f),.8f);edgeMetal=Material("Frame bevel",new Color(.04f,.07f,.09f),.65f);glow=Material("Frame signal",Cyan,0,true);
            foreach(string state in new[]{"MainMenu","Settings","Pause"})
            {
                EditorSceneManager.OpenScene(state=="Pause"?MainMenuSetup.DivePath:MainMenuSetup.MenuPath);
                var camera=Camera.main;Prepare(camera,state=="Pause");
                var root=CreateCanvas(camera,state);if(state=="MainMenu")Main(root);else if(state=="Settings")Settings(root);else Pause(root);
                foreach(var g in root.GetComponentsInChildren<ReviewPanelGraphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);}
                Canvas.ForceUpdateCanvases();
                EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),Folder+"/Review_"+state+".unity");
                Capture(camera,state);
            }
            AssetDatabase.SaveAssets();Debug.Log("STAGE11_CANVAS_REVIEW_OK");
        }
        static void Prepare(Camera camera,bool pause)
        {
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))canvas.gameObject.SetActive(false);
            foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {string ns=b.GetType().Namespace??"";if(ns.StartsWith("DeepSignal") && !(b is Graphic))b.enabled=false;}
            camera.fieldOfView=52;camera.aspect=16f/9f;var cd=camera.GetUniversalAdditionalCameraData();cd.renderPostProcessing=true;cd.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;cd.antialiasingQuality=AntialiasingQuality.High;
            var ocean=Object.FindFirstObjectByType<OceanPreview>();
            if(ocean)
            {
                // SetTime has runtime-only rest state. Preserve the actual authored menu vessel pose in Edit mode.
                var pos=ocean.vessel.position;var rot=ocean.vessel.rotation;ocean.SetTime(8);ocean.vessel.SetPositionAndRotation(pos+Vector3.up*.04f,rot);
            }
        }
        static RectTransform CreateCanvas(Camera cam,string state)
        {
            var go=new GameObject("ART REVIEW ONLY - "+state,typeof(RectTransform),typeof(Canvas));go.tag="EditorOnly";
            var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=cam;c.sortingOrder=50;
            var r=go.GetComponent<RectTransform>();r.sizeDelta=new Vector2(1260,720);r.localScale=Vector3.one*(state=="Pause"?.0019f:.00165f);
            r.position=cam.transform.position+cam.transform.forward*2.18f+cam.transform.up*(state=="Pause"?.08f:.03f)+cam.transform.right*(state=="Pause"?0:-.55f);
            r.rotation=cam.transform.rotation*Quaternion.Euler(0,state=="Pause"?0:-4,0);
            return r;
        }
        static void Main(RectTransform r)
        {
            Brand(r,"DEEP SIGNAL","ГЛУБИННЫЙ СИГНАЛ","ПРИЧАЛ 07  /  ЭКСПЕДИЦИЯ 01");
            Frame(r,1260,394,-112);
            Text("Mission",r,-560,34,880,52,"ДОБЕРИСЬ ДО БАЗЫ",36,White,FontStyle.Bold);
            Text("Mission detail",r,-560,-13,880,35,"8 минут на глубине. Две пушки. Один путь домой.",25,Dim);
            Status(r,470,32,"АВТОПИЛОТ",Cyan);
            Action(r,"Start",-320,-124,500,102,"НАЧАТЬ ЗАПЛЫВ",true,"01");
            Action(r,"Settings",130,-124,330,102,"НАСТРОЙКИ",false,"02");
            Action(r,"Exit",450,-124,250,102,"ВЫХОД",false,"03");
            Line("Footer divider",r,new Vector2(-568,-211),new Vector2(571,-211),1,new Color(.18f,.38f,.45f,.7f));
            Text("Pointer instruction",r,-552,-253,1020,32,"ПРАВЫЙ КОНТРОЛЛЕР  /  НАВЕДИ И НАЖМИ КУРОК",22,Dim);
            SignalBars(r,548,-251);
        }
        static void Settings(RectTransform r)
        {
            Brand(r,"НАСТРОЙКИ","ЗВУК ВО ВРЕМЯ ПОГРУЖЕНИЯ","DEEP SIGNAL  /  АУДИО");
            Frame(r,1260,442,-130);
            Volume(r,"Music",34,"МУЗЫКА",65);
            Volume(r,"Effects",-92,"ЭФФЕКТЫ И ГОЛОС",80);
            Action(r,"Back",-382,-243,370,76,"НАЗАД",true,"←");
            Text("Saved hint",r,-125,-243,690,38,"Изменения сохраняются автоматически",23,Dim);
        }
        static void Pause(RectTransform r)
        {
            Brand(r,"ПАУЗА","ЗАПЛЫВ ПРИОСТАНОВЛЕН","DEEP SIGNAL  /  КАБИНА");
            Frame(r,1260,434,-126);
            Text("Route label",r,-560,39,820,35,"ПУТЬ ДО БАЗЫ",24,Dim);
            Text("Route value",r,402,39,165,38,"46%",30,Cyan,FontStyle.Bold,TextAnchor.MiddleRight);
            Segments(r,"Route progress",0,-10,1130,10,40,.46f,Cyan);
            Text("Time",r,-560,-61,500,34,"3:42 / 8:00",29,White);
            Text("Hull",r,290,-61,278,34,"КОРПУС 70%",26,White,FontStyle.Normal,TextAnchor.MiddleRight);
            Action(r,"Continue",-280,-168,560,94,"ПРОДОЛЖИТЬ",true,"▶");
            Action(r,"Menu",294,-168,530,94,"В ГЛАВНОЕ МЕНЮ",false,"←");
            Text("Resume hint",r,-556,-268,1100,35,"X  /  ПРОДОЛЖИТЬ С ОТСЧЁТОМ 3 · 2 · 1",22,Dim);
        }
        static void Brand(Transform r,string title,string subtitle,string eyebrow)
        {
            Text("Eyebrow",r,-588,296,1040,32,eyebrow,22,Cyan);
            Text("Main title",r,-590,214,1180,122,title,98,White,FontStyle.Normal);
            Text("Subtitle",r,-582,135,1120,38,subtitle,28,Cyan);
            Line("Title rule",r,new Vector2(-587,103),new Vector2(603,103),1.2f,new Color(.17f,.55f,.63f,.55f));
            Line("Title signal",r,new Vector2(-587,103),new Vector2(-346,103),3,Cyan);
            SignalBars(r,570,294);
        }
        static void Frame(Transform r,float width,float height,float y)
        {
            var chassis=Rect("Console chassis - separate frame",r,0,y,width+38,height+34);
            Plate("Outer rim",chassis,0,0,width+38,height+34,42,new Color(.045f,.10f,.14f,.97f),new Color(.012f,.025f,.04f,.98f),new Color(.21f,.31f,.36f),2);
            Plate("Inner bevel",chassis,0,0,width+18,height+14,35,new Color(.06f,.15f,.20f,.9f),new Color(.02f,.06f,.10f,.92f),new Color(.08f,.25f,.32f),1);
            var glass=Plate("Smoked glass",chassis,0,0,width,height,28,new Color(.04f,.14f,.20f,.96f),new Color(.018f,.06f,.10f,.98f),new Color(.14f,.47f,.57f,.85f),3f);
            glass.transform.localPosition+=new Vector3(0,0,-8);
            // Physical thickness and ribs remain independent meshes, behind the transparent display plane.
            Box("Upper rail",chassis,new Vector3(0,height/2+13,14),new Vector3(width-52,12,23),metal);
            Box("Lower rail",chassis,new Vector3(0,-height/2-13,14),new Vector3(width-52,12,23),metal);
            foreach(float side in new[]{-1f,1f})
            {
                Box("Side housing",chassis,new Vector3(side*(width/2+15),0,17),new Vector3(16,height-70,32),edgeMetal);
                for(int i=0;i<4;i++)Bar("Cooling slit",chassis,side*(width/2+5),-18+i*12,6,3,new Color(.26f,.45f,.51f));
                Bar("Signal marker",chassis,side*(width/2-22),height/2-22,38,4,Cyan);
            }
            Bar("Lower amber marker",chassis,width/2-78,-height/2+12,77,3,Amber);
        }
        static void Volume(Transform r,string id,float y,string label,int percent)
        {
            var group=Rect(id+" - independent volume control",r,0,y,1150,100);
            Text("Label",group,-560,14,380,42,label,29,White,FontStyle.Bold);
            Text("Value",group,445,14,110,48,percent+"%",34,Cyan,FontStyle.Bold,TextAnchor.MiddleRight);
            Step(group,"Minus",-96,10,"−");Step(group,"Plus",343,10,"+");
            Segments(group,"Level",125,10,330,24,20,percent/100f,Cyan);
            Line("Row divider",group,new Vector2(-560,-47),new Vector2(560,-47),1,new Color(.14f,.31f,.37f,.6f));
        }
        static void Step(Transform r,string name,float x,float y,string label)
        {
            var p=Plate(name,r,x,y,63,62,10,new Color(.055f,.18f,.23f),new Color(.025f,.09f,.13f),new Color(.25f,.53f,.60f),2);
            var b=p.gameObject.AddComponent<Button>();b.targetGraphic=p;Text("Label",p.transform,-30,0,60,56,label,34,White,FontStyle.Normal,TextAnchor.MiddleCenter);
        }
        static void Action(Transform r,string name,float x,float y,float w,float h,string text,bool primary,string number)
        {
            var p=Plate(name+" button",r,x,y,w,h,20,primary?new Color(.10f,.40f,.47f):new Color(.035f,.12f,.18f),primary?new Color(.035f,.20f,.29f):new Color(.012f,.055f,.095f),primary?Cyan:new Color(.20f,.39f,.47f),primary?3:2);
            p.raycastTarget=true;var b=p.gameObject.AddComponent<Button>();b.targetGraphic=p;var c=b.colors;c.highlightedColor=new Color(1.2f,1.35f,1.35f);c.pressedColor=new Color(.55f,.85f,.9f);b.colors=c;
            var accent=primary?Amber:Cyan;Bar("Active edge",p.transform,-w/2+2,0,4,h-40,accent);
            Text("Index or symbol",p.transform,-w/2+20,1,56,42,number,22,accent,FontStyle.Bold,TextAnchor.MiddleCenter);
            Text("Label",p.transform,-w/2+87,0,w-109,h-14,text,28,White,FontStyle.Bold);
            if(primary)Bar("Primary light",p.transform,-w*.14f,h/2-1,w*.53f,2,Cyan);
        }
        static void Segments(Transform r,string name,float x,float y,float width,float height,int count,float value,Color color)
        {
            var root=Rect(name,r,x,y,width,height);float step=width/count;
            for(int i=0;i<count;i++)Bar("Segment "+(i+1),root,-width/2+step*(i+.5f),0,step-3,height,i<count*value?color:new Color(.09f,.23f,.29f));
        }
        static void Status(Transform p,float x,float y,string s,Color c){Bar("Status lamp",p,x-129,y,7,7,c);Text("Status label",p,x-111,y,220,35,s,21,c);}
        static void SignalBars(Transform p,float x,float y){for(int i=0;i<5;i++)Bar("Signal "+i,p,x+i*7,y,3,7+(i%3)*5,Cyan);}
        static RectTransform Rect(string name,Transform p,float x,float y,float w,float h){var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(p,false);t.sizeDelta=new Vector2(w,h);t.anchoredPosition=new Vector2(x,y);return t;}
        static ReviewPanelGraphic Plate(string n,Transform p,float x,float y,float w,float h,float cut,Color top,Color bottom,Color edge,float stroke){var obj=Rect(n,p,x,y,w,h).gameObject;obj.AddComponent<CanvasRenderer>();var g=obj.AddComponent<ReviewPanelGraphic>();g.material=ui;g.raycastTarget=false;g.cut=cut;g.top=top;g.bottom=bottom;g.edge=edge;g.stroke=stroke;return g;}
        static Text Text(string n,Transform p,float left,float y,float w,float h,string value,int size,Color color,FontStyle style=FontStyle.Normal,TextAnchor align=TextAnchor.MiddleLeft){var t=Rect(n,p,left+w*.5f,y,w,h).gameObject.AddComponent<Text>();t.material=ui;t.font=font;t.fontSize=size;t.fontStyle=style;t.color=color;t.text=value;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;return t;}
        static Image Bar(string n,Transform p,float x,float y,float w,float h,Color color){var i=Rect(n,p,x,y,w,h).gameObject.AddComponent<Image>();i.material=ui;i.color=color;i.raycastTarget=false;return i;}
        static void Line(string n,Transform p,Vector2 a,Vector2 b,float thickness,Color color){var d=b-a;var i=Bar(n,p,(a.x+b.x)*.5f,(a.y+b.y)*.5f,d.magnitude,thickness,color);i.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);}
        static void Box(string n,Transform p,Vector3 pos,Vector3 scale,Material mat){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=pos;g.transform.localScale=scale;Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=mat;}
        static Material Material(string name,Color color,float metallic,bool emission=false){string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",.55f);if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*2);}return m;}
        static void Capture(Camera camera,string state)
        {
            const int w=1920,h=1080;var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();var tex=new Texture2D(w,h,TextureFormat.RGB24,false);var old=RenderTexture.active;
            try{Canvas.ForceUpdateCanvases();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(CaptureFolder+"/"+state+"_Unity.png",tex.EncodeToPNG());}
            finally{RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
        }
    }
}
