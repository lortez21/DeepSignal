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
    public static class Stage11WhiteScreens
    {
        static Material ui;static Font medium,bold;
        static readonly Color White=new(.91f,.94f,.96f),Muted=new(.59f,.65f,.69f),Accent=new(.82f,.87f,.90f),Track=new(.13f,.19f,.23f);
        public static void BuildOtherScreens(string folder,string captures)
        {
            ui=AssetDatabase.LoadAssetAtPath<Material>("Assets/DeepSignal/Gameplay/UI/ReadableUI.mat");
            medium=AssetDatabase.LoadAssetAtPath<Font>("Assets/DeepSignal/Review/UI_v04/Fonts/DeepSignalUI-Medium.ttf");bold=AssetDatabase.LoadAssetAtPath<Font>("Assets/DeepSignal/Review/UI_v04/Fonts/DeepSignalUI-SemiBold.ttf");
            EditorSceneManager.OpenScene(folder+"/Review_MainMenu.unity");
            var menu=Object.FindFirstObjectByType<MainMenuPanel>();
            var shell=Object.Instantiate(menu.gameObject);shell.name="Review portrait shell";Object.DestroyImmediate(shell.GetComponent<MainMenuPanel>());shell.GetComponent<Canvas>().worldCamera=null;
            string prefabPath=folder+"/Review_PortraitShell.prefab";PrefabUtility.SaveAsPrefabAsset(shell,prefabPath);Object.DestroyImmediate(shell);
            var root=(RectTransform)menu.transform;PrepareRoot(root,"НАСТРОЙКИ","ЗВУК И ГОЛОС","DEEP SIGNAL  /  УПРАВЛЕНИЕ ЗВУКОМ",true);
            var content=Rect("Settings - separate review controls",root,0,0,650,760);
            Volume(content,75,"МУЗЫКА",65);Volume(content,-57,"ЭФФЕКТЫ И ГОЛОС",80);
            Label(content,"Save hint",0,-152,552,30,"Изменения сохраняются автоматически",16,Muted);
            Action(content,"Back",-217,74,"НАЗАД",true,3);
            Label(content,"Input hint",0,-291,556,50,"Наведи на − или +\nи нажми правый курок",18,Muted);
            RetinalText(content);Rebuild(root);SaveAndCapture(folder,captures,"Settings",root);

            EditorSceneManager.OpenScene(MainMenuSetup.DivePath);
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))canvas.gameObject.SetActive(false);
            foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))if((b.GetType().Namespace??"").StartsWith("DeepSignal")&&!(b is Graphic))b.enabled=false;
            var camera=Camera.main;SetCamera(camera);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            go.name="ART REVIEW v06 - pause";root=go.GetComponent<RectTransform>();root.localScale=Vector3.one*.00175f;root.position=camera.transform.position+camera.transform.forward*2.05f+Vector3.up*.08f;root.rotation=camera.transform.rotation;go.GetComponent<Canvas>().worldCamera=camera;
            PrepareRoot(root,"ПАУЗА","ЗАПЛЫВ ПРИОСТАНОВЛЕН","DEEP SIGNAL  /  БОРТОВАЯ СИСТЕМА",false);
            content=Rect("Pause - separate review controls",root,0,0,650,760);
            var route=Plate("Route card",content,0,84,556,98);
            Label(route.transform,"Route label",-70,23,365,30,"ПУТЬ ДО БАЗЫ",22,Muted,TextAnchor.MiddleLeft);
            Label(route.transform,"Route value",207,23,85,35,"46%",28,White,TextAnchor.MiddleRight);
            Segments(route.transform,0,-20,506,12,.46f,White);
            Stat(content,-144,-24,"ВРЕМЯ ЗАПЛЫВА","3:42 / 8:00");Stat(content,144,-24,"КОРПУС","70%");
            Action(content,"Continue",-128,78,"ПРОДОЛЖИТЬ",true,0);Action(content,"Main menu",-222,68,"В ГЛАВНОЕ МЕНЮ",false,3);
            Label(content,"Resume hint",0,-292,556,48,"X — продолжить\nс отсчётом 3 · 2 · 1",18,Muted);
            RetinalText(content);Rebuild(root);SaveAndCapture(folder,captures,"Pause",root);
            AssetDatabase.SaveAssets();
        }
        static void PrepareRoot(RectTransform root,string title,string subtitle,string identifier,bool settings)
        {
            root.Find("Main page").gameObject.SetActive(false);root.Find("Settings page").gameObject.SetActive(false);
            root.Find("Title").GetComponent<Text>().text=title;root.Find("Russian title").GetComponent<Text>().text=subtitle;root.Find("Station ID").GetComponent<Text>().text=identifier;
            root.Find("Footer").GetComponent<Text>().text="DEEP SIGNAL    •    ЭКСПЕДИЦИЯ 01";
            root.Find("Sonar emblem").gameObject.SetActive(false);
            var icon=Rect(settings?"Settings emblem":"Pause emblem",root,237,235,74,74);
            if(settings){for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Line(icon,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*21,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*29,4,Accent);}Arc(icon,21,2,Muted);Arc(icon,8,2,Accent);}
            else{Arc(icon,30,1.5f,Muted);Bar(icon,"Pause bar left",-8,0,6,29,Accent);Bar(icon,"Pause bar right",8,0,6,29,Accent);}
            Bar(root,"Content footer rule",0,-257,556,1.5f,new Color(.24f,.30f,.33f));Bar(root,"Content footer accent",-242,-257,72,2,Accent);
        }
        static void Volume(Transform parent,float y,string label,int value)
        {
            var row=Plate(label+" volume card",parent,0,y,556,114);
            Label(row.transform,"Label",-58,32,391,32,label,23,White,TextAnchor.MiddleLeft);Label(row.transform,"Value",211,32,86,34,value+"%",27,White,TextAnchor.MiddleRight);
            Step(row.transform,-229,-21,"−");Step(row.transform,229,-21,"+");Segments(row.transform,0,-21,330,14,value/100f,Accent);
        }
        static void Step(Transform parent,float x,float y,string sign)
        {
            var p=Plate("Volume "+sign,parent,x,y,59,52);p.top=new Color(.23f,.27f,.29f);p.bottom=new Color(.12f,.16f,.18f);p.edge=new Color(.38f,.44f,.47f);p.border=2;
            var b=p.gameObject.AddComponent<Button>();b.targetGraphic=p;p.raycastTarget=true;Label(p.transform,"Label",0,1,54,45,sign,30,White);
        }
        static void Stat(Transform parent,float x,float y,string label,string value)
        {
            var card=Plate(label+" card",parent,x,y,268,76);Label(card.transform,"Label",0,20,237,24,label,14,Muted);Label(card.transform,"Value",0,-13,237,37,value,28,White);
        }
        static void Action(Transform parent,string name,float y,float h,string label,bool primary,int icon)
        {
            Plate(name+" well",parent,0,y-4,564,h+9).transform.SetAsFirstSibling();
            var p=Plate(name+" button",parent,0,y,556,h);p.raycastTarget=true;var b=p.gameObject.AddComponent<Button>();b.targetGraphic=p;
            Label(p.transform,"Label",0,0,536,h-10,label,27,White);
            WhiteMenuArtwork.EnhanceButton(b,primary,icon);
        }
        static void Segments(Transform parent,float x,float y,float w,float h,float value,Color active){var r=Rect("Level segments",parent,x,y,w,h);const int n=20;for(int i=0;i<n;i++)Bar(r,"Segment "+i,-w/2+w/n*(i+.5f),0,w/n-3,h,i<Mathf.RoundToInt(n*value)?active:Track);}
        static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);return r;}
        static PortraitReviewGraphic Plate(string name,Transform parent,float x,float y,float w,float h){var r=Rect(name,parent,x,y,w,h);r.gameObject.AddComponent<CanvasRenderer>();var p=r.gameObject.AddComponent<PortraitReviewGraphic>();p.material=ui;p.corner=10;p.border=1.5f;p.top=new Color(.11f,.14f,.16f);p.bottom=new Color(.06f,.08f,.095f);p.edge=new Color(.25f,.31f,.34f);p.raycastTarget=false;return p;}
        static Text Label(Transform parent,string name,float x,float y,float w,float h,string label,int size,Color c,TextAnchor align=TextAnchor.MiddleCenter){var r=Rect(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<Text>();t.material=ui;t.font=size>=22?bold:medium;t.fontSize=size;t.color=c;t.alignment=align;t.raycastTarget=false;t.text=label;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;}
        static void RetinalText(Transform root){foreach(var t in root.GetComponentsInChildren<Text>(true)){t.fontSize*=2;t.rectTransform.sizeDelta*=2;t.rectTransform.localScale*=.5f;}}
        static void Bar(Transform parent,string name,float x,float y,float w,float h,Color c){var r=Rect(name,parent,x,y,w,h);var i=r.gameObject.AddComponent<Image>();i.material=ui;i.color=c;i.raycastTarget=false;}
        static void Line(Transform p,Vector2 a,Vector2 b,float thickness,Color c){var d=b-a;var r=Rect("Line",p,(a.x+b.x)/2,(a.y+b.y)/2,d.magnitude,thickness);r.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);var i=r.gameObject.AddComponent<Image>();i.material=ui;i.color=c;i.raycastTarget=false;}
        static void Arc(Transform p,float radius,float thickness,Color c){for(int i=0;i<48;i++){float a=i*Mathf.PI/24,b=(i+1)*Mathf.PI/24;Line(p,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,thickness,c);}}
        static void Rebuild(Transform root){foreach(var g in root.GetComponentsInChildren<Graphic>(true)){g.SetAllDirty();if(g.isActiveAndEnabled)g.Rebuild(CanvasUpdate.PreRender);}Canvas.ForceUpdateCanvases();}
        static void SetCamera(Camera c){c.fieldOfView=52;c.aspect=16f/9f;var d=c.GetUniversalAdditionalCameraData();d.renderPostProcessing=true;d.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;d.antialiasingQuality=AntialiasingQuality.High;}
        static void SaveAndCapture(string folder,string captures,string state,RectTransform root)
        {
            var camera=Camera.main;SetCamera(camera);EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),folder+"/Review_"+state+".unity");
            Capture(camera,captures+"/"+state+"_Overview.png",1920,1080);
            camera.transform.position=new Vector3(root.position.x,root.position.y,camera.transform.position.z);camera.fieldOfView=state=="Pause"?45:43;camera.aspect=1200f/1360f;
            Capture(camera,captures+"/"+state+"_Detail.png",1200,1360);
        }
        static void Capture(Camera camera,string path,int w,int h)
        {
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();var tex=new Texture2D(w,h,TextureFormat.RGB24,false);var previous=RenderTexture.active;
            try{Canvas.ForceUpdateCanvases();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
            finally{RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
        }
    }
}
