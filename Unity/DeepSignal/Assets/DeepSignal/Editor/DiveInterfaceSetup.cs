using System;
using System.IO;
using DeepSignal.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class DiveInterfaceSetup
    {
        public const string ScenePath="Assets/DeepSignal/Scenes/Dive_Stage07.unity";
        const string Request="Library/DeepSignal.Interface.request",Folder="Assets/DeepSignal/Gameplay/UI";
        static Material material;static Font font;
        static readonly Color Cyan=new(.35f,.94f,.93f),White=new(.88f,.98f,1),Muted=new(.44f,.69f,.74f),Amber=new(1,.68f,.28f);
        static DiveInterfaceSetup(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(!File.Exists(Request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string op=File.ReadAllText(Request).Trim();File.Delete(Request);
            try
            {
                if(op=="build")Build();else if(op=="polish")Polish();else if(op=="open")EditorSceneManager.OpenScene(ScenePath);else throw new Exception("Unknown operation "+op);
                File.WriteAllText("Logs/DeepSignal.Interface.json",JsonUtility.ToJson(new Report{success=true,utc=DateTime.UtcNow.ToString("O"),detail=op},true));
            }
            catch(Exception e){File.WriteAllText("Logs/DeepSignal.Interface.json",JsonUtility.ToJson(new Report{success=false,detail=e.ToString()},true));Debug.LogException(e);}
        }
        [MenuItem("Deep Signal/Stage 7/Build approved interface")]
        public static void Build()
        {
            if(File.Exists(ScenePath))throw new Exception("Stage 7 scene already exists; preserve manual edits instead of rebuilding it.");
            EditorSceneManager.OpenScene(DiveGameplaySetup.ScenePath);
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.SaveScene(scene,ScenePath);
            var session=Object.FindFirstObjectByType<DiveSession>();
            var old=session.readout.GetComponentInParent<Canvas>();Object.DestroyImmediate(old.gameObject);
            session.readout=session.instructions=null;session.hullBar=null;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            material=new Material(Shader.Find("DeepSignal/Readable Cockpit UI"));AssetDatabase.CreateAsset(material,Folder+"/ReadableUI.mat");
            var root=new GameObject("Dive interface - editable modules");root.transform.SetParent(session.ship,false);
            var ui=root.AddComponent<DiveInterface>();
            ui.hud=Canvas("Pilot HUD",root.transform,new Vector3(0,1.1f,.9f),new Vector2(1100,178),.0017f,5);
            ui.hud.transform.localRotation=Quaternion.Euler(12,0,0);
            var h=ui.hud.transform;
            var health=Plate("Hull module",h,-401,0,284,154);
            Text("Shield icon",health.transform,-96,27,46,52,"◇",43,Cyan,TextAnchor.MiddleCenter);
            Text("Hull label",health.transform,24,47,174,28,"КОРПУС",22,Muted);
            ui.hull=Text("Hull value",health.transform,25,5,178,52,"100%",44,White);
            ui.hullSegments=new Image[10];
            for(int i=0;i<10;i++)ui.hullSegments[i]=Bar("Segment "+(i+1),health.transform,-114+i*25,-49,22,17,Cyan);
            var route=Plate("Route module",h,12,0,526,154);
            ui.chapter=Text("Current section",route.transform,-73,45,338,30,"ОТПРАВЛЕНИЕ",24,Cyan);
            ui.clock=Text("Elapsed time",route.transform,172,45,146,30,"0:00 / 8:00",24,Amber,TextAnchor.MiddleRight);
            Text("Destination label",route.transform,-91,-1,300,30,"ПУТЬ ДО БАЗЫ",23,Muted);
            var track=Bar("Route track",route.transform,-32,-46,419,14,new Color(.07f,.2f,.24f));
            ui.routeFill=Bar("Route fill",track.transform,0,0,419,14,Cyan);var fr=ui.routeFill.rectTransform;
            fr.anchorMin=Vector2.zero;fr.anchorMax=new Vector2(0,1);fr.offsetMin=fr.offsetMax=Vector2.zero;
            ui.progress=Text("Route value",route.transform,218,-44,64,32,"0%",26,White,TextAnchor.MiddleRight);
            var points=Plate("Score module",h,420,0,264,154);
            Text("Score label",points.transform,0,46,220,30,"ОЧКИ",23,Muted);
            ui.score=Text("Score value",points.transform,0,-15,220,70,"0000",53,White);
            ui.hint=Text("Control hint",h,0,-108,1080,26,"",20,Muted,TextAnchor.MiddleCenter);

            ui.menu=Canvas("Floating menus",root.transform,new Vector3(0,1.53f,1.4f),new Vector2(860,650),.00185f,20);
            ui.menuContent=Rect("Result or pause panel",ui.menu.transform,0,0,860,650).gameObject;
            var m=ui.menuContent.transform;
            ui.menuPlate=Plate("Panel base",m,0,0,860,650);ui.menuPlate.corner=24;ui.menuPlate.border=2;
            Bar("Top accent",m,0,321,520,3,Cyan);
            Text("Panel identifier",m,0,286,700,24,"DEEP SIGNAL   /   БОРТОВАЯ СИСТЕМА",17,Muted,TextAnchor.MiddleCenter);
            ui.emblem=Text("Status icon",m,0,234,100,65,"✓",51,Cyan,TextAnchor.MiddleCenter);
            ui.title=Text("Result heading",m,0,177,790,55,"БАЗА ДОСТИГНУТА",39,Cyan,TextAnchor.MiddleCenter);
            ui.subtitle=Text("Result subtitle",m,0,132,770,34,"Аппарат в безопасности",24,Muted,TextAnchor.MiddleCenter);
            ui.scoreGroup=Rect("Result score block",m,0,65,760,85).gameObject;
            Text("Score heading",ui.scoreGroup.transform,0,27,700,25,"ИТОГОВЫЕ ОЧКИ",18,Muted,TextAnchor.MiddleCenter);
            ui.menuScore=Text("Result score value",ui.scoreGroup.transform,0,-12,700,62,"0000",52,White,TextAnchor.MiddleCenter);
            ui.statistics=Rect("Statistics grid",m,0,-71,760,150).gameObject;
            ui.timeValue=Stat(ui.statistics.transform,"ВРЕМЯ ЗАПЛЫВА",-195,40);
            ui.pathValue=Stat(ui.statistics.transform,"ПУТЬ ДО БАЗЫ",195,40);
            ui.killsValue=Stat(ui.statistics.transform,"УНИЧТОЖЕНО",-195,-44);
            ui.hullValue=Stat(ui.statistics.transform,"КОРПУС",195,-44);
            ui.footnote=Text("Context note",m,0,-177,780,62,"",21,Muted,TextAnchor.MiddleCenter);
            ui.primary=Button("Primary button",m,-197,-252,374,70,out ui.primaryLabel);
            ui.secondary=Button("Menu button",m,197,-252,374,70,out ui.secondaryLabel);
            Text("Selection hint",m,0,-303,790,24,"ПРАВЫЙ КУРОК — ВЫБРАТЬ",17,Muted,TextAnchor.MiddleCenter);
            ui.countdownGroup=Rect("Countdown",ui.menu.transform,0,0,430,240).gameObject;
            Plate("Countdown base",ui.countdownGroup.transform,0,0,430,240);
            Text("Countdown label",ui.countdownGroup.transform,0,70,410,40,"ПРИГОТОВЬСЯ",27,Cyan,TextAnchor.MiddleCenter);
            ui.countdown=Text("Countdown value",ui.countdownGroup.transform,0,-15,300,120,"3",88,White,TextAnchor.MiddleCenter);
            ui.countdownGroup.SetActive(false);
            var line=new GameObject("Right controller selection ray");line.transform.SetParent(root.transform,false);
            ui.pointerLine=line.AddComponent<LineRenderer>();ui.pointerLine.useWorldSpace=true;ui.pointerLine.positionCount=2;
            ui.pointerLine.startWidth=.002f;ui.pointerLine.endWidth=.0035f;ui.pointerLine.sharedMaterial=material;
            ui.pointerLine.startColor=new Color(.1f,.8f,.8f,.25f);ui.pointerLine.endColor=Cyan;ui.pointerLine.enabled=false;
            var dot=GameObject.CreatePrimitive(PrimitiveType.Sphere);dot.name="Pointer cursor";dot.transform.SetParent(root.transform,false);dot.transform.localScale=Vector3.one*.009f;
            Object.DestroyImmediate(dot.GetComponent<Collider>());dot.GetComponent<Renderer>().sharedMaterial=material;ui.pointerDot=dot.transform;dot.SetActive(false);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root,Folder+"/DiveInterface.prefab",InteractionMode.AutomatedAction);
            session.ui=ui;
            if(!Object.FindFirstObjectByType<EventSystem>())new GameObject("UI event routing",typeof(EventSystem));
            EditorUtility.SetDirty(session);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();
        }
        static void Polish()
        {
            var root=PrefabUtility.LoadPrefabContents(Folder+"/DiveInterface.prefab");
            try
            {
                foreach(var plate in root.GetComponentsInChildren<DivePlate>(true))
                {if(!plate.GetComponent<CanvasRenderer>())plate.gameObject.AddComponent<CanvasRenderer>();plate.SetAllDirty();}
                var ui=root.GetComponent<DiveInterface>();
                ui.chapter.fontSize=22;ui.chapter.rectTransform.sizeDelta=new Vector2(314,30);ui.chapter.rectTransform.anchoredPosition=new Vector2(-84,45);
                ui.clock.fontSize=23;
                var icon=root.transform.Find("Pilot HUD/Hull module/Shield icon");
                if(icon)
                {
                    var t=icon.GetComponent<Text>();if(t)Object.DestroyImmediate(t);
                    var shield=icon.GetComponent<DiveShield>();if(!shield)shield=icon.gameObject.AddComponent<DiveShield>();
                    shield.color=Cyan;shield.raycastTarget=false;shield.material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/ReadableUI.mat");
                }
                foreach(var plate in ui.hud.GetComponentsInChildren<DivePlate>(true)){plate.border=2.5f;plate.edge=Cyan*.75f;plate.SetAllDirty();}
                var shadow=ui.hint.GetComponent<Shadow>();if(!shadow)shadow=ui.hint.gameObject.AddComponent<Shadow>();shadow.effectColor=Color.black;shadow.effectDistance=new Vector2(1,-1);ui.hint.color=White;
                ui.menuContent.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/DiveInterface.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorSceneManager.OpenScene(ScenePath);
        }
        static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(parent,false);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);return r;}
        static Canvas Canvas(string name,Transform parent,Vector3 position,Vector2 size,float scale,int order)
        {
            var r=Rect(name,parent,0,0,size.x,size.y);r.localPosition=position;r.localScale=Vector3.one*scale;
            var c=r.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.sortingOrder=order;return c;
        }
        static DivePlate Plate(string name,Transform parent,float x,float y,float w,float h)
        {var g=Rect(name,parent,x,y,w,h).gameObject.AddComponent<DivePlate>();g.material=material;g.raycastTarget=false;return g;}
        static Text Text(string name,Transform parent,float x,float y,float w,float h,string text,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=font;t.fontSize=size;t.color=color;t.text=text;t.alignment=align;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;t.raycastTarget=false;t.material=material;return t;
        }
        static Image Bar(string name,Transform parent,float x,float y,float w,float h,Color color)
        {var i=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();i.color=color;i.raycastTarget=false;i.material=material;return i;}
        static Text Stat(Transform parent,string label,float x,float y)
        {
            var p=Plate(label+" module",parent,x,y,370,72);p.edge=new Color(.08f,.27f,.32f);p.corner=8;
            Text("Label",p.transform,-37,0,252,34,label,19,Muted);
            return Text("Value",p.transform,124,0,84,40,"0",30,White,TextAnchor.MiddleRight);
        }
        static Button Button(string name,Transform parent,float x,float y,float w,float h,out Text label)
        {
            var plate=Plate(name,parent,x,y,w,h);plate.border=2;plate.raycastTarget=true;
            var b=plate.gameObject.AddComponent<Button>();b.targetGraphic=plate;b.navigation=new Navigation{mode=Navigation.Mode.None};
            var c=b.colors;c.normalColor=Color.white;c.highlightedColor=new Color(1.4f,1.8f,1.8f);c.pressedColor=new Color(.6f,1.3f,1.5f);c.selectedColor=Color.white;c.colorMultiplier=1;c.fadeDuration=.08f;b.colors=c;
            label=Text("Button label",plate.transform,0,0,w-20,h-10,"ПОВТОРИТЬ",27,White,TextAnchor.MiddleCenter);return b;
        }
        [Serializable]class Report{public bool success;public string utc,detail;}
    }
}
